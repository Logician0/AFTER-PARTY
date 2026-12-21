using System;
using System.Collections.Generic;
using System.IO;
using Game.Core;
using Game.Story;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Game.Cutscenes
{
    /// <summary>
    /// Plays cutscenes by manifest id (master spec section 7, D-143). A video under StreamingAssets/Cutscenes/ plays
    /// when present; a missing, broken or stalled video falls back to timed caption cards (title, synopsis, dialogue)
    /// after logging once. Blocking scenes pause gameplay (timeScale 0) and can be skipped by holding Esc or Start;
    /// radio style scenes show as captions while play continues. Normal end, skip and fallback share one finish:
    /// the seen flag and the entry's commit flags are set, then its chained scene plays, then the caller's callback.
    /// </summary>
    public class CutscenePlayer : MonoBehaviour
    {
        const float k_SkipHoldSeconds = 1f;
        const float k_VideoStartTimeout = 6f;

        [SerializeField] CutsceneCatalog m_Catalog; // optional extra slots not in the manifest

        /// <summary>Debug and tests: always use the caption fallback, never a video.</summary>
        public static bool ForceFallback;

        /// <summary>Test hook: seconds per caption card (0 = reading time).</summary>
        public static float CardSecondsOverride;

        static readonly HashSet<string> s_LoggedFailures = new HashSet<string>();

        GameObject m_Root;
        Image m_Black;
        RawImage m_VideoImage;
        Text m_Title;
        Text m_Caption;
        Text m_Hint;
        VideoPlayer m_Video;
        RenderTexture m_Target;

        ManifestEntry m_Current;
        Action m_OnChainFinished;
        readonly List<string> m_Cards = new List<string>();
        int m_Card;
        float m_CardRemaining;
        float m_VideoWait;
        bool m_UsingVideo;
        float m_SkipHeld;
        float m_TimeScaleBefore = 1f;
        readonly Queue<(string id, Action done)> m_Queue = new Queue<(string, Action)>();

        public bool IsPlaying => m_Current != null;
        public bool IsBlocking => m_Current != null && m_Current.Blocking;
        public string CurrentId => m_Current?.Id;
        public string CurrentCaption => m_Caption != null ? m_Caption.text : null;
        public CutsceneCatalog Catalog => m_Catalog;

        public void Configure(CutsceneCatalog catalog) => m_Catalog = catalog;

        void Awake()
        {
            Services.Register(this);
            BuildOverlay();
            m_Root.SetActive(false);
        }

        void OnDestroy()
        {
            Services.Unregister(this);
            if (IsBlocking) Time.timeScale = m_TimeScaleBefore;
            if (m_Target != null) m_Target.Release();
            if (m_Root != null) Destroy(m_Root);
        }

        /// <summary>
        /// Plays a scene and the scenes chained after it. onFinished runs once when the chain ends or is skipped.
        /// Unknown ids finish at once. A request while another scene plays waits its turn.
        /// </summary>
        public void Play(string id, Action onFinished = null)
        {
            if (IsPlaying)
            {
                m_Queue.Enqueue((id, onFinished));
                return;
            }
            ManifestEntry entry = Resolve(id);
            if (entry == null)
            {
                Debug.LogWarning($"[CutscenePlayer] Unknown cutscene '{id}'. Skipping.");
                onFinished?.Invoke();
                return;
            }
            m_OnChainFinished = onFinished;
            Begin(entry);
        }

        /// <summary>Ends the current scene now (same result as watching it to the end).</summary>
        public void Skip()
        {
            if (IsPlaying) Finish();
        }

        ManifestEntry Resolve(string id)
        {
            ManifestEntry entry = CutsceneManifest.Find(id);
            if (entry != null) return entry;
            if (m_Catalog != null && m_Catalog.TryGet(id, out CutsceneEntry extra))
                return new ManifestEntry
                {
                    Id = extra.Id, Kind = CutsceneKind.Video, Title = extra.Title, Video = extra.ResolvedVideoFile,
                    Synopsis = string.IsNullOrEmpty(extra.PlaceholderCaption) ? extra.Title : extra.PlaceholderCaption,
                    Lines = new string[0], Commit = new string[0], CardSeconds = extra.PlaceholderSeconds,
                };
            return null;
        }

        void Begin(ManifestEntry entry)
        {
            m_Current = entry;
            m_SkipHeld = 0f;
            if (entry.Blocking)
            {
                m_TimeScaleBefore = Game.World.ArrivalHold.Active ? 1f : Time.timeScale; // the wait for the land ends by itself
                Time.timeScale = 0f;
            }
            m_Root.SetActive(true);
            m_Black.enabled = entry.Blocking;
            GameEvents.RaiseCutsceneStarted(entry.Id);

            string path = VideoPath(entry);
            if (!ForceFallback && entry.Blocking && path != null && File.Exists(path))
                StartVideo(path);
            else
                StartCards(entry);
        }

        /// <summary>Where the entry's video is expected, or null for real-time scenes.</summary>
        public static string VideoPath(ManifestEntry entry, string streamingAssetsPath = null) =>
            string.IsNullOrEmpty(entry.Video) ? null
                : Path.Combine(streamingAssetsPath ?? Application.streamingAssetsPath, CutsceneCatalog.k_Folder, entry.Video);

        void StartVideo(string path)
        {
            m_UsingVideo = true;
            m_VideoWait = 0f;
            m_Title.text = "";
            m_Caption.text = "";
            m_VideoImage.enabled = true;
            m_Video.url = path;
            m_Video.Play();
        }

        void StartCards(ManifestEntry entry)
        {
            m_UsingVideo = false;
            m_VideoImage.enabled = false;
            m_Cards.Clear();
            if (entry.Blocking) m_Cards.Add(entry.Synopsis);
            m_Cards.AddRange(entry.Lines);
            if (m_Cards.Count == 0) m_Cards.Add(entry.Synopsis);
            m_Card = -1;
            m_Title.text = entry.Blocking
                ? $"{entry.Title.ToUpperInvariant()}\n<size=18>{entry.Id}  placeholder until the cinematic arrives</size>"
                : "";
            NextCard();
        }

        void NextCard()
        {
            m_Card++;
            if (m_Card >= m_Cards.Count)
            {
                Finish();
                return;
            }
            string text = m_Cards[m_Card];
            m_Caption.text = text;
            m_CardRemaining = CardSecondsOverride > 0f ? CardSecondsOverride
                : m_Current.CardSeconds > 0f ? m_Current.CardSeconds : Mathf.Clamp(1.8f + text.Length / 22f, 2.5f, 9f);
        }

        void Update()
        {
            if (!IsPlaying) return;

            if (m_Current.Blocking)
            {
                bool skipHeld = (Keyboard.current != null && Keyboard.current.escapeKey.isPressed) ||
                                (Gamepad.current != null && Gamepad.current.startButton.isPressed);
                m_SkipHeld = skipHeld ? m_SkipHeld + Time.unscaledDeltaTime : 0f;
                m_Hint.text = m_SkipHeld > 0f ? $"Skipping {Mathf.Max(0f, k_SkipHoldSeconds - m_SkipHeld):0.0}" : "Hold Esc to skip";
                if (m_SkipHeld >= k_SkipHoldSeconds)
                {
                    Finish();
                    return;
                }
            }
            else m_Hint.text = "";

            if (m_UsingVideo)
            {
                if (!m_Video.isPlaying)
                {
                    m_VideoWait += Time.unscaledDeltaTime;
                    if (m_VideoWait > k_VideoStartTimeout) Fail($"video did not start within {k_VideoStartTimeout} s");
                }
                return;
            }

            m_CardRemaining -= Time.unscaledDeltaTime;
            if (m_CardRemaining <= 0f) NextCard();
        }

        void Fail(string reason)
        {
            if (m_Current == null) return;
            if (s_LoggedFailures.Add(m_Current.Id))
                Debug.LogWarning($"[CutscenePlayer] {m_Current.Id}: {reason}. Showing the caption fallback.");
            m_Video.Stop();
            StartCards(m_Current);
        }

        void OnVideoEnded(VideoPlayer source)
        {
            if (IsPlaying && m_UsingVideo) Finish();
        }

        void OnVideoError(VideoPlayer source, string message) => Fail("video error: " + message);

        /// <summary>The one finish path: commit state, then chain, then hand control back.</summary>
        void Finish()
        {
            ManifestEntry entry = m_Current;
            m_Current = null;
            m_Video.Stop();
            m_Root.SetActive(false);
            if (entry.Blocking) Time.timeScale = m_TimeScaleBefore;

            StoryState state = Services.Get<StoryState>();
            if (state != null)
            {
                state.Set(StoryState.SeenFlag(entry.Id));
                foreach (string flag in entry.Commit) state.Set(flag);
            }
            GameEvents.RaiseCutsceneFinished(entry.Id);

            ManifestEntry next = string.IsNullOrEmpty(entry.Then) ? null : CutsceneManifest.Find(entry.Then);
            if (next != null)
            {
                Begin(next);
                return;
            }
            Action callback = m_OnChainFinished;
            m_OnChainFinished = null;
            callback?.Invoke();
            if (!IsPlaying && m_Queue.Count > 0)
            {
                (string id, Action done) = m_Queue.Dequeue();
                Play(id, done);
            }
        }

        void BuildOverlay()
        {
            m_Root = UiFactory.CreateCanvas("CutsceneOverlay", 100);
            m_Black = UiFactory.CreateFullscreenImage(m_Root.transform, "Black", Color.black);

            var videoGo = new GameObject("Video", typeof(RectTransform), typeof(RawImage));
            videoGo.transform.SetParent(m_Root.transform, false);
            m_VideoImage = videoGo.GetComponent<RawImage>();
            UiFactory.Stretch(m_VideoImage.rectTransform);
            m_VideoImage.raycastTarget = false;

            m_Title = UiFactory.CreateText(m_Root.transform, "Title", 40, TextAnchor.UpperCenter);
            UiFactory.Stretch(m_Title.rectTransform);
            m_Title.rectTransform.offsetMax = new Vector2(0f, -140f);
            m_Title.supportRichText = true;

            m_Caption = UiFactory.CreateText(m_Root.transform, "Caption", 28, TextAnchor.LowerCenter);
            UiFactory.Stretch(m_Caption.rectTransform);
            m_Caption.rectTransform.offsetMin = new Vector2(260f, 150f);
            m_Caption.rectTransform.offsetMax = new Vector2(-260f, 0f);

            m_Hint = UiFactory.CreateText(m_Root.transform, "SkipHint", 18, TextAnchor.LowerRight);
            UiFactory.Stretch(m_Hint.rectTransform);
            m_Hint.rectTransform.offsetMin = new Vector2(0f, 24f);
            m_Hint.rectTransform.offsetMax = new Vector2(-32f, 0f);
            m_Hint.color = new Color(1f, 1f, 1f, 0.6f);

            m_Target = new RenderTexture(1920, 1080, 0);
            m_VideoImage.texture = m_Target;
            m_Video = m_Root.AddComponent<VideoPlayer>();
            m_Video.playOnAwake = false;
            m_Video.source = VideoSource.Url;
            m_Video.renderMode = VideoRenderMode.RenderTexture;
            m_Video.targetTexture = m_Target;
            m_Video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            m_Video.audioOutputMode = VideoAudioOutputMode.Direct;
            m_Video.loopPointReached += OnVideoEnded;
            m_Video.errorReceived += OnVideoError;
        }
    }
}
