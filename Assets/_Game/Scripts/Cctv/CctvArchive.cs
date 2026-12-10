using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Game.Cctv
{
    /// <summary>One recorded clip on a security camera. Video slot: StreamingAssets/Cctv/{Id}.mp4.</summary>
    [Serializable]
    public class CctvRecording
    {
        public string Id = "";
        public string CameraId = "";
        [Tooltip("In game clock shown on the footage, e.g. 23:12.")]
        public string Timestamp = "";
        [Tooltip("Shown when no video file exists. Mark placeholder text clearly.")]
        [TextArea] public string Caption = "";
        [Tooltip("Empty when the clip holds no evidence.")]
        public string ClueId = "";
        [Tooltip("Shown in the evidence list once marked.")]
        public string ClueText = "";

        public bool HasClue => !string.IsNullOrEmpty(ClueId);
    }

    /// <summary>
    /// All recorded CCTV footage for one location (Milestone 4). Data only: the security console reads it,
    /// the Owner swaps placeholder captions for real clips by dropping videos into StreamingAssets/Cctv.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Story/CCTV Archive", fileName = "SO_CctvArchive")]
    public class CctvArchive : ScriptableObject
    {
        public const string k_Folder = "Cctv";

        [SerializeField] List<CctvRecording> m_Recordings = new List<CctvRecording>();

        public IReadOnlyList<CctvRecording> Recordings => m_Recordings;

        public void SetRecordings(IEnumerable<CctvRecording> recordings) => m_Recordings = recordings.ToList();

        /// <summary>Recordings for one camera, in timestamp order.</summary>
        public List<CctvRecording> ForCamera(string cameraId) =>
            m_Recordings.Where(r => r.CameraId == cameraId).OrderBy(r => r.Timestamp, StringComparer.Ordinal).ToList();

        public static string VideoPath(CctvRecording recording, string streamingAssetsPath = null) =>
            Path.Combine(streamingAssetsPath ?? Application.streamingAssetsPath, k_Folder, recording.Id + ".mp4");

        public static bool HasVideo(CctvRecording recording, string streamingAssetsPath = null) =>
            File.Exists(VideoPath(recording, streamingAssetsPath));
    }
}
