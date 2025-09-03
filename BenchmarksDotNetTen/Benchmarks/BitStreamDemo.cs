using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.BitStreamImplementation;
using System.Buffers;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class BitStreamDemo
    {
        private ValueBitCount[] codes = null!;
        private int[] bitCounts = null!;
        private byte[] optimizedPackedData = null!;

        [GlobalSetup]
        public void GlobalSetup()
        {
            codes = new ValueBitCount[]
            {
                new ValueBitCount(0b1010, 4),
                new ValueBitCount(0b110, 3),
                new ValueBitCount(0b11111, 5),
                new ValueBitCount(0b1, 1),
                new ValueBitCount(0b0, 0),
                new ValueBitCount(0b11111111, 8),
                new ValueBitCount(0b1010101010, 10),
                new ValueBitCount(0b100000000000, 12),
                new ValueBitCount(0b111111111111111, 15),
                new ValueBitCount(0b101010101010101010, 18),
                new ValueBitCount(0b111111111111111111111111, 24),
                new ValueBitCount(0b1, 1),
                new ValueBitCount(0b101, 3),
                new ValueBitCount(0b10000, 5),
                new ValueBitCount(0b11001100, 8),
                new ValueBitCount(0b111000111, 9),
                new ValueBitCount(0b101010101, 9),
                new ValueBitCount(0b1111111, 7),
                new ValueBitCount(0b1000000, 7),
                new ValueBitCount(0b11111, 5),
                new ValueBitCount(0b1000, 4),
                new ValueBitCount(0b1100110011, 10),
                new ValueBitCount(0b10101010, 8),
                new ValueBitCount(0b100000000, 9),
                new ValueBitCount(0b111111111, 9),
                new ValueBitCount(0b0, 0),
                new ValueBitCount(0b111111, 6),
                new ValueBitCount(0b10101, 5),
                new ValueBitCount(0b1001, 4),
                new ValueBitCount(0b1100, 4),
                new ValueBitCount(0b1110000, 7),
                new ValueBitCount(0b10000000, 8),
                new ValueBitCount(0b1010101010, 10),
                new ValueBitCount(0b1111111111, 10),
                new ValueBitCount(0b1000000000, 10),
                new ValueBitCount(0b11110000, 8),
                new ValueBitCount(0b101010101, 9),
                new ValueBitCount(0b111111, 6),
                new ValueBitCount(0b110011, 6),
                new ValueBitCount(0b100000, 6),
                new ValueBitCount(0b111111111111, 12),
                new ValueBitCount(0b101010101010, 12),
                new ValueBitCount(0b110000110000, 12),
                new ValueBitCount(0b111111111, 9),
                new ValueBitCount(0b101010101, 9),
                new ValueBitCount(0b100000000, 9),
                new ValueBitCount(0b11111111, 8),
                new ValueBitCount(0b10101010, 8),
                new ValueBitCount(0b10000000, 8),
                new ValueBitCount(0b1111, 4)
            };

            bitCounts = codes.Select(c => c.BitCount).ToArray();
            var (bufferOpt, lengthOpt) = BitStreamOptimized.WriteBits(codes);
            optimizedPackedData = bufferOpt.AsSpan(0, lengthOpt).ToArray();
            ArrayPool<byte>.Shared.Return(bufferOpt);
        }

        [Benchmark(Baseline = true)]
        public byte[] OptimizedWriteBits()
        {
            var (buffer, length) = BitStreamOptimized.WriteBits(codes);
            var result = buffer.AsSpan(0, length).ToArray();
            ArrayPool<byte>.Shared.Return(buffer);
            return result;
        }

        [Benchmark]
        public ValueBitCount[] OptimizedReadBits()
        {
            var results = new ValueBitCount[bitCounts.Length];
            BitStreamOptimized.ReadBitsIntoBuffer(optimizedPackedData, bitCounts, results);
            return results;
        }
    }
}
