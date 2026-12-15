using System;
using Freeserf.Render;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Freeserf.Test.Freeserf.Core
{
    [TestClass]
    public class StartMenuTests
    {
        static readonly Size[] Screens =
        {
            new Size(1920, 810), new Size(1280, 720), new Size(1280, 960), new Size(3840, 1080),
            new Size(800, 600), new Size(640, 480), new Size(1440, 900)
        };

        [TestMethod]
        public void DefaultUiScaleIsTwo()
        {
            Assert.AreEqual(2, StartMenuLayout.DefaultUiScale);
        }

        [TestMethod]
        public void ZoomGivesWholeScreenPixelsPerMenuPixelAndFits()
        {
            foreach (var screen in Screens)
            {
                float scale = GuiScaling.For(screen).Scale;

                for (int uiScale = StartMenuLayout.MinUiScale; uiScale <= StartMenuLayout.MaxUiScale; ++uiScale)
                {
                    float zoom = StartMenuLayout.Zoom(screen, uiScale);
                    float factor = scale * zoom;

                    Assert.IsGreaterThanOrEqualTo(1.0f, zoom, $"{screen.Width}x{screen.Height} {uiScale}x");

                    if (zoom > 1.0f)
                        Assert.AreEqual(Math.Round(factor), factor, 0.001, $"{screen.Width}x{screen.Height} {uiScale}x: {factor}");

                    Assert.IsLessThanOrEqualTo(screen.Width + 0.5f, StartMenuLayout.BoxWidth * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                    Assert.IsLessThanOrEqualTo(screen.Height + 0.5f, StartMenuLayout.BoxHeight * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                }
            }
        }

        [TestMethod]
        public void LargerUiScaleIsNeverSmaller()
        {
            foreach (var screen in Screens)
            {
                for (int uiScale = StartMenuLayout.MinUiScale; uiScale < StartMenuLayout.MaxUiScale; ++uiScale)
                    Assert.IsLessThanOrEqualTo(StartMenuLayout.Zoom(screen, uiScale + 1), StartMenuLayout.Zoom(screen, uiScale));
            }
        }

        [TestMethod]
        public void TwoTimesIsAboutTwiceTheNormalSize()
        {
            // 1920x810: gui scale 1.6875, 2x = 3.375 screen pixels per menu pixel => snapped to 3
            var screen = new Size(1920, 810);
            float factor = GuiScaling.For(screen).Scale * StartMenuLayout.Zoom(screen, 2);

            Assert.AreEqual(3.0f, factor, 0.001f);
        }

        [TestMethod]
        public void BackgroundCoversTheScreenWithEveryUiScale()
        {
            foreach (var screen in Screens)
            {
                var size = StartMenuLayout.BackgroundSize(screen);
                float scale = GuiScaling.For(screen).Scale;

                for (int uiScale = StartMenuLayout.MinUiScale; uiScale <= StartMenuLayout.MaxUiScale; ++uiScale)
                {
                    float factor = scale * StartMenuLayout.Zoom(screen, uiScale);

                    Assert.IsGreaterThanOrEqualTo(screen.Width, size.Width * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                    Assert.IsGreaterThanOrEqualTo(screen.Height, size.Height * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                }
            }
        }

        [TestMethod]
        public void BackgroundIsDeterministicAndOpaque()
        {
            var first = StartMenuBackground.GeneratePixels(300, 260);
            var second = StartMenuBackground.GeneratePixels(300, 260);

            Assert.HasCount(300 * 260, first);
            CollectionAssert.AreEqual(first, second);

            foreach (var pixel in first)
                Assert.AreEqual(255, pixel.Alpha);
        }

        [TestMethod]
        public void BackgroundHasPlankGapsAndIronStraps()
        {
            int width = 300, height = 260;
            var pixels = StartMenuBackground.GeneratePixels(width, height);
            var bands = StartMenuBackground.BandRows(height);

            // the straps run above and below the menu box
            Assert.IsLessThan(height / 2 - StartMenuLayout.BoxHeight / 2, bands[0]);
            Assert.IsGreaterThan(height / 2 + StartMenuLayout.BoxHeight / 2, bands[1]);

            // a strap is grey (iron), the wood is brown (red > blue)
            var iron = pixels[(bands[0] + 4) * width + 5];
            Assert.IsLessThan(20, Math.Abs(iron.Red - iron.Blue));

            var wood = pixels[(height / 2) * width + width / 2 + 5];
            Assert.IsGreaterThan(wood.Blue + 20, wood.Red);

            // a dark gap between the planks
            var gap = pixels[(height / 2) * width + StartMenuBackground.PlankWidth * 9];
            Assert.IsLessThan(wood.Red, gap.Red);
        }
    }
}
