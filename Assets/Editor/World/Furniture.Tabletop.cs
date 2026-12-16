using System.Collections.Generic;
using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>Small things left on tables and counters, and posters on indoor walls (D-150).</summary>
    public static partial class Furniture
    {
        /// <summary>What people left on a surface.</summary>
        internal enum Mess { Home, Cafe, Desk, Work }

        enum Small { Can, TippedCan, Bottle, Cup, Plate, Snack, Magazine, Papers, Phone, Jar }

        static int s_Clutter;

        static Small[] Mix(Mess mess) => mess switch
        {
            Mess.Cafe => new[] { Small.Can, Small.Can, Small.Cup, Small.Plate, Small.Bottle, Small.Can, Small.TippedCan, Small.Snack },
            Mess.Desk => new[] { Small.Can, Small.Papers, Small.Cup, Small.Phone, Small.Can, Small.Magazine, Small.Snack },
            Mess.Work => new[] { Small.Can, Small.TippedCan, Small.Bottle, Small.Can, Small.Papers, Small.Jar },
            _ => new[] { Small.Can, Small.Cup, Small.Plate, Small.Magazine, Small.Can, Small.Bottle, Small.Snack, Small.TippedCan, Small.Phone, Small.Jar },
        };

        /// <summary>
        /// Scatters drinks cans, cups, plates, bottles, snacks and papers on a surface: centre is on the table top,
        /// half extents in metres, hole keeps the middle free (parasol poles). Items never touch each other.
        /// </summary>
        internal static void Clutter(BuildingKit k, Vector3 centre, float halfX, float halfZ, int count, Mess mess, float hole = 0f)
        {
            var rng = new System.Random(1301 * ++s_Clutter);
            Small[] mix = Mix(mess);
            int first = rng.Next(mix.Length);
            var taken = new List<Vector3>(); // x, z, radius
            for (int i = 0; i < count; i++)
            {
                Small item = mix[(first + i) % mix.Length];
                float radius = item switch { Small.Plate => 0.115f, Small.Magazine => 0.15f, Small.Papers => 0.17f, Small.Snack => 0.1f, Small.Phone => 0.08f, Small.TippedCan => 0.08f, _ => 0.045f };
                for (int attempt = 0; attempt < 14; attempt++)
                {
                    float x = ((float)rng.NextDouble() * 2f - 1f) * halfX, z = ((float)rng.NextDouble() * 2f - 1f) * halfZ;
                    if (hole > 0f && x * x + z * z < (hole + radius) * (hole + radius)) continue;
                    bool clear = true;
                    foreach (Vector3 t in taken) clear &= (x - t.x) * (x - t.x) + (z - t.y) * (z - t.y) > (radius + t.z) * (radius + t.z);
                    if (!clear) continue;
                    taken.Add(new Vector3(x, z, radius));
                    k.Push(centre + new Vector3(x, 0.001f, z), (float)rng.NextDouble() * 360f);
                    k.Soft(() => Draw(k, item, rng));
                    k.Pop();
                    break;
                }
            }
        }

        static void Draw(BuildingKit k, Small item, System.Random rng)
        {
            int design = rng.Next(32);
            Material china = M.Plain("M_B_China", new Color(0.93f, 0.92f, 0.88f), 0.6f);
            switch (item)
            {
                case Small.Can: Product(k, 0, design, Vector3.zero, ProductSize(0)); break;
                case Small.TippedCan: DroppedCan(k, Vector3.zero, 0f, design); break;
                case Small.Bottle: Product(k, 1, design, Vector3.zero, ProductSize(1)); break;
                case Small.Jar: Product(k, 5, design, Vector3.zero, ProductSize(5)); break;
                case Small.Snack: Product(k, 3, design, Vector3.zero, ProductSize(3)); break;
                case Small.Cup:
                    k.Cylinder(china, Vector3.zero, 0.033f, 0.09f, 10, 0.04f);
                    k.Cylinder(M.Plain("M_B_Coffee", new Color(0.16f, 0.08f, 0.03f), 0.7f), new Vector3(0f, 0.0895f, 0f), 0.034f, 0.001f, 10);
                    k.Box(china, new Vector3(0.052f, 0.03f, 0f), new Vector3(0.03f, 0.04f, 0.01f), bottom: true);
                    break;
                case Small.Plate:
                    k.Cylinder(china, Vector3.zero, 0.075f, 0.016f, 14, 0.11f);
                    k.Cylinder(M.Plain("M_B_Leftovers", new Color(0.5f, 0.3f, 0.12f), 0.2f), new Vector3(0.015f, 0.016f, 0f), 0.045f, 0.018f, 7, 0.03f);
                    k.Box(M.Steel, new Vector3(0.03f, 0.017f, -0.05f), new Vector3(0.16f, 0.004f, 0.014f));
                    break;
                case Small.Magazine: Flat(k, SignArt.Poster(design, false), 0.2f, 0.28f, 0.006f); break;
                case Small.Papers:
                    for (int i = 0; i < 3; i++)
                    {
                        k.Push(new Vector3(i * 0.012f, i * 0.002f, 0f), i * 9f);
                        k.Box(M.WhitePaint, Vector3.zero, new Vector3(0.21f, 0.0015f, 0.297f));
                        k.Pop();
                    }
                    break;
                default:
                    k.Box(M.DarkTrim, Vector3.zero, new Vector3(0.072f, 0.009f, 0.15f));
                    break;
            }
        }

        /// <summary>An empty can lying on its side, on a table or the ground.</summary>
        internal static void DroppedCan(BuildingKit k, Vector3 at, float yaw, int design)
        {
            Vector3 size = ProductSize(0);
            k.PushTurned(at + Vector3.up * size.x * 0.5f, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f));
            k.ProductCylinder(SignArt.Product(0, design), new Vector3(0f, -size.y * 0.5f, 0f), size.x * 0.5f, size.y, -1f, 10);
            k.PushTurned(new Vector3(0f, -size.y * 0.5f, 0f), Quaternion.Euler(180f, 0f, 0f)); // the base, seen when it lies down
            k.Soft(() => k.Cylinder(M.Steel, Vector3.zero, size.x * 0.47f, 0.002f, 10));
            k.Pop();
            k.Pop();
        }

        /// <summary>A printed sheet lying face up.</summary>
        static void Flat(BuildingKit k, Rect art, float w, float d, float thickness)
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(w, thickness, d));
            float y = thickness + 0.001f;
            k.QuadUv(SignArt.PaperMaterial, new Vector3(-w * 0.5f, y, -d * 0.5f), new Vector3(w * 0.5f, y, -d * 0.5f), new Vector3(w * 0.5f, y, d * 0.5f), new Vector3(-w * 0.5f, y, d * 0.5f), art);
        }

        // ── Posters ──────────────────────────────────────────────────────────────

        static int PosterLimit(RoomKind use) => use switch
        {
            RoomKind.Shop or RoomKind.Bar or RoomKind.Casino or RoomKind.Garage => 4,
            RoomKind.House or RoomKind.Hotel => 1,
            RoomKind.Hall or RoomKind.Barn => 0,
            _ => 2,
        };

        /// <summary>
        /// Posters on the solid wall between windows, some blood stained. The floor under each is kept clear, so no
        /// tall furniture hides it. Glass walls have no room for any.
        /// </summary>
        static void WallPosters(BuildingKit kit, Interior r, int floor, float y, Rect front, RoomKind use, List<Rect> blocked)
        {
            int limit = PosterLimit(use);
            if (limit == 0) return;
            var rng = new System.Random(50021 * ++s_Clutter);
            var spots = new List<(Vector3 at, float yaw, float pier)>();
            foreach (float z in r.SidePiers)
            {
                if (z > front.yMax - 0.7f) continue; // in a back room or on the partition line
                spots.Add((new Vector3(r.Room.xMin, 0f, z), -90f, r.SidePierWidth));
                spots.Add((new Vector3(r.Room.xMax, 0f, z), 90f, r.SidePierWidth));
            }
            foreach (float x in r.Piers)
            {
                spots.Add((new Vector3(x, 0f, r.Room.yMin), 180f, floor == 0 ? r.FrontPierWidth : r.PierWidth));
                if (front.yMax > r.Room.yMax - 0.01f) spots.Add((new Vector3(x, 0f, r.Room.yMax), 0f, r.PierWidth));
            }
            for (int i = spots.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }
            foreach ((Vector3 at, float yaw, float pier) in spots)
            {
                if (limit == 0) break;
                float w = Mathf.Min(0.62f, pier - 0.08f);
                if (w < 0.45f) continue;
                Vector3 into = Quaternion.Euler(0f, yaw, 0f) * Vector3.back, across = new Vector3(Mathf.Abs(into.z), 0f, Mathf.Abs(into.x));
                Vector3 c = at + into * 0.2f;
                var floorArea = new Rect(c.x - Half(across.x, w, 0.18f), c.z - Half(across.z, w, 0.18f), 2f * Half(across.x, w, 0.18f), 2f * Half(across.z, w, 0.18f));
                if (!Fits(r.Room, floorArea, blocked)) continue;
                blocked.Add(floorArea);
                limit--;
                int print = rng.Next(1 << 20);
                kit.Push(at + into * 0.012f + Vector3.up * (y + 1.62f), yaw);
                kit.Board(SignArt.PaperMaterial, Vector3.zero, w, w * 2f, SignArt.Poster(print, SignArt.Stained(print)));
                kit.Pop();
            }
        }

        static float Half(float along, float width, float depth) => along > 0.5f ? width * 0.5f : depth;
    }
}
