using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools.Pipeline
{
    /// <summary>
    /// Baked light inside the enterable buildings (D-128): an Adaptive Probe Volume and a box projected reflection
    /// probe around each one, the sun set to Mixed (direct stays real time, its bounce is baked) and the building
    /// meshes made GI contributors lit by probes, so rooms get bounce light, soft occlusion and indoor reflections
    /// instead of the open sky's ambient. Outdoors nothing changes: outside a probe volume URP falls back to the
    /// ambient probe. Batch: tools/unity.sh bake-island (after tools/unity.sh world).
    /// </summary>
    public static class InteriorLighting
    {
        const string k_Folder = "Assets/_Game/Data/World/Lighting";
        const string k_BakingSet = k_Folder + "/APV_Island.asset";
        const string k_LightingSettings = k_Folder + "/LS_Island.lighting";
        const string k_IslandScene = "Assets/_Game/Scenes/World/Island.unity";
        const string k_InteriorProfile = "Assets/_Game/Data/World/VP_Interior.asset";

        /// <summary>Stops of exposure added inside: URP has no eye adaptation, so rooms lit only by bounce read black.</summary>
        const float k_InteriorExposure = 1.7f;

        /// <summary>Texture sizes are halved this many times during the bake.</summary>
        const int k_BakeTextureLimit = 3;

        [MenuItem("Game/World/Bake Interior Lighting")]
        public static void BakeIsland()
        {
            EnableProbeVolumes();
            Scene scene = EditorSceneManager.OpenScene(k_IslandScene, OpenSceneMode.Single);
            int buildings = Prepare();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            // Small textures while baking: bounce light and 64 pixel reflections need no detail, the memory does matter (B-053).
            int textureLimit = QualitySettings.globalTextureMipmapLimit;
            QualitySettings.globalTextureMipmapLimit = k_BakeTextureLimit;
            try
            {
                if (!Lightmapping.Bake()) throw new System.Exception("[InteriorLighting] Bake failed");
            }
            finally
            {
                QualitySettings.globalTextureMipmapLimit = textureLimit;
            }
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.DeleteAsset(k_Folder + "/APV_Island.CellSupportData.bytes"); // editor debug view data only
            Debug.Log($"[InteriorLighting] baked {buildings} buildings in {timer.Elapsed.TotalSeconds:F0} s");
        }

        /// <summary>Switches every URP asset (all quality tiers) to Adaptive Probe Volumes.</summary>
        public static void EnableProbeVolumes()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                var so = new SerializedObject(asset);
                so.FindProperty("m_LightProbeSystem").intValue = (int)LightProbeSystem.ProbeVolumes;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Lighting settings, baking set, sun mode, GI flags, probe volumes and reflection probes in the open Island scene.</summary>
        static int Prepare()
        {
            Directory.CreateDirectory(k_Folder);
            Scene scene = SceneManager.GetActiveScene();

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(k_LightingSettings);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, k_LightingSettings);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.directSampleCount = 16;
            settings.indirectSampleCount = 256;
            settings.environmentSampleCount = 256;
            settings.maxBounces = 3;
            settings.lightmapResolution = 0.5f; // nothing receives a lightmap; this only sizes the colour maps the bounce is read from
            settings.autoGenerate = false;
            Lightmapping.lightingSettings = settings;

            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(k_BakingSet);
            if (set != null && set.minDistanceBetweenProbes != 1.5f) { AssetDatabase.DeleteAsset(k_BakingSet); set = null; }
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();
                set.simplificationLevels = 2;          // bricks 1, 3 and 9 m
                set.minDistanceBetweenProbes = 1.5f;
                AssetDatabase.CreateAsset(set, k_BakingSet);
            }
            set.TryAddScene(AssetDatabase.AssetPathToGUID(scene.path));
            EditorUtility.SetDirty(set);

            Light sun = RenderSettings.sun;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.bounceIntensity = 1f;

            Transform locations = GameObject.Find("Locations").transform;
            var root = GameObject.Find("Interior Light Probes");
            if (root != null) Object.DestroyImmediate(root);
            root = new GameObject("Interior Light Probes");

            VolumeProfile interiorLook = InteriorProfile();
            int count = 0;
            foreach (MeshCollider building in locations.GetComponentsInChildren<MeshCollider>())
            {
                if (building.name == "Glass") continue; // window panes: see-through, not part of the bake
                if (!building.TryGetComponent(out MeshRenderer renderer)) continue;
                GameObjectUtility.SetStaticEditorFlags(building.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                if (building.transform.parent.GetComponent("BuildingInterior") != null) continue; // a storey bounces light; its building has the probes

                Bounds local = building.sharedMesh.bounds;
                var volume = new GameObject(building.name + " Probes").AddComponent<ProbeVolume>();
                volume.transform.SetParent(root.transform, false);
                volume.transform.SetPositionAndRotation(building.transform.TransformPoint(local.center), building.transform.rotation);
                volume.mode = ProbeVolume.Mode.Local;
                volume.size = local.size + Vector3.one * 2f;

                var reflection = new GameObject(building.name + " Reflections").AddComponent<ReflectionProbe>();
                reflection.transform.SetParent(root.transform, false);
                reflection.transform.position = building.transform.TransformPoint(new Vector3(local.center.x, 1.6f, local.center.z));
                reflection.mode = ReflectionProbeMode.Baked;
                reflection.boxProjection = true;
                reflection.resolution = 64;
                reflection.importance = 2;
                Vector3 turned = building.transform.rotation * local.size; // reflection probe boxes are world aligned
                reflection.size = new Vector3(Mathf.Abs(turned.x), local.size.y, Mathf.Abs(turned.z));
                reflection.center = new Vector3(0f, local.center.y - 1.6f, 0f);

                // Exposure lift while the camera is inside, faded over the last 1.5 m from the walls.
                var inside = new GameObject(building.name + " Exposure");
                inside.transform.SetParent(root.transform, false);
                inside.transform.SetPositionAndRotation(building.transform.TransformPoint(local.center), building.transform.rotation);
                // Default layer: URP cameras read volumes on Default only. Weapon and movement queries ignore triggers.
                var box = inside.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = local.size - new Vector3(1.5f, 0f, 1.5f);
                var exposure = inside.AddComponent<Volume>();
                exposure.isGlobal = false;
                exposure.blendDistance = 1.5f;
                exposure.priority = 10f;
                exposure.sharedProfile = interiorLook;
                count++;
            }
            return count;
        }

        static VolumeProfile InteriorProfile()
        {
            AssetDatabase.DeleteAsset(k_InteriorProfile);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, k_InteriorProfile);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(WorldLookExposure() + k_InteriorExposure);
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>The island look's own exposure (the interior volume overrides it, so it adds on top).</summary>
        static float WorldLookExposure()
        {
            var island = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Game/Data/World/VP_Island.asset");
            return island != null && island.TryGet(out ColorAdjustments c) ? c.postExposure.value : 0f;
        }
    }
}
