/*
 * StartMenuBackground.cs - Procedural plank background of the start menu
 *
 * This file is part of freeserf.net. freeserf.net is based on freeserf.
 *
 * freeserf.net is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * freeserf.net is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with freeserf.net. If not, see <http://www.gnu.org/licenses/>.
 */

using System;

namespace Freeserf.Render
{
    using PixelColor = Data.Sprite.Color;

    /// <summary>
    /// Size of the start menu and the range of the UI scale setting.
    /// </summary>
    public static class StartMenuLayout
    {
        public const int BoxWidth = 352;
        public const int BoxHeight = 200;
        public const int MinUiScale = 1;
        public const int MaxUiScale = 4;
        public const int DefaultUiScale = 2;

        /// <summary>
        /// Size in gui pixels of the background which covers the whole screen
        /// while the start menu is shown (with the base scaling, so it also
        /// covers the screen with every larger UI scale).
        /// </summary>
        public static Size BackgroundSize(Size screen)
        {
            if (screen == null || screen.Width <= 0 || screen.Height <= 0)
                return new Size(BoxWidth, BoxHeight);

            float factor = GuiScaling.For(screen).Scale;

            if (factor <= 0.0f)
                return new Size(BoxWidth, BoxHeight);

            // a small extra border against rounding
            int width = (int)Math.Ceiling(screen.Width / factor) + 4;
            int height = (int)Math.Ceiling(screen.Height / factor) + 4;

            return new Size(Math.Clamp(width, 1, 2048), Math.Clamp(height, 1, 2048));
        }
    }

    /// <summary>
    /// "Castle gate": vertical dark planks held by two riveted iron straps.
    /// Generated procedurally in gui pixels, so the gui scaling makes the
    /// pixels as chunky as the rest of the game graphics.
    /// </summary>
    public static class StartMenuBackground
    {
        public const int DefaultSeed = 21;
        public const int PlankWidth = 16;
        public const int BandHeight = 9;

        static readonly PixelColor Light = Rgb(0xa8, 0x74, 0x3c);
        static readonly PixelColor Mid = Rgb(0x6f, 0x43, 0x20);
        static readonly PixelColor Dark = Rgb(0x3f, 0x24, 0x10);
        static readonly PixelColor Gap = Rgb(0x1a, 0x0d, 0x06);
        static readonly PixelColor Iron = Rgb(0x45, 0x46, 0x4d);
        static readonly PixelColor IronHighlight = Rgb(0x8a, 0x8c, 0x96);
        static readonly PixelColor IronShadow = Rgb(0x1f, 0x20, 0x24);

        static PixelColor Rgb(byte r, byte g, byte b) => new PixelColor() { Red = r, Green = g, Blue = b, Alpha = 255 };

        struct Rgbf
        {
            public float R, G, B;

            public Rgbf(PixelColor c)
            {
                R = c.Red;
                G = c.Green;
                B = c.Blue;
            }

            public static Rgbf Mix(Rgbf a, Rgbf b, float t)
            {
                return new Rgbf() { R = a.R + (b.R - a.R) * t, G = a.G + (b.G - a.G) * t, B = a.B + (b.B - a.B) * t };
            }
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0f;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);

            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        /// <summary>
        /// Rows of the iron straps (relative to the top). The background is centered
        /// on the window and may be larger than the visible part (visibleHeight).
        /// The straps run at 17% and 77% of the visible height, behind the menu box,
        /// so they show left and right of it (castle gate).
        /// </summary>
        public static int[] BandRows(int height, int visibleHeight = 0)
        {
            if (visibleHeight <= 0 || visibleHeight > height)
                visibleHeight = height;

            int top = (height - visibleHeight) / 2;

            return new[]
            {
                top + (int)Math.Round(visibleHeight * 0.17),
                top + (int)Math.Round(visibleHeight * 0.77)
            };
        }

        /// <summary>
        /// Visible height of the background in gui pixels while the start menu is
        /// shown (0 = all of it).
        /// </summary>
        public static int VisibleHeight { get; set; } = 0;

