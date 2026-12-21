using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Cutscenes;
using Game.Player;
using Game.Save;
using Game.Sky;
using Game.Story;
using Game.Survival;
using Game.UI;
using Game.Vehicles;
using Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.Explore
{
    /// <summary>
    /// Test and Explore: the ordinary player, who can also fly (G) and go to any place at once (T, or T on the big map for the
    /// marker). The whole island is open, scenes are passed over, nothing hurts until K is pressed. Never touches the story save.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class ExploreMode : MonoBehaviour
    {
        public const float k_SlowestFlight = 4f, k_FastestFlight = 80f;
        const float k_Fast = 3f, k_Ceiling = 900f, k_Floor = -60f, k_ArriveAbove = 30f;

        /// <summary>Story steps that count as done: the estate and the north are open and the car runs. The casino and the hotel still play.</summary>
        public static readonly string[] k_OpenFlags =
        {
            StoryFlags.OpeningDone, StoryFlags.BedroomReady, StoryFlags.JacketMissingNoticed, StoryFlags.BloodInspected, StoryFlags.BedroomDoorUnlocked,
            StoryFlags.FlashlightTaken, StoryFlags.FirstEncounterStarted, StoryFlags.FirstEncounterResolved, StoryFlags.SecurityRoomReached,
            StoryFlags.CctvSeen, StoryFlags.TitleShown, StoryFlags.GuardSpoken, StoryFlags.RadioTaken, StoryFlags.AccessCardTaken, StoryFlags.CabinetKeyTaken,
            StoryFlags.WeaponUnlocked, StoryFlags.AirfieldKnown, StoryFlags.SuvInspected, StoryFlags.MarcusPhoneFound, StoryFlags.SuvRepaired,
            StoryFlags.EngineStarted, StoryFlags.EstateGateOpen, StoryFlags.EstateExitCrossed, StoryFlags.IslandUnlocked, StoryFlags.CheckpointReady,
        };

        FirstPersonController m_Player;
        CharacterController m_Body;
        FallRecovery m_Recovery;
        Health m_Health;
        PlayerInputReader m_Input;
        PlacesScreen m_Places;
        GameObject m_Help;
        Text m_Keys;
        float m_WalkPitch, m_Pitch, m_FlySpeed = 20f;
        Vector3 m_Velocity;
        string m_Shown;

        public bool IsFlying { get; private set; }

        /// <summary>Metres a second without the fast key.</summary>
        public float FlySpeed => m_FlySpeed;

        /// <summary>The list of places to go to.</summary>
        public PlacesScreen Places => m_Places;

        void Awake()
        {
            m_Player = GetComponent<FirstPersonController>();
            m_Body = GetComponent<CharacterController>();
            m_Recovery = GetComponent<FallRecovery>();
            m_Health = GetComponent<Health>();
            m_Input = new PlayerInputReader();
            m_Input.Enable();
            // Before the story starts (this runs between Awake and Start of the scene), so that it takes them for done.
            if (Services.Get<StoryState>() is { } story) foreach (string flag in k_OpenFlags) story.Set(flag);
        }

        void Start()
        {
            m_Places = gameObject.AddComponent<PlacesScreen>();
            BuildHelp();
            SetSafe(true);
            GiveWeapons();
            if (ArrivalHold.Active) return; // a quick load has put the player back where they were
            Vector3 home = transform.position;
            TeleportTo(new Vector2(home.x, home.z), ""); // begins outside, in front of the mansion
        }

        void OnDestroy()
        {
            m_Input.Dispose();
            if (m_Help != null) Destroy(m_Help);
        }

        void GiveWeapons()
        {
            if (Services.Get<SaveManager>() is not { } saves || !TryGetComponent(out PlayerWeapons weapons)) return;
            foreach (WeaponDefinition weapon in saves.Weapons)
            {
                if (weapon == null || weapons.Has(weapon)) continue;
                weapons.Give(weapon, equip: false);
                if (weapon.UsesAmmo) weapons.AddAmmo(weapon.AmmoId, weapon.MagazineSize * 10);
            }
        }

        /// <summary>Whether nothing can hurt the player.</summary>
        public bool IsSafe => m_Health != null && m_Health.Invulnerable;

        /// <summary>Turns damage, hunger and thirst off or on.</summary>
        public void SetSafe(bool safe)
        {
            if (m_Health != null) m_Health.Invulnerable = safe;
            if (TryGetComponent(out PlayerVitals vitals)) vitals.enabled = !safe;
        }

        void Update()
        {
            if (Services.TryGet(out CutscenePlayer scene) && scene.IsPlaying) scene.Skip();
            Keyboard keys = Keyboard.current;
            bool Hit(Key key) => keys != null && keys[key].wasPressedThisFrame;

            if (Services.TryGet(out IslandMapScreen map) && map.IsOpen)
            {
                if (Hit(Key.T) && Services.Get<MapNavigator>()?.Marker is { } marker)
                {
                    map.Toggle();
                    TeleportTo(marker, "Your marker");
                }
                return;
            }
            bool driving = DrivableVehicle.Driven != null;
            if (Time.timeScale <= 0f || (m_Player.InputLocked && !driving)) return;
            if (Hit(Key.T)) { m_Places.Open(); return; }
            if (Hit(Key.G) && !driving) SetFlying(!IsFlying);
            if (Hit(Key.K)) SetSafe(!IsSafe);
            if (Hit(Key.N) && FindAnyObjectByType<DayNightCycle>() is { } day) day.Hour += 3f;
            if (Hit(Key.H)) m_Help.SetActive(!m_Help.activeSelf);
            if (IsFlying) Fly(m_Input.Read(Time.deltaTime), Lift(keys), Time.deltaTime);
            ShowKeys(driving);
        }

        static float Lift(Keyboard keys)
        {
            float lift = keys == null ? 0f : (keys.spaceKey.isPressed ? 1f : 0f) - (keys.leftCtrlKey.isPressed ? 1f : 0f);
            if (Gamepad.current is { } pad) lift += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            return Mathf.Clamp(lift, -1f, 1f);
        }

        /// <summary>One step of flight: along the view, up and down with lift. Goes through walls. Public for tests.</summary>
        public void Fly(PlayerInputFrame input, float lift, float seconds)
        {
            if (input.WeaponCycle != 0) m_FlySpeed = Mathf.Clamp(m_FlySpeed * (input.WeaponCycle < 0 ? 1.25f : 0.8f), k_SlowestFlight, k_FastestFlight);
            transform.Rotate(0f, input.Look.x, 0f, Space.Self);
            m_Pitch = Mathf.Clamp(m_Pitch - input.Look.y, -85f, 85f);
            m_Player.CameraPivot.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);

            Vector3 way = m_Player.CameraPivot.forward * input.Move.y + transform.right * input.Move.x + Vector3.up * lift;
            Vector3 wanted = Vector3.ClampMagnitude(way, 1f) * (m_FlySpeed * (input.Sprint ? k_Fast : 1f));
            m_Velocity = Vector3.Lerp(m_Velocity, wanted, 1f - Mathf.Exp(-8f * seconds));
            Vector3 p = transform.position + m_Velocity * seconds;
            transform.position = new Vector3(p.x, Mathf.Clamp(p.y, k_Floor, k_Ceiling), p.z);
        }

        /// <summary>Starts flying, or puts the player on whatever lies below. Returns false when there is nothing to stand on.</summary>
        public bool SetFlying(bool fly)
        {
            if (fly == IsFlying) return true;
            if (fly)
            {
                Vector3 at = transform.position;
                m_Player.Simulate(default, 0.5f); // stands still and lets go of every key before it stops listening
                m_Pitch = m_WalkPitch = Pitch();
                m_Velocity = Vector3.zero;
                RestWalker();
                transform.position = at;
                HideCursor(); // the controller lets go of it when it is switched off
                IsFlying = true;
                return true;
            }
            if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 2000f, ~0, QueryTriggerInteraction.Ignore) ||
                ground.point.y < WorldGrid.k_SeaLevel - 1.2f && Landing.Ground(new Vector2(ground.point.x, ground.point.z)) < WorldGrid.k_SeaLevel - 1.2f)
            {
                GameEvents.RaiseNotice("Fly over land to walk");
                return false;
            }
            transform.position = ground.point + Vector3.up * 0.05f;
            WakeWalker();
            m_Player.Simulate(new PlayerInputFrame { Look = new Vector2(0f, m_WalkPitch - m_Pitch) }, 0.001f); // goes on looking the same way
            return true;
        }

        // All of it together: the controller must not move a body that is switched off.
        void RestWalker()
        {
            m_Player.enabled = m_Body.enabled = false;
            if (m_Recovery != null) m_Recovery.enabled = false;
        }

        void WakeWalker()
        {
            Physics.SyncTransforms();
            m_Body.enabled = true; // before the controller that moves it
            m_Player.enabled = true;
            if (m_Recovery != null) m_Recovery.enabled = true;
            IsFlying = false;
        }

        float Pitch() => Mathf.DeltaAngle(0f, m_Player.CameraPivot.localEulerAngles.x);

        static void HideCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Goes to a place of the map (world x, z): beside it on foot, over it when flying. The game waits for the land there.</summary>
        public void TeleportTo(Vector2 place, string name)
        {
            if (DrivableVehicle.Driven != null) DrivableVehicle.Driven.Exit();
            m_Player.Simulate(default, 0f); // lets go of every key
            RestWalker();
            transform.position = new Vector3(place.x, k_ArriveAbove, place.y);
            ArrivalHold.Begin(m_Player, () => Arrive(place, name));
        }

        void Arrive(Vector2 place, string name)
        {
            Landing.Find(place, out Vector3 spot);
            Vector3 to = new Vector3(place.x, spot.y, place.y) - spot;
            if (to.sqrMagnitude > 4f) transform.rotation = Quaternion.LookRotation(to);
            if (IsFlying)
            {
                transform.position = spot + Vector3.up * k_ArriveAbove;
                m_Velocity = Vector3.zero;
            }
            else
            {
                transform.position = spot + Vector3.up * 0.05f;
                WakeWalker();
            }
            if (name.Length > 0) GameEvents.RaiseNotice(name);
        }

        void BuildHelp()
        {
            m_Help = UiFactory.CreateCanvas("Explore Help", 12);
            Image back = UiFactory.CreateImage(m_Help.transform, "Back", new Color(0.05f, 0.06f, 0.07f, 0.6f), new Vector2(330f, 236f), Vector2.one, Vector2.zero);
            back.rectTransform.pivot = Vector2.one;
            back.rectTransform.anchoredPosition = new Vector2(-24f, -24f);
            m_Keys = UiFactory.CreateText(back.transform, "Keys", 19, TextAnchor.UpperLeft);
            UiFactory.Stretch(m_Keys.rectTransform);
            m_Keys.rectTransform.offsetMin = new Vector2(16f, 8f);
            m_Keys.rectTransform.offsetMax = new Vector2(-10f, -12f);
        }

        void ShowKeys(bool driving)
        {
            var lines = new List<string> { "<b>TEST AND EXPLORE</b>", "T: teleport to a place" };
            if (IsFlying)
            {
                lines.Add("G: walk");
                lines.Add("Space, Ctrl: up, down");
                lines.Add($"Shift: faster     Scroll: speed {m_FlySpeed:0}");
            }
            else if (!driving) lines.Add("G: fly");
            lines.Add("M: map     Esc: menu");
            lines.Add("N: change the time of day");
            lines.Add(IsSafe ? "K: damage is off" : "K: damage is on");
            lines.Add("H: hide this");
            string text = string.Join("\n", lines);
            if (text == m_Shown) return;
            m_Keys.text = m_Shown = text;
        }
    }
}
