using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static unsafe class ShrinkedBWT
    {
        private const int StackallocThreshold = 256;
        private const int MaxCharValue = 256;
        private const int SimdThreshold = 16;
        private const string IndexAlphabet = "ABCD"; // Base-4 using chars A-D
        private const int EncodedIndexLength = 12;   // 24 bits / 2 bits per char

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Compress(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty)
                return new string('A', EncodedIndexLength); // Index = 0, empty BWT

            int length = input.Length;
            int[] indices = ArrayPool<int>.Shared.Rent(length);
            char[]? doubledArray = null;
            char[]? resultBuffer = null;

            try
            {
                // init indices
                for (int i = 0; i < length; i++)
                    indices[i] = i;

                int doubledLength = length << 1;

                Span<char> doubled = doubledLength <= StackallocThreshold
                    ? stackalloc char[doubledLength]
                    : (doubledArray = ArrayPool<char>.Shared.Rent(doubledLength));

                // Fast block copy: copy input to doubled[0..length] and again to doubled[length..]
                fixed (char* dst = doubled)
                fixed (char* src = &MemoryMarshal.GetReference(input))
                {
                    uint byteCount = (uint)(length * sizeof(char));
                    Unsafe.CopyBlockUnaligned((byte*)dst, (byte*)src, byteCount);
                    Unsafe.CopyBlockUnaligned((byte*)(dst + length), (byte*)src, byteCount);
                }

                fixed (char* doubledPtr = doubled)
                {
                    var comparer = new RotationComparer(doubledPtr, length);
                    MemoryExtensions.Sort(indices.AsSpan(0, length), comparer);
                }

                int index = 0;
                Span<char> transformed = length <= StackallocThreshold
                    ? stackalloc char[length]
                    : (resultBuffer = ArrayPool<char>.Shared.Rent(length));

                for (int i = 0; i < length; i++)
                {
                    int pos = indices[i];
                    transformed[i] = doubled[pos + length - 1];
                    if (pos == 0) index = i;
                }

                string encodedIndex = EncodeIndex(index);
                string bwt = length <= StackallocThreshold
                    ? new string(transformed)
                    : new string(transformed[..length]);

                return encodedIndex + bwt;
            }
            finally
            {
                ArrayPool<int>.Shared.Return(indices);
                if (doubledArray != null) ArrayPool<char>.Shared.Return(doubledArray);
                if (resultBuffer != null) ArrayPool<char>.Shared.Return(resultBuffer);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Decompress(ReadOnlySpan<char> input)
        {
            if (input.Length < EncodedIndexLength)
                throw new ArgumentException("Invalid BWT input: too short to contain encoded index.", nameof(input));

            int index = DecodeIndex(input[..EncodedIndexLength]);
            ReadOnlySpan<char> transformed = input[EncodedIndexLength..];

            if (transformed.IsEmpty)
                return string.Empty;

            int length = transformed.Length;

            // choose ushort for memory savings if possible
            ushort[]? ranksArrayU = null;
            ushort[]? nextArrayU = null;
            int[]? ranksArrayI = null;
            int[]? nextArrayI = null;
            char[]? buffer = null;

            bool useUShort = length <= ushort.MaxValue;

            try
            {
                Span<int> count = stackalloc int[MaxCharValue];
                Span<int> startPos = stackalloc int[MaxCharValue];

                // ensure counts are zeroed (stackalloc spans are zeroed by default, but Clear is cheap and explicit)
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

                    fixed (char* transformedPtr = transformed)
                    {
                        // compute ranks
                        for (int i = 0; i < length; i++)
                        {
                            ushort c = (ushort)transformedPtr[i];
                            ranks[i] = (ushort)count[c]++;
                        }

                        // compute start positions
                        int sum = 0;
                        for (int i = 0; i < MaxCharValue; i++)
                        {
                            int temp = count[i];
                            startPos[i] = sum;
                            sum += temp;
                        }

                        // compute next
                        for (int i = 0; i < length; i++)
                        {
                            ushort c = (ushort)transformed[i];
                            next[i] = (ushort)(startPos[c] + ranks[i]);
                        }
                    }

                    Span<char> output = length <= StackallocThreshold
                        ? stackalloc char[length]
                        : (buffer = ArrayPool<char>.Shared.Rent(length));

                    int ptr = index;
                    for (int i = length - 1; i >= 0; i--)
                    {
                        output[i] = transformed[ptr];
                        ptr = next[ptr];
                    }

                    return length <= StackallocThreshold
                        ? new string(output)
                        : new string(output[..length]);
                }
                else
                {
                    Span<int> ranks = length <= StackallocThreshold
                        ? stackalloc int[length]
                        : (ranksArrayI = ArrayPool<int>.Shared.Rent(length));

                    Span<int> next = length <= StackallocThreshold
                        ? stackalloc int[length]
                        : (nextArrayI = ArrayPool<int>.Shared.Rent(length));

                    fixed (char* transformedPtr = transformed)
                    {
                        // compute ranks
                        for (int i = 0; i < length; i++)
                            ranks[i] = count[transformedPtr[i]]++;

                        // compute start positions
                        int sum = 0;
                        for (int i = 0; i < MaxCharValue; i++)
                        {
                            int temp = count[i];
                            startPos[i] = sum;
                            sum += temp;
                        }

                        // compute next
                        for (int i = 0; i < length; i++)
                            next[i] = startPos[transformedPtr[i]] + ranks[i];
                    }

                    Span<char> output = length <= StackallocThreshold
                        ? stackalloc char[length]
                        : (buffer = ArrayPool<char>.Shared.Rent(length));

                    int ptr = index;
                    for (int i = length - 1; i >= 0; i--)
                    {
                        output[i] = transformed[ptr];
                        ptr = next[ptr];
                    }

                    return length <= StackallocThreshold
                        ? new string(output)
                        : new string(output[..length]);
                }
            }
            finally
            {
                if (ranksArrayU != null) ArrayPool<ushort>.Shared.Return(ranksArrayU);
                if (nextArrayU != null) ArrayPool<ushort>.Shared.Return(nextArrayU);
                if (ranksArrayI != null) ArrayPool<int>.Shared.Return(ranksArrayI);
                if (nextArrayI != null) ArrayPool<int>.Shared.Return(nextArrayI);
                if (buffer != null) ArrayPool<char>.Shared.Return(buffer);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static string EncodeIndex(int index)
        {
            Span<char> chars = stackalloc char[EncodedIndexLength];
            // Encode 24-bit index as 12 base-4 digits using A-D alphabet (2 bits each).
            for (int i = EncodedIndexLength - 1; i >= 0; i--)
            {
                chars[i] = IndexAlphabet[index & 0b11]; // lowest 2 bits
                index >>= 2;
            }
            return new string(chars);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int DecodeIndex(ReadOnlySpan<char> span)
        {
            if (span.Length != EncodedIndexLength)
                throw new ArgumentException("Invalid encoded index length.");

            int result = 0;
            for (int i = 0; i < EncodedIndexLength; i++)
            {
                int val = span[i] - 'A';
                if ((uint)val >= 4)
                    throw new ArgumentException("Invalid character in encoded index.");
                result = (result << 2) | val;
            }
            return result;
        }

        private sealed unsafe class RotationComparer : IComparer<int>
        {
            private readonly char* _doubled;
            private readonly int _length;

            public RotationComparer(char* doubled, int length)
            {
                _doubled = doubled;
                _length = length;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public int Compare(int x, int y)
            {
                // short strings: scalar path is fastest
                if (_length < SimdThreshold || !Vector.IsHardwareAccelerated)
                    return CompareScalar(x, y);

                return CompareSimd(x, y);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            private int CompareSimd(int x, int y)
            {
                char* px = _doubled + x;
                char* py = _doubled + y;
                int remaining = _length;
                int vectorSize = Vector<ushort>.Count;

                // Process vector-sized chunks
                while (remaining >= vectorSize)
                {
                    Vector<ushort> vx = Unsafe.ReadUnaligned<Vector<ushort>>(px);
                    Vector<ushort> vy = Unsafe.ReadUnaligned<Vector<ushort>>(py);

                    if (!Vector.EqualsAll(vx, vy))
                    {
                        // fallback to element-wise scan to find mismatch in this vector block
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

                // tail scalar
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
                char* px = _doubled + x;
                char* py = _doubled + y;
                char* end = px + _length;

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
