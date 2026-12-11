using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Generated artwork for the city (D-147): sign boards with lettering (shops, metro, streets, places), product
    /// packaging (256 designs on one atlas), advertising posters and the metro network map. Letters come from a
    /// small stroke font drawn with anti aliasing, so no font package is needed. All names are generic placeholder
    /// signage, not story content. Deterministic.
    /// </summary>
    public static class SignArt
    {
        const string k_Folder = "Assets/_Game/Art/World/Signs";
        const int k_SignSize = 4096, k_SignW = 512, k_SignH = 64;           // 8 x 64 = 512 boards
        const int k_ProductSize = 2048, k_ProductCell = 128;                // 16 x 16 designs
        const int k_PosterW = 512, k_PosterH = 1024;                        // 4 x 2 posters on 2048 x 2048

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
        static readonly string[] k_Misc = { "METRO", "EXIT", "WAY OUT", "TICKETS", "NO ENTRY", "PLATFORM", "BUS STOP", "PARKING", "PLAYGROUND", "CITY PARK", "PLAZA", "TAXI", "STOP", "ISLAND METRO" };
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
        };

        static readonly Dictionary<string, int> s_Boards = new Dictionary<string, int>();
        static Material s_Signs, s_Products, s_Posters, s_Map;
        static Rect s_Solid;

        public static Material SignMaterial { get { Ensure(); return s_Signs; } }
        public static Material ProductMaterial { get { Ensure(); return s_Products; } }
        public static Material PosterMaterial { get { Ensure(); return s_Posters; } }

        /// <summary>The metro network map (built by BuildMap first).</summary>
        public static Material MapMaterial => s_Map;

        /// <summary>UV rect of the board with this text (upper case). Unknown text falls back to the first board.</summary>
        public static Rect Board(string text)
        {
            Ensure();
            return s_Boards.TryGetValue(text.ToUpperInvariant(), out int i) ? BoardRect(i) : BoardRect(0);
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

        public static Rect Poster(int i)
        {
            i = ((i % 8) + 8) % 8;
            return new Rect((i % 4) * 0.25f, (i / 4) * 0.5f, 0.25f, 0.5f);
        }

        static Rect BoardRect(int i)
        {
            int cols = k_SignSize / k_SignW;
            return new Rect((i % cols) * k_SignW / (float)k_SignSize, (i / cols) * k_SignH / (float)k_SignSize, k_SignW / (float)k_SignSize, k_SignH / (float)k_SignSize);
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
                    if (texts.Count < (k_SignSize / k_SignW) * (k_SignSize / k_SignH)) Add(e.Name);
            return texts;
        }

        static void Ensure()
        {
            if (s_Signs != null && s_Products != null && s_Posters != null) return;
            Directory.CreateDirectory(k_Folder);
            List<string> texts = Texts();
            s_Boards.Clear();
            for (int i = 0; i < texts.Count; i++) s_Boards[texts[i]] = i;
            s_Signs = Lit("M_Signs", Save("T_Signs", k_SignSize, k_SignSize, DrawSigns(texts)), 0.55f, 0.25f);
            s_Products = Lit("M_Products", Save("T_Products", k_ProductSize, k_ProductSize, DrawProducts()), 0f, 0.45f);
            s_Posters = Lit("M_Posters", Save("T_Posters", 2048, 2048, DrawPosters()), 0.35f, 0.5f);
        }

        // ── Boards ───────────────────────────────────────────────────────────────

        static Color32[] DrawSigns(List<string> texts)
        {
            var c = new Canvas(k_SignSize, k_SignSize, new Color32(30, 30, 32, 255));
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
            if (text == "NO ENTRY" || text == "STOP") return (new Color(0.75f, 0.08f, 0.08f), Color.white);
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
            var c = new Canvas(2048, 2048, Color.white);
            for (int i = 0; i < 8; i++)
            {
                int x0 = (i % 4) * k_PosterW, y0 = (i / 4) * k_PosterH;
                var rng = new System.Random(4242 + i);
                Color top = Color.HSVToRGB((float)rng.NextDouble(), 0.7f, 0.85f), bottom = Color.HSVToRGB((float)rng.NextDouble(), 0.6f, 0.35f);
                for (int y = 0; y < k_PosterH; y++) c.Rect(x0, y0 + y, x0 + k_PosterW, y0 + y + 1, Color.Lerp(bottom, top, y / (float)k_PosterH));
                Color art = Color.HSVToRGB((float)rng.NextDouble(), 0.5f, 1f);
                switch (i % 4)
                {
                    case 0: c.Disc(x0 + 256f, y0 + 560f, 170f, art); c.Disc(x0 + 256f, y0 + 560f, 110f, Color.Lerp(art, Color.white, 0.6f)); break;
                    case 1: c.Line(x0 + 80f, y0 + 480f, x0 + 440f, y0 + 700f, art, 40f); c.Line(x0 + 230f, y0 + 600f, x0 + 300f, y0 + 460f, art, 30f); break;
                    case 2: for (int k = 0; k < 5; k++) c.Line(x0, y0 + 420f + k * 60f, x0 + 512f, y0 + 460f + k * 60f, Color.Lerp(art, Color.white, k * 0.15f), 26f); break;
                    default: c.Rect(x0 + 160f, y0 + 380f, x0 + 352f, y0 + 760f, new Color(0.1f, 0.1f, 0.12f)); c.Rect(x0 + 172f, y0 + 400f, x0 + 340f, y0 + 740f, art); break;
                }
                c.Text(k_Posters[i].title, x0 + 256f, y0 + 880f, 64f, 470f, Color.white, 9f);
                c.Text(k_Posters[i].line, x0 + 256f, y0 + 230f, 34f, 440f, Color.white, 5f);
                c.Rect(x0 + 40f, y0 + 120f, x0 + 472f, y0 + 126f, Color.white);
            }
            return c.Pixels;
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
