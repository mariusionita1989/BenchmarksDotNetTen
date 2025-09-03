using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.RandomStringGenerator;
using BenchmarksDotNetTen.StringTransformation;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class StringTransformationDemo
    {
        [Params(256 * 1024, 512 * 1024, 1024 * 1024)]
        public int Length;
        public string random = string.Empty;
        public byte[] randomBytes = Array.Empty<byte>();

        [GlobalSetup]
        public void GlobalSetup()
        {
            random = CustomizedRandomStringGeneratorSIMD256.GenerateUltraFast(Length);
            randomBytes = CustomizedRandomStringGeneratorSIMD256.GenerateUltraFastByteArray(Length);
        }

        [Benchmark(Baseline = true)]
        public void Bwt()
        {
            string bwtString = BWT.Compress(random);
        }

        [Benchmark]
        public void ByteBwt()
        {
            byte[] bwtByteArray = BWTBytes.Compress(randomBytes);
        }

        [Benchmark]
        public void Schindler()
        {
            var (transformed, primaryIndex) = SchindlerTransform.Transform(random, 12);
        }

        [Benchmark]
        public void Mtf()
        {
            byte[] mtfArray = MTF.Encode(random);
        }

        [Benchmark]
        public void Rle()
        {
            byte[] rleArray = RLE.Compress(random);
        }
    }
}
