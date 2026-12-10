using System;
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
    /// Plays cutscenes by id (Bible 21.5): the Owner's MP4 from StreamingAssets when present, otherwise a
    /// placeholder card so the story still flows. Pauses gameplay (timeScale 0), hold Esc or gamepad Start
    /// to skip, marks the cutscene as seen.
    /// </summary>
    public class CutscenePlayer : MonoBehaviour
    {
        const float k_SkipHoldSeconds = 1f;

        [SerializeField] CutsceneCatalog m_Catalog;

        GameObject m_Root;
        RawImage m_VideoImage;
        Text m_Title;
        Text m_Hint;
        VideoPlayer m_Video;
        RenderTexture m_Target;

        CutsceneEntry m_Current;
        Action m_OnFinished;
        float m_PlaceholderRemaining;
        float m_SkipHeld;
        float m_TimeScaleBefore = 1f;

        public bool IsPlaying => m_Current != null;
        public string CurrentId => m_Current?.Id;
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
            if (IsPlaying) Time.timeScale = m_TimeScaleBefore;
            if (m_Target != null) m_Target.Release();
            if (m_Root != null) Destroy(m_Root);
        }

        /// <summary>Plays a cutscene. onFinished runs once when it ends or is skipped. Unknown ids finish at once.</summary>
        public void Play(string id, Action onFinished = null)
        {
            if (IsPlaying)
            {
                Debug.LogWarning($"[CutscenePlayer] {id} requested while {m_Current.Id} plays; queued after it.");
                Action previous = m_OnFinished;
                m_OnFinished = () => { previous?.Invoke(); Play(id, onFinished); };
                return;
            }

            if (m_Catalog == null || !m_Catalog.TryGet(id, out CutsceneEntry entry))
            {
                Debug.LogWarning($"[CutscenePlayer] Unknown cutscene '{id}'. Skipping.");
                onFinished?.Invoke();
                return;
            }

            m_Current = entry;
            m_OnFinished = onFinished;
            m_SkipHeld = 0f;
            m_TimeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            m_Root.SetActive(true);
            GameEvents.RaiseCutsceneStarted(entry.Id);

            if (CutsceneCatalog.HasVideo(entry))
                StartVideo(entry);
            else
                StartPlaceholder(entry);
        }

        /// <summary>Ends the current cutscene now.</summary>
        public void Skip()
        {
            if (IsPlaying) Finish();
        }

        void StartVideo(CutsceneEntry entry)
        {
            m_Title.text = "";
            m_VideoImage.enabled = true;
            m_Video.url = CutsceneCatalog.VideoPath(entry);
            m_Video.Play();
        }

        void StartPlaceholder(CutsceneEntry entry)
        {
            m_VideoImage.enabled = false;
            m_PlaceholderRemaining = entry.PlaceholderSeconds;
            string caption = string.IsNullOrEmpty(entry.PlaceholderCaption) ? "" : "\n\n" + entry.PlaceholderCaption;
            m_Title.text = $"CUTSCENE PLACEHOLDER: {entry.Id}\n{entry.Title}{caption}";
        }

        void Update()
        {
            if (!IsPlaying) return;

            bool skipHeld = (Keyboard.current != null && Keyboard.current.escapeKey.isPressed) ||
                            (Gamepad.current != null && Gamepad.current.startButton.isPressed);
            m_SkipHeld = skipHeld ? m_SkipHeld + Time.unscaledDeltaTime : 0f;
            m_Hint.text = m_SkipHeld > 0f ? $"Skipping {Mathf.CeilToInt((k_SkipHoldSeconds - m_SkipHeld) * 10f) / 10f:0.0}" : "Hold Esc to skip";
            if (m_SkipHeld >= k_SkipHoldSeconds)
            {
                Finish();
                return;
            }

            if (!m_VideoImage.enabled)
            {
                m_PlaceholderRemaining -= Time.unscaledDeltaTime;
                if (m_PlaceholderRemaining <= 0f) Finish();
            }
        }

        void OnVideoEnded(VideoPlayer source)
        {
            if (IsPlaying) Finish();
        }

        void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogError($"[CutscenePlayer] Video error for {m_Current?.Id}: {message}. Falling back to placeholder.");
            if (m_Current != null) StartPlaceholder(m_Current);
        }

        void Finish()
        {
            string id = m_Current.Id;
            Action callback = m_OnFinished;
            m_Current = null;
            m_OnFinished = null;
            m_Video.Stop();
            m_Root.SetActive(false);
            Time.timeScale = m_TimeScaleBefore;

            Services.Get<StoryState>()?.Set(StoryState.SeenFlag(id));
            GameEvents.RaiseCutsceneFinished(id);
            callback?.Invoke();
        }

        void BuildOverlay()
        {
            m_Root = UiFactory.CreateCanvas("CutsceneOverlay", 100);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Black", Color.black);

            var videoGo = new GameObject("Video", typeof(RectTransform), typeof(RawImage));
            videoGo.transform.SetParent(m_Root.transform, false);
            m_VideoImage = videoGo.GetComponent<RawImage>();
            UiFactory.Stretch(m_VideoImage.rectTransform);
            m_VideoImage.raycastTarget = false;

            m_Title = UiFactory.CreateText(m_Root.transform, "Title", 34, TextAnchor.MiddleCenter);
            UiFactory.Stretch(m_Title.rectTransform);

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
