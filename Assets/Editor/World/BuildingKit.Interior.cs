using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>The rooms of an enterable building, in the building's own frame (x across, z deep, front at -z).</summary>
    public struct Interior
    {
        public bool Enterable;
        public Rect Room;          // inner floor area (x, z)
        public int Floors;
        public float FloorHeight;
        public float DoorX;        // centre of the front doorway on the -z wall
        public bool HasStairs;
        public Rect Stairs;        // both stair flights and their landings, on every floor (keep clear)
        public float BackDoorX;    // centre of the ground floor back doorway on the +z wall, NaN when there is none
        public float[] Piers;      // x of the solid wall between window bays on the front and back walls
        public float[] SidePiers;  // z of the same on the side walls
        public float PierWidth, SidePierWidth, FrontPierWidth; // solid wall at those points (front: ground floor only), 0 where the glass runs through

        /// <summary>Underside of the ceiling over a storey.</summary>
        public float CeilingY(int floor) => floor < Floors - 1 ? (floor + 1) * FloorHeight - BuildingKit.SlabThickness : Floors * FloorHeight - 0.02f;
    }

    /// <summary>A storey split by a partition: the open front room, the rooms behind it and their doorways.</summary>
    public struct Partitioned
    {
        public Rect Front;
        public List<Rect> Cells;       // rooms behind the partition, west to east; the last opens onto the stair landing when there are stairs
        public List<Vector3> Doorways; // centre of each partition doorway at floor level
    }

    public sealed partial class BuildingKit
    {
        const float k_Rise = 0.19f, k_Going = 0.28f, k_Lane = 1.2f, k_Landing = 1.2f, k_Slab = 0.25f;
        const float k_Partition = 0.12f, k_DoorWidth = 0.95f, k_DoorHeight = 2.1f;

        /// <summary>Floor slab thickness between storeys.</summary>
        public const float SlabThickness = k_Slab;

        readonly List<(Matrix4x4 frame, float depth, Interior rooms)> m_Entrances = new List<(Matrix4x4, float, Interior)>();
        readonly List<(string id, Matrix4x4 at)> m_Props = new List<(string, Matrix4x4)>();

        /// <summary>A model prop (InteriorProps) standing at a point of the current frame, turned by yaw.</summary>
        public void Prop(string id, Vector3 position, float yaw = 0f) =>
            m_Props.Add((id, m_Matrix * Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one)));

        /// <summary>Records each block's front door and rooms on the building (access audit, missions).</summary>
        void PlaceEntrances(GameObject building)
        {
            foreach ((Matrix4x4 frame, float depth, Interior rooms) in m_Entrances)
            {
                var entrance = building.AddComponent<Game.World.BuildingEntrance>();
                entrance.Door = frame.MultiplyPoint3x4(new Vector3(rooms.DoorX, 0f, -depth * 0.5f));
                entrance.Out = frame.MultiplyVector(Vector3.back);
                entrance.Room = rooms.Room;
                entrance.Floors = rooms.Floors;
                entrance.FloorHeight = rooms.FloorHeight;
                entrance.HasStairs = rooms.HasStairs;
                entrance.Stairs = rooms.Stairs;
            }
        }

        /// <summary>A point just above where a prop stands, to tell its storey.</summary>
        static Vector3 Foot(Matrix4x4 at) => (Vector3)at.GetColumn(3) + Vector3.up * 0.03f;

        /// <summary>Instantiates the recorded props under a "Props" child of the building.</summary>
        public void PlaceProps(Transform building, System.Predicate<Vector3> here = null)
        {
            if (!m_Props.Exists(p => here == null || here(Foot(p.at)))) return;
            var group = new GameObject("Props").transform;
            group.SetParent(building, false);
            foreach ((string id, Matrix4x4 at) in m_Props)
            {
                if (here != null && !here(Foot(at))) continue;
                var prop = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(id), group);
                prop.transform.localPosition = at.GetColumn(3);
                prop.transform.localRotation = at.rotation;
            }
        }

        /// <summary>
        /// Floors, ceilings and scissor stairs inside a Block: two 1.2 m flights side by side against the east wall
        /// that alternate per storey, an opening in each slab above a flight, rails round the openings.
        /// </summary>
        Interior Rooms(float width, float depth, Facade f, bool backDoor)
        {
            float t = f.Depth, hw = width * 0.5f, hd = depth * 0.5f, fh = f.FloorHeight;
            var room = new Rect(-hw + t, -hd + t, width - 2f * t, depth - 2f * t);
            int bays = Mathf.Max(1, Mathf.RoundToInt(width / f.Spacing));
            float doorX = -hw + (bays / 2 + 0.5f) * (width / bays);
            Material floor = f.Floor != null ? f.Floor : BuildingMaterials.Deck;
            Material ceiling = f.Inside == BuildingMaterials.InteriorWall ? BuildingMaterials.Ceiling : f.Inside;

            int steps = Mathf.CeilToInt(fh / k_Rise);
            float run = steps * k_Going;
            bool stairs = f.Floors > 1 && room.height >= run + 2f * k_Landing + 0.5f && room.width >= 2f * k_Lane + 2f;
            var laneA = new Rect(room.xMax - k_Lane, room.yMax - k_Landing - run, k_Lane, run);
            var laneB = new Rect(laneA.xMin - k_Lane, laneA.yMin, k_Lane, run);

            for (int k = 0; k < f.Floors; k++)
            {
                float y = k * fh;
                bool hasHole = stairs && k > 0;
                Rect hole = (k - 1) % 2 == 0 ? laneA : laneB;
                Horizontal(floor, room, hasHole, hole, k == 0 ? 0.02f : y, true);
                if (k > 0)
                {
                    Horizontal(ceiling, room, hasHole, hole, y - k_Slab, false);
                    if (hasHole)
                    {
                        HoleSides(f.Inside, room, hole, y - k_Slab, y);
                        Rails(room, hole, y, arrivesNorth: (k - 1) % 2 == 0);
                    }
                }
                if (stairs && k < f.Floors - 1) Flight(k % 2 == 0 ? laneA : laneB, y, fh / steps, steps, k % 2 == 0, floor, f.Inside);
            }
            Horizontal(ceiling, room, false, default, f.Floors * fh - 0.02f, false);

            int sideBays = Mathf.Max(1, Mathf.RoundToInt(depth / f.Spacing));
            var piers = new float[bays - 1];
            for (int i = 1; i < bays; i++) piers[i - 1] = -hw + i * width / bays;
            var sidePiers = new float[sideBays - 1];
            for (int i = 1; i < sideBays; i++) sidePiers[i - 1] = -hd + i * depth / sideBays;
            var interior = new Interior
            {
                Enterable = true, Room = room, Floors = f.Floors, FloorHeight = fh, DoorX = doorX, HasStairs = stairs,
                Stairs = stairs ? new Rect(laneB.xMin, laneA.yMin - k_Landing, 2f * k_Lane, run + 2f * k_Landing) : Rect.zero,
                BackDoorX = backDoor ? hw - (bays / 2 + 0.5f) * (width / bays) : float.NaN, Piers = piers, SidePiers = sidePiers,
                PierWidth = f.PierWidth(width), SidePierWidth = f.PierWidth(depth), FrontPierWidth = f.GroundShopfront ? 0.6f : f.PierWidth(width),
            };
            m_Entrances.Add((m_Matrix, depth, interior));
            return interior;
        }

        /// <summary>Horizontal surface over a rectangle (x, z) at height y, facing up or down, with an optional hole.</summary>
        void Horizontal(Material material, Rect r, bool hasHole, Rect hole, float y, bool up)
        {
            if (!hasHole)
            {
                FaceY(material, r, y, up);
                return;
            }
            FaceY(material, Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin), y, up);
            FaceY(material, Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax), y, up);
            FaceY(material, Rect.MinMaxRect(r.xMin, hole.yMin, hole.xMin, hole.yMax), y, up);
            FaceY(material, Rect.MinMaxRect(hole.xMax, hole.yMin, r.xMax, hole.yMax), y, up);
        }

        void FaceY(Material material, Rect r, float y, bool up)
        {
            if (r.width < 0.01f || r.height < 0.01f) return;
            Vector3 a = new Vector3(r.xMin, y, r.yMin), b = new Vector3(r.xMax, y, r.yMin), c = new Vector3(r.xMax, y, r.yMax), d = new Vector3(r.xMin, y, r.yMax);
            if (up) Quad(material, a, b, c, d, r.xMin, r.yMin);
            else Quad(material, d, c, b, a, r.xMin, r.yMax);
        }

        /// <summary>The slab edges inside a stair opening (sides against the outer wall are hidden and skipped).</summary>
        void HoleSides(Material material, Rect room, Rect h, float y0, float y1)
        {
            if (h.xMin > room.xMin + 0.01f) Quad(material, new Vector3(h.xMin, y0, h.yMin), new Vector3(h.xMin, y0, h.yMax), new Vector3(h.xMin, y1, h.yMax), new Vector3(h.xMin, y1, h.yMin));
            if (h.xMax < room.xMax - 0.01f) Quad(material, new Vector3(h.xMax, y0, h.yMax), new Vector3(h.xMax, y0, h.yMin), new Vector3(h.xMax, y1, h.yMin), new Vector3(h.xMax, y1, h.yMax));
            Quad(material, new Vector3(h.xMax, y0, h.yMin), new Vector3(h.xMin, y0, h.yMin), new Vector3(h.xMin, y1, h.yMin), new Vector3(h.xMax, y1, h.yMin));
            Quad(material, new Vector3(h.xMin, y0, h.yMax), new Vector3(h.xMax, y0, h.yMax), new Vector3(h.xMax, y1, h.yMax), new Vector3(h.xMin, y1, h.yMax));
        }

        /// <summary>1 m balustrades along both long sides of an opening and across its closed end.</summary>
        void Rails(Rect room, Rect h, float y, bool arrivesNorth)
        {
            const float thick = 0.06f, tall = 1f;
            if (h.xMin > room.xMin + 0.01f) Box(BuildingMaterials.Steel, new Vector3(h.xMin - thick * 0.5f, y, h.center.y), new Vector3(thick, tall, h.height));
            if (h.xMax < room.xMax - 0.01f) Box(BuildingMaterials.Steel, new Vector3(h.xMax + thick * 0.5f, y, h.center.y), new Vector3(thick, tall, h.height));
            float z = arrivesNorth ? h.yMin - thick * 0.5f : h.yMax + thick * 0.5f;
            Box(BuildingMaterials.Steel, new Vector3(h.center.x, y, z), new Vector3(h.width, tall, thick));
        }

        /// <summary>A straight flight of solid steps filling a lane, climbing north (or south) by one storey.</summary>
        void Flight(Rect lane, float y, float rise, int steps, bool north, Material tread, Material sides)
        {
            for (int i = 0; i < steps; i++)
            {
                float z0 = north ? lane.yMin + i * k_Going : lane.yMax - (i + 1) * k_Going;
                Box(sides, new Vector3(lane.center.x, y, z0 + k_Going * 0.5f), new Vector3(lane.width, (i + 1) * rise, k_Going), topMaterial: tread);
            }
        }

        /// <summary>
        /// Splits a storey into an open front room and a row of rooms 2.8 to 4.8 m deep along the back wall, one per
        /// few window bays (cross walls meet the outer walls between windows). Each back room has a framed doorway
        /// with its door standing open; the room beside the stairs stays open to the stair landing so every storey
        /// is reachable. Walls carry a skirting board. False when the storey is too small to split.
        /// </summary>
        public bool Partition(Interior r, int floor, Material wall, out Partitioned layout)
        {
            layout = default;
            Rect room = r.Room;
            float x1 = r.HasStairs ? r.Stairs.xMin : room.xMax;
            float zp = float.NaN;
            foreach (float z in r.SidePiers)
            {
                float back = room.yMax - z;
                if (back >= 2.8f && back <= 4.8f && z - room.yMin >= 4f && (float.IsNaN(zp) || Mathf.Abs(back - 3.6f) < Mathf.Abs(room.yMax - zp - 3.6f))) zp = z;
            }
            if (float.IsNaN(zp) && room.height >= 8f) zp = room.yMax - 3.6f;
            if (float.IsNaN(zp) || x1 - room.xMin < 3f) return false;

            var xs = new List<float> { room.xMin };
            foreach (float x in r.Piers)
                if (x - xs[xs.Count - 1] >= 2.8f && x1 - x >= 2.8f) xs.Add(x);
            xs.Add(x1);

            float y = floor == 0 ? 0.02f : floor * r.FloorHeight, top = r.CeilingY(floor), h = top - y, t = k_Partition;
            layout = new Partitioned
            {
                Front = Rect.MinMaxRect(room.xMin, room.yMin, room.xMax, zp - t * 0.5f),
                Cells = new List<Rect>(), Doorways = new List<Vector3>(),
            };
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i] + (i == 0 ? 0f : t * 0.5f), b = xs[i + 1] - (i + 2 == xs.Count ? 0f : t * 0.5f);
                layout.Cells.Add(Rect.MinMaxRect(a, zp + t * 0.5f, b, room.yMax));
                float d0 = a + 0.35f, d1 = d0 + k_DoorWidth;
                Segment(wall, new Vector3(xs[i], y, zp), new Vector3(d0, y, zp), h);
                Segment(wall, new Vector3(d1, y, zp), new Vector3(xs[i + 1], y, zp), h);
                Box(wall, new Vector3((d0 + d1) * 0.5f, y + k_DoorHeight, zp), new Vector3(k_DoorWidth, h - k_DoorHeight, t), top: false, bottom: true);
                DoorFrame(d0, d1, y, zp);
                Box(BuildingMaterials.Door, new Vector3(d0 + 0.03f, y, zp + t * 0.5f + 0.46f), new Vector3(0.04f, k_DoorHeight - 0.03f, 0.9f)); // open leaf, hinged at the west jamb
                layout.Doorways.Add(new Vector3((d0 + d1) * 0.5f, y, zp));
                if (i > 0) Segment(wall, new Vector3(xs[i], y, zp + t * 0.5f), new Vector3(xs[i], y, room.yMax), h);
            }
            return true;
        }

        /// <summary>A partition wall between two points of a floor, with a skirting board on both faces.</summary>
        void Segment(Material wall, Vector3 a, Vector3 b, float height)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.02f) return;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            Vector3 c = (a + b) * 0.5f;
            Box(wall, c, alongX ? new Vector3(length, height, k_Partition) : new Vector3(k_Partition, height, length), top: false);
            Box(BuildingMaterials.Trim, c, alongX ? new Vector3(length, 0.09f, k_Partition + 0.03f) : new Vector3(k_Partition + 0.03f, 0.09f, length));
        }

        /// <summary>Architrave round a doorway in an x-running partition: two jambs and a head, proud of both faces.</summary>
        void DoorFrame(float x0, float x1, float y, float z)
        {
            const float w = 0.07f;
            float depth = k_Partition + 0.04f;
            Box(BuildingMaterials.Trim, new Vector3(x0 + w * 0.5f, y, z), new Vector3(w, k_DoorHeight, depth));
            Box(BuildingMaterials.Trim, new Vector3(x1 - w * 0.5f, y, z), new Vector3(w, k_DoorHeight, depth));
            Box(BuildingMaterials.Trim, new Vector3((x0 + x1) * 0.5f, y + k_DoorHeight - w, z), new Vector3(x1 - x0, w, depth), bottom: true);
        }

        /// <summary>Skirting board round the inside of the outer walls, broken at the ground floor doorways.</summary>
        public void Skirting(Interior r, int floor)
        {
            Rect room = r.Room;
            float y = floor == 0 ? 0.02f : floor * r.FloorHeight;
            const float h = 0.09f, d = 0.02f;
            void Run(float x0, float x1, float z, float gapAt)
            {
                if (!float.IsNaN(gapAt) && gapAt > x0 && gapAt < x1)
                {
                    Run(x0, gapAt - 0.85f, z, float.NaN);
                    Run(gapAt + 0.85f, x1, z, float.NaN);
                    return;
                }
                if (x1 - x0 > 0.05f) Box(BuildingMaterials.Trim, new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(x1 - x0, h, d));
            }
            Run(room.xMin, room.xMax, room.yMin + d * 0.5f, floor == 0 ? r.DoorX : float.NaN);
            Run(room.xMin, room.xMax, room.yMax - d * 0.5f, floor == 0 ? r.BackDoorX : float.NaN);
            Box(BuildingMaterials.Trim, new Vector3(room.xMin + d * 0.5f, y, room.center.y), new Vector3(d, h, room.height));
            float east = r.HasStairs ? r.Stairs.yMin : room.yMax; // the stairs fill the east wall's back part
            Box(BuildingMaterials.Trim, new Vector3(room.xMax - d * 0.5f, y, (room.yMin + east) * 0.5f), new Vector3(d, h, east - room.yMin));
        }

        /// <summary>Furniture and fittings are drawn through this: a part's footprint centred on a point, turned by yaw.</summary>
        public void Place(Vector3 position, float yaw, System.Action<BuildingKit> draw)
        {
            Push(position, yaw);
            draw(this);
            Pop();
        }
    }
}
