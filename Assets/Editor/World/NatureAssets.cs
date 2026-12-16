using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>Ground cover painted as terrain detail; index = detail prototype.</summary>
    public enum DetailKind { Fern, Calathea, Anthurium, Pebble, Sorrel, Dandelion, Weed, Gazania, Periwinkle, Nettle, /* blades, drawn by GrassField: */ Grass, GrassB, GrassShort, GrassTall, FrostGrass, FrostGrassTall }

    /// <summary>The terrain tree prototypes (several per ScatterKind) and detail prototypes the world builder uses.</summary>
    public sealed class NatureSet
    {
        public GameObject[] Trees;
        public int[] First, Count;          // per ScatterKind: prototype range in Trees
        public DetailPrototype[] Details;   // index = DetailKind, up to the blades
        public GrassField.Kind[] Blades;    // index = DetailKind - DetailKind.Grass

        public int Prototype(ScatterKind kind, int variant) => First[(int)kind] + variant % Count[(int)kind];
    }

    /// <summary>
    /// Island nature props (D-123). Palms, canopy trees and part of the small trees are CC-BY Sketchfab models
    /// (D-139); mangroves are built in code from painted textures (stilt roots). Understory trees, rocks and ground cover come from Poly Haven CC0 scans (slimmed by
    /// tools/art/blender_slim_models.py), rescaled into world sized meshes here. Rerun safe: assets are refreshed.
    /// </summary>
    public static partial class NatureAssets
    {
        const string k_Folder = "Assets/_Game/Art/World/Generated";
        const string k_Nature = "Assets/_Game/Art/World/Nature";
        const string k_Terrain = "Assets/_Game/Art/World/Terrain";

        /// <summary>Trees, plants and grass meshes again, in place: the terrain uses their prefabs, so no world build is needed (tools/unity.sh nature).</summary>
        public static void Refresh() => Create();

        /// <summary>Creates or refreshes every prefab and material.</summary>
        public static NatureSet Create()
        {
            Directory.CreateDirectory(k_Folder);
            Material jungleBark = Lit("M_JungleBark", $"{k_Nature}/pachira_aquatica_01/pachira_aquatica_01_bark_diff_1k.jpg", $"{k_Nature}/pachira_aquatica_01/pachira_aquatica_01_bark_nor_gl_1k.jpg", false);
            Material leaves = Lit("M_JungleLeaves", $"{k_Nature}/Generated/T_JungleLeaves.png", null, true);

            var trees = new List<GameObject>();
            var first = new int[System.Enum.GetValues(typeof(ScatterKind)).Length];
            var count = new int[first.Length];
            void Kind(ScatterKind kind, params GameObject[] prefabs)
            {
                first[(int)kind] = trees.Count;
                count[(int)kind] = prefabs.Length;
                trees.AddRange(prefabs);
            }

            Kind(ScatterKind.Palm,
                ImportedTree("palm_0", 0.25f, 9f), ImportedTree("palm_1", 0.25f, 8f), ImportedTree("palm_2", 0.22f, 7f),
                ImportedTree("palm_3", 0.24f, 7.5f), ImportedTree("palm_4", 0.22f, 7f), ImportedTree("palm_coconut_twin", 0.3f, 8f),
                ImportedTree("palm_tall", 0.3f, 12f));
            Kind(ScatterKind.CanopyTree,
                ImportedTree("jungle_giant", 1.4f, 14f), ImportedTree("broadleaf_0", 0.55f, 10f),
                ImportedTree("broadleaf_1", 0.6f, 11f), ImportedTree("broadleaf_2", 0.6f, 11f));
            Material[] pachira = { ScanMaterial("pachira_aquatica_01", "pachira_aquatica_01_bark", false), ScanMaterial("pachira_aquatica_01", "pachira_aquatica_01_leaves", false) };
            Kind(ScatterKind.SmallTree,
                Tree("SmallTree_0", Scan("pachira_aquatica_01_a", 4.2f), pachira, (0.2f, 4f), lod: true),
                Tree("SmallTree_1", Scan("pachira_aquatica_01_c", 4.6f), pachira, (0.2f, 4f), lod: true),
                Tree("SmallTree_2", Scan("pachira_aquatica_01_d", 3.2f), pachira, (0.2f, 4f), lod: true),
                ImportedTree("broadleaf_3", 0.4f, 7f), ImportedTree("broadleaf_4", 0.35f, 6f),
                ImportedTree("broadleaf_5", 0.35f, 6f), ImportedTree("bush_0", 0.6f, 2f));
            Kind(ScatterKind.MangroveTree,
                Tree("Mangrove_0", Canopy(33, mangrove: true), new[] { jungleBark, leaves }, (0.35f, 5f), lod: false),
                Tree("Mangrove_1", Canopy(44, mangrove: true), new[] { jungleBark, leaves }, (0.35f, 5f), lod: false));
            Kind(ScatterKind.Understory,
                ImportedTree("banana_0", 0.15f, 2f), ImportedTree("banana_1", 0.15f, 2f), ImportedTree("palm_bush_0", 0.15f, 2f),
                ImportedTree("palm_bush_1", 0.15f, 2f), ImportedTree("monstera_0", 0.12f, 1f), ImportedTree("monstera_1", 0.12f, 1f),
                ImportedTree("fern_big", 0.1f, 0.6f));
            Kind(ScatterKind.Boulder,
                Tree("Boulder_0", Scan("boulder_01_a", 1.8f), new[] { ScanMaterial("boulder_01", "boulder_01", false) }, null, lod: true),
                Tree("Boulder_1", Scan("rock_07_a", 9f), new[] { ScanMaterial("rock_07", "rock_07", false) }, null, lod: true));
            Kind(ScatterKind.RockFace,
                Tree("RockFace_0", Scan("rock_face_01_a", 1.6f), new[] { ScanMaterial("rock_face_01", "rock_face_01", false) }, null, lod: true),
                Tree("RockFace_1", Scan("rock_face_02_a", 2.6f), new[] { ScanMaterial("rock_face_02", "rock_face_02", false) }, null, lod: true));

            CreateCold(Kind);

            var details = new DetailPrototype[(int)DetailKind.Grass];
            var grown = new GrassField.Kind[System.Enum.GetValues(typeof(DetailKind)).Length - details.Length];
            // Grass is real blade geometry drawn by the Game/Grass shader (D-141): a lush lawn patch, a clumpy taller
            // patch mixed with it in soft patches, and a short patch for edges; wild tall tufts stand out as accents.
            Material blades = GrassMaterial("M_GrassBlades", new Color(0.2f, 0.25f, 0.1f), new Color(0.31f, 0.41f, 0.16f), new Color(0.46f, 0.53f, 0.25f), new Color(0.68f, 0.61f, 0.39f), 0.5f, 0.25f); // the look the Owner chose (D-155)
            grown[DetailKind.Grass - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassLawn", 11, 96, 0.5f, 0.16f, 0.42f, 1, 0.12f), Material = blades, Scale = new Vector2(0.8f, 1.25f) };
            grown[DetailKind.GrassB - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassClumps", 23, 76, 0.45f, 0.24f, 0.64f, 4, 0.2f), Material = blades, Scale = new Vector2(0.8f, 1.2f) };
            grown[DetailKind.GrassShort - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassShort", 37, 64, 0.5f, 0.06f, 0.17f, 1, 0.1f), Material = blades, Scale = new Vector2(0.8f, 1.3f) };
            grown[DetailKind.GrassTall - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassTall", 83, 44, 0.34f, 0.5f, 0.92f, 2, 0.17f), Material = blades, Scale = new Vector2(0.85f, 1.2f) };
            details[(int)DetailKind.Fern] = MeshDetail("Fern", Scan("fern_02_b", 1f), ScanMaterial("fern_02", "fern_02", true), 1.4f, 2.4f);
            details[(int)DetailKind.Calathea] = MeshDetail("Calathea", Scan("calathea_orbifolia_01_a", 1f), ScanMaterial("calathea_orbifolia_01", "calathea_orbifolia_01", true), 1.6f, 2.6f);
            details[(int)DetailKind.Anthurium] = MeshDetail("Anthurium", Scan("anthurium_botany_01_a", 1f), ScanMaterial("anthurium_botany_01", "anthurium_botany_01", true), 1.3f, 2.1f);
            details[(int)DetailKind.Pebble] = MeshDetail("Pebble", Scan("stone_01_a", 1f), ScanMaterial("stone_01", "stone_01", false), 3f, 7f);
            // Flowers and weeds of the open land (Owner, D-155): Poly Haven CC0 scans, on tall stems so they show above the grass.
            details[(int)DetailKind.Sorrel] = MeshDetail("Sorrel", Scan("shrub_sorrel_01_a", 1f), ScanMaterial("shrub_sorrel_01", "shrub_sorrel_01", true), 1.1f, 1.9f);
            details[(int)DetailKind.Dandelion] = MeshDetail("Dandelion", Scan("dandelion_01_a", 1f), ScanMaterial("dandelion_01", "dandelion_01", true), 2.1f, 3.2f);
            details[(int)DetailKind.Weed] = MeshDetail("Weed", Scan("weed_plant_02_a", 1f), ScanMaterial("weed_plant_02", "weed_plant_02", true), 1.1f, 2f);
            details[(int)DetailKind.Gazania] = MeshDetail("Gazania", Scan("flower_gazania_h", 1f), ScanMaterial("flower_gazania", "flower_gazania", true), 2f, 3f);
            Material periwinkle = ScanMaterial("periwinkle_plant", "periwinkle_plant", false);
            periwinkle.SetFloat("_Cull", (float)CullMode.Off);
            details[(int)DetailKind.Periwinkle] = MeshDetail("Periwinkle", Scan("periwinkle_plant_a", 1f), periwinkle, 1.2f, 1.8f);
            details[(int)DetailKind.Nettle] = MeshDetail("Nettle", Scan("nettle_plant_e", 1f), ScanMaterial("nettle_plant", "nettle_plant", true), 1.8f, 3f);
            // White grass of the mountain (Owner, D-154): the same blades stiff with hoar frost. Last, so warm tiles leave them out.
            Material frosted = GrassMaterial("M_GrassFrost", new Color(0.42f, 0.46f, 0.42f), new Color(0.72f, 0.78f, 0.79f), new Color(0.94f, 0.97f, 1f), new Color(0.8f, 0.8f, 0.72f), 0.2f, 0.12f);
            grown[DetailKind.FrostGrass - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassFrost", 51, 46, 0.5f, 0.12f, 0.36f, 2, 0.25f), Material = frosted, Scale = new Vector2(0.8f, 1.3f) };
            grown[DetailKind.FrostGrassTall - DetailKind.Grass] = new GrassField.Kind { Lods = BladePatch("GrassFrostTall", 67, 40, 0.3f, 0.3f, 0.75f, 1, 0.14f), Material = frosted, Scale = new Vector2(0.8f, 1.4f) };
            AssetDatabase.SaveAssets();
            return new NatureSet { Trees = trees.ToArray(), First = first, Count = count, Details = details, Blades = grown };
        }

        // ── Procedural trees ─────────────────────────────────────────────────────

        /// <summary>Mesh with explicit normals and UVs, one triangle list per submesh.</summary>
        sealed class MeshBuilder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int>[] Triangles;

            public MeshBuilder(int submeshes)
            {
                Triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) Triangles[i] = new List<int>();
            }

            public int Vertex(Vector3 p, Vector3 n, Vector2 uv)
            {
                Vertices.Add(p); Normals.Add(n.normalized); Uvs.Add(uv);
                return Vertices.Count - 1;
            }

            public void Quad(int sub, int a, int b, int c, int d) => Triangles[sub].AddRange(new[] { a, b, c, a, c, d });

            /// <summary>Tube along a spine with a radius per spine point; bark UVs repeat every uvMetres.</summary>
            public void Tube(int sub, IList<Vector3> spine, IList<float> radii, int sides, float uvMetres)
            {
                int start = Vertices.Count;
                float along = 0f;
                float around = Mathf.Max(1f, Mathf.Round(radii[0] * Mathf.PI * 2f / uvMetres));
                Vector3 reference = Vector3.forward;
                for (int i = 0; i < spine.Count; i++)
                {
                    Vector3 tangent = (spine[Mathf.Min(i + 1, spine.Count - 1)] - spine[Mathf.Max(i - 1, 0)]).normalized;
                    if (Mathf.Abs(Vector3.Dot(tangent, reference)) > 0.95f) reference = Vector3.right;
                    Vector3 u = Vector3.Cross(tangent, reference).normalized, v = Vector3.Cross(tangent, u);
                    if (i > 0) along += Vector3.Distance(spine[i], spine[i - 1]);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        Vector3 n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                        Vertex(spine[i] + n * radii[i], n, new Vector2(s / (float)sides * around, along / uvMetres));
                    }
                }
                for (int i = 0; i < spine.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * (sides + 1) + s, b = a + sides + 1;
                    Quad(sub, a, b, b + 1, a + 1);
                }
            }

            /// <summary>A leaf card in a cluster: normals point away from the cluster centre so clusters shade as volumes.</summary>
            public void Card(int sub, Vector3 centre, Vector3 clusterCentre, Vector3 normal, float size, float spin)
            {
                Vector3 t = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 b = Vector3.Cross(normal, t);
                Vector3 u = (t * Mathf.Cos(spin) + b * Mathf.Sin(spin)) * size * 0.5f, v = Vector3.Cross(normal, u);
                Vector3[] corners = { centre - u - v, centre + u - v, centre + u + v, centre - u + v };
                Vector2[] uv = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                int first = Vertices.Count;
                for (int k = 0; k < 4; k++)
                    Vertex(corners[k], (corners[k] - clusterCentre).normalized + Vector3.up * 0.6f, uv[k]);
                Quad(sub, first, first + 3, first + 2, first + 1);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = Triangles.Length };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                for (int i = 0; i < Triangles.Length; i++) mesh.SetTriangles(Triangles[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>Jungle canopy tree (tall trunk, buttress roots, branches with leaf clusters) or mangrove (stilt roots, low broad crown).</summary>
        static Mesh Canopy(int seed, bool mangrove)
        {
            var r = new System.Random(seed);
            var b = new MeshBuilder(2);
            float height = mangrove ? Range(r, 5.5f, 7f) : Range(r, 12f, 16f);
            float trunkTop = mangrove ? height * 0.55f : height * 0.72f;

            var spine = new List<Vector3>();
            var radii = new List<float>();
            Vector3 drift = Vector3.zero;
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                if (i > 0) drift += new Vector3(Range(r, -0.25f, 0.25f), 0f, Range(r, -0.25f, 0.25f));
                spine.Add(new Vector3(drift.x * t, -0.6f + (trunkTop + 0.6f) * t, drift.z * t));
                radii.Add(Mathf.Lerp(mangrove ? 0.28f : 0.48f, mangrove ? 0.16f : 0.26f, t) + (mangrove ? 0f : 0.35f * Mathf.Pow(1f - t, 8f)));
            }
            b.Tube(0, spine, radii, 10, 1.6f);

            int roots = mangrove ? 8 : 5;
            for (int k = 0; k < roots; k++)
            {
                float a = k / (float)roots * Mathf.PI * 2f + Range(r, -0.3f, 0.3f);
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var root = new List<Vector3>();
                var rootRadii = new List<float>();
                float reach = mangrove ? Range(r, 1.8f, 2.8f) : Range(r, 0.9f, 1.4f), start = mangrove ? Range(r, 1.4f, 2.4f) : Range(r, 0.8f, 1.4f);
                for (int s = 0; s <= 5; s++)
                {
                    float t = s / 5f;
                    float y = mangrove ? start * (1f - t * t) + Mathf.Sin(t * Mathf.PI) * 0.4f - 0.4f * t : start * (1f - t) - 0.4f * t;
                    root.Add(outward * (radii[0] * 0.6f + reach * t) + Vector3.up * y);
                    rootRadii.Add(mangrove ? 0.07f : Mathf.Lerp(0.3f, 0.06f, t));
                }
                b.Tube(0, root, rootRadii, 5, 1.6f);
            }

            var clusters = new List<(Vector3 centre, float radius)> { (spine[8] + Vector3.up * (height - trunkTop) * 0.6f, mangrove ? 2.6f : 3.4f) };
            int branches = mangrove ? 5 : 4 + r.Next(2);
            for (int k = 0; k < branches; k++)
            {
                float a = k / (float)branches * Mathf.PI * 2f + Range(r, -0.4f, 0.4f);
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                int from = 5 + r.Next(mangrove ? 3 : 4);
                float length = mangrove ? Range(r, 2.2f, 3.2f) : Range(r, 3f, 4.8f);
                Vector3 start = spine[Mathf.Min(from, 8)];
                Vector3 end = start + (outward + Vector3.up * Range(r, 0.5f, 0.9f)).normalized * length;
                b.Tube(0, new[] { start, Vector3.Lerp(start, end, 0.5f) + Vector3.up * 0.3f, end }, new[] { 0.18f, 0.12f, 0.06f }, 6, 1.6f);
                clusters.Add((end + Vector3.up * 0.4f, mangrove ? Range(r, 1.9f, 2.5f) : Range(r, 2.4f, 3.2f)));
            }

            foreach ((Vector3 centre, float radius) in clusters)
            {
                int cards = mangrove ? 12 : 16;
                for (int k = 0; k < cards; k++)
                {
                    var offset = new Vector3(Range(r, -1f, 1f), Range(r, -0.5f, 0.6f), Range(r, -1f, 1f));
                    Vector3 p = centre + Vector3.Scale(offset.normalized * Mathf.Sqrt((float)r.NextDouble()), new Vector3(radius, radius * 0.55f, radius));
                    Vector3 normal = ((p - centre).normalized + Vector3.up * 1.1f + new Vector3(Range(r, -0.4f, 0.4f), 0f, Range(r, -0.4f, 0.4f))).normalized;
                    b.Card(1, p, centre, normal, Range(r, 2.2f, 3.1f), Range(r, 0f, Mathf.PI * 2f));
                }
            }
            return b.ToMesh((mangrove ? "Mangrove_" : "Canopy_") + seed);
        }

        // ── Scanned models ───────────────────────────────────────────────────────

        /// <summary>A world sized copy of a slimmed Poly Haven mesh (asset id plus variant, e.g. rock_07_a), scaled about its base.</summary>
        static Mesh Scan(string name, float scale) => Scan(name, name.Substring(0, name.LastIndexOf('_')), scale);

        static Mesh Scan(string name, string asset, float scale)
        {
            string path = $"{k_Nature}/{asset}/{name}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[NatureAssets] Missing " + path + " (run tools/art/blender_slim_models.py)");
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            Mesh source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().First();
            var mesh = Object.Instantiate(source);
            mesh.name = name;
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] *= scale;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material ScanMaterial(string asset, string map, bool cutout)
        {
            string folder = $"{k_Nature}/{asset}";
            string diffuse = cutout ? $"{folder}/{map}_diff_alpha_1k.png" : $"{folder}/{map}_diff_1k.jpg";
            return Lit("M_" + map, diffuse, $"{folder}/{map}_nor_gl_1k.jpg", cutout);
        }

        // ── Assets ───────────────────────────────────────────────────────────────

        /// <summary>Loads a texture after making sure its import settings fit its use.</summary>
        public static Texture2D Texture(string path, bool normal, bool cutout, int maxSize)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[NatureAssets] Missing texture " + path + " (run tools/art/paint_textures.py)");
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.maxTextureSize != maxSize || importer.alphaIsTransparency != cutout || importer.mipMapsPreserveCoverage != cutout)
            {
                importer.textureType = type;
                importer.maxTextureSize = maxSize;
                importer.alphaIsTransparency = cutout;
                importer.mipMapsPreserveCoverage = cutout;  // foliage keeps its leaves in the distance
                importer.alphaTestReferenceValue = 0.45f;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>URP Lit material with a colour map, optional normal map, optional double sided alpha cut-out.</summary>
        static Material Lit(string name, string diffuse, string normal, bool cutout)
        {
            string path = $"{k_Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", Texture(diffuse, false, cutout, 1024));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", cutout ? 0.25f : 0.1f);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", Texture(normal, true, false, 1024));
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Cull", cutout ? (float)CullMode.Off : (float)CullMode.Back);
            if (cutout)
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
                material.doubleSidedGI = true;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh SaveMesh(Mesh mesh)
        {
            string path = $"{k_Folder}/Mesh_{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }

        /// <summary>Terrain tree prefab: capsule collider for trees, box for rocks; scanned props fade out with an LOD group.</summary>
        static GameObject Tree(string name, Mesh mesh, Material[] materials, (float radius, float height)? capsule, bool lod)
        {
            mesh.name = name;
            mesh = SaveMesh(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            var used = new Material[mesh.subMeshCount];
            for (int i = 0; i < used.Length; i++) used[i] = materials[Mathf.Min(i, materials.Length - 1)];
            renderer.sharedMaterials = used;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            if (capsule.HasValue)
            {
                var collider = go.AddComponent<CapsuleCollider>();
                collider.radius = capsule.Value.radius;
                collider.height = capsule.Value.height;
                collider.center = new Vector3(0f, capsule.Value.height * 0.5f, 0f);
            }
            else
            {
                var collider = go.AddComponent<BoxCollider>();
                Bounds bounds = mesh.bounds;
                collider.center = bounds.center;
                collider.size = Vector3.Scale(bounds.size, new Vector3(0.85f, 1f, 0.85f));
            }
            if (lod)
            {
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.015f, new Renderer[] { renderer }) });
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{k_Folder}/P_{name}.prefab");
            Object.DestroyImmediate(go);
            Debug.Log($"[NatureAssets] {name}: {mesh.triangles.Length / 3} tris, {mesh.bounds.size.x:F1} x {mesh.bounds.size.z:F1} m, {mesh.bounds.size.y:F1} m tall");
            return prefab;
        }

        const string k_Trees = "Assets/_Game/Art/World/Trees";

        /// <summary>
        /// Tree from the CC-BY Sketchfab set (D-139, tools/art/blender_sketchfab.py): full model up close, the
        /// lighter far copy (half the leaf clusters, enlarged) from 22% screen height, culled at 1.2%.
        /// Capsule collider round the trunk.
        /// </summary>
        static GameObject ImportedTree(string id, float trunkRadius, float trunkHeight)
        {
            string folder = $"{k_Trees}/{id}";
            ImportedModels.Manifest manifest = ImportedModels.Read(folder, id);
            var root = new GameObject("Tree_" + id);
            var renderers = new List<Renderer>();
            foreach (string file in new[] { id, id + "_lod1" })
            {
                string path = $"{folder}/{file}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) throw new FileNotFoundException("[NatureAssets] Missing " + path + " (run tools/art/paint_sketchfab.py)");
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription || importer.animationType != ModelImporterAnimationType.None)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.importAnimation = false;
                    importer.SaveAndReimport();
                }
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshRenderer>();
                var part = new GameObject(file, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                part.transform.localRotation = source.transform.rotation;
                part.transform.localScale = source.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials.Select(m =>
                    ImportedModels.Build(folder, id, ImportedModels.Find(manifest, m != null ? m.name : ""), false)).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderers.Add(renderer);
            }
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = trunkRadius;
            collider.height = trunkHeight;
            collider.center = new Vector3(0f, trunkHeight * 0.5f, 0f);
            var group = root.AddComponent<LODGroup>();
            // The quality settings double these distances. An 18 m tree: in full to 35 m, then copies that get lighter at about
            // 75, 130 and 240 m (D-158): the meadows spent half a frame on leaves smaller than a pixel.
            var near = (MeshRenderer)renderers[0];
            var far = (MeshRenderer)renderers[1];
            Renderer half = Triangles(near) > 10000 ? Lighter(root.transform, id + "_mid", near, 0.6f, 1.28f, Triangles(near) / 4) : null;
            Renderer thin = Triangles(far) > 1200 ? Lighter(root.transform, id + "_lod2", far, 0.4f, 1.5f, 350) : null;
            Renderer thinnest = Triangles(far) > 1200 ? Lighter(root.transform, id + "_lod3", far, 0.16f, 2.3f, 90) : null;
            var lods = new List<LOD>();
            if (half != null) { lods.Add(new LOD(0.9f, new Renderer[] { near })); lods.Add(new LOD(0.42f, new[] { half })); }
            else lods.Add(new LOD(0.42f, new Renderer[] { near }));
            if (thin == null) lods.Add(new LOD(0.012f, new Renderer[] { far }));
            else
            {
                lods.Add(new LOD(0.24f, new Renderer[] { far }));
                lods.Add(new LOD(0.13f, new[] { thin }));
                lods.Add(new LOD(0.012f, new[] { thinnest }));
            }
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_Folder}/P_Tree_{id}.prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[NatureAssets] {id}: {manifest.tris} tris near, far copy for distance, {manifest.size[1]:F1} m tall");
            return prefab;
        }

        static int Triangles(MeshRenderer part) => part.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;

        /// <summary>
        /// A lighter copy of a tree for further away (D-157, D-158): a share of its leaf clusters, grown so that the crown
        /// keeps its mass, and the larger branches up to a budget of triangles.
        /// </summary>
        static Renderer Lighter(Transform root, string name, MeshRenderer far, float share, float grown, int branches)
        {
            Mesh mesh = far.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            Vector2[] uv = mesh.uv;
            Quaternion upright = far.transform.localRotation;
            var builder = new MeshBuilder(mesh.subMeshCount);
            var rng = new System.Random(WorldBuilder.StableHash(name));
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                bool leaves = far.sharedMaterials[Mathf.Min(sub, far.sharedMaterials.Length - 1)].GetFloat("_AlphaClip") > 0.5f;
                List<List<int>> islands = Islands(mesh.GetTriangles(sub), v);
                int budget = branches * 3;
                // The trunk may be made of several pieces: whatever reaches into the lower part of the tree always stays.
                float low = float.MaxValue, high = float.MinValue;
                foreach (Vector3 p in v) { float y = (upright * p).y; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
                bool Trunk(List<int> island) { foreach (int i in island) if ((upright * v[i]).y < low + (high - low) * 0.4f) return true; return false; }
                foreach (List<int> island in islands.OrderByDescending(i => i.Count))
                {
                    float grow = 1f;
                    if (leaves)
                    {
                        if (rng.NextDouble() > share) continue;
                        grow = grown;
                    }
                    else if (!Trunk(island))
                    {
                        if (budget <= 0) continue;
                        budget -= island.Count;
                    }
                    Vector3 centre = Vector3.zero;
                    foreach (int i in island) centre += v[i] / island.Count;
                    var map = new Dictionary<int, int>();
                    foreach (int i in island)
                    {
                        if (!map.TryGetValue(i, out int k)) map[i] = k = builder.Vertex(centre + (v[i] - centre) * grow, n[i], uv[i]);
                        builder.Triangles[sub].Add(k);
                    }
                }
            }
            Mesh thin = SaveMesh(builder.ToMesh(name));
            Debug.Log($"[NatureAssets] {name}: {thin.triangles.Length / 3} of {mesh.triangles.Length / 3} tris");
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, false);
            part.transform.localRotation = far.transform.localRotation;
            part.transform.localScale = far.transform.localScale;
            part.GetComponent<MeshFilter>().sharedMesh = thin;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = far.sharedMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return renderer;
        }

        /// <summary>Triangle lists of the parts that share corners.</summary>
        static List<List<int>> Islands(int[] tris, Vector3[] v)
        {
            var parent = new Dictionary<Vector3, Vector3>();
            Vector3 Find(Vector3 p)
            {
                while (parent[p] != p) p = parent[p] = parent[parent[p]];
                return p;
            }
            foreach (int i in tris) parent[v[i]] = v[i];
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = Find(v[tris[t]]);
                parent[Find(v[tris[t + 1]])] = a;
                a = Find(a);
                parent[Find(v[tris[t + 2]])] = a;
            }
            var islands = new Dictionary<Vector3, List<int>>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 key = Find(v[tris[t]]);
                if (!islands.TryGetValue(key, out List<int> list)) islands[key] = list = new List<int>();
                list.Add(tris[t]); list.Add(tris[t + 1]); list.Add(tris[t + 2]);
            }
            return islands.Values.ToList();
        }

        /// <summary>The photographed blades (tools/art/paint_blades.py): a detail map where 0.5 changes nothing, so it is read as linear data.</summary>
        static Texture2D BladeMap()
        {
            const string path = k_Terrain + "/Grass/T_Blades.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[NatureAssets] Missing " + path + " (run tools/art/paint_blades.py)");
            if (importer.sRGBTexture || importer.anisoLevel != 4)
            {
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Material for the blade grass (Game/Grass shader); fades blades out at the terrain detail distance.</summary>
        static Material GrassMaterial(string name, Color root, Color mid, Color tip, Color dry, float dryAmount, float wind)
        {
            string path = $"{k_Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Game/Grass"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("Game/Grass");
            material.SetFloat("_FadeEnd", GrassField.k_Distance);
            material.SetTexture("_BladeMap", BladeMap());
            material.SetColor("_RootColor", root);
            material.SetColor("_MidColor", mid);
            material.SetColor("_TipColor", tip);
            material.SetColor("_DryColor", dry);
            material.SetFloat("_DryAmount", dryAmount);
            material.SetFloat("_WindStrength", wind);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A patch of grass blades (seeded) in three steps of detail: blades grow in clumps and lean away from each clump's
        /// centre, each a tapered, curved strip (5 triangles near, 3, then 1). Every blade has a number 0..1; Game/Grass hides
        /// those above what it keeps at a distance, so the meshes further off only hold the low numbers (GrassField.k_From).
        /// </summary>
        static Mesh[] BladePatch(string name, int seed, int count, float radius, float minHeight, float maxHeight, int clumps, float clumpSpread)
        {
            return GrassField.k_From.Select((from, lod) => BladePatch(lod == 0 ? name : $"{name}_{from:F0}m", seed, count, radius, minHeight, maxHeight, clumps, clumpSpread,
                GrassField.Kept(from), from < 10f ? new[] { 0f, 0.38f, 0.72f } : from < 32f ? new[] { 0f, 0.55f } : new[] { 0f })).ToArray();
        }

        static Mesh BladePatch(string name, int seed, int count, float radius, float minHeight, float maxHeight, int clumps, float clumpSpread, float keep, params float[] rows)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var centres = new Vector2[clumps];
            for (int c = 0; c < clumps; c++)
            {
                float a = R() * Mathf.PI * 2f, d = clumps == 1 ? 0f : radius * 0.55f * Mathf.Sqrt(R());
                centres[c] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            }
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv0 = new List<Vector4>();
            var uv1 = new List<Vector4>();
            var tris = new List<int>();
            for (int b = 0; b < count; b++)
            {
                Vector2 centre = centres[b % clumps];
                float spread = clumps == 1 ? radius : clumpSpread;
                float a = R() * Mathf.PI * 2f, d = spread * Mathf.Sqrt(R());
                Vector2 root2 = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (root2.magnitude > radius) root2 = root2.normalized * radius * R();
                Vector2 away = (root2 - centre).sqrMagnitude > 1e-4f ? (root2 - centre).normalized : new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float yaw = R() * Mathf.PI * 2f;
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var lean = (new Vector3(away.x, 0f, away.y) * 0.7f + new Vector3(R() - 0.5f, 0f, R() - 0.5f)).normalized;
                bool under = R() < 0.38f; // low curling blades close the turf under the tall ones
                float h = Mathf.Lerp(minHeight, maxHeight, Mathf.Pow(R(), 0.8f)) * (under ? Mathf.Lerp(0.3f, 0.55f, R()) : 1f);
                float bend = Mathf.Lerp(0.18f, 0.75f, R() * R() * 0.6f + R() * 0.4f) * h * (under ? 1.35f : 1f);
                float halfWidth = Mathf.Lerp(0.0022f, 0.0046f, R()) * (under ? 0.85f : 1f);
                float rnd = R();
                float photo = rnd > 0.9f ? 5 + rng.Next(3) : rng.Next(5); // column of T_Blades: the last three are dry
                float number = (b * 0.618034f) % 1f;
                if (number > keep) continue; // all random numbers are drawn before this, so the other blades stay the same
                var root = new Vector3(root2.x, 0f, root2.y);
                Vector3 At(float t) => root + Vector3.up * (h * t * (1f - 0.18f * t * t * bend / h)) + lean * (bend * t * t);
                int start = verts.Count;
                for (int r = 0; r <= rows.Length; r++)
                {
                    float t = r < rows.Length ? rows[r] : 1f;
                    Vector3 centreLine = At(t);
                    Vector3 tangent = (At(Mathf.Min(t + 0.05f, 1f)) - At(Mathf.Max(t - 0.05f, 0f))).normalized;
                    Vector3 normal = Vector3.Cross(side, tangent).normalized;
                    float w = r < rows.Length ? halfWidth * Mathf.Pow(1f - t, 0.6f) : 0f;
                    int sides = r < rows.Length ? 2 : 1;
                    for (int k = 0; k < sides; k++)
                    {
                        float sgn = sides == 1 ? 0f : (k == 0 ? -1f : 1f);
                        verts.Add(centreLine + side * (sgn * w));
                        normals.Add(normal);
                        uv0.Add(new Vector4(sgn, t, rnd, h));
                        uv1.Add(new Vector4(side.x, side.z, w, photo + number * 0.98f));
                    }
                }
                for (int r = 0; r < rows.Length - 1; r++)
                {
                    int i = start + r * 2;
                    tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
                int last = start + (rows.Length - 1) * 2;
                tris.AddRange(new[] { last, last + 2, last + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.name = "Detail_" + name;
            Debug.Log($"[NatureAssets] Blades {name}: {tris.Count / 3} tris, {mesh.bounds.size.y:F2} m tall before scale");
            return SaveMesh(mesh);
        }

        static DetailPrototype MeshDetail(string name, Mesh mesh, Material material, float minScale, float maxScale)
        {
            mesh.name = "Detail_" + name;
            mesh = SaveMesh(mesh);
            var go = new GameObject("Detail_" + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{k_Folder}/P_Detail_{name}.prefab");
            Object.DestroyImmediate(go);
            Debug.Log($"[NatureAssets] Detail {name}: {mesh.triangles.Length / 3} tris, {mesh.bounds.size.y:F2} m tall before scale");
            return new DetailPrototype
            {
                prototype = prefab,
                usePrototypeMesh = true,
                useInstancing = true,
                renderMode = DetailRenderMode.VertexLit,
                minWidth = minScale, maxWidth = maxScale, minHeight = minScale, maxHeight = maxScale,
                noiseSpread = 0.4f,
                healthyColor = Color.white, dryColor = Color.white,
            };
        }
    }
}
