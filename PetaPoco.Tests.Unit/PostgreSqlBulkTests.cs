using System;
using System.Threading.Tasks;
using Xunit;

namespace PetaPoco.Tests.Unit
{
    public class PostgreSqlBulkTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("nested.column")]
        [InlineData("id\"; --")]
        [InlineData("x\n")]
        [InlineData("@0")]
        [InlineData("123")]
        public void InvalidColumnNameIsRejected(string name)
        {
            Assert.Throws<ArgumentException>(() => PostgreSqlColumn<int>.Create(name, x => x));
        }

        [Fact]
        public void PreventTruncatedIdentifiersAndArrayExpansion()
        {
            PostgreSqlColumn<int>.Create(new string('a', 63), x => x);
            Assert.Throws<ArgumentException>(() => PostgreSqlColumn<int>.Create(new string('a', 64), x => x));
            Assert.Throws<ArgumentException>(() => PostgreSqlColumn<int>.Create("a", x => new[] { x }));
            Assert.Throws<ArgumentException>(() => PostgreSqlColumn<int>.Create("a", x => (object)x));
        }

        [Fact]
        public async Task OtherProvidersFailBeforeOpening()
        {
            using var db = new Database("unused", "System.Data.SqlClient");
            var key = PostgreSqlColumn<int>.Create("id", x => x);
            await Assert.ThrowsAsync<NotSupportedException>(() => db.BulkInsertAsync("t", new[] { 1 }, new[] { key }));
            Assert.Null(db.Connection);
        }
    }
}
