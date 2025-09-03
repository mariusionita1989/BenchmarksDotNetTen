using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static unsafe class BWTBytes
    {
        private const int StackallocThreshold = 256;
        private const int MaxByteValue = 256;
        private const int SimdThreshold = 16;

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static byte[] Compress(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty)
                return new byte[3]; // index=0, empty BWT

            int length = input.Length;
            int[] indices = ArrayPool<int>.Shared.Rent(length);
            byte[]? doubledArray = null;
            byte[]? resultBuffer = null;

            try
            {
                for (int i = 0; i < length; i++)
                    indices[i] = i;

                int doubledLength = length << 1;

                Span<byte> doubled = doubledLength <= StackallocThreshold
                    ? stackalloc byte[doubledLength]
                    : (doubledArray = ArrayPool<byte>.Shared.Rent(doubledLength));

                fixed (byte* dst = doubled)
                fixed (byte* src = &MemoryMarshal.GetReference(input))
                {
                    Unsafe.CopyBlockUnaligned(dst, src, (uint)length);
                    Unsafe.CopyBlockUnaligned(dst + length, src, (uint)length);
                }

                fixed (byte* doubledPtr = doubled)
                {
                    var comparer = new RotationComparer(doubledPtr, length);
                    MemoryExtensions.Sort(indices.AsSpan(0, length), comparer);
                }

                int index = 0;
                Span<byte> transformed = length <= StackallocThreshold
                    ? stackalloc byte[length]
                    : (resultBuffer = ArrayPool<byte>.Shared.Rent(length));

                for (int i = 0; i < length; i++)
                {
                    int pos = indices[i];
                    transformed[i] = doubled[pos + length - 1];
                    if (pos == 0) index = i;
                }

                // Allocate final output: 3 bytes for index + BWT data
                byte[] output = new byte[3 + length];
                EncodeIndex(index, output);

                transformed[..length].CopyTo(output.AsSpan(3));
                return output;
            }
            finally
            {
                ArrayPool<int>.Shared.Return(indices);
                if (doubledArray != null) ArrayPool<byte>.Shared.Return(doubledArray);
                if (resultBuffer != null) ArrayPool<byte>.Shared.Return(resultBuffer);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static byte[] Decompress(ReadOnlySpan<byte> input)
        {
            if (input.Length < 3)
                throw new ArgumentException("Invalid BWT input: missing encoded index.", nameof(input));

            int index = DecodeIndex(input);
            ReadOnlySpan<byte> transformed = input[3..];

            if (transformed.IsEmpty)
                return Array.Empty<byte>();

            int length = transformed.Length;

            ushort[]? ranksArrayU = null;
            ushort[]? nextArrayU = null;
            int[]? ranksArrayI = null;
            int[]? nextArrayI = null;
            byte[]? buffer = null;

            bool useUShort = length <= ushort.MaxValue;

            try
            {
                Span<int> count = stackalloc int[MaxByteValue];
                Span<int> startPos = stackalloc int[MaxByteValue];
                count.Clear();
                startPos.Clear();

                if (useUShort)
                {
                    Span<ushort> ranks = length <= StackallocThreshold
                        ? stackalloc ushort[length]
                        : (ranksArrayU = ArrayPool<ushort>.Shared.Rent(length));

                    Span<ushort> next = length <= StackallocThreshold
                        ? stackalloc ushort[length]
                        : (nextArrayU = ArrayPool<ushort>.Shared.Rent(length));

                    fixed (byte* transformedPtr = transformed)
                    {
                        for (int i = 0; i < length; i++)
                        {
                            byte c = transformedPtr[i];
                            ranks[i] = (ushort)count[c]++;
                        }

                        int sum = 0;
                        for (int i = 0; i < MaxByteValue; i++)
                        {
                            int temp = count[i];
                            startPos[i] = sum;
                            sum += temp;
                        }

                        for (int i = 0; i < length; i++)
                        {
                            byte c = transformed[i];
                            next[i] = (ushort)(startPos[c] + ranks[i]);
                        }
                    }

                    Span<byte> output = length <= StackallocThreshold
                        ? stackalloc byte[length]
                        : (buffer = ArrayPool<byte>.Shared.Rent(length));

                    int ptr = index;
                    for (int i = length - 1; i >= 0; i--)
                    {
                        output[i] = transformed[ptr];
                        ptr = next[ptr];
                    }

                    return output[..length].ToArray();
                }
                else
                {
                    Span<int> ranks = length <= StackallocThreshold
                        ? stackalloc int[length]
                        : (ranksArrayI = ArrayPool<int>.Shared.Rent(length));

                    Span<int> next = length <= StackallocThreshold
                        ? stackalloc int[length]
                        : (nextArrayI = ArrayPool<int>.Shared.Rent(length));

                    fixed (byte* transformedPtr = transformed)
                    {
                        for (int i = 0; i < length; i++)
                            ranks[i] = count[transformedPtr[i]]++;

                        int sum = 0;
                        for (int i = 0; i < MaxByteValue; i++)
                        {
                            int temp = count[i];
                            startPos[i] = sum;
                            sum += temp;
                        }

                        for (int i = 0; i < length; i++)
                            next[i] = startPos[transformedPtr[i]] + ranks[i];
                    }

                    Span<byte> output = length <= StackallocThreshold
                        ? stackalloc byte[length]
                        : (buffer = ArrayPool<byte>.Shared.Rent(length));

                    int ptr = index;
                    for (int i = length - 1; i >= 0; i--)
                    {
                        output[i] = transformed[ptr];
                        ptr = next[ptr];
                    }

                    return output[..length].ToArray();
                }
            }
            finally
            {
                if (ranksArrayU != null) ArrayPool<ushort>.Shared.Return(ranksArrayU);
                if (nextArrayU != null) ArrayPool<ushort>.Shared.Return(nextArrayU);
                if (ranksArrayI != null) ArrayPool<int>.Shared.Return(ranksArrayI);
                if (nextArrayI != null) ArrayPool<int>.Shared.Return(nextArrayI);
                if (buffer != null) ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void EncodeIndex(int index, Span<byte> output)
        {
            output[0] = (byte)((index >> 16) & 0xFF);
            output[1] = (byte)((index >> 8) & 0xFF);
            output[2] = (byte)(index & 0xFF);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int DecodeIndex(ReadOnlySpan<byte> input)
        {
            return (input[0] << 16) | (input[1] << 8) | input[2];
        }

        private sealed unsafe class RotationComparer : IComparer<int>
        {
            private readonly byte* _doubled;
            private readonly int _length;

            public RotationComparer(byte* doubled, int length)
            {
                _doubled = doubled;
                _length = length;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public int Compare(int x, int y)
            {
                if (_length < SimdThreshold || !Vector.IsHardwareAccelerated)
                    return CompareScalar(x, y);
                return CompareSimd(x, y);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            private int CompareSimd(int x, int y)
            {
                byte* px = _doubled + x;
                byte* py = _doubled + y;
                int remaining = _length;
                int vectorSize = Vector<byte>.Count;

                while (remaining >= vectorSize)
                {
                    Vector<byte> vx = Unsafe.ReadUnaligned<Vector<byte>>(px);
                    Vector<byte> vy = Unsafe.ReadUnaligned<Vector<byte>>(py);

                    if (!Vector.EqualsAll(vx, vy))
                    {
                        for (int i = 0; i < vectorSize; i++)
                        {
                            int diff = px[i] - py[i];
                            if (diff != 0) return diff;
                        }
                    }

                    px += vectorSize;
                    py += vectorSize;
                    remaining -= vectorSize;
                }

                for (int i = 0; i < remaining; i++)
                {
                    int diff = px[i] - py[i];
                    if (diff != 0) return diff;
                }

                return 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            private int CompareScalar(int x, int y)
            {
                byte* px = _doubled + x;
                byte* py = _doubled + y;
                byte* end = px + _length;

                while (px < end)
                {
                    int diff = *px - *py;
                    if (diff != 0)
                        return diff;
                    px++;
                    py++;
                }
                return 0;
            }
        }
    }
}
