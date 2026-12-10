using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.EditorTools.Pipeline
{
    /// <summary>
    /// URP look of the island scene (D-123): a global volume with ACES tonemapping, soft bloom for sun glints on the
    /// sea, a little extra contrast and saturation, and a light vignette; post processing on every scene camera.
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
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.6f);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.35f);
            colour.contrast.Override(8f);
            colour.saturation.Override(12f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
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

        /// <summary>Turns on URP post processing for a camera.</summary>
        public static void EnablePost(Camera camera) => camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
    }
}
