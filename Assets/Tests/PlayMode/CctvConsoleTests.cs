using System.Collections;
using Game.Cctv;
using Game.Core;
using Game.Player;
using Game.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class CctvConsoleTests
    {
        GameObject m_Player;
        GameObject m_Console;
        GameObject m_CameraGo;
        CctvArchive m_Archive;
        StoryState m_State;
        CctvConsole m_Cctv;
        SecurityCamera m_Camera;

        [SetUp]
        public void SetUp()
        {
            m_State = new StoryState();
            Services.Register(m_State);

            m_Archive = ScriptableObject.CreateInstance<CctvArchive>();
            m_Archive.SetRecordings(new[]
            {
                new CctvRecording { Id = "r1", CameraId = "CAM 1", Timestamp = "23:00", Caption = "nothing" },
                new CctvRecording { Id = "r2", CameraId = "CAM 1", Timestamp = "23:10", Caption = "clue", ClueId = "c1", ClueText = "a clue" },
            });

            m_CameraGo = new GameObject("Cam");
            var lens = m_CameraGo.AddComponent<Camera>();
            m_Camera = m_CameraGo.AddComponent<SecurityCamera>();
            m_Camera.Configure("CAM 1", "Test room", lens);

            m_Player = new GameObject("Player");
            m_Player.SetActive(false);
            m_Player.AddComponent<CharacterController>();
            m_Player.AddComponent<FirstPersonController>().Configure(null, readDeviceInput: false);
            m_Player.SetActive(true);

            m_Console = new GameObject("Console");
            m_Cctv = m_Console.AddComponent<CctvConsole>();
            m_Cctv.Configure(m_Archive, new[] { m_Camera }, new[] { "ready" }, null, new[] { "done" });
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Console);
            Object.Destroy(m_Player);
            Object.Destroy(m_CameraGo);
            Object.Destroy(m_Archive);
            Services.Clear();
            GameEvents.Reset();
        }

        [UnityTest]
        public IEnumerator InvestigationFlow()
        {
            yield return null;
            var controller = m_Player.GetComponent<FirstPersonController>();
            Assert.IsFalse(m_Cctv.CanInteract(m_Player), "needs the ready flag");
            m_State.Set("ready");
            m_Cctv.Interact(m_Player);
            Assert.IsTrue(m_Cctv.IsOpen);
            Assert.IsTrue(controller.InputLocked);
            Assert.IsNull(m_Cctv.CurrentRecording, "opens on the live feed");
            StringAssert.Contains("LIVE", m_Cctv.Screen.HeaderText);
            Assert.IsTrue(m_CameraGo.GetComponent<Camera>().enabled, "live camera renders");

            m_Cctv.MarkEvidence();
            Assert.AreEqual("Pick a recording first", m_Cctv.Screen.MessageText);

            m_Cctv.StepRecording(1);
            Assert.AreEqual("r1", m_Cctv.CurrentRecording.Id);
            Assert.IsFalse(m_CameraGo.GetComponent<Camera>().enabled, "live feed stops during playback");
            Assert.AreEqual("nothing", m_Cctv.Screen.CaptionText);
            m_Cctv.MarkEvidence();
            Assert.AreEqual("Nothing useful here", m_Cctv.Screen.MessageText);

            m_Cctv.StepRecording(5);
            Assert.AreEqual("r2", m_Cctv.CurrentRecording.Id, "clamped to the last recording");
            m_Cctv.MarkEvidence();
            Assert.IsTrue(m_Cctv.IsComplete);
            Assert.IsFalse(m_Cctv.IsOpen);
            Assert.IsFalse(controller.InputLocked);
            Assert.IsTrue(m_State.Has("done"));
            Assert.IsTrue(m_State.Has(CctvInvestigation.ClueFlag("c1")));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CloseRestoresControl()
        {
            yield return null;
            m_State.Set("ready");
            m_Cctv.Interact(m_Player);
            m_Cctv.Close();
            Assert.IsFalse(m_Cctv.IsOpen);
            Assert.IsFalse(m_Player.GetComponent<FirstPersonController>().InputLocked);
            Assert.IsFalse(m_CameraGo.GetComponent<Camera>().enabled);
            Assert.IsTrue(m_Cctv.CanInteract(m_Player), "can sit down again");
        }
    }
}
