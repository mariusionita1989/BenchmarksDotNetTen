using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringSubstitution
{
    public static class StringSubstitutionCompressor
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static void FindBestSubstitution(string input, char maxUsedChar)
        {
            // Build initial alphabet usage
            var usedChars = new HashSet<char>(Enumerable.Range('A', maxUsedChar - 'A' + 1).Select(c => (char)c));
            var availableChars = new Queue<char>(Enumerable.Range('A', 26).Select(c => (char)c).Where(c => !usedChars.Contains(c)));

            int bestLength = input.Length;
            string bestStrategy = "No substitution";

            for (int groupSize = 2; groupSize <= 4; groupSize++)
            {
                var freq = CountSubstrings(input, groupSize);
                foreach (var kvp in freq.OrderByDescending(k => k.Value))
                {
                    if (availableChars.Count == 0) break;

                    var replacementChar = availableChars.Peek(); // simulate only
                    int occurrences = kvp.Value;

                    // New length = old length - (occurrences * (groupSize - 1))
                    int newLength = input.Length - occurrences * (groupSize - 1);

                    if (newLength < bestLength)
                    {
                        bestLength = newLength;
                        bestStrategy = $"Replace \"{kvp.Key}\" (length {groupSize}, {occurrences} times) with '{replacementChar}'";
                    }
                }
            }

            Console.WriteLine($"Original length: {input.Length}");
            Console.WriteLine($"Best length: {bestLength}");
            Console.WriteLine($"Strategy: {bestStrategy}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static Dictionary<string, int> CountSubstrings(string input, int length)
        {
            var dict = new Dictionary<string, int>();
            for (int i = 0; i <= input.Length - length; i++)
            {
                string sub = input.Substring(i, length);
                if (!dict.ContainsKey(sub))
                    dict[sub] = 0;
                dict[sub]++;
            }
            return dict;
        }
    }
}
