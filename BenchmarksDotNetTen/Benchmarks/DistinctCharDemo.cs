using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.DistinctChars;
using BenchmarksDotNetTen.RandomStringGenerator;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class DistinctCharDemo
    {
        [Params(1024 * 1024, 2 * 1024 * 1024, 4 * 1024 * 1024)]
        public int Length;
        public string random = string.Empty;

        [GlobalSetup]
        public void GlobalSetup()
        {
            random = CustomizedRandomStringGeneratorSIMD256.GenerateUltraFast(Length);
        }

        [Benchmark(Baseline = true)]
        public void DistinctChar()
        {
            string distinct = DistinctCharExtractor.ExtractDistinctCharacters(random);
        }
    }
}
