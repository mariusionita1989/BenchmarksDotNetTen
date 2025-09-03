using System.Numerics;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Simd
{
    public static class VectorAbs
    {
        // SIMD-accelerated abs using System.Numerics.Vector<float>
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void AbsArraysVectorized(float[] source, float[] result)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (source.Length != result.Length)
                throw new ArgumentException("Source and result arrays must have same length");

            int n = source.Length;
            int vectorSize = Vector<float>.Count;

            // If hardware acceleration is not available, do scalar fallback.
            if (!Vector.IsHardwareAccelerated || n < vectorSize)
            {
                AbsArraysScalar(source, result);
                return;
            }

            int i = 0;
            // Process in vector-sized chunks
            for (; i <= n - vectorSize; i += vectorSize)
            {
                var vSrc = new Vector<float>(source, i);
                var vRes = Vector.Abs(vSrc);
                vRes.CopyTo(result, i);
            }

            // Tail - remaining elements
            for (; i < n; i++)
                result[i] = MathF.Abs(source[i]);
        }

        // Pure scalar implementation
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void AbsArraysScalar(float[] source, float[] result)
        {
            int n = source.Length;
            for (int i = 0; i < n; i++)
                result[i] = MathF.Abs(source[i]);
        }
    }
}
