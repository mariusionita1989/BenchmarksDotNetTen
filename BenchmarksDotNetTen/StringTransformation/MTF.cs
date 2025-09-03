using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringTransformation
{
    public static class MTF
    {
        private const int AlphabetSize = 16; // Must be power of 2 for bitwise optimizations
        private static readonly char[] InitialAlphabet = ['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P'];

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe byte[] Encode(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty)
                return Array.Empty<byte>();

            Span<char> alphabet = stackalloc char[AlphabetSize];
            InitialAlphabet.AsSpan().CopyTo(alphabet);
            int totalOutputBytes = ((input.Length << 2) + 7) >> 3;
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
                    int index = 0;

                    // Optimized search with early exits
                    if (alphabet[0] == c) index = 0;
                    else if (alphabet[1] == c) index = 1;
                    else if (alphabet[2] == c) index = 2;
                    else if (alphabet[3] == c) index = 3;
                    else if (alphabet[4] == c) index = 4;
                    else if (alphabet[5] == c) index = 5;
                    else if (alphabet[6] == c) index = 6;
                    else if (alphabet[7] == c) index = 7;
                    else if (alphabet[8] == c) index = 8;
                    else if (alphabet[9] == c) index = 9;
                    else if (alphabet[10] == c) index = 10;
                    else if (alphabet[11] == c) index = 11;
                    else if (alphabet[12] == c) index = 12;
                    else if (alphabet[13] == c) index = 13;
                    else if (alphabet[14] == c) index = 14;
                    else index = 15;

                    // Add index to accumulator
                    accumulator |= ((ulong)index << bitsFilled);
                    bitsFilled += 4;

                    // Optimized move-to-front with switch expression
                    if (index != 0)
                    {
                        char temp = alphabet[index];
                        switch (index)
                        {
                            case 1:
                                alphabet[1] = alphabet[0];
                                break;
                            case 2:
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 3:
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 4:
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 5:
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 6:
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 7:
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 8:
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 9:
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 10:
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 11:
                                alphabet[11] = alphabet[10];
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 12:
                                alphabet[12] = alphabet[11];
                                alphabet[11] = alphabet[10];
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 13:
                                alphabet[13] = alphabet[12];
                                alphabet[12] = alphabet[11];
                                alphabet[11] = alphabet[10];
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 14:
                                alphabet[14] = alphabet[13];
                                alphabet[13] = alphabet[12];
                                alphabet[12] = alphabet[11];
                                alphabet[11] = alphabet[10];
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                            case 15:
                                alphabet[15] = alphabet[14];
                                alphabet[14] = alphabet[13];
                                alphabet[13] = alphabet[12];
                                alphabet[12] = alphabet[11];
                                alphabet[11] = alphabet[10];
                                alphabet[10] = alphabet[9];
                                alphabet[9] = alphabet[8];
                                alphabet[8] = alphabet[7];
                                alphabet[7] = alphabet[6];
                                alphabet[6] = alphabet[5];
                                alphabet[5] = alphabet[4];
                                alphabet[4] = alphabet[3];
                                alphabet[3] = alphabet[2];
                                alphabet[2] = alphabet[1];
                                alphabet[1] = alphabet[0];
                                break;
                        }
                        alphabet[0] = temp;
                    }

                    // Flush complete bytes using bitwise operations
                    while (bitsFilled >= 8)
                    {
                        *outPtr++ = (byte)(accumulator & 0xFF);
                        accumulator >>= 8;
                        bitsFilled -= 8;
                    }
                }

                // Flush remaining bits
                if (bitsFilled > 0)
                {
                    *outPtr++ = (byte)(accumulator & 0xFF);
                }
            }

            return output;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static unsafe string Decode(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty)
                return string.Empty;

            Span<char> alphabet = stackalloc char[AlphabetSize];
            InitialAlphabet.AsSpan().CopyTo(alphabet);

            // Calculate original length from input size (4 bits per character)
            int originalLength = (input.Length << 3) / 4;
            char[] arrayPool = ArrayPool<char>.Shared.Rent(originalLength);
            Span<char> output = arrayPool.AsSpan(0, originalLength);

            try
            {
                fixed (byte* inputPtr = input)
                fixed (char* outputPtr = output)
                {
                    byte* currentInput = inputPtr;
                    char* currentOutput = outputPtr;

                    int totalBits = originalLength << 2;
                    int bitsRead = 0;
                    ulong buffer = 0;
                    int availableBits = 0;

                    while (bitsRead < totalBits)
                    {
                        if (availableBits < 4)
                        {
                            buffer |= ((ulong)(*currentInput++)) << availableBits;
                            availableBits += 8;
                        }

                        int index = (int)(buffer & 0b1111);
                        buffer >>= 4;
                        availableBits -= 4;
                        bitsRead += 4;

                        *currentOutput++ = alphabet[index];

                        if (index != 0)
                        {
                            char temp = alphabet[index];
                            // Same optimized move-to-front as in Encode
                            switch (index)
                            {
                                case 1: alphabet[1] = alphabet[0]; break;
                                case 2: alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 3: alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 4: alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 5: alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 6: alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 7: alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 8: alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 9: alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 10: alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 11: alphabet[11] = alphabet[10]; alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 12: alphabet[12] = alphabet[11]; alphabet[11] = alphabet[10]; alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 13: alphabet[13] = alphabet[12]; alphabet[12] = alphabet[11]; alphabet[11] = alphabet[10]; alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 14: alphabet[14] = alphabet[13]; alphabet[13] = alphabet[12]; alphabet[12] = alphabet[11]; alphabet[11] = alphabet[10]; alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                                case 15: alphabet[15] = alphabet[14]; alphabet[14] = alphabet[13]; alphabet[13] = alphabet[12]; alphabet[12] = alphabet[11]; alphabet[11] = alphabet[10]; alphabet[10] = alphabet[9]; alphabet[9] = alphabet[8]; alphabet[8] = alphabet[7]; alphabet[7] = alphabet[6]; alphabet[6] = alphabet[5]; alphabet[5] = alphabet[4]; alphabet[4] = alphabet[3]; alphabet[3] = alphabet[2]; alphabet[2] = alphabet[1]; alphabet[1] = alphabet[0]; break;
                            }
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
            if (encoded.IsEmpty)
                return string.Empty;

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
                    *pDest++ = (char)(charA + (currentByte & 0b1111));
                }
            }

            return result;
        }
    }
}
