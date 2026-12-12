using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.EditorTools.Pipeline
{
    /// <summary>
    /// URP look of the island scene (D-123, D-129): a global volume with ACES tonemapping, soft bloom for sun glints
    /// on the sea, a filmic grade (contrast, slight desaturation, warm balance, cool shadows) and a light vignette; post processing on every scene camera.
    /// Called by the world builder through reflection (Game.Editor has no URP reference, D-005).
    /// </summary>
    public static class WorldLook
    {
        const string k_ProfilePath = "Assets/_Game/Data/World/VP_Island.asset";

        /// <summary>Adds the island volume to the open scene and turns on post processing for its cameras.</summary>
        public static void ApplyIslandLook()
        {
            AssetDatabase.DeleteAsset(k_ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, k_ProfilePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.6f);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.2f);
            colour.contrast.Override(10f);
            colour.saturation.Override(-4f); // filmic, not cartoon green (D-129)
            var balance = profile.Add<WhiteBalance>(true);
            balance.temperature.Override(6f);
            var tones = profile.Add<ShadowsMidtonesHighlights>(true);
            tones.shadows.Override(new Vector4(0.97f, 0.99f, 1.04f, -0.02f)); // cool, slightly deeper shadows
            tones.highlights.Override(new Vector4(1.03f, 1.01f, 0.97f, 0f));  // warm highlights
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);
            foreach (VolumeComponent component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volume = new GameObject("Post Processing (island)").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
                EnablePost(camera);
        }

        /// <summary>Turns on URP post processing and smooth edges (SMAA: grass and leaves shimmer without it) for a camera.</summary>
        public static void EnablePost(Camera camera)
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
