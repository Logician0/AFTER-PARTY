using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Dresses the island's waterfall (Owner, D-152): for each drop two sheets of falling water that leap clear of the rock,
    /// foam spreading over the pool, mist and spray, rock faces on the cliff and boulders at the foot.
    /// </summary>
    public static class WaterfallBuilder
    {
        const string k_Folder = "Assets/_Game/Data/World/Water";
        const string k_Nature = "Assets/_Game/Art/World/Generated";

        public static void Build(WorldPlan plan)
        {
            var root = new GameObject("Waterfall").transform;
            Directory.CreateDirectory(k_Folder);
            for (int i = 0; i < plan.Falls.Count; i++)
            {
                Waterfall fall = plan.Falls[i];
                var parent = new GameObject($"Fall {i + 1}").transform;
                parent.SetParent(root, false);
                parent.SetPositionAndRotation(fall.Top, Quaternion.LookRotation(fall.Forward)); // local +z is the way the water leaps
                float leap = 2.2f + fall.Drop * 0.09f;
                Sheet(parent, $"Sheet_{i}_0", fall, leap, 0f, 1f, 0.95f, i * 13.7f);
                Sheet(parent, $"Sheet_{i}_1", fall, leap + 0.6f, 0.15f, 0.82f, 0.6f, i * 13.7f + 41f);
                Foam(parent, $"Foam_{i}", fall, leap, Mathf.Min(fall.Width * 1.25f, 14f));
                Mist(parent, "Mist", new Vector3(0f, 0.8f - fall.Drop, leap + 0.5f), fall.Width, 26f, new Vector2(3f, 7f), new Vector2(2.6f, 4.6f), 0.1f, 1.6f);
                Mist(parent, "Spray", new Vector3(0f, 0.2f - fall.Drop, leap), fall.Width, 60f, new Vector2(0.5f, 1.5f), new Vector2(0.5f, 1.1f), 0.22f, 4.2f);
                Rocks(parent, plan, fall, leap, new System.Random(WorldBuilder.k_Seed + 900 + i));
            }
            if (plan.Falls.Count > 0)
                Debug.Log($"[WaterfallBuilder] {plan.Falls.Count} drops, {plan.Falls[0].Top.y - plan.Falls[plan.Falls.Count - 1].PoolY:F0} m in all, at {plan.Falls[0].Top:F0}");
        }

        static Material Water(string name, float seed, float opacity, float width, float drop, float poolReach)
        {
            string path = $"{k_Folder}/M_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Game/Waterfall"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Seed", seed);
            material.SetFloat("_Opacity", opacity);
            material.SetFloat("_Width", width);
            material.SetFloat("_Drop", drop);
            material.SetFloat("_Pool", poolReach > 0f ? 1f : 0f);
            material.SetFloat("_Reach", Mathf.Max(poolReach, 1f));
            material.renderQueue = (int)RenderQueue.Transparent + 10;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>One curtain along the path of thrown water: leap metres out after the whole drop, wider at the foot.</summary>
        static void Sheet(Transform parent, string name, Waterfall fall, float leap, float lift, float part, float opacity, float seed)
        {
            const int cols = 28, rows = 44;
            float width = fall.Width * part, drop = fall.Drop + 0.4f;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float s = r / (float)rows, down = s * s * drop; // closer rows at the lip, where the curve bends most
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols - 0.5f, x = u * width * (1f + 0.22f * s);
                    float lobes = (Mathf.PerlinNoise(u * 5f + seed, 0.5f) - 0.5f) * 1.6f * s;
                    vertices.Add(new Vector3(x, lift * (1f - s) + 0.04f - down, -0.5f * (1f - s) + leap * s + lobes));
                    uvs.Add(new Vector2(u * width, down));
                }
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int v = r * (cols + 1) + c;
                triangles.AddRange(new[] { v, v + 1, v + cols + 1, v + 1, v + cols + 2, v + cols + 1 });
            }
            Renderer(parent, name, vertices, uvs, triangles, Water(name, seed, opacity, width, fall.Drop, 0f), Vector3.zero);
        }

        static void Foam(Transform parent, string name, Waterfall fall, float leap, float reach)
        {
            var vertices = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { Vector2.zero };
            var triangles = new List<int>();
            const int sides = 36;
            for (int k = 0; k < sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2f;
                var p = new Vector2(Mathf.Cos(a) * reach, Mathf.Sin(a) * reach);
                vertices.Add(new Vector3(p.x, 0f, Mathf.Max(p.y, -leap - 0.6f)));
                uvs.Add(new Vector2(p.x, Mathf.Max(p.y, -leap - 0.6f)));
                triangles.AddRange(new[] { 0, 1 + (k + 1) % sides, 1 + k });
            }
            Renderer(parent, name, vertices, uvs, triangles, Water(name, fall.Top.x, 0.9f, 1f, 1f, reach), new Vector3(0f, 0.06f - fall.Drop, leap));
        }

        static void Renderer(Transform parent, string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Material material, Vector3 at)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(1.5f); // the sheet billows
            mesh.bounds = bounds;
            string path = $"{k_Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal static void Mist(Transform parent, string name, Vector3 at, float width, float rate, Vector2 size, Vector2 life, float alpha, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-62f, 0f, 0f); // up and outward
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.92f, 0.96f, 1f, alpha);
            main.gravityModifier = 0.04f * speed;
            main.maxParticles = 400;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width * 1.1f, 1.5f, 0.4f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.3f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MistMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sortingFudge = -5f;
        }

        /// <summary>A jet of water standing in a pond, falling back on itself.</summary>
        internal static void Fountain(Transform parent, Vector3 at, float height)
        {
            float speed = Mathf.Sqrt(2f * 9.81f * height);
            Mist(parent, "Fountain", at, 0.25f, 90f, new Vector2(0.25f, 0.7f), new Vector2(speed / 9.81f * 1.6f, speed / 9.81f * 2f), 0.35f, speed);
            Transform jet = parent.GetChild(parent.childCount - 1);
            jet.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = jet.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.88f, speed);
            main.gravityModifier = 1f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.1f;
            shape.scale = Vector3.one;
        }

        static Material MistMaterial() => SoftMaterial($"{k_Folder}/M_Mist.mat", "Assets/_Game/Art/World/Water/T_SoftDot.png", 128);

        /// <summary>Alpha blended particle material for a soft sprite (mist, snowflakes, breath, smoke).</summary>
        internal static Material SoftMaterial(string path, string texture, int size)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", NatureAssets.Texture(texture, false, true, size));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent + 20;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Rock faces over the cut cliff beside and behind the water, boulders on the lip and round the pool.</summary>
        static void Rocks(Transform parent, WorldPlan plan, Waterfall fall, float leap, System.Random random)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float half = fall.Width * 0.5f;
            for (int side = -1; side <= 1; side += 2)
                for (float out_ = 0f; out_ < 15f; out_ += 4.5f)
                {
                    float x = side * (half + 1.6f + out_);
                    for (float y = -fall.Drop; y < 1f; y += 5f)
                    {
                        Vector3 p = parent.TransformPoint(new Vector3(x + R(-0.6f, 0.6f), 0f, 0f));
                        // Walk outward until the ground has dropped to this height: that is the cliff face.
                        float z = -1f, level = fall.Top.y + y + 2.5f;
                        while (z < 9f && plan.Map.Sample(p.x + fall.Forward.x * z, p.z + fall.Forward.z * z) > level) z += 0.5f;
                        if (z >= 9f || z <= -1f) continue; // open air or inside the hill
                        Rock(parent, random.Next(2) == 0 ? "P_RockFace_0" : "P_RockFace_1", new Vector3(x, y - 1f, z - 0.7f), R(7f, 9.5f), 180f + R(-25f, 25f), R(-6f, 6f));
                    }
                }
            for (int side = -1; side <= 1; side += 2) // rock lining the gorge walls in front of the water
                for (float z = 3f; z < 22f; z += 5f)
                    for (float y = -fall.Drop; y < 0f; y += 5.5f)
                    {
                        float x = half + 2.5f, level = fall.Top.y + y + 2.5f;
                        while (x < half + 24f)
                        {
                            Vector3 p = parent.TransformPoint(new Vector3(side * x, 0f, z));
                            if (plan.Map.Sample(p.x, p.z) > level) break;
                            x += 0.5f;
                        }
                        if (x >= half + 24f || x < half + 3f) continue;
                        Rock(parent, random.Next(2) == 0 ? "P_RockFace_0" : "P_RockFace_1", new Vector3(side * (x + 0.9f), y - 1f, z + R(-0.8f, 0.8f)), R(6.5f, 8.5f), side * 90f + R(-22f, 22f), R(-5f, 5f));
                    }
            for (int side = -1; side <= 1; side += 2) // shoulders that pinch the water at the lip
                Rock(parent, "P_Boulder_1", new Vector3(side * (half + 0.9f), -1.5f, -0.4f), R(2.6f, 3.4f), R(0f, 360f), R(-8f, 8f));
            for (float y = -fall.Drop; y < -8f; y += 5f) // dark rock behind the curtain
                for (float x = -half; x <= half; x += 4.2f)
                    Rock(parent, "P_RockFace_1", new Vector3(x, y - 1f, -1.4f), R(6f, 7.5f), 180f + R(-15f, 15f), 0f);
            for (int k = 0; k < 11; k++) // the pool's edge and stones in the splash
            {
                float a = Mathf.Lerp(-0.15f, Mathf.PI + 0.15f, k / 10f);
                bool wet = k % 5 == 2;
                float reach = wet ? half * 0.85f : half + R(2.5f, 5f);
                Rock(parent, k % 2 == 0 ? "P_Boulder_0" : "P_Boulder_1", new Vector3(Mathf.Cos(a) * reach, -fall.Drop - (wet ? 0.9f : 0.6f), leap + Mathf.Sin(a) * reach * (wet ? 0.3f : 0.75f)),
                    wet ? R(1.6f, 2.4f) : R(1.4f, 3f), R(0f, 360f), R(-10f, 10f));
            }
        }

        /// <summary>A rock prefab scaled to a height in metres, its foot at the point (local to the fall).</summary>
        static void Rock(Transform parent, string prefabName, Vector3 foot, float height, float yaw, float roll)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Nature}/{prefabName}.prefab");
            if (prefab == null) return;
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Bounds bounds = rock.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            float scale = height / Mathf.Max(0.1f, bounds.size.y);
            rock.transform.localScale = Vector3.one * scale;
            rock.transform.localRotation = Quaternion.Euler(0f, yaw, roll);
            rock.transform.localPosition = foot + Vector3.up * (-bounds.min.y * scale);
            foreach (MeshFilter filter in rock.GetComponentsInChildren<MeshFilter>())
                if (rock.GetComponentInChildren<Collider>() == null) filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            foreach (Transform t in rock.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
