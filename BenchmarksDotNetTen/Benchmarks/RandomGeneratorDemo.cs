using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.RandomStringGenerator;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class RandomGeneratorDemo
    {
        [Params(1024 * 1024, 2 * 1024 * 1024, 4 * 1024 * 1024)]
        public int Length;

        [Benchmark(Baseline = true)]
        public void CustomRandomStringGeneratorSIMD256()
        {
            string random256 = CustomizedRandomStringGeneratorSIMD256.GenerateUltraFast(Length);
        }
    }
}
