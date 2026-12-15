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
            => Write<T, int>(db, table, rows, null, columns, batchSize, cancellationToken);

        /// <summary>Update by a unique int, long or Guid key. Missing or ambiguous matches abort the transaction.</summary>
        public static Task<int> BulkUpdateAsync<T>(this Database db, string table, IEnumerable<T> rows,
            PostgreSqlColumn<T> key, IEnumerable<PostgreSqlColumn<T>> columns, int batchSize = 128,
            CancellationToken cancellationToken = default)
            => Write<T, int>(db, table, rows, key ?? throw new ArgumentNullException(nameof(key)), columns, batchSize, cancellationToken);

        /// <summary>Insert or update by one unique key. All supplied non-key columns are replaced on conflict.</summary>
        public static Task<int> BulkUpsertAsync<T>(this Database db, string table, IEnumerable<T> rows,
            PostgreSqlColumn<T> key, IEnumerable<PostgreSqlColumn<T>> columns, int batchSize = 128,
            CancellationToken cancellationToken = default)
            => Write<T, int>(db, table, rows, key ?? throw new ArgumentNullException(nameof(key)), columns,
                batchSize, cancellationToken, upsert: true);

        /// <summary>Insert and return generated values in input order using a unique, immutable correlation column.</summary>
        public static Task<IReadOnlyList<TId>> BulkInsertReturningAsync<T, TId>(this Database db, string table,
            IEnumerable<T> rows, PostgreSqlColumn<T> correlation, IEnumerable<PostgreSqlColumn<T>> columns,
            string generatedColumn, int batchSize = 128, CancellationToken cancellationToken = default)
            => Returning<T, TId>(db, table, rows, correlation, columns, generatedColumn, batchSize, cancellationToken, false);

        /// <summary>Upsert by one immutable unique key and return the existing or new generated value per input.</summary>
        public static Task<IReadOnlyList<TId>> BulkUpsertReturningAsync<T, TId>(this Database db, string table,
            IEnumerable<T> rows, PostgreSqlColumn<T> key, IEnumerable<PostgreSqlColumn<T>> columns,
            string generatedColumn, int batchSize = 128, CancellationToken cancellationToken = default)
            => Returning<T, TId>(db, table, rows, key, columns, generatedColumn, batchSize, cancellationToken, true);

        private static async Task<IReadOnlyList<TId>> Returning<T, TId>(Database db, string table, IEnumerable<T> rows,
            PostgreSqlColumn<T> key, IEnumerable<PostgreSqlColumn<T>> columns, string generatedColumn,
            int batchSize, CancellationToken token, bool upsert)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (!IsKey(typeof(TId))) throw new ArgumentException("Use an int, long or Guid result.", nameof(TId));
            var ids = new List<TId>();
            await Write(db, table, rows, key, columns, batchSize, token, upsert, Quote(generatedColumn), ids)
                .ConfigureAwait(false);
            return ids;
        }

        private static bool IsKey(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(Guid);

        private static async Task<int> Write<T, TId>(Database db, string table, IEnumerable<T> rows, PostgreSqlColumn<T> key,
            IEnumerable<PostgreSqlColumn<T>> columns, int batchSize, CancellationToken token, bool upsert = false,
            string generated = null, List<TId> ids = null)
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
            bool update = key != null && !upsert && ids == null;
            if (key != null && !IsKey(key.ElementType))
                throw new ArgumentException("Use an int, long or Guid key.", nameof(key));
            var fields = columns.ToList();
            if (fields.Count == 0 && (generated == null || upsert))
                throw new ArgumentException("Specify columns.", nameof(columns));
            if (key != null) fields.Insert(0, key);
            if (fields.Any(c => c == null) || fields.Select(c => c.Identifier).Distinct().Count() != fields.Count)
                throw new ArgumentException("Expected distinct non-null columns including the key.", nameof(columns));

            if (fields.Any(c => c.Identifier == generated))
                throw new ArgumentException("Omit the generated column from input.", nameof(columns));
            var sql = BuildSql(target, fields.Select(c => c.Identifier).ToArray(), update, upsert, generated);
            var keys = key != null ? new HashSet<object>() : null;
            var batch = new List<T>(batchSize);
            int total = 0;
#if NET10_0_OR_GREATER
            using var trace = CommandTrace.StartBulk(update, upsert);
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
                            if (keys != null && i == 0)
                                foreach (var value in values)
                                    if (!keys.Add(value)) throw new ArgumentException("Duplicate input key.", nameof(rows));
                            // Keep arrays intact through PetaPoco's enumerable parameter expansion.
                            var parameter = db.CreateParameter();
                            parameter.Value = values;
                            args[i] = parameter;
                        }
                        int affected;
                        if (ids != null)
                        {
                            var returned = await db.ExecuteScalarAsync<TId[]>(token, sql, args).ConfigureAwait(false);
                            affected = returned?.Length ?? 0;
                            if (affected == batch.Count) ids.AddRange(returned);
                        }
                        else
                        {
                            affected = update
                                ? await db.ExecuteScalarAsync<int>(token, sql, args).ConfigureAwait(false)
                                : await db.ExecuteAsync(token, sql, args).ConfigureAwait(false);
                        }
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

        private static string BuildSql(string table, string[] names, bool update, bool upsert, string generated)
        {
            var parameters = string.Join(",", names.Select((_, i) => "@" + i));
            var source = "unnest(" + parameters + ")";
            var aliases = string.Join(",", names.Select((_, i) => "v" + i));
            if (!update)
            {
                var conflict = upsert
                    ? $" ON CONFLICT ({names[0]}) DO UPDATE SET " +
                        string.Join(",", names.Skip(1).Select(n => $"{n}=EXCLUDED.{n}"))
                    : "";
                // A target named "excluded" would otherwise shadow PostgreSQL's EXCLUDED row.
                var destination = upsert ? table + " AS dst" : table;
                var insert = $"INSERT INTO {destination} ({string.Join(",", names)})";
                if (generated == null)
                    return $"{insert} SELECT * FROM {source}{conflict}";

                // RETURNING has no ordering guarantee. Join by the unchanged input key,
                // reject missing or ambiguous matches via the batch cardinality check.
                return $"WITH src AS (SELECT * FROM {source} WITH ORDINALITY AS a({aliases},pos)), " +
                    $"saved AS ({insert} SELECT {aliases} FROM src WHERE true{conflict} " +
                    $"RETURNING {names[0]} AS k,{generated} AS g) " +
                    "SELECT ARRAY(SELECT (array_agg(g))[1] FROM src JOIN saved ON saved.k=src.v0 " +
                    "GROUP BY pos HAVING count(*)=1 AND count(g)=1 ORDER BY pos)";
            }

            var assignments = string.Join(",", names.Select((name, i) => name + "=s.v" + i).Skip(1));
            // Count source positions too. Two matches for one input must not hide another missing key.
            return $"WITH changed AS (UPDATE {table} AS t SET {assignments} " +
                $"FROM {source} WITH ORDINALITY AS s({aliases},pos) WHERE t.{names[0]}=s.v0 RETURNING s.pos) " +
                "SELECT CASE WHEN count(*)=count(DISTINCT pos) THEN count(*) ELSE -1 END::int FROM changed";
        }
    }
}
