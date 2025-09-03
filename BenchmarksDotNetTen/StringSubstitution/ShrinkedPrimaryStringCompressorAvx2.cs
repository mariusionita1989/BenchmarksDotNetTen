using System.Buffers;
using System.Runtime.CompilerServices;

namespace BenchmarksDotNetTen.StringSubstitution
{
    public unsafe static class ShrinkedPrimaryStringCompressorAvx2
    {
        private const string AvailableExtraSymbols = "EFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        private const char HeaderSeparator = '|';
        private const char RuleSeparator = ';';
        private const char KeyValueSeparator = '=';

        private struct SubEntry
        {
            public char S;
            public char C1;
            public char C2;
        }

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

            int[] freq = ArrayPool<int>.Shared.Rent(65536);

            ushort[]? touchedHeap = null;
            ushort* touchedStackPtr = stackalloc ushort[512];
            Span<ushort> touchedSpanLocal = new Span<ushort>(touchedStackPtr, 512);

            try
            {
                int symbolIndex = 0;

                while (symbolIndex < maxSubs && length >= 2)
                {
                    int touchedCount = 0;
                    int lenMinus1 = length - 1;

                    if (lenMinus1 <= 512)
                        touchedSpanLocal = new Span<ushort>(touchedStackPtr, lenMinus1);
                    else
                    {
                        if (touchedHeap is null || touchedHeap.Length < lenMinus1)
                        {
                            if (touchedHeap is not null) ArrayPool<ushort>.Shared.Return(touchedHeap);
                            touchedHeap = ArrayPool<ushort>.Shared.Rent(lenMinus1);
                        }
                        touchedSpanLocal = new Span<ushort>(touchedHeap, 0, lenMinus1);
                    }

                    fixed (char* bPtr = buffer)
                    fixed (int* fPtr = freq)
                    {
                        char* cur = bPtr;
                        int* freqBase = fPtr;
                        for (int i = 0; i < lenMinus1; i++)
                        {
                            ushort key = (ushort)((cur[i] << 8) | cur[i + 1]);
                            if (freqBase[key] == 0) touchedSpanLocal[touchedCount++] = key;
                            freqBase[key]++;
                        }
                    }

                    if (touchedCount == 0) break;

                    int maxCount = 0;
                    int maxKey = 0;
                    for (int ti = 0; ti < touchedCount; ti++)
                    {
                        int k = touchedSpanLocal[ti];
                        int c = freq[k];
                        if (c > maxCount) { maxCount = c; maxKey = k; }
                    }

                    for (int ti = 0; ti < touchedCount; ti++)
                        freq[touchedSpanLocal[ti]] = 0;

                    if (maxCount < 2) break;

                    char symbol = AvailableExtraSymbols[symbolIndex++];
                    char c1 = (char)(maxKey >> 8);
                    char c2 = (char)(maxKey & 0xFF);

                    subsArray[subsCount++] = new SubEntry { S = symbol, C1 = c1, C2 = c2 };

                    length = ReplacePairsUnsafe(buffer, length, c1, c2, symbol);
                }

                if (subsCount == 0)
                    return new string(buffer, 0, length);

                int approxHeaderLen = subsCount * 4;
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
                ArrayPool<int>.Shared.Return(freq);
                ArrayPool<char>.Shared.Return(buffer);
                ArrayPool<SubEntry>.Shared.Return(subsArray);
                if (touchedHeap is not null) ArrayPool<ushort>.Shared.Return(touchedHeap);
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
                                C1 = rule[2],
                                C2 = rule.Length > 3 ? rule[3] : '\0'
                            };
                        }
                        start = i + 1;
                    }
                }

                if (subsCount == 0) return content.ToString();

                int estimatedOut = Math.Max(content.Length * 2, 8);
                char[] src = ArrayPool<char>.Shared.Rent(estimatedOut);
                try
                {
                    content.CopyTo(src);
                    int length = content.Length;

                    for (int si = subsCount - 1; si >= 0; si--)
                    {
                        var t = subsArray[si];
                        char symbol = t.S;
                        char c1 = t.C1;
                        char c2 = t.C2;

                        int needed = Math.Max(length * (c2 == '\0' ? 1 : 2), 8);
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
                            if (c2 == '\0')
                            {
                                for (int j = 0; j < length; j++)
                                {
                                    char cur = src[j];
                                    dest[w++] = cur == symbol ? c1 : cur;
                                }
                            }
                            else
                            {
                                for (int j = 0; j < length; j++)
                                {
                                    char cur = src[j];
                                    if (cur == symbol)
                                    {
                                        dest[w++] = c1;
                                        dest[w++] = c2;
                                    }
                                    else
                                    {
                                        dest[w++] = cur;
                                    }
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
        private static int ReplacePairsUnsafe(char[] buffer, int length, char c1, char c2, char symbol)
        {
            fixed (char* b = buffer)
            {
                char* read = b;
                char* write = b;
                char* end = b + length;
                char c1l = c1;
                char c2l = c2;
                char sym = symbol;

                while (read + 1 < end)
                {
                    if (read[0] == c1l && read[1] == c2l)
                    {
                        *write++ = sym;
                        read += 2;
                    }
                    else
                    {
                        *write++ = *read++;
                    }
                }

                if (read < end) *write++ = *read;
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
                char c2 = t.C2;
                if (c2 == '\0')
                {
                    int cnt = 0;
                    for (int i = 0; i < length; i++) if (buffer[i] == symbol) cnt++;
                    length = length - cnt + cnt;
                }
                else
                {
                    int cnt = 0;
                    for (int i = 0; i < length; i++) if (buffer[i] == symbol) cnt++;
                    length = length - cnt + cnt * 2;
                }
            }
            return length;
        }
    }
}
