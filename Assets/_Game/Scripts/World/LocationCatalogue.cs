using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Game.World
{
    /// <summary>Size class of a catalogue place (Owner list, docs/ISLAND_LOCATIONS.md).</summary>
    public enum PlaceSize { Large, Medium, Small, Interior }

    /// <summary>What gets built for a place (D-142). Chosen from the place name by PlaceTypes.Classify.</summary>
    public enum Archetype
    {
        Natural,    // terrain feature: found on the island, marked, no building
        Route,      // roads, paths, bridges, tunnels: realised by the street and highway network
        Interior,   // a room inside its district's buildings
        Villa,      // modern house
        Shop,       // shop, café, restaurant, office: modern block on a street
        Kiosk,      // stand, stall, booth, cabinet
        Pavilion,   // open roofed structure: gazebo, pergola, deck, shelter, lookout
        Hut,        // small closed building: shed, hut, cabin, gatehouse, toilets
        Tower,      // tall building: hotel tower, control tower, watchtower, water tower
        Hall,       // large public building: casino, mall, club, terminal, clinic, station
        Industrial, // warehouse, hangar, workshop, depot, plant
        Yard,       // open ground: parking, plaza, sports court, park, range, track
        Pool,       // swimming pool
        Waterfront, // pier, dock, slipway, pontoon, breakwater
        Helipad,
    }

    /// <summary>One place from the Owner's list.</summary>
    public struct CatalogueEntry
    {
        public string Id;        // ENV_xxx or SITE_xxx, stable (D-137)
        public string Name;
        public string Role;
        public string District;  // district name without the area, e.g. "Yacht Marina"
        public PlaceSize Size;
        public Archetype Type;
    }

    /// <summary>
    /// Reads the Owner's island location list (markdown tables under "## District — area" and "### Size" headings) into
    /// entries. Pure and deterministic, so the world builder and tests read the same list.
    /// </summary>
    public static class LocationCatalogue
    {
        public const string k_Path = "docs/ISLAND_LOCATIONS.md";

        static readonly Regex s_District = new Regex(@"^## (.+?) — [\d.]+ km²");
        static readonly Regex s_Row = new Regex(@"^\|\s*((?:ENV|SITE)_\d+)\s*\|\s*([^|]+?)\s*\|\s*([^|]*?)\s*\|");

        /// <summary>Parses the list text. Sections after the district tables (map-wide details, optional concepts) are skipped.</summary>
        public static List<CatalogueEntry> Parse(string markdown)
        {
            var entries = new List<CatalogueEntry>();
            string district = null;
            PlaceSize size = PlaceSize.Small;
            foreach (string raw in markdown.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("## "))
                {
                    Match d = s_District.Match(line);
                    district = d.Success ? d.Groups[1].Value.Trim() : null;
                    continue;
                }
                if (district == null) continue;
                if (line.StartsWith("### "))
                {
                    size = line.Contains("Large") ? PlaceSize.Large : line.Contains("Medium") ? PlaceSize.Medium
                         : line.Contains("Interior") ? PlaceSize.Interior : PlaceSize.Small;
                    continue;
                }
                Match m = s_Row.Match(line);
                if (!m.Success) continue;
                string name = m.Groups[2].Value;
                entries.Add(new CatalogueEntry
                {
                    Id = m.Groups[1].Value, Name = name, Role = m.Groups[3].Value, District = district, Size = size,
                    Type = size == PlaceSize.Interior ? Archetype.Interior : PlaceTypes.Classify(name),
                });
            }
            return entries;
        }
    }

    /// <summary>Picks an archetype from a place name by keywords, most specific first (D-142).</summary>
    public static class PlaceTypes
    {
        // Order matters: the first rule whose keyword appears in the lower case name wins.
        static readonly (Archetype type, string[] words)[] k_Rules =
        {
            // Specific names the general rules below would misread.
            (Archetype.Villa, new[] { "glass house", "courtyard villa", "caretaker cottage", "residence cottage" }),
            (Archetype.Shop, new[] { "clothing", "bookstore", "repair shop", "bank branch", "bakery", "postal", "beachfront restaurant",
                "halfway café" }),
            (Archetype.Pavilion, new[] { "pergola", "gazebo", "viewing platform", "garden lookout", "carport", "taxi rank", "dance deck",
                "equipment shelter", "reception pavilion" }),
            (Archetype.Hut, new[] { "gardening shed", "gatehouse", "shower and locker", "restroom building", "jet ski", "checkpoint",
                "backstage", "temporary office", "operations office", "medical cabin", "weather station" }),
            (Archetype.Kiosk, new[] { "attendant kiosk", "electrical cabinet" }),
            (Archetype.Industrial, new[] { "loading dock", "reservoir" }),
            (Archetype.Yard, new[] { "paddock", "wind sock" }),
            (Archetype.Waterfront, new[] { "yachts" }),
            (Archetype.Route, new[] { "exit ramp" }),
            (Archetype.Hall, new[] { "conference and banquet" }),
            (Archetype.Helipad, new[] { "helipad", "helicopter servicing pad" }),
            (Archetype.Pool, new[] { "swimming pool", "infinity pool", "private swimming" }),
            (Archetype.Natural, new[] { "plunge pool", "cascade pool", "tide pool", "lake", "lagoon", "cave", "cavern", "grotto", "fissure",
                "coral", "seagrass", "reef", "shipwreck", "open coastal sea", "harbor basin", "sandbar", "tidal channel", "ocean cliffs",
                "headland", "natural arch", "rock platform", "rock shelf", "sea stack", "ravine", "debris slope", "dense jungle",
                "slopes and ridgelines", "ridge forest", "rainforest", "grove", "undergrowth", "mudflat", "wetland", "stream",
                "spring", "waterfall", "clearing", "hollow tree", "fallen-tree", "watering hole", "dunes", "beach cove",
                "private beach", "swimming beach", "tide", "pebble beach", "climbing cliff", "stepping-stone" }),
            (Archetype.Route, new[] { "highway", "roads", "intersection", "roundabout", "tunnel", "bridge", "guardrail", "signs, lights",
                "culvert", "drainage channel", "paths and stairs", "stairway", "steps", "trails", "trail crossing", "cul-de-sac",
                "boulevard", "promenade", "runway", "walking path", "retaining", "fencing", "lockdown gate", "palm avenue",
                "lookout deck", "rockfall", "access gates", "boundary garden path" }),
            (Archetype.Waterfront, new[] { "pier", "dock", "slipway", "pontoon", "breakwater", "launch ramp", "boat ramp", "boathouse",
                "fishing platform", "snorkeling entry", "kayak", "marina", "beacon and buoy" }),
            (Archetype.Tower, new[] { "hotel", "hostel", "control tower", "lighthouse", "watchtower", "lifeguard tower", "beacon tower",
                "communication tower", "water towers", "penthouse", "fire lookout" }),
            (Archetype.Industrial, new[] { "hangar", "warehouse", "workshop", "depot", "power station", "water treatment", "substation",
                "generator station", "storage building", "storage facility", "loading dock", "greenhouse", "pump station", "dry dock",
                "waste management", "fuel station", "fuel storage", "cold-chain", "maintenance yard", "industrial", "bus terminal",
                "parts storage", "composting", "recycling", "construction material" }),
            (Archetype.Yard, new[] { "parking", "yard", " lot", "apron", "plaza", "square", "court", "football", " range", "track",
                "park", "playground", "lawn", "garden", "paddock", "golf course", "greens", "solar", "camping", "assembly", "zone",
                "festival", "stage", "lanes", "bocce", "fitness", "skatepark", "construction site", "stands", "rank",
                "wind sock", "picnic area", "forecourt", "courtyard", "turntable", "zipline", "canopy walkway", "estate" }),
            (Archetype.Hall, new[] { "casino", "shopping centre", "mall", "theatre", "cinema", "nightclub", "club", "terminal", "conference",
                "wedding venue", "administration", "clinic", "fire station", "police", "research facility", "diving centre",
                "surfing centre", "arcade", "supermarket", "riding centre", "stables", "lodge", "accommodation", "shelters and safe houses",
                "veterinary", "dance deck", "concert" }),
            (Archetype.Kiosk, new[] { "kiosk", "stand", "stall", "booth", "counter", "cabinet", "phone", "atm", "fountain", "market stalls" }),
            (Archetype.Pavilion, new[] { "pavilion", "gazebo", "pergola", "shelter", "cabana", "deck", "hide", "platform", "lookout",
                "hammock", "colonnade", "terrace", "viewpoint", "shrine", "relay", "mechanical", "tent", "beacon" }),
            (Archetype.Villa, new[] { "villa", "mansion", "glass house", "holiday house", "bungalow", "cottage", "guest house", "residence",
                "compound", "alley" }),
            (Archetype.Hut, new[] { "shed", "hut", "cabin", "gatehouse", "toilets", "changing", "locker", "enclosure", "barn", "kennels",
                "rooms", "bay", "post", "station", "office", "restroom", "showers" }),
            (Archetype.Shop, new[] { "shop", "store", "market", "pharmacy", "salon", "bank", "boutique", "café", "cafe", "coffee", "bakery",
                "restaurant", "bar", "lounge", "pizza", "tea house", "canteen", "cafeteria", "studio", "laundry", "tailor", "florist",
                "jewellery", "catering", "roastery", "food" }),
        };

        /// <summary>Archetype for a place name; Shop when no keyword matches (a modern street front).</summary>
        public static Archetype Classify(string name)
        {
            string n = name.ToLowerInvariant();
            foreach ((Archetype type, string[] words) in k_Rules)
                foreach (string w in words)
                    if (n.Contains(w)) return type;
            return Archetype.Shop;
        }
    }
}
