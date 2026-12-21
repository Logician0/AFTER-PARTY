using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Batch mode entry points (Bible 3.4). Call with
    /// <c>Unity -batchmode -projectPath ... -executeMethod Game.EditorTools.BuildTools.&lt;Method&gt;</c>,
    /// or through <c>tools/unity.sh</c>. Every method throws on failure so the editor exits non zero.
    /// </summary>
    public static class BuildTools
    {
        const string k_ProductName = Game.Core.GameInfo.k_GameName;
        const string k_CompanyName = k_ProductName; // no studio name yet; with the product name it says where saves lie
        const string k_Icon = "Assets/_Game/Art/UI/AppIcon.png"; // drawn by tools/art/app_art.py

        const string k_BootScene = "Assets/_Game/Scenes/Boot/Boot.unity";
        const string k_MainMenuScene = "Assets/_Game/Scenes/MainMenu/MainMenu.unity";
        const string k_TestScene = "Assets/_Game/Scenes/Test/Test.unity";

        /// <summary>Packages from Bible 3.1. URP itself comes from the project template.</summary>
        static readonly string[] k_Packages =
        {
            "com.unity.inputsystem",
            "com.unity.cinemachine",
            "com.unity.timeline",
            "com.unity.addressables",
            "com.unity.ai.navigation",
            "com.unity.burst",
            "com.unity.collections",
            "com.unity.mathematics",
            "com.unity.visualeffectgraph",
            "com.unity.ugui",
            "com.unity.test-framework",
            "com.unity.modules.video",
        };

        /// <summary>Creates core scenes, the build list, player settings and quality tiers. Safe to rerun.</summary>
        public static void SetupProject()
        {
            CreateSceneIfMissing(k_BootScene, NewSceneSetup.EmptyScene);
            CreateSceneIfMissing(k_MainMenuScene, NewSceneSetup.DefaultGameObjects);
            CreateSceneIfMissing(k_TestScene, NewSceneSetup.DefaultGameObjects);

            // Core scenes first; scenes other tools added (e.g. MansionSlice) are kept after them.
            string[] core = { k_BootScene, k_MainMenuScene, k_TestScene };
            EditorBuildSettings.scenes = core
                .Select(path => new EditorBuildSettingsScene(path, true))
                .Concat(EditorBuildSettings.scenes.Where(s => !core.Contains(s.path)))
                .ToArray();

            ApplyIdentity();
            // IL2CPP for Windows is unavailable when building on a Mac (Bible 30.2).
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            InvokePipelineSetup();
            AssetDatabase.SaveAssets();
            Debug.Log("[BuildTools] SetupProject complete.");
        }

        /// <summary>
        /// Adds the Bible 3.1 package set at the versions the installed editor recommends.
        /// Run WITHOUT -quit: the method exits the editor itself when the request finishes.
        /// </summary>
        public static void InstallPackages()
        {
            AddAndRemoveRequest request = Client.AddAndRemove(k_Packages);
            EditorApplication.update += Poll;

            void Poll()
            {
                if (!request.IsCompleted) return;
                EditorApplication.update -= Poll;
                if (request.Status == StatusCode.Success)
                {
                    Debug.Log("[BuildTools] Packages installed: " +
                              string.Join(", ", request.Result.Select(p => p.packageId)));
                    EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError("[BuildTools] Package install failed: " + request.Error?.message);
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>
        /// Build output root. The project drive is exFAT, where macOS writes "._" AppleDouble files that make
        /// Unity's build copy step fail ("File exists"). Set GAME_BUILD_ROOT to a folder on an APFS volume
        /// (tools/unity.sh does this); defaults to Builds/ in the project.
        /// </summary>
        static string BuildRoot =>
            Environment.GetEnvironmentVariable("GAME_BUILD_ROOT") is { Length: > 0 } root ? root : "Builds";

        /// <summary>Builds &lt;BuildRoot&gt;/Windows/After the Party.exe (64 bit, Mono, LZ4).</summary>
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, Path.Combine(BuildRoot, "Windows", $"{k_ProductName}.exe"));

        /// <summary>Builds &lt;BuildRoot&gt;/Mac/After the Party.app.</summary>
        public static void BuildMac() =>
            Build(BuildTarget.StandaloneOSX, Path.Combine(BuildRoot, "Mac", $"{k_ProductName}.app"));

        /// <summary>Bakes lighting for every scene in the build list, one at a time.</summary>
        public static void BakeLighting()
        {
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                if (!Lightmapping.Bake())
                    throw new Exception($"[BuildTools] Lighting bake failed for {scene.path}");
                EditorSceneManager.SaveOpenScenes();
            }
            Debug.Log("[BuildTools] BakeLighting complete.");
        }

        /// <summary>Terrain generation pipeline (Bible 7.5). Implemented in Phase 2 (BACKLOG B-001).</summary>
        public static void GenerateWorld()
        {
            Debug.LogWarning("[BuildTools] GenerateWorld is implemented in Phase 2 (BACKLOG B-001).");
        }

        /// <summary>Data validation (Bible 31.2). Implemented in Phase 5 (BACKLOG B-002).</summary>
        public static void ValidateAssets()
        {
            Debug.LogWarning("[BuildTools] ValidateAssets is implemented in Phase 5 (BACKLOG B-002).");
        }

        /// <summary>Name and icon of the application.</summary>
        static void ApplyIdentity()
        {
            PlayerSettings.productName = k_ProductName;
            PlayerSettings.companyName = k_CompanyName;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(k_Icon);
            if (icon == null) throw new Exception($"[BuildTools] No icon at {k_Icon}");
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, Enumerable.Repeat(icon, sizes.Length).ToArray(), IconKind.Application);
        }

        static void Build(BuildTarget target, string locationPath)
        {
            ApplyIdentity();
            Directory.CreateDirectory(Path.GetDirectoryName(locationPath)!);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = locationPath,
                target = target,
                options = BuildOptions.CompressWithLz4,
            };
            if (options.scenes.Length == 0)
                throw new Exception("[BuildTools] No scenes in the build list. Run SetupProject first.");

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"[BuildTools] {target} build {summary.result} with {summary.totalErrors} errors.");

            RemoveAppleDoubleFiles(Path.GetDirectoryName(locationPath)!);
            Debug.Log($"[BuildTools] {target} build OK: {locationPath}, {summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime}.");
        }

        /// <summary>Deletes "._" AppleDouble files copied from the exFAT staging folder; they are junk on Windows.</summary>
        static void RemoveAppleDoubleFiles(string folder)
        {
            foreach (string file in Directory.EnumerateFiles(folder, "._*", SearchOption.AllDirectories).ToArray())
                File.Delete(file);
        }

        static void CreateSceneIfMissing(string path, NewSceneSetup setup)
        {
            if (File.Exists(path)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var scene = EditorSceneManager.NewScene(setup, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new Exception($"[BuildTools] Could not save scene {path}");
        }

        /// <summary>Calls Game.EditorTools.Pipeline.QualityTierSetup.Apply in the URP assembly (DECISIONS D-005).</summary>
        static void InvokePipelineSetup()
        {
            Type type = Type.GetType("Game.EditorTools.Pipeline.QualityTierSetup, Game.Editor.Pipeline");
            if (type == null)
                throw new Exception("[BuildTools] Game.Editor.Pipeline assembly missing. Is URP installed and compiling?");
            type.GetMethod("Apply")!.Invoke(null, null);
        }
    }
}
