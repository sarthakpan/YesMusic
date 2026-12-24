using System;
using Tizen.NUI;

namespace YesMusic.Ui
{
    public static class Theme
    {
        public static event Action OnThemeChanged;

        private static bool isLight = false;
        public static bool IsLight
        {
            get => isLight;
            set
            {
                if (isLight != value)
                {
                    isLight = value;
                    OnThemeChanged?.Invoke();
                }
            }
        }

        private static bool isOled = false;
        public static bool IsOled
        {
            get => isOled;
            set
            {
                if (isOled != value)
                {
                    isOled = value;
                    OnThemeChanged?.Invoke();
                }
            }
        }

        public static void ToggleTheme()
        {
            IsLight = !IsLight;
        }

        // --- Core Surfaces (Deep Blue-Black / Midnight #0D111A or True OLED Black #000000 TV Palette) ---
        public static Color Background => IsLight ? new Color(0.96f, 0.97f, 0.98f, 1f) : IsOled ? new Color(0.0f, 0.0f, 0.0f, 1f) : new Color(0.051f, 0.067f, 0.102f, 1f); // #0D111A
        // Translucent Frosted Glass Surfaces
        public static Color Surface => IsLight ? new Color(1f, 1f, 1f, 0.92f) : IsOled ? new Color(0.06f, 0.06f, 0.08f, 0.92f) : new Color(0.086f, 0.110f, 0.165f, 0.85f);
        public static Color SurfaceHigh => IsLight ? new Color(0.92f, 0.94f, 0.97f, 1f) : IsOled ? new Color(0.10f, 0.11f, 0.15f, 0.96f) : new Color(0.125f, 0.165f, 0.250f, 0.92f);
        public static Color SurfaceFocused => IsLight ? new Color(0.85f, 0.89f, 0.96f, 1f) : IsOled ? new Color(0.12f, 0.16f, 0.24f, 1.0f) : new Color(0.160f, 0.210f, 0.330f, 1.0f);

        // --- Cards & Shelves ---
        public static Color CardBg => IsLight ? new Color(1f, 1f, 1f, 0.95f) : IsOled ? new Color(0.05f, 0.06f, 0.08f, 0.94f) : new Color(0.086f, 0.110f, 0.165f, 0.88f);
        public static Color CardInfo => IsLight ? new Color(1f, 1f, 1f, 0.96f) : IsOled ? new Color(0.05f, 0.06f, 0.08f, 0.94f) : new Color(0.086f, 0.110f, 0.165f, 0.88f);
        public static Color CardInfoFocused => IsLight ? new Color(0.90f, 0.92f, 0.97f, 1f) : IsOled ? new Color(0.12f, 0.16f, 0.24f, 1.0f) : new Color(0.160f, 0.210f, 0.330f, 1.0f);
        public static Color CardTextFocused => IsLight ? new Color(0.04f, 0.05f, 0.07f, 1f) : new Color(1f, 1f, 1f, 1f);

        // --- Neon Accents (Cyan #00F0FF, Magenta/Pink #FF2E93, Gold #FFD700) ---
        public static Color Accent => AccentPink;
        public static Color AccentPink => new Color(1.0f, 0.18f, 0.58f, 1.0f); // #FF2E93
        public static Color AccentCyan => new Color(0.0f, 0.94f, 1.0f, 1.0f); // #00F0FF
        public static Color AccentGold => new Color(1.0f, 0.84f, 0.0f, 1.0f); // #FFD700
        public static Color AccentGlow => new Color(0.0f, 0.94f, 1.0f, 0.40f);
        public static Color FocusRingCyan => new Color(0.0f, 0.94f, 1.0f, 1.0f);
        public static Color FocusRingGold => new Color(1.0f, 0.84f, 0.0f, 1.0f);
        public static Color FocusRing => FocusRingCyan;
        public static Color AccentPurple => new Color(0.72f, 0.28f, 0.98f, 1f);
        public static Color AccentPurpleGlow => new Color(0.72f, 0.28f, 0.98f, 0.35f);
        public static Color Success => new Color(0.15f, 0.82f, 0.42f, 1f);

        // --- Typography ---
        public static Color Text => IsLight ? new Color(0.06f, 0.07f, 0.10f, 1f) : new Color(0.98f, 0.98f, 1f, 1f);
        public static Color TextDim => IsLight ? new Color(0.38f, 0.42f, 0.50f, 1f) : new Color(0.60f, 0.65f, 0.75f, 1f);
        public static Color TextMuted => IsLight ? new Color(0.52f, 0.56f, 0.64f, 1f) : new Color(0.42f, 0.46f, 0.56f, 1f);

