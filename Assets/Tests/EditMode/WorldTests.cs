using Game.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class WorldTests
    {
        const int k_Seed = 20261210;
        static IslandGenerator s_Generator;
        static IslandGenerator Generator => s_Generator ??= new IslandGenerator(k_Seed);

        [Test]
        public void TileMath()
        {
            Assert.AreEqual(new Vector2Int(2, 1), WorldGrid.TileOf(new Vector3(1200f, 0f, 600f)));
            Assert.AreEqual(new Vector2Int(8, 5), WorldGrid.TileOf(new Vector3(99999f, 0f, 99999f)), "clamped");
            Assert.AreEqual("Tile_2_1", WorldGrid.TileName(new Vector2Int(2, 1)));
            Assert.AreEqual(0f, WorldGrid.DistanceToTile(new Vector3(1200f, 0f, 600f), new Vector2Int(2, 1)));
            Assert.AreEqual(100f, WorldGrid.DistanceToTile(new Vector3(1600f, 0f, 600f), new Vector2Int(2, 1)), 1e-3f);
            Assert.AreEqual(9, WorldGrid.Neighbourhood(new Vector2Int(4, 3)).Count);
            Assert.AreEqual(4, WorldGrid.Neighbourhood(new Vector2Int(0, 0)).Count, "corner clipped to the grid");
        }

        [Test]
        public void SameSeedSameIsland()
        {
            var other = new IslandGenerator(k_Seed);
            foreach (var p in new[] { new Vector2(1200f, 600f), new Vector2(2250f, 1500f), new Vector2(3000f, 2000f) })
                Assert.AreEqual(Generator.Height(p.x, p.y), other.Height(p.x, p.y));
            Assert.AreNotEqual(Generator.Height(2250f, 1500f), new IslandGenerator(k_Seed + 1).Height(2250f, 1500f));
        }

        [Test]
        public void LandAreaIsAtLeastEightSquareKilometres()
        {
            float area = Generator.LandArea(20f);
            Assert.That(area, Is.InRange(8.0e6f, 8.6e6f), $"land area {area / 1e6f:F2} km² (Bible 2.1: never reduce)");
        }

        [Test]
        public void SeaAllAroundAndPeakUnder280()
        {
            float maxHeight = float.MinValue;
            for (float x = 0f; x <= WorldGrid.k_SizeX; x += 50f)
            {
                Assert.Less(Generator.Height(x, 0f), 0f);
                Assert.Less(Generator.Height(x, WorldGrid.k_SizeZ), 0f);
            }
            for (float z = 0f; z <= WorldGrid.k_SizeZ; z += 50f)
            {
                Assert.Less(Generator.Height(0f, z), 0f);
                Assert.Less(Generator.Height(WorldGrid.k_SizeX, z), 0f);
            }
            for (float z = 0f; z < WorldGrid.k_SizeZ; z += 25f)
            for (float x = 0f; x < WorldGrid.k_SizeX; x += 25f)
                maxHeight = Mathf.Max(maxHeight, Generator.Height(x, z));
            Assert.That(maxHeight, Is.InRange(200f, WorldGrid.k_MaxHeight));
        }

        [Test]
        public void ShapeIsIrregularAndWiderThanTall()
        {
            const float step = 10f;
            int nx = (int)(WorldGrid.k_SizeX / step), nz = (int)(WorldGrid.k_SizeZ / step);
            var land = new bool[nx, nz];
            float minX = float.MaxValue, maxX = 0f, minZ = float.MaxValue, maxZ = 0f;
            int cells = 0;
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = (i + 0.5f) * step, z = (j + 0.5f) * step;
                if (!(land[i, j] = Generator.Landness(x, z) > 0f)) continue;
                cells++;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minZ = Mathf.Min(minZ, z); maxZ = Mathf.Max(maxZ, z);
            }
            int edges = 0;
            for (int j = 1; j < nz; j++)
            for (int i = 1; i < nx; i++)
            {
                if (land[i, j] != land[i - 1, j]) edges++;
                if (land[i, j] != land[i, j - 1]) edges++;
            }
            float coastline = edges * step * Mathf.PI / 4f; // grid edge length to curve length
            float circle = 2f * Mathf.Sqrt(Mathf.PI * cells * step * step);
            Assert.Greater(maxX - minX, (maxZ - minZ) * 1.2f, "longer east to west (Bible 7.1)");
            Assert.Greater(coastline / circle, 1.25f, $"coastline {coastline / 1000f:F1} km vs {circle / 1000f:F1} km for a circle: ragged, not a blob");
            Assert.Less(cells * step * step, (maxX - minX) * (maxZ - minZ) * 0.85f, "not a rectangle");
        }

        [Test]
        public void MapFlattenAndSample()
        {
            var map = new IslandMap(Generator, 4); // coarse: 125 m spacing
            Assert.AreEqual(WorldGrid.k_TilesX * 4 + 1, map.Width);
            Assert.AreEqual(map[8, 4], map.Sample(8 * map.Spacing, 4 * map.Spacing), 1e-3f);
            map.Flatten(new Rect(1000f, 500f, 300f, 300f), 12f, 100f);
            Assert.AreEqual(12f, map.Sample(1125f, 625f), 1e-3f);
        }

        [Test]
        public void MansionSiteIsOnLandAndFlat()
        {
            Vector3 site = Generator.FindSite(new Rect(450f, 350f, 1100f, 850f), 8f, 30f);
            Assert.That(site.y, Is.InRange(8f, 30f));
            Assert.Greater(Generator.Landness(site.x, site.z), 0.04f);
        }
    }
}
