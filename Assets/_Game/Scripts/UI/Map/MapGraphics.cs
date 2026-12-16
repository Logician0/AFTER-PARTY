using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A window with round corners onto the map picture: moves and turns the picture inside, needs no mask.</summary>
    public class MapWindowGraphic : MaskableGraphic
    {
        const int k_CornerSteps = 6;

        public MapView View;
        public Vector2 WorldSize = Vector2.one;
        public float Corner = 16f;
        Texture m_Picture;

        /// <summary>The map picture; without one the window is a plain coloured plate.</summary>
        public Texture Picture { set { m_Picture = value; SetMaterialDirty(); } }

        public override Texture mainTexture => m_Picture != null ? m_Picture : s_WhiteTexture;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 half = View.Size * 0.5f;
            void Add(Vector2 p)
            {
                Vector2 world = m_Picture != null ? View.ToWorld(p) : Vector2.zero;
                mesh.AddVert(p, color, new Vector2(world.x / WorldSize.x, world.y / WorldSize.y));
            }
            Add(Vector2.zero);
            for (int corner = 0; corner < 4; corner++)
            for (int i = 0; i <= k_CornerSteps; i++)
            {
                float a = (corner + i / (float)k_CornerSteps) * Mathf.PI * 0.5f;
                var middle = new Vector2((corner == 0 || corner == 3 ? 1f : -1f) * (half.x - Corner), (corner < 2 ? 1f : -1f) * (half.y - Corner));
                Add(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Corner);
            }
            int rim = 4 * (k_CornerSteps + 1);
            for (int i = 0; i < rim; i++) mesh.AddTriangle(0, 1 + (i + 1) % rim, 1 + i);
        }
    }

    /// <summary>The line to the goal, cut off at the edge of the window.</summary>
    public class MapRouteGraphic : MaskableGraphic
    {
        public MapView View;
        public float Width = 6f;
        public float Margin = 3f;
        public readonly List<Vector2> Path = new List<Vector2>();

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 half = View.Size * 0.5f - Vector2.one * Margin;
            for (int i = 0; i < Path.Count - 1; i++)
            {
                Vector2 a = View.ToLocal(Path[i]), b = View.ToLocal(Path[i + 1]);
                if (!Clip(ref a, ref b, half) || (b - a).sqrMagnitude < 0.01f) continue;
                Vector2 along = (b - a).normalized * (Width * 0.25f), side = new Vector2(-along.y, along.x) * 2f;
                int v = mesh.currentVertCount;
                mesh.AddVert(a - along + side, color, Vector2.zero);
                mesh.AddVert(b + along + side, color, Vector2.zero);
                mesh.AddVert(b + along - side, color, Vector2.zero);
                mesh.AddVert(a - along - side, color, Vector2.zero);
                mesh.AddTriangle(v, v + 1, v + 2);
                mesh.AddTriangle(v, v + 2, v + 3);
            }
        }

        /// <summary>Cuts a line to the box round the origin; false when none of it lies inside (Liang and Barsky).</summary>
        public static bool Clip(ref Vector2 a, ref Vector2 b, Vector2 half)
        {
            Vector2 d = b - a;
            float from = 0f, to = 1f;
            for (int axis = 0; axis < 2; axis++)
            for (int side = -1; side <= 1; side += 2)
            {
                float p = side * d[axis], q = half[axis] - side * a[axis];
                if (Mathf.Abs(p) < 1e-6f) { if (q < 0f) return false; continue; }
                float t = q / p;
                if (p < 0f) from = Mathf.Max(from, t); else to = Mathf.Min(to, t);
            }
            if (from > to) return false;
            (a, b) = (a + d * from, a + d * to);
            return true;
        }
    }

    /// <summary>One symbol to draw.</summary>
    public struct MapBlip
    {
        public Vector2 World;
        public MapIcon Icon;
        public float Size;
        public float Angle;    // degrees, clockwise on the screen
        public bool KeepInside; // stays at the edge when its place lies outside the window
        public bool Ring;      // gold ring: the story leads here
    }

    /// <summary>All symbols of a map in one mesh.</summary>
    public class MapIconGraphic : MaskableGraphic
    {
        public MapView View;
        public Texture Sheet;
        public float Margin = 14f;
        public readonly List<MapBlip> Blips = new List<MapBlip>();

        public override Texture mainTexture => Sheet != null ? Sheet : s_WhiteTexture;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (MapBlip blip in Blips)
            {
                Vector2 p = View.ToLocal(blip.World);
                if (!View.Contains(p, Margin))
                {
                    if (!blip.KeepInside) continue;
                    p = View.Clamp(p, Margin);
                }
                else if (blip.Icon == MapIcon.Marker) p.y += blip.Size * 0.36f; // the tip of the pin marks the place
                if (blip.Ring) Disc(mesh, p, blip.Size * 0.6f);
                Rect uv = MapData.IconUv(blip.Icon);
                float a = -blip.Angle * Mathf.Deg2Rad;
                Vector2 right = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (blip.Size * 0.5f), up = new Vector2(-right.y, right.x);
                int v = mesh.currentVertCount;
                mesh.AddVert(p - right - up, color, new Vector2(uv.xMin, uv.yMin));
                mesh.AddVert(p - right + up, color, new Vector2(uv.xMin, uv.yMax));
                mesh.AddVert(p + right + up, color, new Vector2(uv.xMax, uv.yMax));
                mesh.AddVert(p + right - up, color, new Vector2(uv.xMax, uv.yMin));
                mesh.AddTriangle(v, v + 1, v + 2);
                mesh.AddTriangle(v, v + 2, v + 3);
            }
        }

        /// <summary>A gold disc behind a symbol; its colour comes from the middle of the gold mission diamond.</summary>
        static void Disc(VertexHelper mesh, Vector2 p, float radius)
        {
            const int steps = 18;
            Vector2 gold = MapData.IconUv(MapIcon.Objective).center;
            int v = mesh.currentVertCount;
            mesh.AddVert(p, Color.white, gold);
            for (int i = 0; i < steps; i++) mesh.AddVert(p + new Vector2(Mathf.Cos(i * Mathf.PI * 2f / steps), Mathf.Sin(i * Mathf.PI * 2f / steps)) * radius, Color.white, gold);
            for (int i = 0; i < steps; i++) mesh.AddTriangle(v, v + 1 + (i + 1) % steps, v + 1 + i);
        }
    }
}
