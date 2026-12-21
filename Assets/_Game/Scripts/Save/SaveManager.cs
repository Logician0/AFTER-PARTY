using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Inventory;
using Game.Player;
using Game.Story;
using Game.Survival;
using Game.Vehicles;
using Game.World;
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

        /// <summary>Whether saves go to the disk now: never from Test and Explore, so that it cannot touch the story.</summary>
        static bool OnDisk => WriteToDisk && !GameSession.Exploring;

        /// <summary>The story save on the disk, or null when there is none.</summary>
        public static SaveData Stored() => WriteToDisk ? SaveFiles.Read() : null;

        /// <summary>Every weapon the game can give back from a save.</summary>
        public IReadOnlyList<WeaponDefinition> Weapons => m_Weapons;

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
            LastSave = data;
            RestorePlayer(data);
            ArrivalHold.Begin(m_Player); // the land there may not be loaded yet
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
            if (Services.Get<Game.UI.MapNavigator>()?.Marker is { } marker) (data.HasMarker, data.Marker) = (true, marker);
            if (m_Player != null)
            {
                data.Position = m_Player.transform.position;
                data.Yaw = m_Player.transform.eulerAngles.y;
                data.InVehicle = DrivableVehicle.Driven != null;
                DrivableVehicle vehicle = DrivableVehicle.Driven ?? m_LastVehicle;
                if (vehicle != null)
                {
                    data.HasVehicle = true;
                    data.VehicleName = vehicle.name;
                    data.VehiclePosition = vehicle.transform.position;
                    data.VehicleYaw = vehicle.transform.eulerAngles.y;
                    if (data.InVehicle) data.Position = vehicle.transform.position + vehicle.transform.right * -2f;
                }
                if (m_Player.TryGetComponent(out PlayerWeapons weapons))
                {
                    foreach (WeaponDefinition w in weapons.Owned) if (w != null && !string.IsNullOrEmpty(w.Id)) data.Weapons.Add(w.Id);
                    foreach (KeyValuePair<string, int> pair in weapons.Reserves) data.Ammo.Add(new IdCount(pair.Key, pair.Value));
                }
                if (m_Player.TryGetComponent(out Health health) && m_Player.TryGetComponent(out PlayerVitals vitals))
                {
                    data.HasVitals = true;
                    float least = health.IsDead ? vitals.Tuning.RespawnLevel : 0f; // a save made while dead loads like a respawn
                    data.Health = health.IsDead ? health.Max : health.Current;
                    data.Food = Mathf.Max(vitals.Food, least);
                    data.Water = Mathf.Max(vitals.Water, least);
                }
            }
            foreach (DroppedItem drop in DroppedItem.All)
                data.Dropped.Add(new SavedDrop { Id = drop.Stack.Id, Count = drop.Stack.Count, Position = drop.Ground });
            LastSave = data;
            if (OnDisk)
            {
                try { SaveFiles.Write(data); }
                catch (System.Exception e) { Debug.LogWarning("[SaveManager] Could not write save: " + e.Message); }
            }
            return data;
        }

        DrivableVehicle m_LastVehicle;

        void LateUpdate()
        {
            if (DrivableVehicle.Driven != null) m_LastVehicle = DrivableVehicle.Driven; // the car left behind is saved too
        }

        static DrivableVehicle FindVehicle(string name)
        {
            foreach (DrivableVehicle v in FindObjectsByType<DrivableVehicle>())
                if (v.name == name) return v;
            return null;
        }

        /// <summary>Reloads the scene and applies the given save (default: the slot on disk, else the last save).</summary>
        public void Load(SaveData data = null)
        {
            data ??= (OnDisk ? SaveFiles.Read() : null) ?? LastSave;
            if (data == null)
            {
                GameEvents.RaiseNotice("There is no saved game to load");
                return;
            }
            Pending = data;
            SceneManager.LoadScene(string.IsNullOrEmpty(data.Scene) ? gameObject.scene.name : data.Scene, LoadSceneMode.Single);
        }

        void RestorePlayer(SaveData data)
        {
            if (data.HasMarker) Services.Get<Game.UI.MapNavigator>()?.SetMarker(data.Marker);
            if (m_Player == null) return;
            var controller = m_Player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            m_Player.transform.SetPositionAndRotation(data.Position + Vector3.up * 0.05f, Quaternion.Euler(0f, data.Yaw, 0f));
            if (controller != null) controller.enabled = true;

            if (data.HasVehicle && FindVehicle(data.VehicleName) is { } vehicle)
            {
                vehicle.StopNow();
                Vector3 position = data.VehiclePosition + Vector3.up * 0.1f;
                Quaternion rotation = Quaternion.Euler(0f, data.VehicleYaw, 0f);
                vehicle.transform.SetPositionAndRotation(position, rotation);
                if (vehicle.TryGetComponent(out Rigidbody body))
                {
                    body.position = position; // an interpolated body would put the transform back
                    body.rotation = rotation;
                    body.linearVelocity = Vector3.zero;
                }
                if (data.InVehicle) vehicle.Enter(m_Player.gameObject);
            }

            if (m_Player.TryGetComponent(out PlayerWeapons weapons))
            {
                foreach (string id in data.Weapons)
                {
                    WeaponDefinition w = m_Weapons.Find(x => x != null && x.Id == id);
                    if (w != null && !weapons.Has(w)) weapons.Give(w, equip: false);
                }
                foreach (IdCount ammo in data.Ammo) weapons.AddAmmo(ammo.Id, ammo.Count - weapons.Reserve(ammo.Id));
            }

            if (data.HasVitals)
            {
                if (m_Player.TryGetComponent(out Health health)) health.Restore(data.Health);
                if (m_Player.TryGetComponent(out PlayerVitals vitals)) vitals.Restore(data.Food, data.Water);
            }
            foreach (SavedDrop drop in data.Dropped) DroppedItem.Spawn(new ItemStack(drop.Id, drop.Count), drop.Position);
            // Items that no longer fit (a bag made smaller since the save) lie at the player's feet instead of being lost.
            if (Items() is { } bag)
                foreach (IdCount item in data.Items)
                    DroppedItem.Spawn(new ItemStack(item.Id, item.Count - bag.Count(item.Id)), data.Position);
        }
    }
}
