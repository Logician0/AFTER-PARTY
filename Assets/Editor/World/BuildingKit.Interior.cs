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
    }

    public sealed partial class BuildingKit
    {
        const float k_Rise = 0.19f, k_Going = 0.28f, k_Lane = 1.2f, k_Landing = 1.2f, k_Slab = 0.25f;

        bool m_Enterable;

        /// <summary>
        /// Floors, ceilings and scissor stairs inside a Block: two 1.2 m flights side by side against the east wall
        /// that alternate per storey, an opening in each slab above a flight, rails round the openings.
        /// </summary>
        Interior Rooms(float width, float depth, Facade f)
        {
            m_Enterable = true;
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

            return new Interior
            {
                Enterable = true, Room = room, Floors = f.Floors, FloorHeight = fh, DoorX = doorX, HasStairs = stairs,
                Stairs = stairs ? new Rect(laneB.xMin, laneA.yMin - k_Landing, 2f * k_Lane, run + 2f * k_Landing) : Rect.zero,
            };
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

        /// <summary>Furniture and fittings are drawn through this: a part's footprint centred on a point, turned by yaw.</summary>
        public void Place(Vector3 position, float yaw, System.Action<BuildingKit> draw)
        {
            Push(position, yaw);
            draw(this);
            Pop();
        }
    }
}
