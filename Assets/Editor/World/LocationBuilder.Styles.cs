using System.Collections.Generic;
using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// The six architectures of the city (Owner, D-152). A lot's variant picks one, so every kind of building stands in
    /// the city in six different looks: walls, windows, roof and the dressing on its faces.
    /// Dressing keeps x -2.2 to 4.2 of the front free up to 3 m: that is where the doors stand.
    /// </summary>
    public static partial class LocationBuilder
    {
        enum Arch { Modern, ArtDeco, Mediterranean, Colonial, Tropical, Glass }

        struct Look
        {
            public Arch Style;
            public Material Wall, Frame, Accent, RoofMaterial;
            public BuildingKit.Roof Roof;
            public float Pitch, WindowWidth, WindowHeight, Sill;
            public bool Ribbon;
            public bool Flat => Roof == BuildingKit.Roof.Flat;
        }

        /// <summary>The look of a library building. Tall ones always have flat roofs.</summary>
        static Look LookOf(LotKind kind, int variant)
        {
            var style = (Arch)(variant % CityPlanner.k_Variants);
            bool tall = kind == LotKind.Tower || kind == LotKind.Office;
            // Every kind starts at another shade, so neighbours of one style still differ.
            Color Shade(params Color[] colours) => colours[((int)kind + variant) % colours.Length];
            Material Wall(Color c) => M.Plaster($"{(int)(c.r * 100)}_{(int)(c.g * 100)}_{(int)(c.b * 100)}", c);
            Look k;
            switch (style)
            {
                case Arch.ArtDeco:
                    k = new Look
                    {
                        Wall = Wall(Shade(new Color(0.98f, 0.82f, 0.78f), new Color(0.75f, 0.9f, 0.86f), new Color(0.98f, 0.93f, 0.76f), new Color(0.78f, 0.84f, 0.96f))),
                        Frame = M.WhitePaint, Accent = M.Plain("M_B_DecoTeal", new Color(0.1f, 0.48f, 0.5f), 0.35f), WindowWidth = 2f, WindowHeight = 1.5f, Sill = 0.9f,
                    };
                    break;
                case Arch.Mediterranean:
                    k = new Look
                    {
                        Wall = Wall(Shade(new Color(0.96f, 0.78f, 0.55f), new Color(0.9f, 0.62f, 0.46f), new Color(0.97f, 0.9f, 0.76f))),
                        Frame = M.Trim, Accent = M.Plain("M_B_ShutterGreen", new Color(0.14f, 0.32f, 0.26f), 0.25f), WindowWidth = 1.2f, WindowHeight = 1.7f, Sill = 0.8f,
                        Roof = BuildingKit.Roof.Hip, RoofMaterial = M.ClayTiles, Pitch = 0.42f,
                    };
                    break;
                case Arch.Colonial:
                    k = new Look
                    {
                        Wall = kind == LotKind.House || kind == LotKind.Villa ? M.WhitePlanks : Wall(Shade(new Color(0.96f, 0.96f, 0.93f), new Color(0.86f, 0.91f, 0.93f), new Color(0.95f, 0.91f, 0.82f))),
                        Frame = M.WhitePaint, Accent = M.Plain("M_B_ColonialBlue", new Color(0.12f, 0.2f, 0.34f), 0.3f), WindowWidth = 1.3f, WindowHeight = 1.8f, Sill = 0.7f,
                        Roof = BuildingKit.Roof.Gable, RoofMaterial = M.GreyTiles, Pitch = 0.6f,
                    };
                    break;
                case Arch.Tropical:
                    k = new Look
                    {
                        Wall = kind == LotKind.House ? M.Deck : Wall(Shade(new Color(0.93f, 0.88f, 0.78f), new Color(0.82f, 0.86f, 0.74f), new Color(0.96f, 0.94f, 0.88f))),
                        Frame = M.Wood, Accent = M.Wood, WindowWidth = 2.2f, WindowHeight = 2f, Sill = 0.5f,
                        Roof = BuildingKit.Roof.Hip, RoofMaterial = M.Plain("M_B_Thatch", new Color(0.46f, 0.36f, 0.22f), 0.05f), Pitch = 0.7f,
                    };
                    break;
                case Arch.Glass:
                    k = new Look { Wall = M.DarkTrim, Frame = M.Steel, Accent = M.Steel, WindowWidth = 2.8f, WindowHeight = 2.6f, Sill = 0.25f, Ribbon = true };
                    break;
                default:
                    k = new Look { Wall = Shade(Color.white, Color.black) == Color.white ? M.Stucco : M.Concrete, Frame = M.DarkTrim, Accent = M.Wood, WindowWidth = 2.4f, WindowHeight = 2f, Sill = 0.5f, Ribbon = true };
                    break;
            }
            k.Style = style;
            if (tall) k.Roof = BuildingKit.Roof.Flat;
            k.RoofMaterial = k.Roof == BuildingKit.Roof.Flat ? M.RoofFlat : k.RoofMaterial;
            return k;
        }

        /// <summary>A furnished block in a look.</summary>
        static void Styled(string name, Look k, float w, float d, int floors, float floorHeight, RoomKind room, float spacing = 3.2f, bool shop = false)
        {
            float window = Mathf.Min(k.WindowHeight, floorHeight - k.Sill - 0.5f);
            Building(name, Vector3.zero, 0f, w, d, F(k.Wall, floors, floorHeight, spacing, k.WindowWidth, window, k.Sill, k.Frame, ribbon: k.Ribbon, shopfront: shop),
                k.Roof, k.RoofMaterial, k.Pitch, kind: room);
            Dress(k, w, d, floors, floorHeight, spacing, porch: !shop);
        }

        /// <summary>What makes a style more than a paint colour: frames, crowns, shutters, columns, screens and fins.</summary>
        static void Dress(Look k, float w, float d, int floors, float fh, float spacing, bool porch)
        {
            var kit = new BuildingKit();
            float front = -d * 0.5f, hw = w * 0.5f, top = floors * fh;
            int bays = Mathf.Max(1, Mathf.RoundToInt(w / spacing));
            float bay = w / bays, window = Mathf.Min(k.WindowHeight, fh - k.Sill - 0.5f);
            switch (k.Style)
            {
                case Arch.Modern: // a white frame hung round the upper floors of one half, timber on the other corner
                {
                    if (floors > 1)
                    {
                        float x0 = -hw - 0.12f, x1 = -hw + w * 0.46f, y0 = fh - 0.1f, y1 = top + 0.5f;
                        foreach (float y in new[] { y0, y1 }) kit.Box(M.WhitePaint, new Vector3((x0 + x1) * 0.5f, y, front - 0.3f), new Vector3(x1 - x0, 0.3f, 0.7f), bottom: true);
                        foreach (float x in new[] { x0 + 0.15f, x1 - 0.15f }) kit.Box(M.WhitePaint, new Vector3(x, y0 + 0.3f, front - 0.3f), new Vector3(0.3f, y1 - y0 - 0.3f, 0.7f), top: false);
                    }
                    for (float x = hw - 0.1f; x > hw - Mathf.Min(2.4f, w * 0.14f); x -= 0.2f) kit.Box(k.Accent, new Vector3(x, 0f, front - 0.08f), new Vector3(0.09f, top, 0.14f));
                    break;
                }
                case Arch.ArtDeco: // speed lines, a stepped centre crown with a mast, rounded corner towers
                {
                    for (int f = 1; f <= floors; f++)
                        for (int s = 0; s < 3; s++)
                        {
                            float y = f * fh - 0.45f - s * 0.16f;
                            kit.Box(k.Accent, new Vector3(0f, y, front - 0.05f), new Vector3(w + 0.1f, 0.06f, 0.1f), bottom: true);
                            foreach (float x in new[] { -hw - 0.05f, hw + 0.05f }) kit.Box(k.Accent, new Vector3(x, y, 0f), new Vector3(0.1f, 0.06f, d), bottom: true);
                        }
                    float y0 = floors > 1 ? fh : top;
                    (float width, float rise)[] steps = { (w * 0.4f, 1.3f), (w * 0.27f, 2.3f), (w * 0.14f, 3.2f) };
                    for (int s = 0; s < steps.Length; s++) kit.Box(k.Wall, new Vector3(0f, top, front + 0.45f - s * 0.12f), new Vector3(steps[s].width, steps[s].rise, 0.7f));
                    foreach (float x in new[] { -0.2f, 0f, 0.2f }) if (top > y0) kit.Box(M.WhitePaint, new Vector3(x * w, y0 + 0.4f, front - 0.16f), new Vector3(0.28f, top - y0 + 0.7f, 0.3f), bottom: true);
                    kit.Cylinder(M.Steel, new Vector3(0f, top + 3.2f, front + 0.3f), 0.07f, 3f, 8);
                    foreach (float x in new[] { -hw, hw }) kit.Cylinder(k.Wall, new Vector3(x, 0f, front), 0.55f, top + 1.2f, 14);
                    break;
                }
                case Arch.Mediterranean: // shutters, corner stones, a cornice and a round arch over the door
                {
                    for (int f = porch ? 0 : 1; f < floors; f++)
                        for (int i = 0; i < bays; i++)
                        {
                            if (f == 0 && i == bays / 2) continue;
                            float cx = -hw + (i + 0.5f) * bay, half = Mathf.Min(k.WindowWidth, bay - 0.5f) * 0.5f, y = f * fh + k.Sill;
                            float leaf = Mathf.Min(0.5f, (bay - half * 2f) * 0.5f - 0.04f);
                            foreach (float s in new[] { -1f, 1f }) kit.Box(k.Accent, new Vector3(cx + s * (half + leaf * 0.5f), y, front - 0.04f), new Vector3(leaf, window, 0.06f), bottom: true);
                        }
                    for (float y = 0f; y < top - 0.4f; y += 0.8f)
                        foreach (float x in new[] { -hw, hw }) kit.Box(M.Trim, new Vector3(x - Mathf.Sign(x) * 0.2f, y, front - 0.03f), new Vector3((int)(y / 0.8f) % 2 == 0 ? 0.7f : 0.5f, 0.62f, 0.12f), bottom: true);
                    if (!k.Flat) break;
                    kit.Box(M.Trim, new Vector3(0f, top - 0.2f, 0f), new Vector3(w + 0.7f, 0.3f, d + 0.7f), bottom: true); // cornice with a tiled lip
                    kit.Box(M.ClayTiles, new Vector3(0f, top + 0.9f, 0f), new Vector3(w + 0.5f, 0.14f, 0.5f), bottom: true);
                    break;
                }
                case Arch.Colonial: // a two storey gallery on columns, or flat pilasters where a shop needs its front
                {
                    float y1 = Mathf.Min(floors, 2) * fh;
                    var xs = new List<float>();
                    int n = Mathf.Max(3, Mathf.RoundToInt(w / 3.4f));
                    for (int i = 0; i <= n; i++)
                    {
                        float x = -hw + 0.3f + i * (w - 0.6f) / n;
                        if (x < -2.3f || x > 4.3f) xs.Add(x);
                    }
                    if (!porch || top > 14f)
                    {
                        foreach (float x in xs) kit.Box(M.WhitePaint, new Vector3(x, porch ? 0f : fh, front - 0.1f), new Vector3(0.45f, top - (porch ? 0f : fh), 0.22f), bottom: true);
                        kit.Box(M.WhitePaint, new Vector3(0f, top - 0.5f, front - 0.2f), new Vector3(w + 0.4f, 0.5f, 0.45f), bottom: true);
                        break;
                    }
                    float z = front - 2.1f;
                    foreach (float x in xs)
                    {
                        kit.Box(M.WhitePaint, new Vector3(x, 0f, z), new Vector3(0.5f, 0.3f, 0.5f));
                        kit.Cylinder(M.WhitePaint, new Vector3(x, 0.3f, z), 0.19f, y1 - 0.3f, 12, 0.16f);
                    }
                    kit.Box(M.WhitePaint, new Vector3(0f, y1, front - 1.2f), new Vector3(w, 0.35f, 2.4f), bottom: true);
                    if (floors > 1)
                    {
                        kit.Box(M.Deck, new Vector3(0f, fh - 0.2f, front - 1.1f), new Vector3(w, 0.2f, 2.2f), bottom: true);
                        foreach (float y in new[] { 0.1f, 0.9f }) kit.Box(M.WhitePaint, new Vector3(0f, fh + y, z), new Vector3(w, 0.08f, 0.08f), bottom: true);
                        for (float x = -hw + 0.15f; x < hw; x += 0.3f) kit.Box(M.WhitePaint, new Vector3(x, fh, z), new Vector3(0.05f, 0.9f, 0.05f));
                    }
                    break;
                }
                case Arch.Tropical: // slatted sun screens between the windows, roof struts, hanging green
                {
                    Material green = M.Plain("M_B_Hedge", new Color(0.18f, 0.36f, 0.14f), 0.1f);
                    for (int f = porch ? 0 : 1; f < floors; f++)
                        for (int i = 0; i < bays; i++)
                        {
                            if (f == 0 && i == bays / 2) continue;
                            float cx = -hw + (i + 0.5f) * bay, width = Mathf.Min(k.WindowWidth, bay - 0.5f), y = f * fh + k.Sill;
                            for (int s = 0; s < 3; s++) kit.Box(M.Wood, new Vector3(cx, y + window - 0.15f - s * 0.22f, front - 0.22f - s * 0.06f), new Vector3(width + 0.3f, 0.04f, 0.3f), bottom: true);
                            if (f == 0) continue;
                            kit.Box(M.Wood, new Vector3(cx, y - 0.32f, front - 0.22f), new Vector3(width, 0.28f, 0.4f), bottom: true);
                            kit.Box(green, new Vector3(cx, y - 0.04f, front - 0.22f), new Vector3(width - 0.1f, 0.25f, 0.46f));
                        }
                    for (int i = 0; i <= bays; i++) kit.Box(M.Wood, new Vector3(Mathf.Clamp(-hw + i * bay, -hw + 0.1f, hw - 0.1f), fh, front - 0.1f), new Vector3(0.2f, Mathf.Max(0.1f, top - fh), 0.2f), bottom: true);
                    if (!k.Flat) break;
                    for (int i = 0; i < 7; i++) kit.Box(M.Wood, new Vector3(0f, top + 2.7f, front + 0.8f + i * 1f), new Vector3(w * 0.8f, 0.14f, 0.1f), bottom: true); // roof pergola
                    foreach (float x in new[] { -w * 0.38f, w * 0.38f }) foreach (float z in new[] { front + 0.8f, front + 6.8f }) kit.Box(M.Wood, new Vector3(x, top, z), new Vector3(0.18f, 2.7f, 0.18f));
                    break;
                }
                default: // steel grid over the glass and a line of light at every other floor
                {
                    Material light = Emissive("M_B_FacadeLight", new Color(0.35f, 0.75f, 1f), 1.6f);
                    for (int i = 0; i <= bays * 2; i++) kit.Box(M.Steel, new Vector3(-hw + i * bay * 0.5f, fh, front - 0.14f), new Vector3(0.07f, Mathf.Max(0.1f, top - fh + 0.6f), 0.26f), bottom: true);
                    for (int f = 1; f <= floors; f += 2) kit.Box(light, new Vector3(0f, f * fh - 0.03f, front - 0.3f), new Vector3(w + 0.1f, 0.05f, 0.05f), bottom: true);
                    if (k.Flat && floors > 3) // slanted glass crown
                    {
                        kit.Push(new Vector3(0f, top, 0f));
                        Vector3 a = new Vector3(-hw * 0.8f, 0f, front * 0.8f), b = new Vector3(hw * 0.8f, 0f, front * 0.8f), c = new Vector3(hw * 0.8f, 0f, -front * 0.8f), e = new Vector3(-hw * 0.8f, 0f, -front * 0.8f);
                        Vector3 lo = Vector3.up * 1.2f, hi = Vector3.up * 5f;
                        kit.Quad(M.Glass, a, b, b + lo, a + lo);
                        kit.Quad(M.Glass, c, e, e + hi, c + hi);
                        kit.Quad(M.Glass, a + lo, b + lo, c + hi, e + hi);
                        kit.Quad(M.Glass, b, c, c + hi, b + lo);
                        kit.Quad(M.Glass, e, a, a + lo, e + hi);
                        kit.Pop();
                    }
                    break;
                }
            }
            Save(kit, "Dressing", Vector3.zero);
        }

        /// <summary>What a tower ends in against the sky, by style.</summary>
        static void Crown(Look k, float w, float d, float top)
        {
            var kit = new BuildingKit();
            switch (k.Style)
            {
                case Arch.ArtDeco:
                    for (int i = 0; i < 4; i++) kit.Box(k.Wall, new Vector3(0f, top + i * 2.6f, 0f), new Vector3(w * (0.8f - i * 0.17f), 2.6f, d * (0.8f - i * 0.17f)));
                    kit.Lathe(M.Steel, new Vector3(0f, top + 10.4f, 0f), new[] { new Vector2(0.9f, 0f), new Vector2(0.3f, 4f), new Vector2(0.02f, 11f) }, 10, false);
                    break;
                case Arch.Mediterranean:
                    kit.Box(k.Wall, new Vector3(0f, top, 0f), new Vector3(w * 0.6f, 4f, d * 0.6f));
                    kit.Lathe(M.ClayTiles, new Vector3(0f, top + 4f, 0f), new[] { new Vector2(Mathf.Min(w, d) * 0.5f, -0.4f), new Vector2(0.05f, 5f) }, 4);
                    break;
                case Arch.Colonial:
                    kit.Cylinder(k.Wall, new Vector3(0f, top, 0f), 5f, 3.2f, 24);
                    for (int i = 0; i < 12; i++) kit.Cylinder(M.WhitePaint, new Vector3(Mathf.Cos(i / 6f * Mathf.PI) * 4.4f, top + 3.2f, Mathf.Sin(i / 6f * Mathf.PI) * 4.4f), 0.22f, 2.6f, 8);
                    kit.Cylinder(M.WhitePaint, new Vector3(0f, top + 5.8f, 0f), 5f, 0.4f, 24);
                    kit.Dome(k.Accent, new Vector3(0f, top + 6.2f, 0f), 4.6f, 4.4f, 24);
                    break;
                case Arch.Tropical:
                    kit.Box(M.Glass, new Vector3(0f, top, 0f), new Vector3(w * 0.6f, 3f, d * 0.6f));
                    kit.Box(M.Wood, new Vector3(0f, top + 3f, 0f), new Vector3(w * 0.85f, 0.35f, d * 0.85f), bottom: true);
                    break;
                case Arch.Glass: return; // the slanted glass crown of its dressing
                default:
                    kit.Box(M.Glass, new Vector3(0f, top, 0f), new Vector3(w * 0.7f, 4f, d * 0.7f));
                    kit.Box(M.WhitePaint, new Vector3(0f, top + 4f, 0f), new Vector3(w * 0.8f, 0.35f, d * 0.8f), bottom: true);
                    kit.Cylinder(M.Steel, new Vector3(w * 0.2f, top + 4.3f, 0f), 0.12f, 9f, 8);
                    break;
            }
            Save(kit, "Crown", Vector3.zero, 0f, collider: false);
        }

        /// <summary>Moves everything built so far on this lot, for houses that stand at the front of a deep garden.</summary>
        static void Shift(float z)
        {
            foreach (Transform t in s_Root) t.localPosition += new Vector3(0f, 0f, z);
        }

        /// <summary>A round planter for a garden tree on paved ground.</summary>
        static void TreePots(params Vector3[] points)
        {
            var kit = new BuildingKit();
            foreach (Vector3 p in points)
            {
                kit.Cylinder(M.Concrete, p + Vector3.down * 0.3f, 0.85f, 0.75f, 16);
                kit.Cylinder(Soil, p + Vector3.up * 0.44f, 0.72f, 0.02f, 16);
            }
            kit.SolidMesh = true;
            Save(kit, "TreePots", Vector3.zero);
            for (int i = 0; i < points.Length; i++) points[i] += Vector3.up * 0.4f;
            Palms(points);
        }

        /// <summary>Bare reddish earth, the same photo texture as the terrain's laterite layer.</summary>
        static Material Soil
        {
            get
            {
                Material m = M.Plain("M_B_Soil", new Color(0.95f, 0.9f, 0.85f), 0.05f);
                m.SetTexture("_BaseMap", NatureAssets.Texture("Assets/_Game/Art/World/Terrain/red_laterite_soil_stones/red_laterite_soil_stones_diff_2k.jpg", false, false, 2048));
                m.SetTextureScale("_BaseMap", Vector2.one / 4f);
                return m;
            }
        }
    }
}
