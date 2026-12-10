using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Cutscenes
{
    /// <summary>One cutscene slot: an id the story refers to, and the Owner video that fills it.</summary>
    [Serializable]
    public class CutsceneEntry
    {
        public string Id = "CS_00_000_slug";
        public string Title = "Untitled";
        [Tooltip("File name inside Assets/StreamingAssets/Cutscenes/. Defaults to <Id>.mp4 when empty.")]
        public string VideoFile = "";
        [Tooltip("Optional .srt subtitles next to the video. Defaults to <Id>.srt when empty.")]
        public string SubtitleFile = "";
        [Min(0.1f)] public float PlaceholderSeconds = 4f;
        [TextArea] public string PlaceholderCaption = "";

        public string ResolvedVideoFile => string.IsNullOrEmpty(VideoFile) ? Id + ".mp4" : VideoFile;
        public string ResolvedSubtitleFile => string.IsNullOrEmpty(SubtitleFile) ? Id + ".srt" : SubtitleFile;
    }

    /// <summary>All cutscene slots in the game. Adding a cutscene is a data change only (Bible 21.5).</summary>
    [CreateAssetMenu(menuName = "Game/Cutscene Catalog", fileName = "SO_CutsceneCatalog")]
    public class CutsceneCatalog : ScriptableObject
    {
        public const string k_Folder = "Cutscenes";

        [SerializeField] List<CutsceneEntry> m_Entries = new List<CutsceneEntry>();

        public IReadOnlyList<CutsceneEntry> Entries => m_Entries;

        public void SetEntries(IEnumerable<CutsceneEntry> entries) => m_Entries = new List<CutsceneEntry>(entries);

        public bool TryGet(string id, out CutsceneEntry entry)
        {
            entry = m_Entries.Find(e => e.Id == id);
            return entry != null;
        }

        /// <summary>Absolute path where this entry's video is expected.</summary>
        public static string VideoPath(CutsceneEntry entry, string streamingAssetsPath = null) =>
            Path.Combine(streamingAssetsPath ?? Application.streamingAssetsPath, k_Folder, entry.ResolvedVideoFile);

        /// <summary>True when the Owner's video for this slot is present.</summary>
        public static bool HasVideo(CutsceneEntry entry, string streamingAssetsPath = null) =>
            File.Exists(VideoPath(entry, streamingAssetsPath));
    }
}
