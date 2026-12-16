using System.Collections.Generic;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>What a building's rooms are used for; picks the floor finish and the furniture.</summary>
    public enum RoomKind { None, House, Hotel, Shop, Office, Ward, Storage, Hall, Barracks, Lab, Bar, Barn, Garage, Casino }

    /// <summary>
    /// Furnishes an enterable building (D-127, D-128): back rooms behind a partition for homes, offices and wards,
    /// pieces along the walls, rows in the middle and ceiling fittings, never in a doorway's path or on the stairs.
    /// Built pieces are boxes in the building's combined mesh (colliding with its mesh collider); the rest are
    /// CC0 model props (InteriorProps) with their own colliders. Seeded by the caller's random.
    /// </summary>
    public static partial class Furniture
    {
        /// <summary>A piece: footprint width (along the wall) and depth, drawn centred on the origin, front facing -z.</summary>
        readonly struct Piece
        {
            public readonly float Width, Depth;
            public readonly System.Action<BuildingKit> Draw;
            public readonly bool Single; // at most one in a room
            public Piece(float width, float depth, System.Action<BuildingKit> draw, bool single = false) { Width = width; Depth = depth; Draw = draw; Single = single; }
            public Piece Once() => new Piece(Width, Depth, Draw, true);
        }

        /// <summary>Ground floor area (x, z) of the next building left empty for a mission to build in.</summary>
        public static Rect? KeepClear;

        /// <summary>Inner finish (walls and ceilings) for a kind of building.</summary>
        public static Material WallFinish(RoomKind kind) =>
            kind == RoomKind.Storage || kind == RoomKind.Garage || kind == RoomKind.Barn ? M.Concrete : M.InteriorWall;

        /// <summary>Floor finish for a kind of building.</summary>
        public static Material FloorFinish(RoomKind kind)
        {
            switch (kind)
            {
                case RoomKind.Shop: case RoomKind.Office: case RoomKind.Lab: return M.FloorTile;
                case RoomKind.Ward: return M.Linoleum;
                case RoomKind.Storage: case RoomKind.Garage: return M.WornConcrete;
                case RoomKind.House: case RoomKind.Hotel: return M.WoodFloor;
                default: return M.OldWoodFloor;
            }
        }

        /// <summary>
        /// Fills every floor of an interior: skirting, a partition with back rooms where the kind has them, wall
        /// pieces and centre rows in the front room, room sets in the back rooms and ceiling fittings. Returns the
        /// partition doorways (kept clear of furniture).
        /// </summary>
        public static List<Vector3> Furnish(BuildingKit kit, Interior interior, RoomKind kind, System.Random random)
        {
            var doorways = new List<Vector3>();
            if (!interior.Enterable || kind == RoomKind.None) return doorways;
            for (int floor = 0; floor < interior.Floors; floor++)
            {
                float y = floor == 0 ? 0.02f : floor * interior.FloorHeight;
                var blocked = new List<Rect>();
                if (interior.HasStairs) blocked.Add(Grow(interior.Stairs, 0.4f));
                if (floor == 0) blocked.Add(new Rect(interior.DoorX - 1.4f, interior.Room.yMin - 0.1f, 2.8f, 3.2f));
                if (floor == 0 && !float.IsNaN(interior.BackDoorX)) blocked.Add(new Rect(interior.BackDoorX - 1.4f, interior.Room.yMax - 3.1f, 2.8f, 3.2f));
                if (floor == 0 && KeepClear.HasValue) blocked.Add(KeepClear.Value);
                RoomKind use = FloorUse(kind, floor);
                kit.Skirting(interior, floor);

                Rect front = interior.Room;
                var lit = new List<Rect>();
                Partitioned? rooms = null;
                if (HasBackRooms(use) && kit.Partition(interior, floor, WallFinish(kind), out Partitioned layout))
                {
                    rooms = layout;
                    front = layout.Front;
                    for (int i = 0; i < layout.Doorways.Count; i++)
                    {
                        Vector3 d = layout.Doorways[i];
                        blocked.Add(new Rect(d.x - 0.75f, d.z - 1.5f, 1.5f, 3f));
                        doorways.Add(d);
                        WallHanging(kit, d, layout.Cells[i].xMax, layout.Front.yMax, use, blocked);
                    }
                    for (int i = 0; i < layout.Cells.Count; i++)
                    {
                        Rect cell = layout.Cells[i];
                        lit.Add(cell);
                        bool hall = interior.HasStairs && i == layout.Cells.Count - 1; // opens onto the stair landing
                        if (!hall) AlongWalls(kit, cell, y, blocked, use == RoomKind.House && i == 0 ? Bathroom() : CellPieces(use, random, cell), random, inOrder: true);
                    }
                }
                lit.Add(front);
                WallPosters(kit, interior, floor, y, front, use, blocked);
                if (use == RoomKind.Hall && floor == 0) AltarAtTheBack(kit, front, y, blocked);
                AlongWalls(kit, front, y, blocked, WallPieces(use, rooms != null), random, inOrder: use == RoomKind.House);
                if (CentrePiece(use, out Piece centre, out Vector2 spacing)) Rows(kit, front, y, blocked, centre, spacing);
                foreach (Rect area in lit) Ceiling(kit, area, interior, floor, use);
                Switches(kit, interior, floor, y, front, rooms); // every room has a light switch (D-147)
            }
            return doorways;
        }

        /// <summary>
        /// A picture (homes) or clock (offices, wards) on the front face of the partition beside a doorway, with
        /// the floor under it kept clear so nothing tall stands in front of it.
        /// </summary>
        static void WallHanging(BuildingKit kit, Vector3 door, float cellEnd, float wallZ, RoomKind use, List<Rect> blocked)
        {
            float x = door.x + 1.5f;
            if (x + 0.6f > cellEnd) return;
            string id = use == RoomKind.House ? "hanging_picture_frame_01" : "wall_clock";
            Vector3 size = InteriorProps.Size(id);
            kit.Prop(id, new Vector3(x, door.y + (use == RoomKind.House ? 1.3f : 2f), wallZ - size.z * 0.5f));
            blocked.Add(new Rect(x - 0.55f, wallZ - 0.7f, 1.1f, 0.7f));
        }

        /// <summary>Homes, guest floors, offices and wards get rooms behind a partition; the rest stay open plan.</summary>
        static bool HasBackRooms(RoomKind use) => use == RoomKind.House || use == RoomKind.Office || use == RoomKind.Ward;

        /// <summary>What goes in a back room, shuffled per room.</summary>
        static Piece[] CellPieces(RoomKind use, System.Random random, Rect cell)
        {
            Piece[] set;
            switch (use)
            {
                case RoomKind.House: set = new[] { cell.height > 3.8f ? Bed() : BedAlongWall(), Wardrobe(), Dresser(), Plant(random.Next(2)) }; break;
                case RoomKind.Office: set = new[] { Desk(), Bookshelf(), Cabinet(), Plant(random.Next(2)) }; break;
                case RoomKind.Ward: set = new[] { HospitalBed(), Cabinet(), Wheelchair(), TrashCan() }; break;
                default: return new Piece[0];
            }
            for (int i = set.Length - 1; i > 1; i--) // the first piece (bed, desk) goes first on the back wall
            {
                int j = 1 + random.Next(i);
                (set[i], set[j]) = (set[j], set[i]);
            }
            for (int i = 0; i < set.Length; i++) set[i] = set[i].Once();
            return set;
        }

        /// <summary>Ceiling fittings in a grid over an area, clear of the stair openings.</summary>
        static void Ceiling(BuildingKit kit, Rect area, Interior interior, int floor, RoomKind use)
        {
            string id;
            switch (use)
            {
                case RoomKind.House: case RoomKind.Hotel: id = "modern_ceiling_lamp_01"; break;
                case RoomKind.Bar: case RoomKind.Casino: case RoomKind.Hall: case RoomKind.Barracks: id = "ceiling_fan"; break;
                case RoomKind.Barn: return;
                default: id = "mounted_fluorescent_lights"; break;
            }
            float top = interior.CeilingY(floor);
            float headroom = id == "modern_ceiling_lamp_01" ? Mathf.Min(InteriorProps.Size(id).y, top - (floor == 0 ? 0f : floor * interior.FloorHeight) - 2.1f) : InteriorProps.Size(id).y;
            if (headroom <= 0.05f) return;
            float spacing = Mathf.Max(id == "mounted_fluorescent_lights" ? 3.5f : 4.5f, Mathf.Sqrt(area.width * area.height / 40f)); // at most ~40 per area
            int nx = Mathf.Max(1, Mathf.RoundToInt(area.width / spacing)), nz = Mathf.Max(1, Mathf.RoundToInt(area.height / spacing));
            Rect stairs = interior.HasStairs ? Grow(interior.Stairs, 0.3f) : Rect.zero;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var at = new Vector2(area.xMin + (i + 0.5f) * area.width / nx, area.yMin + (j + 0.5f) * area.height / nz);
                if (interior.HasStairs && stairs.Contains(at)) continue;
                float y = top - Mathf.Min(headroom, InteriorProps.Size(id).y) - 0.01f;
                if (id == "mounted_fluorescent_lights")
                {
                    kit.Prop(id, new Vector3(at.x, y, at.y - 0.15f));
                    kit.Prop(id, new Vector3(at.x, y, at.y + 0.15f));
                }
                else kit.Prop(id, new Vector3(at.x, top - InteriorProps.Size(id).y, at.y));
            }
        }

        /// <summary>Ground floors of hotels, hospitals and shop rows differ from the floors above.</summary>
        static RoomKind FloorUse(RoomKind kind, int floor)
        {
            if (floor == 0) return kind;
            switch (kind)
            {
                case RoomKind.Hotel: return RoomKind.House; // guest rooms
                case RoomKind.Bar: case RoomKind.Casino: return RoomKind.Office;
                default: return kind;
            }
        }

        static Piece[] WallPieces(RoomKind use, bool bedrooms)
        {
            switch (use)
            {
                case RoomKind.House:
                    return bedrooms ? new[] { Kitchen().Once(), Lounge("sofa_02").Once(), TvUnit().Once(), Bookshelf(), FloorLamp(), Plant(1), Armchair("ArmChair_01"), Dresser().Once() }
                                    : new[] { Bed().Once(), Kitchen().Once(), TvUnit().Once(), Wardrobe().Once(), Lounge("Sofa_01").Once(), FloorLamp(), Dresser().Once(), Plant(0) };
                case RoomKind.Hotel: return new[] { Counter(), Model("atm").Once(), Lounge("Sofa_01"), Armchair("modern_arm_chair_01"), Plant(0), Lounge("sofa_02"), Plant(1) };
                case RoomKind.Shop: return ShopWall();
                case RoomKind.Office: return new[] { Desk(), Cabinet(), Bookshelf(), Desk(), Extinguisher(), Plant(1), TrashCan() };
                case RoomKind.Ward: return new[] { HospitalBed(), HospitalBed(), Cabinet(), Wheelchair(), HospitalBed(), Extinguisher(), TrashCan() };
                case RoomKind.Storage: return new[] { Rack(), MetalRack(), Crates(), Rack(), Barrels(), Boxes(), Extinguisher() };
                case RoomKind.Hall: return new[] { Plant(0), Model("painted_wooden_bench"), Plant(1), Model("wooden_bookshelf_worn").Once() };
                case RoomKind.Barracks: return new[] { Bunk(), Locker(), Bunk(), Locker(), Crates() };
                case RoomKind.Lab: return new[] { LabBench(), Cabinet(), LabBench(), Fridge(), Extinguisher() };
                case RoomKind.Bar: return new[] { BarCounter(), BackBar(), Cooler(), Plant(0), BackBar() };
                case RoomKind.Casino: return new[] { SlotMachines(), SlotMachines(), BarCounter(), BackBar(), SlotMachines(), Model("atm").Once(), Plant(0) };
                case RoomKind.Barn: return new[] { HayStack(), Workbench(), HayStack(), Pallet(), Barrels() };
                case RoomKind.Garage: return new[] { Workbench(), ToolChest(), Rack(), Locker(), Tyres(), Barrels(), Extinguisher() };
                default: return new Piece[0];
            }
        }

        static bool CentrePiece(RoomKind use, out Piece piece, out Vector2 spacing)
        {
            switch (use)
            {
                case RoomKind.House: piece = DiningSet(); spacing = new Vector2(5f, 5f); return true;
                case RoomKind.Hotel: piece = DiningSet(); spacing = new Vector2(6f, 5f); return true;
                case RoomKind.Shop: piece = ShopCentre(out spacing); return true;
                case RoomKind.Office: piece = Desk(); spacing = new Vector2(3.4f, 3f); return true;
                case RoomKind.Ward: piece = HospitalBed(); spacing = new Vector2(3.6f, 5.5f); return true;
                case RoomKind.Storage: piece = Pallet(); spacing = new Vector2(3.6f, 3.6f); return true;
                case RoomKind.Hall: piece = Pew(); spacing = new Vector2(4.2f, 1.6f); return true;
                case RoomKind.Lab: piece = LabBench(); spacing = new Vector2(4f, 3.2f); return true;
                case RoomKind.Bar: piece = CafeTable(); spacing = new Vector2(4.5f, 4f); return true;
                case RoomKind.Casino: piece = CardTable(); spacing = new Vector2(5f, 4.5f); return true;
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

        /// <summary>
        /// Walks each wall (north, west, east, south) placing pieces backed against it, 0.5 m apart: in turn from a random
        /// one, or in order from the first. What is too wide for the rest of the wall, or is in the room already and wanted
        /// once, is passed over. A piece in order waits for a place it fits, so a small bathroom still gets its shower.
        /// </summary>
        static void AlongWalls(BuildingKit kit, Rect room, float y, List<Rect> blocked, Piece[] pieces, System.Random random, bool inOrder = false)
        {
            if (pieces.Length == 0) return;
            int next = random.Next(pieces.Length);
            if (inOrder) next = 0;
            var placed = new bool[pieces.Length];
            for (int wall = 0; wall < 4; wall++)
            {
                bool alongX = wall == 0 || wall == 3;
                float length = alongX ? room.width : room.height;
                for (float s = 0.3f; s < length;)
                {
                    bool stood = false;
                    for (int i = 0; i < pieces.Length && !stood; i++)
                    {
                        int k = (next + i) % pieces.Length;
                        Piece piece = pieces[k];
                        if (piece.Single && placed[k] || s + piece.Width > length - 0.3f) continue;
                        Rect r = AgainstWall(room, wall, s, piece, out Vector3 at, out float yaw);
                        at.y = y;
                        if (Fits(room, Grow(r, -0.01f), blocked))
                        {
                            kit.Place(at, yaw, piece.Draw);
                            blocked.Add(Grow(r, 0.25f));
                            s += piece.Width + 0.5f;
                            placed[k] = stood = true;
                            if (i == 0 || !inOrder) next = k + 1; // in order, what did not fit here is tried again further on
                        }
                        else if (!inOrder) break;
                    }
                    if (!stood) s += 0.5f;
                }
            }
        }

        /// <summary>Footprint, place and turn of a piece that starts s metres along a wall of the room.</summary>
        static Rect AgainstWall(Rect room, int wall, float s, Piece piece, out Vector3 at, out float yaw)
        {
            float w = piece.Width, d = piece.Depth, c = s + w * 0.5f;
            switch (wall)
            {
                case 0: at = new Vector3(room.xMin + c, 0f, room.yMax - d * 0.5f); yaw = 0f; return new Rect(room.xMin + s, room.yMax - d, w, d);
                case 1: at = new Vector3(room.xMin + d * 0.5f, 0f, room.yMax - c); yaw = -90f; return new Rect(room.xMin, room.yMax - s - w, d, w);
                case 2: at = new Vector3(room.xMax - d * 0.5f, 0f, room.yMin + c); yaw = 90f; return new Rect(room.xMax - d, room.yMin + s, d, w);
                default: at = new Vector3(room.xMax - c, 0f, room.yMin + d * 0.5f); yaw = 180f; return new Rect(room.xMax - s - w, room.yMin, w, d);
            }
        }

        /// <summary>The altar stands in the middle of the back wall, where the benches look.</summary>
        static void AltarAtTheBack(BuildingKit kit, Rect room, float y, List<Rect> blocked)
        {
            Piece altar = Altar();
            Rect r = AgainstWall(room, 0, (room.width - altar.Width) * 0.5f, altar, out Vector3 at, out float yaw);
            r.yMin -= 0.8f;
            if (!Fits(room, Grow(r, -0.01f), blocked)) return;
            at += new Vector3(0f, y, -0.6f); // the priest stands behind it
            kit.Place(at, yaw, altar.Draw);
            blocked.Add(Grow(r, 0.4f));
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

        /// <summary>Made up double bed with a night stand.</summary>
        static Piece Bed()
        {
            Vector3 bed = InteriorProps.Size("home_bed"), stand = InteriorProps.Size("painted_wooden_nightstand");
            float width = bed.x + stand.x + 0.04f;
            return new Piece(width, bed.z, k =>
            {
                k.Prop("home_bed", new Vector3(-width * 0.5f + bed.x * 0.5f, 0f, 0f));
                k.Prop("painted_wooden_nightstand", new Vector3(width * 0.5f - stand.x * 0.5f, 0f, bed.z * 0.5f - stand.z * 0.5f));
            });
        }

        /// <summary>The same bed with its side to the wall, for bedrooms too short to walk past its foot.</summary>
        static Piece BedAlongWall()
        {
            Vector3 bed = InteriorProps.Size("home_bed");
            return new Piece(bed.z, bed.x, k => k.Prop("home_bed", Vector3.zero, -90f));
        }

        static Piece HospitalBed() => Model("hospital_bed");

        static Piece Bunk() => Model("bunk_bed");

        static Piece Wardrobe() => Model("drawer_cabinet");

        static Piece Dresser() => new Piece(InteriorProps.Size("painted_wooden_cabinet").x, InteriorProps.Size("painted_wooden_cabinet").z, k =>
        {
            k.Prop("painted_wooden_cabinet", Vector3.zero);
            k.Prop("Television_01", new Vector3(0f, InteriorProps.Size("painted_wooden_cabinet").y, 0.02f));
        });

        /// <summary>Sink, cupboards and oven with a shelf of crockery and the microwave above, and the fridge beside them.</summary>
        static Piece Kitchen()
        {
            Vector3 unit = InteriorProps.Size("kitchen_unit"), fridge = InteriorProps.Size("fridge");
            float width = unit.x + fridge.x + 0.03f, depth = Mathf.Max(unit.z, fridge.z), x = -width * 0.5f + unit.x * 0.5f, wall = depth * 0.5f;
            return new Piece(width, depth, k =>
            {
                k.Prop("kitchen_unit", new Vector3(x, 0f, wall - unit.z * 0.5f));
                k.Prop("fridge", new Vector3(width * 0.5f - fridge.x * 0.5f, 0f, wall - fridge.z * 0.5f));
                foreach (float y in new[] { 1.45f, 1.85f }) k.Box(M.Wood, new Vector3(x, y, wall - 0.17f), new Vector3(unit.x, 0.035f, 0.34f), bottom: true);
                k.Prop("vintage_microwave", new Vector3(x - 0.48f, 1.485f, wall - 0.19f));
                Clutter(k, new Vector3(x + 0.32f, 1.485f, wall - 0.17f), 0.4f, 0.1f, 6, Mess.Home);
                Clutter(k, new Vector3(x, 1.885f, wall - 0.17f), 0.7f, 0.1f, 7, Mess.Home);
            });
        }

        static Piece Fridge() => Model("fridge");

        /// <summary>A model piece: its fitted footprint, nothing else.</summary>
        static Piece Model(string id)
        {
            Vector3 size = InteriorProps.Size(id);
            return new Piece(size.x, size.z, k => k.Prop(id, Vector3.zero));
        }

        /// <summary>Sofa backed against the wall with a coffee table in front.</summary>
        static Piece Lounge(string sofa)
        {
            Vector3 s = InteriorProps.Size(sofa), t = InteriorProps.Size("CoffeeTable_01");
            float depth = s.z + 0.5f + t.z;
            return new Piece(Mathf.Max(s.x, t.x), depth, k =>
            {
                k.Box(Pastel(1), new Vector3(0f, 0.005f, 0f), new Vector3(Mathf.Max(s.x, t.x) * 0.95f, 0.012f, depth * 0.9f)); // rug
                k.Prop(sofa, new Vector3(0f, 0f, depth * 0.5f - s.z * 0.5f));
                k.Prop("CoffeeTable_01", new Vector3(0f, 0f, -depth * 0.5f + t.z * 0.5f));
                Clutter(k, new Vector3(0f, t.y, -depth * 0.5f + t.z * 0.5f), t.x * 0.36f, t.z * 0.28f, 4, Mess.Home);
            });
        }

        static Piece Armchair(string id) => Model(id);
        static Piece Plant(int variant) => Model(variant % 2 == 0 ? "potted_plant_01" : "potted_plant_02");
        static Piece Bookshelf() => Model("wooden_bookshelf_worn");
        static Piece Wheelchair() => Model("wheelchair_01");
        static Piece TrashCan() => Model("metal_trash_can");
        static Piece ToolChest() => Model("metal_tool_chest");
        static Piece Extinguisher() => new Piece(0.4f, 0.4f, k => k.Prop("korean_fire_extinguisher_01", Vector3.zero));
        static Piece MetalRack() => new Piece(InteriorProps.Size("worn_metal_rack").x, InteriorProps.Size("worn_metal_rack").z, k =>
        {
            k.Prop("worn_metal_rack", Vector3.zero);
            k.Prop("cardboard_box_01", new Vector3(-0.2f, 0f, 0f), 90f);
        });

        static Piece SteelShelves() => new Piece(InteriorProps.Size("steel_frame_shelves_01").x, InteriorProps.Size("steel_frame_shelves_01").z, k =>
            k.Prop("steel_frame_shelves_01", Vector3.zero));

        /// <summary>Two crates side by side and one on top.</summary>
        static Piece Crates()
        {
            Vector3 c = InteriorProps.Size("wooden_crate_01");
            return new Piece(c.x * 2f + 0.05f, c.z, k =>
            {
                k.Prop("wooden_crate_01", new Vector3(-c.x * 0.5f - 0.025f, 0f, 0f));
                k.Prop("wooden_crate_01", new Vector3(c.x * 0.5f + 0.025f, 0f, 0f), 180f);
                k.Prop("wooden_crate_01", new Vector3(0.1f, c.y, 0f), 6f);
            });
        }

        static Piece Barrels()
        {
            float d = InteriorProps.Size("Barrel_01").x + 0.04f;
            return new Piece(d * 2f, d * 2f, k =>
            {
                for (int i = 0; i < 4; i++) if (i != 3) k.Prop("Barrel_01", new Vector3((i % 2 - 0.5f) * d, 0f, (i / 2 - 0.5f) * d), i * 70f);
            });
        }

        /// <summary>A stack of cardboard boxes and plastic crates.</summary>
        static Piece Boxes()
        {
            Vector3 b = InteriorProps.Size("cardboard_box_01"), p = InteriorProps.Size("plastic_crate_01");
            return new Piece(b.x + p.x + 0.1f, Mathf.Max(b.z, p.z), k =>
            {
                k.Prop("cardboard_box_01", new Vector3(-p.x * 0.5f - 0.05f, 0f, 0f));
                k.Prop("cardboard_box_01", new Vector3(-p.x * 0.5f - 0.05f, b.y, 0f), 8f);
                k.Prop("plastic_crate_01", new Vector3(b.x * 0.5f + 0.05f, 0f, 0f));
                k.Prop("plastic_crate_01", new Vector3(b.x * 0.5f + 0.05f, p.y, 0f), 180f);
            });
        }

        static Piece Counter() => new Piece(2.6f, 0.8f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(2.6f, 1f, 0.8f));
            k.Box(M.DarkTrim, new Vector3(0f, 1f, 0f), new Vector3(2.66f, 0.04f, 0.86f));
            k.Prop("CashRegister_01", new Vector3(0.7f, 1.04f, 0.1f));
            Clutter(k, new Vector3(-0.45f, 1.04f, 0f), 0.65f, 0.25f, 5, Mess.Desk);
        });

        static Piece BarCounter() => new Piece(3.2f, 1.6f, k =>
        {
            k.Box(M.Wood, new Vector3(0f, 0f, 0.3f), new Vector3(3.2f, 1.1f, 0.6f));
            k.Box(M.DarkTrim, new Vector3(0f, 1.1f, 0.3f), new Vector3(3.3f, 0.05f, 0.7f));
            for (int i = 0; i < 4; i++) k.Prop("bar_chair_round_01", new Vector3(-1.2f + i * 0.8f, 0f, -0.5f), i * 37f);
            Clutter(k, new Vector3(0f, 1.15f, 0.3f), 1.45f, 0.22f, 9, Mess.Cafe);
        });

        /// <summary>Office desk with a chair behind it and a laptop facing the chair.</summary>
        static Piece Desk()
        {
            Vector3 desk = InteriorProps.Size("metal_office_desk"), chair = InteriorProps.Size("SchoolChair_01");
            float depth = desk.z + 0.25f + chair.z;
            return new Piece(desk.x, depth, k =>
            {
                float z = depth * 0.5f - desk.z * 0.5f;
                k.Prop("metal_office_desk", new Vector3(0f, 0f, z));
                k.Prop("classic_laptop", new Vector3(0.3f, desk.y, z + 0.05f));
                Clutter(k, new Vector3(-desk.x * 0.26f, desk.y, z), desk.x * 0.15f, desk.z * 0.3f, 4, Mess.Desk);
                k.Prop("SchoolChair_01", new Vector3(0.15f, 0f, -depth * 0.5f + chair.z * 0.5f), 180f);
            });
        }

        /// <summary>Steel filing cabinet with four drawers.</summary>
        static Piece Cabinet() => new Piece(0.5f, 0.62f, k =>
        {
            k.Box(M.DarkTrim, new Vector3(0f, 0f, 0.02f), new Vector3(0.48f, 1.3f, 0.56f));
            k.Box(M.Steel, new Vector3(0f, 1.3f, 0.01f), new Vector3(0.5f, 0.02f, 0.6f), bottom: true);
            foreach (float x in new[] { -0.245f, 0.245f }) k.Box(M.Steel, new Vector3(x, 0f, 0.01f), new Vector3(0.01f, 1.3f, 0.6f));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.06f + i * 0.31f;
                k.Box(M.Steel, new Vector3(0f, y, -0.27f), new Vector3(0.465f, 0.295f, 0.025f), bottom: true);
                k.Box(M.DarkTrim, new Vector3(0f, y + 0.15f, -0.29f), new Vector3(0.14f, 0.02f, 0.02f), bottom: true);
                k.Box(M.WhitePaint, new Vector3(0f, y + 0.2f, -0.284f), new Vector3(0.09f, 0.045f, 0.005f));
            }
        });

        static Piece Locker() => Model("locker_row");

        static Piece LabBench() => new Piece(2.4f, 0.8f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(2.4f, 0.9f, 0.8f));
            k.Box(M.DarkTrim, new Vector3(0f, 0.9f, 0f), new Vector3(2.44f, 0.04f, 0.84f));
            k.Prop("industrial_microscope", new Vector3(-0.7f, 0.94f, 0.1f), 180f);
            k.Cylinder(M.Glass, new Vector3(0.4f, 0.94f, 0f), 0.06f, 0.22f, 8);
            k.Cylinder(M.Glass, new Vector3(0.6f, 0.94f, 0.1f), 0.05f, 0.18f, 8);
        });

        /// <summary>Pallet racking with cardboard boxes on three levels.</summary>
        static Piece Rack() => new Piece(3f, 1f, k =>
        {
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                k.Box(M.YellowPaint, new Vector3(x * 1.45f, 0f, z * 0.45f), new Vector3(0.08f, 3f, 0.08f));
            Vector3 b = InteriorProps.Size("cardboard_box_01");
            for (int i = 0; i < 3; i++)
            {
                float y = 0.15f + i * 1f;
                k.Box(M.Steel, new Vector3(0f, y, 0f), new Vector3(3f, 0.05f, 1f), bottom: true);
                for (int j = 0; j < 5; j++)
                {
                    float x = -1.12f + j * 0.56f;
                    if ((i * 3 + j) % 5 == 4) continue; // gaps where something was taken
                    k.Prop("cardboard_box_01", new Vector3(x, y + 0.05f, 0f), (i * 7 + j * 11) % 13 - 6f);
                    if ((i + j) % 2 == 0) k.Prop("cardboard_box_01", new Vector3(x + 0.02f, y + 0.05f + b.y, 0.02f), (i * 5 + j * 17) % 19 - 9f);
                }
            }
        });

        /// <summary>A wooden pallet loaded with cardboard boxes, two layers and a loose one on top.</summary>
        static Piece Pallet() => new Piece(1.42f, 1.51f, k =>
        {
            Vector3 p = InteriorProps.Size("pallet_pile"), b = InteriorProps.Size("cardboard_box_01");
            k.Prop("pallet_pile", Vector3.zero);
            for (int layer = 0; layer < 2; layer++)
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z += 2)
                k.Prop("cardboard_box_01", new Vector3(x * (b.x + 0.02f), p.y + layer * b.y, z * (b.z * 0.5f + 0.01f)), z < 0 ? 0f : 180f);
            k.Prop("cardboard_box_01", new Vector3(0.1f, p.y + 2f * b.y, 0.1f), 24f);
        });

        static Piece Workbench() => new Piece(2f, 0.8f, k =>
        {
            Legs(k, 2f, 0.8f, 0.85f, M.Wood);
            k.Box(M.Wood, new Vector3(0f, 0.85f, 0f), new Vector3(2f, 0.08f, 0.8f), bottom: true);
            k.Box(M.Steel, new Vector3(-0.7f, 0.93f, -0.2f), new Vector3(0.25f, 0.18f, 0.2f));
            k.Box(M.Wood, new Vector3(0f, 0.2f, 0f), new Vector3(1.9f, 0.04f, 0.7f));
            Clutter(k, new Vector3(0.3f, 0.93f, 0f), 0.6f, 0.28f, 4, Mess.Work);
        });

        /// <summary>Old tyres standing in a row, propped on edge.</summary>
        static Piece Tyres() => new Piece(1f, 0.7f, k =>
        {
            for (int i = 0; i < 4; i++) k.Prop("old_tyre", new Vector3(-0.36f + i * 0.24f, 0f, 0f), 90f + i * 4f);
        });

        static Piece HayStack() => new Piece(2.4f, 1.2f, k =>
        {
            k.Box(M.Hay, new Vector3(-0.6f, 0f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
            k.Box(M.Hay, new Vector3(0.6f, 0f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
            k.Box(M.Hay, new Vector3(0f, 0.55f, 0f), new Vector3(1.15f, 0.55f, 1.15f));
        });

        /// <summary>Table with two chairs on each long side, facing it.</summary>
        static Piece DiningSet()
        {
            Vector3 t = InteriorProps.Size("wooden_table_02"), c = InteriorProps.Size("plastic_monobloc_chair_01");
            float depth = t.z + 2f * c.z;
            return new Piece(Mathf.Max(t.x, 2f * c.x + 0.05f), depth, k =>
            {
                k.Prop("wooden_table_02", Vector3.zero);
                Clutter(k, new Vector3(0f, t.y, 0f), t.x * 0.38f, t.z * 0.32f, 7, Mess.Home);
                for (int x = -1; x <= 1; x += 2)
                {
                    k.Prop("plastic_monobloc_chair_01", new Vector3(x * (c.x * 0.5f + 0.03f), 0f, -t.z * 0.5f - c.z * 0.5f + 0.15f), 180f);
                    k.Prop("plastic_monobloc_chair_01", new Vector3(x * (c.x * 0.5f + 0.03f), 0f, t.z * 0.5f + c.z * 0.5f - 0.15f), 0f);
                }
            });
        }

        /// <summary>Round table with four chairs round it.</summary>
        static Piece CafeTable()
        {
            Vector3 t = InteriorProps.Size("round_wooden_table_01"), c = InteriorProps.Size("plastic_monobloc_chair_01");
            float r = t.x * 0.5f + c.z * 0.5f - 0.1f, span = 2f * r + c.z;
            return new Piece(span, span, k =>
            {
                k.Prop("round_wooden_table_01", Vector3.zero);
                Clutter(k, new Vector3(0f, t.y, 0f), t.x * 0.28f, t.x * 0.28f, 5, Mess.Cafe);
                for (int i = 0; i < 4; i++)
                {
                    float yaw = i * 90f;
                    Vector3 at = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, r);
                    k.Prop("plastic_monobloc_chair_01", at, yaw);
                }
            });
        }

        /// <summary>Two church benches end to end, looking to the back of the church.</summary>
        static Piece Pew()
        {
            Vector3 size = InteriorProps.Size("church_pew");
            return new Piece(size.x * 2f + 0.04f, size.z, k =>
            {
                for (int x = -1; x <= 1; x += 2) k.Prop("church_pew", new Vector3(x * (size.x * 0.5f + 0.02f), 0f, 0f), 180f);
            });
        }

        /// <summary>Wooden altar under a white cloth, with candles and a vase.</summary>
        static Piece Altar() => new Piece(2.4f, 1f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(2.1f, 0.94f, 0.8f));
            k.Box(M.DarkTrim, Vector3.zero, new Vector3(2.2f, 0.1f, 0.9f));
            k.Box(M.Wood, new Vector3(0f, 0.94f, 0f), new Vector3(2.4f, 0.06f, 1f), bottom: true);
            k.Box(M.WhiteCanvas, new Vector3(0f, 0.62f, 0f), new Vector3(1.3f, 0.385f, 1.02f), bottom: true);
            k.Prop("brass_candleholders", new Vector3(0f, 1.005f, 0.2f));
            k.Prop("brass_vase_01", new Vector3(-0.95f, 1f, 0.1f));
            k.Prop("brass_vase_01", new Vector3(0.95f, 1f, 0.1f), 90f);
        });
    }
}
