#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Game.Characters;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// Walks the infected doctor in a running game and checks his coat physics (D-162). With the environment variable
    /// DOCTOR_FRAMES set to a folder it also films the walk from three sides, one picture per thirtieth of a second.
    /// </summary>
    public class DoctorWalkTests
    {
        const string k_Prefab = "Assets/_Game/Art/Characters/Doctor/Prefabs/ZMB_InfectedDoctor.prefab";
        const float k_Pace = 0.9f;

        GameObject m_Stage;
        RenderTexture[] m_Films;
        Camera[] m_Cameras;

        [SetUp]
        public void SetUp()
        {
            Time.captureFramerate = 60;
            m_Stage = new GameObject("Stage");
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Object.Destroy(m_Stage);
            foreach (RenderTexture t in m_Films) t.Release();
        }

        [UnityTest]
        public IEnumerator CoatSwingsWithTheWalk()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_Prefab);
            Assert.IsNotNull(prefab, "build him with tools/unity.sh doctor");
            string folder = System.Environment.GetEnvironmentVariable("DOCTOR_FRAMES");
            bool film = !string.IsNullOrEmpty(folder);
            BuildStage();
            GameObject doctor = Object.Instantiate(prefab, m_Stage.transform);
            var animator = doctor.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var coat = doctor.GetComponent<CoatPhysics>();
            Transform hips = Find(doctor, "Pelvis"), belly = Find(doctor, "Waist"), hand = Find(doctor, "L_Hand");
            Assert.IsTrue(animator.isHuman);
            var body = doctor.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "Doctor_Body_LOD2");
            var baked = new Mesh();
            var lowest = new System.Collections.Generic.List<float>();
            if (film) Directory.CreateDirectory(folder);

            float speed = 0f, least = float.MaxValue, most = float.MinValue, longest = 0f, handLow = float.MaxValue, handHigh = float.MinValue, shirt = 0f;
            float length = 0f, bellyLength = (belly.position - hips.position).magnitude;
            int frames = film ? 720 : 300, running = 0;
            for (int f = 0; f < frames; f++)
            {
                // Stand, walk, stop, walk on in a curve, then strike.
                float s = f / 60f;
                bool walking = s is > 1f and < 5.5f || s is > 6.5f and < 10f;
                speed = Mathf.MoveTowards(speed, walking ? k_Pace : 0f, 2.5f / 60f);
                animator.SetFloat("Speed", speed);
                if (f == 620) animator.SetTrigger("Attack");
                if (s is > 6.8f and < 8.8f) doctor.transform.Rotate(0f, -20f / 60f, 0f);
                doctor.transform.position += doctor.transform.forward * (speed / 60f);
                Aim(doctor.transform);
                yield return null;

                if (coat.Running) running++;
                if (f > 90 && f < 300)
                {
                    if (f % 4 == 0) lowest.Add(LowestPoint(body, baked));
                    Vector3[] p = coat.Points;
                    int n = coat.PointsPerChain;
                    for (int c = 0; c < p.Length / n; c++)
                    {
                        Vector3 hang = Quaternion.Inverse(doctor.transform.rotation) * (p[c * n + n - 1] - p[c * n]);
                        if (c == 4) { least = Mathf.Min(least, hang.z); most = Mathf.Max(most, hang.z); }
                        float l = 0f;
                        for (int j = 1; j < n; j++) l += Vector3.Distance(p[c * n + j], p[c * n + j - 1]);
                        if (c == 4) { if (length == 0f) length = l; longest = Mathf.Max(longest, Mathf.Abs(l / length - 1f)); }
                    }
                    handLow = Mathf.Min(handLow, hand.position.y);
                    handHigh = Mathf.Max(handHigh, hand.position.y);
                    shirt = Mathf.Max(shirt, Mathf.Abs((belly.position - hips.position).magnitude / bellyLength - 1f));
                }
                if (film && f % 2 == 0) Shoot($"{folder}/walk_{f / 2:000}.jpg");
            }
            Object.Destroy(baked);
            TestContext.WriteLine($"lowest shoe point {lowest.Min() * 100f:F1} to {lowest.Max() * 100f:F1} cm, average {lowest.Average() * 100f:F1}");
            TestContext.WriteLine($"hem swing {(most - least) * 100f:F1} cm, coat stretch {longest * 100f:F2} %, belly stretch {shirt * 100f:F2} %, hand travels {(handHigh - handLow) * 100f:F1} cm, physics on {running}/{frames} frames");
            Assert.Less(Mathf.Max(lowest.Max(), -lowest.Min()), 0.025f, "his shoes should stand on the floor");
            Assert.Greater(running, frames * 9 / 10, "physics should run while he is in view");
            Assert.Greater(most - least, 0.02f, "the hem should swing while he walks");
            Assert.Less(longest, 0.01f, "the coat should not stretch");
            Assert.Less(shirt, 0.01f, "the stomach should not stretch when the arms move");
        }

        static float LowestPoint(SkinnedMeshRenderer body, Mesh baked)
        {
            body.BakeMesh(baked, true);
            Matrix4x4 m = body.transform.localToWorldMatrix;
            return baked.vertices.Min(v => m.MultiplyPoint3x4(v).y);
        }

        static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>().First(t => t.name == name);

        void BuildStage()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(m_Stage.transform);
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, 150f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.42f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.17f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(m_Stage.transform);
            floor.transform.localScale = Vector3.one * 6f;
            var tiles = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            Color a = new(0.3f, 0.31f, 0.32f), b = new(0.36f, 0.37f, 0.38f);
            tiles.SetPixels(new[] { a, b, b, a });
            tiles.Apply();
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", tiles);
            material.SetTextureScale("_BaseMap", Vector2.one * 60f);
            material.SetFloat("_Smoothness", 0.1f);
            floor.GetComponent<Renderer>().sharedMaterial = material;

            m_Films = new RenderTexture[3];
            m_Cameras = new Camera[3];
            for (int i = 0; i < 3; i++)
            {
                var camera = new GameObject("Camera" + i).AddComponent<Camera>();
                camera.transform.SetParent(m_Stage.transform);
                if (i == 0) camera.tag = "MainCamera";
                m_Films[i] = new RenderTexture(1280, 2160, 24);
                camera.targetTexture = m_Films[i];
                camera.fieldOfView = 34f;
                camera.nearClipPlane = 0.1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.62f, 0.66f, 0.7f);
                camera.allowHDR = true;
                m_Cameras[i] = camera;
            }
        }

        /// <summary>Front quarter, side and back, following him without turning with him.</summary>
        void Aim(Transform doctor)
        {
            float[] angles = { 145f, 90f, 20f };
            for (int i = 0; i < 3; i++)
            {
                Quaternion look = Quaternion.Euler(4f, angles[i], 0f);
                m_Cameras[i].transform.SetPositionAndRotation(doctor.position + Vector3.up * 0.9f - look * Vector3.forward * 3.6f, look);
            }
        }

        void Shoot(string path)
        {
            var image = new Texture2D(3840, 2160, TextureFormat.RGB24, false);
            for (int i = 0; i < 3; i++)
            {
                RenderTexture.active = m_Films[i];
                image.ReadPixels(new Rect(0, 0, 1280, 2160), i * 1280, 0);
            }
            RenderTexture.active = null;
            File.WriteAllBytes(path, image.EncodeToJPG(92));
            Object.Destroy(image);
        }
    }
}
#endif
