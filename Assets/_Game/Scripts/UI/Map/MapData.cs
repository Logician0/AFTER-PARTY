using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Symbols of the map, in the order of the icon sheet (tools/art/map_icons.py).</summary>
    public enum MapIcon
    {
        Player, Marker, Objective, North, Home, Car, Shop, Supermarket,
        Clothes, Electronics, Pharmacy, Hospital, Restaurant, FastFood, Cafe, Bar,
        Nightclub, Casino, Hotel, Theatre, Bank, Metro, Fuel, Workshop,
        Police, Fire, TownHall, Power, Warehouse, RadioTower, Airfield, Helipad,
        Marina, Golf, Monument, Waterfall, Mountain, Lighthouse, Beach, Farm,
        Park, Playground, Town, Shelter, Pool, Viewpoint, Danger, Story,
    }

    /// <summary>How early a place shows on the big map.</summary>
    public enum MapTier { Main, Place, Shop, Close }

    /// <summary>One place with a symbol on the map.</summary>
    [Serializable]
    public struct MapPlace
    {
        public string Name;
        public MapIcon Icon;
        public Vector2 World; // world x, z
        public MapTier Tier;
        [Tooltip("The story leads here: gold ring on the map.")]
        public bool Story;
    }

    /// <summary>Everything the minimap and the big map show. Written by the map builder (tools/unity.sh map).</summary>
    public class MapData : ScriptableObject
    {
        public const int k_IconColumns = 8, k_IconRows = 6;

        public Texture2D Map;
        public Texture2D Icons;
        public Vector2 WorldSize = new Vector2(4500f, 3000f);
        [Tooltip("Cost of crossing each cell, one byte per cell, rows from the south (MapRoute).")]
        public TextAsset Costs;
        public int CostWidth = 900;
        [Tooltip("Shapes of the close up map, by cell (MapDetail).")]
        public TextAsset Detail;
        public List<MapPlace> Places = new List<MapPlace>();

        /// <summary>Part of the icon sheet that holds a symbol.</summary>
        public static Rect IconUv(MapIcon icon)
        {
            int i = (int)icon;
            return new Rect((i % k_IconColumns) / (float)k_IconColumns, 1f - (i / k_IconColumns + 1) / (float)k_IconRows, 1f / k_IconColumns, 1f / k_IconRows);
        }

        /// <summary>Name of a symbol in the map's key.</summary>
        public static string IconName(MapIcon icon) => icon switch
        {
            MapIcon.Player => "You", MapIcon.Marker => "Your marker", MapIcon.Objective => "Mission", MapIcon.Home => "Your base",
            MapIcon.Car => "Vehicle", MapIcon.Shop => "Shop", MapIcon.Clothes => "Clothes shop", MapIcon.Electronics => "Electronics shop",
            MapIcon.FastFood => "Fast food", MapIcon.Theatre => "Cinema and stage", MapIcon.Metro => "Metro station", MapIcon.Fuel => "Fuel station",
            MapIcon.Fire => "Fire station", MapIcon.TownHall => "Administration", MapIcon.Power => "Power and water", MapIcon.RadioTower => "Radio tower",
            MapIcon.Story => "Story place", _ => icon.ToString(),
        };
    }

    /// <summary>
    /// Which part of the world a map window shows and how it lies in the window. Local points are in canvas units from
    /// the middle of the window. Pure, shared by every map graphic and tested.
    /// </summary>
    public struct MapView
    {
        public Vector2 Centre;  // world x, z shown at Anchor
        public float Scale;     // canvas units per metre
        public float Turn;      // heading in degrees that points up
        public Vector2 Size;    // window size
        public Vector2 Anchor;  // where Centre lies, from the middle of the window

        public Vector2 ToLocal(Vector2 world) => Anchor + Rotate((world - Centre) * Scale, Turn);

        public Vector2 ToWorld(Vector2 local) => Centre + Rotate(local - Anchor, -Turn) / Scale;

        /// <summary>The nearest point inside the window, kept margin units away from its edge.</summary>
        public Vector2 Clamp(Vector2 local, float margin)
        {
            Vector2 half = Size * 0.5f - Vector2.one * margin, d = local - Anchor;
            float t = 1f;
            // Pulled back along the line from the player, so that it still shows the right way to go.
            if (Mathf.Abs(d.x) > 1e-4f) t = Mathf.Min(t, (Mathf.Sign(d.x) * half.x - Anchor.x) / d.x);
            if (Mathf.Abs(d.y) > 1e-4f) t = Mathf.Min(t, (Mathf.Sign(d.y) * half.y - Anchor.y) / d.y);
            return Anchor + d * Mathf.Max(0f, t);
        }

        public bool Contains(Vector2 local, float margin) =>
            Mathf.Abs(local.x) <= Size.x * 0.5f - margin && Mathf.Abs(local.y) <= Size.y * 0.5f - margin;

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
