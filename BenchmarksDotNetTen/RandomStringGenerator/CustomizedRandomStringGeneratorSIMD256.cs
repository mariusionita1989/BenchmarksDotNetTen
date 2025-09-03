using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BenchmarksDotNetTen.RandomStringGenerator
{
    public static class CustomizedRandomStringGeneratorSIMD256
    {
        private const int StackAllocLimit = 256;
        private const byte Mask4Bits = 0x0F;

        // PUBLIC API kept the same as your original class
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string GenerateUltraFast(int length)
        {
            if (length <= 0) return string.Empty;

            if (length <= StackAllocLimit)
            {
                Span<char> span = stackalloc char[length];
                FillRandomAtoP(span);
                return new string(span);
            }

            char[] rented = ArrayPool<char>.Shared.Rent(length);
            try
            {
                Span<char> span = rented.AsSpan(0, length);
                FillRandomAtoP(span);
                return new string(span);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string GenerateUltraFastABCD(int length)
        {
            if (length <= 0) return string.Empty;

            if (length <= StackAllocLimit)
            {
                Span<char> span = stackalloc char[length];
                FillRandomAToD(span);
                return new string(span);
            }

            char[] rented = ArrayPool<char>.Shared.Rent(length);
            try
            {
                Span<char> span = rented.AsSpan(0, length);
                FillRandomAToD(span);
                return new string(span);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static byte[] GenerateUltraFastByteArray(int length)
        {
            byte[] result = GC.AllocateUninitializedArray<byte>(length);
            Random.Shared.NextBytes(result);
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void FillUltraFastBytes(Span<byte> destination)
        {
            Random.Shared.NextBytes(destination);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string EncodeBytesToBase16Letters(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty) return string.Empty;

            int outputLength = input.Length << 1;
            if (outputLength <= StackAllocLimit)
            {
                Span<char> output = stackalloc char[outputLength];
                EncodeBase16Vectorized(input, output);
                return new string(output);
            }
            else
            {
                char[] rented = ArrayPool<char>.Shared.Rent(outputLength);
                try
                {
                    Span<char> output = rented.AsSpan(0, outputLength);
                    EncodeBase16Vectorized(input, output);
                    return new string(output);
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(rented);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void RandomBase16StringsWrittenToFile(int count, int stringLength, string outputPath)
        {
            char[] rented = ArrayPool<char>.Shared.Rent(stringLength);
            Span<char> span = rented.AsSpan(0, stringLength);

            using var fs = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var sw = new StreamWriter(fs);

            for (int i = 0; i < count; i++)
            {
                FillRandomAtoP(span);
                sw.WriteLine(span);
            }

            ArrayPool<char>.Shared.Return(rented);
        }

        // =========================
        // SIMD-ACCELERATED HOT PATH
        // =========================
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void FillRandomAtoP(Span<char> destination)
        {
            if (destination.IsEmpty) return;

            int remaining = destination.Length;
            // reuse a stack buffer for random bytes up to StackAllocLimit
            Span<byte> randomBuf = stackalloc byte[StackAllocLimit];

            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, randomBuf.Length);
                Span<byte> chunkSpan = randomBuf.Slice(0, chunk);
                Random.Shared.NextBytes(chunkSpan);

                int i = 0;

                // Get a ushort view on destination to write 16-bit values directly
                Span<ushort> destU16 = MemoryMarshal.Cast<char, ushort>(destination);

                int byteVecCount = Vector<byte>.Count; // usually 32 on AVX2; 16 on SSE2
                if (Vector.IsHardwareAccelerated && chunk >= byteVecCount)
                {
                    // Create constant vectors
                    Vector<byte> maskVecB = new Vector<byte>(Mask4Bits);
                    Vector<byte> addAByte = new Vector<byte>((byte)'A');

                    // Process whole Vector<byte> blocks using MemoryMarshal.Cast to Vector<byte> span
                    int vecBlocks = (chunk / byteVecCount);
                    var vecSource = MemoryMarshal.Cast<byte, Vector<byte>>(chunkSpan.Slice(0, vecBlocks * byteVecCount));
                    int dstIndex = 0;
                    int lowerCount = Vector<ushort>.Count; // half of byte count

                    for (int vi = 0; vi < vecSource.Length; vi++)
                    {
                        Vector<byte> vb = vecSource[vi];

                        // mask and add in bytes
                        Vector<byte> masked = vb & maskVecB;
                        Vector<byte> added = masked + addAByte;

                        // widen to ushort pair
                        Vector.Widen(added, out Vector<ushort> lower, out Vector<ushort> upper);

                        // copy directly to destination ushort span
                        lower.CopyTo(destU16.Slice(dstIndex, lowerCount));
                        upper.CopyTo(destU16.Slice(dstIndex + lowerCount, lowerCount));

                        dstIndex += byteVecCount;
                    }

                    i = vecBlocks * byteVecCount;
                }

                // scalar tail
                for (; i < chunk; i++)
                {
                    destination[i] = (char)('A' + (chunkSpan[i] & Mask4Bits));
                }

                // advance destination and remaining
                destination = destination.Slice(chunk);
                remaining -= chunk;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void FillRandomAToD(Span<char> destination)
        {
            if (destination.IsEmpty) return;

            int remaining = destination.Length;
            Span<byte> randomBuf = stackalloc byte[StackAllocLimit];

            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, randomBuf.Length);
                Span<byte> chunkSpan = randomBuf.Slice(0, chunk);
                Random.Shared.NextBytes(chunkSpan);

                int i = 0;
                Span<ushort> destU16 = MemoryMarshal.Cast<char, ushort>(destination);

                int byteVecCount = Vector<byte>.Count;
                if (Vector.IsHardwareAccelerated && chunk >= byteVecCount)
                {
                    Vector<byte> maskVecB = new Vector<byte>(0x03);
                    Vector<byte> addAByte = new Vector<byte>((byte)'A');

                    int vecBlocks = (chunk / byteVecCount);
                    var vecSource = MemoryMarshal.Cast<byte, Vector<byte>>(chunkSpan.Slice(0, vecBlocks * byteVecCount));
                    int dstIndex = 0;
                    int lowerCount = Vector<ushort>.Count;

                    for (int vi = 0; vi < vecSource.Length; vi++)
                    {
                        Vector<byte> vb = vecSource[vi];

                        Vector<byte> masked = vb & maskVecB;
                        Vector<byte> added = masked + addAByte;

                        Vector.Widen(added, out Vector<ushort> lower, out Vector<ushort> upper);

                        lower.CopyTo(destU16.Slice(dstIndex, lowerCount));
                        upper.CopyTo(destU16.Slice(dstIndex + lowerCount, lowerCount));

                        dstIndex += byteVecCount;
                    }

                    i = vecBlocks * byteVecCount;
                }

                for (; i < chunk; i++)
                {
                    destination[i] = (char)('A' + (chunkSpan[i] & 0x03));
                }

                destination = destination.Slice(chunk);
                remaining -= chunk;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void EncodeBase16Vectorized(ReadOnlySpan<byte> input, Span<char> output)
        {
            int o = 0;
            for (int i = 0; i < input.Length; i++)
            {
                byte b = input[i];
                output[o++] = (char)('A' + ((b >> 4) & Mask4Bits));
                output[o++] = (char)('A' + (b & Mask4Bits));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string EncodeBytesToAtoD(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty) return string.Empty;

            int outputLength = input.Length;
            if (outputLength <= StackAllocLimit)
            {
                Span<char> output = stackalloc char[outputLength];
                EncodeBytesToAtoDVectorized(input, output);
                return new string(output);
            }
            else
            {
                char[] rented = ArrayPool<char>.Shared.Rent(outputLength);
                try
                {
                    Span<char> output = rented.AsSpan(0, outputLength);
                    EncodeBytesToAtoDVectorized(input, output);
                    return new string(output);
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(rented);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void EncodeBytesToAtoDVectorized(ReadOnlySpan<byte> input, Span<char> output)
        {
            int i = 0;
            int byteVecCount = Vector<byte>.Count;
            int remaining = input.Length;

            if (Vector.IsHardwareAccelerated && remaining >= byteVecCount)
            {
                Vector<byte> maskVec = new Vector<byte>(0x03);      // mask to keep only 2 bits
                Vector<byte> addAByte = new Vector<byte>((byte)'A');

                int vecBlocks = remaining / byteVecCount;
                var vecSource = MemoryMarshal.Cast<byte, Vector<byte>>(input.Slice(0, vecBlocks * byteVecCount));

                for (int vi = 0; vi < vecSource.Length; vi++)
                {
                    Vector<byte> vb = vecSource[vi];
                    Vector<byte> mapped = (vb & maskVec) + addAByte;

                    // widen to ushort
                    Vector.Widen(mapped, out Vector<ushort> lower, out Vector<ushort> upper);

                    Span<ushort> destU16 = MemoryMarshal.Cast<char, ushort>(output.Slice(i, byteVecCount));
                    lower.CopyTo(destU16.Slice(0, Vector<ushort>.Count));
                    upper.CopyTo(destU16.Slice(Vector<ushort>.Count, Vector<ushort>.Count));

                    i += byteVecCount;
                }

                remaining -= vecBlocks * byteVecCount;
            }

            // scalar tail
            for (; i < input.Length; i++)
            {
                output[i] = (char)('A' + (input[i] & 0x03));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string MapAtoPToAtoDDouble(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty) return string.Empty;

            int outputLength = input.Length << 1;
            char[] output = ArrayPool<char>.Shared.Rent(outputLength);

            try
            {
                for (int i = 0; i < input.Length; i++)
                {
                    // Convert char 'A'-'P' to 0..15
                    int value = input[i] - 'A';

                    // Extract high 2 bits and low 2 bits
                    int high2 = (value >> 2) & 0x03;
                    int low2 = value & 0x03;

                    // Map 0..3 → 'A'-'D'
                    output[2 * i] = (char)('A' + high2);
                    output[2 * i + 1] = (char)('A' + low2);
                }

                return new string(output, 0, outputLength);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(output);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string GenerateUltraFastBinaryString(int length)
        {
            if (length <= 0) return string.Empty;

            if (length <= StackAllocLimit)
            {
                Span<char> span = stackalloc char[length];
                FillRandomBinary(span);
                return new string(span);
            }

            char[] rented = ArrayPool<char>.Shared.Rent(length);
            try
            {
                Span<char> span = rented.AsSpan(0, length);
                FillRandomBinary(span);
                return new string(span);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void FillRandomBinary(Span<char> destination)
        {
            if (destination.IsEmpty) return;

            int remaining = destination.Length;
            Span<byte> randomBuf = stackalloc byte[StackAllocLimit];

            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, randomBuf.Length);
                Span<byte> chunkSpan = randomBuf.Slice(0, chunk);
                Random.Shared.NextBytes(chunkSpan);

                int i = 0;
                Span<ushort> destU16 = MemoryMarshal.Cast<char, ushort>(destination);

                int byteVecCount = Vector<byte>.Count;
                if (Vector.IsHardwareAccelerated && chunk >= byteVecCount)
                {
                    Vector<byte> maskVec = new Vector<byte>(0x01);   // keep lowest bit
                    Vector<byte> addZero = new Vector<byte>((byte)'0');

                    int vecBlocks = chunk / byteVecCount;
                    var vecSource = MemoryMarshal.Cast<byte, Vector<byte>>(chunkSpan.Slice(0, vecBlocks * byteVecCount));
                    int dstIndex = 0;
                    int lowerCount = Vector<ushort>.Count;

                    for (int vi = 0; vi < vecSource.Length; vi++)
                    {
                        Vector<byte> vb = vecSource[vi];

                        Vector<byte> masked = vb & maskVec;
                        Vector<byte> mapped = masked + addZero;

                        Vector.Widen(mapped, out Vector<ushort> lower, out Vector<ushort> upper);

                        lower.CopyTo(destU16.Slice(dstIndex, lowerCount));
                        upper.CopyTo(destU16.Slice(dstIndex + lowerCount, lowerCount));

                        dstIndex += byteVecCount;
                    }

                    i = vecBlocks * byteVecCount;
                }

                // scalar tail
                for (; i < chunk; i++)
                {
                    destination[i] = (char)('0' + (chunkSpan[i] & 1));
                }

                destination = destination.Slice(chunk);
                remaining -= chunk;
            }
        }
    }
}
