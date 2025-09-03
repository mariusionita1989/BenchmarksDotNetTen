using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class SchindlerTransform
    {
        // Max chars we pack into a single key: 16 * 4 bits = 64 bits
        private const int KeyPackLimit = 16;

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
                // Map 'A'..'P' -> 0..15
                for (int i = 0; i < n; i++)
                    mapped[i] = (byte)(input[i] - 'A');

                // initialize positions
                for (int i = 0; i < n; i++)
                    positions[i] = i;

                // Precompute keys based on the first min(windowSize, KeyPackLimit) chars of each rotation.
                int packLen = Math.Min(windowSize, KeyPackLimit);
                for (int i = 0; i < n; i++)
                {
                    // packLen chars, 4 bits each, MSB-first so comparisons work as integer compare
                    ulong key = 0;
                    int idx = i;
                    for (int k = 0; k < packLen; k++)
                    {
                        key = (key << 4) | (ulong)mapped[idx];
                        if (++idx == n) idx = 0;
                    }

                    // if packLen < KeyPackLimit, shift left so that earlier chars are more significant
                    if (packLen < KeyPackLimit)
                        key <<= (4 * (KeyPackLimit - packLen));
                    keys[i] = key;
                }

                // Sort positions using keys and fallback full-rotation compare only on ties
                var posSpan = positions.AsSpan(0, n);
                var comparer = new RotationKeyComparer(mapped, keys, n, windowSize, packLen);
                posSpan.Sort(comparer);

                // Build output into a char[] (can't capture spans in string.Create state)
                var output = new char[n];
                for (int i = 0; i < n; i++)
                {
                    int pos = positions[i];
                    output[i] = input[pos == 0 ? n - 1 : pos - 1];
                }

                // find primaryIndex (where rotation start pos==0)
                int primaryIndex = -1;
                for (int i = 0; i < n; i++)
                {
                    if (positions[i] == 0) { primaryIndex = i; break; }
                }

                return (new string(output), primaryIndex >= 0 ? primaryIndex : 0);
            }
            finally
            {
                // Return rented arrays (do not clear to save time)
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

            // Map A..P -> 0..15 (256 sized map is okay on stack)
            Span<byte> map = stackalloc byte[256];
            for (int i = 0; i < 16; i++) map['A' + i] = (byte)i;

            Span<int> count = stackalloc int[16];
            for (int i = 0; i < n; i++) count[map[(byte)L[i]]]++;

            Span<int> start = stackalloc int[16];
            int sum = 0;
            for (int i = 0; i < 16; i++)
            {
                start[i] = sum;
                sum += count[i];
            }

            if (n <= 1024)
            {
                // small case: stackalloc LF
                Span<int> lfSpan = stackalloc int[n];
                Span<int> occ = stackalloc int[16];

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
                // large case: rent LF from pool
                var pool = ArrayPool<int>.Shared;
                int[] lf = pool.Rent(n);
                try
                {
                    Span<int> lfSpan = lf.AsSpan(0, n);
                    Span<int> occ = stackalloc int[16];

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

        // comparer that first compares 64-bit precomputed keys, then falls back to full rotation compare if tied
        private readonly struct RotationKeyComparer : IComparer<int>
        {
            private readonly byte[] _mapped;
            private readonly ulong[] _keys;
            private readonly int _n;
            private readonly int _window;
            private readonly int _packLen; // how many chars were packed into keys (<= KeyPackLimit)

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

                // keys tie: must perform the precise rotation comparison starting after the packed prefix
                int startCompare = Math.Min(_packLen, _window);

                int na = a;
                int nb = b;

                // Advance to first compare position
                for (int k = 0; k < startCompare; k++)
                {
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                // If window > packLen, compare remaining window chars first
                for (int k = startCompare; k < _window; k++)
                {
                    byte ca = _mapped[na];
                    byte cb = _mapped[nb];
                    if (ca != cb) return ca - cb;
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                // If still equal on window, compare the rest of rotation (tie-breaker)
                for (int k = _window; k < _n; k++)
                {
                    byte ca = _mapped[na];
                    byte cb = _mapped[nb];
                    if (ca != cb) return ca - cb;
                    if (++na == _n) na = 0;
                    if (++nb == _n) nb = 0;
                }

                // stable fallback
                return a - b;
            }
        }
    }
}
