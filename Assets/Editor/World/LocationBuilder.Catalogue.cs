using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>Every place of the Owner's list as a district blockout (D-145, CataloguePlanner).</summary>
    public static partial class LocationBuilder
    {
        /// <summary>Reads docs/ISLAND_LOCATIONS.md and builds all its places. Returns the number of meshes saved.</summary>
        public static int BuildCatalogue(WorldPlan plan)
        {
            string path = Path.Combine(Application.dataPath, "..", LocationCatalogue.k_Path);
            if (!File.Exists(path)) { Debug.LogWarning("[LocationBuilder] no location list at " + path); return 0; }
            List<CatalogueEntry> entries = LocationCatalogue.Parse(File.ReadAllText(path));
            List<PlacedEntry> placed = CataloguePlanner.Place(plan, entries);
            s_Plan = plan;
            var root = new GameObject("Island Places").transform;
            var objects = new GameObject[placed.Count];
            var counts = new Dictionary<string, int>();
            int meshes = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                PlacedEntry p = placed[i];
                if (p.Entry.Type == Archetype.Interior) continue;
                string group = "Places" + p.Entry.District.Replace("&", "and").Replace(" ", "");
                s_Location = new Location { Name = group, Position = p.Position, Size = p.Footprint };
                counts.TryGetValue(group, out s_Count);
                s_Root = new GameObject($"{p.Entry.Id} {p.Entry.Name}").transform;
                s_Root.SetParent(root, false);
                s_Root.SetPositionAndRotation(p.Position, Quaternion.Euler(0f, p.Yaw, 0f));
                s_Random = new System.Random(WorldBuilder.StableHash(p.Entry.Id) ^ WorldBuilder.k_Seed);
                int before = s_Count;
                Place(p);
                meshes += s_Count - before;
                counts[group] = s_Count;
                Mark(s_Root.gameObject, p.Entry);
                objects[i] = s_Root.gameObject;
            }
            for (int i = 0; i < placed.Count; i++)
            {
                PlacedEntry p = placed[i];
                if (p.Entry.Type != Archetype.Interior || p.Parent < 0 || objects[p.Parent] == null) continue;
                var room = new GameObject($"{p.Entry.Id} {p.Entry.Name}");
                room.transform.SetParent(objects[p.Parent].transform, false);
                Mark(room, p.Entry);
                objects[i] = room;
            }
            int missing = 0;
            for (int i = 0; i < placed.Count; i++) if (objects[i] == null) missing++;
            Debug.Log($"[LocationBuilder] {entries.Count} listed places, {placed.Count - missing} built ({meshes} meshes), {entries.Count - placed.Count + missing} without ground");
            return meshes;
        }

        static void Mark(GameObject go, CatalogueEntry e)
        {
            var marker = go.AddComponent<PlaceMarker>();
            marker.Id = e.Id;
            marker.PlaceName = e.Name;
            marker.District = e.District;
            marker.Type = e.Type;
        }

        static void Place(PlacedEntry p)
        {
            float w = p.Footprint.x, d = p.Footprint.y;
            if (p.Drop > 0.15f && p.Entry.Type != Archetype.Waterfront && p.Entry.Type != Archetype.Natural && p.Entry.Type != Archetype.Route)
            {
                var plinth = new BuildingKit();
                plinth.Box(M.Concrete, new Vector3(0f, -p.Drop - 0.6f, 0f), new Vector3(w + 1.2f, p.Drop + 0.6f, d + 1.2f));
                Save(plinth, "Plinth", Vector3.zero);
            }
            switch (p.Entry.Type)
            {
                case Archetype.Villa:
                    Building("Villa", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, Pastel()), 2, 3.3f, 3.4f, 2.2f, 2.2f, 0.4f, M.DarkTrim, ribbon: s_Random.Next(2) == 0),
                        Pick(BuildingKit.Roof.Flat, BuildingKit.Roof.Hip), M.ClayTiles, 0.4f);
                    break;
                case Archetype.Shop:
                    Building("Shop", Vector3.zero, 0f, w, d, F(Pastel(), s_Random.Next(1, 3), 4f, 3.6f, 1.6f, 1.8f, shopfront: true), BuildingKit.Roof.Flat, M.RoofFlat);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 1.4f), 0f, w * 0.8f, 2.4f, 3f, M.Awning, M.Steel);
                    break;
                case Archetype.Hall:
                    Building("Hall", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, M.Concrete), 2, 5f, 5f, 3.2f, 2.8f, 1.1f, M.DarkTrim, ribbon: true, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2.5f), 0f, 12f, 4.5f, 4.5f, M.WhitePaint, M.Steel);
                    break;
                case Archetype.Tower:
                    Building("Tower", Vector3.zero, 0f, w, d, F(Pick(M.Concrete, M.Stucco), s_Random.Next(5, 9), 3.3f, 3.2f, 2.4f, 2.2f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    break;
                case Archetype.Industrial:
                    Building("Shed", Vector3.zero, 0f, w, d, F(Pick(M.Corrugated, M.RustyIron), 1, 8f, 6f, 3.5f, 1.2f, 5.5f, M.DarkTrim),
                        BuildingKit.Roof.Gable, M.Corrugated, 0.2f);
                    break;
                case Archetype.Hut:
                    Building("Hut", Vector3.zero, 0f, w, d, F(Pick(M.WhitePlanks, M.Stucco, M.RedPlanks), 1, 3f, 2.5f, 1f, 1f), BuildingKit.Roof.Gable, M.ClayTiles, 0.5f);
                    break;
                case Archetype.Kiosk:
                {
                    var kit = new BuildingKit();
                    kit.Box(Pick(M.WhitePaint, M.Deck), new Vector3(0f, 0f, 0f), new Vector3(w - 0.6f, 1.1f, d - 0.6f));
                    Save(kit, "Counter", Vector3.zero);
                    Canopy(Vector3.zero, 0f, w, d, 2.6f, Pick(M.Awning, M.WhiteCanvas), M.Steel);
                    break;
                }
                case Archetype.Pavilion:
                {
                    var kit = new BuildingKit();
                    kit.Box(M.Deck, new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.3f, d));
                    Save(kit, "Deck", Vector3.zero);
                    Canopy(Vector3.zero, 0f, w, d, 3.2f, Pick(M.Deck, M.WhiteCanvas, M.ClayTiles), M.Deck);
                    break;
                }
                case Archetype.Yard:
                {
                    var kit = new BuildingKit();
                    kit.Box(Pick(M.Concrete, M.DarkConcrete), new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.22f, d));
                    for (float x = -w * 0.5f + 5f; x < w * 0.5f; x += 10f)
                        kit.Box(M.WhitePaint, new Vector3(x, 0.12f, 0f), new Vector3(0.15f, 0.01f, d * 0.6f));
                    foreach (float x in new[] { -w * 0.5f + 0.5f, w * 0.5f - 0.5f })
                        kit.Cylinder(M.Steel, new Vector3(x, 0f, d * 0.5f - 0.5f), 0.08f, 5f, 6);
                    Save(kit, "Yard", Vector3.zero, 0f, collider: false);
                    break;
                }
                case Archetype.Pool:
                {
                    var kit = new BuildingKit();
                    kit.Box(M.Deck, new Vector3(0f, -0.2f, 0f), new Vector3(w, 0.3f, d));
                    kit.Box(M.PoolWater, new Vector3(0f, -0.2f, 0f), new Vector3(w - 5f, 0.32f, d - 4f));
                    Save(kit, "Pool", Vector3.zero, 0f, collider: false);
                    break;
                }
                case Archetype.Waterfront:
                {
                    var kit = new BuildingKit();
                    float deck = 1.2f;
                    kit.Box(M.Deck, new Vector3(0f, deck - 0.25f, d * 0.5f), new Vector3(w, 0.25f, d));
                    for (float z = 2f; z <= d; z += 4f)
                        foreach (float x in new[] { -w * 0.5f + 0.2f, w * 0.5f - 0.2f })
                            kit.Cylinder(M.Deck, new Vector3(x, -6f, z), 0.15f, deck + 6f, 6);
                    Save(kit, "Pier", Vector3.zero);
                    break;
                }
                case Archetype.Helipad:
                {
                    var kit = new BuildingKit();
                    kit.Box(M.Concrete, new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.2f, d));
                    kit.Helipad(new Vector3(0f, 0.11f, 0f), 11f);
                    Save(kit, "Helipad", Vector3.zero);
                    break;
                }
                default: // Natural features and routes: a wayfinding post
                {
                    var kit = new BuildingKit();
                    kit.Box(M.Deck, Vector3.zero, new Vector3(0.18f, 2.2f, 0.18f));
                    kit.Box(Pick(M.WhitePaint, M.YellowPaint), new Vector3(0f, 1.5f, -0.12f), new Vector3(1.2f, 0.5f, 0.06f));
                    Save(kit, "Waymark", Vector3.zero, 0f, collider: false);
                    break;
                }
            }
        }
    }
}
