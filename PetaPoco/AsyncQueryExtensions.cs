#if NETSTANDARD2_1 || NET5_0_OR_GREATER
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace PetaPoco
{
    /// <summary>Asynchronous row streaming for PetaPoco queries.</summary>
    public static class AsyncQueryExtensions
    {
        /// <summary>
        /// Streams rows on demand. The connection is in use until enumeration ends or the
        /// enumerator is disposed. Pass cancellation through WithCancellation.
        /// </summary>
        public static IAsyncEnumerable<T> StreamAsync<T>(this IQueryAsync source, string sql, params object[] args)
            => StreamCore<T>(source, sql, args);

        private static async IAsyncEnumerable<T> StreamCore<T>(IQueryAsync source, string sql, object[] args,
            [EnumeratorCancellation] CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            using var reader = await source.QueryAsync<T>(token, sql, args).ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
                yield return reader.Poco;
        }
    }
}
#endif
