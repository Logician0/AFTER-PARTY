using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// Lives in the Boot scene and loads the first playable scene. Until the main menu exists (Phase 15) it
    /// goes straight to the mansion slice.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] string m_FirstScene = "MansionSlice";

        public void Configure(string firstScene) => m_FirstScene = firstScene;

        void Start()
        {
            Services.Clear();
            GameEvents.Reset();
            SceneManager.LoadScene(m_FirstScene, LoadSceneMode.Single);
        }
    }
}
