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
        public void UiScaleOneKeepsTheOriginalLayout()
        {
            foreach (var screen in Screens)
            {
                var baseScaling = GuiScaling.For(screen);
                var scaling = GuiScaling.Effective(screen, 1);

                Assert.AreEqual(baseScaling.Scale, scaling.Scale);
                Assert.AreEqual(GuiScaling.DesignWidth, scaling.LogicalWidth);
                Assert.AreEqual(GuiScaling.DesignHeight, scaling.LogicalHeight);
            }
        }

        [TestMethod]
        public void UiScaleGivesWholeScreenPixelsAndKeepsTheGuiUsable()
        {
            foreach (var screen in Screens)
            {
                var baseScaling = GuiScaling.For(screen);

                for (int uiScale = StartMenuLayout.MinUiScale; uiScale <= StartMenuLayout.MaxUiScale; ++uiScale)
                {
                    var scaling = GuiScaling.Effective(screen, uiScale);
                    string name = $"{screen.Width}x{screen.Height} {uiScale}x";

                    Assert.IsGreaterThanOrEqualTo(baseScaling.Scale, scaling.Scale, name);

                    if (scaling.Scale > baseScaling.Scale)
                        Assert.AreEqual(Math.Round(scaling.Scale), scaling.Scale, 0.001, name);

                    // the menu box, a popup and the panel bar fit
                    Assert.IsGreaterThanOrEqualTo(StartMenuLayout.BoxWidth, scaling.LogicalWidth, name);
                    Assert.IsGreaterThanOrEqualTo(StartMenuLayout.BoxHeight, scaling.LogicalHeight, name);
                    Assert.IsGreaterThanOrEqualTo(200, scaling.LogicalHeight, name);

                    // the logical gui fills the screen, centered
                    Assert.IsLessThanOrEqualTo(screen.Width + 0.5f, scaling.LogicalWidth * scaling.Scale, name);
                    Assert.IsLessThanOrEqualTo(screen.Height + 0.5f, scaling.LogicalHeight * scaling.Scale, name);
                    Assert.IsGreaterThanOrEqualTo(0, scaling.OffsetX, name);
                    Assert.IsGreaterThanOrEqualTo(0, scaling.OffsetY, name);

                    // a click maps back to the gui pixel under it
                    var center = scaling.ToGui(new Position(screen.Width / 2, screen.Height / 2));
                    Assert.IsLessThanOrEqualTo(1, Math.Abs(center.X - scaling.LogicalWidth / 2), name);
                    Assert.IsLessThanOrEqualTo(1, Math.Abs(center.Y - scaling.LogicalHeight / 2), name);
                }
            }
        }

        [TestMethod]
        public void LargerUiScaleIsNeverSmaller()
        {
            foreach (var screen in Screens)
            {
                for (int uiScale = StartMenuLayout.MinUiScale; uiScale < StartMenuLayout.MaxUiScale; ++uiScale)
                    Assert.IsLessThanOrEqualTo(GuiScaling.Effective(screen, uiScale + 1).Scale, GuiScaling.Effective(screen, uiScale).Scale);
            }
        }

        [TestMethod]
        public void TwoTimesIsAboutTwiceTheNormalSize()
        {
            // 1920x810: base scale 1.6875, 2x = 3.375 screen pixels per gui pixel => snapped to 3
            Assert.AreEqual(3.0f, GuiScaling.Effective(new Size(1920, 810), 2).Scale, 0.001f);
        }

        [TestMethod]
        public void BackgroundCoversTheScreenWithEveryUiScale()
        {
            foreach (var screen in Screens)
            {
                var size = StartMenuLayout.BackgroundSize(screen);

                for (int uiScale = StartMenuLayout.MinUiScale; uiScale <= StartMenuLayout.MaxUiScale; ++uiScale)
                {
                    float factor = GuiScaling.Effective(screen, uiScale).Scale;

                    Assert.IsGreaterThanOrEqualTo(screen.Width, size.Width * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                    Assert.IsGreaterThanOrEqualTo(screen.Height, size.Height * factor, $"{screen.Width}x{screen.Height} {uiScale}x");
                }
            }
        }

        [TestMethod]
        public void StartMenuFillsNinetyPercentOfTheHeightWithEveryUiScale()
        {
            foreach (var screen in Screens)
            {
                var scaling = GuiScaling.StartMenu(screen);
                float boxHeight = StartMenuLayout.BoxHeight * scaling.Scale;
                float boxWidth = StartMenuLayout.BoxWidth * scaling.Scale;
                string name = $"{screen.Width}x{screen.Height}";

                Assert.IsLessThanOrEqualTo(screen.Height * 0.9f + 0.5f, boxHeight, name);
                Assert.IsLessThanOrEqualTo(screen.Width + 0.5f, boxWidth, name);
                // limited by the height unless the window is very narrow
                if (screen.Width * 0.95f >= StartMenuLayout.BoxWidth * screen.Height * 0.9f / StartMenuLayout.BoxHeight)
                    Assert.AreEqual(screen.Height * 0.9f, boxHeight, 1.0f, name);
                Assert.IsGreaterThanOrEqualTo(StartMenuLayout.BoxWidth, scaling.LogicalWidth, name);
                Assert.IsGreaterThanOrEqualTo(StartMenuLayout.BoxHeight, scaling.LogicalHeight, name);
                // the background covers the screen
                var background = StartMenuLayout.BackgroundSize(screen);
                Assert.IsGreaterThanOrEqualTo(screen.Width, background.Width * scaling.Scale, name);
                Assert.IsGreaterThanOrEqualTo(screen.Height, background.Height * scaling.Scale, name);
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
            int visibleHeight = 222; // menu at 90% of the window height
            var pixels = StartMenuBackground.GeneratePixels(width, height, StartMenuBackground.DefaultSeed, visibleHeight);
            var bands = StartMenuBackground.BandRows(height, visibleHeight);

            // the straps are inside the visible part (behind the menu box, visible beside it)
            int visibleTop = (height - visibleHeight) / 2;
            foreach (int band in bands)
            {
                Assert.IsGreaterThanOrEqualTo(visibleTop, band);
                Assert.IsLessThanOrEqualTo(visibleTop + visibleHeight - StartMenuBackground.BandHeight, band);
            }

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
