using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Sampled heights for the whole world on a regular grid whose spacing matches the tile heightmaps, so
    /// adjacent tiles share edge samples (no seams). Built in the editor by the world generator.
    /// </summary>
    public class IslandMap
    {
        public readonly int SamplesPerTile;
        public readonly int Width;
        public readonly int Depth;
        public readonly float Spacing;
        public readonly float[] Heights;

        public IslandMap(IslandGenerator generator, int samplesPerTile)
        {
            SamplesPerTile = samplesPerTile;
            Width = WorldGrid.k_TilesX * samplesPerTile + 1;
            Depth = WorldGrid.k_TilesZ * samplesPerTile + 1;
            Spacing = WorldGrid.k_TileSize / samplesPerTile;
            Heights = new float[Width * Depth];
            for (int j = 0; j < Depth; j++)
            for (int i = 0; i < Width; i++)
                Heights[j * Width + i] = generator.Height(i * Spacing, j * Spacing);
        }

        public float this[int i, int j] => Heights[Mathf.Clamp(j, 0, Depth - 1) * Width + Mathf.Clamp(i, 0, Width - 1)];

        /// <summary>Bilinear height at a world position.</summary>
        public float Sample(float x, float z)
        {
            float fx = x / Spacing, fz = z / Spacing;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            float tx = fx - i, tz = fz - j;
            return Mathf.Lerp(Mathf.Lerp(this[i, j], this[i + 1, j], tx), Mathf.Lerp(this[i, j + 1], this[i + 1, j + 1], tx), tz);
        }

        /// <summary>Lowers one sample to the target height if it is higher (river carving).</summary>
        public void LowerTo(int i, int j, float target)
        {
            int k = j * Width + i;
            if (Heights[k] > target) Heights[k] = target;
        }

        /// <summary>Blends one sample toward a height by weight 0..1 (road flattening).</summary>
        public void BlendTo(int i, int j, float target, float weight)
        {
            int k = j * Width + i;
            Heights[k] = Mathf.Lerp(Heights[k], target, Mathf.Clamp01(weight));
        }

        /// <summary>Flattens a rectangle to a height with a smooth border (building pads, Bible 7.5).</summary>
        public void Flatten(Rect area, float height, float border)
        {
            for (int j = 0; j < Depth; j++)
            for (int i = 0; i < Width; i++)
            {
                float x = i * Spacing, z = j * Spacing;
                float dx = Mathf.Max(area.xMin - x, 0f, x - area.xMax);
                float dz = Mathf.Max(area.yMin - z, 0f, z - area.yMax);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d >= border) continue;
                float t = Mathf.SmoothStep(0f, 1f, d / border);
                Heights[j * Width + i] = Mathf.Lerp(height, Heights[j * Width + i], t);
            }
        }

        /// <summary>True if any sample in the tile is above the given height (tiles that need a terrain).</summary>
        public bool TileHasLand(Vector2Int tile, float above = -3f)
        {
            int i0 = tile.x * SamplesPerTile, j0 = tile.y * SamplesPerTile;
            for (int j = j0; j <= j0 + SamplesPerTile; j++)
            for (int i = i0; i <= i0 + SamplesPerTile; i++)
                if (this[i, j] > above) return true;
            return false;
        }
    }
}
