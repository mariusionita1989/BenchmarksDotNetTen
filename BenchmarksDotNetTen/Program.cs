using BenchmarkDotNet.Running;
using BenchmarksDotNetTen.Benchmarks;

namespace BenchmarksDotNetTen
{
    internal class Program
    {
        static void Main(string[] args)
        {
            BenchmarkRunner.Run<RandomGeneratorDemo>();
            BenchmarkRunner.Run<BitStreamDemo>();
            BenchmarkRunner.Run<DistinctCharDemo>();
            BenchmarkRunner.Run<StringSubstitutionDemo>();
            BenchmarkRunner.Run<StringTransformationDemo>();
            BenchmarkRunner.Run<VectorAddDemo>();
        }
    }
}