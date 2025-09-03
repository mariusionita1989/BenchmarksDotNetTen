using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using BenchmarksDotNetTen.Simd;

namespace BenchmarksDotNetTen.Benchmarks
{
    [MemoryDiagnoser]
    [Orderer(SummaryOrderPolicy.FastestToSlowest)]
    [RankColumn]
    public class VectorAddDemo
    {
        [Params(256 * 1024)]
        public int Length;

        private float[] a = Array.Empty<float>();
        private float[] b = Array.Empty<float>();
        private float[] result = Array.Empty<float>();

        private float[] absSource = Array.Empty<float>();
        private float[] absResult = Array.Empty<float>();

        [GlobalSetup]
        public void Setup()
        {
            var rnd = new Random(123);

            // Arrays for Add
            a = new float[Length];
            b = new float[Length];
            result = new float[Length];

            for (int i = 0; i < Length; i++)
            {
                a[i] = (float)rnd.NextDouble();
                b[i] = (float)rnd.NextDouble();
            }

            // Arrays for Abs
            absSource = new float[Length];
            absResult = new float[Length];

            for (int i = 0; i < Length; i++)
            {
                // Random values from -1.0 to +1.0
                absSource[i] = (float)(rnd.NextDouble() * 2.0 - 1.0);
            }
        }

        // ---- Addition benchmarks ----
        [Benchmark(Baseline = true)]
        public void ScalarAdd()
        {
            VectorAdd.AddArraysScalar(a, b, result);
        }

        [Benchmark]
        public void VectorizedAdd()
        {
            VectorAdd.AddArraysVectorized(a, b, result);
        }

        // ---- Absolute value benchmarks ----
        [Benchmark]
        public void ScalarAbs()
        {
            VectorAbs.AbsArraysScalar(absSource, absResult);
        }

        [Benchmark]
        public void VectorizedAbs()
        {
            VectorAbs.AbsArraysVectorized(absSource, absResult);
        }
    }
}
