using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BenchmarksDotNetTen.BitStreamImplementation
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct ValueBitCount
    {
        public readonly uint Value;
        public readonly int BitCount;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueBitCount(uint value, int bitCount)
        {
            Value = value;
            BitCount = bitCount;
        }
    }
}
