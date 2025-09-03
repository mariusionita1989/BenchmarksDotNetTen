using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static unsafe class RLE
    {
        private const int MaxChunk = 16;
        private static readonly ArrayPool<byte> BytePool = ArrayPool<byte>.Shared;
        private static readonly ArrayPool<char> CharPool = ArrayPool<char>.Shared;

        // ----------------------------- COMPRESS -----------------------------
        [SkipLocalsInit]
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static byte[] Compress(ReadOnlySpan<char> input)
        {
            int length = input.Length;
            if (length == 0) return Array.Empty<byte>();

            // Max possible compressed size == input length (worst case: alternating chars)
            byte[] output = BytePool.Rent(length);
            ref byte outRef = ref output[0];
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
                        if (count == MaxChunk)
                        {
                            Unsafe.Add(ref outRef, pos++) = (byte)(((current - 'A') << 4) | (MaxChunk - 1));
                            count = 0;
                        }
                    }
                    else
                    {
                        Unsafe.Add(ref outRef, pos++) = (byte)(((current - 'A') << 4) | (count - 1));
                        current = c;
                        count = 1;
                    }
                }

                if (count > 0)
                    Unsafe.Add(ref outRef, pos++) = (byte)(((current - 'A') << 4) | (count - 1));
            }

            var result = new byte[pos];
            Unsafe.CopyBlockUnaligned(
                ref result[0],
                ref outRef,
                (uint)pos
            );
            BytePool.Return(output);
            return result;
        }

        // ----------------------------- DECOMPRESS -----------------------------
        [SkipLocalsInit]
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Decompress(ReadOnlySpan<byte> input)
        {
            int len = input.Length;
            if (len == 0) return string.Empty;

            // Max expansion = len * MaxChunk
            int maxLen = len << 4;
            char[] output = CharPool.Rent(maxLen);
            ref char outRef = ref output[0];
            int pos = 0;

            fixed (byte* pIn = input)
            {
                byte* cur = pIn;
                byte* end = pIn + len;

                while (cur < end)
                {
                    byte packed = *cur++;
                    char c = (char)('A' + (packed >> 4));
                    int count = (packed & 0x0F) + 1;

                    // Write repeated chars
                    for (int i = 0; i < count; i++)
                        Unsafe.Add(ref outRef, pos + i) = c;

                    pos += count;
                }
            }

            string result = new string(output, 0, pos);
            CharPool.Return(output);
            return result;
        }

        // ----------------------------- CONVERT TO SYMBOL -----------------------------
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe string ToSymbolString(ReadOnlySpan<byte> encoded)
        {
            int totalSymbols = encoded.Length << 1;
            string result = new string('\0', totalSymbols);

            fixed (char* pSymbols = result)
            fixed (byte* pEncoded = encoded)
            {
                char* pDest = pSymbols;
                byte* pSrc = pEncoded;
                byte* pEnd = pSrc + encoded.Length;

                const int charA = 'A';

                while (pSrc < pEnd)
                {
                    byte currentByte = *pSrc++;
                    *pDest++ = (char)(charA + (currentByte >> 4));
                    *pDest++ = (char)(charA + (currentByte & 0x0F));
                }
            }

            return result;
        }
    }
}
