using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PetaPoco.Internal;
using PetaPoco.Providers;

namespace PetaPoco
{
    /// <summary>One explicit PostgreSQL column and a selector returning its database-ready scalar value.</summary>
    public sealed class PostgreSqlColumn<T>
    {
        internal readonly string Identifier;
        internal readonly Func<List<T>, Array> Project;
        internal readonly Type ElementType;

        private PostgreSqlColumn(string name, Func<List<T>, Array> project, Type elementType)
        {
            Identifier = PostgreSqlBulkExtensions.Quote(name);
            Project = project;
            ElementType = elementType;
        }

        /// <summary>Use a concrete Npgsql scalar type, including nullable values. Array columns are unsupported.</summary>
        public static PostgreSqlColumn<T> Create<TValue>(string name, Func<T, TValue> selector)
        {
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            var type = typeof(TValue);
            if (type == typeof(object) || (type != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(type)))
                throw new ArgumentException("Use a concrete scalar type.", nameof(selector));

            return new PostgreSqlColumn<T>(name, rows =>
            {
                var values = new TValue[rows.Count];
                for (int i = 0; i < values.Length; i++)
                    values[i] = selector(rows[i]);
                return values;
            }, type);
        }
    }

    /// <summary>Explicit PostgreSQL array writes. Each call participates in one PetaPoco transaction.</summary>
    public static class PostgreSqlBulkExtensions
    {
        internal static string Quote(string name)
        {
            if (name == null || !Regex.IsMatch(name, @"\A[A-Za-z_][A-Za-z0-9_]{0,62}\z"))
                throw new ArgumentException("Expected a simple PostgreSQL identifier of at most 63 ASCII characters.", nameof(name));
            return "\"" + name + "\"";
        }

        /// <summary>Insert the specified columns and return the affected count. Generated keys are not returned.</summary>
        public static Task<int> BulkInsertAsync<T>(this Database db, string table, IEnumerable<T> rows,
            IEnumerable<PostgreSqlColumn<T>> columns, int batchSize = 128, CancellationToken cancellationToken = default)
            => Write(db, table, rows, null, columns, batchSize, cancellationToken);

        /// <summary>Update by a unique int, long or Guid key. Missing or ambiguous matches abort the transaction.</summary>
        public static Task<int> BulkUpdateAsync<T>(this Database db, string table, IEnumerable<T> rows,
            PostgreSqlColumn<T> key, IEnumerable<PostgreSqlColumn<T>> columns, int batchSize = 128,
            CancellationToken cancellationToken = default)
            => Write(db, table, rows, key ?? throw new ArgumentNullException(nameof(key)), columns, batchSize, cancellationToken);

        private static async Task<int> Write<T>(Database db, string table, IEnumerable<T> rows, PostgreSqlColumn<T> key,
            IEnumerable<PostgreSqlColumn<T>> columns, int batchSize, CancellationToken token)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (!(db.Provider is PostgreSQLDatabaseProvider)) throw new NotSupportedException("PostgreSQL required.");
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (batchSize < 1 || batchSize > 4096) throw new ArgumentOutOfRangeException(nameof(batchSize));
            token.ThrowIfCancellationRequested();
            var parts = table.Split('.');
            if (parts.Length > 2) throw new ArgumentException("Expected table or schema.table.", nameof(table));
            var target = string.Join(".", parts.Select(Quote));
            bool update = key != null;
            if (update && key.ElementType != typeof(int) && key.ElementType != typeof(long) && key.ElementType != typeof(Guid))
                throw new ArgumentException("Use an int, long or Guid key.", nameof(key));
            var fields = columns.ToList();
            if (fields.Count == 0) throw new ArgumentException("Specify columns.", nameof(columns));
            if (update) fields.Insert(0, key);
            if (fields.Any(c => c == null) || fields.Select(c => c.Identifier).Distinct().Count() != fields.Count)
                throw new ArgumentException("Expected distinct non-null columns including the key.", nameof(columns));

            var sql = BuildSql(target, fields.Select(c => c.Identifier).ToArray(), update);
            var keys = update ? new HashSet<object>() : null;
            var batch = new List<T>(batchSize);
            int total = 0;
#if NET10_0_OR_GREATER
            using var trace = CommandTrace.StartBulk(update);
#endif
            await db.BeginTransactionAsync(token).ConfigureAwait(false);
            try
            {
                using (var input = rows.GetEnumerator())
                {
                    bool more = true;
                    while (more)
                    {
                        batch.Clear();
                        while (batch.Count < batchSize)
                        {
                            token.ThrowIfCancellationRequested();
                            more = input.MoveNext();
                            if (!more) break;
                            batch.Add(input.Current);
                        }
                        if (batch.Count == 0) break;
                        var args = new object[fields.Count];
                        for (int i = 0; i < fields.Count; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            var values = fields[i].Project(batch);
                            if (update && i == 0)
                                foreach (var value in values)
                                    if (!keys.Add(value)) throw new ArgumentException("Duplicate update key.", nameof(rows));
                            // Keep arrays intact through PetaPoco's enumerable parameter expansion.
                            var parameter = db.CreateParameter();
                            parameter.Value = values;
                            args[i] = parameter;
                        }
                        int affected = update
                            ? await db.ExecuteScalarAsync<int>(token, sql, args).ConfigureAwait(false)
                            : await db.ExecuteAsync(token, sql, args).ConfigureAwait(false);
                        if (affected != batch.Count)
                            throw new DBConcurrencyException("Expected one affected row per input.");
                        total = checked(total + affected);
                    }
                }
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                await db.AbortTransactionAsync().ConfigureAwait(false);
                throw;
            }
            // Complete releases the transaction even when commit fails. Never abort a second time.
            await db.CompleteTransactionAsync().ConfigureAwait(false);
#if NET10_0_OR_GREATER
            trace.Complete();
#endif
            return total;
        }

        private static string BuildSql(string table, string[] names, bool update)
        {
            var parameters = string.Join(",", names.Select((_, i) => "@" + i));
            var source = "unnest(" + parameters + ")";
            if (!update)
                return $"INSERT INTO {table} ({string.Join(",", names)}) SELECT * FROM {source}";

            var aliases = string.Join(",", names.Select((_, i) => "v" + i));
            var assignments = string.Join(",", names.Select((name, i) => name + "=s.v" + i).Skip(1));
            // Count source positions too. Two matches for one input must not hide another missing key.
            return $"WITH changed AS (UPDATE {table} AS t SET {assignments} " +
                $"FROM {source} WITH ORDINALITY AS s({aliases},pos) WHERE t.{names[0]}=s.v0 RETURNING s.pos) " +
                "SELECT CASE WHEN count(*)=count(DISTINCT pos) THEN count(*) ELSE -1 END::int FROM changed";
        }
    }
}
