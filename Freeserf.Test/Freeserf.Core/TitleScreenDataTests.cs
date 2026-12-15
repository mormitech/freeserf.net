using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Freeserf.Audio;
using Freeserf.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Freeserf.Test.Freeserf.Core
{
    [TestClass]
    [DoNotParallelize] // changes the working directory
    public class TitleScreenDataTests
    {
        class TestData : global::Freeserf.Data.Data
        {
        }

        static string DosDataDirectory
        {
            get
            {
                var path = Environment.GetEnvironmentVariable("FREESERF_DOS_DATA");

                if (string.IsNullOrEmpty(path))
                    path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", "Settlers", "SPAU.PA");

                return File.Exists(path) ? Path.GetDirectoryName(path) : path;
            }
        }

        static byte[] Chunk(string type, byte[] data)
        {
            var result = new List<byte>(Encoding.ASCII.GetBytes(type));
            result.Add((byte)(data.Length >> 24));
            result.Add((byte)(data.Length >> 16));
            result.Add((byte)(data.Length >> 8));
            result.Add((byte)data.Length);
            result.AddRange(data);

            if ((data.Length & 1) != 0)
                result.Add(0);

            return result.ToArray();
        }

        static byte[] Iff(string formType, int width, int height, int planes, int compression, byte[] palette, byte[] body)
        {
            var header = new byte[20];
            header[0] = (byte)(width >> 8);
            header[1] = (byte)width;
            header[2] = (byte)(height >> 8);
            header[3] = (byte)height;
            header[8] = (byte)planes;
            header[10] = (byte)compression;

            var content = new List<byte>(Encoding.ASCII.GetBytes(formType));
            content.AddRange(Chunk("BMHD", header));
            content.AddRange(Chunk("CMAP", palette));
            content.AddRange(Chunk("BODY", body));

            return Chunk("FORM", content.ToArray());
        }

        static readonly byte[] TestPalette = { 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255 };

        [TestMethod]
        public void DecodesCompressedPbm()
        {
            // 3x2 pixels, rows padded to 4 bytes, ByteRun1:
            // row 0: literal 1, 2, 3, 0
            // row 1: run of 4 times 2
            var body = new byte[] { 3, 1, 2, 3, 0, unchecked((byte)-3), 2 };
            var image = TitleScreenData.DecodeIff(Iff("PBM ", 3, 2, 8, 1, TestPalette, body));

            Assert.IsNotNull(image);
            Assert.AreEqual(3, image.Width);
            Assert.AreEqual(2, image.Height);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 2, 2, 2 }, image.Pixels);
            Assert.AreEqual(255, image.Palette[1].Red);
            Assert.AreEqual(255, image.Palette[2].Green);
            Assert.AreEqual(255, image.Palette[3].Blue);
        }

        [TestMethod]
        public void DecodesUncompressedIlbm()
        {
            // 8x1 pixels with 2 bit planes (rows are word aligned => 2 bytes per plane)
            // plane 0: 10101010, plane 1: 11001100 => pixels 3, 2, 1, 0, 3, 2, 1, 0
            var body = new byte[] { 0b10101010, 0, 0b11001100, 0 };
            var image = TitleScreenData.DecodeIff(Iff("ILBM", 8, 1, 2, 0, TestPalette, body));

            Assert.IsNotNull(image);
            CollectionAssert.AreEqual(new byte[] { 3, 2, 1, 0, 3, 2, 1, 0 }, image.Pixels);
        }

        [TestMethod]
        public void RejectsOtherData()
        {
            Assert.IsNull(TitleScreenData.DecodeIff(null));
            Assert.IsNull(TitleScreenData.DecodeIff(Encoding.ASCII.GetBytes("FORMxxxxXDIR")));
            Assert.IsNull(TitleScreenData.DecodeIff(new byte[3]));
        }

        [TestMethod]
        public void ScalesToFitTheGuiKeepingTheAspectRatio()
        {
            var image = new TitleScreenData.IndexedImage()
            {
                Width = 360,
                Height = 240,
                Pixels = new byte[360 * 240],
                Palette = new Sprite.Color[256]
            };

            for (int i = 0; i < 256; ++i)
                image.Palette[i] = new Sprite.Color() { Red = 10, Green = 20, Blue = 30, Alpha = 255 };

            var sprite = TitleScreenData.Scale(image, 640, 480);

            Assert.AreEqual(640u, sprite.Width);
            Assert.AreEqual(427u, sprite.Height);

            // Uniform input stays uniform and opaque.
            var data = sprite.GetData();
            Assert.AreEqual(30, data[0]); // blue
            Assert.AreEqual(20, data[1]); // green
            Assert.AreEqual(10, data[2]); // red
            Assert.AreEqual(255, data[3]); // alpha
        }

        [TestMethod]
        public void NoTitleScreenWithoutPicture()
        {
            var directory = Path.Combine(Path.GetTempPath(), "freeserf-title-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                Assert.IsNull(TitleScreenData.Load(new[] { directory }));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void LoadsTheOriginalTitleScreen()
        {
            var directory = DosDataDirectory;

            if (!Directory.Exists(directory) || !File.Exists(Path.Combine(directory, TitleScreenData.PictureFileName)))
                Assert.Inconclusive($"No {TitleScreenData.PictureFileName} in '{directory}'.");

            var data = TitleScreenData.Load(new[] { directory });

            Assert.IsNotNull(data);
            Assert.AreEqual(640, data.PictureWidth);
            Assert.AreEqual(427, data.PictureHeight);

            // The picture is not just black.
            var pixels = data.Picture.GetData();
            int bright = 0;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i] + pixels[i + 1] + pixels[i + 2] > 300)
                    ++bright;
            }

            Assert.IsTrue(bright > 1000, $"Only {bright} bright pixels.");

            Assert.IsNotNull(data.IntroMusic, "Intro music not found.");

            var xmi = new XMI(new global::Freeserf.Data.Buffer(data.IntroMusic));

            Assert.IsTrue(xmi.NumEvents > 100, $"Intro music has only {xmi.NumEvents} events.");
        }

        [TestMethod]
        public void FindsTheTitleScreenAfterTheWorkingDirectoryChanged()
        {
            // The launcher starts the game in the data directory, so the data is
            // found through ".". On macOS GLFW changes the working directory when
            // the window is created. The title screen must still be found.
            var directory = DosDataDirectory;

            if (!Directory.Exists(directory) || !File.Exists(Path.Combine(directory, TitleScreenData.PictureFileName)))
                Assert.Inconclusive($"No {TitleScreenData.PictureFileName} in '{directory}'.");

            var previousDirectory = Environment.CurrentDirectory;
            var otherDirectory = Path.Combine(Path.GetTempPath(), "freeserf-cwd-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(otherDirectory);

            try
            {
                Environment.CurrentDirectory = directory;

                var data = new TestData();
                Assert.IsTrue(data.Load("."));
                var dataSource = data.GetDataSource();
                Assert.IsTrue(Path.IsPathRooted(dataSource.Path), $"Data path '{dataSource.Path}' is relative.");

                Environment.CurrentDirectory = otherDirectory;

                Assert.IsNotNull(TitleScreenData.Load(dataSource));
            }
            finally
            {
                Environment.CurrentDirectory = previousDirectory;
                Directory.Delete(otherDirectory, true);
            }
        }
    }
}
