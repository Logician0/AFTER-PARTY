using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// Builds the zombie roster (D-130) from Quaternius' Universal Base Characters and Universal Animation Library
    /// (CC0): humanoid imports, one animator controller, a material set and prefab per outfit, and a
    /// <see cref="CharacterDefinition"/> per outfit (Data/Characters/Zombies). Outfits are painted by
    /// tools/art/paint_characters.py; models and the animation set come from tools/art/blender_characters.py and
    /// blender_zombie_anims.py. Rerunnable.
    /// </summary>
    public static class ZombieAssets
    {
        const string k_Root = "Assets/_Game/Art/Characters/Zombies";
        const string k_Data = "Assets/_Game/Data/Characters/Zombies";
        const string k_Animations = k_Root + "/Animations/ZMB_Animations.fbx";
        const string k_Controller = k_Root + "/AC_Zombie.controller";

        public const string k_Speed = "Speed", k_Attack = "Attack", k_Hit = "Hit", k_Dead = "Dead", k_Dancing = "Dancing";

        /// <summary>Who they were before the outbreak; spawners pick by group.</summary>
        public enum Group { Party, Beach, Business, Casual, Guard }

        /// <summary>Outfit id, body model, hair tint and group.</summary>
        public static readonly (string id, string model, Color hair, Group group)[] k_Variants =
        {
            ("business_grey", "ZMB_Male_A", new Color(0.32f, 0.24f, 0.18f), Group.Business),
            ("business_navy", "ZMB_Male_B", new Color(0.12f, 0.1f, 0.09f), Group.Business),
            ("business_skirt", "ZMB_Female_B", new Color(0.18f, 0.12f, 0.08f), Group.Business),
            ("casual_tee", "ZMB_Male_A", new Color(0.55f, 0.42f, 0.26f), Group.Casual),
            ("casual_tee_b", "ZMB_Male_B", new Color(0.1f, 0.09f, 0.08f), Group.Casual),
            ("casual_tank", "ZMB_Female_A", new Color(0.85f, 0.7f, 0.45f), Group.Casual),
            ("guard", "ZMB_Male_B", new Color(0.12f, 0.1f, 0.09f), Group.Guard),
            ("guard_b", "ZMB_Male_A", new Color(0.2f, 0.15f, 0.1f), Group.Guard),
            ("guard_f", "ZMB_Female_B", new Color(0.1f, 0.08f, 0.07f), Group.Guard),
            ("party_shirt", "ZMB_Male_A", new Color(0.45f, 0.3f, 0.18f), Group.Party),
            ("party_dress_red", "ZMB_Female_A", new Color(0.1f, 0.08f, 0.07f), Group.Party),
            ("party_dress_gold", "ZMB_Female_B", new Color(0.35f, 0.18f, 0.1f), Group.Party),
            ("party_dress_black", "ZMB_Female_A", new Color(0.9f, 0.78f, 0.55f), Group.Party),
            ("swim_trunks", "ZMB_Male_B", new Color(0.12f, 0.1f, 0.09f), Group.Beach),
            ("bikini_red", "ZMB_Female_A", new Color(0.88f, 0.74f, 0.5f), Group.Beach),
            ("bikini_floral", "ZMB_Female_B", new Color(0.15f, 0.1f, 0.07f), Group.Beach),
        };

        [MenuItem("Game/Characters/Build Zombie Roster")]
        public static Dictionary<string, CharacterDefinition> Build()
        {
            foreach (string model in k_Variants.Select(v => v.model).Distinct())
                ConfigureHumanoid($"{k_Root}/Models/{model}.fbx", animations: false);
            ConfigureHumanoid(k_Animations, animations: true);
            AnimatorController controller = BuildController();

            Directory.CreateDirectory(k_Data);
            Directory.CreateDirectory($"{k_Root}/Prefabs");
            Directory.CreateDirectory($"{k_Root}/Materials");
            var result = new Dictionary<string, CharacterDefinition>();
            foreach (var v in k_Variants)
            {
                GameObject prefab = BuildPrefab(v.id, v.model, v.hair, controller);
                var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>($"{k_Data}/CHR_Zombie_{v.id}.asset");
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<CharacterDefinition>();
                    AssetDatabase.CreateAsset(definition, $"{k_Data}/CHR_Zombie_{v.id}.asset");
                }
                bool female = v.model.Contains("Female");
                definition.Configure("zombie_" + v.id, $"Zombie ({v.id.Replace('_', ' ')})", CharacterRole.Zombie,
                    new Color(0.45f, 0.55f, 0.3f), female ? 1.72f : 1.8f,
                    "Quaternius CC0 base body with a painted outfit (D-130). Replace with the Owner's zombie sheets when ready.");
                definition.SetModel(prefab, controller);
                EditorUtility.SetDirty(definition);
                result[v.id] = definition;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ZombieAssets] {result.Count} zombie variants built");
            return result;
        }

        /// <summary>The definition of an outfit; builds the roster first if it has not been built yet.</summary>
        public static CharacterDefinition Get(string id)
        {
            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>($"{k_Data}/CHR_Zombie_{id}.asset");
            if (definition == null || definition.IsPlaceholder) return Build()[id];
            return definition;
        }

        /// <summary>Variant ids of a group (spawners choose among these).</summary>
        public static string[] Ids(Group group) => k_Variants.Where(v => v.group == group).Select(v => v.id).ToArray();

        static void ConfigureHumanoid(string path, bool animations)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[ZombieAssets] Missing " + path + " (run tools/art/blender_characters.py)");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importAnimation = animations;
            if (animations)
            {
                importer.clipAnimations = importer.defaultClipAnimations.Select(clip =>
                {
                    string name = clip.takeName.Contains("|") ? clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1) : clip.takeName;
                    clip.name = name;
                    clip.loopTime = name.EndsWith("_Loop");
                    clip.loopPose = clip.loopTime;
                    // In place: the NavMesh agent moves the zombie, the clip only animates the body.
                    clip.lockRootRotation = true;
                    clip.keepOriginalOrientation = true;
                    clip.lockRootHeightY = true;
                    clip.keepOriginalPositionY = true;
                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalPositionXZ = true;
                    return clip;
                }).ToArray();
            }
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new System.Exception($"[ZombieAssets] {path}: humanoid avatar failed (valid {avatar != null && avatar.isValid})");
        }

        static AnimationClip Clip(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(k_Animations).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
            if (clip == null) throw new System.Exception("[ZombieAssets] Missing clip " + name);
            return clip;
        }

        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(k_Controller);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(k_Controller);
            c.AddParameter(k_Speed, AnimatorControllerParameterType.Float);
            c.AddParameter(k_Attack, AnimatorControllerParameterType.Trigger);
            c.AddParameter(k_Hit, AnimatorControllerParameterType.Trigger);
            c.AddParameter(k_Dead, AnimatorControllerParameterType.Bool);
            c.AddParameter(k_Dancing, AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = c.layers[0].stateMachine;

            AnimatorState move = c.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = k_Speed;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Zombie_Idle_Loop"), 0f);
            tree.AddChild(Clip("Zombie_Walk_Fwd_Loop"), 0.9f);
            tree.AddChild(Clip("Jog_Fwd_Loop"), 2.8f);
            tree.AddChild(Clip("Sprint_Loop"), 5f);
            sm.defaultState = move;

            AnimatorState dance = sm.AddState("Dance");
            dance.motion = Clip("Dance_Loop");
            Link(move, dance, 0.4f).AddCondition(AnimatorConditionMode.If, 0f, k_Dancing);
            Link(dance, move, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, k_Dancing);

            AnimatorState attack = sm.AddState("Attack");
            attack.motion = Clip("Zombie_Scratch");
            Link(move, attack, 0.1f).AddCondition(AnimatorConditionMode.If, 0f, k_Attack);
            Exit(attack, move);

            AnimatorState hit = sm.AddState("Hit");
            hit.motion = Clip("Hit_Chest");
            AnimatorStateTransition toHit = sm.AddAnyStateTransition(hit);
            toHit.AddCondition(AnimatorConditionMode.If, 0f, k_Hit);
            toHit.AddCondition(AnimatorConditionMode.IfNot, 0f, k_Dead);
            toHit.duration = 0.08f;
            toHit.canTransitionToSelf = true;
            Exit(hit, move);

            AnimatorState death = sm.AddState("Death");
            death.motion = Clip("Death01");
            AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, k_Dead);
            toDeath.duration = 0.12f;
            toDeath.canTransitionToSelf = false;
            EditorUtility.SetDirty(c);
            return c;
        }

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
        }

        static void Exit(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.9f;
            t.duration = 0.2f;
        }

        static GameObject BuildPrefab(string id, string model, Color hair, AnimatorController controller)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Root}/Models/{model}.fbx");
            GameObject go = Object.Instantiate(source);
            go.name = "ZMB_" + id;
            bool female = model.Contains("Female");
            Material body = Lit($"M_ZMB_{id}", $"{k_Root}/Textures/T_ZMB_{id}_D.jpg",
                $"{k_Root}/Textures/T_Superhero_{(female ? "Female" : "Male")}_Normal.png", Color.white, 0.32f);
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                string n = r.name;
                Material m;
                if (n.StartsWith("Super")) m = body;
                else if (n.StartsWith("Eyes")) m = Lit("M_ZMB_Eyes", $"{k_Root}/Textures/T_Eye_Brown.png", null, new Color(0.85f, 0.85f, 0.72f), 0.8f);
                else
                {
                    bool longHair = n.Contains("Long") || n.Contains("Buns");
                    string hairName = $"M_ZMB_Hair{(longHair ? 2 : 1)}_{ColorUtility.ToHtmlStringRGB(hair)}";
                    m = Lit(hairName, $"{k_Root}/Textures/T_Hair_{(longHair ? 2 : 1)}_BaseColor.png",
                        $"{k_Root}/Textures/T_Hair_{(longHair ? 2 : 1)}_Normal.png", hair * 2.2f, 0.2f);
                }
                r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
                r.updateWhenOffscreen = false;
            }
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath($"{k_Root}/Models/{model}.fbx").OfType<Avatar>().First();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{k_Root}/Prefabs/ZMB_{id}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Material Lit(string name, string baseMap, string normalMap, Color tint, float smoothness)
        {
            string path = $"{k_Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", World.NatureAssets.Texture(baseMap, false, false, 2048));
            if (normalMap != null)
            {
                m.SetTexture("_BumpMap", World.NatureAssets.Texture(normalMap, true, false, 1024));
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
