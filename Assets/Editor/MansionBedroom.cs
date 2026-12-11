using Game.EditorTools.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// The Crown Mansion master bedroom where the player wakes up (D-132): a modern suite in the style of a five
    /// star hotel room, 5.6 by 6 m with a 3 m ceiling, entered through a door in the foyer's west wall.
    /// Oak floor, warm plaster walls, a walnut feature wall behind an upholstered king bed, bedside pendants, a
    /// floating credenza, a lounge chair by a tall window with sheer and blackout curtains, a wool rug, a tray
    /// ceiling with cove light and downlights, and two contemporary canvases (tools/art/paint_mansion.py).
    /// Furniture is Poly Haven CC0 (InteriorProps); the shell, bed and canvases are built here with metre scaled
    /// UVs so finishes keep their real size. Mansion local coordinates: x -5.6..0, z 0..6.
    /// </summary>
    public static class MansionBedroom
    {
        public const float k_X0 = -5.6f, k_X1 = 0f, k_Z0 = 0f, k_Z1 = 6f, k_Height = 3f;
        /// <summary>Door in the foyer's west wall (z range, mansion local).</summary>
        public const float k_DoorFrom = 2f, k_DoorTo = 3.6f, k_DoorHeight = 2.4f;
        /// <summary>Where the player wakes: beside the bed, facing into the room.</summary>
        public static readonly Vector3 k_WakePosition = new Vector3(-3.75f, 0.1f, 1.7f);
        public const float k_WakeYaw = 50f;

        const float k_Wall = 0.3f;
        const float k_Face = 0.15f;                       // inner wall face offset from the wall centre line
        const float k_WinFrom = -4.5f, k_WinTo = -1.3f;   // window in the south wall (x)
        const float k_Sill = 0.45f, k_Head = 2.6f;
        const float k_BedZ = 3.45f;                       // bed centre line (z)

        static Material s_Floor, s_Wall, s_Ceiling, s_Walnut, s_Groove, s_Leather, s_Linen, s_Throw, s_Sheer, s_Drape,
            s_Bronze, s_Glass, s_Glow, s_Cove, s_Rug, s_ArtField, s_ArtArcs;

        // inner faces: walls are centred on x0, x1, z0, z1
        static float N => k_Z1 - k_Face;
        static float S => k_Z0 + k_Face;
        static float W => k_X0 + k_Face;
        static float E => k_X1 - k_Face;

        public static void Build(Transform mansion)
        {
            Materials();
            Transform room = new GameObject("Master Bedroom (wake up)").transform;
            room.SetParent(mansion, false);
            Shell(room);
            FeatureWall(room);
            Bed(room);
            Window(room);
            Decor(room);
            Lights(room);
        }

        static void Materials()
        {
            const string m = "M_Hotel_";
            s_Floor = BuildingMaterials.Textured(m + "OakFloor", "laminate_floor_02", new Color(1f, 0.95f, 0.88f), 2.2f, 0.4f, 2048);
            s_Wall = BuildingMaterials.Textured(m + "Plaster", "painted_plaster_wall", new Color(0.93f, 0.89f, 0.83f), 3f, 0.08f);
            s_Ceiling = BuildingMaterials.Plain(m + "Ceiling", new Color(0.96f, 0.94f, 0.9f), 0.05f); // smooth painted, no texture
            s_Walnut = BuildingMaterials.Textured(m + "Walnut", "american_walnut_veneer", Color.white, 1.2f, 0.45f, 2048);
            s_Groove = BuildingMaterials.Plain(m + "Groove", new Color(0.06f, 0.04f, 0.03f), 0.1f);
            s_Leather = BuildingMaterials.Textured(m + "Headboard", "leather_white", new Color(0.72f, 0.64f, 0.56f), 0.6f, 0.3f, 2048);
            s_Linen = BuildingMaterials.Plain(m + "Linen", new Color(0.95f, 0.94f, 0.91f), 0.1f);
            s_Throw = BuildingMaterials.Textured(m + "Throw", "velour_velvet", new Color(0.3f, 0.36f, 0.38f), 0.6f, 0.25f, 2048);
            s_Drape = BuildingMaterials.Textured(m + "Drape", "velour_velvet", new Color(0.5f, 0.45f, 0.4f), 0.8f, 0.2f, 2048);
            s_Sheer = BuildingMaterials.Plain(m + "Sheer", new Color(0.97f, 0.95f, 0.9f, 0.55f), 0.1f);
            s_Sheer.SetFloat("_Surface", 1f);
            s_Sheer.SetOverrideTag("RenderType", "Transparent");
            s_Sheer.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            s_Sheer.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            s_Sheer.SetInt("_ZWrite", 0);
            s_Sheer.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            s_Sheer.renderQueue = (int)RenderQueue.Transparent;
            s_Bronze = BuildingMaterials.Plain(m + "Bronze", new Color(0.24f, 0.19f, 0.14f), 0.6f, 0.8f);
            s_Glass = BuildingMaterials.Glass;
            s_Glow = Emissive(m + "Globe", new Color(1f, 0.9f, 0.75f), new Color(2.4f, 1.6f, 0.9f));
            s_Cove = Emissive(m + "Cove", new Color(1f, 0.92f, 0.8f), new Color(1.6f, 1.15f, 0.7f));
            s_Rug = Generated(m + "Rug", "Assets/_Game/Art/World/Mansion/T_WoolRug.jpg", 0.03f);
            s_ArtField = Generated(m + "Art_ColourField", "Assets/_Game/Art/World/Mansion/T_Art_ColourField.jpg", 0.15f);
            s_ArtArcs = Generated(m + "Art_Arcs", "Assets/_Game/Art/World/Mansion/T_Art_Arcs.jpg", 0.15f);
        }

        static Material Emissive(string name, Color colour, Color emission)
        {
            Material material = BuildingMaterials.Plain(name, colour, 0.5f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            return material;
        }

        /// <summary>URP Lit from a texture generated by tools/art/paint_mansion.py, shown once across a face.</summary>
        static Material Generated(string name, string texture, float smoothness)
        {
            string path = $"Assets/_Game/Art/World/Mansion/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", NatureAssets.Texture(texture, false, false, 2048));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ── Shell ────────────────────────────────────────────────────────────────

        static void Shell(Transform room)
        {
            float cx = (k_X0 + k_X1) * 0.5f, cz = (k_Z0 + k_Z1) * 0.5f, w = k_X1 - k_X0, d = k_Z1 - k_Z0;
            MBox(room, "Floor", new Vector3(cx, 0.05f, cz), new Vector3(w, 0.1f, d), s_Floor);
            MBox(room, "Ceiling", new Vector3(cx, k_Height + 0.1f, cz), new Vector3(w + 0.3f, 0.2f, d + 0.3f), s_Ceiling);
            // Tray ceiling: a 0.5 m soffit round the room, 0.2 m deep, with warm cove light along its inner edge.
            const float band = 0.5f, drop = 0.2f;
            float y = k_Height - drop * 0.5f;
            MBox(room, "Soffit_N", new Vector3(cx, y, N - band * 0.5f), new Vector3(w - 0.3f, drop, band), s_Ceiling, collider: false);
            MBox(room, "Soffit_S", new Vector3(cx, y, S + band * 0.5f), new Vector3(w - 0.3f, drop, band), s_Ceiling, collider: false);
            MBox(room, "Soffit_W", new Vector3(W + band * 0.5f, y, cz), new Vector3(band, drop, d - 0.3f - band * 2f), s_Ceiling, collider: false);
            MBox(room, "Soffit_E", new Vector3(E - band * 0.5f, y, cz), new Vector3(band, drop, d - 0.3f - band * 2f), s_Ceiling, collider: false);
            float x0 = W + band, x1 = E - band, z0 = S + band, z1 = N - band;
            float cy = k_Height - drop + 0.02f;
            MBox(room, "Cove_N", new Vector3((x0 + x1) * 0.5f, cy, z1 - 0.03f), new Vector3(x1 - x0, 0.02f, 0.04f), s_Cove, collider: false);
            MBox(room, "Cove_S", new Vector3((x0 + x1) * 0.5f, cy, z0 + 0.03f), new Vector3(x1 - x0, 0.02f, 0.04f), s_Cove, collider: false);
            MBox(room, "Cove_W", new Vector3(x0 + 0.03f, cy, (z0 + z1) * 0.5f), new Vector3(0.04f, 0.02f, z1 - z0), s_Cove, collider: false);
            MBox(room, "Cove_E", new Vector3(x1 - 0.03f, cy, (z0 + z1) * 0.5f), new Vector3(0.04f, 0.02f, z1 - z0), s_Cove, collider: false);
            // Outer walls (the foyer's west wall at x = 0 already exists and carries the door); the south wall has
            // the window opening.
            float h = k_Height;
            MBox(room, "Wall_North", new Vector3(cx - 0.075f, h * 0.5f, k_Z1), new Vector3(w + 0.15f, h, k_Wall), s_Wall);
            MBox(room, "Wall_West", new Vector3(k_X0, h * 0.5f, cz), new Vector3(k_Wall, h, d + 0.3f), s_Wall);
            MBox(room, "Wall_South_W", new Vector3((k_X0 - 0.15f + k_WinFrom) * 0.5f, h * 0.5f, k_Z0), new Vector3(k_WinFrom - k_X0 + 0.15f, h, k_Wall), s_Wall);
            MBox(room, "Wall_South_E", new Vector3((k_WinTo + k_X1) * 0.5f, h * 0.5f, k_Z0), new Vector3(k_X1 - k_WinTo, h, k_Wall), s_Wall);
            float win = k_WinTo - k_WinFrom, wc = (k_WinFrom + k_WinTo) * 0.5f;
            MBox(room, "Wall_South_Sill", new Vector3(wc, k_Sill * 0.5f, k_Z0), new Vector3(win, k_Sill, k_Wall), s_Wall);
            MBox(room, "Wall_South_Head", new Vector3(wc, (k_Head + h) * 0.5f, k_Z0), new Vector3(win, h - k_Head, k_Wall), s_Wall);
            // The foyer wall gets the room's plaster round the door.
            MBox(room, "Plaster_E1", new Vector3(E - 0.01f, h * 0.5f, (S + k_DoorFrom) * 0.5f), new Vector3(0.02f, h, k_DoorFrom - S), s_Wall, collider: false);
            MBox(room, "Plaster_E2", new Vector3(E - 0.01f, h * 0.5f, (k_DoorTo + N) * 0.5f), new Vector3(0.02f, h, N - k_DoorTo), s_Wall, collider: false);
            MBox(room, "Plaster_E_Lintel", new Vector3(E - 0.01f, (k_DoorHeight + h) * 0.5f, (k_DoorFrom + k_DoorTo) * 0.5f), new Vector3(0.02f, h - k_DoorHeight, k_DoorTo - k_DoorFrom), s_Wall, collider: false);
            // Slim walnut skirting and a walnut door casing on the foyer side.
            MBox(room, "Skirting_N", new Vector3(cx, 0.14f, N - 0.01f), new Vector3(w - 0.3f, 0.08f, 0.02f), s_Walnut, collider: false);
            MBox(room, "Skirting_S", new Vector3(cx, 0.14f, S + 0.01f), new Vector3(w - 0.3f, 0.08f, 0.02f), s_Walnut, collider: false);
            MBox(room, "Skirting_E1", new Vector3(E - 0.03f, 0.14f, (S + k_DoorFrom) * 0.5f), new Vector3(0.02f, 0.08f, k_DoorFrom - S), s_Walnut, collider: false);
            MBox(room, "Skirting_E2", new Vector3(E - 0.03f, 0.14f, (k_DoorTo + N) * 0.5f), new Vector3(0.02f, 0.08f, N - k_DoorTo), s_Walnut, collider: false);
            float mid = (k_DoorFrom + k_DoorTo) * 0.5f, span = k_DoorTo - k_DoorFrom + 0.16f;
            MBox(room, "Door_Casing_Top", new Vector3(E - 0.035f, k_DoorHeight + 0.04f, mid), new Vector3(0.03f, 0.08f, span), s_Walnut, collider: false);
            MBox(room, "Door_Casing_A", new Vector3(E - 0.035f, k_DoorHeight * 0.5f, k_DoorFrom - 0.04f), new Vector3(0.03f, k_DoorHeight, 0.08f), s_Walnut, collider: false);
            MBox(room, "Door_Casing_B", new Vector3(E - 0.035f, k_DoorHeight * 0.5f, k_DoorTo + 0.04f), new Vector3(0.03f, k_DoorHeight, 0.08f), s_Walnut, collider: false);
        }

        /// <summary>Walnut panelling floor to soffit behind the bed, with fine vertical grooves.</summary>
        static void FeatureWall(Transform room)
        {
            const float from = 1.1f, to = 5.8f;
            float top = k_Height - 0.2f;
            MBox(room, "Feature_Walnut", new Vector3(W + 0.02f, top * 0.5f + 0.05f, (from + to) * 0.5f), new Vector3(0.04f, top - 0.1f, to - from), s_Walnut, collider: false);
            for (float z = from + 0.3f; z < to - 0.1f; z += 0.3f)
                MBox(room, "Feature_Groove", new Vector3(W + 0.041f, top * 0.5f + 0.05f, z), new Vector3(0.004f, top - 0.1f, 0.012f), s_Groove, collider: false);
            // A hidden warm strip washing down the panelling from the soffit.
            MBox(room, "Feature_Wash", new Vector3(W + 0.08f, top - 0.01f, (from + to) * 0.5f), new Vector3(0.03f, 0.015f, to - from), s_Cove, collider: false);
        }

        // ── Bed ──────────────────────────────────────────────────────────────────

        static void Bed(Transform room)
        {
            Transform bed = new GameObject("King Bed").transform;
            bed.SetParent(room, false);
            float x0 = W + 0.12f, x1 = x0 + 2.12f, half = 0.98f, z = k_BedZ;
            float xc = (x0 + x1) * 0.5f, len = x1 - x0;
            // Floating platform: a recessed plinth under a walnut base.
            MBox(bed, "Plinth", new Vector3(xc, 0.1f, z), new Vector3(len - 0.3f, 0.1f, half * 2f - 0.3f), s_Groove);
            MBox(bed, "Base", new Vector3(xc, 0.25f, z), new Vector3(len, 0.2f, half * 2f), s_Walnut);
            MBox(bed, "Mattress", new Vector3(xc + 0.02f, 0.47f, z), new Vector3(len - 0.06f, 0.24f, half * 2f - 0.06f), s_Linen, collider: false);
            MBox(bed, "Duvet", new Vector3(x1 - 0.78f, 0.61f, z), new Vector3(1.58f, 0.06f, half * 2f + 0.02f), s_Linen, collider: false);
            MBox(bed, "Duvet_Turn", new Vector3(x1 - 1.52f, 0.645f, z), new Vector3(0.14f, 0.06f, half * 2f), s_Linen, collider: false);
            MBox(bed, "Runner", new Vector3(x1 - 0.42f, 0.65f, z), new Vector3(0.5f, 0.025f, half * 2f + 0.08f), s_Throw, collider: false);
            foreach (float side in new[] { -1f, 1f })
            {
                MBox(bed, "Duvet_Drop", new Vector3(x1 - 0.78f, 0.47f, z + side * (half + 0.015f)), new Vector3(1.58f, 0.3f, 0.03f), s_Linen, collider: false);
                MBox(bed, "Runner_Drop", new Vector3(x1 - 0.42f, 0.52f, z + side * (half + 0.045f)), new Vector3(0.5f, 0.25f, 0.02f), s_Throw, collider: false);
                MBox(bed, "Pillow_Back", new Vector3(x0 + 0.2f, 0.72f, z + side * 0.46f), new Vector3(0.18f, 0.48f, 0.82f), s_Linen, collider: false);
                MBox(bed, "Pillow", new Vector3(x0 + 0.42f, 0.66f, z + side * 0.46f), new Vector3(0.42f, 0.16f, 0.76f), s_Linen, collider: false);
            }
            Place(bed, "throw_pillows_01", new Vector3(x0 + 0.62f, 0.56f, z), -90f);
            // Upholstered headboard wider than the bed, nightstands tucked under its wings.
            MBox(bed, "Headboard", new Vector3(W + 0.1f, 0.85f, z), new Vector3(0.1f, 1.2f, 3.5f), s_Leather);
            for (float zz = z - 1.75f + 0.35f; zz < z + 1.74f; zz += 0.35f)
                MBox(bed, "Headboard_Seam", new Vector3(W + 0.151f, 0.85f, zz), new Vector3(0.004f, 1.2f, 0.01f), s_Groove, collider: false);
            MBox(bed, "Headboard_Ledge", new Vector3(W + 0.1f, 1.47f, z), new Vector3(0.14f, 0.04f, 3.54f), s_Walnut, collider: false);
        }

        // ── Window ───────────────────────────────────────────────────────────────

        static void Window(Transform room)
        {
            Transform win = new GameObject("Window").transform;
            win.SetParent(room, false);
            float wc = (k_WinFrom + k_WinTo) * 0.5f, width = k_WinTo - k_WinFrom, hc = (k_Sill + k_Head) * 0.5f, height = k_Head - k_Sill;
            MBox(win, "Glass", new Vector3(wc, hc, k_Z0), new Vector3(width, height, 0.02f), s_Glass);
            foreach (float x in new[] { k_WinFrom + 0.03f, wc, k_WinTo - 0.03f })
                MBox(win, "Mullion", new Vector3(x, hc, k_Z0), new Vector3(0.06f, height, 0.08f), s_Bronze, collider: false);
            MBox(win, "Frame_Top", new Vector3(wc, k_Head - 0.03f, k_Z0), new Vector3(width, 0.06f, 0.08f), s_Bronze, collider: false);
            MBox(win, "Frame_Sill", new Vector3(wc, k_Sill + 0.03f, k_Z0 + 0.05f), new Vector3(width + 0.1f, 0.05f, 0.24f), s_Walnut, collider: false);
            // Curtain pocket in the soffit; full height sheers across, blackout drapes gathered at the sides.
            float track = k_Height - 0.22f, cz = S + 0.16f, drop = track - 0.12f;
            MBox(win, "Sheer", new Vector3(wc, 0.12f + drop * 0.5f, cz - 0.05f), new Vector3(width + 0.4f, drop, 0.01f), s_Sheer, collider: false);
            for (float x = k_WinFrom - 0.2f + 0.1f; x < k_WinTo + 0.2f; x += 0.2f)
                MBox(win, "Sheer_Fold", new Vector3(x, 0.12f + drop * 0.5f, cz - 0.04f), new Vector3(0.05f, drop, 0.02f), s_Sheer, collider: false);
            foreach (float x in new[] { k_WinFrom - 0.45f, k_WinTo + 0.45f })
            {
                MBox(win, "Drape", new Vector3(x, 0.1f + drop * 0.5f, cz + 0.06f), new Vector3(0.6f, drop, 0.1f), s_Drape, collider: false);
                for (int i = -1; i <= 1; i++)
                    MBox(win, "Drape_Fold", new Vector3(x + i * 0.18f, 0.1f + drop * 0.5f, cz + 0.12f), new Vector3(0.08f, drop, 0.04f), s_Drape, collider: false);
            }
        }

        // ── Decor ────────────────────────────────────────────────────────────────

        static void Decor(Transform room)
        {
            Transform d = new GameObject("Decor").transform;
            d.SetParent(room, false);
            MBoxUnit(d, "Wool Rug", new Vector3(-3.55f, 0.105f, k_BedZ), new Vector3(3.2f, 0.012f, 2.9f), s_Rug);

            // Bed wall: nightstands, bedside pendants (lights in Lights), the colour field canvas over the headboard.
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 stand = Place(d, "side_table_01", new Vector3(W + 0.42f, 0f, k_BedZ + side * 1.42f), -90f);
                float top = InteriorProps.Size("side_table_01").y;
                Place(d, side < 0 ? "ceramic_vase_03" : "wooden_bowl_01", stand + new Vector3(0.05f, top, side * 0.08f), 0f);
                if (side > 0) Place(d, "standing_picture_frame_02", stand + new Vector3(-0.08f, top, -0.1f), -110f);
                Vector3 globe = new Vector3(W + 0.45f, 1.3f, k_BedZ + side * 1.42f);
                Cylinder(d, "Pendant_Cable", new Vector3(globe.x, (globe.y + k_Height) * 0.5f, globe.z), 0.004f, k_Height - globe.y, s_Groove, collider: false);
                Sphere(d, "Pendant_Globe", globe, 0.2f, s_Glow);
                Cylinder(d, "Pendant_Cap", globe + Vector3.up * 0.1f, 0.035f, 0.05f, s_Bronze, collider: false);
            }
            Canvas(d, "Colour Field", 'W', k_BedZ, 2.12f, 1.5f, 0.95f, s_ArtField);

            // North wall: a long walnut credenza with ceramics, the arcs canvas above it, a plant in the corner.
            Vector3 credenza = Against(d, "modern_wooden_cabinet", 'N', -2.75f, out_: 0.02f);
            float ct = InteriorProps.Size("modern_wooden_cabinet").y;
            Place(d, "ceramic_vase_01", credenza + new Vector3(-0.85f, ct, 0f), 0f);
            Place(d, "brass_vase_02", credenza + new Vector3(-0.62f, ct, 0.06f), 0f);
            Place(d, "wooden_bowl_01", credenza + new Vector3(0.75f, ct, 0f), 0f);
            Canvas(d, "Arcs", 'N', -2.75f, 1.75f, 0.78f, 1.04f, s_ArtArcs);
            Place(d, "potted_plant_02", new Vector3(E - 0.45f, 0f, N - 0.45f), 0f);

            // Window corner: lounge chair angled to the room, side table with a reading lamp, a plant.
            Place(d, "mid_century_lounge_chair", new Vector3(-0.95f, 0f, 1.05f), 140f);
            Vector3 reading = Place(d, "side_table_01", new Vector3(-0.42f, 0f, 1.95f), 90f);
            Place(d, "desk_lamp_arm_01", reading + new Vector3(0f, InteriorProps.Size("side_table_01").y, 0f), 200f);
            Place(d, "potted_plant_04", new Vector3(W + 0.35f, 0f, S + 0.4f), 0f);
            Place(d, "Ottoman_01", new Vector3(-2.95f, 0f, k_BedZ), 90f);
        }

        /// <summary>Canvas in a slim walnut float frame, centred on a wall at `along`, centre height y.</summary>
        static void Canvas(Transform parent, string name, char wall, float along, float y, float width, float height, Material art)
        {
            Vector3 inward = wall switch { 'N' => Vector3.back, 'S' => Vector3.forward, 'W' => Vector3.right, _ => Vector3.left };
            Vector3 face = wall switch
            {
                'N' => new Vector3(along, y, N), 'S' => new Vector3(along, y, S), 'W' => new Vector3(W + 0.05f, y, along), _ => new Vector3(E, y, along),
            };
            Quaternion rot = Quaternion.LookRotation(-inward); // the cube's -z face looks into the room
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = name + " Frame";
            frame.transform.SetParent(parent, false);
            frame.transform.SetLocalPositionAndRotation(face + inward * 0.03f, rot);
            frame.transform.localScale = new Vector3(width + 0.07f, height + 0.07f, 0.05f);
            Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.GetComponent<Renderer>().sharedMaterial = s_Groove;
            var canvas = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canvas.name = name;
            canvas.transform.SetParent(parent, false);
            canvas.transform.SetLocalPositionAndRotation(face + inward * 0.04f, rot);
            canvas.transform.localScale = new Vector3(width, height, 0.05f);
            Object.DestroyImmediate(canvas.GetComponent<Collider>());
            canvas.GetComponent<Renderer>().sharedMaterial = art;
            PointLight(parent, name + " Art Light", face + inward * 0.9f + Vector3.up * (height * 0.5f + 0.35f), new Color(1f, 0.88f, 0.72f), 0.7f, 2.2f, LightShadows.None);
        }

        static void Lights(Transform room)
        {
            PointLight(room, "Room Fill", new Vector3(-2.7f, 2.55f, 3.1f), new Color(1f, 0.84f, 0.66f), 2.2f, 8f, LightShadows.Soft);
            PointLight(room, "Cove Glow", new Vector3(-2.7f, 2.78f, 3.1f), new Color(1f, 0.86f, 0.68f), 2f, 6f, LightShadows.None);
            foreach (float side in new[] { -1f, 1f })
                PointLight(room, "Bedside Pendant", new Vector3(W + 0.45f, 1.25f, k_BedZ + side * 1.42f), new Color(1f, 0.72f, 0.45f), 1.1f, 2.8f, LightShadows.None);
            PointLight(room, "Reading Lamp", new Vector3(-0.55f, 1.25f, 1.75f), new Color(1f, 0.74f, 0.48f), 0.9f, 2.5f, LightShadows.None);
            // Recessed downlights in the soffit.
            foreach (Vector3 p in new[] { new Vector3(-2.75f, 0f, N - 0.25f), new Vector3(-0.5f, 0f, 4.6f), new Vector3(-0.5f, 0f, 1.2f), new Vector3(-4.4f, 0f, S + 0.25f) })
            {
                Cylinder(room, "Downlight", new Vector3(p.x, k_Height - 0.201f, p.z), 0.045f, 0.004f, s_Glow, collider: false);
                var spot = PointLight(room, "Downlight Beam", new Vector3(p.x, k_Height - 0.25f, p.z), new Color(1f, 0.86f, 0.7f), 2.4f, 4f, LightShadows.None);
                spot.type = LightType.Spot;
                spot.spotAngle = 70f;
                spot.innerSpotAngle = 30f;
                spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        // ── Placement helpers ────────────────────────────────────────────────────

        static Vector3 Place(Transform parent, string id, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(id), parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return position;
        }

        /// <summary>Floor piece with its back against a wall (W, E, N, S), centred at `along`.</summary>
        static Vector3 Against(Transform parent, string id, char wall, float along, float out_ = 0.06f, float yawOffset = 0f)
        {
            Vector3 size = InteriorProps.Size(id);
            float off = out_ + size.z * 0.5f;
            (Vector3 pos, float yaw) = wall switch
            {
                'N' => (new Vector3(along, 0f, N - off), 0f),
                'S' => (new Vector3(along, 0f, S + off), 180f),
                'W' => (new Vector3(W + off, 0f, along), -90f),
                _ => (new Vector3(E - off, 0f, along), 90f),
            };
            return Place(parent, id, pos, yaw + yawOffset);
        }

        static Light PointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range, LightShadows shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            return light;
        }

        // ── Geometry ─────────────────────────────────────────────────────────────

        /// <summary>Box with UVs in metres (finishes keep their real size across boxes), optional collider.</summary>
        static GameObject MBox(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool collider = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.GetComponent<MeshFilter>().sharedMesh = MetricBox(centre, size);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>Box whose top shows the whole texture once (rugs).</summary>
        static void MBoxUnit(Transform parent, string name, Vector3 centre, Vector3 size, Material m)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = centre;
            box.transform.localScale = size;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic);
        }

        static void Cylinder(Transform parent, string name, Vector3 centre, float radius, float height, Material m, bool collider = true)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = name;
            c.transform.SetParent(parent, false);
            c.transform.localPosition = centre;
            c.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            if (!collider) Object.DestroyImmediate(c.GetComponent<Collider>());
            c.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
        }

        static void Sphere(Transform parent, string name, Vector3 centre, float diameter, Material m)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            s.transform.SetParent(parent, false);
            s.transform.localPosition = centre;
            s.transform.localScale = Vector3.one * diameter;
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.GetComponent<Renderer>().sharedMaterial = m;
        }

        static Mesh MetricBox(Vector3 centre, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            var normals = new System.Collections.Generic.List<Vector3>();
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
            {
                Vector3 n0 = axes[a], u = axes[(a + 1) % 3], v = axes[(a + 2) % 3];
                if (a == 1) { u = Vector3.right; v = Vector3.forward; }      // floors and ceilings: x, z
                else if (a == 0) { u = Vector3.forward; v = Vector3.up; }   // walls along z: z, y
                else { u = Vector3.right; v = Vector3.up; }                 // walls along x: x, y
                foreach (float sign in new[] { 1f, -1f })
                {
                    Vector3 n = n0 * sign;
                    float hu = Vector3.Dot(h, u), hv = Vector3.Dot(h, v), hn = Vector3.Dot(h, n0);
                    int start = verts.Count;
                    Vector3[] corners =
                    {
                        n * hn - u * hu - v * hv, n * hn + u * hu - v * hv, n * hn + u * hu + v * hv, n * hn - u * hu + v * hv,
                    };
                    foreach (Vector3 p in corners)
                    {
                        verts.Add(p);
                        normals.Add(n);
                        Vector3 w = centre + p;
                        uvs.Add(new Vector2(Vector3.Dot(w, u) * (a == 0 ? -sign : sign), Vector3.Dot(w, v)));
                    }
                    bool facing = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), n) > 0f;
                    if (facing) tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                    else tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                }
            }
            var mesh = new Mesh { name = "MetricBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
