#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Dev;
using Game.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// Plays the player character in third person on the animation test ground with scripted input (D-163): idle, walk,
    /// jog, sprint, stop, reverse, circle, jump, a wall behind him for the camera, the low ceiling and the stairs.
    /// Checks response time, speeds, turning, bone stretch, foot slide and that the camera never enters geometry.
    /// With the environment variable ADRIAN_FRAMES set to a folder it films the game camera at 30 pictures a second.
    /// </summary>
    public class ThirdPersonTests
    {
        const string k_Prefab = "Assets/_Game/Art/Characters/Hero/Prefabs/PLR_Hero_ThirdPerson.prefab";
        static readonly HumanBodyBones[][] k_Limbs =
        {
            new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot },
            new[] { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot },
            new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand },
            new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand },
        };

        GameObject m_Stage;
        RenderTexture m_Film;
        Texture2D m_Picture;

        [SetUp]
        public void SetUp()
        {
            Time.captureFramerate = 60;
            m_Stage = new GameObject("Stage");
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Object.Destroy(m_Stage);
            if (m_Film != null) m_Film.Release();
        }

        [UnityTest]
        public IEnumerator PlayerMovesSmoothlyInThirdPerson()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_Prefab);
            Assert.IsNotNull(prefab, "build him with tools/unity.sh hero");
            string folder = System.Environment.GetEnvironmentVariable("ADRIAN_FRAMES");
            bool film = !string.IsNullOrEmpty(folder);
            if (film) Directory.CreateDirectory(folder);

            AnimationTestArena.Build(m_Stage.transform);
            new GameObject("Sun", typeof(Light)) { transform = { rotation = Quaternion.Euler(50f, -30f, 0f) } }.GetComponent<Light>().type = LightType.Directional;
            var hold = new GameObject("Hold");
            hold.SetActive(false);
            hold.transform.SetParent(m_Stage.transform);
            GameObject player = Object.Instantiate(prefab, hold.transform);
            var controller = player.GetComponent<ThirdPersonController>();
            ThirdPersonCamera view = player.GetComponentInChildren<ThirdPersonCamera>(true);
            controller.Configure(view, readDeviceInput: false);
            player.transform.SetParent(m_Stage.transform, false);
            Object.Destroy(hold);
            var animator = player.GetComponentInChildren<Animator>();
            Assert.IsTrue(animator.isHuman && animator.avatar.isValid, "humanoid avatar");
            var rest = k_Limbs.Select(l => new[] { Length(animator, l[0], l[1]), Length(animator, l[1], l[2]) }).ToArray();
            if (film)
            {
                m_Film = new RenderTexture(1280, 720, 24);
                m_Picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            }

            int frame = 0, shot = 0, sideShot = 0;
            Camera side = film ? new GameObject("Side camera").AddComponent<Camera>() : null;
            if (side != null) { side.transform.SetParent(m_Stage.transform); side.fieldOfView = 40f; side.enabled = false; }
            float stretch = 0f, maxTurn = 0f, worstMs = 0f;
            bool cameraInside = false, blockedSeen = false, airSeen = false, hiddenSeen = false;
            var slide = new Dictionary<string, List<float>> { ["walk"] = new(), ["jog"] = new(), ["sprint"] = new() };
            var top = new Dictionary<string, float> { ["walk"] = 0f, ["jog"] = 0f, ["sprint"] = 0f };
            float toeRest = animator.GetBoneTransform(HumanBodyBones.LeftToes).position.y - player.transform.position.y + 0.03f;
            Vector3[] lastFoot = { animator.GetBoneTransform(HumanBodyBones.LeftToes).position, animator.GetBoneTransform(HumanBodyBones.RightToes).position };
            int pressedAt = -1, movedAt = -1;

            IEnumerator Run(float seconds, PlayerInputFrame input, string gait = null)
            {
                int n = Mathf.RoundToInt(seconds * 60f);
                for (int i = 0; i < n; i++)
                {
                    float t0 = Time.realtimeSinceStartup;
                    controller.Simulate(input, 1f / 60f);
                    yield return null;
                    worstMs = Mathf.Max(worstMs, frame > 30 ? (Time.realtimeSinceStartup - t0) * 1000f : 0f);
                    frame++;
                    if (pressedAt >= 0 && movedAt < 0 && controller.Speed > 0.1f) movedAt = frame;
                    maxTurn = Mathf.Max(maxTurn, Mathf.Abs(controller.TurnSpeed));
                    for (int l = 0; l < k_Limbs.Length; l++)
                    {
                        stretch = Mathf.Max(stretch, Mathf.Abs(Length(animator, k_Limbs[l][0], k_Limbs[l][1]) / rest[l][0] - 1f));
                        stretch = Mathf.Max(stretch, Mathf.Abs(Length(animator, k_Limbs[l][1], k_Limbs[l][2]) / rest[l][1] - 1f));
                    }
                    Vector3 cam = view.transform.position;
                    if (Physics.CheckSphere(cam, 0.08f, ~0, QueryTriggerInteraction.Ignore) &&
                        Physics.OverlapSphere(cam, 0.08f).Any(c => !c.transform.IsChildOf(player.transform))) cameraInside = true;
                    blockedSeen |= view.Blocked;
                    hiddenSeen |= view.BodyHidden;
                    airSeen |= !controller.IsGrounded;
                    // Planted foot: the toe that touches the floor; its ground speed should be near zero.
                    Vector3[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftToes).position, animator.GetBoneTransform(HumanBodyBones.RightToes).position };
                    if (gait != null && i > 45)
                    {
                        int low = feet[0].y < feet[1].y ? 0 : 1;
                        Vector3 d = feet[low] - lastFoot[low];
                        if (feet[low].y - player.transform.position.y < toeRest && lastFoot[low].y - player.transform.position.y < toeRest)
                            slide[gait].Add(new Vector2(d.x, d.z).magnitude * 60f);
                        top[gait] = Mathf.Max(top[gait], controller.Speed);
                    }
                    lastFoot = feet;
                    if (film && frame % 2 == 0) Shoot(view.Camera, Path.Combine(folder, $"f{shot++:0000}.jpg"));
                    if (film && gait != null)
                    {
                        // Beside him at foot height, every frame: shows whether planted feet slide.
                        Vector3 p = player.transform.position;
                        side.transform.SetPositionAndRotation(new Vector3(p.x + 3.2f, 0.75f, p.z), Quaternion.Euler(5f, -90f, 0f));
                        Shoot(side, Path.Combine(folder, $"s{sideShot++:0000}.jpg"));
                    }
                }
            }

            PlayerInputFrame Move(float x, float y, bool sprint = false) => new() { Move = new Vector2(x, y), Sprint = sprint };

            yield return Run(1f, default);
            pressedAt = frame;
            yield return Run(3f, Move(0f, 0.4f), "walk");
            yield return Run(3f, Move(0f, 1f), "jog");
            yield return Run(2.5f, Move(0f, 1f, true), "sprint");
            yield return Run(1.2f, default);
            float stopSpeed = controller.Speed;
            yield return Run(2.5f, Move(0f, -1f));                        // reverse: turns on the spot, jogs back
            for (int i = 0; i < 150; i++)                                   // circle: camera turns while jogging
                yield return Run(1f / 60f, new PlayerInputFrame { Move = new Vector2(0f, 1f), Look = new Vector2(1.5f, 0f) });
            yield return Run(0.3f, default);
            yield return Run(1f / 60f, new PlayerInputFrame { JumpPressed = true });
            yield return Run(1.3f, default);

            // A wall right behind him: the camera must come in, never through.
            Teleport(controller, new Vector3(0.9f, 0f, -5.2f), 0f);
            yield return Run(1f / 60f, new PlayerInputFrame { Look = new Vector2(-view.Yaw, 0f) });
            yield return Run(1f, default);
            for (int i = 0; i < 120; i++) yield return Run(1f / 60f, new PlayerInputFrame { Look = new Vector2(3f, 0f) });
            yield return Run(0.6f, new PlayerInputFrame { AimHeld = true });
            yield return Run(0.6f, new PlayerInputFrame { AimHeld = true, ShoulderSwitchPressed = true });
            yield return Run(0.6f, default);

            // Low ceiling: crouch through; letting go under it keeps him down.
            Teleport(controller, new Vector3(-16f, 0f, 1.5f), 0f);
            yield return Run(1f / 60f, new PlayerInputFrame { Look = new Vector2(-view.Yaw, 0f) });
            yield return Run(2.6f, new PlayerInputFrame { Move = new Vector2(0f, 1f), CrouchHeld = true });
            yield return Run(0.5f, Move(0f, 1f));
            bool stayedDown = controller.IsCrouching;
            yield return Run(6f, Move(0f, 1f));
            float pastCeiling = controller.transform.position.z;

            // Ordinary stairs up to 1.7 m.
            Teleport(controller, new Vector3(-7f, 0f, 2f), 0f);
            yield return Run(1f / 60f, new PlayerInputFrame { Look = new Vector2(-view.Yaw, 0f) });
            yield return Run(3.5f, Move(0f, 0.4f));
            float stairTop = controller.transform.position.y;

            float Median(List<float> v) => v.Count == 0 ? float.NaN : v.OrderBy(x => x).ElementAt(v.Count / 2);
            string report = $"response {movedAt - pressedAt} frames; top speed walk {top["walk"]:0.00} jog {top["jog"]:0.00} sprint {top["sprint"]:0.00} m/s; " +
                            $"stop {stopSpeed:0.00}; turn max {maxTurn:0} deg/s; stretch {stretch * 100f:0.00}%; " +
                            $"foot slide walk {Median(slide["walk"]):0.00} jog {Median(slide["jog"]):0.00} sprint {Median(slide["sprint"]):0.00} m/s; " +
                            $"camera inside {cameraInside}, blocked seen {blockedSeen}, body hidden when close {hiddenSeen}; toe samples {slide["walk"].Count}/{slide["jog"].Count}/{slide["sprint"].Count}; air {airSeen}; crouch kept {stayedDown}, past ceiling z {pastCeiling:0.0}; " +
                            $"stairs top {stairTop:0.00} m; worst frame {worstMs:0.0} ms; pictures {shot}";
            Debug.Log("[ThirdPersonTests] " + report);
            Assert.LessOrEqual(movedAt - pressedAt, 2, report);
            Assert.AreEqual(PlayerMovementMath.k_WalkSpeed, top["walk"], 0.1f, report);
            Assert.AreEqual(PlayerMovementMath.k_JogSpeed, top["jog"], 0.1f, report);
            Assert.AreEqual(PlayerMovementMath.k_SprintSpeed, top["sprint"], 0.15f, report);
            Assert.Less(stopSpeed, 0.05f, report);
            Assert.LessOrEqual(maxTurn, 721f, report);
            Assert.Less(stretch, 0.01f, report);
            Assert.IsFalse(cameraInside, report);
            Assert.IsTrue(blockedSeen && airSeen && stayedDown, report);
            Assert.Greater(pastCeiling, 10.5f, report);
            Assert.Greater(stairTop, 1.6f, report);
        }

        static float Length(Animator animator, HumanBodyBones a, HumanBodyBones b) => (animator.GetBoneTransform(a).position - animator.GetBoneTransform(b).position).magnitude;

        static void Teleport(ThirdPersonController controller, Vector3 position, float yaw)
        {
            var cc = controller.GetComponent<CharacterController>();
            cc.enabled = false;
            controller.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
        }

        void Shoot(Camera camera, string path)
        {
            camera.targetTexture = m_Film;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = m_Film;
            m_Picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path, m_Picture.EncodeToJPG(90));
        }
    }
}
#endif
