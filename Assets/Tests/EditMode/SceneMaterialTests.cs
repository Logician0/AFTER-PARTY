using Game.Util;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Every renderer in the shipped scenes draws in a URP player (D-124): it has materials, each is a saved
    /// asset (not built in memory), and its shader is a supported URP or skybox shader, never built-in Standard.
    /// </summary>
    public class SceneMaterialTests
    {
        static readonly string[] k_Scenes =
        {
            "Assets/_Game/Scenes/Test/MansionSlice.unity",
            "Assets/_Game/Scenes/World/Island.unity",
            "Assets/_Game/Scenes/World/Tiles/Tile_2_1.unity",
        };

        [Test]
        public void RuntimePlaceholderMaterialShipsInResources()
        {
            Material material = PlaceholderMaterial.Shared;
            Assert.IsNotNull(material, "Resources/" + PlaceholderMaterial.k_ResourceName);
            StringAssert.StartsWith("Universal Render Pipeline/", material.shader.name);
        }

        [Test, Timeout(1200000)] // the built island takes minutes to open from the external drive
        public void EveryRendererHasASavedUrpMaterial([ValueSource(nameof(k_Scenes))] string scenePath)
        {
            if (!System.IO.File.Exists(scenePath)) Assert.Ignore(scenePath + " not generated");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                int checkedCount = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer) continue;
                    Assert.IsNotEmpty(renderer.sharedMaterials, renderer.name);
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        Assert.IsNotNull(material, $"{renderer.name} has an empty material slot");
                        Assert.IsTrue(AssetDatabase.Contains(material), $"{renderer.name}: material {material.name} is not a saved asset");
                        Assert.IsTrue(material.shader.isSupported, $"{renderer.name}: {material.shader.name} unsupported");
                        StringAssert.DoesNotStartWith("Standard", material.shader.name, renderer.name);
                        StringAssert.DoesNotStartWith("Hidden/InternalErrorShader", material.shader.name, renderer.name);
                        checkedCount++;
                    }
                }
                foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    Assert.IsNotNull(terrain.materialTemplate, terrain.name + " has no terrain material");
                    checkedCount++;
                }
                Assert.Greater(checkedCount, 0, "scene has renderers or terrain");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
