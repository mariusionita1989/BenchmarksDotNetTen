using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Simd
{
    public static class VectorAddRunner
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Run()
        {
            Console.WriteLine($"Vector.IsHardwareAccelerated: {Vector.IsHardwareAccelerated}");
            Console.WriteLine($"Vector<float>.Count (lanes): {Vector<float>.Count}");
            Console.WriteLine();

            const int length = 10000000;
            var a = new float[length];
            var b = new float[length];
            var dst = new float[length];

            var rnd = new Random(123);
            for (int i = 0; i < length; i++)
            {
                a[i] = (float)rnd.NextDouble();
                b[i] = (float)rnd.NextDouble();
            }

            // Warm up JIT
            VectorAdd.AddArraysVectorized(a, b, dst);
            VectorAdd.AddArraysScalar(a, b, dst);

            // Benchmark vectorized version
            var sw = Stopwatch.StartNew();
            VectorAdd.AddArraysVectorized(a, b, dst);
            sw.Stop();
            Console.WriteLine($"Vectorized add: {sw.Elapsed.TotalMilliseconds:F2} ms");

            // Benchmark scalar version
            sw.Restart();
            VectorAdd.AddArraysScalar(a, b, dst);
            sw.Stop();
            Console.WriteLine($"Scalar add:     {sw.Elapsed.TotalMilliseconds:F2} ms");

            // Basic correctness check
            bool ok = true;
            for (int i = 0; i < length; i++)
            {
                float expected = a[i] + b[i];
                if (Math.Abs(expected - dst[i]) > 1e-6f) { ok = false; break; }
            }
            Console.WriteLine($"Result check: {(ok ? "OK" : "Mismatch")}");
        }
    }
}
