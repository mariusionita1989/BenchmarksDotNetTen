using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.BitStreamImplementation
{
    public static unsafe class BitStreamOptimized
    {
        private const int MaxBits = 24;

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static (byte[] Buffer, int Length) WriteBits(ReadOnlySpan<ValueBitCount> codes)
        {
            int totalBits = 0;
            for (int i = 0; i < codes.Length; i++)
            {
                int bitCount = codes[i].BitCount;
                if ((uint)bitCount > MaxBits) ThrowBitCountOutOfRange();
                totalBits += bitCount;
            }

            int requiredBytes = (totalBits + 7) >> 3;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(requiredBytes);

            fixed (byte* bufferPtr = buffer)
            {
                byte* currentPtr = bufferPtr;
                int bitsFilled = 0;
                ulong bitBuffer = 0;

                for (int i = 0; i < codes.Length; i++)
                {
                    var code = codes[i];
                    uint value = code.Value;
                    int bitCount = code.BitCount;

                    if (bitCount == 0) continue;

                    value &= (1u << bitCount) - 1;
                    bitBuffer = (bitBuffer << bitCount) | value;
                    bitsFilled += bitCount;

                    while (bitsFilled >= 8)
                    {
                        bitsFilled -= 8;
                        *currentPtr++ = (byte)(bitBuffer >> bitsFilled);
                        bitBuffer &= (1UL << bitsFilled) - 1;
                    }
                }

                if (bitsFilled > 0)
                {
                    *currentPtr++ = (byte)(bitBuffer << (8 - bitsFilled));
                }

                int length = (int)(currentPtr - bufferPtr);
                return (buffer, length);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void ReadBitsIntoBuffer(ReadOnlySpan<byte> data, ReadOnlySpan<int> bitCounts, Span<ValueBitCount> results)
        {
            if (bitCounts.Length != results.Length)
                throw new ArgumentException("bitCounts and results lengths must match");

            for (int i = 0; i < bitCounts.Length; i++)
            {
                int bitCount = bitCounts[i];
                if ((uint)bitCount > MaxBits) ThrowBitCountOutOfRange();
            }

            fixed (byte* dataPtr = data)
            fixed (int* bitCountsPtr = bitCounts)
            fixed (ValueBitCount* resultsPtr = results)
            {
                byte* currentPtr = dataPtr;
                byte* endPtr = dataPtr + data.Length;
                ulong currentBits = 0;
                int bitsAvailable = 0;

                for (int i = 0; i < bitCounts.Length; i++)
                {
                    int bitCount = bitCountsPtr[i];
                    if (bitCount == 0)
                    {
                        resultsPtr[i] = new ValueBitCount(0, 0);
                        continue;
                    }

                    int bitsNeeded = bitCount;

                    while (bitsNeeded > bitsAvailable)
                    {
                        if (currentPtr >= endPtr) break;
                        currentBits = (currentBits << 8) | *currentPtr++;
                        bitsAvailable += 8;
                    }

                    uint value = (uint)(currentBits >> (bitsAvailable - bitsNeeded));
                    value &= (1u << bitCount) - 1;
                    bitsAvailable -= bitsNeeded;

                    currentBits &= (1UL << bitsAvailable) - 1;

                    resultsPtr[i] = new ValueBitCount(value, bitCount);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static Span<ValueBitCount> ReadBitsZeroAlloc(ReadOnlySpan<byte> data, ReadOnlySpan<int> bitCounts, Span<ValueBitCount> results)
        {
            if (bitCounts.Length != results.Length)
                throw new ArgumentException("bitCounts and results lengths must match");

            for (int i = 0; i < bitCounts.Length; i++)
            {
                int bitCount = bitCounts[i];
                if ((uint)bitCount > MaxBits) ThrowBitCountOutOfRange();
            }

            fixed (byte* dataPtr = data)
            fixed (int* bitCountsPtr = bitCounts)
            fixed (ValueBitCount* resultsPtr = results)
            {
                byte* currentPtr = dataPtr;
                byte* endPtr = dataPtr + data.Length;
                ulong currentBits = 0;
                int bitsAvailable = 0;

                for (int i = 0; i < bitCounts.Length; i++)
                {
                    int bitCount = bitCountsPtr[i];
                    if (bitCount == 0)
                    {
                        resultsPtr[i] = new ValueBitCount(0, 0);
                        continue;
                    }

                    int bitsNeeded = bitCount;

                    while (bitsNeeded > bitsAvailable)
                    {
                        if (currentPtr >= endPtr) break;
                        currentBits = (currentBits << 8) | *currentPtr++;
                        bitsAvailable += 8;
                    }

                    uint value = (uint)(currentBits >> (bitsAvailable - bitsNeeded));
                    value &= (1u << bitCount) - 1;
                    bitsAvailable -= bitsNeeded;

                    currentBits &= (1UL << bitsAvailable) - 1;

                    resultsPtr[i] = new ValueBitCount(value, bitCount);
                }
            }
            return results;
        }

        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void ThrowBitCountOutOfRange()
        {
            throw new ArgumentOutOfRangeException(nameof(MaxBits), "Bit count must be between 0 and " + MaxBits);
        }
    }
}
