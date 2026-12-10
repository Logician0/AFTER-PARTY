using System.Collections.Generic;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>What a building's rooms are used for; picks the floor finish and the furniture.</summary>
    public enum RoomKind { None, House, Hotel, Shop, Office, Ward, Storage, Hall, Barracks, Lab, Bar, Barn, Garage }

    /// <summary>
    /// Furnishes an enterable building (D-127): pieces along the walls, then rows in the middle, never in the
    /// front doorway's path or on the stairs. Each piece is a few boxes in the building's combined mesh, so it
    /// collides with the building's mesh collider. Seeded by the caller's random.
    /// </summary>
    public static class Furniture
    {
        /// <summary>A piece: footprint width (along the wall) and depth, drawn centred on the origin, front facing -z.</summary>
        readonly struct Piece
        {
            public readonly float Width, Depth;
            public readonly System.Action<BuildingKit> Draw;
            public Piece(float width, float depth, System.Action<BuildingKit> draw) { Width = width; Depth = depth; Draw = draw; }
        }

        /// <summary>Inner finish (walls and ceilings) for a kind of building.</summary>
        public static Material WallFinish(RoomKind kind) =>
            kind == RoomKind.Storage || kind == RoomKind.Garage || kind == RoomKind.Barn ? M.Concrete : M.InteriorWall;

        /// <summary>Floor finish for a kind of building.</summary>
        public static Material FloorFinish(RoomKind kind)
        {
            switch (kind)
            {
                case RoomKind.Shop: case RoomKind.Office: case RoomKind.Ward: case RoomKind.Lab: return M.FloorTile;
                case RoomKind.Storage: case RoomKind.Garage: return M.DarkConcrete;
                default: return M.Deck;
            }
        }

        /// <summary>Fills every floor of an interior with furniture for its kind.</summary>
        public static void Furnish(BuildingKit kit, Interior interior, RoomKind kind, System.Random random)
        {
            if (!interior.Enterable || kind == RoomKind.None) return;
            for (int floor = 0; floor < interior.Floors; floor++)
            {
                float y = floor == 0 ? 0.02f : floor * interior.FloorHeight;
                var blocked = new List<Rect>();
                if (interior.HasStairs) blocked.Add(Grow(interior.Stairs, 0.4f));
                if (floor == 0) blocked.Add(new Rect(interior.DoorX - 1.4f, interior.Room.yMin - 0.1f, 2.8f, 3.2f));
                RoomKind use = FloorUse(kind, floor);
                AlongWalls(kit, interior.Room, y, blocked, WallPieces(use, interior.Floors), random);
                if (CentrePiece(use, out Piece centre, out Vector2 spacing)) Rows(kit, interior.Room, y, blocked, centre, spacing);
            }
        }

        /// <summary>Ground floors of hotels, hospitals and shop rows differ from the floors above.</summary>
        static RoomKind FloorUse(RoomKind kind, int floor)
        {
            if (floor == 0) return kind;
            switch (kind)
            {
                case RoomKind.Hotel: return RoomKind.House; // guest rooms
                case RoomKind.Bar: return RoomKind.Office;
                default: return kind;
            }
        }

        static Piece[] WallPieces(RoomKind use, int floors)
        {
            switch (use)
            {
                case RoomKind.House:
                    return floors == 1 ? new[] { Bed(), Wardrobe(), Kitchen(), Sofa(Pastel(0)), Dresser() }
                                       : new[] { Kitchen(), Fridge(), Sofa(Pastel(1)), Bed(), Wardrobe(), Dresser(), Shelf() };
                case RoomKind.Hotel: return new[] { Counter(), Sofa(Pastel(2)), Sofa(Pastel(3)), Plant() };
                case RoomKind.Shop: return new[] { Shelf(), Shelf(), Counter(), Fridge() };
                case RoomKind.Office: return new[] { Desk(), Cabinet(), Desk(), Shelf(), Cabinet() };
                case RoomKind.Ward: return new[] { HospitalBed(), HospitalBed(), Cabinet(), HospitalBed(), Desk() };
                case RoomKind.Storage: return new[] { Rack(), Rack(), Pallet() };
                case RoomKind.Hall: return new[] { Altar(), Plant() };
                case RoomKind.Barracks: return new[] { Bunk(), Locker(), Bunk(), Locker() };
                case RoomKind.Lab: return new[] { LabBench(), Cabinet(), LabBench(), Fridge() };
                case RoomKind.Bar: return new[] { BarCounter(), Shelf(), Fridge() };
                case RoomKind.Barn: return new[] { HayStack(), Workbench(), HayStack(), Pallet() };
                case RoomKind.Garage: return new[] { Workbench(), Rack(), Locker(), Tyres() };
                default: return new Piece[0];
            }
        }

        static bool CentrePiece(RoomKind use, out Piece piece, out Vector2 spacing)
        {
            switch (use)
            {
                case RoomKind.House: piece = DiningSet(); spacing = new Vector2(5f, 5f); return true;
                case RoomKind.Hotel: piece = DiningSet(); spacing = new Vector2(6f, 5f); return true;
                case RoomKind.Shop: piece = Gondola(); spacing = new Vector2(4.4f, 3.2f); return true;
                case RoomKind.Office: piece = Desk(); spacing = new Vector2(3.4f, 3f); return true;
                case RoomKind.Ward: piece = HospitalBed(); spacing = new Vector2(3.6f, 5.5f); return true;
                case RoomKind.Storage: piece = Pallet(); spacing = new Vector2(3.6f, 3.6f); return true;
                case RoomKind.Hall: piece = Pew(); spacing = new Vector2(4.2f, 1.6f); return true;
                case RoomKind.Lab: piece = LabBench(); spacing = new Vector2(4f, 3.2f); return true;
                case RoomKind.Bar: piece = DiningSet(); spacing = new Vector2(4.5f, 4f); return true;
                case RoomKind.Barn: piece = HayStack(); spacing = new Vector2(4f, 4f); return true;
                default: piece = default; spacing = default; return false;
            }
        }

        // ── Placement ────────────────────────────────────────────────────────────

        static Rect Grow(Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + 2f * by, r.height + 2f * by);

        static bool Fits(Rect room, Rect r, List<Rect> blocked)
        {
            if (r.xMin < room.xMin - 0.001f || r.xMax > room.xMax + 0.001f || r.yMin < room.yMin - 0.001f || r.yMax > room.yMax + 0.001f) return false;
            foreach (Rect b in blocked) if (b.Overlaps(r)) return false;
            return true;
        }

        /// <summary>Walks each wall (north, west, east, south) placing pieces backed against it, 0.5 m apart.</summary>
        static void AlongWalls(BuildingKit kit, Rect room, float y, List<Rect> blocked, Piece[] pieces, System.Random random)
        {
            if (pieces.Length == 0) return;
            int next = random.Next(pieces.Length);
            for (int wall = 0; wall < 4; wall++)
            {
                bool alongX = wall == 0 || wall == 3;
                float length = alongX ? room.width : room.height;
                for (float s = 0.3f; s < length;)
                {
                    Piece piece = pieces[next % pieces.Length];
                    float w = piece.Width, d = piece.Depth;
                    float c = s + w * 0.5f;
                    Rect r;
                    Vector3 at;
                    float yaw;
                    switch (wall)
                    {
                        case 0: r = new Rect(room.xMin + s, room.yMax - d, w, d); at = new Vector3(room.xMin + c, y, room.yMax - d * 0.5f); yaw = 0f; break;
                        case 1: r = new Rect(room.xMin, room.yMax - s - w, d, w); at = new Vector3(room.xMin + d * 0.5f, y, room.yMax - c); yaw = -90f; break;
                        case 2: r = new Rect(room.xMax - d, room.yMin + s, d, w); at = new Vector3(room.xMax - d * 0.5f, y, room.yMin + c); yaw = 90f; break;
                        default: r = new Rect(room.xMax - s - w, room.yMin, w, d); at = new Vector3(room.xMax - c, y, room.yMin + d * 0.5f); yaw = 180f; break;
                    }
                    if (s + w > length - 0.3f) break;
                    if (Fits(room, Grow(r, -0.01f), blocked))
                    {
                        kit.Place(at, yaw, piece.Draw);
                        blocked.Add(Grow(r, 0.25f));
                        s += w + 0.5f;
                        next++;
                    }
                    else s += 0.5f;
                }
            }
        }

        /// <summary>A grid of one piece in the middle of the room, 1.2 m clear of the wall pieces.</summary>
        static void Rows(BuildingKit kit, Rect room, float y, List<Rect> blocked, Piece piece, Vector2 spacing)
        {
            Rect inner = Grow(room, -1.8f);
            if (inner.width < piece.Width || inner.height < piece.Depth) return;
            int nx = Mathf.Max(1, Mathf.FloorToInt((inner.width - piece.Width) / spacing.x) + 1);
            int nz = Mathf.Max(1, Mathf.FloorToInt((inner.height - piece.Depth) / spacing.y) + 1);
            float x0 = inner.center.x - (nx - 1) * spacing.x * 0.5f, z0 = inner.center.y - (nz - 1) * spacing.y * 0.5f;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var at = new Vector3(x0 + i * spacing.x, y, z0 + j * spacing.y);
                var r = new Rect(at.x - piece.Width * 0.5f, at.z - piece.Depth * 0.5f, piece.Width, piece.Depth);
                if (!Fits(room, r, blocked)) continue;
                kit.Place(at, 0f, piece.Draw);
                blocked.Add(Grow(r, 0.4f));
            }
        }

        // ── Pieces ───────────────────────────────────────────────────────────────

        static Material Pastel(int i)
        {
            Color[] colors = { new Color(0.32f, 0.5f, 0.55f), new Color(0.55f, 0.32f, 0.28f), new Color(0.6f, 0.55f, 0.42f), new Color(0.28f, 0.36f, 0.5f) };
            return M.Fabric(colors[i % colors.Length]);
        }

        static void Legs(BuildingKit k, float w, float d, float h, Material m, float inset = 0.06f, float thick = 0.06f)
        {
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                k.Box(m, new Vector3(x * (w * 0.5f - inset), 0f, z * (d * 0.5f - inset)), new Vector3(thick, h, thick));
        }

        static void Chair(BuildingKit k, Vector3 at, float yaw)
        {
            k.Place(at, yaw, c =>
            {
                Legs(c, 0.45f, 0.45f, 0.45f, M.Wood, 0.04f, 0.05f);
                c.Box(M.Wood, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.05f, 0.45f), bottom: true);
                c.Box(M.Wood, new Vector3(0f, 0.5f, 0.2f), new Vector3(0.45f, 0.45f, 0.05f));
            });
        }

        static Piece Bed() => new Piece(1.6f, 2.1f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(1.6f, 0.35f, 2.1f));
            k.Box(M.Mattress, new Vector3(0f, 0.35f, 0.03f), new Vector3(1.5f, 0.2f, 2f));
            k.Box(Pastel(3), new Vector3(0f, 0.55f, -0.35f), new Vector3(1.54f, 0.04f, 1.25f));
            k.Box(M.Mattress, new Vector3(0f, 0.55f, 0.75f), new Vector3(1.3f, 0.12f, 0.35f));
            k.Box(M.Wood, new Vector3(0f, 0f, 1.02f), new Vector3(1.6f, 1.1f, 0.06f));
        });

        static Piece HospitalBed() => new Piece(1f, 2.1f, k =>
        {
            Legs(k, 0.95f, 2f, 0.5f, M.Steel);
            k.Box(M.Steel, new Vector3(0f, 0.5f, 0f), new Vector3(0.95f, 0.06f, 2f), bottom: true);
            k.Box(M.Mattress, new Vector3(0f, 0.56f, 0f), new Vector3(0.9f, 0.14f, 1.95f));
            k.Box(M.Steel, new Vector3(0f, 0f, 1f), new Vector3(0.95f, 1.05f, 0.05f));
            k.Box(M.Fabric(new Color(0.55f, 0.75f, 0.78f)), new Vector3(0f, 0.7f, -0.3f), new Vector3(0.92f, 0.03f, 1.1f));
        });

        static Piece Bunk() => new Piece(1f, 2f, k =>
        {
            Legs(k, 1f, 2f, 1.8f, M.Steel, 0.04f, 0.05f);
            foreach (float y in new[] { 0.3f, 1.2f })
            {
                k.Box(M.Steel, new Vector3(0f, y, 0f), new Vector3(0.95f, 0.05f, 1.95f), bottom: true);
                k.Box(M.Fabric(new Color(0.36f, 0.4f, 0.27f)), new Vector3(0f, y + 0.05f, 0f), new Vector3(0.88f, 0.14f, 1.9f));
            }
        });

        static Piece Wardrobe() => new Piece(1.2f, 0.6f, k => k.Box(M.Wood, Vector3.zero, new Vector3(1.2f, 2f, 0.6f)));

        static Piece Dresser() => new Piece(1f, 0.5f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(1f, 0.85f, 0.5f));
            for (int i = 0; i < 3; i++) k.Box(M.DarkTrim, new Vector3(0f, 0.2f + i * 0.25f, -0.255f), new Vector3(0.3f, 0.03f, 0.02f));
        });

        static Piece Kitchen() => new Piece(2.6f, 0.65f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(2.6f, 0.86f, 0.62f));
            k.Box(M.Trim, new Vector3(0f, 0.86f, 0f), new Vector3(2.62f, 0.04f, 0.65f));
            k.Box(M.Steel, new Vector3(0.6f, 0.9f, 0f), new Vector3(0.6f, 0.02f, 0.42f));
            k.Box(M.Wood, new Vector3(0f, 1.5f, 0.12f), new Vector3(2.6f, 0.7f, 0.35f), bottom: true);
        });

        static Piece Fridge() => new Piece(0.75f, 0.7f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(0.75f, 1.8f, 0.7f));
            k.Box(M.Steel, new Vector3(0.28f, 0.9f, -0.36f), new Vector3(0.03f, 0.5f, 0.03f));
        });

        static Piece Sofa(Material fabric) => new Piece(2.2f, 0.9f, k =>
        {
            k.Box(fabric, Vector3.zero, new Vector3(2.2f, 0.42f, 0.9f));
            k.Box(fabric, new Vector3(0f, 0.42f, 0.33f), new Vector3(2.2f, 0.45f, 0.24f));
            k.Box(fabric, new Vector3(-1f, 0.42f, 0f), new Vector3(0.2f, 0.22f, 0.9f));
            k.Box(fabric, new Vector3(1f, 0.42f, 0f), new Vector3(0.2f, 0.22f, 0.9f));
        });

        static Piece Plant() => new Piece(0.6f, 0.6f, k =>
        {
            k.Cylinder(M.DarkConcrete, Vector3.zero, 0.25f, 0.45f, 10);
            k.Cylinder(M.Fabric(new Color(0.2f, 0.42f, 0.18f)), new Vector3(0f, 0.45f, 0f), 0.3f, 0.9f, 8, 0.05f);
        });

        static Piece Shelf() => new Piece(2f, 0.5f, k =>
        {
            k.Box(M.Steel, new Vector3(-0.97f, 0f, 0f), new Vector3(0.05f, 2f, 0.5f));
            k.Box(M.Steel, new Vector3(0.97f, 0f, 0f), new Vector3(0.05f, 2f, 0.5f));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.1f + i * 0.5f;
                k.Box(M.Steel, new Vector3(0f, y, 0f), new Vector3(1.9f, 0.03f, 0.48f), bottom: true);
                k.Box(i % 2 == 0 ? M.Cardboard : M.Fabric(new Color(0.7f, 0.25f + 0.15f * i, 0.2f)), new Vector3(0f, y + 0.03f, 0f), new Vector3(1.8f, 0.3f - 0.04f * i, 0.36f));
            }
        });

        static Piece Gondola() => new Piece(3f, 1f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(3f, 1.5f, 0.12f));
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 3; i++)
            {
                float y = 0.1f + i * 0.45f;
                k.Box(M.WhitePaint, new Vector3(0f, y, side * 0.25f), new Vector3(2.9f, 0.03f, 0.38f), bottom: true);
                k.Box(i == 1 ? M.Cardboard : M.Fabric(new Color(0.3f + 0.2f * i, 0.35f, 0.6f - 0.15f * i)), new Vector3(0f, y + 0.03f, side * 0.25f), new Vector3(2.8f, 0.25f, 0.32f), top: true);
            }
        });

        static Piece Counter() => new Piece(2.6f, 0.8f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(2.6f, 1f, 0.8f));
            k.Box(M.DarkTrim, new Vector3(0f, 1f, 0f), new Vector3(2.66f, 0.04f, 0.86f));
            k.Box(M.DarkTrim, new Vector3(0.7f, 1.04f, 0.1f), new Vector3(0.45f, 0.3f, 0.35f));
        });

        static Piece BarCounter() => new Piece(3.2f, 1.6f, k =>
        {
            k.Box(M.Wood, new Vector3(0f, 0f, 0.3f), new Vector3(3.2f, 1.1f, 0.6f));
            k.Box(M.DarkTrim, new Vector3(0f, 1.1f, 0.3f), new Vector3(3.3f, 0.05f, 0.7f));
            for (int i = 0; i < 4; i++) k.Cylinder(M.Steel, new Vector3(-1.2f + i * 0.8f, 0f, -0.45f), 0.18f, 0.75f, 8);
        });

        static Piece Desk() => new Piece(1.6f, 1.4f, k =>
        {
            Legs(k, 1.6f, 0.8f, 0.72f, M.Steel);
            k.Box(M.Wood, new Vector3(0f, 0.72f, 0.3f), new Vector3(1.6f, 0.04f, 0.8f), bottom: true);
            k.Box(M.DarkTrim, new Vector3(0.2f, 0.76f, 0.5f), new Vector3(0.55f, 0.38f, 0.05f));
            Chair(k, new Vector3(0f, 0f, -0.45f), 180f);
        });

        static Piece Cabinet() => new Piece(0.5f, 0.6f, k => k.Box(M.Steel, Vector3.zero, new Vector3(0.5f, 1.3f, 0.6f)));

        static Piece Locker() => new Piece(0.9f, 0.5f, k =>
        {
            k.Box(M.Fabric(new Color(0.3f, 0.38f, 0.32f)), Vector3.zero, new Vector3(0.9f, 1.9f, 0.5f));
            for (int i = -1; i <= 1; i++) k.Box(M.DarkTrim, new Vector3(i * 0.3f, 0.2f, -0.255f), new Vector3(0.01f, 1.5f, 0.01f));
        });

        static Piece LabBench() => new Piece(2.4f, 0.8f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(2.4f, 0.9f, 0.8f));
            k.Box(M.DarkTrim, new Vector3(0f, 0.9f, 0f), new Vector3(2.44f, 0.04f, 0.84f));
            k.Box(M.Steel, new Vector3(-0.7f, 0.94f, 0.1f), new Vector3(0.5f, 0.35f, 0.4f));
            k.Cylinder(M.Glass, new Vector3(0.4f, 0.94f, 0f), 0.06f, 0.22f, 8);
            k.Cylinder(M.Glass, new Vector3(0.6f, 0.94f, 0.1f), 0.05f, 0.18f, 8);
        });

        static Piece Rack() => new Piece(3f, 1f, k =>
        {
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                k.Box(M.YellowPaint, new Vector3(x * 1.45f, 0f, z * 0.45f), new Vector3(0.08f, 3f, 0.08f));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.15f + i * 1f;
                k.Box(M.Steel, new Vector3(0f, y, 0f), new Vector3(3f, 0.05f, 1f), bottom: true);
                for (int j = 0; j < 3; j++) k.Box(M.Cardboard, new Vector3(-1f + j * 1f, y + 0.05f, 0f), new Vector3(0.8f, 0.5f + 0.1f * ((i + j) % 3), 0.8f));
            }
        });

        static Piece Pallet() => new Piece(1.2f, 1.2f, k =>
        {
            k.Box(M.Deck, Vector3.zero, new Vector3(1.2f, 0.15f, 1.2f));
            k.Box(M.Cardboard, new Vector3(0f, 0.15f, 0f), new Vector3(1.1f, 0.9f, 1.1f));
            k.Box(M.Cardboard, new Vector3(0.1f, 1.05f, -0.1f), new Vector3(0.7f, 0.5f, 0.7f));
        });

        static Piece Workbench() => new Piece(2f, 0.8f, k =>
        {
            Legs(k, 2f, 0.8f, 0.85f, M.Wood);
            k.Box(M.Wood, new Vector3(0f, 0.85f, 0f), new Vector3(2f, 0.08f, 0.8f), bottom: true);
            k.Box(M.Steel, new Vector3(-0.7f, 0.93f, -0.2f), new Vector3(0.25f, 0.18f, 0.2f));
            k.Box(M.Wood, new Vector3(0f, 0.2f, 0f), new Vector3(1.9f, 0.04f, 0.7f));
        });

        static Piece Tyres() => new Piece(0.8f, 0.8f, k =>
        {
            for (int i = 0; i < 4; i++) k.Cylinder(M.DarkTrim, new Vector3(0f, i * 0.22f, 0f), 0.36f, 0.2f, 12);
        });

        static Piece HayStack() => new Piece(2.4f, 1.2f, k =>
        {
            k.Box(M.Hay, new Vector3(-0.6f, 0f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
            k.Box(M.Hay, new Vector3(0.6f, 0f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
            k.Box(M.Hay, new Vector3(0f, 0.55f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
        });

        static Piece DiningSet() => new Piece(1.8f, 2f, k =>
        {
            Legs(k, 1.4f, 0.8f, 0.74f, M.Wood);
            k.Box(M.Wood, new Vector3(0f, 0.74f, 0f), new Vector3(1.4f, 0.04f, 0.8f), bottom: true);
            for (int x = -1; x <= 1; x += 2)
            {
                Chair(k, new Vector3(x * 0.35f, 0f, -0.7f), 180f);
                Chair(k, new Vector3(x * 0.35f, 0f, 0.7f), 0f);
            }
        });

        static Piece Pew() => new Piece(3.2f, 0.7f, k =>
        {
            k.Box(M.Wood, new Vector3(0f, 0.42f, 0f), new Vector3(3.2f, 0.06f, 0.45f), bottom: true);
            k.Box(M.Wood, new Vector3(0f, 0.42f, 0.22f), new Vector3(3.2f, 0.5f, 0.05f));
            k.Box(M.Wood, new Vector3(-1.55f, 0f, 0f), new Vector3(0.08f, 0.9f, 0.6f));
            k.Box(M.Wood, new Vector3(1.55f, 0f, 0f), new Vector3(0.08f, 0.9f, 0.6f));
        });

        static Piece Altar() => new Piece(2.4f, 1f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(2.4f, 1f, 1f));
            k.Box(M.Awning, new Vector3(0f, 1f, 0f), new Vector3(2.5f, 0.03f, 1.05f));
        });
    }
}
