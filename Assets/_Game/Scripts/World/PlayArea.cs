using UnityEngine;

namespace Game.World
{
    /// <summary>Why a position is not allowed right now (master spec section 5 gates and soft boundary).</summary>
    public enum PlayAreaBlock { None, Estate, NorthernCheckpoint, Ocean }

    /// <summary>
    /// The play area rules, pure and tested: before the estate exit (islandUnlocked) the player stays inside
    /// the estate; the northern zone stays closed until the checkpoint opens; the open ocean past the quarantine
    /// line is never allowed. Rects are world x and z.
    /// </summary>
    public class PlayAreaRules
    {
        public Rect Estate;
        public Rect NorthernZone;
        public Rect Ocean;          // inner rect: outside it is past the quarantine line
        public bool HasEstate;
        public bool HasNorthernZone;

        public PlayAreaBlock Check(Vector3 position, bool islandUnlocked, bool checkpointOpen)
        {
            var p = new Vector2(position.x, position.z);
            if (HasEstate && !islandUnlocked && !Estate.Contains(p)) return PlayAreaBlock.Estate;
            if (HasNorthernZone && !checkpointOpen && NorthernZone.Contains(p)) return PlayAreaBlock.NorthernCheckpoint;
            if (!Ocean.Contains(p)) return PlayAreaBlock.Ocean;
            return PlayAreaBlock.None;
        }

        /// <summary>What the player is told (radio style, no instant death).</summary>
        public static string Message(PlayAreaBlock block) => block switch
        {
            PlayAreaBlock.Estate => "Not this way. Get out of the estate through the garage gate.",
            PlayAreaBlock.NorthernCheckpoint => "Northern checkpoint. Quarantine lockdown. No access yet.",
            PlayAreaBlock.Ocean => "Radio: quarantine boats ahead. Turn back to the island.",
            _ => "",
        };
    }
}
