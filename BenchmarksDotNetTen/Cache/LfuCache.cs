using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Cache
{
    public static class LfuCache<TKey, TValue> where TKey : notnull
    {
        private static readonly int _capacity = 4096;
        private static readonly Dictionary<TKey, CacheEntry> _cacheMap = new(_capacity);
        private static readonly Dictionary<int, LinkedList<TKey>> _freqMap = new();
        private static int _minFrequency = 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static bool TryGet(TKey key, out TValue value)
        {
            if (_cacheMap.TryGetValue(key, out var entry))
            {
                UpdateFrequency(key, ref entry);
                value = entry.Value;
                return true;
            }

            value = default!;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Add(TKey key, TValue value)
        {
            if (_capacity == 0) return;

            if (_cacheMap.TryGetValue(key, out var existingEntry))
            {
                existingEntry.Value = value;
                UpdateFrequency(key, ref existingEntry);
                _cacheMap[key] = existingEntry;
                return;
            }

            if (_cacheMap.Count >= _capacity)
            {
                var keysWithMinFreq = _freqMap[_minFrequency];
                var lruKey = keysWithMinFreq.Last!.Value;
                keysWithMinFreq.RemoveLast();
                if (keysWithMinFreq.Count == 0)
                    _freqMap.Remove(_minFrequency);

                _cacheMap.Remove(lruKey);
            }

            _minFrequency = 1;
            var newEntry = new CacheEntry(value, 1);
            _cacheMap[key] = newEntry;

            if (!_freqMap.TryGetValue(1, out var list))
            {
                list = new LinkedList<TKey>();
                _freqMap[1] = list;
            }
            list.AddFirst(key);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Clear()
        {
            _cacheMap.Clear();
            _freqMap.Clear();
            _minFrequency = 0;
        }

        public static int Count => _cacheMap.Count;
        public static int Capacity => _capacity;

        private static void UpdateFrequency(TKey key, ref CacheEntry entry)
        {
            int oldFreq = entry.Frequency;
            var oldList = _freqMap[oldFreq];
            oldList.Remove(key);
            if (oldList.Count == 0)
            {
                _freqMap.Remove(oldFreq);
                if (_minFrequency == oldFreq)
                    _minFrequency++;
            }

            int newFreq = oldFreq + 1;
            entry.Frequency = newFreq;
            if (!_freqMap.TryGetValue(newFreq, out var newList))
            {
                newList = new LinkedList<TKey>();
                _freqMap[newFreq] = newList;
            }
            newList.AddFirst(key);

            _cacheMap[key] = entry;
        }

        private struct CacheEntry
        {
            public TValue Value;
            public int Frequency;

            public CacheEntry(TValue value, int frequency)
            {
                Value = value;
                Frequency = frequency;
            }
        }
    }
}
