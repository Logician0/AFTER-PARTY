using System.IO;
using Game.EditorTools.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// Real models and finishes in place of the mansion's grey boxes (D-153): gameplay objects keep their colliders and
    /// components, and wear a model from InteriorProps (Poly Haven) or HardwareKit.
    /// </summary>
    public static partial class MansionSliceBuilder
    {
        const string k_ViewFolder = "Assets/_Game/Art/Items/Views";
        const float k_FloorTop = 0.1f;
        const float k_MinAim = 0.16f; // small items get at least this much to aim at

        static Material s_Marble, s_Concrete, s_Steel, s_Asphalt, s_White, s_Shutter, s_Leather;

        /// <summary>Finishes of the house: plaster, parquet, walnut, marble and the plain service materials.</summary>
        static void CreateFinishes()
        {
            s_Wall = BuildingMaterials.Textured("M_Hotel_Plaster", "painted_plaster_wall", new Color(0.93f, 0.89f, 0.83f), 3f, 0.08f);
            s_Floor = BuildingMaterials.Textured("M_Mansion_Parquet", "herringbone_parquet", new Color(0.92f, 0.84f, 0.76f), 2f, 0.5f, 2048);
            s_Prop = BuildingMaterials.Textured("M_Hotel_Walnut", "american_walnut_veneer", Color.white, 1.2f, 0.45f, 2048);
            s_Marble = BuildingMaterials.Textured("M_Mansion_Marble", "marble_tiles", Color.white, 2f, 0.75f, 2048);
            s_Concrete = BuildingMaterials.Textured("M_Mansion_Concrete", "worn_concrete_floor", new Color(0.85f, 0.86f, 0.87f), 3f, 0.25f);
            s_Steel = BuildingMaterials.Plain("M_Hw_PaintedSteel", new Color(0.27f, 0.32f, 0.33f), 0.45f, 0.2f);
            s_White = BuildingMaterials.Plain("M_B_WhitePaint", new Color(0.95f, 0.95f, 0.93f), 0.3f);
            s_Shutter = BuildingMaterials.Textured("M_B_Corrugated", "corrugated_iron_02", new Color(0.9f, 0.92f, 0.95f), 2.5f, 0.35f);
            s_Asphalt = BuildingMaterials.Textured("M_Mansion_Drive", "concrete_wall_008", new Color(0.42f, 0.42f, 0.44f), 4f, 0.12f);
            s_Leather = BuildingMaterials.Textured("M_Mansion_Seat", "velour_velvet", new Color(0.42f, 0.3f, 0.22f), 0.8f, 0.25f, 2048);
        }

        static GameObject Prop(Transform parent, string id, Vector3 position, float yaw = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(id), parent);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        /// <summary>Dresses a box in a model from the prop library; see Dress.</summary>
        static void Look(GameObject box, string prop, Quaternion? turn = null, float width = 0f)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(prop));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Dress(box, model, turn ?? Quaternion.identity, width);
        }

        /// <summary>
        /// Takes a scaled box out of sight and stands a model in it: base on the box's foot, centred. The box's collider stays
        /// (never smaller than k_MinAim), the model has none. Width scales the model's longest side when given.
        /// </summary>
        static void Dress(GameObject box, GameObject model, Quaternion turn, float width = 0f)
        {
            Vector3 size = box.transform.localScale, foot = box.transform.position - Vector3.up * (size.y * 0.5f);
            box.transform.localScale = Vector3.one;
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            if (box.TryGetComponent(out BoxCollider collider))
            {
                collider.size = Vector3.Max(size, Vector3.one * k_MinAim);
                collider.center = Vector3.up * ((collider.size.y - size.y) * 0.5f);
            }
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Transform t in model.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            model.name = "Model";
            model.transform.SetPositionAndRotation(Vector3.zero, turn);
            Bounds bounds = WorldBounds(model);
            if (width > 0f)
            {
                model.transform.localScale *= width / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                bounds = WorldBounds(model);
            }
            model.transform.position = foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.SetParent(box.transform, true);
        }

        static Bounds WorldBounds(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        /// <summary>A faint warm glint so a part can be found in a dark room.</summary>
        static void Glint(GameObject item)
        {
            var light = new GameObject("Glint").AddComponent<Light>();
            light.transform.SetParent(item.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            light.type = LightType.Point;
            light.range = 1.3f;
            light.intensity = 0.5f;
            light.color = new Color(1f, 0.85f, 0.6f);
            light.shadows = LightShadows.None;
        }

        /// <summary>Cupboards with a toe kick, door lines and an overhanging top. Centre and size are the whole piece's.</summary>
        static void Counter(Transform parent, string name, Vector3 centre, Vector3 size, Material body, Material top)
        {
            const float slab = 0.04f, kick = 0.1f;
            float foot = centre.y - size.y * 0.5f + k_FloorTop, head = centre.y + size.y * 0.5f; // tops stay where items lie on them
            bool alongX = size.x >= size.z;
            GameObject whole = Box(parent, name, new Vector3(centre.x, (foot + kick + head - slab) * 0.5f, centre.z), new Vector3(size.x, head - slab - foot - kick, size.z), body);
            Box(parent, name + "_Kick", new Vector3(centre.x, foot + kick * 0.5f, centre.z), new Vector3(size.x - 0.1f, kick, size.z - 0.1f), s_Steel);
            Box(parent, name + "_Top", new Vector3(centre.x, head - slab * 0.5f, centre.z), new Vector3(size.x + 0.04f, slab, size.z + 0.04f), top);
            float length = alongX ? size.x : size.z;
            int doors = Mathf.Max(1, Mathf.RoundToInt(length / 0.6f));
            for (int i = 0; i < doors; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float at = (i + 0.5f) / doors * length - length * 0.5f, gap = length / doors;
                    Vector3 Place(float u, float y, float v) => alongX ? new Vector3(centre.x + u, y, centre.z + v) : new Vector3(centre.x + v, y, centre.z + u);
                    Vector3 Size(float u, float y, float v) => alongX ? new Vector3(u, y, v) : new Vector3(v, y, u);
                    float face = side * ((alongX ? size.z : size.x) * 0.5f + 0.008f), low = foot + kick + 0.01f, high = head - slab - 0.01f;
                    NoCollider(Box(whole.transform.parent, name + "_Door", Place(at, (low + high) * 0.5f, face), Size(gap - 0.008f, high - low, 0.018f), body));
                    NoCollider(Box(whole.transform.parent, name + "_Pull", Place(at, high - 0.06f, face + side * 0.02f), Size(0.16f, 0.012f, 0.014f), s_Steel));
                }
        }

        static GameObject NoCollider(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>The blood that has run in under the bedroom door, lying on the floor.</summary>
        static void BloodPool(GameObject zone, Vector3 centre, Vector2 size)
        {
            const string path = "Assets/_Game/Art/World/Hardware/M_BloodPool.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", NatureAssets.Texture("Assets/_Game/Art/World/Hardware/T_BloodPool.png", false, true, 1024));
            material.SetFloat("_Smoothness", 0.6f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_BlendModePreserveSpecular", 0f); // no shine where there is no blood
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Blood";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.GetComponent<Renderer>().sharedMaterial = material;
            quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            quad.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.down, Vector3.left)); // image foot at the door (+x)
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.transform.SetParent(zone.transform, true);
        }

        /// <summary>Held weapon models (first person): the barrel or blade points along +z from the hand.</summary>
        static GameObject ViewModel(string weapon, string prop, Quaternion turn, Vector3 hand, float width = 0f)
        {
            Directory.CreateDirectory(k_ViewFolder);
            var root = new GameObject("VIEW_" + weapon);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(prop), root.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            Object.DestroyImmediate(model.GetComponent<LODGroup>());
            foreach (Transform t in model.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            model.transform.localRotation = turn;
            Bounds bounds = WorldBounds(model);
            if (width > 0f)
            {
                model.transform.localScale *= width / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                bounds = WorldBounds(model);
            }
            model.transform.position = hand - new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_ViewFolder}/VIEW_{weapon}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
