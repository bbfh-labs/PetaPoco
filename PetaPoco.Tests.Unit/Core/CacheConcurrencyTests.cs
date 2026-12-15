using System;
using System.Threading;
using System.Threading.Tasks;
using PetaPoco.Internal;
using Xunit;

namespace PetaPoco.Tests.Unit.Core
{
    public class CacheConcurrencyTests
    {
        [Fact]
        public void ConcurrentReadersShareOneFactoryUntilFlush()
        {
            var cache = new Cache<(int, string), object>();
            int calls = 0;
            var values = new object[128];
            Parallel.For(0, values.Length, i =>
                values[i] = cache.GetOrAdd((1, "row"), () =>
                {
                    Interlocked.Increment(ref calls);
                    return new object();
                }));
            Assert.Equal(1, calls);
            Assert.All(values, value => Assert.Same(values[0], value));
            Assert.NotSame(values[0], cache.GetOrAdd((2, "row"), () => new object()));
            cache.Flush();
            Assert.NotSame(values[0], cache.GetOrAdd((1, "row"), () => new object()));
        }
    }
}
