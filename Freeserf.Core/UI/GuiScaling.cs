using System;

namespace Freeserf
{
    /// <summary>
    /// Central place for the mapping between GUI space and virtual screen space.
    /// Without touch mode the 640x480 GUI is scaled uniformly to fit and centered.
    /// In touch mode the GUI is scaled up and its logical size follows the screen.
    /// </summary>
    public readonly struct GuiScaling
    {
        public const int DesignWidth = 640;
        public const int DesignHeight = 480;

        // Logical GUI height in touch mode. Fits a popup (160) plus the panel bar (40).
        const float TouchLogicalHeight = 208.0f;
        // Smallest logical width in touch mode (game init box is 352 wide).
        const float TouchMinLogicalWidth = 360.0f;

        // Set once by the platform (Android) before the game view is created.
        public static bool TouchMode { get; set; } = false;

        public float Scale { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int LogicalWidth { get; }
        public int LogicalHeight { get; }

        public GuiScaling(Size virtualScreen, bool touchMode)
        {
            float width = virtualScreen.Width;
            float height = virtualScreen.Height;
            float fitScale = Math.Min(width / DesignWidth, height / DesignHeight);

            if (!touchMode)
            {
                Scale = fitScale;
                LogicalWidth = DesignWidth;
                LogicalHeight = DesignHeight;
            }
            else
            {
                float scale = Math.Min(height / TouchLogicalHeight, width / TouchMinLogicalWidth);
                Scale = Math.Max(scale, fitScale);
                LogicalWidth = Math.Max(1, (int)(width / Scale));
                LogicalHeight = Math.Max(1, (int)(height / Scale));
            }

            OffsetX = Misc.Round((width - LogicalWidth * Scale) / 2.0f);
            OffsetY = Misc.Round((height - LogicalHeight * Scale) / 2.0f);
        }

        public static GuiScaling For(Size virtualScreen) => new GuiScaling(virtualScreen, TouchMode);

        // Smallest logical gui size with a UI scale: the game init box (352x200),
        // a popup (160) plus the panel bar (40) must fit.
        public const int MinLogicalWidth = 360;
        public const int MinLogicalHeight = 208;

        GuiScaling(Size virtualScreen, float scale)
        {
            Scale = scale;
            LogicalWidth = Math.Max(1, (int)(virtualScreen.Width / scale));
            LogicalHeight = Math.Max(1, (int)(virtualScreen.Height / scale));
            OffsetX = Misc.Round((virtualScreen.Width - LogicalWidth * Scale) / 2.0f);
            OffsetY = Misc.Round((virtualScreen.Height - LogicalHeight * Scale) / 2.0f);
        }

        /// <summary>
        /// The scaling which is really used: the base scaling (For) enlarged by the
        /// UI scale setting. With a UI scale above 1 one gui pixel covers a whole
        /// number of screen pixels (crisp pixels) and the logical gui size follows
        /// the screen (like in touch mode): the panel stays at the bottom, popups
        /// stay centered, everything is larger.
        /// </summary>
        public static GuiScaling Effective(Size virtualScreen) => StartMenuActive
            ? StartMenu(virtualScreen)
            : Effective(virtualScreen, UserConfig.Video.UiScale);

        /// <summary>
        /// True while the start menu is shown (set by the interface). The start menu
        /// is not scaled with the UI scale but always fills 90% of the window height.
        /// </summary>
        public static bool StartMenuActive { get; set; } = false;

        public const float StartMenuHeightFill = 0.9f;
        const float StartMenuWidthFill = 0.95f;

        public static GuiScaling StartMenu(Size virtualScreen)
        {
            var baseScaling = For(virtualScreen);

            if (TouchMode || virtualScreen == null || virtualScreen.Width <= 0 || virtualScreen.Height <= 0)
                return baseScaling;

            float factor = Math.Min(virtualScreen.Height * StartMenuHeightFill / Render.StartMenuLayout.BoxHeight,
                virtualScreen.Width * StartMenuWidthFill / Render.StartMenuLayout.BoxWidth);

            if (factor <= baseScaling.Scale)
                return baseScaling;

            return new GuiScaling(virtualScreen, factor);
        }

        public static GuiScaling Effective(Size virtualScreen, int uiScale)
        {
            var baseScaling = For(virtualScreen);

            if (TouchMode || virtualScreen == null || virtualScreen.Width <= 0 || virtualScreen.Height <= 0)
                return baseScaling;

            uiScale = Math.Clamp(uiScale, Render.StartMenuLayout.MinUiScale, Render.StartMenuLayout.MaxUiScale);

            if (uiScale <= 1)
                return baseScaling;

            float factor = Math.Min(baseScaling.Scale * uiScale,
                Math.Min((float)virtualScreen.Width / MinLogicalWidth, (float)virtualScreen.Height / MinLogicalHeight));

            if (factor >= 1.0f)
                factor = (float)Math.Floor(factor);

            if (factor <= baseScaling.Scale)
                return baseScaling;

            return new GuiScaling(virtualScreen, factor);
        }

        public Position ToGui(Position position)
        {
            return new Position((int)Math.Floor((position.X - OffsetX) / Scale), (int)Math.Floor((position.Y - OffsetY) / Scale));
        }

        /// <summary>
        /// Returns the area in GUI coordinates that covers the whole screen,
        /// also the borders outside of the GUI area.
        /// </summary>
        public Rect CoverScreen()
        {
            int borderX = Scale > 0.0f ? (int)Math.Ceiling(OffsetX / Scale) + 1 : 0;
            int borderY = Scale > 0.0f ? (int)Math.Ceiling(OffsetY / Scale) + 1 : 0;

            return new Rect(-borderX, -borderY, LogicalWidth + 2 * borderX, LogicalHeight + 2 * borderY);
        }

        public Size DeltaToGui(Size delta)
        {
            return new Size(Misc.Round(delta.Width / Scale), Misc.Round(delta.Height / Scale));
        }
    }
}
