/*
 * Button.cs - Button GUI components
 *
 * Copyright (C) 2018-2019  Robert Schneckenhaus <robert.schneckenhaus@web.de>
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

namespace Freeserf.UI
{
    using static Freeserf.UI.Button;
    using Data = Data.Data;

    internal class Button : Icon
    {
        public class ClickEventArgs : System.EventArgs
        {
            public int X { get; }
            public int Y { get; }

            public ClickEventArgs(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        public delegate void ClickEventHandler(object sender, ClickEventArgs args);

        public event ClickEventHandler Clicked;
        public event ClickEventHandler DoubleClicked;

        public Button(Interface interf, int width, int height, Data.Resource resourceType, uint spriteIndex, byte displayLayerOffset)
            : base(interf, width, height, resourceType, spriteIndex, displayLayerOffset)
        {

        }

        protected override int HitSlop => 2;

        // If set and true when the button is pressed, a button with a double click handler
        // reacts at once instead of waiting for a possible double click (next-gen controls).
        public System.Func<bool> ClickOnPress { get; set; } = null;
        // Evaluated before a click on press: false if a following double click must be
        // ignored (its special action makes no sense after the click). Default: allowed.
        public System.Func<bool> DoubleClickAfterPress { get; set; } = null;

        bool clickedOnPress = false;
        bool doubleClickAllowed = true;
        readonly System.Diagnostics.Stopwatch clickedOnPressClock = new System.Diagnostics.Stopwatch();
        // A second press within the double click time of the window (300 ms) belongs
        // to a double click. The double click event itself may come a bit later.
        const long SecondPressWindow = 300;
        const long DoubleClickWindow = 400;

        bool RecentlyClickedOnPress(long window) =>
            clickedOnPressClock.IsRunning && clickedOnPressClock.ElapsedMilliseconds < window;

        protected override bool HandleClickLeft(int x, int y, bool delayed)
        {
            if (!delayed)
            {
                if (DoubleClicked == null)
                {
                    // Without a double click handler the click is done at once.
                    Clicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));
                }
                else if (ClickOnPress?.Invoke() == true)
                {
                    clickedOnPress = true;

                    // The second press of a double click: the double click does the rest.
                    if (!RecentlyClickedOnPress(SecondPressWindow))
                    {
                        doubleClickAllowed = DoubleClickAfterPress?.Invoke() ?? true;
                        clickedOnPressClock.Restart();
                        Clicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));
                    }
                }
                else
                {
                    clickedOnPress = false;
                }
            }
            else if (DoubleClicked != null)
            {
                // If the button has a double click handler, a normal click must be delayed
                if (!clickedOnPress)
                    Clicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

                clickedOnPress = false;
            }

            return true;
        }

        protected override bool HandleDoubleClick(int x, int y, Event.Button button)
        {
            // The first click of this double click was done when it was pressed.
            if (RecentlyClickedOnPress(DoubleClickWindow) && !doubleClickAllowed)
                return true;

            DoubleClicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }

        protected override bool HandleClickRight(int x, int y)
        {
            DoubleClicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }
    }

    internal class BuildingButton : BuildingIcon
    {
        public delegate void ClickEventHandler(object sender, Button.ClickEventArgs args);

        public event ClickEventHandler Clicked;

        public BuildingButton(Interface interf, int width, int height, uint spriteIndex, byte displayLayerOffset)
            : base(interf, width, height, spriteIndex, displayLayerOffset)
        {

        }

        protected override bool HandleClickLeft(int x, int y, bool delayed)
        {
            if (!delayed)
                Clicked?.Invoke(this, new Button.ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }
    }

    internal class InvisibleButton(Interface interf) : GuiObject(interf)
    {
        public delegate void ClickEventHandler(object sender, ClickEventArgs args);

        public event ClickEventHandler Clicked;
        public event ClickEventHandler DoubleClicked;

        protected override int HitSlop => 2;

        protected override bool HandleClickLeft(int x, int y, bool delayed)
        {
            // If the button has a double click handler, a normal click must be delayed
            if (DoubleClicked != null == delayed)
                Clicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }

        protected override bool HandleDoubleClick(int x, int y, Event.Button button)
        {
            DoubleClicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }

        protected override bool HandleClickRight(int x, int y)
        {
            DoubleClicked?.Invoke(this, new ClickEventArgs(x - TotalX, y - TotalY));

            return true;
        }

        protected override void InternalDraw()
        {
            // do nothing
        }
    }
}

