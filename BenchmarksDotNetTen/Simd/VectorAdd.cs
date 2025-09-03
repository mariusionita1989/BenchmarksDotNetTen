using System.Numerics;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.Simd
{
    public static class VectorAdd
    {
        // SIMD-accelerated add using System.Numerics.Vector<float>
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void AddArraysVectorized(float[] left, float[] right, float[] result)
        {
            if (left == null) throw new ArgumentNullException(nameof(left));
            if (right == null) throw new ArgumentNullException(nameof(right));
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (left.Length != right.Length || left.Length != result.Length)
                throw new ArgumentException("All arrays must have same length");

            int n = left.Length;
            int vectorSize = Vector<float>.Count;

            // If hardware acceleration is not available, do scalar fallback.
            if (!Vector.IsHardwareAccelerated || n < vectorSize)
            {
                AddArraysScalar(left, right, result);
                return;
            }

            int i = 0;
            // Process in vector-sized chunks
            for (; i <= n - vectorSize; i += vectorSize)
            {
                var vLeft = new Vector<float>(left, i);
                var vRight = new Vector<float>(right, i);
                var vRes = vLeft + vRight;
                vRes.CopyTo(result, i);
            }

            // Tail - remaining elements
            for (; i < n; i++)
                result[i] = left[i] + right[i];
        }

        // Pure scalar implementation
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void AddArraysScalar(float[] left, float[] right, float[] result)
        {
            int n = left.Length;
            for (int i = 0; i < n; i++)
                result[i] = left[i] + right[i];
        }
    }
}
