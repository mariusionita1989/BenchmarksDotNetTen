using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static unsafe class ExtendedShrinkedRLE
    {
        private static readonly ArrayPool<char> CharPool = ArrayPool<char>.Shared;

        // ----------------------------- COMPRESS -----------------------------
        [SkipLocalsInit]
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Compress(ReadOnlySpan<char> input)
        {
            int length = input.Length;
            if (length == 0) return string.Empty;

            char[] output = CharPool.Rent(length << 1); // worst-case allocation
            ref char outRef = ref MemoryMarshal.GetArrayDataReference(output);
            int pos = 0;

            fixed (char* pIn = input)
            {
                char* cur = pIn;
                char* end = pIn + length;
                char current = *cur++;
                int count = 1;

                while (cur < end)
                {
                    char c = *cur++;
                    if (c == current)
                    {
                        count++;
                        // No max limit here — splitting handled in WriteRun
                    }
                    else
                    {
                        pos = WriteRun(ref outRef, pos, current, count);
                        current = c;
                        count = 1;
                    }
                }

                if (count > 0)
                    pos = WriteRun(ref outRef, pos, current, count);
            }

            string result = new string(output, 0, pos);
            CharPool.Return(output);
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int WriteRun(ref char outRef, int pos, char c, int count)
        {
            // Only 'A','B','C','D' runs get compressed
            // Other chars output raw
            if (c < 'A' || c > 'D')
            {
                for (int i = 0; i < count; i++)
                {
                    Unsafe.Add(ref outRef, pos++) = c;
                }
                return pos;
            }

            while (count >= 4)
            {
                pos = WriteCompressed(ref outRef, pos, c, 4);
                count -= 4;
            }

            if (count == 3)
            {
                pos = WriteCompressed(ref outRef, pos, c, 3);
            }
            else if (count == 2)
            {
                pos = WriteCompressed(ref outRef, pos, c, 2);
            }
            else if (count == 1)
            {
                Unsafe.Add(ref outRef, pos++) = c;
            }

            return pos;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int WriteCompressed(ref char outRef, int pos, char c, int count)
        {
            if (count == 2)
            {
                Unsafe.Add(ref outRef, pos++) = c switch
                {
                    'A' => 'E',
                    'B' => 'F',
                    'C' => 'G',
                    'D' => 'H',
                    _ => throw new InvalidOperationException($"Unsupported char for RLE (count=2): {c}")
                };
            }
            else if (count == 3)
            {
                Unsafe.Add(ref outRef, pos++) = c switch
                {
                    'A' => 'I',
                    'B' => 'J',
                    'C' => 'K',
                    'D' => 'L',
                    _ => throw new InvalidOperationException($"Unsupported char for RLE (count=3): {c}")
                };
            }
            else if (count == 4)
            {
                Unsafe.Add(ref outRef, pos++) = c switch
                {
                    'A' => 'M',
                    'B' => 'N',
                    'C' => 'O',
                    'D' => 'P',
                    _ => throw new InvalidOperationException($"Unsupported char for RLE (count=4): {c}")
                };
            }
            else
            {
                throw new InvalidOperationException($"Unsupported count in WriteCompressed: {count}");
            }

            return pos;
        }

        // ----------------------------- DECOMPRESS -----------------------------
        [SkipLocalsInit]
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Decompress(ReadOnlySpan<char> input)
        {
            int len = input.Length;
            if (len == 0) return string.Empty;

            char[] output = CharPool.Rent(len << 2); // worst-case expansion
            ref char outRef = ref MemoryMarshal.GetArrayDataReference(output);
            int pos = 0;

            fixed (char* pIn = input)
            {
                char* cur = pIn;
                char* end = pIn + len;

                while (cur < end)
                {
                    char symbol = *cur++;

                    if (symbol >= 'E' && symbol <= 'P')
                    {
                        (char ch, int count) = symbol switch
                        {
                            'E' => ('A', 2),
                            'F' => ('B', 2),
                            'G' => ('C', 2),
                            'H' => ('D', 2),
                            'I' => ('A', 3),
                            'J' => ('B', 3),
                            'K' => ('C', 3),
                            'L' => ('D', 3),
                            'M' => ('A', 4),
                            'N' => ('B', 4),
                            'O' => ('C', 4),
                            'P' => ('D', 4),
                            _ => throw new InvalidOperationException("Unexpected RLE symbol")
                        };

                        for (int i = 0; i < count; i++)
                            Unsafe.Add(ref outRef, pos++) = ch;
                    }
                    else
                    {
                        Unsafe.Add(ref outRef, pos++) = symbol;
                    }
                }
            }

            string result = new string(output, 0, pos);
            CharPool.Return(output);
            return result;
        }
    }
}
