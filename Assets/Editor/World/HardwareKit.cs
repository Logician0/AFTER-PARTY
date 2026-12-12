using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Interaction;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Modelled doors and small mission items (D-153): the parts of tools/art/blender_hardware.py put together in the
    /// scene with their materials. Doors are double leaves in a full frame with turning levers.
    /// </summary>
    public static class HardwareKit
    {
        public enum DoorStyle { Walnut, Service }

        const string k_Folder = "Assets/_Game/Art/World/Hardware";
        const float k_Jamb = 0.022f;        // lining each side of the opening
        const float k_HingeGap = 0.003f;
        const float k_Spindle = 1f;         // lever height over the leaf's foot
        const float k_LeafHeight = 2.265f;
        const float k_FloorSlab = 0.105f;   // the house floors lie 0.1 m over the wall feet

        [System.Serializable] class Part { public string name; public string[] slots; }
        [System.Serializable] class Manifest { public Part[] parts; }

        static Manifest s_Manifest;

        /// <summary>
        /// A double door in an opening 2.4 m high. The edge is the opening's start on the wall's centre line; local +x runs
        /// across it and the leaves swing towards local -z.
        /// </summary>
        public static Door DoubleDoor(Transform parent, string name, Vector3 edge, Quaternion rotation, float width, DoorStyle style)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(edge, rotation);
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var door = root.AddComponent<Door>();

            GameObject frame = new GameObject("Frame");
            frame.transform.SetParent(root.transform, false);
            Add(frame.transform, "jamb", new Vector3(width, 0f, 0f), Quaternion.Euler(0f, 180f, 0f), style);
            Add(frame.transform, "jamb", Vector3.zero, Quaternion.identity, style);
            Add(frame.transform, "head_" + Opening(width), new Vector3(width * 0.5f, 2.4f, 0f), Quaternion.identity, style);
            foreach (Transform t in frame.transform) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

            Leaves(root.transform, width, 1f, 1f, k_FloorSlab, style, true, out Transform[] leaves, out Transform[] handles);
            door.ConfigureParts(leaves, handles);
            return door;
        }

        /// <summary>The two leaves alone with their locks and levers, stretched to fit, for doors that do not swing.</summary>
        public static void ClosedLeaves(Transform parent, float width, float height, DoorStyle style)
        {
            float native = 2f * (LeafWidth(1.5f) + k_HingeGap) + 0.004f;
            Leaves(parent, width, width / native, height / k_LeafHeight, 0f, style, false, out _, out _);
        }

        static void Leaves(Transform parent, float width, float stretchX, float stretchY, float foot, DoorStyle style, bool blocks, out Transform[] leaves, out Transform[] handles)
        {
            bool fitted = Mathf.Approximately(stretchX, 1f);
            int opening = fitted ? Opening(width) : 150;
            float leafWidth = LeafWidth(opening / 100f) * stretchX, inset = fitted ? k_Jamb + k_HingeGap : 0f;
            leaves = new Transform[2];
            handles = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                Transform leaf = new GameObject("Leaf " + (i + 1)).transform;
                leaf.SetParent(parent, false);
                leaf.SetLocalPositionAndRotation(new Vector3(i == 0 ? inset : width - inset, foot, 0f), Quaternion.Euler(0f, i * 180f, 0f));
                GameObject panel = Add(leaf, (style == DoorStyle.Walnut ? "leaf_panel_" : "leaf_service_") + opening, Vector3.zero, Quaternion.identity, style);
                panel.transform.localScale = new Vector3(stretchX, stretchY, 1f);
                var lockAt = new Vector3(leafWidth - 0.06f, k_Spindle * stretchY, 0f);
                Add(leaf, "lockset", lockAt, Quaternion.identity, style);
                handles[i] = Add(leaf, "handle", lockAt, Quaternion.identity, style).transform;
                if (i == 0) Add(leaf, "astragal", new Vector3(leafWidth, 0f, 0f), Quaternion.identity, style).transform.localScale = new Vector3(1f, stretchY, 1f);
                leaves[i] = leaf;
                if (!blocks) continue;
                var box = leaf.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(leafWidth * 0.5f, k_LeafHeight * 0.5f, 0f);
                box.size = new Vector3(leafWidth, k_LeafHeight, 0.06f);
                var obstacle = leaf.gameObject.AddComponent<NavMeshObstacle>(); // zombies stop at a closed door
                obstacle.carving = true;
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = box.center;
                obstacle.size = box.size;
            }
        }

        /// <summary>A small item or locker part standing on its base, front facing -z, without a collider.</summary>
        public static GameObject Item(string id)
        {
            var root = new GameObject(id);
            Add(root.transform, id, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), DoorStyle.Service); // models face +z after import
            return root;
        }

        static int Opening(float width)
        {
            int cm = Mathf.RoundToInt(width * 100f);
            if (cm != 150 && cm != 160 && cm != 200) throw new System.ArgumentException($"[HardwareKit] No leaves for a {cm} cm opening (add it to blender_hardware.py)");
            return cm;
        }

        static float LeafWidth(float opening) => (opening - 2f * k_Jamb - 0.01f) * 0.5f;

        static GameObject Add(Transform parent, string part, Vector3 position, Quaternion rotation, DoorStyle style)
        {
            s_Manifest ??= JsonUtility.FromJson<Manifest>(File.ReadAllText(k_Folder + "/hardware.json"));
            Part info = s_Manifest.parts.First(p => p.name == part);
            var go = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.GetComponent<MeshFilter>().sharedMesh = InteriorProps.ModelMesh($"{k_Folder}/{part}.fbx");
            go.GetComponent<MeshRenderer>().sharedMaterials = info.slots.Select(s => Finish(s, style)).ToArray();
            return go;
        }

        static Material Finish(string slot, DoorStyle style)
        {
            switch (slot)
            {
                case "wood":
                    return style == DoorStyle.Walnut
                        ? BuildingMaterials.Textured("M_Hw_DoorWalnut", "american_walnut_veneer", new Color(0.86f, 0.56f, 0.36f), 1.2f, 0.5f, 2048)
                        : BuildingMaterials.Plain("M_Hw_DoorPaint", new Color(0.62f, 0.66f, 0.66f), 0.42f);
                case "metal": return BuildingMaterials.Plain("M_Hw_SatinNickel", new Color(0.72f, 0.69f, 0.64f), 0.74f, 1f);
                case "glass": return BuildingMaterials.Glass;
                case "steel": return BuildingMaterials.Plain("M_Hw_PaintedSteel", new Color(0.27f, 0.32f, 0.33f), 0.45f, 0.2f);
                case "red": return BuildingMaterials.Plain("M_Hw_Red", new Color(0.62f, 0.07f, 0.05f), 0.5f);
                case "yellow": return BuildingMaterials.Plain("M_Hw_Yellow", new Color(0.88f, 0.62f, 0.08f), 0.35f);
                case "white": return BuildingMaterials.Plain("M_Hw_White", new Color(0.9f, 0.9f, 0.87f), 0.45f);
                case "screen": return BuildingMaterials.Plain("M_Hw_Screen", new Color(0.03f, 0.04f, 0.06f), 0.92f);
                default: return BuildingMaterials.Plain("M_Hw_Black", new Color(0.035f, 0.035f, 0.04f), 0.35f);
            }
        }
    }
}
