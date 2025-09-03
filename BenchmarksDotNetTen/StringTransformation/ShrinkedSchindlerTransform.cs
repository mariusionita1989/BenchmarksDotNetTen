using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class ShrinkedSchindlerTransform
    {
        // Max chars we pack into a single key: 32 * 2 bits = 64 bits
        private const int KeyPackLimit = 32; // because 2 bits per char

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static (string Output, int PrimaryIndex) Transform(ReadOnlySpan<char> input, int windowSize = 6)
        {
            int n = input.Length;
            if (n == 0) return (string.Empty, 0);
            if ((uint)windowSize > (uint)n) windowSize = n;
            if (windowSize <= 0) windowSize = 1;

            var bytePool = ArrayPool<byte>.Shared;
            var intPool = ArrayPool<int>.Shared;
            var ulongPool = ArrayPool<ulong>.Shared;

            byte[] mapped = bytePool.Rent(n);
            int[] positions = intPool.Rent(n);
            ulong[] keys = ulongPool.Rent(n);

            try
            {
                // Map 'A'..'D' -> 0..3
                for (int i = 0; i < n; i++)
                    mapped[i] = (byte)(input[i] - 'A');

                // initialize positions
                for (int i = 0; i < n; i++)
                    positions[i] = i;

                // Precompute keys (packLen chars, 2 bits each)
                int packLen = Math.Min(windowSize, KeyPackLimit);
                for (int i = 0; i < n; i++)
                {
                    ulong key = 0;
                    int idx = i;
                    for (int k = 0; k < packLen; k++)
                    {
                        key = (key << 2) | (ulong)mapped[idx];
                        if (++idx == n) idx = 0;
                    }

                    // Align to MSB if packLen < KeyPackLimit
                    if (packLen < KeyPackLimit)
                        key <<= (2 * (KeyPackLimit - packLen));

                    keys[i] = key;
                }

                var posSpan = positions.AsSpan(0, n);
                var comparer = new RotationKeyComparer(mapped, keys, n, windowSize, packLen);
                posSpan.Sort(comparer);

                var output = new char[n];
                for (int i = 0; i < n; i++)
                {
                    int pos = positions[i];
                    output[i] = input[pos == 0 ? n - 1 : pos - 1];
                }

                int primaryIndex = -1;
                for (int i = 0; i < n; i++)
                {
                    if (positions[i] == 0) { primaryIndex = i; break; }
                }

                return (new string(output), primaryIndex >= 0 ? primaryIndex : 0);
            }
            finally
            {
                intPool.Return(positions);
                bytePool.Return(mapped);
                ulongPool.Return(keys);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string InverseTransform(ReadOnlySpan<char> L, int primaryIndex)
        {
            int n = L.Length;
            if (n == 0) return string.Empty;

            // Map A..D -> 0..3
            Span<byte> map = stackalloc byte[256];
            for (int i = 0; i < 4; i++) map['A' + i] = (byte)i;

            Span<int> count = stackalloc int[4];
            for (int i = 0; i < n; i++) count[map[(byte)L[i]]]++;

            Span<int> start = stackalloc int[4];
            int sum = 0;
            for (int i = 0; i < 4; i++)
            {
                start[i] = sum;
                sum += count[i];
            }

            if (n <= 1024)
            {
                Span<int> lfSpan = stackalloc int[n];
                Span<int> occ = stackalloc int[4];

                for (int i = 0; i < n; i++)
                {
                    int s = map[(byte)L[i]];
                    lfSpan[i] = start[s] + occ[s]++;
                }

                var original = new char[n];
                int idx = primaryIndex;
                for (int i = n - 1; i >= 0; i--)
                {
                    original[i] = L[idx];
                    idx = lfSpan[idx];
                }
                return new string(original);
            }
            else
            {
                var pool = ArrayPool<int>.Shared;
                int[] lf = pool.Rent(n);
                try
                {
                    Span<int> lfSpan = lf.AsSpan(0, n);
                    Span<int> occ = stackalloc int[4];

                    for (int i = 0; i < n; i++)
                    {
                        int s = map[(byte)L[i]];
                        lfSpan[i] = start[s] + occ[s]++;
                    }

                    var original = new char[n];
                    int idx = primaryIndex;
                    for (int i = n - 1; i >= 0; i--)
                    {
                        original[i] = L[idx];
                        idx = lfSpan[idx];
                    }
                    return new string(original);
                }
                finally
                {
                    pool.Return(lf);
                }
            }
        }

        private readonly struct RotationKeyComparer : IComparer<int>
        {
            private readonly byte[] _mapped;
            private readonly ulong[] _keys;
            private readonly int _n;
            private readonly int _window;
            private readonly int _packLen;

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public RotationKeyComparer(byte[] mapped, ulong[] keys, int n, int window, int packLen)
            {
                _mapped = mapped;
                _keys = keys;
                _n = n;
                _window = window;
                _packLen = packLen;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public int Compare(int a, int b)
            {
                if (a == b) return 0;

                ulong ka = _keys[a];
                ulong kb = _keys[b];
                if (ka < kb) return -1;
                if (ka > kb) return 1;

                int startCompare = Math.Min(_packLen, _window);

                int na = a;
                int nb = b;
                for (int k = 0; k < startCompare; k++)
                {
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                for (int k = startCompare; k < _window; k++)
                {
                    byte ca = _mapped[na];
                    byte cb = _mapped[nb];
                    if (ca != cb) return ca - cb;
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                for (int k = _window; k < _n; k++)
                {
                    byte ca = _mapped[na];
                    byte cb = _mapped[nb];
                    if (ca != cb) return ca - cb;
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                return a - b;
            }
        }
    }
}
