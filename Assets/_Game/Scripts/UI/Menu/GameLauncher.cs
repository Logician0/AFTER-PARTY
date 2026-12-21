using System.Collections;
using Game.Core;
using Game.Explore;
using Game.Player;
using Game.Save;
using Game.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Goes from the menu into the game and back. Also puts the menu into its scene, gives every player the pause screen, and in Test and
    /// Explore the tools for it, so that no scene has to be rebuilt for them.
    /// </summary>
    public sealed class GameLauncher : MonoBehaviour
    {
        static GameLauncher s_Instance;

        /// <summary>Whether the world is loading now.</summary>
        public static bool Busy { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Equip;
            SceneManager.sceneLoaded += Equip;
        }

        static void Equip(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            if (scene.name == GameSession.k_MenuScene)
            {
                new GameObject("Main Menu Screen").AddComponent<MainMenuScreen>();
                return;
            }
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player == null) return;
            player.gameObject.AddComponent<PauseScreen>();
            if (GameSession.Exploring) player.gameObject.AddComponent<ExploreMode>();
        }

        /// <summary>Starts the story (from a save, or from the beginning) or Test and Explore.</summary>
        public static void Launch(GameMode mode, SaveData save = null)
        {
            if (Busy) return;
            Busy = true;
            if (s_Instance == null)
            {
                s_Instance = new GameObject("Game Launcher").AddComponent<GameLauncher>();
                DontDestroyOnLoad(s_Instance.gameObject);
            }
            s_Instance.StartCoroutine(s_Instance.Load(mode, save));
        }

        IEnumerator Load(GameMode mode, SaveData save)
        {
            GameSession.Mode = mode;
            string scene = save != null && Application.CanStreamedLevelBeLoaded(save.Scene) ? save.Scene : GameSession.WorldScene;
            SaveManager.Pending = save;
            LoadingCover.Show("Loading the island");
            yield return null; // the cover is drawn before the long wait
            yield return null;
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            yield return null;
            while (ArrivalHold.Active) yield return null;
            LoadingCover.Hide();
            Busy = false;
        }

        /// <summary>Leaves the game for the main menu.</summary>
        public static void BackToMenu()
        {
            SaveManager.Pending = null;
            GameSession.Mode = GameMode.Story;
            Time.timeScale = 1f;
            LoadingCover.Show("");
            SceneManager.LoadScene(GameSession.k_BootScene, LoadSceneMode.Single);
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
