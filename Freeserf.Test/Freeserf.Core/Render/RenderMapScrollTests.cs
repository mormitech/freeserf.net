using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Freeserf.Data;
using Freeserf.Render;
using MapPos = System.UInt32;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Freeserf.Test.Freeserf.Core.Render
{
    /// <summary>
    /// Headless terrain tests: the map is rendered into a draw list (no OpenGL).
    /// The same part of the map must look the same at every scroll position.
    /// </summary>
    [TestClass]
    public class RenderMapScrollTests
    {
        const uint ViewColumns = 40;
        const uint ViewRows = 40;

        internal class FakeNode : ITriangle, IMaskedSprite
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; private set; }
            public int Height { get; private set; }
            public bool Visible { get; set; }
            public IRenderLayer Layer { get; set; }
            public Position TextureAtlasOffset { get; set; } = new Position();
            public Position MaskTextureAtlasOffset { get; set; } = new Position();
            public int BaseLineOffset { get; set; }
            public FakeNode(int width, int height) { Width = width; Height = height; }
            public void Delete() { }
            public void Resize(int width, int height) { Width = width; Height = height; }
        }

        class FakeTriangleFactory : ITriangleFactory
        {
            public ITriangle Create(int width, int height, int textureAtlasX, int textureAtlasY) => new FakeNode(width, height);
        }

        class FakeSpriteFactory : ISpriteFactory
        {
            public ISprite Create(int width, int height, int textureAtlasX, int textureAtlasY, bool masked, bool layered, byte displayLayer = 0) => new FakeNode(width, height);
        }

        // The atlas offset X is the sprite index, so it can be mapped back.
        class FakeAtlas : ITextureAtlas
        {
            public Texture Texture => null;
            public Position GetOffset(uint spriteIndex) => new Position((int)spriteIndex, 0);
        }

        // Mask offsets only (all at 0), the real data is used if available.
        class FakeDataSource : DataSource
        {
            public FakeDataSource() : base("") { }
            public override string Name => "fake";
            public override bool Check() => true;
            public override bool CheckMusic() => false;
            public override bool CheckSound() => false;
            public override bool CheckGraphics() => true;
            public override DataLoadResult Load() => default;
            public override Tuple<Sprite, Sprite> GetSpriteParts(global::Freeserf.Data.Data.Resource resource, uint index) => Tuple.Create<Sprite, Sprite>(null, new Sprite(32, 41));
            public override global::Freeserf.Data.Buffer GetSound(uint index) => null;
            public override global::Freeserf.Data.Buffer GetMusic(uint index) => null;
        }

        internal static DataSource GetDataSource()
        {
            var path = Environment.GetEnvironmentVariable("FREESERF_DOS_DATA");

            if (string.IsNullOrEmpty(path))
                path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", "Settlers", "SPAU.PA");

            if (System.IO.File.Exists(path))
            {
                var dos = new DataSourceDos(path);

                if (dos.Check() && dos.Load().HasFlag(DataLoadResult.GraphicsLoaded))
                    return dos;
            }

            return new FakeDataSource();
        }

        internal static Map CreateMap(uint size, ushort seed)
        {
            var map = new Map(new MapGeometry(size), null);
            var generator = new ClassicMissionMapGenerator(map, new Random(seed));
            generator.Init();
            generator.Generate();
            map.InitTiles(generator);
            return map;
        }

        internal static RenderMap CreateRenderMap(Map map, DataSource data)
        {
            return new RenderMap(ViewColumns, ViewRows, map, new FakeTriangleFactory(), new FakeSpriteFactory(),
                new FakeAtlas(), new FakeAtlas(), data);
        }

        internal static List<FakeNode> Triangles(RenderMap renderMap)
        {
            var field = typeof(RenderMap).GetField("triangles", BindingFlags.NonPublic | BindingFlags.Instance);
            return ((List<ITriangle>)field.GetValue(renderMap)).Cast<FakeNode>().ToList();
        }

        // A draw command in map space (relative to an anchor map position).
        record Draw(int X, int Y, int Texture, int Mask);

        static List<Draw> DrawList(RenderMap renderMap, MapPos anchor, out Position anchorView)
        {
            anchorView = renderMap.CoordinateSpace.TileSpaceToViewSpace(anchor);
            var origin = anchorView;
            return Triangles(renderMap).Where(t => t.Visible)
                .Select(t => new Draw(t.X - origin.X, t.Y - origin.Y, t.TextureAtlasOffset.X, t.MaskTextureAtlasOffset.X))
                .ToList();
        }

        static IEnumerable<object[]> ScrollCases()
        {
            foreach (uint size in new uint[] { 3, 4 })
            {
                var start = (10u, 10u);
                foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1), (0, 2), (0, 3), (2, 5), (-1, 1), (5, -3) })
                    yield return new object[] { size, start.Item1, start.Item2, (int)start.Item1 + dx, (int)start.Item2 + dy };
            }
        }

        [TestMethod]
        [DynamicData(nameof(ScrollCases), DynamicDataSourceType.Method)]
        public void Terrain_IsTheSameAtEveryScrollPosition(uint size, uint x1, uint y1, int x2, int y2)
        {
            var data = GetDataSource();
            var map = CreateMap(size, 4711);
            var renderMap = CreateRenderMap(map, data);

            renderMap.ScrollTo(x1, y1);
            var anchor = renderMap.GetCenteredPosition();
            var first = DrawList(renderMap, anchor, out var anchor1);

            renderMap.ScrollTo((uint)x2, (uint)y2);
            var second = DrawList(renderMap, anchor, out var anchor2);

            // the part of the map which is visible in both views (with a margin of 3 tiles)
            int margin = 3 * RenderMap.TILE_WIDTH;
            int viewWidth = (int)ViewColumns * RenderMap.TILE_WIDTH;
            int viewHeight = (int)ViewRows * RenderMap.TILE_HEIGHT;
            int left = Math.Max(-anchor1.X, -anchor2.X) + margin;
            int top = Math.Max(-anchor1.Y, -anchor2.Y) + margin;
            int right = Math.Min(viewWidth - anchor1.X, viewWidth - anchor2.X) - margin;
            int bottom = Math.Min(viewHeight - anchor1.Y, viewHeight - anchor2.Y) - margin;

            bool Inside(Draw d) => d.X >= left && d.X < right && d.Y >= top && d.Y < bottom;

            var a = first.Where(Inside).OrderBy(d => d.X).ThenBy(d => d.Y).ThenBy(d => d.Texture).ThenBy(d => d.Mask).ToList();
            var b = second.Where(Inside).OrderBy(d => d.X).ThenBy(d => d.Y).ThenBy(d => d.Texture).ThenBy(d => d.Mask).ToList();

            var onlyA = a.Except(b).ToList();
            var onlyB = b.Except(a).ToList();

            Assert.IsTrue(a.Count > 100, $"too few triangles compared ({a.Count})");
            Assert.IsTrue(onlyA.Count == 0 && onlyB.Count == 0,
                $"data={data.Name} {a.Count} vs {b.Count} triangles, {onlyA.Count} only in the first view, {onlyB.Count} only in the second.\n" +
                $"first: {string.Join(", ", onlyA.Take(6))}\nsecond: {string.Join(", ", onlyB.Take(6))}");
        }

        // ---- headless pixel rendering of the terrain (CPU, like the masked triangle shader) ----

        internal class TerrainSprites
        {
            public readonly Dictionary<int, Sprite> Sprites = new Dictionary<int, Sprite>();

            // the same atlas indices as TextureAtlasManager (Layer.Landscape)
            public TerrainSprites(DataSource data)
            {
                var color = Sprite.Color.Transparent;

                for (uint i = 0; i < 33u; ++i)
                    Sprites[(int)i] = data.GetSprite(global::Freeserf.Data.Data.Resource.MapGround, i, color).RepeatTo(RenderMap.TILE_RENDER_MAX_HEIGHT);

                AddMasks(data, global::Freeserf.Data.Data.Resource.MapMaskUp, 33, color);
                AddMasks(data, global::Freeserf.Data.Data.Resource.MapMaskDown, 33 + 61, color);
            }

            void AddMasks(DataSource data, global::Freeserf.Data.Data.Resource resource, int first, Sprite.Color color)
            {
                uint i = 0;
                int maskIndex = 0;

                while (maskIndex < 61)
                {
                    var mask = data.GetSprite(resource, i, color);

                    if (mask != null)
                        Sprites[first + maskIndex++] = mask.ClearTo(RenderMap.TILE_RENDER_MAX_HEIGHT);

                    ++i;
                }
            }
        }

        internal class Canvas
        {
            public const int OffsetX = 64;
            public const int OffsetY = 256;
            public readonly int Width;
            public readonly int Height;
            public readonly uint[] Pixels;
            public readonly int[] Coverage;
            public int ConflictPixels = 0;

            public Canvas(int width, int height)
            {
                Width = width + 2 * OffsetX;
                Height = height + 2 * OffsetY;
                Pixels = new uint[Width * Height];
                Coverage = new int[Width * Height];
            }
        }

        // Draws the visible triangles in the given order. Pixels are written where the
        // texture and the mask are opaque (alpha >= 0.5), later triangles overwrite earlier ones.
        internal static Canvas Render(IEnumerable<FakeNode> triangles, TerrainSprites sprites, int width, int height, int shiftX = 0, int shiftY = 0)
        {
            var canvas = new Canvas(width, height);

            foreach (var t in triangles)
            {
                if (!t.Visible)
                    continue;

                var texture = sprites.Sprites[t.TextureAtlasOffset.X];
                var mask = sprites.Sprites[t.MaskTextureAtlasOffset.X];
                var textureData = texture.GetData();
                var maskData = mask.GetData();

                for (int v = 0; v < RenderMap.TILE_RENDER_MAX_HEIGHT; ++v)
                {
                    for (int u = 0; u < RenderMap.TILE_WIDTH; ++u)
                    {
                        int ti = (v * (int)texture.Width + u) * 4;
                        int mi = (v * (int)mask.Width + u) * 4;

                        if (u >= mask.Width || v >= mask.Height)
                            continue;

                        int alpha = textureData[ti + 3] * maskData[mi + 3] / 255;

                        if (alpha < 128)
                            continue;

                        int x = t.X + u + shiftX + Canvas.OffsetX;
                        int y = t.Y + v + shiftY + Canvas.OffsetY;

                        if (x < 0 || y < 0 || x >= canvas.Width || y >= canvas.Height)
                            continue;

                        int index = y * canvas.Width + x;
                        // the mask can also tint the texture (the shader multiplies the colors)
                        uint color = (uint)(textureData[ti] * maskData[mi] / 255) |
                            ((uint)(textureData[ti + 1] * maskData[mi + 1] / 255) << 8) |
                            ((uint)(textureData[ti + 2] * maskData[mi + 2] / 255) << 16) | 0xff000000u;

                        if (canvas.Coverage[index] > 0 && canvas.Pixels[index] != color)
                            ++canvas.ConflictPixels;

                        ++canvas.Coverage[index];
                        canvas.Pixels[index] = color;
                    }
                }
            }

            return canvas;
        }

        /// <summary>
        /// The masks of neighbored triangles overlap, so the draw order decides what is visible.
        /// This is why the renderer must keep the map triangles in a fixed draw order.
        /// </summary>
        [TestMethod]
        public void Terrain_OverlappingTrianglesNeedAFixedDrawOrder()
        {
            var data = GetDataSource();

            if (data is FakeDataSource)
                Assert.Inconclusive("The DOS data (SPAU.PA) is needed for the pixel test.");

            var sprites = new TerrainSprites(data);
            var map = CreateMap(4, 4711);
            var renderMap = CreateRenderMap(map, data);
            renderMap.ScrollTo(10, 10);

            int width = (int)(ViewColumns + 2) * RenderMap.TILE_WIDTH;
            int height = (int)(ViewRows + 12) * RenderMap.TILE_HEIGHT;
            var triangles = Triangles(renderMap);
            var forward = Render(triangles, sprites, width, height);
            var backward = Render(Enumerable.Reverse(triangles), sprites, width, height);

            int different = 0;

            for (int i = 0; i < forward.Pixels.Length; ++i)
            {
                if (forward.Pixels[i] != backward.Pixels[i])
                    ++different;
            }

            int overlapping = forward.Coverage.Count(c => c > 1);

            Assert.IsTrue(different > 0, $"{overlapping} pixels are covered by more than one triangle, " +
                $"{forward.ConflictPixels} of them with different colors. {different} pixels change with the draw order.");
        }

        static IEnumerable<object[]> PixelScrollCases()
        {
            foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1), (0, 2), (0, 3), (2, 5), (-1, 1), (5, -3) })
                yield return new object[] { 10, 10, 10 + dx, 10 + dy };
        }

        // Renders the terrain at two scroll positions in the order of the triangle list
        // and compares the pixels of the map part which is visible in both views.
        internal static int ComparePixels(Func<RenderMap, IEnumerable<FakeNode>> order, int x1, int y1, int x2, int y2, out int compared)
        {
            var data = GetDataSource();
            var sprites = new TerrainSprites(data);
            var map = CreateMap(4, 4711);
            var renderMap = CreateRenderMap(map, data);
            int width = (int)(ViewColumns + 2) * RenderMap.TILE_WIDTH;
            int height = (int)(ViewRows + 12) * RenderMap.TILE_HEIGHT;

            renderMap.ScrollTo((uint)x1, (uint)y1);
            var anchor = renderMap.GetCenteredPosition();
            var a1 = renderMap.CoordinateSpace.TileSpaceToViewSpace(anchor);
            var first = Render(order(renderMap), sprites, width, height);

            renderMap.ScrollTo((uint)x2, (uint)y2);
            var a2 = renderMap.CoordinateSpace.TileSpaceToViewSpace(anchor);
            var second = Render(order(renderMap), sprites, width, height);

            // map space: view position - anchor position
            int margin = 4 * RenderMap.TILE_WIDTH;
            int viewWidth = (int)ViewColumns * RenderMap.TILE_WIDTH;
            int viewHeight = (int)ViewRows * RenderMap.TILE_HEIGHT;
            int left = Math.Max(-a1.X, -a2.X) + margin;
            int top = Math.Max(-a1.Y, -a2.Y) + margin;
            int right = Math.Min(viewWidth - a1.X, viewWidth - a2.X) - margin;
            int bottom = Math.Min(viewHeight - a1.Y, viewHeight - a2.Y) - margin;
            int different = 0;
            compared = 0;

            for (int y = top; y < bottom; ++y)
            {
                for (int x = left; x < right; ++x)
                {
                    uint p1 = first.Pixels[(y + a1.Y + Canvas.OffsetY) * first.Width + x + a1.X + Canvas.OffsetX];
                    uint p2 = second.Pixels[(y + a2.Y + Canvas.OffsetY) * second.Width + x + a2.X + Canvas.OffsetX];
                    ++compared;

                    if (p1 != p2)
                        ++different;
                }
            }

            return different;
        }

        [TestMethod]
        [DynamicData(nameof(PixelScrollCases), DynamicDataSourceType.Method)]
        public void TerrainPixels_AreTheSameAtEveryScrollPosition(int x1, int y1, int x2, int y2)
        {
            if (GetDataSource() is FakeDataSource)
                Assert.Inconclusive("The DOS data (SPAU.PA) is needed for the pixel test.");

            int different = ComparePixels(renderMap => Triangles(renderMap), x1, y1, x2, y2, out int compared);

            Assert.IsTrue(compared > 100000, $"only {compared} pixels compared");
            Assert.AreEqual(0, different, $"{different} of {compared} pixels differ");
        }

        /// <summary>
        /// Simulates the render buffer of the map layer: triangles which leave the screen
        /// free their draw index and get a free index when they come back. The terrain
        /// is drawn in draw index order. With the old pool (oldest released index first)
        /// the order got mixed up, with the fixed draw order the terrain stays the same.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Terrain_DrawIndexReuseKeepsTheTerrainOrder(bool keepTrianglesInBuffer)
        {
            if (GetDataSource() is FakeDataSource)
                Assert.Inconclusive("The DOS data (SPAU.PA) is needed for the pixel test.");

            var pool = new global::Freeserf.Renderer.IndexPool();
            var drawIndex = new Dictionary<FakeNode, int>();

            // all triangles are added in the list order (like RenderMap.AttachToRenderLayer)
            IEnumerable<FakeNode> DrawOrder(RenderMap renderMap)
            {
                var triangles = Triangles(renderMap);

                foreach (var t in triangles)
                {
                    if (!drawIndex.ContainsKey(t))
                        drawIndex[t] = pool.AssignNextFreeIndex(out _);
                }

                if (!keepTrianglesInBuffer)
                {
                    // some triangles leave the screen (e.g. high mountains at the top) and come
                    // back later, in a different order than they left
                    var leaving = triangles.Where((t, i) => i % 7 == 3).ToList();

                    foreach (var t in leaving)
                        pool.UnassignIndex(drawIndex[t]);

                    foreach (var t in Enumerable.Reverse(leaving))
                        drawIndex[t] = pool.AssignNextFreeIndex(out _);
                }

                return triangles.OrderBy(t => drawIndex[t]);
            }

            int different = ComparePixels(DrawOrder, 10, 10, 11, 13, out int compared);

            if (keepTrianglesInBuffer)
                Assert.AreEqual(0, different, $"{different} of {compared} pixels differ");
            else
                Assert.IsTrue(different > 0, "the simulation should show the old problem");
        }

        [TestMethod]
        public void IndexPool_ReusesTheLowestIndexFirst()
        {
            var pool = new global::Freeserf.Renderer.IndexPool();

            for (int i = 0; i < 10; ++i)
                Assert.AreEqual(i, pool.AssignNextFreeIndex(out _));

            pool.UnassignIndex(7);
            pool.UnassignIndex(2);
            pool.UnassignIndex(5);

            Assert.AreEqual(2, pool.AssignNextFreeIndex(out bool reused));
            Assert.IsTrue(reused);
            Assert.AreEqual(5, pool.AssignNextFreeIndex(out _));
            Assert.AreEqual(7, pool.AssignNextFreeIndex(out _));
            Assert.AreEqual(10, pool.AssignNextFreeIndex(out reused));
            Assert.IsFalse(reused);
        }

        [TestMethod]
        public void Pan_ScrollsFullTilesAndKeepsThePixelRest()
        {
            var map = CreateMap(3, 4711);
            var renderMap = CreateRenderMap(map, new FakeDataSource());
            renderMap.ScrollTo(10, 10);

            renderMap.Pan(5, 3);
            Assert.AreEqual((10u, 10u, 5, 3), (renderMap.ScrollX, renderMap.ScrollY, renderMap.PanX, renderMap.PanY));

            renderMap.Pan(30, 20); // 35, 23 -> one tile each, rest 3, 3
            Assert.AreEqual((11u, 11u, 3, 3), (renderMap.ScrollX, renderMap.ScrollY, renderMap.PanX, renderMap.PanY));

            renderMap.Pan(-10, -10); // -7, -7 -> one tile back each, rest 25, 13
            Assert.AreEqual((10u, 10u, 25, 13), (renderMap.ScrollX, renderMap.ScrollY, renderMap.PanX, renderMap.PanY));

            // conventional (tile) scrolling resets the pixel offset
            renderMap.Scroll(1, 0);
            Assert.AreEqual((11u, 10u, 0, 0), (renderMap.ScrollX, renderMap.ScrollY, renderMap.PanX, renderMap.PanY));
        }

        [TestMethod]
        public void NextGenControls_AreOnByDefault()
        {
            var defaults = (Option)typeof(UserConfig).GetField("DefaultOptions", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Assert.IsTrue(defaults.HasFlag(Option.NextGenControls));
        }
    }
}
