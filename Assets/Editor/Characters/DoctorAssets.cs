using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Characters;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// The infected doctor (D-162): the first hero zombie after the Owner's character sheets. Imports the model made in
    /// Character_Production (22_Production_Tools/Infected_Doctor/unity.py), maps its skeleton to a humanoid so every
    /// zombie clip plays on it, sets up materials and three detail levels, and adds live coat physics. Rerunnable.
    /// </summary>
    public static class DoctorAssets
    {
        const string k_Root = "Assets/_Game/Art/Characters/Doctor";
        const string k_Name = "ZMB_InfectedDoctor";
        const string k_Controller = "Assets/_Game/Art/Characters/AC_Zombie.controller";
        const string k_Definition = "Assets/_Game/Data/Characters/CHR_zombie_infected_doctor.asset";
        public const string k_Prefab = k_Root + "/Prefabs/" + k_Name + ".prefab";
        const int k_CoatChains = 10, k_CoatBones = 3;

        static readonly (string human, string bone)[] k_Body =
        {
            ("Hips", "Pelvis"), ("Spine", "Waist"), ("Chest", "Spine01"), ("UpperChest", "Spine02"), ("Neck", "NeckTwist01"), ("Head", "Head"),
        };

        static readonly (string human, string bone)[] k_Sides =
        {
            ("Shoulder", "Clavicle"), ("UpperArm", "Upperarm"), ("LowerArm", "Forearm"), ("Hand", "Hand"),
            ("UpperLeg", "Thigh"), ("LowerLeg", "Calf"), ("Foot", "Foot"), ("Toes", "ToeBase"),
        };

        [MenuItem("Game/Characters/Build Infected Doctor")]
        public static void Build()
        {
            string fbx = $"{k_Root}/Models/{k_Name}.fbx";
            ImportModel(fbx);
            Directory.CreateDirectory($"{k_Root}/Materials");
            Directory.CreateDirectory($"{k_Root}/Prefabs");
            GameObject prefab = BuildPrefab(fbx);

            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(k_Definition);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<CharacterDefinition>();
                AssetDatabase.CreateAsset(definition, k_Definition);
            }
            definition.Configure("zombie_infected_doctor", "Infected Doctor", CharacterRole.Zombie, new Color(0.45f, 0.55f, 0.3f), 1.75f,
                "Hero zombie after the Owner's character sheet ZOM_105 (D-162). Coat moves with live cloth physics.");
            definition.SetModel(prefab, AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(k_Controller));
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DoctorAssets] Built {k_Prefab}");
        }

        static void ImportModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[DoctorAssets] Missing " + path);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.SaveAndReimport();

            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.name = k_Name;
            HumanDescription human = Describe(model);
            Object.DestroyImmediate(model);

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = human;
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new System.Exception("[DoctorAssets] The humanoid avatar failed");
        }

        /// <summary>Bone map plus the T pose Unity measures clips against (the model itself stands with its arms down).</summary>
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
                Vector3 out_ = bones[side + "Upperarm"].position.x > bones["Pelvis"].position.x ? Vector3.right : Vector3.left;
                Aim(bones[side + "Upperarm"], bones[side + "Forearm"], out_);
                Aim(bones[side + "Forearm"], bones[side + "Hand"], out_);
                Aim(bones[side + "Thigh"], bones[side + "Calf"], Vector3.down);
                Aim(bones[side + "Calf"], bones[side + "Foot"], Vector3.down);
                Transform foot = bones[side + "Foot"], toe = bones[side + "ToeBase"];
                Vector3 ahead = toe.position - foot.position;
                Aim(foot, toe, new Vector3(0f, ahead.y, new Vector2(ahead.x, ahead.z).magnitude).normalized);
            }
            bones["Pelvis"].position += Vector3.up * (ankle - bones["L_Foot"].position.y); // straight legs, still on the floor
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

        static GameObject BuildPrefab(string fbx)
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            go.name = k_Name;
            Dictionary<string, Transform> bones = go.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            Dictionary<string, Material[]> materials = Materials();
            SkinnedMeshRenderer[] parts = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in parts)
            {
                string part = r.name.Substring(0, r.name.LastIndexOf("_LOD", System.StringComparison.Ordinal));
                r.sharedMaterials = materials[part];
                r.rootBone = bones["Pelvis"];
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f); // room for lunging and falling
                r.updateWhenOffscreen = false;
                r.quality = r.name.EndsWith("LOD0") ? SkinQuality.Bone4 : SkinQuality.Bone2;
                if (part is "Doctor_Eyes" or "Doctor_Glasses") r.shadowCastingMode = ShadowCastingMode.Off;
            }

            Renderer[] Level(int n) => parts.Where(r => r.name.EndsWith("LOD" + n)).Cast<Renderer>().ToArray();
            var lods = go.GetComponent<LODGroup>(); // the importer adds one for names ending in _LOD
            if (lods == null) lods = go.AddComponent<LODGroup>();
            lods.SetLODs(new[] { new LOD(0.55f, Level(0)), new LOD(0.2f, Level(1)), new LOD(0.015f, Level(2)) });
            lods.RecalculateBounds();

            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().First();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(k_Controller);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var coat = new List<Transform>();
            for (int c = 0; c < k_CoatChains; c++)
                for (int j = 0; j < k_CoatBones; j++)
                    coat.Add(bones[$"Coat{c}_{j}"]);
            bool[] joined = Enumerable.Range(0, k_CoatChains).Select(c => c != k_CoatChains - 1).ToArray(); // open at the front
            Transform[] legs = new[] { "L_Thigh", "L_Calf", "L_Foot", "R_Thigh", "R_Calf", "R_Foot" }.Select(n => bones[n]).ToArray();
            go.AddComponent<FeetOnGround>().Configure(bones["Pelvis"], new[] { "L_Foot", "L_ToeBase", "R_Foot", "R_ToeBase" }.Select(n => bones[n]).ToArray());
            go.AddComponent<CoatPhysics>().Configure(bones["Pelvis"], coat.ToArray(), k_CoatBones, joined, legs,
                parts.Where(r => r.name.StartsWith("Doctor_Body")).Cast<Renderer>().ToArray());

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, k_Prefab);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Dictionary<string, Material[]> Materials()
        {
            Material body = Lit("Body", "Body_D", "Body_N", 4096, 1f);
            body.SetTexture("_MetallicGlossMap", Mask("Body_M"));
            body.EnableKeyword("_METALLICSPECGLOSSMAP");
            Material skin = Lit("Skin", "Head_D", "Head_N", 4096, 0.45f);
            Material eyes = Lit("Eyes", "Eyes_D", null, 1024, 0.9f);
            Material hair = Lit("Hair", "Hair_D", null, 2048, 0.3f);
            hair.SetFloat("_EnvironmentReflections", 0f); // strands would mirror the blue sky
            hair.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            hair.SetFloat("_SpecularHighlights", 0f);
            hair.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            hair.SetFloat("_AlphaClip", 1f);
            hair.SetFloat("_Cutoff", 0.35f);
            hair.EnableKeyword("_ALPHATEST_ON");
            hair.SetFloat("_Cull", (float)CullMode.Off);
            hair.doubleSidedGI = true;
            hair.renderQueue = (int)RenderQueue.AlphaTest;
            Material metal = Lit("Glasses_Metal", null, null, 0, 0.68f);
            metal.SetColor("_BaseColor", new Color(0.23f, 0.22f, 0.2f));
            metal.SetFloat("_Metallic", 0.85f);
            Material crack = Lit("Glasses_Crack", null, null, 0, 0.6f);
            crack.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.82f));
            Material lens = Lit("Glasses_Lens", null, null, 0, 0.95f);
            lens.SetColor("_BaseColor", new Color(0.88f, 0.9f, 0.91f, 0.07f));
            lens.SetFloat("_Surface", 1f);
            lens.SetFloat("_SrcBlend", (float)BlendMode.One);
            lens.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            lens.SetFloat("_ZWrite", 0f);
            lens.SetOverrideTag("RenderType", "Transparent");
            lens.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            lens.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            lens.renderQueue = (int)RenderQueue.Transparent;
            return new Dictionary<string, Material[]>
            {
                ["Doctor_Body"] = new[] { body }, ["Doctor_Head"] = new[] { skin }, ["Doctor_Eyes"] = new[] { eyes },
                ["Doctor_Hair"] = new[] { hair }, ["Doctor_Glasses"] = new[] { metal, lens, crack }
            };
        }

        static Material Lit(string name, string colour, string normal, int size, float smoothness)
        {
            string path = $"{k_Root}/Materials/M_Doctor_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            if (colour != null) m.SetTexture("_BaseMap", World.NatureAssets.Texture(TexturePath(colour), false, name == "Hair", size));
            if (normal != null)
            {
                m.SetTexture("_BumpMap", World.NatureAssets.Texture(TexturePath(normal), true, false, 2048));
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Mask(string name)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath(name));
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false; // numbers, not a picture
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(name));
        }

        static string TexturePath(string name) => $"{k_Root}/Textures/{k_Name}_{name}.png";
    }
}
