using System;
using Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// Lives in the Boot scene: clears what the last session left and opens the main menu. The command line can go past the
    /// menu: <c>-explore</c> to Test and Explore, <c>-skipMenu</c> (and <c>-perfTour</c>) to the story.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("The playable scene the menu starts.")]
        [SerializeField] string m_FirstScene = "MansionSlice";

        static bool s_Started;

        public void Configure(string firstScene) => m_FirstScene = firstScene;

        void Start()
        {
            Services.Clear();
            GameEvents.Reset();
            GameSession.WorldScene = m_FirstScene;
            bool first = !s_Started; // coming back from the game always shows the menu
            s_Started = true;
            string[] args = Environment.GetCommandLineArgs();
            bool Has(string name) => first && Array.IndexOf(args, name) >= 0;
            if (Has("-explore")) GameLauncher.Launch(GameMode.Explore);
            else if (Has("-skipMenu") || Has("-perfTour")) GameLauncher.Launch(GameMode.Story);
            else SceneManager.LoadScene(GameSession.k_MenuScene, LoadSceneMode.Single);
        }
    }
}
