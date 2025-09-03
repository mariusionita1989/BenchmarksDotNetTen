using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.BitStreamImplementation
{
    public static class BitStreamRunner
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Run()
        {
            // Example codes (Value, BitCount)
            var codes = new ValueBitCount[]
            {
                new ValueBitCount(3, 2),   // binary 11 (2 bits)
                new ValueBitCount(5, 3),   // binary 101 (3 bits)
                new ValueBitCount(7, 3),   // binary 111 (3 bits)
                new ValueBitCount(15, 4),  // binary 1111 (4 bits)
                new ValueBitCount(255, 8), // binary 11111111 (8 bits)
                new ValueBitCount(1, 1)    // binary 1 (1 bit)
            };

            Console.WriteLine("Original codes:");
            foreach (var c in codes)
                Console.WriteLine($"Value={c.Value}, Bits={c.BitCount}");

            // ---- Write ----
            var (buffer, length) = BitStreamOptimized.WriteBits(codes);
            Console.WriteLine($"\nCompressed {codes.Length} codes into {length} bytes");

            // Copy buffer (since ArrayPool rents bigger than needed)
            var compressed = new byte[length];
            Buffer.BlockCopy(buffer, 0, compressed, 0, length);
            ArrayPool<byte>.Shared.Return(buffer);

            Console.WriteLine("Compressed bytes: " + BitConverter.ToString(compressed));

            // ---- Prepare bitCounts ----
            var bitCounts = new int[codes.Length];
            for (int i = 0; i < codes.Length; i++)
                bitCounts[i] = codes[i].BitCount;

            // ---- Read back ----
            var results = new ValueBitCount[codes.Length];
            BitStreamOptimized.ReadBitsIntoBuffer(compressed, bitCounts, results);

            Console.WriteLine("\nDecoded codes:");
            foreach (var r in results)
                Console.WriteLine($"Value={r.Value}, Bits={r.BitCount}");

            // ---- Verify ----
            bool ok = true;
            for (int i = 0; i < codes.Length; i++)
            {
                if (codes[i].Value != results[i].Value || codes[i].BitCount != results[i].BitCount)
                {
                    ok = false;
                    Console.WriteLine($"Mismatch at {i}: expected {codes[i]}, got {results[i]}");
                }
            }

            Console.WriteLine($"\nRoundtrip {(ok ? "SUCCESS ?" : "FAILED ?")}");
        }
    }
}
