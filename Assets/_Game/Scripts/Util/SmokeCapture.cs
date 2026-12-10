using System.Collections;
using Game.Cutscenes;
using UnityEngine;

namespace Game.Util
{
    /// <summary>
    /// Player smoke test (D-124): launched with <c>-smokeShot &lt;png path&gt; [-smokeDelay seconds]</c>, the
    /// player skips cutscenes, waits, saves a screenshot, logs renderers whose shader cannot draw, and quits. Without the
    /// argument it does nothing.
    /// </summary>
    public class SmokeCapture : MonoBehaviour
    {
        string m_Path;
        float m_Delay = 8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string path = null;
            float delay = 8f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-smokeShot") path = args[i + 1];
                if (args[i] == "-smokeDelay") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out delay);
            }
            if (string.IsNullOrEmpty(path)) return;
            Application.runInBackground = true; // launched from a script, the window may never get focus
            var go = new GameObject("Smoke Capture");
            DontDestroyOnLoad(go);
            var capture = go.AddComponent<SmokeCapture>();
            capture.m_Path = path;
            capture.m_Delay = delay;
        }

        IEnumerator Start()
        {
            // Skip cutscenes as they start so the frame shows the world, not a placeholder card.
            for (float t = 0f; t < m_Delay; t += 0.25f)
            {
                foreach (CutscenePlayer player in FindObjectsByType<CutscenePlayer>(FindObjectsInactive.Exclude)) player.Skip();
                yield return new WaitForSecondsRealtime(0.25f);
            }
            int broken = 0, total = 0;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            foreach (Material m in r.sharedMaterials)
            {
                total++;
                if (m != null && m.shader != null && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader") continue;
                broken++;
                Debug.LogWarning($"[SmokeCapture] cannot draw {r.name}: {(m == null ? "no material" : m.shader == null ? m.name + " no shader" : m.shader.name)}");
            }
            Debug.Log($"[SmokeCapture] {total} renderer materials, {broken} broken, scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            ScreenCapture.CaptureScreenshot(m_Path);
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit();
        }
    }
}
