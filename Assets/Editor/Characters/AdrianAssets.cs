using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Characters;
using Game.Dev;
using Game.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// The playable protagonist in third person (D-163). Imports Adrian (the Owner's rigged model, made game ready by
    /// tools/art/blender_adrian.py) as a humanoid, imports the player clips (tools/art/blender_player_anims.py, Quaternius
    /// CC0), builds the player Animator with each gait played at the rate that matches its ground speed and the player
    /// prefab. The test scene now uses the new player character (HeroAssets, D-164). Rerunnable: tools/unity.sh adrian.
    /// </summary>
    public static class AdrianAssets
    {
        const string k_Root = "Assets/_Game/Art/Characters/Adrian";
        const string k_Model = k_Root + "/Models/CHR_Adrian.fbx";
        const string k_Clips = "Assets/_Game/Art/Characters/Animations/PLR_Animations.fbx";
        const string k_Controller = "Assets/_Game/Art/Characters/AC_Player.controller";
        public const string k_Visual = k_Root + "/Prefabs/CHR_Adrian.prefab";
        public const string k_Player = k_Root + "/Prefabs/PLR_Adrian_ThirdPerson.prefab";
        public const string k_Scene = "Assets/_Game/Scenes/Dev/AnimationTest.unity";

        static readonly (string human, string bone)[] k_Body =
        {
            ("Hips", "Hip"), ("Spine", "Waist"), ("Chest", "Spine01"), ("UpperChest", "Spine02"), ("Neck", "NeckTwist01"), ("Head", "Head"),
        };

        static readonly (string human, string bone)[] k_Sides =
        {
            ("Shoulder", "Clavicle"), ("UpperArm", "Upperarm"), ("LowerArm", "Forearm"), ("Hand", "Hand"),
            ("UpperLeg", "Thigh"), ("LowerLeg", "Calf"), ("Foot", "Foot"), ("Toes", "ToeBase"),
        };

        /// <summary>Gaits: clip and playback rate. Each sits in the blend tree at the speed where its feet match the ground
        /// (its own measured speed times the rate), so no point slides; speeds in between blend neighbours. Quaternius'
        /// walk is a slow stroll and its "jog" a full run, so the walk is played faster, the run slower for jogging, and
        /// the run at its own pace for the sprint (D-163).</summary>
        static readonly (string clip, float rate)[] k_Stand =
        {
            ("Idle_Loop", 1f), ("Walk_Loop", 1.45f), ("Jog_Fwd_Loop", 0.72f), ("Jog_Fwd_Loop", 1f),
        };

        static readonly (string clip, float rate)[] k_Crouch =
        {
            ("Crouch_Idle_Loop", 1f), ("Crouch_Fwd_Loop", 1.4f),
        };

        [MenuItem("Game/Characters/Build Adrian Third Person")]
        public static void Build()
        {
            ImportModel();
            ImportClips();
            AnimatorController controller = BuildController(k_Controller);
            Directory.CreateDirectory($"{k_Root}/Materials");
            Directory.CreateDirectory($"{k_Root}/Prefabs");
            GameObject visual = BuildVisual(controller);
            GameObject player = BuildPlayer(visual, k_Player);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AdrianAssets] Built {k_Player}");
        }

        static void ImportModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(k_Model);
            if (importer == null) throw new FileNotFoundException("[AdrianAssets] Missing " + k_Model + " (run tools/art/blender_adrian.py)");
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.SaveAndReimport();

            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Model));
            HumanDescription human = Describe(model);
            Object.DestroyImmediate(model);

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = human;
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(k_Model).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new System.Exception("[AdrianAssets] The humanoid avatar failed");
        }

        /// <summary>Bone map plus the T pose Unity measures clips against (the model stands with its arms down). Hips are "Hip", the parent of both legs and spine.
        /// Bone names as the infected doctor (D-162). No stretch: arm and leg stretch are near zero.</summary>
        static HumanDescription Describe(GameObject model)
        {
            Dictionary<string, Transform> bones = model.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var map = new List<HumanBone>();
            void Add(string human, string bone) =>
                map.Add(new HumanBone { humanName = human, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
            foreach (var (human, bone) in k_Body) Add(human, bone);
            foreach (var (human, bone) in k_Sides)
            {
                Add("Left" + human, "L_" + bone);
                Add("Right" + human, "R_" + bone);
            }
            float ankle = bones["L_Foot"].position.y;
            foreach (string side in new[] { "L_", "R_" })
            {
                Vector3 out_ = bones[side + "Upperarm"].position.x > bones["Hip"].position.x ? Vector3.right : Vector3.left;
                Aim(bones[side + "Upperarm"], bones[side + "Forearm"], out_);
                Aim(bones[side + "Forearm"], bones[side + "Hand"], out_);
                Aim(bones[side + "Thigh"], bones[side + "Calf"], Vector3.down);
                Aim(bones[side + "Calf"], bones[side + "Foot"], Vector3.down);
                Transform foot = bones[side + "Foot"], toe = bones[side + "ToeBase"];
                Vector3 ahead = toe.position - foot.position;
                Aim(foot, toe, new Vector3(0f, ahead.y, new Vector2(ahead.x, ahead.z).magnitude).normalized);
            }
            bones["Hip"].position += Vector3.up * (ankle - bones["L_Foot"].position.y);
            return new HumanDescription
            {
                human = map.ToArray(),
                skeleton = model.GetComponentsInChildren<Transform>().Select(t => new SkeletonBone
                {
                    name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.01f, legStretch = 0.01f, feetSpacing = 0f, hasTranslationDoF = false
            };
        }

        static void Aim(Transform bone, Transform child, Vector3 direction) =>
            bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;

        /// <summary>Humanoid clips. Body turning and height are baked into the pose; ground travel stays as root motion
        /// so Unity can measure each clip's speed, and is never applied (the controller moves the character).</summary>
        internal static void ImportClips()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(k_Clips);
            if (importer == null) throw new FileNotFoundException("[AdrianAssets] Missing " + k_Clips + " (run tools/art/blender_player_anims.py)");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importAnimation = true;
            importer.SaveAndReimport();
            importer.clipAnimations = importer.defaultClipAnimations.Select(clip =>
            {
                string name = clip.takeName.Contains("|") ? clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1) : clip.takeName;
                clip.name = name;
                clip.loopTime = name.EndsWith("_Loop");
                clip.loopPose = clip.loopTime;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                bool air = name.StartsWith("Jump");
                clip.keepOriginalPositionY = !air;
                clip.heightFromFeet = air; // the capsule does the jumping: keep the feet with it
                clip.lockRootPositionXZ = false;
                clip.keepOriginalPositionXZ = true;
                return clip;
            }).ToArray();
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(k_Clips).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new System.Exception("[AdrianAssets] Clip avatar failed");
        }

        internal static AnimationClip Clip(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(k_Clips).OfType<AnimationClip>().FirstOrDefault(c => c.name == name)
            ?? throw new System.Exception("[AdrianAssets] Missing clip " + name);

        /// <summary>The clip's own ground speed in metres per second, measured from its root motion.</summary>
        public static float ClipSpeed(string name)
        {
            Vector3 v = Clip(name).averageSpeed;
            return new Vector2(v.x, v.z).magnitude;
        }

        /// <summary>The player Animator at <paramref name="path"/>. A character with an idle of its own passes it as
        /// <paramref name="idle"/>; every other clip is shared, retargeted through the humanoid avatar.</summary>
        internal static AnimatorController BuildController(string path, AnimationClip idle = null)
        {
            AssetDatabase.DeleteAsset(path);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var grounded = new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true };
            c.AddParameter(grounded);
            AnimatorStateMachine sm = c.layers[0].stateMachine;

            AnimatorState stand = Gaits(c, "Locomotion", k_Stand, idle);
            AnimatorState crouch = Gaits(c, "Crouch", k_Crouch);
            AnimatorState air = sm.AddState("Airborne");
            air.motion = Clip("Jump_Loop");
            AnimatorState land = sm.AddState("Land");
            land.motion = Clip("Jump_Land");
            land.speed = 1.4f;
            sm.defaultState = stand;

            Link(stand, crouch, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            Link(crouch, stand, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            Link(stand, air, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            Link(crouch, air, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            Link(air, land, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            AnimatorStateTransition settle = Link(land, stand, 0.25f);
            settle.hasExitTime = true;
            settle.exitTime = 0.3f;
            Link(land, stand, 0.2f).AddCondition(AnimatorConditionMode.Greater, 1.2f, "Speed"); // moving on at once
            Link(land, air, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            EditorUtility.SetDirty(c);
            return c;
        }

        static AnimatorState Gaits(AnimatorController c, string name, (string clip, float rate)[] gaits, AnimationClip idle = null)
        {
            AnimatorState state = c.CreateBlendTreeInController(name, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            foreach (var (clip, rate) in gaits) tree.AddChild(idle != null && clip == "Idle_Loop" ? idle : Clip(clip), ClipSpeed(clip) * rate);
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                children[i].timeScale = gaits[i].rate;
                Debug.Log($"[AdrianAssets] {name} {gaits[i].clip} x{gaits[i].rate:0.00}: feet match at {children[i].threshold:0.00} m/s");
            }
            tree.children = children;
            return state;
        }

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float seconds)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = seconds;
            t.hasFixedDuration = true;
            return t;
        }

        static GameObject BuildVisual(AnimatorController controller)
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Model));
            go.name = "CHR_Adrian";
            Dictionary<string, Transform> bones = go.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            Material body = Body();
            SkinnedMeshRenderer[] parts = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in parts)
            {
                r.sharedMaterials = new[] { body };
                r.rootBone = bones["Hip"];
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
            go.AddComponent<FeetOnGround>().Configure(bones["Hip"], new[] { "L_Foot", "L_ToeBase", "R_Foot", "R_ToeBase" }.Select(n => bones[n]).ToArray());
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, k_Visual);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Material Body()
        {
            string path = $"{k_Root}/Materials/M_Adrian.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", World.NatureAssets.Texture($"{k_Root}/Textures/CHR_Adrian_D.png", false, false, 4096));
            m.SetFloat("_Smoothness", 0.32f);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static GameObject BuildPlayer(GameObject visual, string path, float height = 1.8f)
        {
            var go = new GameObject(Path.GetFileNameWithoutExtension(path)) { tag = "Player" };
            go.SetActive(false);
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = height;
            cc.center = new Vector3(0f, height * 0.5f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 46f;
            cc.skinWidth = 0.03f;

            var body = (GameObject)PrefabUtility.InstantiatePrefab(visual, go.transform);
            body.name = "Visual";
            var rig = new GameObject("CameraRig");
            rig.transform.SetParent(go.transform, false);
            rig.transform.localPosition = new Vector3(0.4f, 1.9f, -2.6f);
            var camera = rig.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 60f;
            rig.AddComponent<AudioListener>();
            var view = rig.AddComponent<ThirdPersonCamera>();

            var controller = go.AddComponent<ThirdPersonController>();
            controller.Configure(view, readDeviceInput: true);
            view.Configure(controller);
            go.AddComponent<ThirdPersonAnimation>().Configure(controller, body.GetComponent<Animator>(), body.GetComponent<FeetOnGround>());
            go.SetActive(true);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        internal static void BuildScene(GameObject player)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(k_Scene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (Camera c in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(c.gameObject); // the player brings one
            var boot = new GameObject("AnimationTest");
            var bootstrap = boot.AddComponent<AnimationTestBootstrap>();
            var so = new SerializedObject(bootstrap);
            so.FindProperty("m_PlayerPrefab").objectReferenceValue = player;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, k_Scene);
        }
    }
}
