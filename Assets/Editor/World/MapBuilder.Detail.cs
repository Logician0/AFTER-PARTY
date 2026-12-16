using System.Collections.Generic;
using Game.UI;
using Game.World;
using UnityEngine;

namespace Game.EditorTools.World
{
    public static partial class MapBuilder
    {
        /// <summary>The close up map: streets, houses, painted lines, trees and names as sharp shapes (MapDetail).</summary>
        static byte[] Detail(WorldPlan plan)
        {
            var shapes = new List<MapShape>();
            var trees = new List<MapTree>();
            var labels = new List<MapLabel>();
            void Shape(MapSheet sheet, MapPaint paint, int level, Vector2 at, Vector2 size, float yaw) =>
                shapes.Add(new MapShape { Sheet = sheet, Paint = paint, Level = (byte)level, World = at, Size = size, Yaw = yaw });

            // Every piece of a way is a rectangle along z, a little longer than the piece so that bends close.
            void Way(List<Vector3> path, float half, MapSheet sheet, MapPaint paint, int level)
            {
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector2 a = Flat(path[i]), b = Flat(path[i + 1]), d = b - a;
                    if (d.sqrMagnitude < 0.01f) continue;
                    Shape(sheet, paint, level, (a + b) * 0.5f, new Vector2(half * 2f, d.magnitude + Mathf.Min(half * 0.5f, 2f)), Yaw(d));
                }
            }
            void Dashes(List<Vector3> path, float length, float every, float width, MapPaint paint)
            {
                float next = every * 0.5f, gone = 0f;
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector2 a = Flat(path[i]), d = Flat(path[i + 1]) - a;
                    for (float piece = d.magnitude; piece > 0.01f && next < gone + piece; next += every) Shape(MapSheet.Marking, paint, 1, a + d * ((next - gone) / piece), new Vector2(width, length), Yaw(d));
                    gone += d.magnitude;
                }
            }

            foreach (List<Vector3> street in plan.City.Streets)
            {
                Way(street, CityPlanner.k_StreetHalf + CityPlanner.k_Sidewalk, MapSheet.Ground, MapPaint.Sidewalk, 0);
                Way(street, CityPlanner.k_StreetHalf, MapSheet.Street, MapPaint.Street, 0);
                Dashes(street, 3f, 8f, 0.35f, MapPaint.Sidewalk);
            }
            foreach (List<Vector3> road in plan.Roads)
            {
                Way(road, RoadPlanner.k_HalfWidth + 0.9f, MapSheet.Ground, MapPaint.Casing, 0);
                Way(road, RoadPlanner.k_HalfWidth, MapSheet.Street, MapPaint.Highway, 0);
                Dashes(road, 2.5f, 7f, 0.25f, MapPaint.Line);
            }
            Way(plan.Trail, 1f, MapSheet.Street, MapPaint.Path, 0);
            foreach (List<Vector3> run in plan.Fence.Runs) Way(run, 0.35f, MapSheet.Marking, MapPaint.Casing, 1);
            for (int s = 0; s < plan.City.Streets.Count; s++) Street(plan, s, Shape, labels);

