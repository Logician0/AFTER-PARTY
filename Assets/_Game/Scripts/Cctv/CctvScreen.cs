using Game.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Game.Cctv
{
    /// <summary>
    /// Full screen CCTV monitor UI built in code: feed image, camera and time label, placeholder caption,
    /// evidence counter, controls line and a short message. Plays a recording's video if its file exists.
    /// </summary>
    public class CctvScreen : MonoBehaviour
    {
        const string k_Help = "Left / Right  camera      Up / Down  recording      Space  mark evidence      Esc  leave";

        RawImage m_Feed;
        Text m_Header;
        Text m_Caption;
        Text m_Counter;
        Text m_Message;
        VideoPlayer m_Video;
        RenderTexture m_VideoTexture;
        float m_MessageTimer;

        public string HeaderText => m_Header.text;
        public string CaptionText => m_Caption.text;
        public string MessageText => m_Message.text;

        public static CctvScreen Create()
        {
            GameObject canvas = UiFactory.CreateCanvas("CCTV Screen", 20);
            UiFactory.CreateFullscreenImage(canvas.transform, "Backdrop", new Color(0.02f, 0.03f, 0.03f, 1f));
            var screen = canvas.AddComponent<CctvScreen>();
            screen.Build(canvas.transform);
            return screen;
        }

        void Build(Transform root)
        {
            var feedGo = new GameObject("Feed", typeof(RectTransform), typeof(RawImage));
            feedGo.transform.SetParent(root, false);
            m_Feed = feedGo.GetComponent<RawImage>();
            m_Feed.raycastTarget = false;
            RectTransform feedRect = m_Feed.rectTransform;
            feedRect.anchorMin = new Vector2(0.08f, 0.14f);
            feedRect.anchorMax = new Vector2(0.92f, 0.86f);
            feedRect.offsetMin = feedRect.offsetMax = Vector2.zero;

            m_Caption = UiFactory.CreateText(feedGo.transform, "Caption", 30, TextAnchor.MiddleCenter);
            UiFactory.Stretch(m_Caption.rectTransform);
            m_Caption.rectTransform.offsetMin = new Vector2(80f, 40f);
            m_Caption.rectTransform.offsetMax = new Vector2(-80f, -40f);

            m_Header = Label(root, "Header", 28, TextAnchor.UpperLeft, new Vector2(0.08f, 0.93f));
            m_Counter = Label(root, "Counter", 28, TextAnchor.UpperRight, new Vector2(0.92f, 0.93f));
            m_Message = Label(root, "Message", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.1f));
            Text help = Label(root, "Help", 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.05f));
            help.text = k_Help;
            help.color = new Color(1f, 1f, 1f, 0.6f);

            m_Video = gameObject.AddComponent<VideoPlayer>();
            m_Video.playOnAwake = false;
            m_Video.isLooping = true;
            m_Video.renderMode = VideoRenderMode.RenderTexture;
            m_Video.audioOutputMode = VideoAudioOutputMode.None;
        }

        static Text Label(Transform root, string name, int size, TextAnchor alignment, Vector2 anchor)
        {
            Text text = UiFactory.CreateText(root, name, size, alignment);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(alignment == TextAnchor.UpperLeft ? 0f : alignment == TextAnchor.UpperRight ? 1f : 0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1500f, 50f);
            text.text = "";
            return text;
        }

        /// <summary>Shows a live camera texture.</summary>
        public void ShowLive(string header, Texture feed)
        {
            StopVideo();
            m_Header.text = header;
            m_Feed.texture = feed;
            m_Feed.color = feed != null ? Color.white : new Color(0.1f, 0.1f, 0.1f);
            m_Caption.text = feed != null ? "" : "NO SIGNAL";
        }

        /// <summary>Shows a recording: its video if the file exists, otherwise its placeholder caption.</summary>
        public void ShowRecording(string header, CctvRecording recording, bool marked)
        {
            StopVideo();
            m_Header.text = header + (marked ? "      EVIDENCE" : "");
            string path = CctvArchive.VideoPath(recording);
            if (CctvArchive.HasVideo(recording))
            {
                if (m_VideoTexture == null) m_VideoTexture = new RenderTexture(1280, 720, 0) { name = "CCTV_Playback" };
                m_Video.targetTexture = m_VideoTexture;
                m_Video.url = path;
                m_Video.Play();
                m_Feed.texture = m_VideoTexture;
                m_Feed.color = Color.white;
                m_Caption.text = "";
                return;
            }
            m_Feed.texture = null;
            m_Feed.color = new Color(0.12f, 0.14f, 0.13f);
            m_Caption.text = recording.Caption;
        }

        public void SetCounter(int found, int required) => m_Counter.text = $"Evidence {found} / {required}";

        public void Flash(string message)
        {
            m_Message.text = message;
            m_MessageTimer = 2.5f;
        }

        void Update()
        {
            if (m_MessageTimer > 0f && (m_MessageTimer -= Time.unscaledDeltaTime) <= 0f) m_Message.text = "";
        }

        void StopVideo()
        {
            if (m_Video.isPlaying) m_Video.Stop();
        }

        void OnDestroy()
        {
            if (m_VideoTexture != null) m_VideoTexture.Release();
            Destroy(m_VideoTexture);
        }
    }
}
