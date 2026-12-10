using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.EditorTools.Pipeline
{
    /// <summary>
    /// Creates the four URP quality tiers (Bible 3.2, 27.1; DECISIONS D-002) by copying the
    /// template's URP asset, and rewrites the Quality settings list to Low, Medium, High, Ultra.
    /// </summary>
    public static class QualityTierSetup
    {
        const string k_Folder = "Assets/_Game/Settings/Rendering";

        struct Tier
        {
            public string Name;
            public float RenderScale;
            public float ShadowDistance;
            public int Cascades;
            public int Msaa;
        }

        static readonly Tier[] k_Tiers =
        {
            new Tier { Name = "Low",    RenderScale = 0.75f, ShadowDistance = 60f,  Cascades = 2, Msaa = 1 },
            new Tier { Name = "Medium", RenderScale = 1.0f,  ShadowDistance = 120f, Cascades = 4, Msaa = 1 },
            new Tier { Name = "High",   RenderScale = 1.0f,  ShadowDistance = 180f, Cascades = 4, Msaa = 2 },
            new Tier { Name = "Ultra",  RenderScale = 1.0f,  ShadowDistance = 250f, Cascades = 4, Msaa = 4 },
        };

        /// <summary>Entry point called by BuildTools.SetupProject. Idempotent.</summary>
        /// <summary>
        /// GPU Resident Drawer needs BatchRendererGroup shader variants, or player builds strip them
        /// ("BatchRendererGroup Variants" must be Keep All).
        /// </summary>
        static void KeepBatchRendererGroupVariants()
        {
            UnityEngine.Object graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var so = new SerializedObject(graphics);
            SerializedProperty stripping = so.FindProperty("m_BrgStripping");
            if (stripping == null) return;
            stripping.intValue = 2; // Keep All
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Apply()
        {
            var source = FindTemplateAsset();
            Directory.CreateDirectory(k_Folder);

            var assets = new UniversalRenderPipelineAsset[k_Tiers.Length];
            for (int i = 0; i < k_Tiers.Length; i++)
                assets[i] = CreateOrUpdateTier(source, k_Tiers[i]);

            SetForwardPlus(assets[1]);
            GraphicsSettings.defaultRenderPipeline = assets[1];
            WriteQualityLevels(assets);
            KeepBatchRendererGroupVariants();
            AssetDatabase.SaveAssets();
            Debug.Log("[QualityTierSetup] Quality tiers Low, Medium, High, Ultra configured.");
        }

        static UniversalRenderPipelineAsset FindTemplateAsset()
        {
            // The URP template ships PC and Mobile assets and defaults to Mobile; tiers must clone the PC one.
            foreach (string guid in AssetDatabase.FindAssets("PC_RPAsset t:UniversalRenderPipelineAsset"))
            {
                var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (pc != null) return pc;
            }
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset current)
                return current;
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            throw new Exception("[QualityTierSetup] No URP asset found. Create the project from the URP template.");
        }

        static UniversalRenderPipelineAsset CreateOrUpdateTier(UniversalRenderPipelineAsset source, Tier tier)
        {
            string path = $"{k_Folder}/URP_{tier.Name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path))
                    throw new Exception($"[QualityTierSetup] Could not copy URP asset to {path}");
                asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            }

            asset.renderScale = tier.RenderScale;
            asset.shadowDistance = tier.ShadowDistance;
            asset.shadowCascadeCount = tier.Cascades;
            asset.msaaSampleCount = tier.Msaa;
            asset.supportsHDR = true;
            SetUpscalerPriority(asset);
            asset.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing;
            asset.gpuResidentDrawerEnableOcclusionCullingInCameras = true;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>STP first, then Auto. URP 17.7 only exposes the priority list as a serialized field.</summary>
        static void SetUpscalerPriority(UniversalRenderPipelineAsset asset)
        {
            var so = new SerializedObject(asset);
            SerializedProperty list = so.FindProperty("m_UpscalerPriority");
            if (list == null) return;
            list.arraySize = 2;
            (string id, string name)[] entries =
            {
                ("unity.stp", "Spatial-Temporal Post-Processing"),
                ("unity.auto", "Auto (Bilinear or Nearest-Neighbor)"),
            };
            for (int i = 0; i < entries.Length; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("upscalerId").stringValue = entries[i].id;
                entry.FindPropertyRelative("upscalerName").stringValue = entries[i].name;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Forward+ is required by the GPU Resident Drawer (Bible 3.2). Tiers share the template's renderer.</summary>
        static void SetForwardPlus(UniversalRenderPipelineAsset asset)
        {
            var so = new SerializedObject(asset);
            SerializedProperty list = so.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is UniversalRendererData data)
                {
                    data.renderingMode = RenderingMode.ForwardPlus;
                    EditorUtility.SetDirty(data);
                }
            }
        }

        /// <summary>Replaces the Quality settings list. Unity has no public API to add levels, so edit the asset.</summary>
        static void WriteQualityLevels(UniversalRenderPipelineAsset[] assets)
        {
            var qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new SerializedObject(qualityAsset);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            if (levels.arraySize == 0)
                throw new Exception("[QualityTierSetup] QualitySettings has no levels to clone.");

            while (levels.arraySize < k_Tiers.Length)
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);
            while (levels.arraySize > k_Tiers.Length)
                levels.DeleteArrayElementAtIndex(levels.arraySize - 1);

            for (int i = 0; i < k_Tiers.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = k_Tiers[i].Name;
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
            }
            so.FindProperty("m_CurrentQuality").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(1, true);
        }
    }
}