        // --- Overlays & Glass Borders ---
        public static Color Scrim => IsLight ? new Color(0.92f, 0.93f, 0.96f, 0.88f) : new Color(0.020f, 0.025f, 0.038f, 0.92f);
        public static Color Panel => IsLight ? new Color(1f, 1f, 1f, 0.98f) : new Color(0.080f, 0.100f, 0.150f, 0.85f);
        public static Color PanelLine => IsLight ? new Color(0f, 0f, 0f, 0.08f) : new Color(1f, 1f, 1f, 0.08f);
        public static Color Border => IsLight ? new Color(0.85f, 0.88f, 0.93f, 1f) : new Color(1f, 1f, 1f, 0.08f);
        public static Color GlassBorder => IsLight ? new Color(0f, 0f, 0f, 0.08f) : new Color(1f, 1f, 1f, 0.12f);
        public static Color MiniPlayerBg => IsLight ? new Color(1f, 1f, 1f, 0.98f) : IsOled ? new Color(0.05f, 0.06f, 0.08f, 0.95f) : new Color(0.086f, 0.110f, 0.165f, 0.94f);
        public static Color MiniPlayerFocused => IsLight ? new Color(0.92f, 0.94f, 0.98f, 1f) : IsOled ? new Color(0.11f, 0.15f, 0.23f, 1.0f) : new Color(0.145f, 0.185f, 0.280f, 1.0f);

        // --- Buttons ---
        public static Color GlassButton => IsLight ? new Color(0.92f, 0.94f, 0.97f, 0.92f) : new Color(1f, 1f, 1f, 0.08f);
        public static Color GlassButtonFocused => AccentPink;

        // --- Typography Sizing for 10-foot TV viewing ---
        public const float HeroTitleSize = 46f;
        public const float TitleSize = 34f;
        public const float SubtitleSize = 26f;
        public const float BodySize = 22f;
        public const float SmallSize = 17f;

        // --- Dimensions & Radii ---
        public const int HeaderHeight = 90;
        public const int RailWidth = 120;
        public const int RailExpandedWidth = 320;
        public const int CardWidth = 246;
        public const int CardGap = 26;
        public const int CardInfoHeight = 84;
        public const int CardRadius = 20;
        public const float FocusScale = 1.06f;
        public const int FocusMargin = 24;
        public const int RowHeight = 420;
        public const int PanelRadius = 24;

        public static int ThumbHeight(int cardWidth) => cardWidth; // 1:1 Square Album Artwork for Music!
        public static int CardHeight(int cardWidth) => cardWidth + CardInfoHeight;

        public struct AmbientPalette
        {
            public Color Primary, Secondary, Tertiary, Glow;
            public Color primary => Primary;
            public Color secondary => Secondary;
            public Color tertiary => Tertiary;
            public Color glow => Glow;
            public float R1, G1, B1, R2, G2, B2, R3, G3, B3;

            public AmbientPalette(float r1, float g1, float b1, float r2, float g2, float b2, float r3, float g3, float b3)
            {
                R1 = r1; G1 = g1; B1 = b1;
                R2 = r2; G2 = g2; B2 = b2;
                R3 = r3; G3 = g3; B3 = b3;
                Primary = new Color(r1, g1, b1, 1f);
                Secondary = new Color(r2, g2, b2, 1f);
                Tertiary = new Color(r3, g3, b3, 1f);
                Glow = new Color(r1, g1, b1, 0.45f);
            }

            public void Deconstruct(out Color p, out Color s, out Color t, out Color g)
            {
                p = Primary; s = Secondary; t = Tertiary; g = Glow;
            }

            public Color Blend(float t, float alpha = 0.30f)
            {
                if (t < 0.5f)
                {
                    float factor = t * 2f;
                    return new Color(
                        R1 * (1f - factor) + R2 * factor,
                        G1 * (1f - factor) + G2 * factor,
                        B1 * (1f - factor) + B2 * factor,
                        alpha
                    );
                }
                else
                {
                    float factor = (t - 0.5f) * 2f;
                    return new Color(
                        R2 * (1f - factor) + R3 * factor,
                        G2 * (1f - factor) + G3 * factor,
                        B2 * (1f - factor) + B3 * factor,
                        alpha
                    );
                }
            }
        }

