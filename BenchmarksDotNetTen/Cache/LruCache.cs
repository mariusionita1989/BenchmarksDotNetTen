using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Cache
{
    public static class LruCache<TKey, TValue> where TKey : notnull
    {
        private static readonly int _capacity = 4096; // default capacity, can be adjusted
        private static readonly Dictionary<TKey, LinkedListNode<CacheItem>> _cacheMap = new(_capacity);
        private static readonly LinkedList<CacheItem> _lruList = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static bool TryGet(TKey key, out TValue value)
        {
            if (_cacheMap.TryGetValue(key, out var node))
            {
                _lruList.Remove(node);
                _lruList.AddFirst(node);
                value = node.Value.Value;
                return true;
            }

            value = default!;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Add(TKey key, TValue value)
        {
            if (_cacheMap.TryGetValue(key, out var existingNode))
            {
                _lruList.Remove(existingNode);
            }
            else if (_cacheMap.Count >= _capacity)
            {
                var lruNode = _lruList.Last!;
                _cacheMap.Remove(lruNode.Value.Key);
                _lruList.RemoveLast();
            }

            var cacheItem = new CacheItem(key, value);
            var node = new LinkedListNode<CacheItem>(cacheItem);
            _lruList.AddFirst(node);
            _cacheMap[key] = node;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Clear()
        {
            _cacheMap.Clear();
            _lruList.Clear();
        }

        public static int Count => _cacheMap.Count;
        public static int Capacity => _capacity;

        private readonly struct CacheItem
        {
            public readonly TKey Key;
            public readonly TValue Value;

            public CacheItem(TKey key, TValue value)
            {
                Key = key;
                Value = value;
            }
        }
    }
}
