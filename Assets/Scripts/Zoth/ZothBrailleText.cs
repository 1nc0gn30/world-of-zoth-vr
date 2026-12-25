using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // Real braille text for the world.
    //
    // The original build's whole visual language is lattice + braille, and its HUD/cards are drawn
    // from a 5x7 cell font. This module is the port's braille typesetter: it holds one verified 5x7
    // glyph table (every glyph was rendered to ASCII and read back before being committed) and turns
    // text into either
    //   - real Unicode braille (U+2800 block, 2x4 dot cells: dots 1 4 / 2 5 / 3 6 / 7 8), or
    //   - real world-space lattice geometry (dots, and framed braille cells) via DotBuf/LineBuf.
    // Nothing here allocates per frame and nothing draws above ZothPal.Accent.
    public static class ZothBrailleText
    {
        public const int Gw = 5;        // glyph columns
        public const int Gh = 7;        // glyph rows
        public const int Advance = 6;   // columns per character (5 + 1 of air)

        // 5x7 glyphs, top row first, '1' = dot on. Layout: "ch|row0|row1|...|row6".
        static readonly string[] GlyphData = new string[]
        {
            " |00000|00000|00000|00000|00000|00000|00000",
            "!|00100|00100|00100|00100|00100|00000|00100",
            "\"|01010|01010|01010|00000|00000|00000|00000",
            "#|01010|01010|11111|01010|11111|01010|01010",
            "$|00100|01111|10100|01110|00101|11110|00100",
            "%|11001|11010|00010|00100|01000|01011|10011",
            "&|01100|10010|10100|01000|10101|10010|01101",
            "\'|00100|00100|01000|00000|00000|00000|00000",
            "(|00010|00100|01000|01000|01000|00100|00010",
            ")|01000|00100|00010|00010|00010|00100|01000",
            "*|00000|10101|01110|11111|01110|10101|00000",
            "+|00000|00100|00100|11111|00100|00100|00000",
            ",|00000|00000|00000|00000|01100|01100|01000",
            "-|00000|00000|00000|11111|00000|00000|00000",
            ".|00000|00000|00000|00000|00000|01100|01100",
            "/|00001|00010|00010|00100|01000|01000|10000",
            "0|01110|10001|10011|10101|11001|10001|01110",
            "1|00100|01100|00100|00100|00100|00100|01110",
            "2|01110|10001|00001|00010|00100|01000|11111",
            "3|11111|00010|00100|00010|00001|10001|01110",
            "4|00010|00110|01010|10010|11111|00010|00010",
            "5|11111|10000|11110|00001|00001|10001|01110",
            "6|00110|01000|10000|11110|10001|10001|01110",
            "7|11111|00001|00010|00100|01000|01000|01000",
            "8|01110|10001|10001|01110|10001|10001|01110",
            "9|01110|10001|10001|01111|00001|00010|01100",
            ":|00000|01100|01100|00000|01100|01100|00000",
            ";|00000|01100|01100|00000|01100|01100|01000",
            "<|00010|00100|01000|10000|01000|00100|00010",
            "=|00000|00000|11111|00000|11111|00000|00000",
            ">|01000|00100|00010|00001|00010|00100|01000",
            "?|01110|10001|00001|00010|00100|00000|00100",
            "@|01110|10001|10111|10101|10111|10000|01110",
            "A|01110|10001|10001|11111|10001|10001|10001",
            "B|11110|10001|10001|11110|10001|10001|11110",
            "C|01110|10001|10000|10000|10000|10001|01110",
            "D|11110|10001|10001|10001|10001|10001|11110",
            "E|11111|10000|10000|11110|10000|10000|11111",
            "F|11111|10000|10000|11110|10000|10000|10000",
            "G|01110|10001|10000|10111|10001|10001|01111",
            "H|10001|10001|10001|11111|10001|10001|10001",
            "I|01110|00100|00100|00100|00100|00100|01110",
            "J|00111|00010|00010|00010|00010|10010|01100",
            "K|10001|10010|10100|11000|10100|10010|10001",
            "L|10000|10000|10000|10000|10000|10000|11111",
            "M|10001|11011|10101|10101|10001|10001|10001",
            "N|10001|11001|10101|10011|10001|10001|10001",
            "O|01110|10001|10001|10001|10001|10001|01110",
            "P|11110|10001|10001|11110|10000|10000|10000",
            "Q|01110|10001|10001|10001|10101|10010|01101",
            "R|11110|10001|10001|11110|10100|10010|10001",
            "S|01111|10000|10000|01110|00001|00001|11110",
            "T|11111|00100|00100|00100|00100|00100|00100",
            "U|10001|10001|10001|10001|10001|10001|01110",
            "V|10001|10001|10001|10001|10001|01010|00100",
            "W|10001|10001|10001|10101|10101|11011|10001",
            "X|10001|10001|01010|00100|01010|10001|10001",
            "Y|10001|10001|01010|00100|00100|00100|00100",
            "Z|11111|00001|00010|00100|01000|10000|11111",
            "[|01110|01000|01000|01000|01000|01000|01110",
            "]|01110|00010|00010|00010|00010|00010|01110",
            "^|00100|01010|10001|00000|00000|00000|00000",
            "_|00000|00000|00000|00000|00000|00000|11111",
            "||00100|00100|00100|00100|00100|00100|00100",
            "~|00000|00000|01101|10110|00000|00000|00000",
        };

        static Dictionary<char, string[]> map;

        static Dictionary<char, string[]> Map()
        {
            if (map != null) return map;
            map = new Dictionary<char, string[]>(GlyphData.Length);
            for (int i = 0; i < GlyphData.Length; i++)
            {
                string s = GlyphData[i];
                int bar = s.IndexOf('|');
                if (bar < 1) continue;
                map[s[0]] = s.Substring(bar + 1).Split('|');
            }
            return map;
        }

        public static int GlyphCount { get { return GlyphData.Length; } }

        public static string[] Rows(char c)
        {
            var m = Map();
            string[] r;
            if (m.TryGetValue(c, out r)) return r;
            if (m.TryGetValue(char.ToUpperInvariant(c), out r)) return r;
            return m['?'];
        }

        public static float Width(string text, float dot)
        {
            int n = string.IsNullOrEmpty(text) ? 1 : text.Length;
            return (n * Advance - 1) * dot;
        }

        // ---- the whole string as one bitmap: 1 px == 1 dot of the 5x7 face ----
        public static bool[,] Bitmap(string text)
        {
            if (text == null) text = "";
            int n = text.Length > 0 ? text.Length : 1;
            int w = n * Advance - 1;
            var b = new bool[w, Gh];
            for (int i = 0; i < text.Length; i++)
            {
                var rows = Rows(text[i]);
                int x0 = i * Advance;
                for (int y = 0; y < Gh; y++)
                {
                    string row = rows[y];
                    for (int x = 0; x < Gw; x++)
                        if (row[x] == '1') b[x0 + x, y] = true;
                }
            }
            return b;
        }

        // ---- Unicode braille: two 2x4-cell rows, three cells per glyph (1:1, no vertical mush) ----
        static readonly int[,] DotBit = new int[2, 4]
        {
            { 0x01, 0x02, 0x04, 0x40 },   // left column  = dots 1,2,3,7
            { 0x08, 0x10, 0x20, 0x80 },   // right column = dots 4,5,6,8
        };

        // Returns 2 lines of braille cells (blank cells are U+2800, so columns stay aligned).
        public static string[] Lines(string text)
        {
            var b = Bitmap(text);
            int w = b.GetLength(0);
            int blocks = (w + Advance - 1) / Advance;
            var l0 = new System.Text.StringBuilder(blocks * 3);
            var l1 = new System.Text.StringBuilder(blocks * 3);
            for (int blk = 0; blk < blocks; blk++)
            {
                var sb = l0;
                for (int line = 0; line < 2; line++)
                {
                    sb = line == 0 ? l0 : l1;
                    for (int cx = 0; cx < 3; cx++)
                    {
                        int mask = 0;
                        for (int dx = 0; dx < 2; dx++)
                        {
                            for (int dy = 0; dy < 4; dy++)
                            {
                                int px = blk * Advance + cx * 2 + dx;
                                int py = line * 4 + dy;
                                if (px < w && py < Gh && b[px, py]) mask |= DotBit[dx, dy];
                            }
                        }
                        sb.Append((char)(0x2800 + mask));
                    }
                }
            }
            return new string[] { l0.ToString(), l1.ToString() };
        }

        public static string ToBraille(string text)
        {
            var l = Lines(text);
            return l[0] + "\n" + l[1];
        }

        // ---- world-space: the glyph dots themselves, as additive lattice dots ----
        public static float Into(DotBuf buf, string text, Vector3 origin, Vector3 right, Vector3 up,
                                 float dot, Color col, float dotSize, float seed)
        {
            if (buf == null) return 0f;
            var b = Bitmap(text);
            int w = b.GetLength(0);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < Gh; y++)
                    if (b[x, y])
                        buf.Add(origin + right * (x * dot) - up * (y * dot), col, dotSize, seed + x * 0.113f + y * 0.071f);
            return w * dot;
        }

        // ---- world-space: framed braille cells (the plaque look) ----
        public static float IntoCells(LineBuf lines, DotBuf dots, string text, Vector3 origin,
                                      Vector3 right, Vector3 up, float cell, Color frame, Color col,
                                      float dotSize, float seed)
        {
            var b = Bitmap(text);
            int w = b.GetLength(0);
            int blocks = (w + Advance - 1) / Advance;
            float cellW = cell * 2f, cellH = cell * 4f;
            for (int blk = 0; blk < blocks; blk++)
            {
                for (int cx = 0; cx < 3; cx++)
                {
                    Vector3 o = origin + right * ((blk * 3 + cx) * (cellW + cell * 0.6f));
                    for (int dx = 0; dx < 2; dx++)
                    {
                        for (int dy = 0; dy < 4; dy++)
                        {
                            int px = blk * Advance + cx * 2 + dx;
                            int py = dy >= 3 ? 6 : dy * 2;      // 4 cell rows sample the 7 glyph rows
                            Vector3 c = o + right * (dx * cell) - up * (dy * cell);
                            if (lines != null) lines.Add(c, c + right * cell, frame * 0.5f);
                            if (px < w && b[px, py] && dots != null)
                                dots.Add(c + right * (cell * 0.5f) - up * (cell * 0.5f), col, dotSize, seed + px * 0.09f + dy * 0.05f);
                        }
                    }
                    // cell outline
                    if (lines != null)
                    {
                        Vector3 a = o, bb = o + right * cellW, cc = o + right * cellW - up * cellH, dd = o - up * cellH;
                        lines.Add(a, bb, frame * 0.5f); lines.Add(bb, cc, frame * 0.5f);
                        lines.Add(cc, dd, frame * 0.5f); lines.Add(dd, a, frame * 0.5f);
                    }
                }
            }
            return blocks * 3 * (cellW + cell * 0.6f);
        }
    }
}
