using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.BitStreamImplementation
{
    public static class BitStreamWriter
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static byte[] Write(ReadOnlySpan<ValueBitCount> codes)
        {
            int totalBits = 0;
            for (int i = 0; i < codes.Length; i++)
                totalBits += codes[i].BitCount;

            int requiredBytes = (totalBits + 7) >> 3;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(requiredBytes);

            ulong bitBuffer = 0;
            int bitsFilled = 0;
            int length = 0;

            unsafe
            {
                fixed (byte* ptr = buffer)
                {
                    byte* current = ptr;

                    for (int i = 0; i < codes.Length; i++)
                    {
                        var code = codes[i];
                        if (code.BitCount == 0) continue;

                        uint value = code.Value & ((1u << code.BitCount) - 1);

                        bitBuffer = (bitBuffer << code.BitCount) | value;
                        bitsFilled += code.BitCount;

                        while (bitsFilled >= 8)
                        {
                            bitsFilled -= 8;
                            *current++ = (byte)(bitBuffer >> bitsFilled);
                            bitBuffer &= (1UL << bitsFilled) - 1;
                            length++;
                        }
                    }

                    if (bitsFilled > 0)
                    {
                        *current++ = (byte)(bitBuffer << (8 - bitsFilled));
                        length++;
                    }
                }
            }

            var result = new byte[length];
            Buffer.BlockCopy(buffer, 0, result, 0, length);
            ArrayPool<byte>.Shared.Return(buffer);
            return result;
        }
    }
}
