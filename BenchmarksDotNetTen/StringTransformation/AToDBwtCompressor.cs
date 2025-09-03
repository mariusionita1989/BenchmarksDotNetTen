using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static unsafe class AToDBwtCompressor
    {
        private const int StackallocThreshold = 256;
        private const int MaxCharValue = 256;
        private const int SimdThreshold = 16;
        private const string IndexAlphabet = "ABCD"; // Base-4

        private static readonly StringBuilder LogBuilder = new StringBuilder();

        private static void Log(string msg) => LogBuilder.AppendLine(msg);
        private static void FlushLog(string path = "bwt_log.txt") => File.WriteAllText(path, LogBuilder.ToString());

        // =================== COMPRESS ===================
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Compress(ReadOnlySpan<char> input)
        {
            Log("=== Compression Start ===");

            int length = input.Length;
            if (length == 0)
            {
                Log("Input empty, returning default BWT.");
                FlushLog();
                return new string('A', 12);
            }

            int[] indices = ArrayPool<int>.Shared.Rent(length);
            char[]? outputArray = null;

            try
            {
                for (int i = 0; i < length; i++)
                    indices[i] = i;

                Log($"Input length: {length}");

                fixed (char* ptr = &MemoryMarshal.GetReference(input))
                {
                    var comparer = new RotationComparer(ptr, length, Log);
                    MemoryExtensions.Sort(indices.AsSpan(0, length), comparer);
                }

                Span<char> output = length <= StackallocThreshold
                    ? stackalloc char[length]
                    : (outputArray = ArrayPool<char>.Shared.Rent(length));

                int originalIndex = 0;
                for (int i = 0; i < length; i++)
                {
                    int pos = indices[i];
                    output[i] = input[(pos + length - 1) % length];
                    Log($"BWT[{i}] = '{output[i]}', rotation index = {pos}");
                    if (pos == 0) originalIndex = i;
                }

                string encodedIndex = EncodeIndex(originalIndex, Log);
                string bwt = length <= StackallocThreshold ? new string(output) : new string(output[..length]);
                Log("=== Compression Finished ===");
                FlushLog();
                return encodedIndex + bwt;
            }
            finally
            {
                ArrayPool<int>.Shared.Return(indices);
                if (outputArray != null) ArrayPool<char>.Shared.Return(outputArray);
            }
        }

        // =================== DECOMPRESS ===================
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Decompress(ReadOnlySpan<char> input)
        {
            Log("=== Decompression Start ===");

            if (input.Length < 12) throw new ArgumentException("Invalid BWT input.");

            int index = DecodeIndex(input[..12], Log);
            ReadOnlySpan<char> bwt = input[12..];

            int length = bwt.Length;
            if (length == 0)
            {
                Log("Transformed part empty, returning empty string.");
                FlushLog();
                return string.Empty;
            }

            Span<int> count = stackalloc int[MaxCharValue];
            Span<int> startPos = stackalloc int[MaxCharValue];

            int[]? ranksArray = null;
            int[]? nextArray = null;
            char[]? outputArray = null;

            Span<int> ranks = length <= StackallocThreshold
                ? stackalloc int[length]
                : (ranksArray = ArrayPool<int>.Shared.Rent(length));

            Span<int> next = length <= StackallocThreshold
                ? stackalloc int[length]
                : (nextArray = ArrayPool<int>.Shared.Rent(length));

            Span<char> output = length <= StackallocThreshold
                ? stackalloc char[length]
                : (outputArray = ArrayPool<char>.Shared.Rent(length));

            try
            {
                // Count characters
                for (int i = 0; i < length; i++)
                    count[bwt[i]]++;

                // Start positions
                int sum = 0;
                for (int i = 0; i < MaxCharValue; i++)
                {
                    int c = count[i];
                    startPos[i] = sum;
                    sum += c;
                    count[i] = 0; // reuse as rank counter
                }

                // Ranks and next array
                for (int i = 0; i < length; i++)
                {
                    int c = bwt[i];
                    ranks[i] = count[c]++;
                    next[i] = startPos[c] + ranks[i];
                    Log($"Next[{i}] = {next[i]}, char = '{bwt[i]}', rank = {ranks[i]}");
                }

                int ptr = index;
                for (int i = length - 1; i >= 0; i--)
                {
                    output[i] = bwt[ptr];
                    Log($"Output[{i}] = '{output[i]}', ptr = {ptr}");
                    ptr = next[ptr];
                }

                Log("=== Decompression Finished ===");
                FlushLog();
                return length <= StackallocThreshold ? new string(output) : new string(outputArray);
            }
            finally
            {
                if (ranksArray != null) ArrayPool<int>.Shared.Return(ranksArray);
                if (nextArray != null) ArrayPool<int>.Shared.Return(nextArray);
                if (outputArray != null) ArrayPool<char>.Shared.Return(outputArray);
            }
        }

        // =================== INDEX ENCODING ===================
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static string EncodeIndex(int index, Action<string>? log = null)
        {
            Span<char> chars = stackalloc char[12];
            for (int i = 11; i >= 0; i--)
                chars[i] = IndexAlphabet[(index >> (2 * (11 - i))) & 3];
            log?.Invoke($"Encoded index: {new string(chars)}");
            return new string(chars);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int DecodeIndex(ReadOnlySpan<char> span, Action<string>? log = null)
        {
            int result = 0;
            for (int i = 0; i < 12; i++)
            {
                int val = span[i] - 'A';
                if ((uint)val >= 4) throw new ArgumentException("Invalid encoded index");
                result = (result << 2) | val;
            }
            log?.Invoke($"Decoded index: {result}");
            return result;
        }

        // =================== ROTATION COMPARER ===================
        private sealed unsafe class RotationComparer : IComparer<int>
        {
            private readonly char* _ptr;
            private readonly int _length;
            private readonly Action<string>? _log;

            public RotationComparer(char* ptr, int length, Action<string>? log = null)
            {
                _ptr = ptr;
                _length = length;
                _log = log;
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
                int remaining = _length;
                int vectorSize = Vector<ushort>.Count;
                while (remaining >= vectorSize)
                {
                    Vector<ushort> vx = Unsafe.ReadUnaligned<Vector<ushort>>((byte*)(_ptr + x));
                    Vector<ushort> vy = Unsafe.ReadUnaligned<Vector<ushort>>((byte*)(_ptr + y));
                    if (!Vector.EqualsAll(vx, vy))
                    {
                        for (int i = 0; i < vectorSize; i++)
                        {
                            int diff = _ptr[(x + i) % _length] - _ptr[(y + i) % _length];
                            if (diff != 0)
                            {
                                _log?.Invoke($"CompareSimd mismatch at {i}: '{_ptr[(x + i) % _length]}' vs '{_ptr[(y + i) % _length]}'");
                                return diff;
                            }
                        }
                    }
                    x += vectorSize;
                    y += vectorSize;
                    remaining -= vectorSize;
                }

                for (int i = 0; i < remaining; i++)
                {
                    int diff = _ptr[(x + i) % _length] - _ptr[(y + i) % _length];
                    if (diff != 0) return diff;
                }

                return 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            private int CompareScalar(int x, int y)
            {
                for (int i = 0; i < _length; i++)
                {
                    int diff = _ptr[(x + i) % _length] - _ptr[(y + i) % _length];
                    if (diff != 0) return diff;
                }
                return 0;
            }
        }
    }
}
