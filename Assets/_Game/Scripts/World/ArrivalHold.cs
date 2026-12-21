using System;
using System.Collections;
using Game.Core;
using Game.Cutscenes;
using Game.Player;
using Game.UI;
using Game.Vehicles;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Stops the clock while the ground round a player who was put somewhere else (a loaded game, a teleport) is still on
    /// its way, so that nobody falls through land that is not there yet.
    /// </summary>
    public sealed class ArrivalHold : MonoBehaviour
    {
        const float k_Near = 40f;     // land this close has to be there
        const float k_Longest = 60f;  // seconds; after that the game goes on whatever happens

        static ArrivalHold s_Current;
        bool m_Done;

        /// <summary>Whether somebody is waiting for the ground now.</summary>
        public static bool Active => s_Current != null;

        /// <summary>Holds the game until the land at the player's place is loaded, then calls arrived. Without a streamed world that is at once.</summary>
        public static void Begin(FirstPersonController player, Action arrived = null)
        {
            var streamer = FindAnyObjectByType<WorldStreamer>();
            if (streamer == null || player == null || Active)
            {
                arrived?.Invoke();
                return;
            }
            s_Current = new GameObject("Arrival Hold").AddComponent<ArrivalHold>();
            s_Current.StartCoroutine(s_Current.Wait(streamer, player, arrived));
        }

        IEnumerator Wait(WorldStreamer streamer, FirstPersonController player, Action arrived)
        {
            player.InputLocked = true;
            Time.timeScale = 0f;
            if (!LoadingCover.IsShown) LoadingCover.Show("Loading");
            float end = Time.realtimeSinceStartup + k_Longest;
            while (Time.realtimeSinceStartup < end && !Ready(streamer, player.transform.position)) yield return null;
            yield return null; // the rooms round the camera come one frame after the land
            Physics.SyncTransforms();
            arrived?.Invoke();
            yield return null;
            // A scene may have begun or ended meanwhile, so what comes next is read from the game, not from before the wait.
            bool scene = Services.TryGet(out CutscenePlayer cutscenes) && cutscenes.IsBlocking;
            Time.timeScale = scene ? 0f : 1f;
            player.InputLocked = scene || DrivableVehicle.Driven != null;
            m_Done = true;
            LoadingCover.Hide();
            Destroy(gameObject);
        }

        static bool Ready(WorldStreamer streamer, Vector3 position)
        {
            foreach (Vector2Int tile in streamer.Wanted(position))
                if (WorldGrid.DistanceToTile(position, tile) < k_Near && !streamer.IsLoaded(tile)) return false;
            return true;
        }

        void OnDestroy()
        {
            if (s_Current != this) return;
            s_Current = null;
            if (m_Done) return;
            Time.timeScale = 1f; // the scene was left in the middle of the wait
            LoadingCover.Hide();
        }
    }
}
