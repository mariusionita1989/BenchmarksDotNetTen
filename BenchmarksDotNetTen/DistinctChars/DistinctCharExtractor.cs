using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.DistinctChars
{
    public static class DistinctCharExtractor
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string ExtractDistinctCharacters(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            Span<bool> seen = stackalloc bool[128];
            Span<char> buffer = stackalloc char[256];
            int pos = 0;

            foreach (char c in input)
            {
                if (c >= 128)
                    continue;

                if (!seen[c])
                {
                    seen[c] = true;
                    buffer[pos++] = c;
                }
            }

            return new string(buffer.Slice(0, pos));
        }
    }
}
