using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Characters;
using Game.Dev;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// The playable character the Owner chose (Leather Jacket Man, CGTrader item 6099796, Mixamo rig; D-164). Imports his
    /// model (made game ready by tools/art/blender_hero.py) as a humanoid with Unity's own Mixamo bone mapping, his own
    /// idle from the source file, and gives him the shared player Animator (AdrianAssets) with that idle. Builds his
    /// player prefab and the development test scene, and films every animation on him for review.
    /// Rerunnable: tools/unity.sh hero, tools/unity.sh hero-shots.
    /// </summary>
    public static class HeroAssets
    {
        const string k_Root = "Assets/_Game/Art/Characters/Hero";
        const string k_Model = k_Root + "/Models/CHR_Hero.fbx";
        const string k_Idle = k_Root + "/Animations/HERO_Idle.fbx";
        const string k_Controller = k_Root + "/AC_Hero.controller";
        public const string k_Visual = k_Root + "/Prefabs/CHR_Hero.prefab";
        public const string k_Player = k_Root + "/Prefabs/PLR_Hero_ThirdPerson.prefab";
        public const float k_Height = 1.85f;

        [MenuItem("Game/Characters/Build Hero Third Person")]
        public static void Build()
        {
            ImportModel();
            AnimationClip idle = ImportIdle();
            AdrianAssets.ImportClips();
            AnimatorController controller = AdrianAssets.BuildController(k_Controller, idle);
            GameObject visual = BuildVisual(controller);
            GameObject player = AdrianAssets.BuildPlayer(visual, k_Player, k_Height);
            AdrianAssets.BuildScene(player);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeroAssets] Built {k_Player} and {AdrianAssets.k_Scene}");
        }

        [MenuItem("Game/Dev/Open Animation Test Scene")]
        static void OpenScene()
        {
            if (!File.Exists(AdrianAssets.k_Scene)) Build();
            EditorSceneManager.OpenScene(AdrianAssets.k_Scene);
        }

        static void ImportModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(k_Model);
            if (importer == null) throw new FileNotFoundException("[HeroAssets] Missing " + k_Model + " (run tools/art/blender_hero.py)");
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // keeps the part names (head, body, hand, boot)
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; // Unity maps Mixamo bones by itself
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(k_Model).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new System.Exception("[HeroAssets] The humanoid avatar failed");
        }

        /// <summary>His own idle (Mixamo), in place: turning, height and travel all baked into the pose.</summary>
        static AnimationClip ImportIdle()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(k_Idle);
            if (importer == null) throw new FileNotFoundException("[HeroAssets] Missing " + k_Idle);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.SaveAndReimport();
            foreach (var take in importer.defaultClipAnimations) Debug.Log($"[HeroAssets] idle take {take.takeName} {take.firstFrame}-{take.lastFrame}");
            importer.clipAnimations = importer.defaultClipAnimations.OrderByDescending(c => c.lastFrame - c.firstFrame).Take(1).Select(clip =>
            {
                clip.name = "HERO_Idle";
                clip.loopTime = clip.loopPose = true;
                clip.lockRootRotation = clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = clip.keepOriginalPositionXZ = true;
                return clip;
            }).ToArray();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(k_Idle).OfType<AnimationClip>().First(c => c.name == "HERO_Idle");
        }

        static GameObject BuildVisual(AnimatorController controller)
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Model));
            go.name = "CHR_Hero";
            Transform Bone(string name) => go.GetComponentsInChildren<Transform>().First(t => t.name == name || t.name.EndsWith(":" + name));
            SkinnedMeshRenderer[] parts = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in parts)
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => Part(m.name.Split(' ')[0])).ToArray();
                r.rootBone = Bone("Hips");
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
                r.updateWhenOffscreen = false;
                r.quality = r.name.EndsWith("LOD0") ? SkinQuality.Bone4 : SkinQuality.Bone2;
            }
            Renderer[] Level(int n) => parts.Where(r => r.name.EndsWith("LOD" + n)).Cast<Renderer>().ToArray();
            var lods = go.GetComponent<LODGroup>();
            if (lods == null) lods = go.AddComponent<LODGroup>();
            lods.SetLODs(new[] { new LOD(0.4f, Level(0)), new LOD(0.12f, Level(1)), new LOD(0.01f, Level(2)) });
            lods.RecalculateBounds();

            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(k_Model).OfType<Avatar>().First();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false; // the controller moves him; never twice
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            go.AddComponent<FeetOnGround>().Configure(Bone("Hips"), new[] { "LeftFoot", "LeftToeBase", "RightFoot", "RightToeBase" }.Select(Bone).ToArray());
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, k_Visual);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>URP Lit material for one part (head, body, hand, boot) with its 2K colour texture.</summary>
        static Material Part(string part)
        {
            string texture = part == "head" ? "face" : part;
            string path = $"{k_Root}/Materials/M_Hero_{part}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", World.NatureAssets.Texture($"{k_Root}/Textures/CHR_Hero_{texture}.png", false, false, 2048));
            m.SetFloat("_Smoothness", part == "boot" ? 0.35f : 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Films every clip he has (his own idle and the shared player clips) in place, three quarter view, 30 pictures a
        /// second, into HERO_GALLERY/&lt;nn&gt;_&lt;clip&gt;/f0000.jpg. Loops play twice. Needs graphics.
        /// </summary>
        public static void Gallery()
        {
            string folder = System.Environment.GetEnvironmentVariable("HERO_GALLERY");
            if (string.IsNullOrEmpty(folder)) throw new System.Exception("[HeroAssets] Set HERO_GALLERY to a folder");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 4f;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.56f, 0.58f) };
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.3f);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.fieldOfView = 35f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.68f, 0.76f);
            var film = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            camera.targetTexture = film;
            var picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);

            GameObject hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Visual));
            var animator = hero.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            Object.DestroyImmediate(hero.GetComponent<FeetOnGround>());
            var clips = new List<AnimationClip> { AssetDatabase.LoadAllAssetsAtPath(k_Idle).OfType<AnimationClip>().First(c => c.name == "HERO_Idle") };
            clips.AddRange(AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Characters/Animations/PLR_Animations.fbx").OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).OrderBy(c => c.name));

            int n = 0;
            foreach (AnimationClip clip in clips)
            {
                string dir = Path.Combine(folder, $"{n++:00}_{clip.name}");
                Directory.CreateDirectory(dir);
                PlayableGraph graph = PlayableGraph.Create("Gallery");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "out", animator);
                var play = AnimationClipPlayable.Create(graph, clip);
                play.SetApplyFootIK(true);
                output.SetSourcePlayable(play);
                graph.Play();
                float length = clip.isLooping ? Mathf.Min(clip.length * 2f, 6f) : clip.length + 0.4f;
                int frames = Mathf.CeilToInt(length * 30f);
                for (int f = 0; f < frames; f++)
                {
                    play.SetTime(Mathf.Min(f / 30f, clip.isLooping ? float.MaxValue : clip.length));
                    graph.Evaluate();
                    // On the floor: the lowest foot point touches it (the game does this with FeetOnGround).
                    float low = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }
                        .Min(b => animator.GetBoneTransform(b).position.y) - hero.transform.position.y;
                    hero.transform.position = new Vector3(0f, clip.name == "Jump_Loop" ? 0.35f : 0.06f - low, 0f);
                    graph.Evaluate();
                    if (f == 0) camera.Render(); // let textures and shaders load before the first picture
                    Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                    Vector3 look = new Vector3(hips.x, 0.95f, hips.z);
                    camera.transform.position = look + Quaternion.Euler(0f, 35f, 0f) * new Vector3(0f, 0.3f, 4.2f); // in front, a little to his left
                    camera.transform.LookAt(look);
                    camera.Render();
                    RenderTexture.active = film;
                    picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    picture.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"f{f:0000}.jpg"), picture.EncodeToJPG(88));
                }
                graph.Destroy();
                Debug.Log($"[HeroAssets] Gallery {clip.name} {frames} pictures");
            }
            film.Release();
        }
    }
}
