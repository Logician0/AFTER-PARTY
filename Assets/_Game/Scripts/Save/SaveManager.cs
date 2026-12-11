using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Inventory;
using Game.Player;
using Game.Story;
using Game.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Save
{
    /// <summary>
    /// Saves and loads the session: F5 quick save, F9 quick load, and an automatic checkpoint save whenever a
    /// checkpoint flag is set (master spec: bedroom, security room, after the title, armed, SUV inspected,
    /// repaired, estate exit). Loading reloads the scene and applies the save before the story starts.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class SaveManager : MonoBehaviour
    {
        /// <summary>Save waiting to be applied by the next scene's SaveManager.</summary>
        public static SaveData Pending;

        /// <summary>When false (tests) nothing is written to disk.</summary>
        public static bool WriteToDisk = true;

        [SerializeField] FirstPersonController m_Player;
        [SerializeField] List<WeaponDefinition> m_Weapons = new List<WeaponDefinition>();
        [SerializeField] List<string> m_CheckpointFlags = new List<string>();

        /// <summary>The last save made this session (also kept in memory for tests).</summary>
        public SaveData LastSave { get; private set; }

        public void Configure(FirstPersonController player, IEnumerable<WeaponDefinition> weapons, IEnumerable<string> checkpointFlags)
        {
            m_Player = player;
            m_Weapons = new List<WeaponDefinition>(weapons);
            m_CheckpointFlags = new List<string>(checkpointFlags);
        }

        void Awake()
        {
            Services.Register(this);
            if (Pending == null) return;
            // StoryDirector (order -100) created the state; flags go in before any Start runs.
            Pending.ApplyTo(Services.Get<StoryState>(), Items());
        }

        void Start()
        {
            if (Pending == null) return;
            SaveData data = Pending;
            Pending = null;
            RestorePlayer(data);
        }

        void OnDestroy() => Services.Unregister(this);
        void OnEnable() => GameEvents.StoryFlagSet += OnFlagSet;
        void OnDisable() => GameEvents.StoryFlagSet -= OnFlagSet;

        void OnFlagSet(string flag)
        {
            if (m_CheckpointFlags.Contains(flag)) Save();
        }

        void Update()
        {
            if (Keyboard.current == null) return;
            if (Keyboard.current.f5Key.wasPressedThisFrame) Save();
            if (Keyboard.current.f9Key.wasPressedThisFrame) Load();
        }

        ItemBag Items() => m_Player != null && m_Player.TryGetComponent(out PlayerItems items) ? items.Bag : null;

        /// <summary>Captures the current state and writes it.</summary>
        public SaveData Save()
        {
            SaveData data = SaveData.Capture(Services.Get<StoryState>(), Items());
            data.Scene = gameObject.scene.name;
            if (m_Player != null)
            {
                data.Position = m_Player.transform.position;
                data.Yaw = m_Player.transform.eulerAngles.y;
                DrivableVehicle vehicle = DrivableVehicle.Driven;
                data.InVehicle = vehicle != null;
                if (vehicle != null) data.Position = vehicle.transform.position;
                if (m_Player.TryGetComponent(out PlayerWeapons weapons))
                {
                    foreach (WeaponDefinition w in weapons.Owned) if (w != null && !string.IsNullOrEmpty(w.Id)) data.Weapons.Add(w.Id);
                    foreach (KeyValuePair<string, int> pair in weapons.Reserves) data.Ammo.Add(new IdCount(pair.Key, pair.Value));
                }
            }
            LastSave = data;
            if (WriteToDisk)
            {
                try { SaveFiles.Write(data); }
                catch (System.Exception e) { Debug.LogWarning("[SaveManager] Could not write save: " + e.Message); }
            }
            return data;
        }

        /// <summary>Reloads the scene and applies the given save (default: the slot on disk, else the last save).</summary>
        public void Load(SaveData data = null)
        {
            data ??= (WriteToDisk ? SaveFiles.Read() : null) ?? LastSave;
            if (data == null) return;
            Pending = data;
            SceneManager.LoadScene(string.IsNullOrEmpty(data.Scene) ? gameObject.scene.name : data.Scene, LoadSceneMode.Single);
        }

        void RestorePlayer(SaveData data)
        {
            if (m_Player == null) return;
            var controller = m_Player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            m_Player.transform.SetPositionAndRotation(data.Position + Vector3.up * 0.05f, Quaternion.Euler(0f, data.Yaw, 0f));
            if (controller != null) controller.enabled = true;

            if (m_Player.TryGetComponent(out PlayerWeapons weapons))
            {
                foreach (string id in data.Weapons)
                {
                    WeaponDefinition w = m_Weapons.Find(x => x != null && x.Id == id);
                    if (w != null && !weapons.Has(w)) weapons.Give(w, equip: false);
                }
                foreach (IdCount ammo in data.Ammo) weapons.AddAmmo(ammo.Id, ammo.Count - weapons.Reserve(ammo.Id));
            }
        }
    }
}
