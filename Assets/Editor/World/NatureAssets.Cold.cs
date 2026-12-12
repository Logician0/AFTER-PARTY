using System.Linq;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Trees and rocks of the snow mountain (D-154), all from Poly Haven CC0 models: firs (tools/art/blender_fir.py),
    /// photographed mountain walls, boulders and dead wood, drawn with Game/SnowCovered so snow lies on them.
    /// </summary>
    public static partial class NatureAssets
    {
        delegate void AddKind(ScatterKind kind, params GameObject[] prefabs);

        static void CreateCold(AddKind kind)
        {
            const string fir = k_Nature + "/fir_tree_01";
            Material boughs = Snowy("M_FirBoughs", $"{fir}/T_FirBoughs_diff.png", $"{fir}/T_FirBoughs_nor.png", new Color(0.62f, 0.78f, 0.66f), 0.15f, 0.47f, 1.6f, foliage: true);
            Material bark = Snowy("M_FirBark", $"{fir}/fir_bark_diff_1k.jpg", $"{fir}/fir_bark_nor_gl_1k.jpg", new Color(0.8f, 0.78f, 0.78f), 0.3f, 0.42f, 2f);
            Material[] wood = { bark, boughs };
            // Open grown trees with boughs to the ground are the rule; the tall forest firs stand among them.
            kind(ScatterKind.Fir,
                Fir("Fir_0", 3, 1.35f, wood), Fir("Fir_1", 3, 1.1f, wood), Fir("Fir_2", 4, 1.45f, wood), Fir("Fir_3", 0, 0.95f, wood),
                Fir("Fir_4", 5, 1.5f, wood), Fir("Fir_5", 1, 1f, wood), Fir("Fir_6", 2, 0.9f, wood));
            kind(ScatterKind.YoungFir, Fir("YoungFir_0", 3, 0.42f, wood), Fir("YoungFir_1", 4, 0.5f, wood), Fir("YoungFir_2", 5, 0.45f, wood));

            Material boulder = SnowyScan("boulder_01", 0.62f), rock = SnowyScan("rock_07", 0.62f);
            Material wall = SnowyScan("mountainside", 0.6f), cliff = SnowyScan("namaqualand_cliff_02", 0.6f);
            kind(ScatterKind.SnowBoulder,
                Tree("SnowBoulder_0", Scan("boulder_01_a", 1.7f), new[] { boulder }, null, lod: true),
                Tree("SnowBoulder_1", Scan("rock_07_a", 8f), new[] { rock }, null, lod: true));
            kind(ScatterKind.SnowCliff,
                Wall("SnowCliff_0", "mountainside", 1.25f, wall), Wall("SnowCliff_1", "namaqualand_cliff_02", 0.8f, cliff), Wall("SnowCliff_2", "mountainside", 0.85f, wall));
            kind(ScatterKind.DeadLog,
                Tree("DeadLog_0", Scan("dead_tree_trunk_a", 1.6f), new[] { SnowyScan("dead_tree_trunk", 0.55f) }, null, lod: true),
                Tree("DeadLog_1", Scan("tree_stump_01_a", 1f), new[] { SnowyScan("tree_stump_01", 0.5f) }, null, lod: true));
        }

        static Material SnowyScan(string asset, float snow) =>
            Snowy("M_Snow_" + asset, $"{k_Nature}/{asset}/{asset}_diff_1k.jpg", $"{k_Nature}/{asset}/{asset}_nor_gl_1k.jpg", new Color(0.8f, 0.83f, 0.88f), 0.75f, snow, 0.9f);

        /// <summary>A surface with snow on it: how much colour is taken out, how much snow lies, noise patches per metre.</summary>
        internal static Material Snowy(string name, string diffuse, string normal, Color tint, float grey, float snow, float patches, bool foliage = false)
        {
            string path = $"{k_Folder}/{name}.mat";
            var shader = Shader.Find("Game/SnowCovered");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", Texture(diffuse, false, foliage, foliage ? 2048 : 1024));
            material.SetTexture("_BumpMap", Texture(normal, true, false, foliage ? 2048 : 1024));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Grey", grey);
            material.SetFloat("_SnowAmount", snow);
            material.SetFloat("_SnowScale", patches);
            material.SetFloat("_Foliage", foliage ? 1f : 0f);
            material.SetFloat("_WindStrength", foliage ? 0.05f : 0f);
            material.SetFloat("_Cull", (float)(foliage ? CullMode.Off : CullMode.Back));
            if (foliage) material.EnableKeyword("_FOLIAGE"); else material.DisableKeyword("_FOLIAGE");
            material.SetOverrideTag("RenderType", foliage ? "TransparentCutout" : "Opaque");
            material.renderQueue = (int)(foliage ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A fir with a far copy; its boughs are lit as one soft crown (normals up and away from the trunk).</summary>
        static GameObject Fir(string name, int source, float scale, Material[] materials)
        {
            Mesh near = Crown(Scan($"fir_{source}", "fir_tree_01", scale)), far = Crown(Scan($"fir_{source}_far", "fir_tree_01", scale));
            float height = near.bounds.max.y;
            return WithFarCopy(name, near, far, materials, 0.2f, go =>
            {
                var trunk = go.AddComponent<CapsuleCollider>();
                trunk.radius = Mathf.Max(0.1f, height * 0.013f);
                trunk.height = height * 0.8f;
                trunk.center = Vector3.up * height * 0.4f;
            });
        }

        static Mesh Crown(Mesh mesh)
        {
            Vector3[] v = mesh.vertices, n = mesh.normals;
            foreach (int i in mesh.GetTriangles(1).Distinct())
            {
                Vector3 away = new Vector3(v[i].x, 0f, v[i].z).normalized, up = n[i].y < 0f ? -n[i] : n[i];
                n[i] = (up + Vector3.up * 0.35f + away * 0.45f).normalized;
            }
            mesh.normals = n;
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>A photographed rock wall leaned back against the slope and sunk into it, facing +z (turned downhill by the scatter).</summary>
        static GameObject Wall(string name, string asset, float scale, Material material)
        {
            Mesh near = Lean(Scan(asset + "_a", asset, scale)), far = Lean(Scan(asset + "_far", asset, scale));
            return WithFarCopy(name, near, far, new[] { material }, 0.3f, go => go.AddComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{k_Folder}/Mesh_{name}_far.asset"));
        }

        static Mesh Lean(Mesh mesh)
        {
            Bounds b = mesh.bounds;
            // Which way the wall looks: the side its faces point to.
            Vector3 sum = mesh.normals.Aggregate(Vector3.zero, (a, c) => a + c);
            float yaw = -Mathf.Atan2(sum.x, sum.z) * Mathf.Rad2Deg;
            Quaternion turn = Quaternion.Euler(-34f, 0f, 0f) * Quaternion.Euler(0f, yaw, 0f);
            Vector3 pivot = new Vector3(b.center.x, b.center.y, b.center.z);
            Vector3[] v = mesh.vertices, n = mesh.normals;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = turn * (v[i] - pivot);
                n[i] = turn * n[i];
            }
            mesh.vertices = v;
            mesh.normals = n;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static GameObject WithFarCopy(string name, Mesh near, Mesh far, Material[] materials, float switchAt, System.Action<GameObject> collide)
        {
            var root = new GameObject(name);
            var lods = new LOD[2];
            for (int k = 0; k < 2; k++)
            {
                Mesh mesh = k == 0 ? near : far;
                mesh.name = k == 0 ? name : name + "_far";
                int triangles = mesh.triangles.Length / 3;
                mesh = SaveMesh(mesh);
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = Enumerable.Range(0, mesh.subMeshCount).Select(i => materials[Mathf.Min(i, materials.Length - 1)]).ToArray();
                lods[k] = new LOD(k == 0 ? switchAt : 0.008f, new Renderer[] { renderer });
                Debug.Log($"[NatureAssets] {mesh.name}: {triangles} tris, {mesh.bounds.size}");
            }
            collide(root);
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_Folder}/P_{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
