using System.Collections.Generic;
using Game.EditorTools.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Enterable buildings (D-127): a player sized capsule (0.35 m radius, 1.8 m tall, 0.35 m step) fits through the
    /// front doorway and every partition doorway, the stairs climb a storey in steps it can take with headroom, and
    /// furniture and props keep all of them clear.
    /// </summary>
    public class BuildingInteriorTests
    {
        const float k_Radius = 0.35f, k_Height = 1.8f, k_Step = 0.35f;
        GameObject m_Building;

        [TearDown]
        public void TearDown()
        {
            if (m_Building != null) Object.DestroyImmediate(m_Building);
        }

        List<Vector3> m_Doorways;

        Interior Build(float width, float depth, int floors, float floorHeight, RoomKind kind)
        {
            var kit = new BuildingKit();
            var f = new BuildingKit.Facade
            {
                Wall = BuildingMaterials.Stucco, Frame = BuildingMaterials.Trim, Glass = BuildingMaterials.Glass, Door = BuildingMaterials.Door,
                Floors = floors, FloorHeight = floorHeight, Spacing = 3f, WindowWidth = 1.3f, WindowHeight = 1.6f, Sill = 0.9f, Depth = 0.22f,
                GroundDoor = true, Inside = Furniture.WallFinish(kind), Floor = Furniture.FloorFinish(kind),
            };
            Interior interior = kit.Block(width, depth, f, BuildingKit.Roof.Hip, BuildingMaterials.ClayTiles);
            m_Doorways = Furniture.Furnish(kit, interior, kind, new System.Random(7));
            m_Building = new GameObject("Test Building");
            m_Building.AddComponent<MeshCollider>().sharedMesh = kit.ToMesh("Test Building");
            kit.PlaceProps(m_Building.transform);
            Physics.SyncTransforms();
            return interior;
        }

        static bool CapsuleFree(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * (k_Radius + k_Step), feet + Vector3.up * (k_Height - k_Radius), k_Radius * 0.95f);

        static float FloorBelow(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 5f) ? hit.point.y : float.NaN;

        [TestCase(12f, 10f, 2, 3.1f, RoomKind.House)]
        [TestCase(44f, 22f, 4, 3.6f, RoomKind.Ward)]
        [TestCase(18f, 12f, 2, 4f, RoomKind.Shop)]
        public void DoorwayLetsThePlayerIn(float width, float depth, int floors, float floorHeight, RoomKind kind)
        {
            Interior interior = Build(width, depth, floors, floorHeight, kind);
            for (float z = -depth * 0.5f - 1.5f; z <= interior.Room.yMin + 2f; z += 0.25f)
                Assert.IsTrue(CapsuleFree(new Vector3(interior.DoorX, 0.05f, z)), $"blocked at z {z:F2} on the way in");
            Assert.AreEqual(0.02f, FloorBelow(new Vector3(interior.DoorX, 0.05f, interior.Room.yMin + 1.5f)), 0.05f, "floor inside the door");
        }

        [TestCase(12f, 10f, 2, 3.1f, RoomKind.House)]
        [TestCase(44f, 22f, 4, 3.6f, RoomKind.Ward)]
        public void StairsClimbEveryStoreyWithHeadroom(float width, float depth, int floors, float floorHeight, RoomKind kind)
        {
            Interior interior = Build(width, depth, floors, floorHeight, kind);
            Assert.IsTrue(interior.HasStairs);
            Rect s = interior.Stairs;
            for (int k = 0; k < floors - 1; k++)
            {
                bool north = k % 2 == 0;
                float x = north ? s.xMax - 0.6f : s.xMin + 0.6f; // flight A by the wall, B beside it
                float y = k * floorHeight, previous = k == 0 ? 0.02f : y;
                for (float t = 0.6f; t <= s.height - 0.6f; t += 0.14f) // landings end at a wall: keep a capsule radius off it
                {
                    float z = north ? s.yMin + t : s.yMax - t;
                    float floor = FloorBelow(new Vector3(x, Mathf.Max(previous, y) + 0.6f, z));
                    Assert.IsFalse(float.IsNaN(floor), $"storey {k}: no floor at z {z:F2}");
                    Assert.LessOrEqual(floor - previous, k_Step, $"storey {k}: step too high at z {z:F2}");
                    Assert.IsTrue(CapsuleFree(new Vector3(x, floor + 0.02f, z)), $"storey {k}: no headroom at z {z:F2} (floor {floor:F2})");
                    previous = Mathf.Max(previous, floor);
                }
                Assert.AreEqual((k + 1) * floorHeight, previous, 0.05f, $"storey {k}: flight does not reach the floor above");
            }
        }

        [TestCase(12f, 10f, 2, 3.1f, RoomKind.House)]
        [TestCase(44f, 22f, 4, 3.6f, RoomKind.Ward)]
        [TestCase(30f, 16f, 3, 3.4f, RoomKind.Office)]
        public void PartitionDoorwaysAreClear(float width, float depth, int floors, float floorHeight, RoomKind kind)
        {
            Build(width, depth, floors, floorHeight, kind);
            Assert.IsNotEmpty(m_Doorways, "no back rooms");
            foreach (Vector3 d in m_Doorways)
                for (float z = d.z - 1f; z <= d.z + 1f; z += 0.2f)
                    Assert.IsTrue(CapsuleFree(new Vector3(d.x, d.y + 0.03f, z)), $"doorway at x {d.x:F2}, y {d.y:F2} blocked at z {z:F2}");
        }
    }
}