            foreach (CityLot lot in plan.City.Lots)
            {
                bool open = lot.Kind == LotKind.Park || lot.Kind == LotKind.Playground || lot.Kind == LotKind.Plaza || lot.Kind == LotKind.Parking;
                MapPaint paint = lot.Kind switch
                {
                    LotKind.Park => MapPaint.Green, LotKind.Playground => MapPaint.Playground, LotKind.Plaza or LotKind.Parking => MapPaint.Yard,
                    LotKind.Shophouse => MapPaint.Shop, LotKind.Restaurant => MapPaint.Food, LotKind.Hotel or LotKind.Inn => MapPaint.Hotel,
                    LotKind.Office or LotKind.Tower => MapPaint.Office, LotKind.Warehouse or LotKind.Workshop => MapPaint.Work, _ => MapPaint.Home,
                };
                House(Flat(lot.Position), lot.Yaw, lot.Size, paint, open);
                Vector2 front = Flat(Quaternion.Euler(0f, lot.Yaw, 0f) * Vector3.back);
                if (!open) Shape(MapSheet.Ground, MapPaint.Yard, 0, Flat(lot.Position) + front * (lot.Size.y * 0.5f + 2.3f), new Vector2(lot.Size.x, 4.6f), lot.Yaw);
                string sign = Title(LocationBuilder.Trade(lot.Kind, lot.Variant));
                if (sign != null && (paint == MapPaint.Office || paint == MapPaint.Home || lot.Kind == LotKind.Warehouse)) labels.Add(new MapLabel { Text = sign, World = Flat(lot.Position) });
            }
            foreach (PlacedEntry place in plan.Places)
            {
                Archetype type = place.Entry.Type;
                if (place.Parent >= 0 || type == Archetype.Interior || type == Archetype.Natural || type == Archetype.Route) continue;
                bool open = type == Archetype.Yard || type == Archetype.Pool || type == Archetype.Helipad || type == Archetype.Waterfront;
                MapPaint paint = type switch
                {
                    Archetype.Pool => MapPaint.Water, Archetype.Yard or Archetype.Helipad or Archetype.Waterfront => MapPaint.Yard, Archetype.Villa => MapPaint.Home,
                    Archetype.Shop or Archetype.Kiosk => MapPaint.Shop, Archetype.Industrial => MapPaint.Work, _ => MapPaint.Public,
                };
                House(Flat(place.Position), place.Yaw, place.Footprint, paint, open);
                if (place.Entry.District != "Grand Mansion") labels.Add(new MapLabel { Text = place.Entry.Name, World = Flat(place.Position) });
            }
            void House(Vector2 at, float yaw, Vector2 size, MapPaint paint, bool open)
            {
                if (!open) Shape(MapSheet.Building, MapPaint.Casing, 0, at, size + Vector2.one * 0.9f, yaw);
                Shape(open ? MapSheet.Ground : MapSheet.Building, paint, 0, at, size, yaw);
                if (open) return;
                // Close up: the lighter roof inside its edge, plant on the roof, and the door towards the street.
                Shape(MapSheet.Roof, MapPaint.Roof, 1, at, size - Vector2.one * Mathf.Min(2.4f, Mathf.Min(size.x, size.y) * 0.3f), yaw);
                Vector2 right = Flat(Quaternion.Euler(0f, yaw, 0f) * Vector3.right), back = Flat(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                Shape(MapSheet.Roof, MapPaint.Door, 2, at - back * (size.y * 0.5f), new Vector2(Mathf.Min(2f, size.x * 0.3f), 0.9f), yaw);
                if (Mathf.Min(size.x, size.y) < 9f) return;
                Shape(MapSheet.Roof, MapPaint.Roof, 2, at + right * (size.x * 0.22f) + back * (size.y * 0.2f), new Vector2(2.6f, 2f), yaw);
                Shape(MapSheet.Roof, MapPaint.Roof, 2, at + right * (size.x * 0.22f - 3.2f) + back * (size.y * 0.2f), new Vector2(1.6f, 1.6f), yaw);
            }
            Base(Shape);

            for (int x = 0; x < WorldGrid.k_SizeX / WorldGrid.k_TileSize; x++)
            for (int y = 0; y < WorldGrid.k_SizeZ / WorldGrid.k_TileSize; y++)
                foreach (ScatterInstance s in ScatterPlanner.ForTile(plan, new Vector2Int(x, y)))
                {
                    float radius = s.Kind switch
                    {
                        ScatterKind.Palm => 2.6f, ScatterKind.CanopyTree => 5.2f, ScatterKind.SmallTree => 3.2f, ScatterKind.MangroveTree => 3.4f, ScatterKind.Fir => 2.6f, ScatterKind.YoungFir => 1.4f, _ => 0f,
                    };
                    if (radius > 0f) trees.Add(new MapTree { World = Flat(s.Position), Radius = radius * s.Scale, Shade = (byte)(s.Kind == ScatterKind.Palm ? 150 + s.Variant % 90 : s.Variant % 150) });
                }
            trees.Sort((p, q) => p.World.y.CompareTo(q.World.y));
            Debug.Log($"[MapBuilder] close up map: {shapes.Count} shapes, {trees.Count} trees, {labels.Count} names");
            return MapDetail.Write(new Vector2(k_W, k_H), shapes, trees, labels);
        }

        static float Yaw(Vector2 direction) => Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;

        /// <summary>The crossings at both ends of a street, where the world builder paints them, and the name on its signs.</summary>
        static void Street(WorldPlan plan, int index, System.Action<MapSheet, MapPaint, int, Vector2, Vector2, float> shape, List<MapLabel> labels)
        {
            List<Vector3> path = plan.City.Streets[index];
            if (path.Count < 4) return;
            const float inner = CityPlanner.k_StreetHalf, outer = inner + CityPlanner.k_Sidewalk;
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 1 : path.Count - 2, next = end == 0 ? i + 1 : i - 1;
                Vector3 d = path[i + 1] - path[i - 1];
                d.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                if (CityPlanner.FromOtherStreet(plan, index, path[i] + side * outer) < inner + 1f || CityPlanner.FromOtherStreet(plan, index, path[i] - side * outer) < inner + 1f) continue;
                Vector2 along = (Flat(path[next]) - Flat(path[i])).normalized, middle = Flat(path[i]) + along * 3f;
                for (float t = -inner + 0.6f; t < inner - 0.3f; t += 1.1f) shape(MapSheet.Marking, MapPaint.Line, 1, middle + Flat(side) * t, new Vector2(0.56f, 3.2f), Yaw(along));
            }
            string name = Title(SignArt.Streets[index % SignArt.Streets.Length]);
            float length = Geometry.Length(path), gone = 0f, at = Mathf.Min(length * 0.5f, 90f);
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = Flat(path[i]), d = Flat(path[i + 1]) - a;
                if (at < gone + d.magnitude)
                {
                    labels.Add(new MapLabel { Text = name, World = a + d * ((at - gone) / d.magnitude), Yaw = Yaw(d), Street = true });
                    at += 180f;
                }
                gone += d.magnitude;
            }
        }

        /// <summary>The player's mansion from above: every floor, roof and terrace that stands at the site.</summary>
        static void Base(System.Action<MapSheet, MapPaint, int, Vector2, Vector2, float> shape)
        {
            GameObject site = GameObject.Find("Mansion Site");
            if (site == null) return;
            var roofs = new List<Bounds>();
            foreach (Renderer r in site.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.x * r.bounds.size.z > 14f && Mathf.Min(r.bounds.size.x, r.bounds.size.z) > 2.5f && r.bounds.size.x < 80f && r.bounds.size.z < 80f) roofs.Add(r.bounds);
            foreach (Bounds b in roofs) shape(MapSheet.Building, MapPaint.Casing, 0, Flat(b.center), Flat(b.size) + Vector2.one * 0.9f, 0f);
            foreach (Bounds b in roofs) shape(MapSheet.Building, MapPaint.Base, 0, Flat(b.center), Flat(b.size), 0f);
            Debug.Log($"[MapBuilder] base drawn from {roofs.Count} pieces");
        }
    }
}
