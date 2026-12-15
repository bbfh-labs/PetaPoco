using Dapper;
using Npgsql;
using PetaPoco;

public sealed class Attendee
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Venue { get; set; }
    public bool Checked { get; set; }
    public Guid Token { get; set; }
    public string? Note { get; set; }
    public string? Label { get; set; }
}

public sealed class Client : IAsyncDisposable
{
    const string Fields = "a.id, a.name, a.venue, a.checked, a.token, a.note";
    readonly NpgsqlConnection connection;
    readonly Database? poco;
    readonly bool dapper;
    readonly string single, many, join, insert, update;

    public Client(NpgsqlConnection connection, string engine)
    {
        this.connection = connection;
        dapper = engine == "Dapper";
        if (engine is "Upstream" or "BBFH") poco = new Database(connection);
        string p = poco == null ? "@p" : "@0";
        single = $"SELECT {Fields} FROM attendees a WHERE a.id = {p}";
        many = $"SELECT {Fields} FROM attendees a ORDER BY a.id LIMIT {p}";
        join = $"SELECT {Fields}, v.label FROM attendees a JOIN venues v ON a.venue=v.id ORDER BY a.id LIMIT {p}";
        insert = $"INSERT INTO scans(id) VALUES ({p})";
        update = $"UPDATE scans SET used = true WHERE id <= {p}";
    }

    NpgsqlCommand Command(string sql, int value)
    {
        var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("p", value);
        return command;
    }

    static Attendee Map(NpgsqlDataReader r) => new()
    {
        Id = r.GetInt32(0), Name = r.GetString(1), Venue = r.GetInt32(2),
        Checked = r.GetBoolean(3), Token = r.GetGuid(4),
        Note = r.IsDBNull(5) ? null : r.GetString(5),
        Label = r.FieldCount == 7 ? r.GetString(6) : null
    };

    public async Task<Attendee> One(int p)
    {
        if (poco != null) return await poco.SingleAsync<Attendee>(single, p);
        if (dapper) return await connection.QuerySingleAsync<Attendee>(single, new { p });
        await using var cmd = Command(single, p);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException();
        var row = Map(reader);
        if (await reader.ReadAsync()) throw new InvalidOperationException();
        return row;
    }

    public async Task<List<Attendee>> Fetch(int p, bool joined = false)
    {
        var sql = joined ? join : many;
        if (poco != null) return await poco.FetchAsync<Attendee>(sql, p);
        if (dapper) return (await connection.QueryAsync<Attendee>(sql, new { p })).AsList();
        await using var cmd = Command(sql, p);
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<Attendee>();
        while (await reader.ReadAsync()) rows.Add(Map(reader));
        return rows;
    }

    public async Task<int> Stream(int p)
    {
        int sum = 0;
        if (poco != null)
        {
            using var rows = await poco.QueryAsync<Attendee>(many, p);
            while (await rows.ReadAsync()) sum += rows.Poco.Id;
        }
        else if (dapper)
        {
            await foreach (var row in connection.QueryUnbufferedAsync<Attendee>(many, new { p })) sum += row.Id;
        }
        else
        {
            await using var cmd = Command(many, p);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) sum += Map(reader).Id;
        }
        return sum;
    }

    public async Task SetupWrites()
    {
        await using var command = new NpgsqlCommand("""
            CREATE TEMP TABLE scans (id int PRIMARY KEY, used boolean DEFAULT false);
            INSERT INTO scans(id) SELECT generate_series(1,100);
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    async Task<int> Execute(string sql, int p)
    {
        if (poco != null) return await poco.ExecuteAsync(sql, p);
        if (dapper) return await connection.ExecuteAsync(sql, new { p });
        await using var cmd = Command(sql, p);
        return await cmd.ExecuteNonQueryAsync();
    }

    // Npgsql automatically enlists commands on the connection. Identical rollback
    // boundaries keep the fixture reusable and exclude durability from the timings.
    public async Task Write(int count, bool batchUpdate)
    {
        await using var tx = await connection.BeginTransactionAsync();
        int changed = 0;
        if (batchUpdate) changed = await Execute(update, count);
        else for (int i = 1; i <= count; ++i) changed += await Execute(insert, 100 + i);
        await tx.RollbackAsync();
        if (changed != count) throw new InvalidOperationException("Affected row count");
    }

    public async Task Commit()
    {
        if (poco != null)
        {
            await poco.BeginTransactionAsync();
            await One(42);
            await poco.CompleteTransactionAsync();
        }
        else
        {
            await using var tx = await connection.BeginTransactionAsync();
            await One(42);
            await tx.CommitAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        poco?.Dispose();
        await connection.DisposeAsync();
    }
}
