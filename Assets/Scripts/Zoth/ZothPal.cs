using UnityEngine;

namespace Zoth
{
    // 1nc0gn30 palette (web build pal.js). Red is reserved for enemies / the hostile system.
    // Colours are returned in linear space: the player is built with ColorSpace.Linear,
    // and vertex colours are not gamma-corrected by Unity, so a raw sRGB value would wash out.
    public static class ZothPal
    {
        public static readonly Color BK = Hex("#060504");
        public static readonly Color GD = Hex("#f5b82e");
        public static readonly Color DG = Hex("#8a6514");
        public static readonly Color DDG = Hex("#3c2c0a");
        public static readonly Color BONE = Hex("#ece4d2");
        public static readonly Color COAL = Hex("#121212");
        public static readonly Color ASH = Hex("#3a3a3a");
        public static readonly Color RED = Hex("#dc3228");
        public static readonly Color RED2 = Hex("#8c1e14");
        public static readonly Color RED3 = Hex("#460e0a");
        public static readonly Color CORE = Hex("#ffe6c8");

        public struct Theme
        {
            public string name;
            public Color GD, DG, DDG;
        }

        public static readonly Theme[] Themes = new Theme[]
        {
            new Theme { name = "gold 1nc0gn30",     GD = Hex("#f5b82e"), DG = Hex("#8a6514"), DDG = Hex("#3c2c0a") },
            new Theme { name = "cyan sub-lattice",  GD = Hex("#22d3ee"), DG = Hex("#0e7490"), DDG = Hex("#164e63") },
            new Theme { name = "emerald matrix",    GD = Hex("#4ade80"), DG = Hex("#15803d"), DDG = Hex("#14532d") },
            new Theme { name = "violet abyss",      GD = Hex("#a78bfa"), DG = Hex("#6d28d9"), DDG = Hex("#3b0764") },
            new Theme { name = "crimson overclock", GD = Hex("#fb7185"), DG = Hex("#be123c"), DDG = Hex("#4c0519") },
        };

        public static int ThemeIndex;

        public static Color Accent { get { return Themes[ThemeIndex].GD; } }
        public static Color AccentDim { get { return Themes[ThemeIndex].DG; } }
        public static Color AccentDeep { get { return Themes[ThemeIndex].DDG; } }

        public static string ThemeName(int i) { return Themes[((i % Themes.Length) + Themes.Length) % Themes.Length].name; }

        public static Color Hex(string h)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(h, out c)) c = Color.magenta;
            return c.linear;
        }

        public static Color Scale(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }
    }

    // Deterministic LCG identical to the web build's rng() so the generated
    // districts, treelines and voxel fields match the browser game one-to-one.
    public class ZothRng
    {
        uint s;

        public ZothRng(int seed)
        {
            unchecked { s = (uint)seed; if (s == 0u) s = 1u; }
        }

        public float Next()
        {
            unchecked { s = s * 1664525u + 1013904223u; }
            return s / 4294967296f;
        }

        public float Range(float a, float b) { return a + (b - a) * Next(); }
    }
}