        private static readonly AmbientPalette[] CuratedPalettes = new AmbientPalette[]
        {
            new AmbientPalette(1.00f, 0.17f, 0.35f, 0.55f, 0.15f, 0.95f, 0.95f, 0.45f, 0.15f), // Neon Coral & Violet
            new AmbientPalette(0.85f, 0.10f, 0.45f, 0.35f, 0.10f, 0.85f, 0.15f, 0.50f, 0.95f), // Electric Magenta & Indigo
            new AmbientPalette(0.00f, 0.85f, 0.85f, 0.20f, 0.35f, 0.95f, 0.00f, 0.95f, 0.60f), // Ocean Cyan & Deep Blue
            new AmbientPalette(1.00f, 0.45f, 0.10f, 0.95f, 0.15f, 0.30f, 1.00f, 0.80f, 0.10f), // Sunset Amber & Ruby
            new AmbientPalette(0.60f, 0.15f, 0.95f, 0.95f, 0.15f, 0.65f, 0.25f, 0.65f, 1.00f), // Cyber Purple & Pink
            new AmbientPalette(0.05f, 0.80f, 0.55f, 0.10f, 0.55f, 0.95f, 0.00f, 0.95f, 0.85f), // Aurora Emerald & Teal
            new AmbientPalette(0.95f, 0.20f, 0.25f, 0.85f, 0.55f, 0.10f, 0.65f, 0.10f, 0.50f), // Warm Crimson & Gold
            new AmbientPalette(0.25f, 0.45f, 1.00f, 0.70f, 0.25f, 0.95f, 0.00f, 0.85f, 0.75f), // Vivid Sapphire & Amethyst
            new AmbientPalette(0.95f, 0.10f, 0.55f, 1.00f, 0.60f, 0.15f, 0.50f, 0.10f, 0.80f), // Electric Berry & Tangerine
            new AmbientPalette(0.10f, 0.70f, 0.95f, 0.40f, 0.20f, 0.90f, 0.95f, 0.20f, 0.60f), // Neon Blue & Violet
            new AmbientPalette(1.00f, 0.30f, 0.20f, 0.80f, 0.10f, 0.60f, 1.00f, 0.75f, 0.20f), // Scarlet & Plum
            new AmbientPalette(0.15f, 0.85f, 0.70f, 0.15f, 0.40f, 0.95f, 0.55f, 0.95f, 0.30f)  // Tropical Lagoon & Lime
        };

        // Dynamic Ambient Glow Palettes: Curated harmonic color aura pairs for fluid player & playlist backdrop
        public static AmbientPalette GetAmbientPalette(string seed)
        {
            if (string.IsNullOrEmpty(seed))
            {
                return CuratedPalettes[0];
            }
            uint hash = 2166136261;
            foreach (char c in seed)
            {
                hash = (hash ^ c) * 16777619;
            }
            return CuratedPalettes[hash % (uint)CuratedPalettes.Length];
        }

        public static string Image(string name)
        {
            string imgDir = System.IO.Path.Combine(Tizen.Applications.Application.Current.DirectoryInfo.Resource, "images");
            if (name.EndsWith(".svg") || name.EndsWith(".png"))
            {
                return System.IO.Path.Combine(imgDir, name);
            }
            string svg = System.IO.Path.Combine(imgDir, name + ".svg");
            if (System.IO.File.Exists(svg)) return svg;
            return System.IO.Path.Combine(imgDir, name + ".png");
        }

        public static string Icon(string name)
        {
            string iconDir = System.IO.Path.Combine(Tizen.Applications.Application.Current.DirectoryInfo.Resource, "icons");
            string svg = System.IO.Path.Combine(iconDir, name + ".svg");
            if (System.IO.File.Exists(svg)) return svg;
            return System.IO.Path.Combine(iconDir, name + ".png");
        }

        public static Color Rgb(int rgb) =>
            new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);

        public static Color Hsv(float h, float s, float v, float alpha = 1f)
        {
            h = (h % 1.0f + 1.0f) % 1.0f;
            float r, g, b;
            if (s <= 0.0001f)
            {
                r = g = b = v;
            }
            else
            {
                float varH = h * 6f;
                int i = (int)Math.Floor(varH);
                float f = varH - i;
                float p = v * (1f - s);
                float q = v * (1f - s * f);
                float t = v * (1f - s * (1f - f));

                switch (i % 6)
                {
                    case 0: r = v; g = t; b = p; break;
                    case 1: r = q; g = v; b = p; break;
                    case 2: r = p; g = v; b = t; break;
                    case 3: r = p; g = q; b = v; break;
                    case 4: r = t; g = p; b = v; break;
                    default: r = v; g = p; b = q; break;
                }
            }
            return new Color(r, g, b, alpha);
        }
    }
}
