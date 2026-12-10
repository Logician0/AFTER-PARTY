using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// World layout constants and tile math (Bible 7.1, 7.2): 4500 m by 3000 m, origin at the south west
    /// corner, 9 by 6 tiles of 500 m named Tile_X_Z. Pure, unit tested.
    /// </summary>
    public static class WorldGrid
    {
        public const float k_TileSize = 500f;
        public const int k_TilesX = 9;
        public const int k_TilesZ = 6;
        public const float k_SizeX = k_TileSize * k_TilesX;
        public const float k_SizeZ = k_TileSize * k_TilesZ;
        public const float k_SeaLevel = 0f;
        public const float k_MinHeight = -30f;
        public const float k_MaxHeight = 280f;

        public static string TileName(Vector2Int tile) => $"Tile_{tile.x}_{tile.y}";

        public static bool InBounds(Vector2Int tile) => tile.x >= 0 && tile.y >= 0 && tile.x < k_TilesX && tile.y < k_TilesZ;

        /// <summary>Tile containing a world position (clamped to the grid).</summary>
        public static Vector2Int TileOf(Vector3 position) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(position.x / k_TileSize), 0, k_TilesX - 1),
            Mathf.Clamp(Mathf.FloorToInt(position.z / k_TileSize), 0, k_TilesZ - 1));

        public static Vector3 TileOrigin(Vector2Int tile) => new Vector3(tile.x * k_TileSize, 0f, tile.y * k_TileSize);

        /// <summary>Horizontal distance from a position to the nearest point of a tile (0 inside it).</summary>
        public static float DistanceToTile(Vector3 position, Vector2Int tile)
        {
            float minX = tile.x * k_TileSize, minZ = tile.y * k_TileSize;
            float dx = Mathf.Max(minX - position.x, 0f, position.x - (minX + k_TileSize));
            float dz = Mathf.Max(minZ - position.z, 0f, position.z - (minZ + k_TileSize));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The 3 by 3 neighbourhood around a tile, clipped to the grid (Bible 7.2).</summary>
        public static List<Vector2Int> Neighbourhood(Vector2Int centre)
        {
            var result = new List<Vector2Int>(9);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var tile = new Vector2Int(centre.x + dx, centre.y + dz);
                if (InBounds(tile)) result.Add(tile);
            }
            return result;
        }
    }
}
