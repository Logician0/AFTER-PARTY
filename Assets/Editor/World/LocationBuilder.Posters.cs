using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>Posters on outside walls, hoardings on streets and roofs, banners over and beside streets (D-150).</summary>
    public static partial class LocationBuilder
    {
        static int s_Prints;

        static int NextPrint() => WorldBuilder.StableHash("print" + ++s_Prints) & 0xFFFFF;

        /// <summary>Paper posters pasted on the solid wall between ground floor windows, on all four sides of a building.</summary>
        static void OutsidePosters(BuildingKit kit, float width, float depth, BuildingKit.Facade f, RoomKind kind)
        {
            if (kind == RoomKind.None || kind == RoomKind.Barn || kind == RoomKind.Hall) return;
            if (kind == RoomKind.House && f.Floors < 3) return; // private homes keep clean walls
            Side(new Vector3(0f, 0f, -depth * 0.5f), 0f, width, f.GroundShopfront ? 0.6f : f.PierWidth(width), 0.5f);
            Side(new Vector3(width * 0.5f, 0f, 0f), -90f, depth, f.PierWidth(depth), 0.3f);
            Side(new Vector3(-width * 0.5f, 0f, 0f), 90f, depth, f.PierWidth(depth), 0.3f);
            Side(new Vector3(0f, 0f, depth * 0.5f), 180f, width, f.PierWidth(width), 0.3f);

            void Side(Vector3 middle, float yaw, float length, float pier, float bare)
            {
                if (pier < 0.5f) return;
                int bays = Mathf.Max(1, Mathf.RoundToInt(length / f.Spacing));
                kit.Push(middle, yaw);
                for (int i = 1; i < bays; i++)
                {
                    int print = NextPrint();
                    if (print % 100 < bare * 100f) continue; // some walls stay bare
                    float x = -length * 0.5f + i * length / bays;
                    bool pair = pier >= 1.5f && print % 5 < 3;
                    float w = pair ? 0.66f : Mathf.Min(0.9f, pier - 0.1f);
                    for (int n = 0; n < (pair ? 2 : 1); n++)
                    {
                        int art = print / 8 + n * 5;
                        var at = new Vector3(x + (pair ? (n - 0.5f) * 0.72f : 0f), 0.75f + w + (n * 0.06f), -0.012f);
                        kit.Board(SignArt.PaperMaterial, at, w, w * 2f, SignArt.Poster(art, SignArt.Stained(art)));
                    }
                }
                kit.Pop();
            }
        }

        /// <summary>A 2 to 1 hoarding on posts facing -z, feet at the point, its lower edge at clear height.</summary>
        static void HoardingBoard(BuildingKit kit, Vector3 at, float yaw, float width, float clear, int print)
        {
            float h = width * 0.5f;
            kit.Push(at, yaw);
            foreach (float x in new[] { -0.36f, 0.36f }) kit.Box(M.DarkTrim, new Vector3(x * width, 0f, 0.16f), new Vector3(0.2f, clear + h, 0.2f));
            kit.Box(M.DarkTrim, new Vector3(0f, clear, 0.05f), new Vector3(width + 0.24f, h + 0.24f, 0.14f), bottom: true);
            kit.Board(SignArt.WideMaterial, new Vector3(0f, clear + 0.12f + h * 0.5f, -0.032f), width, h, SignArt.Hoarding(print, SignArt.Stained(print)));
            kit.Box(M.Steel, new Vector3(0f, clear - 0.12f, -0.25f), new Vector3(width, 0.04f, 0.5f), bottom: true); // service walkway
            for (int i = -1; i <= 1; i++) kit.Box(M.DarkTrim, new Vector3(i * width * 0.33f, clear + h + 0.24f, -0.3f), new Vector3(0.3f, 0.1f, 0.7f), bottom: true); // lamps
            kit.Pop();
        }

        /// <summary>A hoarding over the front edge of a flat roof.</summary>
        static void RoofHoarding(float w, float d, float top)
        {
            var kit = new BuildingKit();
            HoardingBoard(kit, new Vector3(0f, top, -d * 0.5f + 1.1f), 0f, Mathf.Min(w * 0.7f, 10f), 1.4f, NextPrint());
            Save(kit, "RoofHoarding", Vector3.zero, 0f, collider: false);
        }

        /// <summary>Two tall cloth banners on poles either side of an entrance.</summary>
        static void EntranceBanners(float w, float d)
        {
            var kit = new BuildingKit();
            foreach (float x in new[] { -w * 0.36f, w * 0.36f })
                ClothBanner(kit, new Vector3(x, 0f, -d * 0.5f - 4f), 0f, 4f, 0.9f, NextPrint(), pole: true);
            kit.SolidMesh = true;
            Save(kit, "EntranceBanners", Vector3.zero);
        }

        /// <summary>A 1 to 2 cloth banner hung from an arm beside a pole, printed on both faces (they look along z).</summary>
        static void ClothBanner(BuildingKit kit, Vector3 foot, float yaw, float top, float width, int print, bool pole)
        {
            kit.Push(foot, yaw);
            if (pole) kit.Cylinder(M.DarkTrim, Vector3.zero, 0.05f, top + 0.1f, 8);
            float x = 0.08f + width * 0.5f, h = width * 2f;
            foreach (float y in new[] { top, top - h - 0.04f }) kit.Box(M.DarkTrim, new Vector3(x - 0.04f, y, 0f), new Vector3(width + 0.1f, 0.04f, 0.04f), bottom: true);
            Rect art = SignArt.Poster(print, SignArt.Stained(print));
            kit.Board(SignArt.PaperMaterial, new Vector3(x, top - h * 0.5f, -0.006f), width, h, art);
            kit.Push(new Vector3(x, top - h * 0.5f, 0.006f), 180f);
            kit.Board(SignArt.PaperMaterial, Vector3.zero, width, h, art);
            kit.Pop();
            kit.Pop();
        }

        /// <summary>A long banner strung across a street between two poles; a and b are the pole feet.</summary>
        static void StreetBanner(BuildingKit kit, Vector3 a, Vector3 b, int print)
        {
            Vector3 across = b - a, middle = (a + b) * 0.5f;
            across.y = 0f;
            float span = across.magnitude, top = Mathf.Max(a.y, b.y) + 7.2f, width = span * 0.72f, h = width / 8f;
            foreach (Vector3 foot in new[] { a, b }) kit.Cylinder(M.DarkTrim, foot, 0.09f, top + 0.2f - foot.y, 8);
            kit.Push(new Vector3(middle.x, top, middle.z), Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg);
            foreach (float y in new[] { 0f, -h }) kit.Box(M.DarkTrim, new Vector3(0f, y - 0.012f, 0f), new Vector3(span, 0.024f, 0.024f), bottom: true);
            Rect art = SignArt.Banner(print, SignArt.Stained(print));
            kit.Board(SignArt.WideMaterial, new Vector3(0f, -h * 0.5f, -0.015f), width, h, art);
            kit.Push(new Vector3(0f, -h * 0.5f, 0.015f), 180f);
            kit.Board(SignArt.WideMaterial, Vector3.zero, width, h, art);
            kit.Pop();
            kit.Pop();
        }
    }
}
