using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Generated artwork for the city (D-147): sign boards with lettering (shops, metro, streets, places), product
    /// packaging (256 designs on one atlas), posters, hoardings and banners (clean and blood stained) and the metro network map. Letters come from a
    /// small stroke font drawn with anti aliasing, so no font package is needed. All names are generic placeholder
    /// signage, not story content. Deterministic.
    /// </summary>
    public static class SignArt
    {
        const string k_Folder = "Assets/_Game/Art/World/Signs";
        const int k_SignSize = 4096, k_SignW = 512, k_SignTall = 8192, k_SignH = 64; // 8 x 128 = 1024 boards
        const int k_ProductSize = 2048, k_ProductCell = 128;                // 16 x 16 designs
        const int k_PosterW = 512, k_PosterH = 1024, k_PosterSize = 4096;   // 8 x 4: 16 designs, then the same 16 blood stained
        const int k_HoardingW = 1024, k_HoardingH = 512;                    // 4 x 3 hoardings: 8 designs, then 4 blood stained
        const int k_BannerW = 1024, k_BannerH = 128;                        // 4 x 4 banners above them: 12 clean, 4 blood stained
        const int k_WideW = 4096, k_WideH = 2048;

        public enum Style { Grocery, Fashion, Electronics, Pharmacy }

        public static readonly string[][] ShopNames =
        {
            new[] { "MINI MART", "FRESH MARKET", "CORNER STORE", "GROCERY", "SUPERMARKET", "DELI" },
            new[] { "FASHION", "BOUTIQUE", "SURF WEAR", "SHOES", "DENIM CO" },
            new[] { "ELECTRONICS", "PHONE REPAIR", "GADGETS", "TECH HUB" },
            new[] { "PHARMACY", "CHEMIST", "HEALTH PLUS", "DRUG STORE" },
        };
        public static readonly string[] Restaurants = { "PIZZA", "SUSHI BAR", "GRILL HOUSE", "SEAFOOD", "CAFE", "BAKERY", "TACOS", "NOODLE BAR", "BURGERS", "ICE CREAM", "STEAK HOUSE", "BEACH BAR" };
        public static readonly string[] Offices = { "OFFICES", "ISLAND BANK", "INSURANCE", "LAW FIRM", "TRAVEL AGENCY", "REAL ESTATE" };
        public static readonly string[] Hotels = { "HOTEL", "GRAND HOTEL", "SEA VIEW HOTEL", "PALM INN", "RESORT", "SUITES" };
        public static readonly string[] Homes = { "APARTMENTS", "RESIDENCES", "PALM COURT", "OCEAN TOWERS", "HARBOUR VIEW" };
        public static readonly string[] Works = { "WAREHOUSE", "LOGISTICS", "COLD STORAGE", "BUILDERS SUPPLY", "AUTO PARTS" };
        public static readonly string[] Towers = { "TRADE CENTRE", "ISLAND TOWER", "FINANCE PLAZA", "SKY TOWER" };
        public static readonly string[] Streets =
        {
            "PALM AVENUE", "OCEAN DRIVE", "CORAL STREET", "HARBOUR ROAD", "SUNSET BOULEVARD", "LAGOON STREET", "MARINA WAY",
            "COCONUT LANE", "REEF ROAD", "SHELL STREET", "TRADE WIND AVE", "BAY STREET", "LIGHTHOUSE ROAD", "MANGO STREET",
            "PEARL AVENUE", "DUNE ROAD", "PIER STREET", "ORCHID LANE", "TIDE STREET", "SAIL AVENUE", "HIBISCUS ROAD",
            "CANAL STREET", "MARKET STREET", "SEAGULL LANE",
        };
        static readonly string[] k_Misc = { "METRO", "EXIT", "WAY OUT", "TICKETS", "NO ENTRY", "PLATFORM", "BUS STOP", "PARKING", "PLAYGROUND", "CITY PARK", "PLAZA", "TAXI", "STOP", "ISLAND METRO", "VIP LOUNGE", "SAFE HOUSE",
            "MONUMENT PARK", "ISLAND MONUMENT", "SECURITY CHECK", "OPEN 6 AM TO 10 PM", "INFORMATION", "LAKE WALK", "VIEW POINT", "KEEP THE PARK CLEAN", "NO SWIMMING", "BOAT RIDES",
            "PICNIC AREA", "GIFT SHOP", "PARK CAFE", "PARK OFFICE", "FIRST AID", "WATERFALL VIEW", "DANGER JUNGLE", "WILD ANIMALS", "KEEP OUT", "JUNGLE ROAD", "JUNGLE TRAIL", "WELCOME TO THE CITY",
            "HOLE 1", "HOLE 2", "HOLE 3", "HOLE 4", "HOLE 5", "HOLE 6",
            "SUMMIT PATH", "MOUNTAIN CABIN", "SUMMIT VIEW", "DRIVING RANGE", "GOLF CLUB" };
        static readonly string[] k_Brands = { "KOLA", "NOVA", "SUNO", "MAXI", "ZEST", "AQUA", "TIKI", "PALMA", "BLUE", "LUNA", "ORO", "VITA", "ZIP", "MEGA", "PURA", "COCO" };
        static readonly string[][] k_Goods =
        {
            new[] { "COLA", "LEMON", "ORANGE", "GINGER", "ENERGY", "TONIC" },          // 0 cans
            new[] { "WATER", "JUICE", "SODA", "ICED TEA", "MANGO", "SPORT" },          // 1 bottles
            new[] { "CEREAL", "OATS", "CORN FLAKES", "MUESLI", "RICE", "PASTA" },      // 2 boxes
            new[] { "CHIPS", "CRACKERS", "COOKIES", "NUTS", "POPCORN", "CANDY" },      // 3 snacks
            new[] { "SOAP", "BLEACH", "CLEANER", "SHAMPOO", "DETERGENT", "SOFTENER" }, // 4 household
            new[] { "SAUCE", "JAM", "HONEY", "PICKLES", "SALSA", "PEANUT" },           // 5 jars
            new[] { "PAIN RELIEF", "VITAMINS", "COUGH", "ALLERGY", "BANDAGES", "ZINC" }, // 6 pharmacy
            new[] { "PHONE", "HEADPHONES", "CHARGER", "SPEAKER", "TABLET", "CAMERA" },  // 7 electronics
        };
        static readonly (string title, string line)[] k_Posters =
        {
            ("DRINK KOLA", "ICE COLD"), ("ISLAND AIR", "FLY DAILY"), ("SURF SEASON", "CATCH THE WAVE"), ("NEW PHONE", "PRE ORDER NOW"),
            ("PALM RESORT", "BOOK TODAY"), ("FRESH MARKET", "OPEN LATE"), ("SUNO SODA", "TASTE THE SUN"), ("ISLAND BANK", "SAVE MORE"),
            ("BEACH PARTY", "SATURDAY NIGHT"), ("LIVE MUSIC", "DOORS OPEN 8 PM"), ("SAIL WEEK", "YACHT MARINA"), ("STAY INDOORS", "LOCK YOUR DOORS"),
            ("NIGHT MARKET", "FOOD AND CRAFTS"), ("LOST CAT", "PLEASE CALL"), ("DIVE SCHOOL", "LEARN IN A WEEK"), ("DO NOT TRAVEL", "ROADS ARE CLOSED"),
        };
        static readonly int[] k_PosterPictures = { 0, 1, 10, 5, 8, 4, 0, 3, 8, 9, 2, 0, 4, 0, 10, 0 }; // notices draw their own
        static readonly int[] k_HoardingPictures = { 8, 0, 1, 3, 6, 2, 8, 5 };
        static readonly (string title, string line)[] k_Hoardings =
        {
            ("SUMMER FESTIVAL", "THREE NIGHTS ON THE BEACH"), ("KOLA", "ICE COLD EVERYWHERE"), ("ISLAND AIR", "NEW ROUTES EVERY WEEK"), ("OCEAN TOWERS", "HOMES WITH A SEA VIEW"),
            ("GRAND CASINO", "OPEN ALL NIGHT"), ("SAIL WEEK", "YACHT MARINA"), ("PALM RESORT", "STAY A LITTLE LONGER"), ("NOVA PHONE", "SEE MORE"),
        };
        static readonly string[] k_Banners =
        {
            "GRAND OPENING", "BIG SALE TODAY", "SUMMER FESTIVAL", "LIVE MUSIC TONIGHT", "WELCOME TO THE ISLAND", "BEACH PARTY SATURDAY",
            "FRESH FOOD MARKET", "SAIL WEEK", "HAPPY HOUR ALL DAY", "HOLIDAY SALE", "NIGHT MARKET", "VISIT THE MARINA",
            "SUMMER FESTIVAL", "BEACH PARTY SATURDAY", "ROAD CLOSED", "STAY INDOORS",
        };

        static readonly Dictionary<string, int> s_Boards = new Dictionary<string, int>();
        static Material s_Signs, s_Products, s_Posters, s_Paper, s_Wide, s_Map;
        static Rect s_Solid;

        public static Material SignMaterial { get { Ensure(); return s_Signs; } }
        public static Material ProductMaterial { get { Ensure(); return s_Products; } }
        /// <summary>Posters in back lit cases.</summary>
        public static Material PosterMaterial { get { Ensure(); return s_Posters; } }
        /// <summary>The same posters as plain paper, for walls and cloth.</summary>
        public static Material PaperMaterial { get { Ensure(); return s_Paper; } }
        /// <summary>Landscape hoardings and long banners.</summary>
        public static Material WideMaterial { get { Ensure(); return s_Wide; } }

        /// <summary>The metro network map. Places built before BuildMap draws it get the saved material, which BuildMap fills in place.</summary>
        public static Material MapMaterial { get { Ensure(); return s_Map != null ? s_Map : s_Map = Lit("M_MetroMap", AssetDatabase.LoadAssetAtPath<Texture2D>(k_Folder + "/T_MetroMap.png"), 0.3f, 0.3f); } }

        /// <summary>Redraws every atlas in place (same files, so placed signs keep them).</summary>
        public static void Redraw()
        {
            s_Signs = null;
            Ensure();
            AssetDatabase.SaveAssets();
        }

        /// <summary>UV rect of the board with this text (upper case). Unknown text is an error and shows the first board.</summary>
        public static Rect Board(string text)
        {
            Ensure();
            if (s_Boards.TryGetValue(text.ToUpperInvariant(), out int i)) return BoardRect(i);
            Debug.LogError($"[SignArt] No board says \"{text}\": add it to the list");
            return BoardRect(0);
        }

        public static bool HasBoard(string text) { Ensure(); return s_Boards.ContainsKey(text.ToUpperInvariant()); }

        /// <summary>UV rect of a product design: category 0 to 7 (cans, bottles, boxes, snacks, household, jars, pharmacy, electronics).</summary>
        public static Rect Product(int category, int design)
        {
            int i = Mathf.Clamp(category, 0, 7) * 32 + ((design % 32) + 32) % 32;
            float c = k_ProductCell / (float)k_ProductSize;
            return new Rect((i % 16) * c, (i / 16) * c, c, c);
        }

        /// <summary>A small flat coloured patch of a product cell (caps, necks, garment colours).</summary>
        public static Rect Patch(int category, int design)
        {
            Rect r = Product(category, design);
            float p = 3f / k_ProductSize;
            return new Rect(r.xMin + p, r.yMin + p, p, p);
        }

        /// <summary>UV rect of one of the 16 poster designs, clean or blood stained.</summary>
        public static Rect Poster(int i, bool stained = false)
        {
            i = ((i % 16) + 16) % 16 + (stained ? 16 : 0);
            return Cell(i, 8, k_PosterW, k_PosterH, 0, k_PosterSize, k_PosterSize);
        }

        /// <summary>UV rect of a landscape hoarding: 8 designs, the first four of them also blood stained.</summary>
        public static Rect Hoarding(int i, bool stained = false) =>
            Cell(stained ? 8 + ((i % 4) + 4) % 4 : ((i % 8) + 8) % 8, 4, k_HoardingW, k_HoardingH, 0, k_WideW, k_WideH);

        /// <summary>UV rect of a long banner (8 to 1): 12 clean ones, 4 blood stained.</summary>
        public static Rect Banner(int i, bool stained = false) =>
            Cell(stained ? 12 + ((i % 4) + 4) % 4 : ((i % 12) + 12) % 12, 4, k_BannerW, k_BannerH, 3 * k_HoardingH, k_WideW, k_WideH);

        /// <summary>About one print in three is blood stained; the same number always gives the same answer.</summary>
        public static bool Stained(int i) => (uint)(i * 2654435761L >> 7) % 3u == 0u;

        static Rect Cell(int i, int columns, int w, int h, int bottom, int atlasW, int atlasH) =>
            new Rect((i % columns) * w / (float)atlasW, (bottom + (i / columns) * h) / (float)atlasH, w / (float)atlasW, h / (float)atlasH);

        static Rect BoardRect(int i)
        {
            int cols = k_SignSize / k_SignW;
            return new Rect((i % cols) * k_SignW / (float)k_SignSize, (i / cols) * k_SignH / (float)k_SignTall, k_SignW / (float)k_SignSize, k_SignH / (float)k_SignTall);
        }

        /// <summary>All board texts: generic signage, district names, metro directions, streets and the Owner's place names.</summary>
        static List<string> Texts()
        {
            var texts = new List<string>();
            void Add(string t) { t = t.ToUpperInvariant(); if (!texts.Contains(t)) texts.Add(t); }
            foreach (string[] list in ShopNames) foreach (string t in list) Add(t);
            foreach (string[] list in new[] { Restaurants, Offices, Hotels, Homes, Works, Towers, Streets, k_Misc }) foreach (string t in list) Add(t);
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                Add(DistrictMap.DisplayName(d));
                Add("TO " + DistrictMap.DisplayName(d));
            }
            string path = Path.Combine(Application.dataPath, "..", LocationCatalogue.k_Path);
            if (File.Exists(path))
                foreach (CatalogueEntry e in LocationCatalogue.Parse(File.ReadAllText(path)))
                    if (texts.Count < (k_SignSize / k_SignW) * (k_SignTall / k_SignH)) Add(e.Name);
            return texts;
        }

        static void Ensure()
        {
            if (s_Signs != null && s_Products != null && s_Posters != null && s_Paper != null && s_Wide != null) return;
            Directory.CreateDirectory(k_Folder);
            List<string> texts = Texts();
            s_Boards.Clear();
            for (int i = 0; i < texts.Count; i++) s_Boards[texts[i]] = i;
            s_Signs = Lit("M_Signs", Save("T_Signs", k_SignSize, k_SignTall, DrawSigns(texts)), 0.55f, 0.25f);
            s_Products = Lit("M_Products", Save("T_Products", k_ProductSize, k_ProductSize, DrawProducts()), 0f, 0.45f);
            Texture2D posters = Save("T_Posters", k_PosterSize, k_PosterSize, DrawPosters());
            s_Posters = Lit("M_Posters", posters, 0.35f, 0.5f);
            s_Paper = Lit("M_PosterPaper", posters, 0f, 0.12f);
            s_Wide = Lit("M_Hoardings", Save("T_Hoardings", k_WideW, k_WideH, DrawWide()), 0.12f, 0.2f);
        }

        // ── Boards ───────────────────────────────────────────────────────────────

        static Color32[] DrawSigns(List<string> texts)
        {
            var c = new Canvas(k_SignSize, k_SignTall, new Color32(30, 30, 32, 255));
            int cols = k_SignSize / k_SignW;
            for (int i = 0; i < texts.Count; i++)
            {
                int x0 = (i % cols) * k_SignW, y0 = (i / cols) * k_SignH;
                var rng = new System.Random(WorldBuilder.StableHash(texts[i]));
                (Color bg, Color fg) = BoardColours(texts[i], rng);
                c.Rect(x0, y0, x0 + k_SignW, y0 + k_SignH, bg);
                c.Rect(x0 + 3, y0 + 3, x0 + k_SignW - 3, y0 + 6, fg * 0.85f + bg * 0.15f);
                c.Rect(x0 + 3, y0 + k_SignH - 6, x0 + k_SignW - 3, y0 + k_SignH - 3, fg * 0.85f + bg * 0.15f);
                float left = x0 + 14f;
                if (rng.NextDouble() < 0.5 && !texts[i].StartsWith("TO "))
                {
                    c.Disc(x0 + 34f, y0 + k_SignH * 0.5f, 22f, fg);
                    c.Text(texts[i].Substring(0, 1), x0 + 34f, y0 + k_SignH * 0.5f, 26f, 40f, bg, 4.5f);
                    left = x0 + 62f;
                }
                if (texts[i].StartsWith("TO ")) // direction arrow
                {
                    c.Line(x0 + 18f, y0 + 32f, x0 + 50f, y0 + 32f, fg, 6f);
                    c.Line(x0 + 50f, y0 + 32f, x0 + 38f, y0 + 20f, fg, 6f);
                    c.Line(x0 + 50f, y0 + 32f, x0 + 38f, y0 + 44f, fg, 6f);
                    left = x0 + 62f;
                }
                c.Text(texts[i], (left + x0 + k_SignW - 12f) * 0.5f, y0 + k_SignH * 0.5f, 34f, x0 + k_SignW - 12f - left, fg, 4.2f);
            }
            return c.Pixels;
        }

        static (Color bg, Color fg) BoardColours(string text, System.Random rng)
        {
            if (text == "EXIT" || text == "WAY OUT") return (new Color(0.05f, 0.5f, 0.2f), Color.white);
            if (text == "NO ENTRY" || text == "STOP" || text == "KEEP OUT" || text == "DANGER JUNGLE" || text == "WILD ANIMALS" || text == "NO SWIMMING") return (new Color(0.75f, 0.08f, 0.08f), Color.white);
            if (text.Contains("METRO") || text.StartsWith("TO ") || text == "PLATFORM" || text == "TICKETS") return (new Color(0.06f, 0.3f, 0.66f), Color.white);
            if (System.Array.IndexOf(Streets, text) >= 0) return (new Color(0.05f, 0.38f, 0.2f), Color.white);
            Color[] palette =
            {
                new Color(0.08f, 0.08f, 0.1f), new Color(0.95f, 0.95f, 0.92f), new Color(0.7f, 0.1f, 0.12f), new Color(0.05f, 0.25f, 0.5f),
                new Color(0.95f, 0.75f, 0.1f), new Color(0.1f, 0.45f, 0.35f), new Color(0.45f, 0.15f, 0.45f), new Color(0.9f, 0.45f, 0.1f),
            };
            Color bg = palette[rng.Next(palette.Length)];
            Color fg = bg.grayscale > 0.55f ? new Color(0.1f, 0.1f, 0.12f) : (rng.NextDouble() < 0.7 ? Color.white : new Color(1f, 0.85f, 0.3f));
            return (bg, fg);
        }

        // ── Products ─────────────────────────────────────────────────────────────

        static Color32[] DrawProducts()
        {
            var c = new Canvas(k_ProductSize, k_ProductSize, Color.white);
            for (int i = 0; i < 256; i++)
            {
                int cat = i / 32, n = i % 32;
                var rng = new System.Random(9001 + i * 7);
                int x0 = (i % 16) * k_ProductCell, y0 = (i / 16) * k_ProductCell, s = k_ProductCell;
                Color bg = Color.HSVToRGB((float)rng.NextDouble(), 0.35f + (float)rng.NextDouble() * 0.6f, 0.45f + (float)rng.NextDouble() * 0.55f);
                if (cat == 6) bg = rng.NextDouble() < 0.6 ? new Color(0.96f, 0.96f, 0.97f) : bg;
                if (cat == 7) bg = rng.NextDouble() < 0.5 ? new Color(0.1f, 0.1f, 0.12f) : new Color(0.95f, 0.95f, 0.96f);
                Color accent = Color.HSVToRGB((float)rng.NextDouble(), 0.8f, 0.9f);
                Color ink = bg.grayscale > 0.6f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
                c.Rect(x0, y0, x0 + s, y0 + s, bg);
                switch (n % 4)
                {
                    case 0: c.Rect(x0, y0 + s * 0.62f, x0 + s, y0 + s * 0.8f, accent); break;
                    case 1: for (int k = 0; k < 3; k++) c.Line(x0 - 10f + k * 22f, y0, x0 + 60f + k * 22f, y0 + s, accent, 7f); break;
                    case 2: c.Rect(x0, y0, x0 + s, y0 + s * 0.3f, accent); break;
                    default: c.Disc(x0 + s * 0.5f, y0 + s * 0.42f, 26f, accent); c.Disc(x0 + s * 0.5f, y0 + s * 0.42f, 14f, Color.Lerp(accent, Color.white, 0.5f)); break;
                }
                if (cat == 6) c.Rect(x0 + s * 0.42f, y0 + s * 0.12f, x0 + s * 0.58f, y0 + s * 0.36f, new Color(0.1f, 0.55f, 0.3f)); // pharmacy cross
                if (cat == 6) c.Rect(x0 + s * 0.34f, y0 + s * 0.2f, x0 + s * 0.66f, y0 + s * 0.28f, new Color(0.1f, 0.55f, 0.3f));
                if (cat == 7) c.Rect(x0 + s * 0.3f, y0 + s * 0.12f, x0 + s * 0.7f, y0 + s * 0.42f, new Color(0.2f, 0.22f, 0.25f)); // device picture
                c.Text(k_Brands[rng.Next(k_Brands.Length)], x0 + s * 0.5f, y0 + s * 0.71f, 26f, s - 12f, ink, 3.6f);
                c.Text(k_Goods[cat][n % k_Goods[cat].Length], x0 + s * 0.5f, y0 + s * 0.52f, 12f, s - 14f, ink, 1.8f);
                for (int k = 0; k < 3; k++) c.Rect(x0 + 14f, y0 + 8f + k * 6f, x0 + 14f + 40f + rng.Next(50), y0 + 10f + k * 6f, ink * 0.7f + bg * 0.3f);
            }
            return c.Pixels;
        }

        // ── Posters ──────────────────────────────────────────────────────────────

        static Color32[] DrawPosters()
        {
            var c = new Canvas(k_PosterSize, k_PosterSize, Color.white);
            for (int i = 0; i < 32; i++)
            {
                int design = i % 16, x0 = (i % 8) * k_PosterW, y0 = (i / 8) * k_PosterH;
                (string title, string line) = k_Posters[design];
                var rng = new System.Random(4242 + design);
                c.Clip(x0, y0, k_PosterW, k_PosterH);
                bool notice = title == "STAY INDOORS" || title == "DO NOT TRAVEL" || title == "LOST CAT";
                Color ink = notice ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
                if (notice)
                {
                    bool warning = title != "LOST CAT";
                    c.Rect(x0, y0, x0 + k_PosterW, y0 + k_PosterH, warning ? new Color(0.96f, 0.8f, 0.12f) : new Color(0.95f, 0.94f, 0.9f));
                    c.Rect(x0 + 24f, y0 + 24f, x0 + k_PosterW - 24f, y0 + 34f, ink);
                    c.Rect(x0 + 24f, y0 + k_PosterH - 34f, x0 + k_PosterW - 24f, y0 + k_PosterH - 24f, ink);
                    if (warning) // triangle with an exclamation mark
                    {
                        c.Line(x0 + 96f, y0 + 400f, x0 + 416f, y0 + 400f, ink, 30f);
                        c.Line(x0 + 96f, y0 + 400f, x0 + 256f, y0 + 690f, ink, 30f);
                        c.Line(x0 + 416f, y0 + 400f, x0 + 256f, y0 + 690f, ink, 30f);
                        c.Line(x0 + 256f, y0 + 500f, x0 + 256f, y0 + 600f, ink, 26f);
                        c.Disc(x0 + 256f, y0 + 452f, 16f, ink);
                    }
                    else // a cat's face
                    {
                        Color fur = new Color(0.85f, 0.5f, 0.2f);
                        c.Line(x0 + 160f, y0 + 600f, x0 + 170f, y0 + 710f, fur, 44f);
                        c.Line(x0 + 352f, y0 + 600f, x0 + 342f, y0 + 710f, fur, 44f);
                        c.Disc(x0 + 256f, y0 + 540f, 138f, fur);
                        foreach (float e in new[] { -52f, 52f }) { c.Disc(x0 + 256f + e, y0 + 570f, 24f, Color.white); c.Disc(x0 + 256f + e, y0 + 570f, 12f, ink); }
                        c.Disc(x0 + 256f, y0 + 518f, 13f, new Color(0.5f, 0.2f, 0.2f));
                        for (int k = -1; k <= 1; k++) foreach (float e in new[] { -1f, 1f }) c.Line(x0 + 256f + e * 34f, y0 + 504f + k * 8f, x0 + 256f + e * 150f, y0 + 500f + k * 26f, ink, 4f);
                    }
                }
                else
                {
                    Sky(c, x0, y0, k_PosterW, k_PosterH, rng);
                    Picture(c, k_PosterPictures[design], x0 + 256f, y0 + 560f, 190f, rng);
                    c.Rect(x0 + 40f, y0 + 290f, x0 + 472f, y0 + 296f, Color.white);
                    for (int k = 0; k < 3; k++) c.Rect(x0 + 150f, y0 + 70f + k * 22f, x0 + 362f, y0 + 76f + k * 22f, new Color(0.85f, 0.85f, 0.85f));
                }
                c.Text(title, x0 + 256f, y0 + 880f, 74f, 440f, ink, 11f);
                c.Text(line, x0 + 256f, y0 + 220f, 36f, 430f, ink, 5.5f);
                c.Age(x0, y0, k_PosterW, k_PosterH, i < 16 ? 0.12f : 0.5f, 3.7f + i * 11f);
                if (i >= 16) Blood(c, x0, y0, k_PosterW, k_PosterH, new System.Random(771 + i * 13), i % 3 == 0);
            }
            return c.Pixels;
        }

        static Color32[] DrawWide()
        {
            var c = new Canvas(k_WideW, k_WideH, Color.white);
            for (int i = 0; i < 12; i++)
            {
                int design = i % 8, x0 = (i % 4) * k_HoardingW, y0 = (i / 4) * k_HoardingH;
                var rng = new System.Random(6160 + design);
                c.Clip(x0, y0, k_HoardingW, k_HoardingH);
                Sky(c, x0, y0, k_HoardingW, k_HoardingH, rng);
                Picture(c, k_HoardingPictures[design], x0 + 215f, y0 + 256f, 165f, rng);
                c.Text(k_Hoardings[design].title, x0 + 700f, y0 + 310f, 92f, 560f, Color.white, 14f);
                c.Rect(x0 + 430f, y0 + 222f, x0 + 970f, y0 + 228f, Color.white);
                c.Text(k_Hoardings[design].line, x0 + 700f, y0 + 160f, 36f, 540f, Color.white, 5.5f);
                c.Age(x0, y0, k_HoardingW, k_HoardingH, i < 8 ? 0.1f : 0.42f, 91f + i * 7f);
                if (i >= 8) Blood(c, x0, y0, k_HoardingW, k_HoardingH, new System.Random(3301 + i * 17), false);
            }
            for (int i = 0; i < 16; i++)
            {
                int x0 = (i % 4) * k_BannerW, y0 = 3 * k_HoardingH + (i / 4) * k_BannerH;
                var rng = new System.Random(8118 + i * 3);
                c.Clip(x0, y0, k_BannerW, k_BannerH);
                bool notice = k_Banners[i] == "ROAD CLOSED" || k_Banners[i] == "STAY INDOORS";
                Color cloth = notice ? new Color(0.96f, 0.8f, 0.12f) : Color.HSVToRGB((float)rng.NextDouble(), 0.75f, 0.62f);
                Color ink = notice ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
                c.Rect(x0, y0, x0 + k_BannerW, y0 + k_BannerH, cloth);
                c.Rect(x0, y0 + 8f, x0 + k_BannerW, y0 + 13f, ink);
                c.Rect(x0, y0 + k_BannerH - 13f, x0 + k_BannerW, y0 + k_BannerH - 8f, ink);
                foreach (float e in new[] { 60f, k_BannerW - 60f }) { c.Disc(x0 + e, y0 + 64f, 30f, ink); c.Disc(x0 + e, y0 + 64f, 18f, cloth); }
                c.Text(k_Banners[i], x0 + k_BannerW * 0.5f, y0 + 64f, 62f, k_BannerW - 250f, ink, 10f);
                c.Age(x0, y0, k_BannerW, k_BannerH, i < 12 ? 0.1f : 0.4f, 211f + i * 5f);
                if (i >= 12) Blood(c, x0, y0, k_BannerW, k_BannerH, new System.Random(5501 + i * 19), false);
            }
            return c.Pixels;
        }

        /// <summary>Two colour vertical gradient filling a cell.</summary>
        static void Sky(Canvas c, int x0, int y0, int w, int h, System.Random rng)
        {
            float hue = (float)rng.NextDouble();
            Color top = Color.HSVToRGB(hue, 0.72f, 0.82f), bottom = Color.HSVToRGB((hue + 0.08f + (float)rng.NextDouble() * 0.25f) % 1f, 0.7f, 0.3f);
            for (int y = 0; y < h; y++) c.Rect(x0, y0 + y, x0 + w, y0 + y + 1, Color.Lerp(bottom, top, y / (float)h));
        }

        /// <summary>The picture of a poster or hoarding, about 2r across.</summary>
        static void Picture(Canvas c, int design, float x, float y, float r, System.Random rng)
        {
            Color pale = Color.HSVToRGB((float)rng.NextDouble(), 0.25f, 1f), dark = new Color(0.08f, 0.09f, 0.13f), sun = new Color(1f, 0.82f, 0.3f);
            void L(float ax, float ay, float bx, float by, Color k, float w) => c.Line(x + ax * r, y + ay * r, x + bx * r, y + by * r, k, w * r);
            void D(float cx, float cy, float s, Color k) => c.Disc(x + cx * r, y + cy * r, s * r, k);
            switch (design)
            {
                case 0: // a drinks can with drops
                    L(0f, -0.65f, 0f, 0.6f, new Color(0.85f, 0.1f, 0.12f), 0.8f);
                    L(-0.36f, 0.98f, 0.36f, 0.98f, new Color(0.8f, 0.82f, 0.85f), 0.1f);
                    L(-0.36f, -1f, 0.36f, -1f, new Color(0.8f, 0.82f, 0.85f), 0.1f);
                    L(-0.3f, -0.3f, 0.3f, 0.35f, Color.white, 0.2f);
                    L(-0.27f, 0.5f, -0.27f, -0.6f, new Color(1f, 1f, 1f, 0.35f), 0.07f);
                    for (int i = 0; i < 12; i++) D(-0.9f + (float)rng.NextDouble() * 1.8f, -0.9f + (float)rng.NextDouble() * 1.8f, 0.03f + (float)rng.NextDouble() * 0.04f, new Color(1f, 1f, 1f, 0.6f));
                    break;
                case 1: // a plane over clouds
                    for (int i = 0; i < 7; i++) D(-0.95f + i * 0.3f, -0.7f + (i % 2) * 0.1f, 0.22f, new Color(1f, 1f, 1f, 0.75f));
                    L(-0.8f, -0.1f, 0.75f, 0.35f, Color.white, 0.2f);
                    L(0.05f, 0.14f, -0.3f, 0.75f, pale, 0.13f);
                    L(0.1f, 0.14f, 0.35f, -0.45f, pale, 0.13f);
                    L(-0.75f, -0.08f, -0.95f, 0.3f, pale, 0.12f);
                    break;
                case 2: // a sail boat on waves
                    L(0f, -0.4f, 0f, 0.95f, Color.white, 0.04f);
                    for (int i = 0; i < 12; i++) L(0.06f, -0.2f + i * 0.09f, 0.06f + (12 - i) * 0.055f, -0.2f + i * 0.09f, Color.white, 0.1f);
                    for (int i = 0; i < 10; i++) L(-0.06f, -0.2f + i * 0.09f, -0.06f - (10 - i) * 0.045f, -0.2f + i * 0.09f, pale, 0.1f);
                    L(-0.55f, -0.42f, 0.6f, -0.42f, dark, 0.2f);
                    for (int i = 0; i < 3; i++) for (int k = 0; k < 6; k++) L(-1f + k * 0.34f, -0.65f - i * 0.15f, -0.83f + k * 0.34f, -0.58f - i * 0.15f, new Color(1f, 1f, 1f, 0.8f), 0.05f);
                    break;
                case 3: // towers with lit windows
                    for (int i = 0; i < 5; i++)
                    {
                        float bx = -0.8f + i * 0.4f, h = 0.5f + (i * 7 % 5) * 0.28f;
                        c.Rect(x + (bx - 0.17f) * r, y - r, x + (bx + 0.17f) * r, y + (h - 1f + 0.3f) * r, dark);
                        for (int k = 0; k < 7; k++)
                            if (-0.9f + k * 0.17f < h - 0.8f)
                                for (int e = -1; e <= 1; e += 2) c.Rect(x + (bx + e * 0.08f - 0.04f) * r, y + (-0.9f + k * 0.17f) * r, x + (bx + e * 0.08f + 0.04f) * r, y + (-0.81f + k * 0.17f) * r, sun);
                    }
                    break;
                case 4: // a pile of fruit
                    Color[] fruit = { new Color(0.95f, 0.55f, 0.1f), new Color(0.85f, 0.15f, 0.15f), new Color(0.95f, 0.8f, 0.2f), new Color(0.45f, 0.75f, 0.2f) };
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 4 - row; i++)
                        {
                            float fx = -0.66f + row * 0.22f + i * 0.44f, fy = -0.3f + row * 0.38f;
                            D(fx, fy, 0.24f, fruit[(row + i) % 4]);
                            D(fx - 0.08f, fy + 0.09f, 0.05f, new Color(1f, 1f, 1f, 0.6f));
                            L(fx, fy + 0.22f, fx + 0.07f, fy + 0.31f, new Color(0.15f, 0.4f, 0.12f), 0.05f);
                        }
                    for (int i = 0; i < 3; i++) L(-0.9f + i * 0.05f, -0.6f - i * 0.15f, 0.9f - i * 0.05f, -0.6f - i * 0.15f, new Color(0.55f, 0.35f, 0.16f), 0.11f);
                    break;
                case 6: // two playing cards
                    foreach (float e in new[] { -1f, 1f })
                    {
                        for (int i = 0; i < 12; i++) L(e * 0.36f - 0.2f + i * 0.036f - 0.1f * e, -0.6f, e * 0.36f - 0.2f + i * 0.036f + 0.1f * e, 0.6f, Color.white, 0.07f);
                        Color suit = e < 0f ? new Color(0.8f, 0.08f, 0.1f) : dark;
                        for (int i = 0; i < 9; i++) { float s = 0.02f * i; L(e * 0.36f - s, -0.22f + s * 1.4f, e * 0.36f + s, -0.22f + s * 1.4f, suit, 0.04f); L(e * 0.36f - s, 0.22f - s * 1.4f, e * 0.36f + s, 0.22f - s * 1.4f, suit, 0.04f); }
                    }
                    break;
                case 10: // a fish over waves
                    for (int i = 0; i < 14; i++) D(-0.5f + i * 0.075f, 0.15f, 0.05f + 0.3f * Mathf.Sin(Mathf.PI * (i + 1) / 15f), new Color(1f, 0.6f, 0.2f));
                    for (int i = 0; i < 6; i++) L(0.5f, 0.15f, 0.85f, -0.1f + i * 0.1f, new Color(1f, 0.6f, 0.2f), 0.09f);
                    D(-0.3f, 0.24f, 0.06f, Color.white);
                    D(-0.31f, 0.24f, 0.03f, dark);
                    L(-0.02f, 0.38f, -0.02f, -0.08f, Color.white, 0.06f);
                    L(0.18f, 0.36f, 0.18f, -0.06f, Color.white, 0.05f);
                    for (int i = 0; i < 4; i++) D(-0.65f - (i % 2) * 0.1f, 0.35f + i * 0.17f, 0.03f + i * 0.01f, new Color(1f, 1f, 1f, 0.7f));
                    for (int i = 0; i < 3; i++) for (int k = 0; k < 6; k++) L(-1f + k * 0.34f, -0.5f - i * 0.17f, -0.83f + k * 0.34f, -0.42f - i * 0.17f, new Color(1f, 1f, 1f, 0.8f), 0.05f);
                    break;
                case 5: // a phone
                    c.Rect(x - 0.48f * r, y - 0.95f * r, x + 0.48f * r, y + 0.95f * r, dark);
                    c.Rect(x - 0.42f * r, y - 0.82f * r, x + 0.42f * r, y + 0.82f * r, pale);
                    for (int i = 0; i < 12; i++) D(-0.27f + (i % 3) * 0.27f, 0.6f - (i / 3) * 0.3f, 0.09f, Color.HSVToRGB(i / 12f, 0.7f, 0.9f));
                    break;
                case 9: // a guitar for a live night
                    D(-0.25f, -0.45f, 0.42f, new Color(0.75f, 0.35f, 0.1f));
                    D(0.05f, -0.1f, 0.3f, new Color(0.75f, 0.35f, 0.1f));
                    D(-0.1f, -0.28f, 0.13f, dark);
                    L(0f, -0.15f, 0.72f, 0.75f, dark, 0.1f);
                    L(0.68f, 0.7f, 0.85f, 0.92f, pale, 0.16f);
                    break;
                default: // sunset, sea and a palm
                    D(0.15f, 0.05f, 0.62f, sun);
                    c.Rect(x - r, y - r, x + r, y - 0.35f * r, new Color(0.05f, 0.3f, 0.45f));
                    for (int i = 0; i < 4; i++) L(-0.4f + i * 0.1f, -0.45f - i * 0.13f, 0.7f - i * 0.1f, -0.45f - i * 0.13f, sun, 0.035f);
                    for (int i = 0; i < 8; i++) L(-0.75f + i * i * 0.006f, -1f + i * 0.2f, -0.75f + (i + 1) * (i + 1) * 0.006f, -0.8f + i * 0.2f, dark, 0.09f);
                    foreach (Vector2 leaf in new[] { new Vector2(-0.45f, 0.15f), new Vector2(0.5f, 0.15f), new Vector2(-0.35f, 0.42f), new Vector2(0.4f, 0.42f), new Vector2(-0.4f, -0.2f), new Vector2(0.45f, -0.2f) })
                    {
                        Vector2 a = new Vector2(-0.37f, 0.6f), b = a + leaf * 0.6f + Vector2.up * 0.12f, e = a + leaf;
                        L(a.x, a.y, b.x, b.y, dark, 0.09f);
                        L(b.x, b.y, e.x, e.y, dark, 0.055f);
                    }
                    break;
            }
        }

        /// <summary>Dried blood on a print: spatter round one or two hits, runs down the paper and sometimes a dragged hand print.</summary>
        static void Blood(Canvas c, int x0, int y0, int w, int h, System.Random rng, bool hand)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Color Tone() => Color.Lerp(new Color(0.2f, 0.01f, 0.01f, 0.95f), new Color(0.46f, 0.02f, 0.02f, 0.9f), R(0f, 1f));
            float unit = Mathf.Min(1.15f, Mathf.Min(w, h * 2f) / 512f);
            for (int hit = 0; hit < (w > h ? 3 : 2); hit++)
            {
                float cx = x0 + R(0.15f, 0.85f) * w, cy = y0 + R(0.35f, 0.85f) * h, r = R(34f, 74f) * unit;
                Color body = Tone();
                body.a = 0.9f;
                for (int i = 0; i < 70; i++) // ragged pool: many small drops, dense in the middle
                {
                    float far = R(0f, 1f) * R(0.2f, 1f), angle = R(0f, Mathf.PI * 2f);
                    c.Disc(cx + Mathf.Cos(angle) * far * r, cy + Mathf.Sin(angle) * far * r, r * Mathf.Lerp(0.34f, 0.07f, far), Color.Lerp(body, Tone(), 0.25f));
                }
                float lean = R(0f, Mathf.PI * 2f);
                for (int i = 0; i < 90; i++)
                {
                    float far = R(0f, 1f), angle = lean + R(-1.5f, 1.5f) * R(0.3f, 1.4f), d = r * (0.9f + far * far * 4f);
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float s = unit * Mathf.Lerp(9f, 1.6f, far) * R(0.5f, 1.2f);
                    Vector2 p = new Vector2(cx, cy) + dir * d;
                    c.Line(p.x, p.y, p.x + dir.x * s * R(0.5f, 3f), p.y + dir.y * s * R(0.5f, 3f), Tone(), s);
                }
                for (int i = 0; i < 5; i++)
                {
                    float x = cx + R(-0.8f, 0.8f) * r, length = R(60f, 260f) * unit * (w > h ? 0.6f : 1f), s = R(4f, 9f) * unit;
                    Color tone = Tone();
                    c.Line(x, cy, x, cy - r * 0.4f - length, tone, s);
                    c.Disc(x, cy - r * 0.4f - length, s * 0.85f, tone);
                }
            }
            if (!hand) return;
            float px = x0 + R(0.35f, 0.65f) * w, py = y0 + R(0.42f, 0.6f) * h;
            Color palm = new Color(0.36f, 0.015f, 0.015f, 0.85f), drag = new Color(0.36f, 0.015f, 0.015f, 0.4f);
            c.Disc(px, py, 42f, palm);
            c.Disc(px + 6f, py - 20f, 38f, palm);
            for (int i = 0; i < 5; i++)
            {
                float angle = Mathf.Lerp(2.5f, 0.75f, i / 4f) + (i == 0 ? 0.35f : 0f), reach = i == 0 ? 72f : 104f - Mathf.Abs(i - 2) * 10f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                c.Line(px + dir.x * 40f, py + dir.y * 40f, px + dir.x * reach, py + dir.y * reach, palm, 20f);
                c.Line(px + dir.x * 50f, py + dir.y * 50f, px + dir.x * 50f + 12f, py - 190f - i * 14f, drag, 13f);
            }
        }

        // ── Metro map ────────────────────────────────────────────────────────────

        /// <summary>Draws the network map from the plan: tunnels as lines, stations as rings with names.</summary>
        public static Material BuildMap(WorldPlan plan)
        {
            Ensure();
            const int size = 1024;
            var c = new Canvas(size, size, new Color(0.96f, 0.96f, 0.94f));
            Vector2 P(Vector3 w) => new Vector2(80f + w.x / WorldGrid.k_SizeX * (size - 160f), 180f + w.z / WorldGrid.k_SizeZ * (size - 360f));
            c.Text("ISLAND METRO", size * 0.5f, size - 70f, 52f, size - 120f, new Color(0.06f, 0.3f, 0.66f), 7f);
            Color[] lines = { new Color(0.85f, 0.15f, 0.15f), new Color(0.1f, 0.45f, 0.85f), new Color(0.1f, 0.6f, 0.3f), new Color(0.95f, 0.6f, 0.05f) };
            for (int t = 0; t < plan.City.Tunnels.Count; t++)
            {
                MetroTunnel tunnel = plan.City.Tunnels[t];
                Vector2 a = P(plan.City.Stations[tunnel.From].Surface), b = P(plan.City.Stations[tunnel.To].Surface);
                c.Line(a.x, a.y, b.x, b.y, lines[t % lines.Length], 14f);
            }
            foreach (MetroStation st in plan.City.Stations)
            {
                Vector2 p = P(st.Surface);
                c.Disc(p.x, p.y, 18f, new Color(0.1f, 0.1f, 0.12f));
                c.Disc(p.x, p.y, 11f, Color.white);
                c.Text(DistrictMap.DisplayName(st.District).ToUpperInvariant(), p.x, p.y - 38f, 20f, 300f, new Color(0.1f, 0.1f, 0.12f), 3f);
            }
            s_Map = Lit("M_MetroMap", Save("T_MetroMap", size, size, c.Pixels), 0.3f, 0.3f);
            return s_Map;
        }

        // ── Assets ───────────────────────────────────────────────────────────────

        static Texture2D Save(string name, int w, int h, Color32[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            string path = $"{k_Folder}/{name}.png";
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", path), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = Mathf.Max(w, h);
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, Texture2D texture, float glow, float smoothness)
        {
            string path = $"{k_Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smoothness);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", texture);
                m.SetColor("_EmissionColor", Color.white * glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── Drawing ──────────────────────────────────────────────────────────────

        /// <summary>RGBA pixels with anti aliased rectangles, discs, thick lines and stroke font text (origin bottom left).</summary>
        sealed class Canvas
        {
            public readonly Color32[] Pixels;
            readonly int m_W, m_H;
            RectInt m_Clip;

            /// <summary>Keeps discs, lines and text inside one cell of an atlas.</summary>
            public void Clip(int x0, int y0, int w, int h) => m_Clip = new RectInt(x0, y0, w, h);

            /// <summary>Uneven ageing: darkens a cell in soft patches and towards its edges.</summary>
            public void Age(int x0, int y0, int w, int h, float amount, float seed)
            {
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float patch = Mathf.PerlinNoise(seed + x * 0.012f, seed + y * 0.012f) * 0.7f + Mathf.PerlinNoise(seed + x * 0.06f, seed + y * 0.06f) * 0.3f;
                    float edge = 1f - Mathf.Clamp01(Mathf.Min(Mathf.Min(x, w - x), Mathf.Min(y, h - y)) / 40f);
                    int i = (y0 + y) * m_W + x0 + x;
                    Pixels[i] = Color.Lerp(Pixels[i], new Color(0.34f, 0.29f, 0.2f), amount * Mathf.Clamp01(patch * 0.8f + edge * 0.5f));
                }
            }

            public Canvas(int w, int h, Color fill)
            {
                m_W = w; m_H = h;
                Pixels = new Color32[w * h];
                Color32 f = fill;
                for (int i = 0; i < Pixels.Length; i++) Pixels[i] = f;
            }

            void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= m_W || y >= m_H || a <= 0f) return;
                int i = y * m_W + x;
                if (m_Clip.width > 0 && !m_Clip.Contains(new Vector2Int(x, y))) return;
                a *= c.a;
                c.a = 1f;
                Pixels[i] = Color.Lerp(Pixels[i], c, Mathf.Clamp01(a));
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c)
            {
                for (int y = Mathf.Max(0, (int)y0); y < Mathf.Min(m_H, (int)y1); y++)
                for (int x = Mathf.Max(0, (int)x0); x < Mathf.Min(m_W, (int)x1); x++)
                    Pixels[y * m_W + x] = c;
            }

            public void Disc(float cx, float cy, float r, Color c)
            {
                for (int y = (int)(cy - r - 1); y <= (int)(cy + r + 1); y++)
                for (int x = (int)(cx - r - 1); x <= (int)(cx + r + 1); x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    Blend(x, y, c, r - d + 0.5f);
                }
            }

            public void Line(float ax, float ay, float bx, float by, Color c, float width)
            {
                float h = width * 0.5f;
                var a = new Vector2(ax, ay);
                Vector2 ab = new Vector2(bx, by) - a;
                float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
                for (int y = (int)(Mathf.Min(ay, by) - h - 1); y <= (int)(Mathf.Max(ay, by) + h + 1); y++)
                for (int x = (int)(Mathf.Min(ax, bx) - h - 1); x <= (int)(Mathf.Max(ax, bx) + h + 1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float d = (p - (a + ab * t)).magnitude;
                    Blend(x, y, c, h - d + 0.5f);
                }
            }

            /// <summary>Centred text of the given cap height, squeezed to fit maxWidth.</summary>
            public void Text(string text, float cx, float cy, float height, float maxWidth, Color c, float stroke)
            {
                const float advance = 5.6f; // glyph 4 units wide plus spacing, cap height 6 units
                float scale = height / 6f;
                float width = (text.Length * advance - 1.6f) * scale;
                float sx = width > maxWidth ? maxWidth / width : 1f;
                float x = cx - width * sx * 0.5f, y = cy - height * 0.5f;
                foreach (char ch in text)
                {
                    if (StrokeFont.Glyphs.TryGetValue(char.ToUpperInvariant(ch), out string glyph))
                        foreach (string poly in glyph.Split('|'))
                        {
                            string[] pts = poly.Split(' ');
                            for (int k = 0; k < pts.Length - 1; k++)
                            {
                                Vector2 a = StrokeFont.Point(pts[k]), b = StrokeFont.Point(pts[k + 1]);
                                Line(x + a.x * scale * sx, y + a.y * scale, x + b.x * scale * sx, y + b.y * scale, c, stroke);
                            }
                        }
                    x += advance * scale * sx;
                }
            }
        }
    }

    /// <summary>Upper case stroke font on a 4 x 6 grid: polylines of digit pairs "xy", joined by spaces, split by |.</summary>
    static class StrokeFont
    {
        public static Vector2 Point(string xy) => new Vector2(xy[0] - '0', xy[1] - '0');

        public static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            { 'A', "00 26 40|12 32" }, { 'B', "00 06 36 45 44 33 03|33 42 41 30 00" }, { 'C', "41 30 10 01 05 16 36 45" },
            { 'D', "00 06 26 44 42 20 00" }, { 'E', "40 00 06 46|03 33" }, { 'F', "00 06 46|03 33" },
            { 'G', "45 36 16 05 01 10 30 41 43 23" }, { 'H', "00 06|40 46|03 43" }, { 'I', "10 30|20 26|16 36" },
            { 'J', "46 41 30 10 01" }, { 'K', "00 06|46 02|13 40" }, { 'L', "06 00 40" }, { 'M', "00 06 23 46 40" },
            { 'N', "00 06 40 46" }, { 'O', "10 01 05 16 36 45 41 30 10" }, { 'P', "00 06 36 45 44 33 03" },
            { 'Q', "10 01 05 16 36 45 41 30 10|22 40" }, { 'R', "00 06 36 45 44 33 03|23 40" },
            { 'S', "45 36 16 05 04 13 33 42 41 30 10 01" }, { 'T', "06 46|20 26" }, { 'U', "06 01 10 30 41 46" },
            { 'V', "06 20 46" }, { 'W', "06 10 23 30 46" }, { 'X', "00 46|06 40" }, { 'Y', "06 23 46|23 20" },
            { 'Z', "06 46 00 40" }, { '0', "10 01 05 16 36 45 41 30 10|14 32" }, { '1', "14 26 20|10 30" },
            { '2', "05 16 36 45 44 00 40" }, { '3', "05 16 36 45 44 33 13|33 42 41 30 10 01" }, { '4', "30 36 02 42" },
            { '5', "46 06 04 34 43 41 30 10 01" }, { '6', "45 36 16 05 01 10 30 41 42 33 03" }, { '7', "06 46 20" },
            { '8', "13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33" }, { '9', "01 10 30 41 45 36 16 05 04 13 43" },
            { '-', "13 33" }, { '.', "20 21" }, { '\'', "25 26" }, { '/', "00 46" }, { '&', "40 05 16 26 35 01 10 20 42" },
        };
    }
}
