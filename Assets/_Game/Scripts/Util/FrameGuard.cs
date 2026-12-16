using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Util
{
    /// <summary>
    /// Last resort for the 30 frames a second floor (D-158, D-160). The world is built to stay above it at full quality; if a
    /// view still costs the graphics chip too much, trees and props first change to their lighter shapes a little nearer, which
    /// saves most in the jungle and is hardly seen. Only if that is not enough is the 3D picture drawn smaller and rebuilt by
    /// the temporal upscaler that is always on (STP). Everything returns as soon as there is room. Text and menus stay sharp.
    /// <c>-noGuard</c> switches it off for measuring.
    /// </summary>
    public sealed class FrameGuard : MonoBehaviour
    {
        /// <summary>Above this mean frame time in ms it takes a step down; it steps up only if that is expected to stay under k_Easy.</summary>
        public const float k_Slow = 29f, k_Easy = 25f;

        /// <summary>The steps from full quality down: distance of the detailed shapes, size of the picture, expected share of the frame time.</summary>
        public static readonly (float detail, float scale, float cost)[] k_Steps =
        {
            (1f, 1f, 1f), (0.8f, 1f, 0.94f), (0.65f, 1f, 0.88f), (0.5f, 1f, 0.82f), (0.5f, 0.9f, 0.75f), (0.5f, 0.8f, 0.69f), (0.5f, 0.7f, 0.63f), (0.5f, 0.6f, 0.58f),
        };

        const float k_Look = 0.4f;

        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        float m_Time, m_Gpu, m_FullBias;
        int m_Step, m_Frames, m_Easy;

        /// <summary>Size of the 3D picture now, 1 = the window's own resolution.</summary>
        public static float Scale { get; private set; } = 1f;

        /// <summary>The step now, 0 = full quality.</summary>
        public static int Step { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noGuard") >= 0) return;
            DontDestroyOnLoad(new GameObject("Frame Guard", typeof(FrameGuard)));
        }

        void Awake() => m_FullBias = QualitySettings.lodBias;

        /// <summary>The next step from the mean frame and graphics time in ms (tested).</summary>
        public static int Next(int step, float frameMs, float gpuMs, ref int easy)
        {
            if (frameMs > k_Slow && gpuMs > frameMs * 0.75f) // less to draw does not help a busy processor
            {
                easy = 0;
                return Mathf.Min(k_Steps.Length - 1, step + (frameMs > k_Slow * 1.25f ? 2 : 1));
            }
            bool room = step > 0 && frameMs * k_Steps[step - 1].cost / k_Steps[step].cost < k_Easy;
            easy = room ? easy + 1 : 0;
            if (easy < 5) return step; // two seconds of room, so that it does not swing
            easy = 0;
            return step - 1;
        }

        void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timing) > 0) m_Gpu += (float)m_Timing[0].gpuFrameTime;
            m_Time += Mathf.Min(Time.unscaledDeltaTime, 0.1f); // one long loading frame says nothing about drawing
            m_Frames++;
            if (m_Time < k_Look) return;
            int next = Next(m_Step, m_Time * 1000f / m_Frames, m_Gpu / m_Frames, ref m_Easy);
            m_Time = m_Gpu = 0f;
            m_Frames = 0;
            if (next == m_Step || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
            Step = m_Step = next;
            QualitySettings.lodBias = m_FullBias * k_Steps[next].detail;
            if (Mathf.Approximately(Scale, k_Steps[next].scale)) return;
            pipeline.renderScale = Scale = k_Steps[next].scale;
        }
    }
}
