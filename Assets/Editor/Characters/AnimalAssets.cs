using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Characters;
using Game.EditorTools.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// Animal zombies (D-138) from the Owner approved CC-BY Sketchfab animals, converted by
    /// tools/art/blender_sketchfab.py and painted by tools/art/paint_sketchfab.py: Generic rig imports scaled to
    /// real size with root motion pulled out of the walk cycles, an animator per animal with the same parameters as
    /// the human zombies (so <see cref="Game.AI.ZombieBrain"/> drives them unchanged), a prefab with the zombie
    /// coat, and a <see cref="CharacterDefinition"/>. Rerunnable ("Game/Characters/Build Animal Zombies").
    /// </summary>
    public static class AnimalAssets
    {
        const string k_Root = "Assets/_Game/Art/Animals";
        const string k_Data = "Assets/_Game/Data/Characters/Animals";

        /// <summary>One animal's game tuning. Speeds in m/s; walk and run are the blend tree thresholds.</summary>
        public readonly struct Kind
        {
            public readonly string Id, Name;
            public readonly float Walk, Run, Chase, Reach, Damage, Health, Windup;

            public Kind(string id, string name, float walk, float run, float chase, float reach, float damage, float health, float windup)
            {
                Id = id; Name = name; Walk = walk; Run = run; Chase = chase; Reach = reach; Damage = damage; Health = health; Windup = windup;
            }
        }

        public static readonly Kind[] k_Kinds =
        {
            new Kind("pitbull", "Zombie pit bull", 1.2f, 5f, 5.2f, 1.4f, 12f, 45f, 0.35f),
            new Kind("police_dog", "Zombie police dog", 1.3f, 5.5f, 5.8f, 1.5f, 14f, 55f, 0.35f),
            new Kind("labrador", "Zombie labrador", 1.2f, 4.5f, 4.8f, 1.4f, 10f, 45f, 0.4f),
            new Kind("boar", "Zombie boar", 1f, 4.5f, 4.4f, 1.6f, 18f, 90f, 0.5f),
            new Kind("chimp", "Zombie chimpanzee", 1f, 3.5f, 4f, 1.5f, 15f, 60f, 0.45f),
        };

        [MenuItem("Game/Characters/Build Animal Zombies")]
        public static Dictionary<string, CharacterDefinition> Build()
        {
            Directory.CreateDirectory(k_Data);
            var result = new Dictionary<string, CharacterDefinition>();
            foreach (Kind kind in k_Kinds)
            {
                string folder = $"{k_Root}/{kind.Id}";
                ImportedModels.Manifest manifest = ImportedModels.Read(folder, kind.Id);
                string fbx = $"{folder}/{kind.Id}.fbx";
                ConfigureImport(fbx, manifest);
                AnimatorController controller = BuildController(folder, kind, fbx);
                GameObject prefab = BuildPrefab(folder, kind, fbx, manifest, controller);
                result[kind.Id] = Define(kind, prefab, controller, manifest);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AnimalAssets] {result.Count} animal zombies built");
            return result;
        }

        /// <summary>The definition of an animal zombie; builds them first if needed.</summary>
        public static CharacterDefinition Get(string id)
        {
            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>($"{k_Data}/CHR_zombie_animal_{id}.asset");
            return definition != null && !definition.IsPlaceholder ? definition : Build()[id];
        }

        public static Kind Find(string id) => k_Kinds.First(k => k.Id == id);

        static void ConfigureImport(string path, ImportedModels.Manifest manifest)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[AnimalAssets] Missing " + path);
            importer.globalScale = manifest.scale;
            importer.useFileScale = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.SaveAndReimport();

            // Root motion node: the bone that travels furthest during the walk, so the cycles' forward travel is pulled
            // out (the brain moves the body). Clips are renamed from "Rig|Walk" to "Walk".
            importer.motionNodeName = TravellingBone(path);
            importer.clipAnimations = importer.defaultClipAnimations.Select(c =>
            {
                c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1);
                bool loop = c.name == "Idle" || c.name == "Walk" || c.name == "Run";
                c.loopTime = loop;
                c.loopPose = false;
                c.lockRootRotation = true;      // keep turning in the pose
                c.lockRootHeightY = true;       // keep bobbing in the pose
                c.lockRootPositionXZ = false;   // forward travel becomes root motion, which the Animator ignores
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                return c;
            }).ToArray();
            importer.SaveAndReimport();
        }

        /// <summary>Transform path of the bone whose horizontal position changes most over the walk clip.</summary>
        static string TravellingBone(string fbx)
        {
            AnimationClip walk = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.EndsWith("Walk") && !c.name.StartsWith("__preview__"));
            if (walk == null) return "";
            string best = "";
            float most = 0.05f;
            foreach (var group in AnimationUtility.GetCurveBindings(walk).Where(b => b.propertyName.StartsWith("m_LocalPosition.")).GroupBy(b => b.path))
            {
                float travel = 0f;
                foreach (EditorCurveBinding b in group)
                {
                    if (b.propertyName.EndsWith(".y")) continue;
                    AnimationCurve curve = AnimationUtility.GetEditorCurve(walk, b);
                    if (curve.length > 1) travel += Mathf.Abs(curve.keys[curve.length - 1].value - curve.keys[0].value);
                }
                if (travel > most)
                {
                    most = travel;
                    best = group.Key;
                }
            }
            return best;
        }

        static AnimationClip Clip(string fbx, string name) => AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));

        static AnimatorController BuildController(string folder, Kind kind, string fbx)
        {
            string path = $"{folder}/AC_Animal_{kind.Id}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter(ZombieAssets.k_Speed, AnimatorControllerParameterType.Float);
            c.AddParameter(ZombieAssets.k_Dancing, AnimatorControllerParameterType.Bool); // set by the brain; animals ignore it
            c.AddParameter(ZombieAssets.k_Attack, AnimatorControllerParameterType.Trigger);
            c.AddParameter(ZombieAssets.k_Hit, AnimatorControllerParameterType.Trigger);
            c.AddParameter(ZombieAssets.k_Dead, AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = c.layers[0].stateMachine;

            AnimationClip idle = Clip(fbx, "Idle"), walk = Clip(fbx, "Walk"), run = Clip(fbx, "Run");
            AnimatorState move = c.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = ZombieAssets.k_Speed;
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, kind.Walk);
            tree.AddChild(run, kind.Run);
            sm.defaultState = move;

            AnimationClip attackClip = Clip(fbx, "Attack");
            if (attackClip != null)
            {
                AnimatorState attack = sm.AddState("Attack");
                attack.motion = attackClip;
                Link(move, attack, 0.1f).AddCondition(AnimatorConditionMode.If, 0f, ZombieAssets.k_Attack);
                Exit(attack, move);
            }
            AnimationClip hitClip = Clip(fbx, "Hit");
            if (hitClip != null)
            {
                AnimatorState hit = sm.AddState("Hit");
                hit.motion = hitClip;
                AnimatorStateTransition toHit = sm.AddAnyStateTransition(hit);
                toHit.AddCondition(AnimatorConditionMode.If, 0f, ZombieAssets.k_Hit);
                toHit.AddCondition(AnimatorConditionMode.IfNot, 0f, ZombieAssets.k_Dead);
                toHit.duration = 0.08f;
                Exit(hit, move);
            }
            // Without a death clip the body freezes on its idle pose and the brain topples it over.
            AnimationClip deathClip = Clip(fbx, "Death");
            AnimatorState death = sm.AddState("Death");
            death.motion = deathClip != null ? deathClip : idle;
            death.speed = deathClip != null ? 1f : 0f;
            AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, ZombieAssets.k_Dead);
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

        static GameObject BuildPrefab(string folder, Kind kind, string fbx, ImportedModels.Manifest manifest, AnimatorController controller)
        {
            var root = new GameObject("ZMB_animal_" + kind.Id);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            // The turn lives on a parent: some clips key the rig root's rotation, which would undo a turn on the model itself.
            var facing = new GameObject("Facing");
            facing.transform.SetParent(root.transform, false);
            model.transform.SetParent(facing.transform, false);
            Face(facing.transform, model.transform, manifest.ground, Clip(fbx, "Walk"));

            SkinnedMeshRenderer[] parts = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds shared = parts.Select(p => p.localBounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            shared.Expand(shared.size.magnitude * 0.25f);
            foreach (SkinnedMeshRenderer r in parts)
            {
                r.localBounds = shared;
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                    ImportedModels.Build(folder, kind.Id, ImportedModels.Find(manifest, m != null ? m.name : ""), true)).ToArray();
                r.updateWhenOffscreen = false;
            }
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                    ImportedModels.Build(folder, kind.Id, ImportedModels.Find(manifest, m != null ? m.name : ""), true)).ToArray();

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            Directory.CreateDirectory($"{folder}/Prefabs");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Prefabs/ZMB_animal_{kind.Id}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Turns the model so its head points along +Z while walking (the source files use different forward axes, and
        /// some clips turn the whole rig) and centres the body over the pivot, feet on the ground. The head is found from
        /// the mesh: the centre of the vertices skinned to a "head" bone, against the centre of the whole body (bone
        /// positions alone are unreliable in these rigs because their bind poses carry the import rotation).
        /// </summary>
        static void Face(Transform facing, Transform model, float ground, AnimationClip walk)
        {
            if (walk != null) walk.SampleAnimation(model.gameObject, 0f);
            Vector3 headSum = Vector3.zero, bodySum = Vector3.zero;
            int headCount = 0, bodyCount = 0;
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int[] heads = r.bones.Select((b, i) => (b, i))
                    .Where(x => x.b != null && x.b.name.ToLowerInvariant().Contains("head") && !x.b.name.ToLowerInvariant().Contains("end"))
                    .Select(x => x.i).ToArray();
                var baked = new Mesh();
                r.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                BoneWeight[] weights = r.sharedMesh.boneWeights;
                for (int v = 0; v < vertices.Length; v += 3)
                {
                    Vector3 p = r.transform.TransformPoint(vertices[v]);
                    bodySum += p;
                    bodyCount++;
                    if (v < weights.Length && heads.Contains(weights[v].boneIndex0) && weights[v].weight0 > 0.5f)
                    {
                        headSum += p;
                        headCount++;
                    }
                }
                Object.DestroyImmediate(baked);
            }
            if (headCount > 0 && bodyCount > 0)
            {
                Vector3 to = headSum / headCount - bodySum / bodyCount;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-6f) facing.rotation = Quaternion.FromToRotation(to.normalized, Vector3.forward) * facing.rotation;
            }
            else Debug.LogWarning($"[AnimalAssets] {facing.parent.name}: no head bone found, facing unchanged");
            Debug.Log($"[AnimalAssets] {facing.parent.name}: {headCount} head verts, turned {facing.eulerAngles.y:0} deg");
            Bounds body = Bodies(model);
            facing.position += new Vector3(-body.center.x, ground, -body.center.z);
        }

        static Bounds Bodies(Transform model)
        {
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();
            Bounds b = parts[0].bounds;
            foreach (Renderer r in parts) b.Encapsulate(r.bounds);
            return b;
        }

        static CharacterDefinition Define(Kind kind, GameObject prefab, AnimatorController controller, ImportedModels.Manifest manifest)
        {
            string key = "zombie_animal_" + kind.Id;
            string path = $"{k_Data}/CHR_{key}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<CharacterDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            definition.Configure(key, kind.Name, CharacterRole.Zombie, new Color(0.4f, 0.3f, 0.25f), Mathf.Max(0.5f, manifest.Size.y),
                "CC-BY Sketchfab animal with a painted zombie coat (D-138). Credits in CREDITS.md.");
            definition.SetModel(prefab, controller);
            EditorUtility.SetDirty(definition);
            return definition;
        }
    }
}
