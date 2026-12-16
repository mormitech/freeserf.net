/*
 * ResourceBar.cs - Row of the most important resources at the top right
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

namespace Freeserf.UI
{
    using Data = Data.Data;

    /// <summary>
    /// A single row with the stock of the most important resources (sum of all
    /// inventories) in the style of the castle resources popup: popup frame, green
    /// plaid background, the resource icons and the special digits.
    ///
    /// It is drawn in the panel layer like the panel bar, so it uses base gui
    /// coordinates and is not scaled with the UI scale. Digits are icons because
    /// the panel layer has no font.
    /// </summary>
    internal class ResourceBar : GuiObject
    {
        // resource, icon sprite (see PopupBox.DrawResourcesBox)
        static readonly (Resource.Type Type, uint Icon)[] Entries = new[]
        {
            (Resource.Type.Lumber, 0x28u),
            (Resource.Type.Plank, 0x29u),
            (Resource.Type.Boat, 0x2au),
            (Resource.Type.Stone, 0x2bu),
            (Resource.Type.Coal, 0x2eu),
            (Resource.Type.IronOre, 0x2cu),
            (Resource.Type.Steel, 0x2du),
            (Resource.Type.GoldOre, 0x2fu),
            (Resource.Type.GoldBar, 0x30u),
            (Resource.Type.Sword, 0x3au),
            (Resource.Type.Shield, 0x3bu),
        };

        const int BorderLeft = 8;
        const int BorderRight = 8;
        const int BorderTop = 9;
        const int BorderBottom = 7;
        const int Padding = 4;
        const int PaddingTop = 1; // space above the icons
        const int PaddingBottom = 2; // space below the icons (the top frame has a dark bottom row)
        const int IconSize = 16;
        const int DigitWidth = 8;
        const int MaxDigits = 3;
        const int CellWidth = IconSize + MaxDigits * DigitWidth + 4; // icon, 3 digits, gap

        public static readonly int BarWidth = BorderLeft + Padding + Entries.Length * CellWidth - 4 + Padding + BorderRight;
        public static readonly int BarHeight = BorderTop + PaddingTop + IconSize + PaddingBottom + BorderBottom;

        // sprite sizes of the popup frame and the plaid background
        const int FrameWidth = 144;
        const int FrameSideHeight = 144;
        const int BackgroundWidth = 128;
        const uint PlaidBackgroundSprite = 320u + 312u; // PopupBox.BackgroundPattern.PlaidAlongGreen

        // pieces of the top frame: corners, plain wood and the ornament in the middle
        const int TopFillStart = 8;
        const int TopFillWidth = 32;
        const int TopOrnamentStart = 40;
        const int TopOrnamentWidth = 56;
        const int BottomFillStart = 8;
        const int BottomFillWidth = 128;

        readonly Interface interf;
        readonly List<(Render.ILayerSprite Sprite, int X, int Y, byte DisplayLayer)> pieces = new();
        readonly Icon[] icons = new Icon[Entries.Length];
        readonly Icon[,] digits = new Icon[Entries.Length, MaxDigits];
        readonly int[] shownValues = new int[Entries.Length];

        public ResourceBar(Interface interf)
            : base(interf)
        {
            this.interf = interf;

            CreateFrameAndBackground();

            for (int i = 0; i < Entries.Length; ++i)
            {
                int x = CellX(i);

                icons[i] = new Icon(interf, IconSize, IconSize, Data.Resource.Icon, Entries[i].Icon, 1);
                AddChild(icons[i], x, BorderTop + PaddingTop, true);

                for (int d = 0; d < MaxDigits; ++d)
                {
                    digits[i, d] = new Icon(interf, DigitWidth, DigitWidth, Data.Resource.Icon, 78u, 2);
                    AddChild(digits[i, d], x + IconSize + d * DigitWidth, BorderTop + PaddingTop + 4, false);
                }

                shownValues[i] = -1;
            }

            SetSize(BarWidth, BarHeight);
        }

        static int CellX(int index) => BorderLeft + Padding + index * CellWidth;

        void AddPiece(Data.Resource resourceType, uint spriteIndex, int textureX, int textureY,
            int width, int height, int x, int y, byte displayLayer)
        {
            if (width <= 0 || height <= 0)
                return;

            var offset = GetTextureAtlasOffset(resourceType, spriteIndex);
            var sprite = interf.RenderView.SpriteFactory.Create(width, height, offset.X + textureX, offset.Y + textureY, false, true, displayLayer) as Render.ILayerSprite;

            sprite.Layer = Layer;
            sprite.Visible = false;
            pieces.Add((sprite, x, y, displayLayer));
        }

        // fills the range [x, x + width) with pieces of the given texture range
        void AddFill(Data.Resource resourceType, uint spriteIndex, int textureX, int textureY, int tileWidth,
            int height, int x, int y, int width, byte displayLayer)
        {
            while (width > 0)
            {
                int pieceWidth = Math.Min(width, tileWidth);

                AddPiece(resourceType, spriteIndex, textureX, textureY, pieceWidth, height, x, y, displayLayer);

                x += pieceWidth;
                width -= pieceWidth;
            }
        }

        void CreateFrameAndBackground()
        {
            const byte backgroundLayer = 0;
            const byte frameLayer = 9;
            int width = BarWidth;
            int innerHeight = PaddingTop + IconSize + PaddingBottom;

            // background
            AddFill(Data.Resource.Icon, PlaidBackgroundSprite, 0, 0, BackgroundWidth, innerHeight,
                BorderLeft, BorderTop, width - BorderLeft - BorderRight, backgroundLayer);

            // top: left corner, plain wood, ornament in the middle, plain wood, right corner
            int ornamentX = (width - TopOrnamentWidth) / 2;
            AddPiece(Data.Resource.FramePopup, 0u, 0, 0, TopFillStart, BorderTop, 0, 0, frameLayer);
            AddFill(Data.Resource.FramePopup, 0u, TopFillStart, 0, TopFillWidth, BorderTop,
                TopFillStart, 0, ornamentX - TopFillStart, frameLayer);
            AddPiece(Data.Resource.FramePopup, 0u, TopOrnamentStart, 0, TopOrnamentWidth, BorderTop, ornamentX, 0, frameLayer);
            AddFill(Data.Resource.FramePopup, 0u, TopFillStart, 0, TopFillWidth, BorderTop,
                ornamentX + TopOrnamentWidth, 0, width - BorderRight - ornamentX - TopOrnamentWidth, frameLayer);
            AddPiece(Data.Resource.FramePopup, 0u, FrameWidth - BorderRight, 0, BorderRight, BorderTop, width - BorderRight, 0, frameLayer);

            // bottom: left corner, plain wood, right corner
            int bottomY = BorderTop + innerHeight;
            AddPiece(Data.Resource.FramePopup, 1u, 0, 0, BottomFillStart, BorderBottom, 0, bottomY, frameLayer);
            AddFill(Data.Resource.FramePopup, 1u, BottomFillStart, 0, BottomFillWidth, BorderBottom,
                BottomFillStart, bottomY, width - BorderRight - BottomFillStart, frameLayer);
            AddPiece(Data.Resource.FramePopup, 1u, FrameWidth - BorderRight, 0, BorderRight, BorderBottom, width - BorderRight, bottomY, frameLayer);

            // left and right side (taken from the middle of the side pieces)
            int sideY = (FrameSideHeight - innerHeight) / 2;
            AddPiece(Data.Resource.FramePopup, 2u, 0, sideY, BorderLeft, innerHeight, 0, BorderTop, frameLayer);
            AddPiece(Data.Resource.FramePopup, 3u, 0, sideY, BorderRight, innerHeight, width - BorderRight, BorderTop, frameLayer);
        }

        /// <summary>
        /// Shows the current stock of the player (sum of all inventories).
        /// </summary>
        public void UpdateValues(Player player)
        {
            if (player == null)
                return;

            var resources = player.GetStatsResources();

            for (int i = 0; i < Entries.Length; ++i)
            {
                int value = (int)resources[Entries[i].Type];

                if (value == shownValues[i])
                    continue;

                shownValues[i] = value;
                SetNumber(i, value);
            }
        }

        void SetNumber(int index, int value)
        {
            int x = CellX(index) + IconSize;

            if (value >= 1000)
            {
                // the "many" symbol of the original (3 icons)
                for (int d = 0; d < MaxDigits; ++d)
                {
                    digits[index, d].SetSpriteIndex(Data.Resource.Icon, 213u + (uint)d);
                    digits[index, d].MoveTo(x + d * DigitWidth, BorderTop + PaddingTop + 4);
                    digits[index, d].Displayed = Displayed;
                }

                return;
            }

            string text = Math.Max(0, value).ToString();

            for (int d = 0; d < MaxDigits; ++d)
            {
                if (d < text.Length)
                {
                    digits[index, d].SetSpriteIndex(Data.Resource.Icon, 78u + (uint)(text[d] - '0'));
                    digits[index, d].MoveTo(x + d * DigitWidth, BorderTop + PaddingTop + 4);
                    digits[index, d].Displayed = Displayed;
                }
                else
                {
                    digits[index, d].Displayed = false;
                }
            }
        }

        public override bool Displayed
        {
            get => base.Displayed;
            set
            {
                if (base.Displayed == value)
                    return;

                base.Displayed = value;

                for (int i = 0; i < Entries.Length; ++i)
                {
                    icons[i].Displayed = value;

                    if (value)
                    {
                        int length = shownValues[i] < 0 ? 0 : shownValues[i] >= 1000 ? MaxDigits : shownValues[i].ToString().Length;

                        for (int d = 0; d < MaxDigits; ++d)
                            digits[i, d].Displayed = d < length;
                    }
                }
            }
        }

        protected override void InternalDraw()
        {
            foreach (var piece in pieces)
            {
                piece.Sprite.X = TotalX + piece.X;
                piece.Sprite.Y = TotalY + piece.Y;
                piece.Sprite.DisplayLayer = (byte)Math.Min(255, BaseDisplayLayer + piece.DisplayLayer);
                piece.Sprite.Visible = Displayed;
            }
        }

        protected override void InternalHide()
        {
            base.InternalHide();

            foreach (var piece in pieces)
                piece.Sprite.Visible = false;
        }

        // Clicks on the bar don't reach the map.
        protected override bool HandleClickLeft(int x, int y, bool delayed)
        {
            return true;
        }
    }
}
