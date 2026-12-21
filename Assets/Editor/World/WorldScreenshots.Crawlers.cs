using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    public static partial class WorldScreenshots
    {
        /// <summary>Crawling zombies in every part of their clips, for review (D-168).</summary>
        public static void CaptureCrawlers()
        {
            Characters.CrawlerAssets.Build();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, 40f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;
            ground.GetComponent<Renderer>().sharedMaterial = BuildingMaterials.Textured("M_B_Deck", "brown_planks_05", new Color(0.85f, 0.72f, 0.58f), 1f);
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Characters/Animations/ZMB_Crawl.fbx").OfType<AnimationClip>().ToArray();
            (string id, string clip)[] rows = { ("casual_m", "Crawl_Fwd_Loop"), ("business_m", "Crawl_Attack"), ("worker", "Crawl_Death") };
            AnimationMode.StartAnimationMode();
            for (int row = 0; row < rows.Length; row++)
            {
                AnimationClip clip = clips.First(c => c.name == rows[row].clip);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Characters/Humans/Prefabs/ZMB_{rows[row].id}.prefab");
                for (int i = 0; i < 4; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.SetPositionAndRotation(new Vector3((i - 1.5f) * 1.7f, 0f, row * 2.9f), Quaternion.Euler(0f, 150f, 0f));
                    AnimationMode.SampleAnimationClip(go, clip, clip.length * (i + 0.5f) / 4f);
                    Transform head = go.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
                    Debug.Log($"[WorldScreenshots] {clip.name} {i}: head at {head.position.y:F2} m, crown points up by {head.up.y:F2}");
                }
            }
            for (int i = 0; i < 2; i++) // the first picture warms up: textures stream in
            {
                Shot("crawlers", new Vector3(0f, 2.6f, -4.6f), Quaternion.Euler(24f, 0f, 0f), 55f);
                Shot("crawlers_close", new Vector3(-1.6f, 0.75f, -2.6f), Quaternion.Euler(12f, 0f, 0f), 50f);
            }
            AnimationMode.StopAnimationMode();
            Debug.Log("[WorldScreenshots] Wrote crawler shots to " + k_Folder);
        }
    }
}
