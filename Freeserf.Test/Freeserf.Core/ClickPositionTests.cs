using System;
using Freeserf.Render;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MapPos = System.UInt32;

namespace Freeserf.Test.Freeserf.Core
{
    [TestClass]
    public class ClickPositionTests
    {
        [TestMethod]
        public void MapSpaceToTileSpace_ShouldGiveTheNearestMapPosition()
        {
            var map = global::Freeserf.Test.Freeserf.Core.Render.RenderMapScrollTests.CreateMap(3, 4711);
            var space = new CoordinateSpace(map, null);
            var random = new System.Random(1);
            int mapWidth = (int)map.Columns * RenderMap.TILE_WIDTH;
            int mapHeight = (int)map.Rows * RenderMap.TILE_HEIGHT;
            int mismatches = 0;
            string example = null;

            for (int n = 0; n < 5000; ++n)
            {
                int x = random.Next(mapWidth / 4, mapWidth * 3 / 4);
                int y = random.Next(mapHeight / 4, mapHeight * 3 / 4);

                var result = space.MapSpaceToTileSpace(x, y);
                MapPos best = 0;
                long bestDistance = long.MaxValue;

                for (MapPos position = 0; position < map.Columns * map.Rows; ++position)
                {
                    var p = space.TileSpaceToMapSpace(position);
                    long dx = p.X - x, dy = p.Y - y;
                    long d = dx * dx + dy * dy;

                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = position;
                    }
                }

                var r = space.TileSpaceToMapSpace(result);
                long rd = (long)(r.X - x) * (r.X - x) + (long)(r.Y - y) * (r.Y - y);

                if (rd > bestDistance)
                {
                    ++mismatches;

                    if (example == null)
                    {
                        var b = space.TileSpaceToMapSpace(best);
                        example = $"click ({x},{y}): got {map.PositionColumn(result)},{map.PositionRow(result)} at ({r.X},{r.Y}) h{map.GetHeight(result)} dist {Math.Sqrt(rd):0.0}, " +
                            $"nearest {map.PositionColumn(best)},{map.PositionRow(best)} at ({b.X},{b.Y}) h{map.GetHeight(best)} dist {Math.Sqrt(bestDistance):0.0}";
                    }
                }
            }

            Assert.AreEqual(0, mismatches, example);
        }
    }
}
