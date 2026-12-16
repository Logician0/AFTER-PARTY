using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>Shared building materials (Poly Haven CC0 photo textures, tinted; plain colours for glass, trim and paint).</summary>
    public static class BuildingMaterials
    {
        const string k_Folder = "Assets/_Game/Art/World/Buildings/Materials";
        const string k_Textures = "Assets/_Game/Art/World/Buildings";
        static readonly Dictionary<string, Material> s_Cache = new Dictionary<string, Material>();

        /// <summary>Photo textured URP Lit material; tile is the texture's size in metres on the building.</summary>
        public static Material Textured(string name, string texture, Color tint, float tile, float smoothness = 0.1f, int resolution = 1024)
        {
            Material material = Load(name);
            string res = resolution >= 2048 ? "2k" : "1k";
            material.SetTexture("_BaseMap", NatureAssets.Texture($"{k_Textures}/{texture}/{texture}_diff_{res}.jpg", false, false, resolution));
            material.SetTexture("_BumpMap", NatureAssets.Texture($"{k_Textures}/{texture}/{texture}_nor_gl_{res}.jpg", true, false, resolution));
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", Vector2.one / tile);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Untextured URP Lit material (white base map, D-121).</summary>
        public static Material Plain(string name, Color color, float smoothness = 0.2f, float metallic = 0f)
        {
            Material material = Load(name);
            material.SetTexture("_BaseMap", EditorTextures.White());
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Alpha blended surface (window glass you can see through).</summary>
        static Material Transparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Load(string name)
        {
            if (s_Cache.TryGetValue(name, out Material cached) && cached != null) return cached;
            Directory.CreateDirectory(k_Folder);
            string path = $"{k_Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.enableInstancing = true;
            s_Cache[name] = material;
            return material;
        }

        // The palette used by the locations.
        public static Material Stucco => Textured("M_B_Stucco", "white_stucco", new Color(0.96f, 0.94f, 0.9f), 3f);
        public static Material Plaster(string name, Color tint) => Textured("M_B_Plaster_" + name, "painted_plaster_wall", tint, 3f);
        public static Material WornPlaster => Textured("M_B_WornPlaster", "red_plaster_weathered", Color.white, 3f);
        public static Material Concrete => Textured("M_B_Concrete", "painted_plaster_wall", new Color(0.86f, 0.87f, 0.88f), 4f);
        public static Material DarkConcrete => Textured("M_B_DarkConcrete", "painted_plaster_wall", new Color(0.52f, 0.53f, 0.55f), 4f);
        public static Material Corrugated => Textured("M_B_Corrugated", "corrugated_iron_02", new Color(0.9f, 0.92f, 0.95f), 2.5f, 0.35f);
        public static Material RustyIron => Textured("M_B_RustyIron", "rusty_corrugated_iron", Color.white, 2.5f, 0.25f);
        public static Material ClayTiles => Textured("M_B_ClayTiles", "clay_roof_tiles", Color.white, 2.5f);
        public static Material GreyTiles => Textured("M_B_GreyTiles", "grey_roof_tiles", Color.white, 2.5f);
        public static Material WhitePlanks => Textured("M_B_WhitePlanks", "distressed_painted_planks", new Color(1.25f, 1.2f, 1.15f), 2.5f);
        public static Material RedPlanks => Textured("M_B_RedPlanks", "distressed_painted_planks", new Color(1.3f, 0.42f, 0.36f), 2.5f);
        public static Material Deck => Textured("M_B_Deck", "brown_planks_05", new Color(0.85f, 0.72f, 0.58f), 2.5f);
        public static Material RustyMetal => Textured("M_B_RustyMetal", "rusty_metal_02", Color.white, 3f, 0.3f);
        public static Material Glass => Transparent(Plain("M_B_Glass", new Color(0.16f, 0.26f, 0.3f, 0.35f), 0.95f, 0.2f));
        /// <summary>The same windows seen from further off or with nobody near: dark, reflecting, nothing behind them drawn (D-157).</summary>
        public static Material ShutGlass => Plain("M_B_GlassShut", new Color(0.075f, 0.105f, 0.12f), 0.93f, 0.25f);
        public static Material Trim => Plain("M_B_Trim", new Color(0.9f, 0.9f, 0.88f), 0.3f);
        public static Material DarkTrim => Plain("M_B_DarkTrim", new Color(0.16f, 0.17f, 0.18f), 0.35f);
        public static Material Door => Plain("M_B_Door", new Color(0.3f, 0.2f, 0.13f), 0.25f);
        public static Material RoofFlat => Textured("M_B_RoofFlat", "concrete_wall_008", new Color(0.62f, 0.64f, 0.68f), 4f);
        public static Material Steel => Plain("M_B_Steel", new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.7f);
        public static Material RedPaint => Plain("M_B_RedPaint", new Color(0.72f, 0.1f, 0.08f), 0.3f);
        public static Material WhitePaint => Plain("M_B_WhitePaint", new Color(0.95f, 0.95f, 0.93f), 0.3f);
        public static Material YellowPaint => Plain("M_B_YellowPaint", new Color(0.95f, 0.75f, 0.1f), 0.3f);
        public static Material Canvas => Plain("M_B_Canvas", new Color(0.36f, 0.4f, 0.27f), 0.1f);
        public static Material WhiteCanvas => Plain("M_B_WhiteCanvas", new Color(0.92f, 0.9f, 0.85f), 0.1f);
        public static Material Awning => Plain("M_B_Awning", new Color(0.62f, 0.16f, 0.14f), 0.1f);
        /// <summary>Rippling, reflecting water like the lake's, clear turquoise, for pools and fountains (D-158).</summary>
        public static Material PoolWater => WorldBuilder.WaterMaterial("Assets/_Game/Data/World/Water/M_Pool.mat", null, new Color(0.12f, 0.55f, 0.62f, 0.93f), WorldBuilder.WaterNormal(), 1.2f);
        public static Material Hull => Plain("M_B_Hull", new Color(0.95f, 0.95f, 0.96f), 0.7f);

        // Interiors.
        public static Material InteriorWall => Textured("M_B_InteriorWall", "white_plaster_02", new Color(1f, 0.98f, 0.93f), 3f);
        public static Material Ceiling => Plain("M_B_Ceiling", new Color(1f, 0.99f, 0.96f), 0.1f);
        public static Material WoodFloor => Textured("M_B_WoodFloor", "laminate_floor_02", Color.white, 2f, 0.35f);
        public static Material OldWoodFloor => Textured("M_B_OldWoodFloor", "wood_floor_worn", Color.white, 2f, 0.25f);
        public static Material FloorTile => Textured("M_B_FloorTile", "floor_tiles_06", Color.white, 2f, 0.45f);
        public static Material Linoleum => Textured("M_B_Linoleum", "old_linoleum_flooring_01", Color.white, 2f, 0.4f);
        public static Material WornConcrete => Textured("M_B_WornConcrete", "worn_concrete_floor", Color.white, 3f, 0.2f);
        public static Material Wood => Textured("M_B_Wood", "brown_planks_05", new Color(0.55f, 0.38f, 0.25f), 1.5f, 0.3f);
        public static Material Mattress => Plain("M_B_Mattress", new Color(0.93f, 0.93f, 0.9f), 0.1f);
        public static Material Fabric(Color color) => Plain($"M_B_Fabric_{(int)(color.r * 100)}_{(int)(color.g * 100)}_{(int)(color.b * 100)}", color, 0.08f);
        public static Material Hay => Plain("M_B_Hay", new Color(0.78f, 0.66f, 0.32f), 0.05f);
        public static Material Cardboard => Plain("M_B_Cardboard", new Color(0.62f, 0.47f, 0.3f), 0.1f);
    }

    /// <summary>
    /// Builds one combined mesh per building from parts (boxes, walls with window openings, roofs, lathed shapes),
    /// one submesh per material, UVs in metres so photo textures keep their real size. Parts are placed through a
    /// transform stack so a building can be assembled in its own frame. Used by LocationBuilder (D-126).
    /// </summary>
    public sealed partial class BuildingKit
    {
        readonly List<Vector3> m_Vertices = new List<Vector3>();
        readonly List<Vector3> m_Normals = new List<Vector3>();
        readonly List<Vector2> m_Uvs = new List<Vector2>();
        readonly List<Material> m_Materials = new List<Material>();
        readonly List<List<int>> m_Triangles = new List<List<int>>();
        Matrix4x4 m_Matrix = Matrix4x4.identity;
        readonly Stack<Matrix4x4> m_Stack = new Stack<Matrix4x4>();

        /// <summary>Moves and turns the following parts (yaw in degrees) until Pop.</summary>
        public void Push(Vector3 position, float yaw = 0f)
        {
            m_Stack.Push(m_Matrix);
            m_Matrix = m_Matrix * Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        }

        /// <summary>As Push with any rotation (things lying on their side).</summary>
        public void PushTurned(Vector3 position, Quaternion rotation)
        {
            m_Stack.Push(m_Matrix);
            m_Matrix = m_Matrix * Matrix4x4.TRS(position, rotation, Vector3.one);
        }

        public void Pop() => m_Matrix = m_Stack.Pop();

        List<int> Sub(Material material)
        {
            int index = m_Materials.IndexOf(material);
            if (index >= 0) return m_Triangles[index];
            m_Materials.Add(material);
            m_Triangles.Add(new List<int>());
            return m_Triangles[m_Triangles.Count - 1];
        }

        /// <summary>Quad a, b, c, d (counter clockwise seen from the front). UVs: u along a to b, v along a to d, in metres.</summary>
        public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0 = 0f, float v0 = 0f)
        {
            Vector3 wa = m_Matrix.MultiplyPoint3x4(a), wb = m_Matrix.MultiplyPoint3x4(b), wc = m_Matrix.MultiplyPoint3x4(c), wd = m_Matrix.MultiplyPoint3x4(d);
            Vector3 n = Vector3.Cross(wd - wa, wb - wa).normalized;
            if (n.sqrMagnitude < 0.5f) n = Vector3.Cross(wc - wb, wa - wb).normalized;
            Vector3 uAxis = (wb - wa).normalized, vAxis = Vector3.Cross(uAxis, n).normalized;
            List<int> tris = Sub(material);
            int first = m_Vertices.Count;
            foreach (Vector3 p in new[] { wa, wb, wc, wd })
            {
                m_Vertices.Add(p);
                m_Normals.Add(n);
                m_Uvs.Add(new Vector2(u0 + Vector3.Dot(p - wa, uAxis), v0 + Vector3.Dot(p - wa, vAxis)));
            }
            tris.AddRange(new[] { first, first + 3, first + 2, first, first + 2, first + 1 });
        }

        public void Triangle(Material material, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 wa = m_Matrix.MultiplyPoint3x4(a), wb = m_Matrix.MultiplyPoint3x4(b), wc = m_Matrix.MultiplyPoint3x4(c);
            Vector3 n = Vector3.Cross(wc - wa, wb - wa).normalized;
            Vector3 uAxis = (wb - wa).normalized, vAxis = Vector3.Cross(uAxis, n);
            List<int> tris = Sub(material);
            int first = m_Vertices.Count;
            foreach (Vector3 p in new[] { wa, wb, wc })
            {
                m_Vertices.Add(p);
                m_Normals.Add(n);
                m_Uvs.Add(new Vector2(Vector3.Dot(p - wa, uAxis), Vector3.Dot(p - wa, vAxis)));
            }
            tris.AddRange(new[] { first, first + 2, first + 1 });
        }

        /// <summary>Axis aligned box (in the current frame) from its bottom centre.</summary>
        public void Box(Material material, Vector3 bottomCentre, Vector3 size, bool top = true, bool bottom = false, Material topMaterial = null)
        {
            Vector3 h = size * 0.5f;
            Vector3 c = bottomCentre + Vector3.up * h.y;
            Vector3 p(float x, float y, float z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(material, p(-1, -1, -1), p(1, -1, -1), p(1, 1, -1), p(-1, 1, -1));  // south
            Quad(material, p(1, -1, 1), p(-1, -1, 1), p(-1, 1, 1), p(1, 1, 1));      // north
            Quad(material, p(-1, -1, 1), p(-1, -1, -1), p(-1, 1, -1), p(-1, 1, 1));  // west
            Quad(material, p(1, -1, -1), p(1, -1, 1), p(1, 1, 1), p(1, 1, -1));      // east
            if (top) Quad(topMaterial ?? material, p(-1, 1, -1), p(1, 1, -1), p(1, 1, 1), p(-1, 1, 1));
            if (bottom) Quad(material, p(-1, -1, 1), p(1, -1, 1), p(1, -1, -1), p(-1, -1, -1));
        }

        /// <summary>Surface of revolution around the local y axis from (radius, height) points, bottom to top.</summary>
        public void Lathe(Material material, Vector3 centre, IList<Vector2> profile, int sides, bool capTop = true)
        {
            for (int k = 0; k < profile.Count - 1; k++)
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector2 lo = profile[k], hi = profile[k + 1];
                Vector3 a = centre + d0 * lo.x + Vector3.up * lo.y, b = centre + d1 * lo.x + Vector3.up * lo.y;
                Vector3 c = centre + d1 * hi.x + Vector3.up * hi.y, d = centre + d0 * hi.x + Vector3.up * hi.y;
                float around = s * Mathf.PI * 2f * Mathf.Max(lo.x, 0.01f) / sides;
                if (hi.x < 0.001f) Triangle(material, a, b, d);
                else Quad(material, a, b, c, d, around, lo.y);
            }
            Vector2 last = profile[profile.Count - 1];
            if (capTop && last.x > 0.001f)
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 top = centre + Vector3.up * last.y;
                    Triangle(material, top, top + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * last.x, top + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * last.x);
                }
        }

        /// <summary>Upright cylinder from its bottom centre.</summary>
        public void Cylinder(Material material, Vector3 bottom, float radius, float height, int sides = 16, float topRadius = -1f, bool cap = true)
        {
            Lathe(material, bottom, new[] { new Vector2(radius, 0f), new Vector2(topRadius < 0f ? radius : topRadius, height) }, sides, cap);
        }

        /// <summary>Hemisphere (or flatter cap) sitting at a height.</summary>
        public void Dome(Material material, Vector3 bottom, float radius, float height, int sides = 20)
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = i / 6f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * height));
            }
            Lathe(material, bottom, profile, sides, false);
        }

        public struct Facade
        {
            public Material Wall, Frame, Glass, Door;
            public float FloorHeight, WindowWidth, WindowHeight, Sill, Spacing, Depth;
            public int Floors;
            public bool GroundDoor;     // a door in the middle bay of the ground floor
            public bool Ribbon;         // continuous glass band per floor (modern blocks)
            public bool GroundShopfront; // tall glass ground floor (shops)
            public Material Inside;     // set to make the building enterable: inner wall finish, doors become open doorways
            public Material Floor;      // floor finish inside (wood planks when not set)

            /// <summary>Solid wall between two window bays of a wall this long, 0 for a continuous glass band.</summary>
            public float PierWidth(float length)
            {
                if (Ribbon) return 0f;
                float bay = length / Mathf.Max(1, Mathf.RoundToInt(length / Spacing));
                return bay - Mathf.Min(WindowWidth, bay - 0.5f);
            }
        }

        enum Hole { Window, Door, Doorway }

        /// <summary>
        /// A wall from a to b (seen from the outside, a on the left), floors of window bays with real openings:
        /// recessed glass, reveals in the frame material, a sill. Ground floor can hold a door or a shopfront.
        /// When the facade has an Inside finish the wall gets an inner face, inner glass and an open doorway.
        /// </summary>
        public void Wall(Vector3 a, Vector3 b, Facade f)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            Vector3 u = along / length, outward = Vector3.Cross(u, Vector3.up) * -1f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / f.Spacing));
            float bay = length / bays;
            for (int floor = 0; floor < f.Floors; floor++)
            {
                float y0 = floor * f.FloorHeight, y1 = y0 + f.FloorHeight;
                if (f.Ribbon && (floor > 0 || (!f.GroundShopfront && !f.GroundDoor)))
                {
                    float gy0 = y0 + f.Sill, gy1 = Mathf.Min(y1 - 0.4f, gy0 + f.WindowHeight);
                    Panel(a, u, outward, length, 0f, length, y0, gy0, f);
                    Panel(a, u, outward, length, 0f, length, gy1, y1, f);
                    Opening(a, u, outward, 0.4f, length - 0.4f, gy0, gy1, f, Hole.Window);
                    Panel(a, u, outward, length, 0f, 0.4f, gy0, gy1, f);
                    Panel(a, u, outward, length, length - 0.4f, length, gy0, gy1, f);
                    for (int m = 1; m < bays; m++) Mullion(a, u, outward, m * bay, gy0, gy1, f);
                    continue;
                }
                for (int i = 0; i < bays; i++)
                {
                    float x0 = i * bay, x1 = x0 + bay, cx = (x0 + x1) * 0.5f;
                    bool door = floor == 0 && f.GroundDoor && i == bays / 2;
                    bool shop = floor == 0 && f.GroundShopfront && !door;
                    float w = shop ? bay - 0.6f : door ? Mathf.Min(1.6f, bay - 0.6f) : Mathf.Min(f.WindowWidth, bay - 0.5f);
                    float oy0 = shop || door ? y0 : y0 + f.Sill;
                    float oy1 = shop ? y1 - 0.6f : door ? y0 + 2.4f : Mathf.Min(y1 - 0.3f, oy0 + f.WindowHeight);
                    float ox0 = cx - w * 0.5f, ox1 = cx + w * 0.5f;
                    Panel(a, u, outward, length, x0, ox0, y0, y1, f);
                    Panel(a, u, outward, length, ox1, x1, y0, y1, f);
                    Panel(a, u, outward, length, ox0, ox1, oy1, y1, f);
                    if (oy0 > y0) Panel(a, u, outward, length, ox0, ox1, y0, oy0, f);
                    Opening(a, u, outward, ox0, ox1, oy0, oy1, f, door ? (f.Inside != null ? Hole.Doorway : Hole.Door) : Hole.Window);
                }
            }
        }

        /// <summary>Solid wall piece; with an Inside finish also its inner face, clipped to the inner corners.</summary>
        void Panel(Vector3 a, Vector3 u, Vector3 outward, float length, float x0, float x1, float y0, float y1, Facade f)
        {
            if (x1 - x0 < 0.01f || y1 - y0 < 0.01f) return;
            Vector3 p(float x, float y) => a + u * x + Vector3.up * y;
            Quad(f.Wall, p(x0, y0), p(x1, y0), p(x1, y1), p(x0, y1), x0, y0);
            if (f.Inside == null) return;
            float t = f.Depth, i0 = Mathf.Max(x0, t), i1 = Mathf.Min(x1, length - t);
            if (i1 - i0 < 0.01f) return;
            Vector3 inset = -outward * t;
            Quad(f.Inside, p(i1, y0) + inset, p(i0, y0) + inset, p(i0, y1) + inset, p(i1, y1) + inset, -i1, y0);
        }

        void Opening(Vector3 a, Vector3 u, Vector3 outward, float x0, float x1, float y0, float y1, Facade f, Hole hole)
        {
            Vector3 inset = -outward * f.Depth;
            Vector3 p(float x, float y) => a + u * x + Vector3.up * y;
            if (hole != Hole.Doorway)
            {
                Material back = hole == Hole.Door ? f.Door : f.Glass;
                Quad(back, p(x0, y0) + inset, p(x1, y0) + inset, p(x1, y1) + inset, p(x0, y1) + inset);
                if (f.Inside != null) Quad(back, p(x1, y0) + inset, p(x0, y0) + inset, p(x0, y1) + inset, p(x1, y1) + inset);
            }
            Quad(f.Frame, p(x0, y0), p(x0, y0) + inset, p(x0, y1) + inset, p(x0, y1));   // left reveal
            Quad(f.Frame, p(x1, y0) + inset, p(x1, y0), p(x1, y1), p(x1, y1) + inset);   // right reveal
            Quad(f.Frame, p(x0, y1) + inset, p(x1, y1) + inset, p(x1, y1), p(x0, y1));   // head
            Quad(f.Frame, p(x0, y0), p(x1, y0), p(x1, y0) + inset, p(x0, y0) + inset);   // sill
            if (hole == Hole.Window && y0 > 0.05f) // projecting sill ledge
            {
                Vector3 o = outward * 0.08f;
                Quad(f.Frame, p(x0 - 0.05f, y0) + o, p(x1 + 0.05f, y0) + o, p(x1 + 0.05f, y0), p(x0 - 0.05f, y0));
                Quad(f.Frame, p(x0 - 0.05f, y0 - 0.06f) + o, p(x1 + 0.05f, y0 - 0.06f) + o, p(x1 + 0.05f, y0) + o, p(x0 - 0.05f, y0) + o);
            }
        }

        void Mullion(Vector3 a, Vector3 u, Vector3 outward, float x, float y0, float y1, Facade f)
        {
            Vector3 p(float dx, float y) => a + u * (x + dx) + Vector3.up * y;
            Vector3 o = -outward * (f.Depth - 0.06f);
            Quad(f.Frame, p(-0.05f, y0) + o, p(0.05f, y0) + o, p(0.05f, y1) + o, p(-0.05f, y1) + o);
        }

        public enum Roof { Flat, Gable, Hip, Shed }

        /// <summary>
        /// A rectangular building centred on the origin of the current frame: four walls of window bays, a plinth,
        /// cornice band and a roof. Width along x, depth along z; the front (door) faces -z. With an Inside finish
        /// it is enterable: floors, ceilings and stairs are built and the returned Interior describes the rooms.
        /// </summary>
        public Interior Block(float width, float depth, Facade f, Roof roof, Material roofMaterial, float pitch = 0.45f, float overhang = 0.5f, bool backDoor = false)
        {
            float hw = width * 0.5f, hd = depth * 0.5f, height = f.Floors * f.FloorHeight;
            Vector3 sw = new Vector3(-hw, 0f, -hd), se = new Vector3(hw, 0f, -hd), ne = new Vector3(hw, 0f, hd), nw = new Vector3(-hw, 0f, hd);
            Wall(sw, se, f);
            Facade side = f;
            side.GroundDoor = false;
            side.GroundShopfront = false;
            Wall(se, ne, side);
            Facade rear = side;
            rear.GroundDoor = backDoor;
            Wall(ne, nw, rear);
            Wall(nw, sw, side);
            Box(BuildingMaterials.DarkConcrete, new Vector3(0f, -0.6f, 0f), new Vector3(width + 0.3f, 0.65f, depth + 0.3f), top: false); // plinth
            for (int floor = 1; floor < f.Floors; floor++) // floor bands: a ring of strips proud of the walls
            {
                float y = floor * f.FloorHeight - 0.08f;
                Box(f.Frame, new Vector3(0f, y, -hd - 0.03f), new Vector3(width + 0.12f, 0.16f, 0.06f), bottom: true);
                Box(f.Frame, new Vector3(0f, y, hd + 0.03f), new Vector3(width + 0.12f, 0.16f, 0.06f), bottom: true);
                Box(f.Frame, new Vector3(-hw - 0.03f, y, 0f), new Vector3(0.06f, 0.16f, depth), bottom: true);
                Box(f.Frame, new Vector3(hw + 0.03f, y, 0f), new Vector3(0.06f, 0.16f, depth), bottom: true);
            }
            Interior interior = f.Inside != null ? Rooms(width, depth, f, backDoor) : default;

            switch (roof)
            {
                case Roof.Flat:
                    Quad(roofMaterial, new Vector3(-hw, height, -hd), new Vector3(hw, height, -hd), new Vector3(hw, height, hd), new Vector3(-hw, height, hd));
                    Parapet(width, depth, height, f.Wall);
                    break;
                case Roof.Shed:
                {
                    float rise = depth * pitch * 0.5f;
                    Vector3 o = new Vector3(overhang, 0f, overhang);
                    Quad(roofMaterial, new Vector3(-hw - o.x, height, -hd - o.z), new Vector3(hw + o.x, height, -hd - o.z), new Vector3(hw + o.x, height + rise, hd + o.z), new Vector3(-hw - o.x, height + rise, hd + o.z));
                    Quad(roofMaterial, new Vector3(-hw - o.x, height + rise, hd + o.z), new Vector3(hw + o.x, height + rise, hd + o.z), new Vector3(hw + o.x, height, -hd - o.z), new Vector3(-hw - o.x, height, -hd - o.z));
                    float atBack = height + rise * (2f * hd + o.z) / (2f * hd + 2f * o.z);
                    Triangle(f.Wall, new Vector3(hw, height, -hd), new Vector3(hw, height, hd), new Vector3(hw, atBack, hd));
                    Triangle(f.Wall, new Vector3(-hw, height, hd), new Vector3(-hw, height, -hd), new Vector3(-hw, atBack, hd));
                    break;
                }
                case Roof.Gable:
                {
                    // Ridge along the longer side.
                    bool alongX = width >= depth;
                    float span = alongX ? hd : hw, run = alongX ? hw : hd, rise = span * pitch;
                    Vector3 X(float s, float r, float y) => alongX ? new Vector3(r, y, s) : new Vector3(s, y, r);
                    float e = overhang;
                    Vector3 ridge0 = X(0f, -run - e, height + rise), ridge1 = X(0f, run + e, height + rise);
                    float drop = e * pitch;
                    Vector3 eaveA0 = X(-span - e, -run - e, height - drop), eaveA1 = X(-span - e, run + e, height - drop);
                    Vector3 eaveB0 = X(span + e, -run - e, height - drop), eaveB1 = X(span + e, run + e, height - drop);
                    if (alongX)
                    {
                        Quad(roofMaterial, eaveA0, eaveA1, ridge1, ridge0);
                        Quad(roofMaterial, eaveB1, eaveB0, ridge0, ridge1);
                        Quad(f.Frame, ridge0, ridge1, eaveA1, eaveA0); // undersides
                        Quad(f.Frame, ridge1, ridge0, eaveB0, eaveB1);
                    }
                    else
                    {
                        Quad(roofMaterial, eaveA1, eaveA0, ridge0, ridge1);
                        Quad(roofMaterial, eaveB0, eaveB1, ridge1, ridge0);
                        Quad(f.Frame, ridge1, ridge0, eaveA0, eaveA1);
                        Quad(f.Frame, ridge0, ridge1, eaveB1, eaveB0);
                    }
                    // Gable end triangles in the wall material.
                    Vector3 g(float s, float r, float y) => X(s, r, y);
                    if (alongX)
                    {
                        Triangle(f.Wall, g(span, -run, height), g(-span, -run, height), g(0f, -run, height + rise));
                        Triangle(f.Wall, g(-span, run, height), g(span, run, height), g(0f, run, height + rise));
                    }
                    else
                    {
                        Triangle(f.Wall, g(-span, -run, height), g(span, -run, height), g(0f, -run, height + rise));
                        Triangle(f.Wall, g(span, run, height), g(-span, run, height), g(0f, run, height + rise));
                    }
                    break;
                }
                case Roof.Hip:
                {
                    float rise = Mathf.Min(hw, hd) * pitch, e = overhang, y = height - e * pitch;
                    Vector3 a = new Vector3(-hw - e, y, -hd - e), b = new Vector3(hw + e, y, -hd - e), c = new Vector3(hw + e, y, hd + e), d = new Vector3(-hw - e, y, hd + e);
                    Vector3 r0, r1;
                    if (hw >= hd) { r0 = new Vector3(-hw + hd, height + rise, 0f); r1 = new Vector3(hw - hd, height + rise, 0f); }
                    else { r0 = new Vector3(0f, height + rise, -hd + hw); r1 = new Vector3(0f, height + rise, hd - hw); }
                    if (hw >= hd)
                    {
                        Quad(roofMaterial, a, b, r1, r0);
                        Quad(roofMaterial, c, d, r0, r1);
                        Triangle(roofMaterial, b, c, r1);
                        Triangle(roofMaterial, d, a, r0);
                    }
                    else
                    {
                        Triangle(roofMaterial, a, b, r0);
                        Triangle(roofMaterial, c, d, r1);
                        Quad(roofMaterial, b, c, r1, r0);
                        Quad(roofMaterial, d, a, r0, r1);
                    }
                    Quad(f.Frame, d, c, b, a); // soffit
                    break;
                }
            }
            return interior;
        }

        /// <summary>Low wall around a flat roof.</summary>
        public void Parapet(float width, float depth, float height, Material material, float tall = 0.9f, float thick = 0.25f)
        {
            float hw = width * 0.5f, hd = depth * 0.5f;
            Box(material, new Vector3(0f, height, -hd + thick * 0.5f), new Vector3(width, tall, thick));
            Box(material, new Vector3(0f, height, hd - thick * 0.5f), new Vector3(width, tall, thick));
            Box(material, new Vector3(-hw + thick * 0.5f, height, 0f), new Vector3(thick, tall, depth - 2f * thick));
            Box(material, new Vector3(hw - thick * 0.5f, height, 0f), new Vector3(thick, tall, depth - 2f * thick));
        }

        /// <summary>Flat disc of a colour lying on the ground (helipad circles, markings).</summary>
        public void Disc(Material material, Vector3 centre, float radius, float innerRadius = 0f, int sides = 32)
        {
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                if (innerRadius <= 0f) Triangle(material, centre, centre + d0 * radius, centre + d1 * radius);
                else Quad(material, centre + d1 * innerRadius, centre + d0 * innerRadius, centre + d0 * radius, centre + d1 * radius);
            }
        }

        /// <summary>A painted helipad: dark disc, white ring and an H.</summary>
        public void Helipad(Vector3 centre, float radius)
        {
            Vector3 up = Vector3.up * 0.03f;
            Disc(BuildingMaterials.DarkTrim, centre + up, radius);
            Disc(BuildingMaterials.WhitePaint, centre + up * 2f, radius * 0.92f, radius * 0.85f);
            float s = radius * 0.4f, t = radius * 0.08f;
            Box(BuildingMaterials.YellowPaint, centre + up * 2f + new Vector3(-s * 0.55f, 0f, 0f), new Vector3(t, 0.02f, s * 1.6f));
            Box(BuildingMaterials.YellowPaint, centre + up * 2f + new Vector3(s * 0.55f, 0f, 0f), new Vector3(t, 0.02f, s * 1.6f));
            Box(BuildingMaterials.YellowPaint, centre + up * 2f, new Vector3(s * 1.1f, 0.02f, t));
        }

        /// <summary>
        /// A wooden pier from a to b (current frame) with a deck at deckHeight, piles every 4 m down to the ground,
        /// and posts with a rail along both sides. groundAt returns the ground height under a point, in the same frame.
        /// </summary>
        public void Pier(Vector3 a, Vector3 b, float width, float deckHeight, System.Func<Vector3, float> groundAt)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            Vector3 u = along / length, side = Vector3.Cross(Vector3.up, u) * (width * 0.5f);
            Vector3 up = Vector3.up * deckHeight;
            Quad(BuildingMaterials.Deck, a - side + up, a + side + up, b + side + up, b - side + up);
            Vector3 under = up + Vector3.down * 0.3f;
            Quad(BuildingMaterials.Deck, b - side + under, b + side + under, a + side + under, a - side + under);
            for (float t = 0f; t <= length; t += 4f)
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 p = a + u * t + side * k * 0.9f;
                float bottom = Mathf.Min(groundAt(p), deckHeight - 0.5f) - 0.5f;
                Cylinder(BuildingMaterials.Deck, new Vector3(p.x, bottom, p.z), 0.16f, deckHeight - bottom, 6);
                Cylinder(BuildingMaterials.Deck, new Vector3(p.x, deckHeight, p.z) + side * k * 0.08f, 0.06f, 1f, 6);
            }
            float yaw = Mathf.Atan2(u.x, u.z) * Mathf.Rad2Deg;
            for (int k = -1; k <= 1; k += 2)
            {
                Push((a + b) * 0.5f + side * k * 0.98f + up + Vector3.up * 0.95f, yaw);
                Box(BuildingMaterials.Deck, Vector3.zero, new Vector3(0.1f, 0.1f, length));
                Pop();
            }
        }

        /// <summary>The combined mesh (one submesh per material, in Materials order), not saved.</summary>
        public Mesh ToMesh(string name) => ToMesh(name, (m, t) => true, out _);

        /// <summary>The same with the materials of its submeshes.</summary>
        public Mesh ToMesh(string name, out Material[] materials) => ToMesh(name, (m, t) => true, out materials);

        int m_SoftFrom = -1;
        readonly List<(int from, int to)> m_Soft = new List<(int, int)>();

        /// <summary>Small things drawn by this (cans, plates, papers) are seen but not walked into.</summary>
        public void Soft(System.Action draw)
        {
            if (m_SoftFrom >= 0) { draw(); return; }
            m_SoftFrom = m_Vertices.Count;
            draw();
            m_Soft.Add((m_SoftFrom, m_Vertices.Count));
            m_SoftFrom = -1;
        }

        /// <summary>A mesh of the triangles that pass keep(material index, first index of the triangle), with only the vertices they use.</summary>
        Mesh ToMesh(string name, System.Func<int, int, bool> keep, out Material[] materials, bool shapeOnly = false, bool allSubmeshes = false)
        {
            var remap = new int[m_Vertices.Count];
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var kept = new List<Material>();
            var submeshes = new List<List<int>>();
            for (int i = 0; i < m_Materials.Count; i++)
            {
                List<int> all = m_Triangles[i];
                var tris = new List<int>();
                for (int t = 0; t < all.Count; t += 3)
                {
                    if (!keep(i, t)) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = all[t + k];
                        if (remap[v] == 0)
                        {
                            vertices.Add(m_Vertices[v]);
                            normals.Add(m_Normals[v]);
                            uvs.Add(m_Uvs[v]);
                            remap[v] = vertices.Count; // one more than the index
                        }
                        tris.Add(remap[v] - 1);
                    }
                }
                if (tris.Count == 0 && !allSubmeshes) continue;
                kept.Add(m_Materials[i]);
                submeshes.Add(tris);
            }
            materials = kept.ToArray();
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            if (shapeOnly)
            {
                var one = new List<int>();
                foreach (List<int> tris in submeshes) one.AddRange(tris);
                mesh.SetTriangles(one, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
            mesh.subMeshCount = kept.Count;
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The storeys of every block in this building, in order.</summary>
        List<BuildingInterior.Storey> Storeys()
        {
            var list = new List<BuildingInterior.Storey>();
            foreach ((Matrix4x4 frame, float _, Interior rooms) in m_Entrances)
                for (int f = 0; f < rooms.Floors; f++)
                {
                    Vector2 c = rooms.Room.center;
                    list.Add(new BuildingInterior.Storey
                    {
                        ToRoom = frame.inverse,
                        Space = new Bounds(new Vector3(c.x, (f + 0.5f) * rooms.FloorHeight, c.y), new Vector3(rooms.Room.width, rooms.FloorHeight, rooms.Room.height)),
                    });
                }
            return list;
        }

        /// <summary>Which storey a point of the building lies in (inner wall faces count), or -1 outside.</summary>
        static int StoreyAt(List<BuildingInterior.Storey> storeys, Vector3 p)
        {
            const float skin = 0.012f;
            for (int i = 0; i < storeys.Count; i++)
            {
                Bounds b = storeys[i].Space;
                Vector3 q = storeys[i].ToRoom.MultiplyPoint3x4(p);
                if (q.x >= b.min.x - skin && q.x <= b.max.x + skin && q.z >= b.min.z - skin && q.z <= b.max.z + skin && q.y >= b.min.y - 0.01f && q.y < b.max.y - 0.01f) return i;
            }
            return -1;
        }

        /// <summary>
        /// Saves the combined mesh as an asset and returns a static, shadow casting GameObject with an LOD cull that
        /// collides with its own shape. The rooms of an enterable building become a prefab for every storey.
        /// </summary>
        public GameObject Save(string name, string folder, Transform parent, Vector3 position, float yaw, bool collider = true)
        {
            // Glass is its own renderer: see-through, casting no shadow and left out of the light bake. The rooms are a
            // part of their own for every storey, so the game can load them near the player only (D-157).
            Material glass = BuildingMaterials.Glass, products = SignArt.ProductMaterial;
            List<BuildingInterior.Storey> storeys = Storeys();
            var storeyOf = new int[m_Materials.Count][];
            for (int i = 0; i < m_Materials.Count; i++)
            {
                List<int> tris = m_Triangles[i];
                storeyOf[i] = new int[tris.Count / 3];
                for (int t = 0; t < tris.Count; t += 3)
                    storeyOf[i][t / 3] = storeys.Count == 0 ? -1 : StoreyAt(storeys, (m_Vertices[tris[t]] + m_Vertices[tris[t + 1]] + m_Vertices[tris[t + 2]]) / 3f);
            }
            var soft = new bool[m_Vertices.Count];
            foreach ((int from, int to) in m_Soft) for (int v = from; v < to; v++) soft[v] = true;
            bool Hard(int m, int t) => m_Materials[m] != products && !soft[m_Triangles[m][t]];

            Mesh mesh = ToMesh(name, (m, t) => m_Materials[m] != glass && storeyOf[m][t / 3] < 0, out Material[] materials);
            bool hasGlass = m_Materials.Contains(glass);
            if (mesh.vertexCount == 0 && !hasGlass)
            {
                // Only models (street furniture): no shape of its own to draw or collide with.
                var models = new GameObject(name);
                models.transform.SetParent(parent, false);
                models.transform.localPosition = position;
                models.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                PlaceProps(models.transform);
                return models;
            }
            Directory.CreateDirectory(folder);
            string path = $"{folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            var renderers = new List<Renderer> { renderer };
            MeshRenderer paneRenderer = null;
            if (hasGlass)
            {
                Mesh glassMesh = GlassMesh(name + "_Glass", m_Materials.IndexOf(glass), storeyOf, storeys.Count);
                AssetDatabase.AddObjectToAsset(glassMesh, mesh);
                var pane = new GameObject("Glass", typeof(MeshFilter), typeof(MeshRenderer));
                pane.transform.SetParent(go.transform, false);
                pane.GetComponent<MeshFilter>().sharedMesh = glassMesh;
                paneRenderer = pane.GetComponent<MeshRenderer>();
                var panes = new Material[glassMesh.subMeshCount];
                for (int i = 0; i < panes.Length; i++) panes[i] = glass;
                paneRenderer.sharedMaterials = panes;
                paneRenderer.shadowCastingMode = ShadowCastingMode.Off;
                if (collider) pane.AddComponent<MeshCollider>().sharedMesh = glassMesh;
                GameObjectUtility.SetStaticEditorFlags(pane, StaticEditorFlags.BatchingStatic);
                renderers.Add(paneRenderer);
            }
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = Solid(name, mesh, (m, t) => m_Materials[m] != glass && storeyOf[m][t / 3] < 0, Hard, mesh);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.006f, renderers.ToArray()) });
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            PlaceProps(go.transform, p => StoreyAt(storeys, p) < 0);
            PlaceSwitches(go.transform, p => StoreyAt(storeys, p) < 0);
            if (storeys.Count > 0)
            {
                for (int i = 0; i < storeys.Count; i++) SaveStorey(go.transform, name, i, storeys, storeyOf, glass, Hard, collider);
                go.AddComponent<BuildingInterior>().Configure(storeys.ToArray(), paneRenderer, BuildingMaterials.ShutGlass);
            }
            PlaceEntrances(go);
            return go;
        }

        /// <summary>The shape a body collides with: the drawn mesh itself, or a copy without the small things on tables.</summary>
        Mesh Solid(string name, Mesh drawn, System.Func<int, int, bool> part, System.Func<int, int, bool> hard, Object asset)
        {
            bool all = true;
            for (int m = 0; m < m_Materials.Count && all; m++)
                for (int t = 0; t < m_Triangles[m].Count && all; t += 3)
                    if (part(m, t) && !hard(m, t)) all = false;
            if (all) return drawn;
            Mesh solid = ToMesh(name + "_Solid", (m, t) => part(m, t) && hard(m, t), out _, shapeOnly: true);
            AssetDatabase.AddObjectToAsset(solid, asset);
            return solid;
        }

        /// <summary>All window panes, a submesh per storey and one for the glass outside any room.</summary>
        Mesh GlassMesh(string name, int glass, int[][] storeyOf, int storeys)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>[storeys + 1];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();
            var remap = new Dictionary<int, int>();
            List<int> all = m_Triangles[glass];
            for (int t = 0; t < all.Count; t++)
            {
                if (!remap.TryGetValue(all[t], out int n))
                {
                    remap[all[t]] = n = vertices.Count;
                    vertices.Add(m_Vertices[all[t]]);
                    normals.Add(m_Normals[all[t]]);
                    uvs.Add(m_Uvs[all[t]]);
                }
                int storey = storeyOf[glass][t / 3];
                tris[storey < 0 ? storeys : storey].Add(n);
            }
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = tris.Length };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Where the storeys' prefabs lie; the game loads them by name.</summary>
        public const string k_StoreyFolder = "Assets/_Game/Data/World/Interiors/Resources/Interiors";
        const string k_StoreyMeshes = "Assets/_Game/Data/World/Interiors";

        /// <summary>One storey as a prefab of its own: inner walls, floor, stairs and furniture, its models and light switches.</summary>
        void SaveStorey(Transform building, string name, int index, List<BuildingInterior.Storey> storeys, int[][] storeyOf, Material glass, System.Func<int, int, bool> hard, bool collider)
        {
            Directory.CreateDirectory(k_StoreyFolder);
            string id = $"{name}_In{index}";
            bool Part(int m, int t) => m_Materials[m] != glass && storeyOf[m][t / 3] == index;
            Mesh mesh = ToMesh(id, Part, out Material[] materials);
            string meshPath = $"{k_StoreyMeshes}/{id}.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            var inside = new GameObject("Inside " + index, typeof(MeshFilter), typeof(MeshRenderer));
            inside.transform.SetParent(building, false);
            inside.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = inside.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.receiveGI = ReceiveGI.LightProbes;
            if (collider) inside.AddComponent<MeshCollider>().sharedMesh = Solid(id, mesh, Part, hard, mesh);
            PlaceProps(inside.transform, p => StoreyAt(storeys, p) == index);
            PlaceSwitches(inside.transform, p => StoreyAt(storeys, p) == index);
            string prefabPath = $"{k_StoreyFolder}/{id}.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(inside, prefabPath, InteractionMode.AutomatedAction);
            storeys[index].Path = "Interiors/" + id;
            storeys[index].Inside = inside;
        }
    }
}
