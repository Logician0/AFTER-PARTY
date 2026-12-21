using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Core;
using Game.Cutscenes;
using Game.Player;
using Game.Sky;
using Game.Story;
using Game.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.Util
{
    /// <summary>
    /// Frame time measurements in the real game (D-157). Started with <c>-perfTour &lt;spots file&gt; [-perfOut &lt;folder&gt;]</c>
    /// the player skips the cutscenes, is put on every spot of the file (lines "name x z yaw"), and the frame times standing
    /// and walking are written to perf.csv with a picture of each spot. <c>-perfParts</c> also measures the first spot with parts of the world
    /// switched off, to show what costs the time. A spot line may go on with an hour of the day and a weather ("22 Storm"); a
    /// name starting with "drive" crosses the island at 14 m/s for half a minute. <c>-perfSweep &lt;metres&gt;</c> then looks in
    /// four directions from a grid of places over the whole island (perf_sweep.csv, slowest first). <c>-perfOutbreak</c> lets the
    /// island's infected out first. Without arguments it does nothing.
    /// </summary>
    public sealed class PerfTour : MonoBehaviour
    {
        const float k_Settle = 8f, k_Measure = 6f;

        string m_Spots, m_Out;
        bool m_Parts, m_Outbreak;
        float m_Sweep;
        readonly StringBuilder m_Table = new StringBuilder("spot,frames,mean ms,p95 ms,worst ms,cpu main ms,cpu render ms,gpu ms,frames over 33 ms,picture size,draw calls,triangles M,memory MB\n");
        readonly FrameTiming[] m_Timing = new FrameTiming[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string spots = null, output = ".";
            bool parts = false, outbreak = false;
            float sweep = 0f;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-perfTour" && i + 1 < args.Length) spots = args[i + 1];
                if (args[i] == "-perfOut" && i + 1 < args.Length) output = args[i + 1];
                if (args[i] == "-perfParts") parts = true;
                if (args[i] == "-perfOutbreak") outbreak = true;
                if (args[i] == "-perfSweep" && i + 1 < args.Length) sweep = float.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            if (string.IsNullOrEmpty(spots)) return;
            Application.runInBackground = true;
            var go = new GameObject("Perf Tour");
            DontDestroyOnLoad(go);
            var tour = go.AddComponent<PerfTour>();
            tour.m_Spots = spots;
            tour.m_Out = output;
            tour.m_Parts = parts;
            tour.m_Outbreak = outbreak;
            tour.m_Sweep = sweep;
        }

        IEnumerator Start()
        {
            float began = Time.realtimeSinceStartup;
            FirstPersonController player = null;
            while (player == null || SceneManager.GetActiveScene().name == "Boot")
            {
                SkipCutscenes();
                player = FindAnyObjectByType<FirstPersonController>();
                yield return new WaitForSecondsRealtime(0.25f);
            }
            Debug.Log($"[PerfTour] island ready after {Time.realtimeSinceStartup - began:F1} s, {Screen.width}x{Screen.height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            for (float t = 0f; t < 6f; t += 0.25f) { SkipCutscenes(); yield return new WaitForSecondsRealtime(0.25f); }

            if (m_Outbreak) Services.Get<StoryState>().Set(StoryFlags.CctvSeen);

            bool first = true;
            foreach (string line in File.ReadAllLines(m_Spots))
            {
                string[] p = line.Split(' ');
                if (p.Length < 4) continue;
                float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
                yield return Go(player, F(p[1]), F(p[2]), F(p[3]));
                if (p.Length > 5) yield return Conditions(F(p[4]), (Weather)System.Enum.Parse(typeof(Weather), p[5]));
                if (p[0].StartsWith("drive"))
                {
                    yield return Measure(p[0], player.transform, 14f, 30f);
                    File.WriteAllText(Path.Combine(m_Out, "perf.csv"), m_Table.ToString());
                    continue;
                }
                yield return Measure(p[0], null);
                ScreenCapture.CaptureScreenshot(Path.Combine(m_Out, "perf_" + p[0] + ".png"));
                yield return null;
                yield return null;
                yield return Measure(p[0] + " walking", player.transform);
                if (first && m_Parts)
                {
                    yield return Go(player, F(p[1]), F(p[2]), F(p[3]));
                    yield return Parts(player);
                }
                first = false;
                File.WriteAllText(Path.Combine(m_Out, "perf.csv"), m_Table.ToString());
            }
            if (m_Sweep > 0f) yield return Sweep(player);
            Debug.Log("[PerfTour] done");
            Application.Quit();
        }

        /// <summary>Sets the hour and the weather and waits until the sky, fog and rain have followed.</summary>
        static IEnumerator Conditions(float hour, Weather weather)
        {
            var cycle = FindAnyObjectByType<DayNightCycle>();
            var sky = FindAnyObjectByType<WeatherSystem>();
            if (cycle != null) cycle.Hour = hour;
            if (sky != null) sky.Forced = weather;
            yield return new WaitForSecondsRealtime(20f);
        }

        /// <summary>Four looks from every place of a grid over the land, at noon in clear weather.</summary>
        IEnumerator Sweep(FirstPersonController player)
        {
            yield return Conditions(12f, Weather.Clear);
            var rows = new List<(float ms, string row)>();
            var streamer = FindAnyObjectByType<WorldStreamer>();
            for (float z = m_Sweep * 0.5f; z < WorldGrid.k_SizeZ; z += m_Sweep)
            for (float x = m_Sweep * 0.5f; x < WorldGrid.k_SizeX; x += m_Sweep)
            {
                if (streamer == null || !streamer.IsLand(WorldGrid.TileOf(new Vector3(x, 0f, z)))) continue;
                yield return Go(player, x, z, 0f, 2f);
                float y = Ground(x, z);
                if (y < WorldGrid.k_SeaLevel + 0.5f) continue;
                for (int d = 0; d < 4; d++)
                {
                    player.transform.rotation = Quaternion.Euler(0f, d * 90f, 0f);
                    yield return new WaitForSecondsRealtime(0.3f);
                    float sum = 0f, worst = 0f;
                    int n = 0;
                    while (sum < 600f || n < 5)
                    {
                        yield return null;
                        float ms = Time.unscaledDeltaTime * 1000f;
                        sum += ms;
                        worst = Mathf.Max(worst, ms);
                        n++;
                    }
                    rows.Add((sum / n, string.Format(CultureInfo.InvariantCulture, "{0:F0},{1:F0},{2},{3:F1},{4:F1}", x, z, d * 90, sum / n, worst)));
                }
            }
            rows.Sort((a, b) => b.ms.CompareTo(a.ms));
            var table = new StringBuilder("x,z,yaw,mean ms,worst ms\n");
            foreach ((float _, string row) in rows) table.AppendLine(row);
            File.WriteAllText(Path.Combine(m_Out, "perf_sweep.csv"), table.ToString());
            Debug.Log($"[PerfTour] sweep: {rows.Count} looks, {rows.FindAll(r => r.ms > 33.3f).Count} slower than 30 frames a second");
        }

        static void SkipCutscenes()
        {
            foreach (CutscenePlayer player in FindObjectsByType<CutscenePlayer>(FindObjectsInactive.Exclude)) player.Skip();
        }

        IEnumerator Go(FirstPersonController player, float x, float z, float yaw, float settle = k_Settle)
        {
            var body = player.GetComponent<CharacterController>();
            player.enabled = false;
            body.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(x, 400f, z), Quaternion.Euler(0f, yaw, 0f));
            var streamer = FindAnyObjectByType<WorldStreamer>();
            float until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until && streamer != null && !streamer.Wanted(player.transform.position).TrueForAll(streamer.IsLoaded)) yield return null;
            yield return null;
            Physics.SyncTransforms();
            player.transform.position = new Vector3(x, Ground(x, z) + 0.1f, z);
            player.CameraPivot.localRotation = Quaternion.identity;
            SkipCutscenes();
            yield return new WaitForSecondsRealtime(settle);
            SkipCutscenes();
        }

        /// <summary>The terrain itself, not the roof or lamp over it.</summary>
        static float Ground(float x, float z)
        {
            float y = 0f;
            foreach (Terrain t in Terrain.activeTerrains)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (x >= o.x && z >= o.z && x <= o.x + s.x && z <= o.z + s.z) y = t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
            }
            return y;
        }

        IEnumerator Measure(string spot, Transform walker, float speed = 6f, float seconds = k_Measure)
        {
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            var times = new List<float>();
            double main = 0, render = 0, gpu = 0, calls = 0, tris = 0;
            int timed = 0;
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                times.Add(ms);
                if (walker != null)
                {
                    Vector3 at = walker.position + walker.forward * (speed * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
                    at.y = Ground(at.x, at.z) + 0.1f;
                    walker.position = at;
                    if (speed < 10f) walker.Rotate(0f, 12f * Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0f);
                }
                calls += draws.LastValue;
                tris += triangles.LastValue;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, m_Timing) == 0) continue;
                main += m_Timing[0].cpuMainThreadFrameTime;
                render += m_Timing[0].cpuRenderThreadFrameTime;
                gpu += m_Timing[0].gpuFrameTime;
                timed++;
            }
            times.Sort();
            float sum = 0f;
            foreach (float t in times) sum += t;
            int n = times.Count;
            timed = Mathf.Max(1, timed);
            string row = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F1},{3:F1},{4:F1},{5:F1},{6:F1},{7:F1},{11},{12:F2},{8:F0},{9:F2},{10:F0}", spot, n, sum / n, times[(int)((n - 1) * 0.95f)], times[n - 1],
                main / timed, render / timed, gpu / timed, calls / n, tris / n / 1e6, memory.LastValue / 1048576.0, times.FindAll(t => t > 33.4f).Count, FrameGuard.Scale);
            m_Table.AppendLine(row);
            Debug.Log($"[PerfTour] {row}");
        }

        /// <summary>The same view with one part of the world switched off at a time.</summary>
        IEnumerator Parts(FirstPersonController player)
        {
            yield return Measure("all", null);
            var grass = new List<Behaviour>(FindObjectsByType<GrassField>(FindObjectsSortMode.None));
            yield return Without("no grass", grass);
            yield return Without("no terrain", new List<Behaviour>(Terrain.activeTerrains));
            foreach (Terrain t in Terrain.activeTerrains) t.drawTreesAndFoliage = false;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("no trees and plants", null);
            foreach (Terrain t in Terrain.activeTerrains) { t.drawTreesAndFoliage = true; t.detailObjectDistance = 0f; }
            yield return new WaitForSecondsRealtime(2f);
            yield return Measure("no plants", null);
            foreach (Terrain t in Terrain.activeTerrains) t.detailObjectDistance = 60f;
            float bias = QualitySettings.lodBias;
            foreach (float b in new[] { 1.4f, 1f })
            {
                QualitySettings.lodBias = b;
                yield return new WaitForSecondsRealtime(1f);
                yield return Measure($"lod bias {b} of {bias}", null);
            }
            QualitySettings.lodBias = bias;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            int msaa = pipeline.msaaSampleCount;
            pipeline.msaaSampleCount = 1;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure($"msaa 1 of {msaa}", null);
            pipeline.msaaSampleCount = msaa;
            float far0 = pipeline.shadowDistance;
            pipeline.shadowDistance = far0 * 0.5f;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("half shadow distance", null);
            pipeline.shadowDistance = far0;
            pipeline.renderScale = 0.7f;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("picture 0.7", null);
            pipeline.renderScale = 1f;
            foreach (ScriptableRendererFeature feature in Features(pipeline))
            {
                if (!feature.isActive) continue;
                feature.SetActive(false);
                yield return new WaitForSecondsRealtime(1f);
                yield return Measure("no " + feature.name, null);
                feature.SetActive(true);
            }
            var sun = RenderSettings.sun;
            var sunData = sun.GetComponent<UniversalAdditionalLightData>();
            if (sunData != null)
            {
                SoftShadowQuality soft = sunData.softShadowQuality;
                sunData.softShadowQuality = SoftShadowQuality.Medium;
                yield return new WaitForSecondsRealtime(1f);
                yield return Measure($"medium soft shadows, not {soft}", null);
                sunData.softShadowQuality = soft;
            }
            LightShadows shadows = sun.shadows;
            sun.shadows = LightShadows.None;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("no sun shadows", null);
            sun.shadows = shadows;
            var lights = new List<Behaviour>();
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l != sun) lights.Add(l);
            yield return Without($"no lamps ({lights.Count} on)", lights);
            var probes = new List<Behaviour>(FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None));
            yield return Without($"no reflection probes ({probes.Count})", probes);
            var zombies = new List<Behaviour>(FindObjectsByType<Animator>(FindObjectsSortMode.None));
            yield return Without($"no animators ({zombies.Count})", zombies);
            Camera camera = player.GetComponentInChildren<Camera>();
            float far = camera.farClipPlane;
            camera.farClipPlane = 150f;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("view 150 m", null);
            camera.farClipPlane = far;
            var props = new List<GameObject>();
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Props") props.Add(t.gameObject);
            foreach (GameObject g in props) g.SetActive(false);
            yield return new WaitForSecondsRealtime(3f);
            yield return Measure($"no indoor props ({props.Count} buildings)", null);
            var renderers = new List<Renderer>();
            foreach (Renderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.enabled) renderers.Add(r);
            foreach (Renderer r in renderers) r.enabled = false;
            yield return new WaitForSecondsRealtime(3f);
            yield return Measure($"no buildings either ({renderers.Count} renderers)", null);
            foreach (Renderer r in renderers) if (r != null) r.enabled = true;
            foreach (GameObject g in props) if (g != null) g.SetActive(true);
            yield return new WaitForSecondsRealtime(3f);
        }

        static List<ScriptableRendererFeature> Features(UniversalRenderPipelineAsset pipeline)
        {
            var features = new List<ScriptableRendererFeature>();
            foreach (ScriptableRendererData data in pipeline.rendererDataList) if (data != null) features.AddRange(data.rendererFeatures);
            return features;
        }

        IEnumerator Without(string what, List<Behaviour> parts)
        {
            foreach (Behaviour b in parts) b.enabled = false;
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure(what, null);
            foreach (Behaviour b in parts) if (b != null) b.enabled = true;
            yield return new WaitForSecondsRealtime(1f);
        }
    }
}
