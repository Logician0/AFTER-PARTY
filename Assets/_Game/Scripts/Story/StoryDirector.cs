using System.Collections.Generic;
using Game.Core;
using Game.Cutscenes;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// Owns the StoryState for the session and plays the opening cutscene chain when a new game starts.
    /// Story content is placeholder until the Owner's design document is converted (Bible Appendix C).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class StoryDirector : MonoBehaviour
    {
        [Tooltip("Cutscene ids played in order on a new game, before control is given to the player.")]
        [SerializeField] List<string> m_OpeningSequence = new List<string>();
        [Tooltip("Flag set once the opening sequence has finished.")]
        [SerializeField] string m_OpeningDoneFlag = "opening_done";

        readonly StoryState m_State = new StoryState();

        public StoryState State => m_State;

        public void Configure(IEnumerable<string> openingSequence, string openingDoneFlag)
        {
            m_OpeningSequence = new List<string>(openingSequence);
            m_OpeningDoneFlag = openingDoneFlag;
        }

        void Awake() => Services.Register(m_State);

        void OnDestroy() => Services.Unregister(m_State);

        void Start()
        {
            if (!m_State.Has(m_OpeningDoneFlag))
                PlayOpening(0);
        }

        void PlayOpening(int index)
        {
            if (index >= m_OpeningSequence.Count || !Services.TryGet(out CutscenePlayer player))
            {
                m_State.Set(m_OpeningDoneFlag);
                return;
            }
            player.Play(m_OpeningSequence[index], () => PlayOpening(index + 1));
        }
    }
}
