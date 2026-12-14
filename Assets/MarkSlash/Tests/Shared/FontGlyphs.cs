using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MarkSlash.Tests
{
    // Reads which characters a TrueType file has a glyph for (its 'cmap' table), straight from the
    // file, so a missing character shows up in a test instead of as an empty box on screen.
    public static class FontGlyphs
    {
        static readonly Dictionary<string, HashSet<int>> Cache = new Dictionary<string, HashSet<int>>();

        public static string PathOf(Font font) =>
            Path.Combine(Application.dataPath, "MarkSlash", "Fonts", font.name + ".ttf");

        public static HashSet<int> Of(Font font) => Load(PathOf(font));

        public static HashSet<int> Load(string path)
        {
            if (Cache.TryGetValue(path, out var known))
                return known;
            var codes = Read(File.ReadAllBytes(path));
            Cache[path] = codes;
            return codes;
        }

        // Characters of text that the font cannot draw. Line breaks need no glyph.
        public static string Missing(Font font, string text)
        {
            var codes = Of(font);
            var missing = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int c = char.ConvertToUtf32(text, i);
                if (char.IsSurrogatePair(text, i))
                    i++;
                if (c == '\n' || c == '\r')
                    continue;
                if (!codes.Contains(c))
                    missing.Append(char.ConvertFromUtf32(c));
            }
            return missing.ToString();
        }

        static HashSet<int> Read(byte[] data)
        {
            int tables = U16(data, 4);
            int cmap = -1;
            for (int i = 0; i < tables; i++)
            {
                int entry = 12 + i * 16;
                if (Encoding.ASCII.GetString(data, entry, 4) == "cmap")
                    cmap = (int)U32(data, entry + 8);
            }
            if (cmap < 0)
                throw new InvalidDataException("no cmap table");

            // Prefer the full Unicode table (format 12), else the basic one (format 4).
            int best = -1, bestFormat = 0;
            int count = U16(data, cmap + 2);
            for (int i = 0; i < count; i++)
            {
                int record = cmap + 4 + i * 8;
                int platform = U16(data, record), encoding = U16(data, record + 2);
                int offset = cmap + (int)U32(data, record + 4);
                int format = U16(data, offset);
                bool unicode = platform == 0 || (platform == 3 && (encoding == 1 || encoding == 10));
                if (!unicode || (format != 4 && format != 12))
                    continue;
                if (format > bestFormat)
                {
                    best = offset;
                    bestFormat = format;
                }
            }
            if (best < 0)
                throw new InvalidDataException("no Unicode cmap subtable");
            return bestFormat == 12 ? Format12(data, best) : Format4(data, best);
        }

        static HashSet<int> Format4(byte[] data, int at)
        {
            var codes = new HashSet<int>();
            int segments = U16(data, at + 6) / 2;
            int ends = at + 14, starts = ends + segments * 2 + 2, deltas = starts + segments * 2, ranges = deltas + segments * 2;
            for (int s = 0; s < segments; s++)
            {
                int end = U16(data, ends + s * 2), start = U16(data, starts + s * 2);
                int delta = (short)U16(data, deltas + s * 2), range = U16(data, ranges + s * 2);
                for (int c = start; c <= end && c != 0xFFFF; c++)
                {
                    int glyph;
                    if (range == 0)
                        glyph = (c + delta) & 0xFFFF;
                    else
                    {
                        int g = U16(data, ranges + s * 2 + range + (c - start) * 2);
                        glyph = g == 0 ? 0 : (g + delta) & 0xFFFF;
                    }
                    if (glyph != 0)
                        codes.Add(c);
                }
            }
            return codes;
        }

        static HashSet<int> Format12(byte[] data, int at)
        {
            var codes = new HashSet<int>();
            long groups = U32(data, at + 12);
            for (long g = 0; g < groups; g++)
            {
                int group = at + 16 + (int)g * 12;
                long start = U32(data, group), end = U32(data, group + 4), glyph = U32(data, group + 8);
                for (long c = start; c <= end; c++)
                {
                    if (glyph + (c - start) != 0)
                        codes.Add((int)c);
                }
            }
            return codes;
        }

        static int U16(byte[] d, int i) => (d[i] << 8) | d[i + 1];
        static long U32(byte[] d, int i) => ((long)d[i] << 24) | ((long)d[i + 1] << 16) | ((long)d[i + 2] << 8) | d[i + 3];
    }
}
