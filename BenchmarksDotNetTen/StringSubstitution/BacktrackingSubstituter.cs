using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringSubstitution
{
    public static class BacktrackingSubstituter
    {
        private static string _bestCompressed = string.Empty;
        private static Dictionary<char, string> _bestMap = new Dictionary<char, string>();


        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static (string Compressed, Dictionary<char, string> Map) Compress(string input, char minBase, char maxBase)
        {
            var used = new HashSet<char>(Enumerable.Range(minBase, maxBase - minBase + 1).Select(i => (char)i));
            var all = Enumerable.Range('A', 26).Select(i => (char)i).ToList();
            var free = all.Where(c => !used.Contains(c)).ToList();

            _bestCompressed = input;
            _bestMap = new Dictionary<char, string>();

            Backtrack(input, new Dictionary<char, string>(), free);

            return (_bestCompressed, _bestMap);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void Backtrack(string current, Dictionary<char, string> mapSoFar, List<char> free)
        {
            // Base case: no free symbols
            if (free.Count == 0)
            {
                UpdateBest(current, mapSoFar);
                return;
            }

            bool improved = false;

            // Consider groups of length 2,3,4
            for (int len = 2; len <= 4; len++)
            {
                var counts = CountGroups(current, len).Where(kv => kv.Value > 1).ToList();
                foreach (var kvp in counts)
                {
                    string group = kvp.Key;
                    int freq = kvp.Value;
                    int gain = (group.Length - 1) * freq;
                    if (gain <= 0) continue;

                    char replacement = free[0];

                    string newString = current.Replace(group, replacement.ToString());

                    var newMap = new Dictionary<char, string>(mapSoFar);
                    newMap[replacement] = group;

                    var newFree = new List<char>(free);
                    newFree.RemoveAt(0);

                    improved = true;
                    Backtrack(newString, newMap, newFree);
                }
            }

            // If no improvements, update best
            if (!improved)
            {
                UpdateBest(current, mapSoFar);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void UpdateBest(string current, Dictionary<char, string> map)
        {
            if (current.Length < _bestCompressed.Length)
            {
                _bestCompressed = current;
                _bestMap = new Dictionary<char, string>(map);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static Dictionary<string, int> CountGroups(string s, int len)
        {
            var dict = new Dictionary<string, int>();
            for (int i = 0; i <= s.Length - len; i++)
            {
                string sub = s.Substring(i, len);
                if (!dict.ContainsKey(sub)) dict[sub] = 0;
                dict[sub]++;
            }
            return dict;
        }
    }
}
