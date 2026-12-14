/*
 * TitleScreenData.cs - Title picture and intro music of the original DOS game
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
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Freeserf.Data
{
    /// <summary>
    /// The DOS version ships the title picture (SERFTITL.LBM) and the intro
    /// music (MPUINTRO.XMI for General MIDI, ADLINTRO.XMI for AdLib) as
    /// separate files next to SPAE.PA/SPAU.PA. If they are found, a title
    /// screen is shown on start.
    /// </summary>
    public sealed class TitleScreenData
    {
        public const string PictureFileName = "SERFTITL.LBM";
        public static readonly string[] MusicFileNames = { "MPUINTRO.XMI", "ADLINTRO.XMI" };

        // The picture is scaled to fit into the 640x480 GUI.
        const int TargetWidth = GuiScaling.DesignWidth;
        const int TargetHeight = GuiScaling.DesignHeight;
        const int SuperSampling = 4;

        /// <summary>
        /// The title screen data that was found for the current data source (or null).
        /// </summary>
        public static TitleScreenData Current { get; set; } = null;

        public Sprite Picture { get; private set; }
        public int PictureWidth => (int)(Picture?.Width ?? 0);
        public int PictureHeight => (int)(Picture?.Height ?? 0);
        public byte[] IntroMusic { get; private set; }

        TitleScreenData()
        {

        }

        public static IEnumerable<string> GetSearchDirectories(DataSource dataSource)
        {
            var directories = new List<string>();

            void Add(string directory)
            {
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return;

                directory = System.IO.Path.GetFullPath(directory);

                if (!directories.Contains(directory))
                    directories.Add(directory);
            }

            var path = dataSource?.Path;

            if (!string.IsNullOrEmpty(path))
            {
                if (File.Exists(path))
                    Add(System.IO.Path.GetDirectoryName(path));
                else
                    Add(path);
            }

            Add(Environment.CurrentDirectory);

            return directories;
        }

        public static TitleScreenData Load(DataSource dataSource)
        {
            try
            {
                return Load(GetSearchDirectories(dataSource));
            }
            catch (Exception ex)
            {
                Log.Warn.Write(ErrorSystemType.Data, $"Unable to load the title screen: {ex.Message}");
                return null;
            }
        }

        public static TitleScreenData Load(IEnumerable<string> directories)
        {
            foreach (var directory in directories)
            {
                var picturePath = FindFile(directory, PictureFileName);

                if (picturePath == null)
                    continue;

                var picture = LoadPicture(File.ReadAllBytes(picturePath));

                if (picture == null)
                    continue;

                byte[] music = null;

                foreach (var musicFileName in MusicFileNames)
                {
                    var musicPath = FindFile(directory, musicFileName);

                    if (musicPath != null)
                    {
                        music = File.ReadAllBytes(musicPath);
                        break;
                    }
                }

                Log.Info.Write(ErrorSystemType.Data, $"Found title screen in '{directory}'" + (music == null ? " (without intro music)." : "."));

                return new TitleScreenData()
                {
                    Picture = picture,
                    IntroMusic = music
                };
            }

            return null;
        }

        static string FindFile(string directory, string fileName)
        {
            try
            {
                // DOS file names may be stored in any case.
                return Directory.EnumerateFiles(directory)
                    .FirstOrDefault(file => string.Equals(System.IO.Path.GetFileName(file), fileName, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Decodes an IFF picture and scales it to fit into the 640x480 GUI.
        /// </summary>
        public static Sprite LoadPicture(byte[] data)
        {
            var image = DecodeIff(data);

            if (image == null)
                return null;

            return Scale(image, TargetWidth, TargetHeight);
        }

        public class IndexedImage
        {
            public int Width;
            public int Height;
            public byte[] Pixels; // palette indices
            public Sprite.Color[] Palette;
        }

        static uint ReadUInt32BE(byte[] data, int offset)
        {
            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }

        static ushort ReadUInt16BE(byte[] data, int offset)
        {
            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        /// <summary>
        /// Decodes an IFF ILBM or PBM picture (Deluxe Paint format).
        /// Returns null if the data is no supported picture.
        /// </summary>
        public static IndexedImage DecodeIff(byte[] data)
        {
            if (data == null || data.Length < 12)
                return null;

            if (System.Text.Encoding.ASCII.GetString(data, 0, 4) != "FORM")
                return null;

            string formType = System.Text.Encoding.ASCII.GetString(data, 8, 4);
            bool chunky = formType == "PBM ";

            if (!chunky && formType != "ILBM")
                return null;

            int width = 0;
            int height = 0;
            int planes = 0;
            int masking = 0;
            int compression = 0;
            bool hasHeader = false;
            Sprite.Color[] palette = null;
            int bodyOffset = -1;
            int bodyLength = 0;
            int offset = 12;

            while (offset + 8 <= data.Length)
            {
                string chunkType = System.Text.Encoding.ASCII.GetString(data, offset, 4);
                int chunkLength = (int)ReadUInt32BE(data, offset + 4);
                int chunkData = offset + 8;

                if (chunkLength < 0 || chunkData + chunkLength > data.Length)
                    chunkLength = data.Length - chunkData;

                switch (chunkType)
                {
                    case "BMHD":
                        if (chunkLength >= 20)
                        {
                            width = ReadUInt16BE(data, chunkData);
                            height = ReadUInt16BE(data, chunkData + 2);
                            planes = data[chunkData + 8];
                            masking = data[chunkData + 9];
                            compression = data[chunkData + 10];
                            hasHeader = true;
                        }
                        break;
                    case "CMAP":
                        {
                            int numColors = chunkLength / 3;
                            palette = new Sprite.Color[256];

                            for (int i = 0; i < Math.Min(256, numColors); ++i)
                            {
                                palette[i] = new Sprite.Color()
                                {
                                    Red = data[chunkData + i * 3],
                                    Green = data[chunkData + i * 3 + 1],
                                    Blue = data[chunkData + i * 3 + 2],
                                    Alpha = 255
                                };
                            }

                            for (int i = numColors; i < 256; ++i)
                                palette[i] = new Sprite.Color() { Alpha = 255 };
                        }
                        break;
                    case "BODY":
                        bodyOffset = chunkData;
                        bodyLength = chunkLength;
                        break;
                }

                offset = chunkData + chunkLength + (chunkLength & 1);
            }

            if (!hasHeader || palette == null || bodyOffset < 0 || width <= 0 || height <= 0 ||
                planes < 1 || planes > 8 || compression > 1)
                return null;

            // Rows are stored word aligned.
            int rowBytes = chunky ? width + (width & 1) : ((width + 15) / 16) * 2;
            int rowPlanes = chunky ? 1 : planes + (masking == 1 ? 1 : 0);
            int rowLength = rowBytes * rowPlanes;
            var body = new byte[rowLength * height];
            int bodyEnd = bodyOffset + bodyLength;

            if (compression == 0)
            {
                Array.Copy(data, bodyOffset, body, 0, Math.Min(body.Length, bodyLength));
            }
            else
            {
                // ByteRun1
                int source = bodyOffset;
                int target = 0;

                while (target < body.Length && source < bodyEnd)
                {
                    sbyte control = (sbyte)data[source++];

                    if (control >= 0)
                    {
                        int count = Math.Min(control + 1, Math.Min(body.Length - target, bodyEnd - source));
                        Array.Copy(data, source, body, target, count);
                        source += control + 1;
                        target += count;
                    }
                    else if (control != -128)
                    {
                        if (source >= bodyEnd)
                            break;

                        int count = Math.Min(1 - control, body.Length - target);
                        byte value = data[source++];

                        for (int i = 0; i < count; ++i)
                            body[target++] = value;
                    }
                }
            }

            var pixels = new byte[width * height];

            for (int y = 0; y < height; ++y)
            {
                int row = y * rowLength;

                if (chunky)
                {
                    Array.Copy(body, row, pixels, y * width, width);
                }
                else
                {
                    for (int x = 0; x < width; ++x)
                    {
                        int value = 0;
                        int bit = 7 - (x & 7);

                        for (int plane = 0; plane < planes; ++plane)
                        {
                            if ((body[row + plane * rowBytes + x / 8] & (1 << bit)) != 0)
                                value |= 1 << plane;
                        }

                        pixels[y * width + x] = (byte)value;
                    }
                }
            }

            return new IndexedImage()
            {
                Width = width,
                Height = height,
                Pixels = pixels,
                Palette = palette
            };
        }

        /// <summary>
        /// Scales the image to fit into the given size (keeping the aspect ratio).
        /// Uses supersampling so that non-integer scale factors don't produce
        /// uneven pixel sizes.
        /// </summary>
        public static Sprite Scale(IndexedImage image, int maxWidth, int maxHeight)
        {
            double scale = Math.Min((double)maxWidth / image.Width, (double)maxHeight / image.Height);
            int width = Math.Max(1, (int)Math.Round(image.Width * scale));
            int height = Math.Max(1, (int)Math.Round(image.Height * scale));
            var pixels = new Sprite.Color[width * height];
            int samples = SuperSampling * SuperSampling;

            for (int y = 0; y < height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    int red = 0, green = 0, blue = 0;

                    for (int sy = 0; sy < SuperSampling; ++sy)
                    {
                        int sourceY = Math.Min(image.Height - 1, (int)((y + (sy + 0.5) / SuperSampling) * image.Height / height));

                        for (int sx = 0; sx < SuperSampling; ++sx)
                        {
                            int sourceX = Math.Min(image.Width - 1, (int)((x + (sx + 0.5) / SuperSampling) * image.Width / width));
                            var color = image.Palette[image.Pixels[sourceY * image.Width + sourceX]];

                            red += color.Red;
                            green += color.Green;
                            blue += color.Blue;
                        }
                    }

                    pixels[y * width + x] = new Sprite.Color()
                    {
                        Red = (byte)((red + samples / 2) / samples),
                        Green = (byte)((green + samples / 2) / samples),
                        Blue = (byte)((blue + samples / 2) / samples),
                        Alpha = 255
                    };
                }
            }

            return Sprite.CreateFromPixels((uint)width, (uint)height, pixels);
        }
    }
}