        public static PixelColor[] GeneratePixels(int width, int height, int seed = DefaultSeed, int visibleHeight = 0)
        {
            var pixels = new PixelColor[width * height];
            var random = new System.Random(seed);
            int plankCount = width / PlankWidth + 2;
            var tones = new float[plankCount];

            for (int i = 0; i < plankCount; ++i)
                tones[i] = 0.2f + (float)random.NextDouble() * 0.6f;

            var light = new Rgbf(Light);
            var mid = new Rgbf(Mid);
            var dark = new Rgbf(Dark);
            var gap = new Rgbf(Gap);
            var iron = new Rgbf(Iron);
            var ironHighlight = new Rgbf(IronHighlight);
            var ironShadow = new Rgbf(IronShadow);
            var bands = BandRows(height, visibleHeight);

            for (int y = 0; y < height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    int plank = x / PlankWidth;
                    int lx = x % PlankWidth;
                    float grain = ValueNoise(x * 0.9f + plank * 7, y * 0.045f, seed) * 0.6f +
                                  ValueNoise(x * 1.6f, y * 0.18f, seed + 5) * 0.4f;
                    float value = tones[plank] * 0.65f + grain * 0.5f - 0.15f;
                    var color = value < 0.5f ?
                        Rgbf.Mix(dark, mid, Math.Max(0.0f, value * 2.0f)) :
                        Rgbf.Mix(mid, light, Math.Min(1.0f, (value - 0.5f) * 2.0f));

                    if (lx == 0)
                        color = gap;
                    else if (lx == 1)
                        color = Rgbf.Mix(color, light, 0.3f);
                    else if (lx == PlankWidth - 1)
                        color = Rgbf.Mix(color, dark, 0.55f);

                    foreach (int band in bands)
                    {
                        int ly = y - band;

                        if (ly >= 0 && ly < BandHeight)
                        {
                            float noise = ValueNoise(x * 0.3f, y * 0.3f, seed + 9) * 0.25f;
                            color = ly == 0 ? ironHighlight : ly == BandHeight - 1 ? ironShadow : Rgbf.Mix(iron, ironHighlight, noise);

                            // a rivet on every plank
                            int dx = x - (plank * PlankWidth + PlankWidth / 2);
                            int dy = ly - BandHeight / 2;

                            if (dx * dx + dy * dy <= 4)
                                color = dx + dy < 0 ? ironHighlight : Rgbf.Mix(iron, ironShadow, 0.4f);
                        }
                        else if (ly == BandHeight)
                            color = Rgbf.Mix(color, gap, 0.7f);
                        else if (ly == BandHeight + 1)
                            color = Rgbf.Mix(color, gap, 0.35f);
                    }

                    // darker with the distance from the menu box (works with every UI scale)
                    float outsideX = Math.Max(0.0f, Math.Abs(x - width * 0.5f) - StartMenuLayout.BoxWidth * 0.5f);
                    float outsideY = Math.Max(0.0f, Math.Abs(y - height * 0.5f) - StartMenuLayout.BoxHeight * 0.5f);
                    float distance = (float)Math.Sqrt(outsideX * outsideX + outsideY * outsideY);
                    float vignette = 1.0f - Math.Min(0.6f, distance / 300.0f);

                    pixels[y * width + x] = new PixelColor()
                    {
                        Red = (byte)Math.Clamp(color.R * vignette, 0, 255),
                        Green = (byte)Math.Clamp(color.G * vignette, 0, 255),
                        Blue = (byte)Math.Clamp(color.B * vignette, 0, 255),
                        Alpha = 255
                    };
                }
            }

            return pixels;
        }

        public static Data.Sprite Generate(int width, int height, int seed = DefaultSeed)
        {
            return Data.Sprite.CreateFromPixels((uint)width, (uint)height, GeneratePixels(width, height, seed, VisibleHeight));
        }

        /// <summary>
        /// Size of the generated background (set by the platform before the
        /// texture atlas is created). Null means no background.
        /// </summary>
        public static Size Size { get; set; } = null;
    }
}
