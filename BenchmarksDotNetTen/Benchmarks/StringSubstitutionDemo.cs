using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.RandomStringGenerator;
using BenchmarksDotNetTen.StringSubstitution;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class StringSubstitutionDemo
    {
        [Params(128 * 1024, 256 * 1024, 512 * 1024)]
        public int Length;
        public string random = string.Empty;

        [GlobalSetup]
        public void GlobalSetup()
        {
            random = CustomizedRandomStringGeneratorSIMD256.GenerateUltraFast(Length);
        }

        [Benchmark(Baseline = true)]
        public void PrimaryStringSubstitution()
        {
            string distinct = PrimaryStringCompressorAvx2.Compress(random);
        }

        [Benchmark]
        public void ShrinkedPrimaryStringSubstitution()
        {
            string distinct = ShrinkedPrimaryStringCompressorAvx2.Compress(random);
        }
    }
}
