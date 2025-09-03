using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class BinaryChunkProcessor
    {
        private const int MinChunkSize = 2;
        private const int MaxChunkSize = 128;

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static List<(ReadOnlyMemory<char> Chunk, int Count)> SplitAndCount(string input, int chunkSize, int topN = int.MaxValue)
        {
            if (string.IsNullOrEmpty(input))
                return new List<(ReadOnlyMemory<char>, int)>();

            if (chunkSize < MinChunkSize || chunkSize > MaxChunkSize)
                throw new ArgumentOutOfRangeException(nameof(chunkSize),
                    $"Chunk size must be between {MinChunkSize} and {MaxChunkSize}.");

            int inputLength = input.Length;
            var counts = new Dictionary<ReadOnlyMemory<char>, int>(MemorySpanComparer.Instance);

            for (int i = 0; i <= inputLength - chunkSize; i++)
            {
                ReadOnlyMemory<char> slice = input.AsMemory(i, chunkSize);

                if (counts.TryGetValue(slice, out int count))
                    counts[slice] = count + 1;
                else
                    counts[slice] = 1;
            }

            var result = new List<(ReadOnlyMemory<char> Chunk, int Count)>(counts.Count);
            foreach (var kvp in counts)
                result.Add((kvp.Key, kvp.Value));

            result.Sort((a, b) =>
            {
                int cmp = b.Count.CompareTo(a.Count);
                return cmp != 0 ? cmp : CompareMemory(a.Chunk, b.Chunk);
            });

            if (topN < result.Count)
                result.RemoveRange(topN, result.Count - topN);

            return result;
        }

        // Helper for displaying as "chunk - count"
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static IEnumerable<string> ListChunksWithCounts(List<(ReadOnlyMemory<char> Chunk, int Count)> chunks)
        {
            foreach (var (chunk, count) in chunks)
                yield return $"{chunk.Span.ToString()} - {count}";
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int CompareMemory(ReadOnlyMemory<char> a, ReadOnlyMemory<char> b)
        {
            ReadOnlySpan<char> spanA = a.Span;
            ReadOnlySpan<char> spanB = b.Span;
            int len = Math.Min(spanA.Length, spanB.Length);

            for (int i = 0; i < len; i++)
            {
                int cmp = spanA[i].CompareTo(spanB[i]);
                if (cmp != 0) return cmp;
            }

            return spanA.Length.CompareTo(spanB.Length);
        }

        private sealed class MemorySpanComparer : IEqualityComparer<ReadOnlyMemory<char>>
        {
            public static readonly MemorySpanComparer Instance = new MemorySpanComparer();
            private MemorySpanComparer() { }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public bool Equals(ReadOnlyMemory<char> x, ReadOnlyMemory<char> y) => x.Span.SequenceEqual(y.Span);

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public int GetHashCode(ReadOnlyMemory<char> obj)
            {
                HashCode hash = default;
                foreach (char c in obj.Span)
                    hash.Add(c);
                return hash.ToHashCode();
            }
        }
    }
}
