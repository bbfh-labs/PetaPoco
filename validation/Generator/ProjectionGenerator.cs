using Microsoft.CodeAnalysis;
using System.Linq;
using System.Text;

// Deliberately limited to a global partial type with simple scalar properties.
[Generator]
public sealed class ProjectionGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var projections = context.SyntaxProvider.ForAttributeWithMetadataName(
            "ProjectionAttribute", (_, _) => true, (target, _) => (INamedTypeSymbol)target.TargetSymbol);
        context.RegisterSourceOutput(projections, (output, type) =>
        {
            var code = new StringBuilder($"partial class {type.Name} {{\n");
            code.AppendLine($"internal static {type.Name} Read(System.Data.IDataReader row, int offset, PetaPoco.IMapper mapper) {{");
            code.AppendLine($"var result = new {type.Name}();");
            int index = 0;
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
            {
                var name = property.Name;
                var target = property.Type.ToDisplayString();
                code.AppendLine($$"""
                    var p{{index}} = typeof({{type.Name}}).GetProperty(nameof({{type.Name}}.{{name}}))!;
                    int i{{index}} = offset + {{index}};
                    if (i{{index}} >= row.FieldCount || mapper.GetColumnInfo(p{{index}})?.ColumnName != row.GetName(i{{index}}))
                        throw new NotSupportedException("Unregistered projection shape");
                    if (!row.IsDBNull(i{{index}}))
                    {
                        var convert = mapper.GetFromDbConverter(p{{index}}, row.GetFieldType(i{{index}}));
                        var value = row.GetValue(i{{index}});
                        result.{{name}} = ({{target}})(convert == null ? value : convert(value));
                    }
                    """);
                index++;
            }
            code.AppendLine("return result; } }");
            output.AddSource(type.Name + ".g.cs", "#nullable enable\n" + code);
        });
    }
}
