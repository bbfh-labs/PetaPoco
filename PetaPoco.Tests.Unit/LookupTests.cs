using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using PetaPoco.Providers;
using Xunit;

namespace PetaPoco.Tests.Unit
{
    public class LookupTests
    {
        // Exercise the protected provider extension point without a network connection.
        private sealed class Rows : Database
        {
            private readonly object[] _values;
            public int Calls;
            public Rows(params object[] values) : base("test", new SqlServerDatabaseProvider())
                => _values = values;

            protected override Task ExecuteReaderAsync<T>(Action<T> action, CancellationToken token,
                CommandType type, string sql, object[] args)
            {
                token.ThrowIfCancellationRequested();
                foreach (var value in _values)
                {
                    Calls++;
                    action((T)value);
                }
                return Task.CompletedTask;
            }
        }

        [Fact]
        public async Task EmptyResultsRespectCardinality()
        {
            using var db = new Rows();
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SingleAsync<int>("SELECT 1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.FirstAsync<int>("SELECT 1"));
            Assert.Equal(0, await db.SingleOrDefaultAsync<int>("SELECT 1"));
            Assert.Null(await db.FirstOrDefaultAsync<string>("SELECT 1"));
        }

        [Fact]
        public async Task NullIsOneRowAndDuplicatesStillFail()
        {
            using var one = new Rows(new object[] { null });
            Assert.Null(await one.SingleAsync<string>("SELECT 1"));
            using var db = new Rows(5, 6, 7);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SingleAsync<int>("SELECT 1"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SingleOrDefaultAsync<int>("SELECT 1"));
            Assert.Equal(5, await db.FirstAsync<int>("SELECT 1"));
            Assert.Equal(5, await db.FirstOrDefaultAsync<int>("SELECT 1"));
            Assert.Equal(12, db.Calls);
        }

        [Fact]
        public async Task TextOverloadsForwardCancellation()
        {
            using var db = new Rows(1);
            var cancelled = new CancellationToken(true);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.SingleAsync<int>(cancelled, "SELECT 1"));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.FetchAsync<int>(cancelled, "SELECT 1"));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.QueryAsync<int>(_ => { }, cancelled, "SELECT 1"));
            Assert.Equal(0, db.Calls);
        }
    }
}
