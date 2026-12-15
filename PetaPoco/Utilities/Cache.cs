using System;
using System.Collections.Concurrent;

namespace PetaPoco.Internal
{
    internal class Cache<TKey, TValue>
    {
        private readonly ConcurrentDictionary<TKey, Lazy<TValue>> _map = new ConcurrentDictionary<TKey, Lazy<TValue>>();

        public int Count => _map.Count;

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                value = existing.Value;
                return true;
            }

            value = default(TValue);
            return false;
        }

        public TValue GetOrAdd(TKey key, Func<TValue> factory)
        {
            if (TryGetValue(key, out var existing))
                return existing;

            var cachedItem = _map.GetOrAdd(key, new Lazy<TValue>(factory));
            return cachedItem.Value;
        }

        public void Flush() => _map.Clear();
    }
}
