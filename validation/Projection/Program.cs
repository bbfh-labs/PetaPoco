using System.Data;
using System.Data.Common;
using System.Reflection;
using Npgsql;
using PetaPoco;
using PetaPoco.Core;

var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
DbProviderFactories.RegisterFactory("Npgsql", NpgsqlFactory.Instance);
await using var source = new NpgsqlSlimDataSourceBuilder(cs).Build();
await using var connection = await source.OpenConnectionAsync();
const string sql = "SELECT a.id, a.label, b.id, b.label FROM (VALUES(1,'abc')) a(id,label) CROSS JOIN (VALUES(2,NULL::text)) b(id,label)";
await using var cmd = new NpgsqlCommand(sql, connection);
await using var row = await cmd.ExecuteReaderAsync();
if (!await row.ReadAsync()) throw new InvalidOperationException();
var mapper = new ProjectionMapper();
foreach (int offset in new[] { 0, 2 })
{
    var generated = Item.Read(row, offset, mapper);
    if (generated.Id != (offset == 0 ? 1 : 2) || generated.Name != (offset == 0 ? "ABC" : null))
        throw new InvalidOperationException("Projection mismatch");
#if DYNAMIC_MAPPING
    var emitted = (Func<IDataReader, Item>)PocoData.ForType(typeof(Item), mapper)
        .GetFactory(sql, "fixture", offset, 2, row, mapper);
    var original = emitted(row);
    if (original.Id != generated.Id || original.Name != generated.Name)
        throw new InvalidOperationException("Dynamic mapping differs");
#endif
}
try
{
    Item.Read(row, 1, mapper);
    throw new InvalidOperationException("Unexpected shape accepted");
}
catch (NotSupportedException) { }
Console.WriteLine("PASS generated join segments, alias, converter, null and unknown shape");

internal sealed class ProjectionAttribute : Attribute { }

[Projection]
public partial class Item
{
    [Column("id")] public int Id { get; set; }
    [Column("label")] public string? Name { get; set; }
}

internal sealed class ProjectionMapper : StandardMapper
{
    public override Func<object, object> GetFromDbConverter(PropertyInfo property, Type sourceType)
        => property.Name == nameof(Item.Name) ? value => ((string)value).ToUpperInvariant() : null!;
}
