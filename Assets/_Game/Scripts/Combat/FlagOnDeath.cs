using Game.Core;
using Game.Story;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Sets a story flag when this Health dies (e.g. the first infected is dealt with).</summary>
    [RequireComponent(typeof(Health))]
    public class FlagOnDeath : MonoBehaviour
    {
        [SerializeField] string m_Flag = "";

        public void Configure(string flag) => m_Flag = flag;

        void OnEnable() => GetComponent<Health>().Died += OnDied;
        void OnDisable() => GetComponent<Health>().Died -= OnDied;

        void OnDied(DamageInfo damage) => Services.Get<StoryState>()?.Set(m_Flag);
    }
}
