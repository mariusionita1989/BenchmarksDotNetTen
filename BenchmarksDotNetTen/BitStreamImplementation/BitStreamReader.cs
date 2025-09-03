using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.BitStreamImplementation
{
    public static class BitStreamReader
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static ValueBitCount[] Read(ReadOnlySpan<byte> data, ReadOnlySpan<int> bitCounts)
        {
            var results = new ValueBitCount[bitCounts.Length];

            unsafe
            {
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

            return results;
        }
    }
}
