using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringSubstitution
{
    public static class GreedyStringSubstituter
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static (string Compressed, Dictionary<char, string> Map) Compress(string input, char minBase, char maxBase)
        {
            var used = new HashSet<char>(Enumerable.Range(minBase, maxBase - minBase + 1)
                                                  .Select(i => (char)i));
            var all = Enumerable.Range('A', 26).Select(i => (char)i).ToList();
            var free = new Queue<char>(all.Where(c => !used.Contains(c)));

            var map = new Dictionary<char, string>();
            string current = input;

            while (free.Count > 0)
            {
                var bestGroup = string.Empty;
                int bestGain = 0;

                // check groups of length 2, 3, 4
                for (int len = 2; len <= 3; len++)
                {
                    var counts = CountGroups(current, len);
                    foreach (var kv in counts)
                    {
                        string group = kv.Key;
                        int freq = kv.Value;

                        int gain = (group.Length - 1) * freq;
                        // saving = replacing N chars with 1 char, so (len-1) per occurrence

                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            bestGroup = group;
                        }
                    }
                }

                if (bestGain <= 0)
                    break;

                char newSymbol = free.Dequeue();
                map[newSymbol] = bestGroup;

                current = ReplaceAll(current, bestGroup, newSymbol);
            }

            return (current, map);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static Dictionary<string, int> CountGroups(string s, int len)
        {
            var dict = new Dictionary<string, int>();
            for (int i = 0; i <= s.Length - len; i++)
            {
                string sub = s.Substring(i, len);
                if (!dict.ContainsKey(sub))
                    dict[sub] = 0;
                dict[sub]++;
            }
            return dict;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static string ReplaceAll(string input, string pattern, char replacement)
        {
            return input.Replace(pattern, replacement.ToString());
        }
    }
}
