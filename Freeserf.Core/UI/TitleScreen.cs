/*
 * TitleScreen.cs - Title picture with intro music shown on start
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

namespace Freeserf.UI
{
    using Data = Data.Data;

    /// <summary>
    /// Shows the title picture of the DOS version while the intro music
    /// plays. Any click or key press closes it and shows the start menu.
    /// </summary>
    internal class TitleScreen : GuiObject
    {
        // Above everything else of the gui (popups use up to ~50).
        const byte TitleDisplayLayer = 240;

        readonly Interface interf;
        readonly Render.IColoredRect background = null;
        readonly Render.ILayerSprite picture = null;
        readonly Render.IColoredRect fade = null;
        readonly System.Diagnostics.Stopwatch fadeTimer = new System.Diagnostics.Stopwatch();
        const double FadeInSeconds = 1.5;
        byte fadeAlpha = 255;
        readonly int pictureWidth;
        readonly int pictureHeight;

        public int PictureWidth => pictureWidth;
        public int PictureHeight => pictureHeight;

        public event EventHandler Closed;

        public TitleScreen(Interface interf)
            : base(interf)
        {
            var data = Freeserf.Data.TitleScreenData.Current;
            this.interf = interf;
            pictureWidth = data.PictureWidth;
            pictureHeight = data.PictureHeight;

            background = interf.RenderView.ColoredRectFactory.Create(0, 0, Render.Color.Black, TitleDisplayLayer);
            background.Layer = Layer;

            picture = CreateSprite(interf.RenderView.SpriteFactory, pictureWidth, pictureHeight,
                Data.Resource.TitleScreen, 0u, (byte)(TitleDisplayLayer + 1));
            picture.Layer = Layer;

            // A black overlay in front of the picture which fades out (fade in of the picture).
            fade = interf.RenderView.ColoredRectFactory.Create(0, 0, new Render.Color((byte)0, (byte)0, (byte)0, (byte)255), (byte)(TitleDisplayLayer + 2));
            fade.Layer = Layer;
        }

        public override byte BaseDisplayLayer => TitleDisplayLayer;

        public static bool Available => Freeserf.Data.TitleScreenData.Current != null;

        protected override void InternalDraw()
        {
            // The black background covers the whole window, also the
            // borders outside of the 640x480 gui area.
            var screen = GuiScaling.Effective(interf.RenderView.VirtualScreen.Size).CoverScreen();

            // the title screen may be zoomed out to fit: cover more then
            float titleZoom = interf.TitleZoom;

            if (titleZoom > 0.0f && titleZoom < 1.0f)
            {
                int width = (int)Math.Ceiling(screen.Size.Width / titleZoom) + 2;
                int height = (int)Math.Ceiling(screen.Size.Height / titleZoom) + 2;
                int centerX = screen.Position.X + screen.Size.Width / 2;
                int centerY = screen.Position.Y + screen.Size.Height / 2;
                screen = new Rect(centerX - width / 2, centerY - height / 2, width, height);
            }

            // Note: Resize before moving. The on-screen check of render nodes
            // is done when they are moved and uses their current size.
            background.Resize(screen.Size.Width, screen.Size.Height);
            background.X = screen.Position.X;
            background.Y = screen.Position.Y;
            background.Visible = Displayed;

            picture.X = TotalX + (Width - pictureWidth) / 2;
            picture.Y = TotalY + (Height - pictureHeight) / 2;
            picture.Visible = Displayed;

            fade.Resize(pictureWidth, pictureHeight);
            fade.X = picture.X;
            fade.Y = picture.Y;
            fade.Color = new Render.Color((byte)0, (byte)0, (byte)0, fadeAlpha);
            fade.Visible = Displayed && fadeAlpha > 0;
        }

        // Called every frame.
        public void Update()
        {
            if (!Displayed || fadeAlpha == 0)
                return;

            double progress = fadeTimer.Elapsed.TotalSeconds / FadeInSeconds;
            byte alpha = (byte)Math.Round(255.0 * (1.0 - Math.Clamp(progress, 0.0, 1.0)));

            if (alpha != fadeAlpha)
            {
                fadeAlpha = alpha;
                SetRedraw();
            }
        }

        protected override void InternalHide()
        {
            base.InternalHide();

            background.Visible = false;
            picture.Visible = false;
            fade.Visible = false;
        }

        public void Show()
        {
            Displayed = true;
            Enabled = true;
            fadeAlpha = 255;
            fadeTimer.Restart();

            var music = Audio?.GetMusicPlayer();

            if (music != null && Freeserf.Data.TitleScreenData.Current?.IntroMusic != null &&
                Freeserf.Data.DataSource.DosMusic(interf.RenderView.DataSource))
            {
                music.Stop();
                music.PlayTrack((int)Freeserf.Audio.Audio.TypeMidi.Intro);
            }
        }

        public void Close()
        {
            if (!Displayed)
                return;

            Displayed = false;
            Enabled = false;

            var music = Audio?.GetMusicPlayer();

            if (music != null)
            {
                music.Stop();
                music.PlayTrack((int)Freeserf.Audio.Audio.TypeMidi.Track0);
            }

            Closed?.Invoke(this, EventArgs.Empty);
        }

        // The click which closes the title screen is followed by a delayed
        // click. It must not reach the start menu below.
        bool swallowDelayedClick = false;

        public override bool HandleEvent(Event.EventArgs e)
        {
            if (!Displayed)
            {
                if (swallowDelayedClick && e.Type == Event.Type.DelayedClick)
                {
                    swallowDelayedClick = false;
                    return true;
                }

                if (e.Type == Event.Type.Click || e.Type == Event.Type.KeyPressed || e.Type == Event.Type.SystemKeyPressed)
                    swallowDelayedClick = false;

                return false;
            }

            switch (e.Type)
            {
                case Event.Type.Click:
                    swallowDelayedClick = true;
                    Close();
                    break;
                case Event.Type.SpecialClick:
                case Event.Type.DoubleClick:
                case Event.Type.KeyPressed:
                case Event.Type.SystemKeyPressed:
                    Close();
                    break;
            }

            // The title screen swallows all events while it is shown.
            return true;
        }
    }
}
