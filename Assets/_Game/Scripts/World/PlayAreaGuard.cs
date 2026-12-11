using Game.Core;
using Game.Story;
using Game.Vehicles;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Applies PlayAreaRules to the player (or the vehicle being driven): a blocked position sends it back to the
    /// last allowed spot and shows a notice. Positions in the rules are scene world positions.
    /// </summary>
    public class PlayAreaGuard : MonoBehaviour
    {
        [SerializeField] Transform m_Player;
        [SerializeField] Rect m_Estate;
        [SerializeField] bool m_HasEstate;
        [SerializeField] Rect m_NorthernZone;
        [SerializeField] bool m_HasNorthernZone;
        [SerializeField] Rect m_Ocean = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);

        PlayAreaRules m_Rules;
        Vector3 m_LastGood;
        Quaternion m_LastGoodRotation;
        bool m_HasLastGood;

        public PlayAreaBlock LastBlock { get; private set; }

        public void Configure(Transform player, Rect ocean, Rect? estate, Rect? northernZone)
        {
            m_Player = player;
            m_Ocean = ocean;
            m_HasEstate = estate.HasValue;
            m_Estate = estate ?? default;
            m_HasNorthernZone = northernZone.HasValue;
            m_NorthernZone = northernZone ?? default;
            m_Rules = null;
        }

        PlayAreaRules Rules => m_Rules ??= new PlayAreaRules
        {
            Estate = m_Estate, HasEstate = m_HasEstate, NorthernZone = m_NorthernZone, HasNorthernZone = m_HasNorthernZone, Ocean = m_Ocean,
        };

        void FixedUpdate() => Enforce();

        /// <summary>Checks once and pushes back if needed. Public for tests.</summary>
        public void Enforce()
        {
            if (m_Player == null) return;
            DrivableVehicle vehicle = DrivableVehicle.Driven;
            Transform subject = vehicle != null ? vehicle.transform : m_Player;
            StoryState state = Services.Get<StoryState>();
            PlayAreaBlock block = Rules.Check(subject.position, state != null && state.Has(StoryFlags.IslandUnlocked),
                state != null && state.Has(StoryFlags.CheckpointReady));
            LastBlock = block;
            if (block == PlayAreaBlock.None)
            {
                m_LastGood = subject.position;
                m_LastGoodRotation = subject.rotation;
                m_HasLastGood = true;
                return;
            }
            if (!m_HasLastGood) return;
            GameEvents.RaiseNotice(PlayAreaRules.Message(block));
            if (vehicle != null)
            {
                var body = vehicle.GetComponent<Rigidbody>();
                body.linearVelocity = Vector3.zero;
                vehicle.StopNow();
                body.position = m_LastGood;
                vehicle.transform.SetPositionAndRotation(m_LastGood, m_LastGoodRotation * Quaternion.Euler(0f, 180f, 0f));
                m_LastGoodRotation = vehicle.transform.rotation;
            }
            else
            {
                var cc = m_Player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                m_Player.position = m_LastGood;
                if (cc != null) cc.enabled = true;
            }
        }
    }
}
