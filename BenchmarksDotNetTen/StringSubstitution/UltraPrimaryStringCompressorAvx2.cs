using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringSubstitution
{
    public unsafe static class UltraPrimaryStringCompressorAvx2
    {
        private const string AvailableExtraSymbols = "EFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        private const char HeaderSeparator = '|';
        private const char RuleSeparator = ';';
        private const char KeyValueSeparator = '=';

        private struct SubEntry
        {
            public char S;
            public char C1, C2, C3, C4;
        }

        // Pooled hash table sizes
        private const int InitialHashSize = 2048; // power of two
        private const float LoadFactor = 0.75f;

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Compress(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty) return string.Empty;

            int maxSubs = AvailableExtraSymbols.Length;
            SubEntry[] subsArray = ArrayPool<SubEntry>.Shared.Rent(maxSubs);
            int subsCount = 0;

            char[] buffer = ArrayPool<char>.Shared.Rent(input.Length);
            input.CopyTo(buffer);
            int length = input.Length;

            // Hash table pools
            uint[] keys = ArrayPool<uint>.Shared.Rent(InitialHashSize);
            int[] counts = ArrayPool<int>.Shared.Rent(InitialHashSize);

            try
            {
                int symbolIndex = 0;

                while (symbolIndex < maxSubs && length >= 4)
                {
                    Array.Clear(keys, 0, InitialHashSize);
                    Array.Clear(counts, 0, InitialHashSize);

                    int capacity = InitialHashSize;
                    int mask = capacity - 1;
                    int entryCount = 0;

                    fixed (char* bPtr = buffer)
                    {
                        char* cur = bPtr;
                        int lenMinus3 = length - 3;

                        for (int i = 0; i < lenMinus3; i++)
                        {
                            uint key = ((uint)cur[i] << 24) |
                                       ((uint)cur[i + 1] << 16) |
                                       ((uint)cur[i + 2] << 8) |
                                       cur[i + 3];

                            int idx = (int)(key * 2654435761u) & mask;

                            while (true)
                            {
                                if (counts[idx] == 0)
                                {
                                    keys[idx] = key;
                                    counts[idx] = 1;
                                    entryCount++;
                                    break;
                                }
                                else if (keys[idx] == key)
                                {
                                    counts[idx]++;
                                    break;
                                }
                                idx = (idx + 1) & mask;
                            }
                        }
                    }

                    // Find max
                    int maxCount = 0;
                    uint maxKey = 0;
                    for (int i = 0; i < capacity; i++)
                    {
                        if (counts[i] > maxCount)
                        {
                            maxCount = counts[i];
                            maxKey = keys[i];
                        }
                    }

                    if (maxCount < 2) break;

                    char symbol = AvailableExtraSymbols[symbolIndex++];
                    char c1 = (char)(maxKey >> 24);
                    char c2 = (char)((maxKey >> 16) & 0xFF);
                    char c3 = (char)((maxKey >> 8) & 0xFF);
                    char c4 = (char)(maxKey & 0xFF);

                    subsArray[subsCount++] = new SubEntry { S = symbol, C1 = c1, C2 = c2, C3 = c3, C4 = c4 };
                    length = ReplaceQuadsUnsafe(buffer, length, c1, c2, c3, c4, symbol);
                }

                if (subsCount == 0)
                    return new string(buffer, 0, length);

                int approxHeaderLen = subsCount * 6;
                int totalLen = approxHeaderLen + 1 + length;
                char[] outChars = ArrayPool<char>.Shared.Rent(totalLen);

                try
                {
                    int hp = 0;
                    for (int si = 0; si < subsCount; si++)
                    {
                        if (si > 0) outChars[hp++] = RuleSeparator;
                        var t = subsArray[si];
                        outChars[hp++] = t.S;
                        outChars[hp++] = KeyValueSeparator;
                        outChars[hp++] = t.C1;
                        if (t.C2 != '\0') outChars[hp++] = t.C2;
                        if (t.C3 != '\0') outChars[hp++] = t.C3;
                        if (t.C4 != '\0') outChars[hp++] = t.C4;
                    }
                    outChars[hp++] = HeaderSeparator;
                    new Span<char>(buffer, 0, length).CopyTo(new Span<char>(outChars, hp, length));
                    return new string(outChars, 0, hp + length);
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(outChars);
                }
            }
            finally
            {
                ArrayPool<uint>.Shared.Return(keys);
                ArrayPool<int>.Shared.Return(counts);
                ArrayPool<char>.Shared.Return(buffer);
                ArrayPool<SubEntry>.Shared.Return(subsArray);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public static string Decompress(ReadOnlySpan<char> compressed)
        {
            if (compressed.IsEmpty) return string.Empty;

            int sepPos = compressed.IndexOf(HeaderSeparator);
            if (sepPos == -1) return compressed.ToString();

            var header = compressed.Slice(0, sepPos);
            var content = compressed.Slice(sepPos + 1);

            if (header.IsEmpty) return content.ToString();

            int maxSubs = AvailableExtraSymbols.Length;
            SubEntry[] subsArray = ArrayPool<SubEntry>.Shared.Rent(maxSubs);
            int subsCount = 0;

            try
            {
                int start = 0;
                for (int i = 0; i <= header.Length; i++)
                {
                    if (i == header.Length || header[i] == RuleSeparator)
                    {
                        var rule = header.Slice(start, i - start);
                        if (rule.Length >= 3 && rule[1] == KeyValueSeparator)
                        {
                            subsArray[subsCount++] = new SubEntry
                            {
                                S = rule[0],
                                C1 = rule.Length > 2 ? rule[2] : '\0',
                                C2 = rule.Length > 3 ? rule[3] : '\0',
                                C3 = rule.Length > 4 ? rule[4] : '\0',
                                C4 = rule.Length > 5 ? rule[5] : '\0'
                            };
                        }
                        start = i + 1;
                    }
                }

                if (subsCount == 0) return content.ToString();

                int estimatedOut = Math.Max(content.Length * 4, 8);
                char[] src = ArrayPool<char>.Shared.Rent(estimatedOut);

                try
                {
                    content.CopyTo(src);
                    int length = content.Length;

                    for (int si = subsCount - 1; si >= 0; si--)
                    {
                        var t = subsArray[si];
                        char symbol = t.S;

                        int needed = length * 4;
                        if (src.Length < needed)
                        {
                            char[] bigger = ArrayPool<char>.Shared.Rent(needed);
                            Array.Copy(src, 0, bigger, 0, length);
                            ArrayPool<char>.Shared.Return(src);
                            src = bigger;
                        }

                        char[] dest = ArrayPool<char>.Shared.Rent(needed);

                        try
                        {
                            int w = 0;
                            for (int j = 0; j < length; j++)
                            {
                                char cur = src[j];
                                if (cur == symbol)
                                {
                                    dest[w++] = t.C1;
                                    if (t.C2 != '\0') dest[w++] = t.C2;
                                    if (t.C3 != '\0') dest[w++] = t.C3;
                                    if (t.C4 != '\0') dest[w++] = t.C4;
                                }
                                else
                                {
                                    dest[w++] = cur;
                                }
                            }
                            Array.Copy(dest, 0, src, 0, w);
                            length = w;
                        }
                        finally
                        {
                            ArrayPool<char>.Shared.Return(dest);
                        }
                    }

                    return new string(src, 0, GetFinalLengthAfterDecompress(src, content.Length, subsArray, subsCount));
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(src);
                }
            }
            finally
            {
                ArrayPool<SubEntry>.Shared.Return(subsArray);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int ReplaceQuadsUnsafe(char[] buffer, int length, char c1, char c2, char c3, char c4, char symbol)
        {
            fixed (char* b = buffer)
            {
                char* read = b;
                char* write = b;
                char* end = b + length;

                while (read + 3 < end)
                {
                    if (read[0] == c1 && read[1] == c2 && read[2] == c3 && read[3] == c4)
                    {
                        *write++ = symbol;
                        read += 4;
                    }
                    else
                    {
                        *write++ = *read++;
                    }
                }

                while (read < end) *write++ = *read++;
                return (int)(write - b);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static int GetFinalLengthAfterDecompress(char[] buffer, int originalContentLength, SubEntry[] subsArray, int subsCount)
        {
            int length = originalContentLength;
            for (int si = subsCount - 1; si >= 0; si--)
            {
                var t = subsArray[si];
                char symbol = t.S;
                int expansion = (t.C4 != '\0') ? 4 : (t.C3 != '\0') ? 3 : (t.C2 != '\0') ? 2 : 1;

                int cnt = 0;
                for (int i = 0; i < length; i++)
                    if (buffer[i] == symbol) cnt++;

                length = length - cnt + cnt * expansion;
            }
            return length;
        }
    }
}
