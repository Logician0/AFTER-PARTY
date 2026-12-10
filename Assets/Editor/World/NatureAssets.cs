using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Placeholder nature props, one prefab per ScatterKind: flat shaded low poly meshes built in code (trunk and
    /// foliage submeshes), URP Lit materials with instancing, capsule colliders on solid props. Replaced by real
    /// art later (Bible Part 12); the scatter rules stay.
    /// </summary>
    public static class NatureAssets
    {
        const string k_Folder = "Assets/_Game/Art/World/Generated";

        /// <summary>Creates or refreshes the prefabs; index = (int)ScatterKind.</summary>
        public static GameObject[] CreatePrefabs()
        {
            Directory.CreateDirectory(k_Folder);
            Material bark = Mat("M_Bark", new Color(0.33f, 0.24f, 0.16f));
            Material needles = Mat("M_Needles", new Color(0.12f, 0.26f, 0.14f));
            Material leaves = Mat("M_Leaves", new Color(0.24f, 0.40f, 0.15f));
            Material bush = Mat("M_Bush", new Color(0.27f, 0.37f, 0.16f));
            Material cactus = Mat("M_Cactus", new Color(0.30f, 0.45f, 0.25f));
            Material rock = Mat("M_Rock", new Color(0.46f, 0.44f, 0.41f));
            Material deadWood = Mat("M_DeadWood", new Color(0.36f, 0.33f, 0.29f));

            var prefabs = new GameObject[System.Enum.GetValues(typeof(ScatterKind)).Length];
            prefabs[(int)ScatterKind.Conifer] = Save(ScatterKind.Conifer, Conifer(), new[] { bark, needles }, capsule: (0.4f, 8f));
            prefabs[(int)ScatterKind.Broadleaf] = Save(ScatterKind.Broadleaf, Broadleaf(), new[] { bark, leaves }, capsule: (0.45f, 7f));
            prefabs[(int)ScatterKind.Bush] = Save(ScatterKind.Bush, Blob("Bush", new Vector3(0f, 0.55f, 0f), new Vector3(1.1f, 0.8f, 1.1f), 0.25f, 11), new[] { bush }, capsule: null);
            prefabs[(int)ScatterKind.Cactus] = Save(ScatterKind.Cactus, Cactus(), new[] { cactus }, capsule: (0.4f, 3.2f));
            prefabs[(int)ScatterKind.Rock] = Save(ScatterKind.Rock, Blob("Rock", new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.6f, 0.8f), 0.35f, 23), new[] { rock }, capsule: (0.6f, 1.2f));
            prefabs[(int)ScatterKind.Boulder] = Save(ScatterKind.Boulder, Blob("Boulder", new Vector3(0f, 0.7f, 0f), new Vector3(2.6f, 1.9f, 2.2f), 0.3f, 37), new[] { rock }, capsule: (1.9f, 3.8f));
            prefabs[(int)ScatterKind.DeadTree] = Save(ScatterKind.DeadTree, DeadTree(), new[] { deadWood }, capsule: (0.35f, 6f));
            AssetDatabase.SaveAssets();
            return prefabs;
        }

        // ── Shapes (triangle soup per submesh: unshared vertices give flat shading) ──

        sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int>[] Triangles;
            public Builder(int submeshes)
            {
                Triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) Triangles[i] = new List<int>();
            }

            public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c)
            {
                Triangles[sub].Add(Vertices.Count); Vertices.Add(a);
                Triangles[sub].Add(Vertices.Count); Vertices.Add(b);
                Triangles[sub].Add(Vertices.Count); Vertices.Add(c);
            }

            /// <summary>Tapered tube from a to b, optionally closed with a cone tip.</summary>
            public void Tube(int sub, Vector3 a, Vector3 b, float ra, float rb, int sides, bool cap = true)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(axis, u);
                for (int s = 0; s < sides; s++)
                {
                    float t0 = s / (float)sides * Mathf.PI * 2f, t1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 d0 = u * Mathf.Cos(t0) + v * Mathf.Sin(t0), d1 = u * Mathf.Cos(t1) + v * Mathf.Sin(t1);
                    Vector3 a0 = a + d0 * ra, a1 = a + d1 * ra, b0 = b + d0 * rb, b1 = b + d1 * rb;
                    if (rb > 0.001f) { Tri(sub, a0, b0, b1); Tri(sub, a0, b1, a1); }
                    else Tri(sub, a0, b, a1);
                    if (cap && rb > 0.001f) Tri(sub, b0, b, b1);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = Triangles.Length };
                mesh.SetVertices(Vertices);
                for (int i = 0; i < Triangles.Length; i++) mesh.SetTriangles(Triangles[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static Mesh Conifer()
        {
            var b = new Builder(2);
            b.Tube(0, new Vector3(0f, -0.6f, 0f), new Vector3(0f, 2.2f, 0f), 0.28f, 0.2f, 6);
            b.Tube(1, new Vector3(0f, 1.4f, 0f), new Vector3(0f, 4.9f, 0f), 2.2f, 0f, 8);
            b.Tube(1, new Vector3(0f, 3.4f, 0f), new Vector3(0f, 6.6f, 0f), 1.7f, 0f, 8);
            b.Tube(1, new Vector3(0f, 5.3f, 0f), new Vector3(0f, 8.2f, 0f), 1.15f, 0f, 7);
            return b.ToMesh("Conifer");
        }

        static Mesh Broadleaf()
        {
            var b = new Builder(2);
            b.Tube(0, new Vector3(0f, -0.6f, 0f), new Vector3(0.1f, 4.2f, 0f), 0.34f, 0.2f, 6);
            AddBlob(b, 1, new Vector3(0.1f, 5.4f, 0f), new Vector3(2.9f, 2.3f, 2.7f), 0.22f, 5);
            AddBlob(b, 1, new Vector3(1.3f, 4.6f, 0.6f), new Vector3(1.6f, 1.3f, 1.5f), 0.22f, 6);
            return b.ToMesh("Broadleaf");
        }

        static Mesh Cactus()
        {
            var b = new Builder(1);
            b.Tube(0, new Vector3(0f, -0.4f, 0f), new Vector3(0f, 3f, 0f), 0.3f, 0.26f, 7);
            b.Tube(0, new Vector3(0f, 1.3f, 0f), new Vector3(0.75f, 1.45f, 0f), 0.17f, 0.17f, 6, cap: false);
            b.Tube(0, new Vector3(0.75f, 1.4f, 0f), new Vector3(0.75f, 2.4f, 0f), 0.17f, 0.15f, 6);
            b.Tube(0, new Vector3(0f, 1.8f, 0f), new Vector3(-0.6f, 1.9f, 0f), 0.15f, 0.15f, 6, cap: false);
            b.Tube(0, new Vector3(-0.6f, 1.85f, 0f), new Vector3(-0.6f, 2.6f, 0f), 0.15f, 0.13f, 6);
            return b.ToMesh("Cactus");
        }

        static Mesh DeadTree()
        {
            var b = new Builder(1);
            b.Tube(0, new Vector3(0f, -0.6f, 0f), new Vector3(0.2f, 5.6f, 0.1f), 0.32f, 0.1f, 6);
            b.Tube(0, new Vector3(0.05f, 2.6f, 0f), new Vector3(1.6f, 4.2f, 0.3f), 0.13f, 0.04f, 5);
            b.Tube(0, new Vector3(0.1f, 3.4f, 0f), new Vector3(-1.2f, 4.9f, -0.5f), 0.11f, 0.03f, 5);
            b.Tube(0, new Vector3(0.15f, 4.3f, 0.05f), new Vector3(0.6f, 5.6f, 1.1f), 0.08f, 0.02f, 5);
            return b.ToMesh("DeadTree");
        }

        /// <summary>A noisy ellipsoid on its own (bush or rock).</summary>
        static Mesh Blob(string name, Vector3 centre, Vector3 radii, float roughness, int seed)
        {
            var b = new Builder(1);
            AddBlob(b, 0, centre, radii, roughness, seed);
            return b.ToMesh(name);
        }

        /// <summary>Low poly sphere (8 by 6) with seeded radial noise, scaled to the radii.</summary>
        static void AddBlob(Builder b, int sub, Vector3 centre, Vector3 radii, float roughness, int seed)
        {
            const int rings = 6, segments = 8;
            var random = new System.Random(seed);
            var points = new Vector3[(rings + 1) * segments];
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s < segments; s++)
            {
                float phi = r / (float)rings * Mathf.PI, theta = s / (float)segments * Mathf.PI * 2f + (r % 2) * 0.4f;
                var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                float noise = 1f + ((float)random.NextDouble() * 2f - 1f) * roughness;
                if (r == 0 || r == rings) noise = 1f - roughness * 0.3f;
                points[r * segments + s] = centre + Vector3.Scale(dir * noise, radii);
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int s1 = (s + 1) % segments;
                Vector3 a = points[r * segments + s], c = points[r * segments + s1];
                Vector3 d = points[(r + 1) * segments + s], e = points[(r + 1) * segments + s1];
                if (r > 0) b.Tri(sub, a, c, d);
                if (r < rings - 1) b.Tri(sub, c, e, d);
            }
        }

        // ── Assets ──

        static Material Mat(string name, Color color)
        {
            string path = $"{k_Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", EditorTextures.White());
            material.SetFloat("_Smoothness", 0.08f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Save(ScatterKind kind, Mesh mesh, Material[] materials, (float radius, float height)? capsule)
        {
            string meshPath = $"{k_Folder}/Mesh_{kind}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(kind.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            var used = new Material[mesh.subMeshCount];
            for (int i = 0; i < used.Length; i++) used[i] = materials[Mathf.Min(i, materials.Length - 1)];
            renderer.sharedMaterials = used;
            renderer.shadowCastingMode = kind == ScatterKind.Bush || kind == ScatterKind.Rock ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (capsule.HasValue)
            {
                var collider = go.AddComponent<CapsuleCollider>();
                collider.radius = capsule.Value.radius;
                collider.height = capsule.Value.height;
                collider.center = new Vector3(0f, capsule.Value.height * 0.5f - (ScatterPlanner.IsRock(kind) ? capsule.Value.radius * 0.6f : 0f), 0f);
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{k_Folder}/P_{kind}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
