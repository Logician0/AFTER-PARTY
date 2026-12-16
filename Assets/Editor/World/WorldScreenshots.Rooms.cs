using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    public static partial class WorldScreenshots
    {
        /// <summary>
        /// Furnishes one building of each kind in an empty scene and pictures its rooms (docs/screenshots/room_*.png), to see a
        /// change to the furniture without building the island (D-161). <c>-only House,Shop</c> takes some of them;
        /// <c>-props atm,fridge</c> pictures single models side by side instead (room_props.png).
        /// </summary>
        public static void CaptureRooms()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int props = System.Array.IndexOf(args, "-props");
            if (props >= 0 && props + 1 < args.Length) { LineUp(args[props + 1].Split(',')); return; }
            int at = System.Array.IndexOf(args, "-only");
            string[] only = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            (string name, RoomKind kind, float width, float depth, SignArt.Style style)[] rooms =
            {
                ("House", RoomKind.House, 13f, 11f, SignArt.Style.Grocery), ("Grocery", RoomKind.Shop, 18f, 12f, SignArt.Style.Grocery),
                ("Fashion", RoomKind.Shop, 16f, 12f, SignArt.Style.Fashion), ("Ward", RoomKind.Ward, 20f, 14f, SignArt.Style.Grocery),
                ("Casino", RoomKind.Casino, 18f, 14f, SignArt.Style.Grocery), ("Barracks", RoomKind.Barracks, 14f, 10f, SignArt.Style.Grocery),
                ("Hall", RoomKind.Hall, 14f, 18f, SignArt.Style.Grocery), ("Storage", RoomKind.Storage, 18f, 14f, SignArt.Style.Grocery),
                ("Office", RoomKind.Office, 16f, 12f, SignArt.Style.Grocery), ("Hotel", RoomKind.Hotel, 16f, 12f, SignArt.Style.Grocery),
            };
            int shots = 0;
            foreach ((string name, RoomKind kind, float width, float depth, SignArt.Style style) in rooms)
            {
                if (only != null && !only.Contains(name)) continue;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.5f);
                RenderSettings.fog = false;
                Furniture.ShopStyle = style;
                var kit = new BuildingKit();
                var f = new BuildingKit.Facade
                {
                    Wall = BuildingMaterials.Stucco, Frame = BuildingMaterials.Trim, Glass = BuildingMaterials.Glass, Door = BuildingMaterials.Door,
                    Floors = 1, FloorHeight = 3.4f, Spacing = 3f, WindowWidth = 1.3f, WindowHeight = 1.6f, Sill = 0.9f, Depth = 0.22f,
                    GroundDoor = true, Inside = Furniture.WallFinish(kind), Floor = Furniture.FloorFinish(kind),
                };
                Interior interior = kit.Block(width, depth, f, BuildingKit.Roof.Flat, BuildingMaterials.RoofFlat);
                List<Vector3> doorways = Furniture.Furnish(kit, interior, kind, new System.Random(7));
                var building = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                building.GetComponent<MeshFilter>().sharedMesh = kit.ToMesh(name, out Material[] materials);
                building.GetComponent<MeshRenderer>().sharedMaterials = materials;
                kit.PlaceProps(building.transform);

                Rect r = interior.Room;
                for (float x = r.xMin + 2f; x < r.xMax; x += 4f)
                for (float z = r.yMin + 2f; z < r.yMax; z += 4f)
                {
                    var lamp = new GameObject("Lamp").AddComponent<Light>();
                    lamp.transform.position = new Vector3(x, 2.7f, z);
                    lamp.type = LightType.Point;
                    lamp.range = 7f;
                    lamp.intensity = 4f;
                    lamp.color = new Color(1f, 0.95f, 0.87f);
                    lamp.shadows = LightShadows.Soft;
                }
                float back = doorways.Count > 0 ? doorways[0].z : r.yMax;
                void View(string view, Vector3 eye, Vector3 target) { Shot($"room_{name.ToLowerInvariant()}_{view}", eye, Quaternion.LookRotation(target - eye), 75f); shots++; }
                View("a", new Vector3(r.xMin + 0.5f, 1.75f, r.yMin + 0.5f), new Vector3(r.xMax - 1f, 0.9f, back - 1f));
                View("b", new Vector3(r.xMax - 0.5f, 1.75f, back - 0.5f), new Vector3(r.xMin + 1f, 0.9f, r.yMin + 1f));
                for (int i = 0; i < Mathf.Min(doorways.Count, 2); i++)
                    View("back" + i, doorways[i] + new Vector3(0f, 1.7f, -0.1f), doorways[i] + new Vector3(0f, 0.9f, 2.5f));
            }
            Debug.Log($"[WorldScreenshots] Wrote {shots} room shots to {k_Folder}");
        }

        /// <summary>Models in a row on a grey floor, seen from the front.</summary>
        static void LineUp(string[] ids)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.5f);
            RenderSettings.fog = false;
            var kit = new BuildingKit();
            float x = 0f;
            foreach (string id in ids)
            {
                float half = InteriorProps.Size(id).x * 0.5f;
                kit.Prop(id, new Vector3(x + half, 0f, 0f), 15f);
                x += half * 2f + 0.5f;
            }
            kit.Box(BuildingMaterials.Trim, new Vector3(x * 0.5f, -0.1f, 0f), new Vector3(x + 8f, 0.1f, 12f));
            var floor = new GameObject("Floor", typeof(MeshFilter), typeof(MeshRenderer));
            floor.GetComponent<MeshFilter>().sharedMesh = kit.ToMesh("Floor", out Material[] materials);
            floor.GetComponent<MeshRenderer>().sharedMaterials = materials;
            kit.PlaceProps(floor.transform);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, 25f, 0f);
            var eye = new Vector3(x * 0.5f, 1.6f, -x * 0.65f - 1.2f);
            for (int i = 0; i < 2; i++) // in the first frame after loading, models can wear each other's textures
                Shot("room_props", eye, Quaternion.LookRotation(new Vector3(x * 0.5f, 1f, 0f) - eye), 50f);
            Debug.Log("[WorldScreenshots] Wrote the line up of " + string.Join(", ", ids));
        }
    }
}
