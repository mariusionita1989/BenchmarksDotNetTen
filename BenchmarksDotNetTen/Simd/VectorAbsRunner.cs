using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Simd
{
    public static class VectorAbsRunner
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void Run()
        {
            Console.WriteLine($"Vector.IsHardwareAccelerated: {Vector.IsHardwareAccelerated}");
            Console.WriteLine($"Vector<float>.Count (lanes): {Vector<float>.Count}");
            Console.WriteLine();

            const int length = 10000000;
            var a = new float[length];
            var dst = new float[length];

            var rnd = new Random(123);
            for (int i = 0; i < length; i++)
            {
                // Values from -1.0 to +1.0
                a[i] = (float)(rnd.NextDouble() * 2.0 - 1.0);
            }

            // Warm up JIT
            VectorAbs.AbsArraysVectorized(a, dst);
            VectorAbs.AbsArraysScalar(a, dst);

            // Benchmark vectorized version
            var sw = Stopwatch.StartNew();
            VectorAbs.AbsArraysVectorized(a, dst);
            sw.Stop();
            Console.WriteLine($"Vectorized abs: {sw.Elapsed.TotalMilliseconds:F2} ms");

            // Benchmark scalar version
            sw.Restart();
            VectorAbs.AbsArraysScalar(a, dst);
            sw.Stop();
            Console.WriteLine($"Scalar abs:     {sw.Elapsed.TotalMilliseconds:F2} ms");

            // Basic correctness check
            bool ok = true;
            for (int i = 0; i < length; i++)
            {
                float expected = MathF.Abs(a[i]);
                if (Math.Abs(expected - dst[i]) > 1e-6f) { ok = false; break; }
            }
            Console.WriteLine($"Result check: {(ok ? "OK" : "Mismatch")}");
        }
    }
}
