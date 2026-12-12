using System.Collections.Generic;
using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>The snow mountain's places (D-154): a warm cabin at the end of the road, the marked path and the summit.</summary>
    public static partial class LocationBuilder
    {
        static Material Logs => M.Textured("M_B_Logs", "brown_planks_05", new Color(0.5f, 0.36f, 0.26f), 1.6f);
        static Material SnowRoof => NatureAssets.Snowy("M_SnowRoof", "Assets/_Game/Art/World/Terrain/snow_02/snow_02_diff_2k.jpg", "Assets/_Game/Art/World/Terrain/snow_02/snow_02_nor_gl_2k.jpg", Color.white, 0f, 1f, 0.6f);

        /// <summary>
        /// A log cabin: beds, a table, shelves and a burning stove that warms the player, a porch, a wood pile, a fire ring
        /// and the sign where the path to the summit starts.
        /// </summary>
        static void MountainCabin()
        {
            List<(Vector2 at, Vector2 inward)> gates = RoadGates(s_Plan, s_Location);
            Vector2 way = gates.Count > 0 ? gates[0].at : new Vector2(0f, -s_Location.Size.y * 0.5f);
            Vector3 front = Mathf.Abs(way.x) > Mathf.Abs(way.y) ? new Vector3(Mathf.Sign(way.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(way.y));
            const float w = 10f, d = 7.5f, high = 3f;

            var kit = new BuildingKit();
            BuildingKit.Facade f = F(Logs, 1, high, 3.2f, 1.2f, 1.2f, 1f, M.DarkTrim);
            f.Inside = M.Textured("M_B_CabinWall", "brown_planks_05", new Color(0.78f, 0.6f, 0.44f), 1.8f);
            f.Floor = M.OldWoodFloor;
            Interior inside = kit.Block(w, d, f, BuildingKit.Roof.Gable, SnowRoof, 0.75f);
            // Crossed log ends at the corners.
            foreach (float x in new[] { -w * 0.5f, w * 0.5f })
            foreach (float z in new[] { -d * 0.5f, d * 0.5f })
                for (int i = 0; i < 10; i++)
                {
                    bool alongX = i % 2 == 0;
                    kit.PushTurned(new Vector3(x, 0.15f + i * 0.3f, z), alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f));
                    kit.Cylinder(Logs, Vector3.down * 0.42f, 0.15f, 0.84f, 10);
                    kit.Pop();
                }
            Rect room = inside.Room;
            kit.Prop("vintage_day_bed", new Vector3(room.xMin + 1.1f, 0f, room.yMax - 0.55f));
            kit.Prop("vintage_day_bed", new Vector3(room.xMax - 1.1f, 0f, room.yMax - 0.55f));
            var stove = new Vector3(room.xMax - 0.6f, 0f, 0.4f);
            kit.Prop("barrel_stove", stove, 90f);
            kit.Cylinder(M.DarkTrim, stove + Vector3.up * 0.84f, 0.07f, high + 2.6f, 10); // the pipe goes out through the roof
            kit.Box(M.Concrete, stove - Vector3.up * 0.01f, new Vector3(1.1f, 0.03f, 1.1f));
            kit.Prop("round_wooden_table_01", new Vector3(room.xMin + 1.3f, 0f, -0.5f));
            kit.Prop("WoodenChair_01", new Vector3(room.xMin + 2.4f, 0f, -0.6f), 90f);
            kit.Prop("wooden_lantern_01", new Vector3(room.xMin + 1.3f, 0.76f, -0.5f));
            kit.Prop("ArmChair_01", new Vector3(room.xMax - 1.9f, 0f, -1.1f), 215f);
            kit.Prop("wooden_bookshelf_worn", new Vector3(0f, 0f, room.yMax - 0.32f));
            Furniture.Clutter(kit, new Vector3(room.xMin + 1.3f, 0.76f, -0.95f), 0.5f, 0.2f, 3, Furniture.Mess.Cafe);
            kit.LightSwitch(new Vector3(Mathf.Min(inside.DoorX + 1.15f, room.xMax - 0.3f), 1.2f, room.yMin + 0.012f), 180f, new[] { (new Vector3(0f, high - 0.4f, 0f), 8f) });
            // Porch: boards, posts and a snowed up lean-to roof.
            kit.Box(M.Deck, new Vector3(0f, -0.4f, -d * 0.5f - 1.15f), new Vector3(w, 0.42f, 2.3f));
            foreach (float x in new[] { -w * 0.5f + 0.2f, -1.6f + inside.DoorX, 1.6f + inside.DoorX, w * 0.5f - 0.2f }) kit.Cylinder(Logs, new Vector3(x, 0f, -d * 0.5f - 2.15f), 0.11f, 2.45f, 10);
            kit.PushTurned(new Vector3(0f, 2.58f, -d * 0.5f - 1.1f), Quaternion.Euler(-11f, 0f, 0f));
            kit.Box(M.Deck, Vector3.zero, new Vector3(w + 0.6f, 0.08f, 2.7f), bottom: true);
            kit.Box(SnowRoof, Vector3.up * 0.08f, new Vector3(w + 0.7f, 0.2f, 2.8f));
            kit.Pop();
            kit.Prop("rusted_spade_01", new Vector3(-w * 0.5f + 0.8f, 0.02f, -d * 0.5f - 0.2f));
            kit.Prop("painted_wooden_bench", new Vector3(w * 0.5f - 1.4f, 0.02f, -d * 0.5f - 0.45f));
            // Wood pile under the side eaves.
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < 12 - row; i++)
                {
                    kit.PushTurned(new Vector3(w * 0.5f + 0.45f, 0.1f + row * 0.17f, -1.6f + (i + row * 0.5f) * 0.2f), Quaternion.Euler(0f, 0f, 90f));
                    kit.Cylinder(M.Wood, Vector3.down * 0.25f, 0.095f, 0.5f, 7);
                    kit.Pop();
                }
            GameObject cabin = Save(kit, "Cabin", -front * 3.5f, Face(front));
            Warm(cabin.transform, stove + new Vector3(-0.5f, 0.55f, 0f), 7.5f);
            WaterfallBuilder.Mist(cabin.transform, "Chimney Smoke", stove + Vector3.up * (high + 3.5f), 0.12f, 9f, new Vector2(0.5f, 1.3f), new Vector2(3f, 5f), 0.16f, 0.9f);

            var yard = new BuildingKit();
            Vector3 side = new Vector3(front.z, 0f, -front.x), ring = front * 5.5f + side * 6.5f;
            yard.Prop("stone_fire_pit", ring);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 115f * Mathf.Deg2Rad;
                yard.PushTurned(ring + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 2f, Quaternion.Euler(0f, 90f - i * 115f, 90f));
                yard.Cylinder(Logs, Vector3.down * 0.8f, 0.2f, 1.6f, 10);
                yard.Pop();
            }
            yard.Prop("wooden_axe_03", front * 2.5f - side * 6.5f + Vector3.up * 0.5f, 40f);
            yard.Cylinder(Logs, front * 2.5f - side * 6.5f, 0.3f, 0.5f, 14); // chopping block
            Vector3 start = s_Plan.Trail.Count > 3 ? s_Plan.Trail[2] - s_Root.position : -front * 10f;
            start.y = Mathf.Max(0f, start.y);
            Vector3 edge = start.normalized * Mathf.Min(start.magnitude, s_Location.Size.y * 0.5f - 1f);
            SignPost(yard, new Vector3(edge.x, 0f, edge.z) + Vector3.Cross(Vector3.up, start.normalized) * 2.2f, Face(-start.normalized), "SUMMIT PATH");
            SignPost(yard, front * (s_Location.Size.y * 0.5f - 1.2f) - side * 4.5f, Face(front), "MOUNTAIN CABIN");
            Save(yard, "Yard", Vector3.zero);
            TrailMarkers();
        }

        static void Warm(Transform parent, Vector3 at, float radius)
        {
            var fire = new GameObject("Stove Fire");
            fire.transform.SetParent(parent, false);
            fire.transform.localPosition = at;
            var glow = fire.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.22f);
            glow.intensity = 2.2f;
            glow.range = 6f;
            glow.shadows = LightShadows.None;
            fire.AddComponent<WarmPlace>().Configure(radius, glow);
        }

        /// <summary>Tall poles with red tops beside the path, close enough to lead through falling snow.</summary>
        static void TrailMarkers()
        {
            List<Vector3> path = s_Plan.Trail;
            float run = 0f, next = 8f;
            BuildingKit kit = null;
            int count = 0;
            Vector3 origin = default;
            void Flush()
            {
                if (kit != null) Save(kit, "TrailPoles", origin, 0f, collider: false);
                kit = null;
            }
            for (int i = 1; i < path.Count; i++)
            {
                run += Vector3.Distance(path[i], path[i - 1]);
                if (run < next) continue;
                next = run + 19f;
                Vector3 along = path[i] - path[i - 1];
                along.y = 0f;
                Vector3 p = path[i] + Vector3.Cross(Vector3.up, along.normalized) * (count % 2 == 0 ? 1.45f : -1.45f);
                if (s_Plan.TryGetPad(p.x, p.z, 1f, out _)) continue;
                p.y = s_Plan.Map.Sample(p.x, p.z);
                if (kit == null)
                {
                    kit = new BuildingKit();
                    origin = p - s_Root.position;
                }
                Vector3 at = p - s_Root.position - origin;
                kit.Cylinder(M.Wood, at + Vector3.down * 0.4f, 0.045f, 2.2f, 7);
                kit.Cylinder(M.RedPaint, at + Vector3.up * 1.8f, 0.05f, 0.35f, 7);
                if (++count % 8 == 0) Flush();
            }
            Flush();
        }

        /// <summary>The top: a stone cairn with a flag, a bench and a view board.</summary>
        static void SummitView()
        {
            var kit = new BuildingKit();
            for (int ring = 0; ring < 7; ring++)
            {
                float r = 0.95f * (1f - ring / 8f);
                int stones = Mathf.Max(1, Mathf.RoundToInt(r * 8f));
                for (int i = 0; i < stones; i++)
                {
                    float a = (i + ring * 0.5f) / stones * Mathf.PI * 2f;
                    kit.PushTurned(new Vector3(Mathf.Cos(a) * r * 0.75f, ring * 0.21f, Mathf.Sin(a) * r * 0.75f), Quaternion.Euler(Range(-7f, 7f), Range(0f, 360f), Range(-7f, 7f)));
                    kit.Dome(M.DarkConcrete, Vector3.zero, Range(0.24f, 0.33f), 0.75f, 9);
                    kit.Pop();
                }
            }
            kit.Cylinder(M.Steel, Vector3.zero, 0.035f, 4.2f, 8);
            kit.Quad(M.RedPaint, new Vector3(0f, 3.4f, 0f), new Vector3(1.1f, 3.34f, 0.12f), new Vector3(1.1f, 4.02f, 0.12f), new Vector3(0f, 4.1f, 0f));
            kit.Quad(M.RedPaint, new Vector3(1.1f, 3.34f, 0.12f), new Vector3(0f, 3.4f, 0f), new Vector3(0f, 4.1f, 0f), new Vector3(1.1f, 4.02f, 0.12f));
            Bench(kit, new Vector3(-2.6f, 0f, 1.6f), Face(new Vector3(-1f, 0f, 1f)));
            SignPost(kit, new Vector3(2.4f, 0f, 2.2f), Face(new Vector3(0f, 0f, -1f)), "SUMMIT VIEW");
            Save(kit, "Summit", Vector3.zero);
        }
    }
}
