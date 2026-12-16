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
        /// <summary>Reads docs/ISLAND_LOCATIONS.md and stores where each place stands in the plan.</summary>
        public static void PlanCatalogue(WorldPlan plan)
        {
            string path = Path.Combine(Application.dataPath, "..", LocationCatalogue.k_Path);
            if (!File.Exists(path)) { Debug.LogWarning("[LocationBuilder] no location list at " + path); return; }
            plan.SetPlaces(CataloguePlanner.Place(plan, LocationCatalogue.Parse(File.ReadAllText(path))));
        }

        /// <summary>Builds all places of the plan (PlanCatalogue first). Returns the number of meshes saved.</summary>
        public static int BuildCatalogue(WorldPlan plan)
        {
            if (plan.Places.Count == 0) PlanCatalogue(plan);
            List<PlacedEntry> placed = plan.Places;
            int listed = placed.Count;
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
                s_SignText = p.Entry.Name.ToUpperInvariant();
                Furniture.ShopStyle = StyleFor(p.Entry.Name);
                Furniture.KeepClear = p.Entry.Id == IslandStory.k_CasinoId ? IslandStory.k_VipLounge : (Rect?)null;
                Place(p);
                s_SignText = null;
                Furniture.KeepClear = null;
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
            Debug.Log($"[LocationBuilder] {listed} listed places, {placed.Count - missing} built ({meshes} meshes), {missing} without a building");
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
            if (p.Entry.Type != Archetype.Waterfront && p.Entry.Type != Archetype.Natural && p.Entry.Type != Archetype.Route)
            {
                float drop = p.Drop; // levelled neighbours may have lowered the ground since it was planned
                foreach (float x in new[] { -0.5f, 0.5f }) foreach (float z in new[] { -0.5f, 0.5f }) drop = Mathf.Max(drop, -GroundAt(new Vector3(x * w, 0f, z * d)));
                if (drop > 0.15f)
                {
                    var plinth = new BuildingKit();
                    plinth.Box(M.Concrete, new Vector3(0f, -drop - 0.6f, 0f), new Vector3(w + 1.2f, drop + 0.6f, d + 1.2f));
                    Save(plinth, "Plinth", Vector3.zero);
                    FrontSteps(new Vector3(0f, 0f, -d * 0.5f - 0.6f), 0f, Mathf.Min(w + 1.2f, 10f));
                }
            }
            switch (p.Entry.Type)
            {
                case Archetype.Villa:
                {
                    int floors = 2;
                    d = 12f; // the footprint also holds the pool terrace behind
                    Building("Villa", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, M.Plaster("Villa", new Color(0.93f, 0.92f, 0.88f)), Pastel()), floors, 3.3f, 3.4f, 2.4f, 2.3f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: KindFor(p.Entry, RoomKind.House));
                    Balconies(w, d, floors, 3.3f);
                    Rooftop(w, d, floors * 3.3f, solar: true);
                    var pool = new BuildingKit();
                    pool.Box(M.Deck, new Vector3(0f, -0.2f, 0f), new Vector3(w, 0.3f, 7f));
                    pool.Box(M.PoolWater, new Vector3(0f, -0.2f, 0.4f), new Vector3(w - 4f, 0.32f, 4f));
                    Save(pool, "PoolTerrace", new Vector3(0f, 0f, d * 0.5f + 3.8f), 0f, collider: false);
                    Canopy(new Vector3(-w * 0.5f + 3f, 0f, d * 0.5f + 3.8f), 0f, 5f, 5f, 2.8f, M.Deck, M.Deck);
                    Landscape(w, d, 4);
                    break;
                }
                case Archetype.Shop:
                {
                    int floors = s_Random.Next(1, 3);
                    Building("Shop", Vector3.zero, 0f, w, d, F(Pastel(), floors, 4f, 3.6f, 1.6f, 1.8f, 0.9f, M.DarkTrim, shopfront: true), BuildingKit.Roof.Flat, M.RoofFlat, kind: KindFor(p.Entry, RoomKind.Shop));
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 1.4f), 0f, w * 0.8f, 2.4f, 3f, M.Awning, M.Steel);
                    Sign(new Vector3(0f, 3.4f, -d * 0.5f - 0.15f), w * 0.6f);
                    Rooftop(w, d, floors * 4f, solar: false);
                    Landscape(w, d, 2);
                    break;
                }
                case Archetype.Hall:
                {
                    d = 24f; // the footprint also holds the entrance canopy and lamps in front
                    GameObject hall = Building("Hall", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, M.Concrete), 2, 5f, 5f, 3.2f, 2.8f, 1.1f, M.DarkTrim, ribbon: true, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: KindFor(p.Entry, RoomKind.Bar));
                    var front = new BuildingKit();
                    // Glass atrium wall, open 5 m wide and 3 m high in front of the door.
                    float door = hall.TryGetComponent(out BuildingEntrance entrance) ? entrance.Door.x : 0f;
                    foreach ((float x0, float x1) in new[] { (-7f, door - 2.5f), (door + 2.5f, 7f) })
                        if (x1 - x0 > 0.2f) front.Box(M.Glass, new Vector3((x0 + x1) * 0.5f, 0f, -d * 0.5f - 0.3f), new Vector3(x1 - x0, 9.6f, 0.12f));
                    front.Box(M.Glass, new Vector3(door, 3f, -d * 0.5f - 0.3f), new Vector3(5f, 6.6f, 0.12f), bottom: true);
                    front.Box(M.WhitePaint, new Vector3(0f, 9.6f, -d * 0.5f - 4f), new Vector3(18f, 0.5f, 8f), bottom: true); // cantilever canopy
                    foreach (float x in new[] { -7.5f, 7.5f }) front.Box(M.Steel, new Vector3(x, 0f, -d * 0.5f - 7.5f), new Vector3(0.4f, 9.6f, 0.4f));
                    Save(front, "Entrance", Vector3.zero);
                    Sign(new Vector3(0f, 10.4f, -d * 0.5f - 8.1f), 12f);
                    Rooftop(w, d, 10f, solar: true);
                    Landscape(w, d, 6);
                    Lamps(w, d);
                    break;
                }
                case Archetype.Tower:
                {
                    int floors = s_Random.Next(5, 9);
                    Building("Tower", Vector3.zero, 0f, w, d, F(Pick(M.Concrete, M.Stucco), floors, 3.3f, 3.2f, 2.4f, 2.2f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: KindFor(p.Entry, RoomKind.Hotel));
                    Balconies(w, d, floors, 3.3f);
                    var crown = new BuildingKit();
                    crown.Box(M.DarkTrim, new Vector3(0f, floors * 3.3f, 0f), new Vector3(w + 0.6f, 0.6f, d + 0.6f));
                    crown.Box(M.Glass, new Vector3(0f, floors * 3.3f + 0.6f, 0f), new Vector3(w * 0.6f, 3f, d * 0.6f));
                    Save(crown, "Crown", Vector3.zero);
                    Sign(new Vector3(0f, 3.6f, -d * 0.5f - 0.2f), w * 0.5f);
                    Landscape(w, d, 4);
                    Lamps(w, d);
                    break;
                }
                case Archetype.Industrial:
                    Building("Shed", Vector3.zero, 0f, w, d, F(Pick(M.Corrugated, M.RustyIron), 1, 8f, 6f, 3.5f, 1.2f, 5.5f, M.DarkTrim),
                        BuildingKit.Roof.Gable, M.Corrugated, 0.2f, kind: KindFor(p.Entry, RoomKind.Storage));
                    var yard = new BuildingKit();
                    yard.Prop("shipping_container", new Vector3(w * 0.5f + 3f, 0f, -d * 0.25f));
                    yard.Prop("pallet_stack", new Vector3(w * 0.5f + 2.6f, 0f, d * 0.08f));
                    yard.Prop("site_reel", new Vector3(w * 0.5f + 3.2f, 0f, d * 0.2f));
                    yard.Box(M.YellowPaint, new Vector3(0f, 0.02f, -d * 0.5f - 4f), new Vector3(w * 0.8f, 0.02f, 0.2f));
                    Save(yard, "ServiceYard", Vector3.zero);
                    Sign(new Vector3(0f, 6.4f, -d * 0.5f - 0.15f), w * 0.45f);
                    Lamps(w, d);
                    break;
                case Archetype.Hut:
                    Building("Hut", Vector3.zero, 0f, w, d, F(Pick(M.WhitePlanks, M.Stucco, M.RedPlanks), 1, 3f, 2.5f, 1f, 1f), BuildingKit.Roof.Gable, M.ClayTiles, 0.5f, kind: RoomKind.House);
                    Landscape(w, d, 1);
                    break;
                case Archetype.Kiosk:
                {
                    var kit = new BuildingKit();
                    kit.Prop(Pick("food_cart", "street_stall"), Vector3.zero);
                    kit.Prop("standing_chalkboard_01", new Vector3(w * 0.5f + 0.4f, 0f, -d * 0.5f), -15f);
                    Save(kit, "Stall", Vector3.zero);
                    break;
                }
                case Archetype.Pavilion:
                {
                    var kit = new BuildingKit();
                    kit.Box(M.Deck, new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.3f, d));
                    if (s_Random.Next(3) > 0) kit.Prop("gazebo_round", new Vector3(0f, 0.2f, 0f), 22.5f);
                    else foreach (float x in new[] { -1.9f, 1.9f }) kit.Prop("gazebo_picnic", new Vector3(x, 0.2f, 0f));
                    Save(kit, "Deck", Vector3.zero);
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
                    foreach (float x in new[] { -w * 0.3f, w * 0.3f })
                    {
                        kit.Prop("sunchair", new Vector3(x, 0.1f, -d * 0.5f + 0.9f), 180f);
                        kit.Prop("patio_parasol", new Vector3(x + 1.4f, 0.1f, -d * 0.5f + 0.9f));
                    }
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
                    float ground = GroundAt(Vector3.zero);
                    kit.Push(new Vector3(0f, ground, 0f));
                    kit.Box(M.Deck, new Vector3(0f, -0.6f, 0f), new Vector3(0.18f, 2.8f, 0.18f));
                    kit.Box(Pick(M.WhitePaint, M.YellowPaint), new Vector3(0f, 1.5f, -0.12f), new Vector3(1.2f, 0.5f, 0.06f));
                    kit.Pop();
                    Save(kit, "Waymark", Vector3.zero, 0f, collider: false);
                    break;
                }
            }
        }

        /// <summary>Furnishing kind for a place from its name (cafés furnish as bars, clinics as wards and so on).</summary>
        static RoomKind KindFor(CatalogueEntry e, RoomKind fallback)
        {
            string n = e.Name.ToLowerInvariant();
            bool Has(params string[] words) { foreach (string w in words) if (n.Contains(w)) return true; return false; }
            if (Has("clinic", "medical", "pharmacy", "first aid", "hospital", "veterinary")) return RoomKind.Ward;
            if (Has("casino")) return RoomKind.Casino;
            if (Has("club", "bar", "lounge", "restaurant", "café", "cafe", "coffee", "bistro", "grill", "canteen", "cinema", "arcade", "pizza", "tea")) return RoomKind.Bar;
            if (Has("hotel", "lodge", "accommodation", "quarters", "suite", "residence", "guest", "dormitor")) return RoomKind.Hotel;
            if (Has("office", "administration", "security", "control", "reception", "headquarters", "station", "centre", "center")) return RoomKind.Office;
            if (Has("shop", "store", "market", "boutique", "mall", "supermarket", "pro shop")) return RoomKind.Shop;
            if (Has("garage", "maintenance", "repair", "hangar")) return RoomKind.Garage;
            if (Has("warehouse", "depot", "storage", "workshop")) return RoomKind.Storage;
            return fallback;
        }

        /// <summary>Glass railed balconies along the front of every upper floor.</summary>
        static void Balconies(float w, float d, int floors, float floorHeight)
        {
            var kit = new BuildingKit();
            for (int f = 1; f < floors; f++)
            {
                float y = f * floorHeight;
                kit.Box(M.Concrete, new Vector3(0f, y - 0.2f, -d * 0.5f - 0.9f), new Vector3(w * 0.8f, 0.2f, 1.8f), bottom: true);
                kit.Box(M.Glass, new Vector3(0f, y, -d * 0.5f - 1.75f), new Vector3(w * 0.8f, 1.05f, 0.05f));
                kit.Box(M.Steel, new Vector3(0f, y + 1.05f, -d * 0.5f - 1.75f), new Vector3(w * 0.8f, 0.06f, 0.08f));
            }
            if (floors > 1) Save(kit, "Balconies", Vector3.zero);
        }

        /// <summary>Roof parapet, air conditioning units and optional solar panels.</summary>
        static void Rooftop(float w, float d, float top, bool solar)
        {
            var kit = new BuildingKit();
            kit.Parapet(w, d, top, M.DarkTrim, 0.6f, 0.2f);
            for (int i = 0; i < 2; i++) kit.Prop("exterior_aircon_unit", new Vector3(-w * 0.25f + i * 1.6f, top, d * 0.25f), i * 12f);
            kit.Prop("airduct_long", new Vector3(-w * 0.25f + 0.8f, top, d * 0.25f + 1.4f), 90f);
            if (solar)
                for (int i = 0; i < 3; i++)
                {
                    kit.Push(new Vector3(w * 0.15f, top + 0.3f, -d * 0.2f + i * 1.9f));
                    kit.Box(M.DarkTrim, Vector3.zero, new Vector3(w * 0.35f, 0.06f, 1.6f));
                    kit.Pop();
                }
            Save(kit, "Roof", Vector3.zero, 0f, collider: false);
        }

        /// <summary>Name lettered on the next signs (the place's own name, or the city building's trade).</summary>
        static string s_SignText;

        /// <summary>Lit sign board over a front (at is its bottom centre), lettered with the text or s_SignText (D-147).</summary>
        static void Sign(Vector3 at, float width, string text = null)
        {
            text ??= s_SignText;
            var kit = new BuildingKit();
            float h = Mathf.Clamp(width / 8f, 0.45f, 2f), bw = Mathf.Min(h * 8f, width * 1.3f);
            kit.Box(M.DarkTrim, at, new Vector3(bw + 0.2f, h + 0.2f, 0.15f));
            foreach (float x in new[] { -0.35f, 0.35f }) kit.Box(M.DarkTrim, at + new Vector3(x * bw, (h + 0.2f) * 0.5f, 0.4f), new Vector3(0.08f, 0.08f, 0.8f), bottom: true); // arms to the wall behind
            Vector3 face = at + new Vector3(0f, (h + 0.2f) * 0.5f, -0.08f);
            if (text != null && SignArt.HasBoard(text)) kit.Board(SignArt.SignMaterial, face, bw, h, SignArt.Board(text));
            else kit.Box(Pick(M.WhitePaint, M.YellowPaint, M.RedPaint), face - new Vector3(0f, h * 0.4f, 0.01f), new Vector3(bw * 0.9f, h * 0.8f, 0.03f));
            Save(kit, "Sign", Vector3.zero, 0f, collider: false);
        }

        /// <summary>
        /// A flight of steps from a floor edge down to wherever the ground is, following the terrain (D-149). The foot
        /// is the middle of the edge at floor height; the flight runs towards local -z after the yaw.
        /// </summary>
        static void FrontSteps(Vector3 foot, float yaw, float width)
        {
            const float rise = 0.17f, going = 0.3f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float Ground(float t, float across) => GroundAt(foot + q * new Vector3(across * width, 0f, -t)) - foot.y;
            var kit = new BuildingKit();
            kit.Push(foot, yaw);
            float top = 0f;
            bool any = false;
            for (int i = 0; i < 60; i++)
            {
                float t = (i + 0.5f) * going, ground = Ground(t, 0f);
                Vector3 at = s_Root.TransformPoint(foot + q * new Vector3(0f, 0f, -t));
                if (s_Plan.InPlace(at.x, at.z, 0.2f) || s_Plan.RoadMask.Sample(at.x, at.z) > 0.6f) break; // never into a road or across a neighbour's front
                top = Mathf.Max(ground, top - rise); // down the flight, or along the ground where that is gentler
                if (top <= ground + 0.04f)
                {
                    if (i > 22) break; // past the bank
                    continue;
                }
                float low = Mathf.Min(ground, Mathf.Min(Ground(t, -0.5f), Ground(t, 0.5f))) - 0.6f;
                kit.Box(M.Concrete, new Vector3(0f, low, -t), new Vector3(width, top - low, going));
                any = true;
            }
            kit.Pop();
            if (!any) return;
            Save(kit, "Steps", Vector3.zero);
        }

        /// <summary>The shop fit for a place or sign name: fashion, electronics, pharmacy or groceries.</summary>
        static SignArt.Style StyleFor(string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            if (n.Contains("PHARM") || n.Contains("CHEMIST") || n.Contains("CLINIC") || n.Contains("DRUG") || n.Contains("HEALTH")) return SignArt.Style.Pharmacy;
            if (n.Contains("FASHION") || n.Contains("BOUTIQUE") || n.Contains("CLOTH") || n.Contains("WEAR") || n.Contains("SHOE") || n.Contains("DENIM")) return SignArt.Style.Fashion;
            if (n.Contains("ELECTRON") || n.Contains("PHONE") || n.Contains("TECH") || n.Contains("GADGET") || n.Contains("COMPUTER")) return SignArt.Style.Electronics;
            return SignArt.Style.Grocery;
        }

        /// <summary>Palms and planters round a building, leaving the front door clear.</summary>
        static void Landscape(float w, float d, int palms)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < palms; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                points.Add(new Vector3(side * (w * 0.5f + Range(2.5f, 4.5f)), 0f, Range(-d * 0.5f, d * 0.5f)));
            }
            Palms(points.ToArray());
            var kit = new BuildingKit();
            foreach (float x in new[] { -w * 0.35f, w * 0.35f })
            {
                kit.Box(M.Concrete, new Vector3(x, 0f, -d * 0.5f - 0.9f), new Vector3(w * 0.22f, 0.3f, 0.9f));
                Hedge(kit, new Vector3(x, 0.26f, -d * 0.5f - 0.9f), w * 0.2f);
            }
            Save(kit, "Planters", Vector3.zero, 0f, collider: false);
        }

        /// <summary>Street lamps with a warm head along the front.</summary>
        static void Lamps(float w, float d)
        {
            var kit = new BuildingKit();
            foreach (float x in new[] { -w * 0.5f, w * 0.5f }) Lamp(kit, new Vector3(x, 0f, -d * 0.5f - 6f));
            Save(kit, "Lamps", Vector3.zero, 0f, collider: false);
        }
    }
}
