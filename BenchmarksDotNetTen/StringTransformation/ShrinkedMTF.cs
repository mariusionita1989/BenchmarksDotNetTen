using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class ShrinkedMTF
    {
        private const int AlphabetSize = 4; // Only A-D
        private const int BitsPerSymbol = 2; // log2(4)
        private static readonly char[] InitialAlphabet = ['A', 'B', 'C', 'D'];

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe byte[] Encode(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty) return Array.Empty<byte>();

            Span<char> alphabet = stackalloc char[AlphabetSize];
            InitialAlphabet.AsSpan().CopyTo(alphabet);

            int totalOutputBytes = ((input.Length << 1) + 7) >> 3;
            byte[] output = new byte[totalOutputBytes];

            fixed (byte* outputPtr = output)
            fixed (char* inputPtr = input)
            {
                byte* outPtr = outputPtr;
                ulong accumulator = 0;
                int bitsFilled = 0;

                for (int i = 0; i < input.Length; i++)
                {
                    char c = inputPtr[i];
                    int index =
                        alphabet[0] == c ? 0 :
                        alphabet[1] == c ? 1 :
                        alphabet[2] == c ? 2 : 3;

                    // Add index to accumulator
                    accumulator |= ((ulong)index << bitsFilled);
                    bitsFilled += BitsPerSymbol;

                    // Branchless move-to-front
                    if (index != 0)
                    {
                        char temp = alphabet[index];
                        for (int j = index; j > 0; j--)
                            alphabet[j] = alphabet[j - 1];
                        alphabet[0] = temp;
                    }

                    // Flush complete bytes
                    while (bitsFilled >= 8)
                    {
                        *outPtr++ = (byte)(accumulator & 0xFF);
                        accumulator >>= 8;
                        bitsFilled -= 8;
                    }
                }

                // Flush remaining bits
                if (bitsFilled > 0) *outPtr++ = (byte)(accumulator & 0xFF);
            }

            return output;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe string Decode(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty) return string.Empty;

            Span<char> alphabet = stackalloc char[AlphabetSize];
            InitialAlphabet.AsSpan().CopyTo(alphabet);

            int originalLength = input.Length << 2; // 4 symbols per byte
            char[] arrayPool = ArrayPool<char>.Shared.Rent(originalLength);
            Span<char> output = arrayPool.AsSpan(0, originalLength);

            try
            {
                fixed (byte* inputPtr = input)
                fixed (char* outputPtr = output)
                {
                    byte* currentInput = inputPtr;
                    char* currentOutput = outputPtr;

                    int totalBits = originalLength << 1;
                    int bitsRead = 0;
                    ulong buffer = 0;
                    int availableBits = 0;

                    while (bitsRead < totalBits)
                    {
                        if (availableBits < BitsPerSymbol)
                        {
                            buffer |= ((ulong)(*currentInput++)) << availableBits;
                            availableBits += 8;
                        }

                        int index = (int)(buffer & 0b11);
                        buffer >>= BitsPerSymbol;
                        availableBits -= BitsPerSymbol;
                        bitsRead += BitsPerSymbol;

                        *currentOutput++ = alphabet[index];

                        // Branchless move-to-front
                        if (index != 0)
                        {
                            char temp = alphabet[index];
                            for (int j = index; j > 0; j--)
                                alphabet[j] = alphabet[j - 1];
                            alphabet[0] = temp;
                        }
                    }
                }

                return new string(output);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(arrayPool);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe string ToSymbolString(ReadOnlySpan<byte> encoded)
        {
            if (encoded.IsEmpty) return string.Empty;

            int totalSymbols = encoded.Length << 2; // 4 symbols per byte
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
                    byte b = *pSrc++;
                    *pDest++ = (char)(charA + (b & 0b11));
                    *pDest++ = (char)(charA + ((b >> 2) & 0b11));
                    *pDest++ = (char)(charA + ((b >> 4) & 0b11));
                    *pDest++ = (char)(charA + ((b >> 6) & 0b11));
                }
            }

            return result;
        }
    }
}
