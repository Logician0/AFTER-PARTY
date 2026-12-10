using System.Collections.Generic;
using Game.Core;
using Game.Interaction;
using Game.Player;
using Game.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Cctv
{
    /// <summary>
    /// Security room console (Milestone 4). Interact to sit at it: flip through live camera feeds, scroll each
    /// camera's recordings and mark the clips that show what happened. When every clue is marked the console
    /// closes, plays the completion cutscene and sets the completion flags.
    /// </summary>
    public class CctvConsole : MonoBehaviour, IInteractable
    {
        [SerializeField] CctvArchive m_Archive;
        [SerializeField] SecurityCamera[] m_Cameras = new SecurityCamera[0];
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string m_CompleteCutsceneId = "";
        [SerializeField] string[] m_CompleteFlags = new string[0];

        FirstPersonController m_Player;
        CctvScreen m_Screen;
        CctvInvestigation m_Investigation;
        List<CctvRecording> m_CameraRecordings = new List<CctvRecording>();
        int m_CameraIndex;
        int m_RecordingIndex = -1; // -1 is the live feed
        int m_OpenedFrame;

        public bool IsOpen => m_Screen != null;
        public bool IsComplete { get; private set; }
        public CctvInvestigation Investigation => m_Investigation;
        public SecurityCamera CurrentCamera => m_Cameras.Length > 0 ? m_Cameras[m_CameraIndex] : null;
        public CctvRecording CurrentRecording => m_RecordingIndex >= 0 ? m_CameraRecordings[m_RecordingIndex] : null;
        public CctvScreen Screen => m_Screen;

        public string Prompt => "Use security console";
        public float HoldSeconds => 0f;

        public void Configure(CctvArchive archive, SecurityCamera[] cameras, string[] requiredFlags, string completeCutsceneId, string[] completeFlags)
        {
            m_Archive = archive;
            m_Cameras = cameras ?? new SecurityCamera[0];
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_CompleteCutsceneId = completeCutsceneId ?? "";
            m_CompleteFlags = completeFlags ?? new string[0];
        }

        public bool CanInteract(GameObject interactor) =>
            !IsOpen && m_Archive != null && m_Cameras.Length > 0 &&
            StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null);

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            m_Player = interactor != null ? interactor.GetComponent<FirstPersonController>() : null;
            if (m_Player != null) m_Player.InputLocked = true;
            m_Investigation = new CctvInvestigation(m_Archive.Recordings, Services.Get<StoryState>());
            m_Screen = CctvScreen.Create();
            m_OpenedFrame = Time.frameCount;
            SelectCamera(0);
        }

        /// <summary>Moves between cameras (wraps). Always starts on the live feed.</summary>
        public void StepCamera(int direction)
        {
            if (!IsOpen) return;
            SelectCamera((m_CameraIndex + direction + m_Cameras.Length) % m_Cameras.Length);
        }

        /// <summary>Moves through this camera's recordings; before the first one is the live feed.</summary>
        public void StepRecording(int direction)
        {
            if (!IsOpen) return;
            m_RecordingIndex = Mathf.Clamp(m_RecordingIndex + direction, -1, m_CameraRecordings.Count - 1);
            Refresh();
        }

        /// <summary>Marks the current recording as evidence.</summary>
        public void MarkEvidence()
        {
            if (!IsOpen) return;
            CctvRecording recording = CurrentRecording;
            if (recording == null) m_Screen.Flash("Pick a recording first");
            else if (m_Investigation.IsFound(recording)) m_Screen.Flash("Already marked");
            else if (m_Investigation.Mark(recording)) m_Screen.Flash("Evidence: " + recording.ClueText);
            else m_Screen.Flash("Nothing useful here");
            Refresh();

            if (m_Investigation.IsComplete && !IsComplete)
            {
                IsComplete = true;
                Close();
                StoryActions.PlayThenSetFlags(m_CompleteCutsceneId, m_CompleteFlags);
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (CurrentCamera != null) CurrentCamera.SetLive(false);
            Destroy(m_Screen.gameObject);
            m_Screen = null;
            if (m_Player != null) m_Player.InputLocked = false;
        }

        void SelectCamera(int index)
        {
            if (CurrentCamera != null) CurrentCamera.SetLive(false);
            m_CameraIndex = index;
            m_CameraRecordings = m_Archive.ForCamera(CurrentCamera.Id);
            m_RecordingIndex = -1;
            Refresh();
        }

        void Refresh()
        {
            SecurityCamera camera = CurrentCamera;
            string name = $"{camera.Id}  {camera.Label}".ToUpperInvariant();
            CctvRecording recording = CurrentRecording;
            if (recording == null)
            {
                m_Screen.ShowLive($"{name}      LIVE      {m_CameraRecordings.Count} recordings", camera.SetLive(true));
            }
            else
            {
                camera.SetLive(false);
                m_Screen.ShowRecording($"{name}      REC {recording.Timestamp}      {m_RecordingIndex + 1} / {m_CameraRecordings.Count}",
                    recording, m_Investigation.IsFound(recording));
            }
            m_Screen.SetCounter(m_Investigation.Found, m_Investigation.Required);
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == m_OpenedFrame) return;
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pressed(Key key, System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> button) =>
                keyboard != null && keyboard[key].wasPressedThisFrame || pad != null && button(pad).wasPressedThisFrame;

            if (Pressed(Key.Escape, p => p.buttonEast)) Close();
            else if (Pressed(Key.RightArrow, p => p.rightShoulder) || keyboard != null && keyboard.dKey.wasPressedThisFrame) StepCamera(1);
            else if (Pressed(Key.LeftArrow, p => p.leftShoulder) || keyboard != null && keyboard.aKey.wasPressedThisFrame) StepCamera(-1);
            else if (Pressed(Key.DownArrow, p => p.dpad.down) || keyboard != null && keyboard.sKey.wasPressedThisFrame) StepRecording(1);
            else if (Pressed(Key.UpArrow, p => p.dpad.up) || keyboard != null && keyboard.wKey.wasPressedThisFrame) StepRecording(-1);
            else if (Pressed(Key.Space, p => p.buttonSouth)) MarkEvidence();
        }

        void OnDisable() => Close();
    }
}
