using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class BinarySchindlerTransform
    {
        private const int KeyPackLimit = 64; // 1 bit per char, 64 chars max per ulong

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
                // Map '0' -> 0, '1' -> 1
                for (int i = 0; i < n; i++)
                    mapped[i] = (byte)(input[i] - '0');

                for (int i = 0; i < n; i++)
                    positions[i] = i;

                int packLen = Math.Min(windowSize, KeyPackLimit);
                for (int i = 0; i < n; i++)
                {
                    ulong key = 0;
                    int idx = i;
                    for (int k = 0; k < packLen; k++)
                    {
                        key = (key << 1) | (ulong)mapped[idx]; // 1 bit per char
                        if (++idx == n) idx = 0;
                    }

                    if (packLen < KeyPackLimit)
                        key <<= (KeyPackLimit - packLen); // align MSB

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

            Span<byte> map = stackalloc byte[256];
            map['0'] = 0;
            map['1'] = 1;

            Span<int> count = stackalloc int[2];
            for (int i = 0; i < n; i++) count[map[(byte)L[i]]]++;

            Span<int> start = stackalloc int[2];
            int sum = 0;
            for (int i = 0; i < 2; i++)
            {
                start[i] = sum;
                sum += count[i];
            }

            Span<int> lfSpan = n <= 1024 ? stackalloc int[n] : new int[n];
            Span<int> occ = stackalloc int[2];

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
