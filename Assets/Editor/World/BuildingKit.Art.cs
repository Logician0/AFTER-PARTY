using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>Atlas mapped parts (signs, products, posters) and room light switches (D-147).</summary>
    public sealed partial class BuildingKit
    {
        readonly List<(Matrix4x4 plate, List<(Vector3 at, float range)> lamps)> m_Switches = new List<(Matrix4x4, List<(Vector3, float)>)>();

        /// <summary>Quad a, b, c, d (counter clockwise from the front) with UVs spanning an atlas rect: a bottom left, c top right.</summary>
        public void QuadUv(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv)
        {
            Vector3 wa = m_Matrix.MultiplyPoint3x4(a), wb = m_Matrix.MultiplyPoint3x4(b), wc = m_Matrix.MultiplyPoint3x4(c), wd = m_Matrix.MultiplyPoint3x4(d);
            Vector3 n = Vector3.Cross(wd - wa, wb - wa).normalized;
            if (n.sqrMagnitude < 0.5f) n = Vector3.Cross(wc - wb, wa - wb).normalized;
            List<int> tris = Sub(material);
            int first = m_Vertices.Count;
            m_Vertices.AddRange(new[] { wa, wb, wc, wd });
            for (int i = 0; i < 4; i++) m_Normals.Add(n);
            m_Uvs.Add(new Vector2(uv.xMin, uv.yMin));
            m_Uvs.Add(new Vector2(uv.xMax, uv.yMin));
            m_Uvs.Add(new Vector2(uv.xMax, uv.yMax));
            m_Uvs.Add(new Vector2(uv.xMin, uv.yMax));
            tris.AddRange(new[] { first, first + 3, first + 2, first, first + 2, first + 1 });
        }

        /// <summary>Flat picture facing -z (sign face, poster, map) centred at a point of the current frame.</summary>
        public void Board(Material material, Vector3 centre, float width, float height, Rect uv)
        {
            float w = width * 0.5f, h = height * 0.5f;
            QuadUv(material, centre + new Vector3(-w, -h, 0f), centre + new Vector3(w, -h, 0f), centre + new Vector3(w, h, 0f), centre + new Vector3(-w, h, 0f), uv);
        }

        /// <summary>Packaged box: the design on the front (-z) and back, a strip of it on the sides and top.</summary>
        public void ProductBox(Rect design, Vector3 bottomCentre, Vector3 size)
        {
            Material m = SignArt.ProductMaterial;
            Vector3 h = size * 0.5f, c = bottomCentre + Vector3.up * h.y;
            Vector3 p(float x, float y, float z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
            var side = new Rect(design.xMin, design.yMin, design.width * 0.12f, design.height);
            var top = new Rect(design.xMin, design.yMax - design.height * 0.1f, design.width, design.height * 0.1f);
            QuadUv(m, p(-1, -1, -1), p(1, -1, -1), p(1, 1, -1), p(-1, 1, -1), design);
            QuadUv(m, p(1, -1, 1), p(-1, -1, 1), p(-1, 1, 1), p(1, 1, 1), design);
            QuadUv(m, p(-1, -1, 1), p(-1, -1, -1), p(-1, 1, -1), p(-1, 1, 1), side);
            QuadUv(m, p(1, -1, -1), p(1, -1, 1), p(1, 1, 1), p(1, 1, -1), side);
            QuadUv(m, p(-1, 1, -1), p(1, 1, -1), p(1, 1, 1), p(-1, 1, 1), top);
        }

        /// <summary>Round pack (can, jar, bottle body) with the label wrapped once around, its middle facing -z.</summary>
        public void ProductCylinder(Rect design, Vector3 bottom, float radius, float height, float topRadius = -1f, int sides = 10, Rect? cap = null)
        {
            Material m = SignArt.ProductMaterial;
            if (topRadius < 0f) topRadius = radius;
            for (int s = 0; s < sides; s++)
            {
                float a0 = Mathf.PI * 0.5f + s / (float)sides * Mathf.PI * 2f, a1 = Mathf.PI * 0.5f + (s + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var uv = new Rect(design.xMin + design.width * s / sides, design.yMin, design.width / sides, design.height);
                // same winding as Lathe (outward faces); u runs left to right as seen from outside
                QuadUv(m, bottom + d0 * radius, bottom + d1 * radius, bottom + d1 * topRadius + Vector3.up * height, bottom + d0 * topRadius + Vector3.up * height, uv);
            }
            Rect lid = cap ?? new Rect(design.xMin, design.yMax - design.height * 0.05f, design.width * 0.05f, design.height * 0.05f);
            Vector3 top = bottom + Vector3.up * height;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 e0 = top + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * topRadius, e1 = top + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * topRadius;
                QuadUv(m, top, e0, e1, top, lid);
            }
        }

        /// <summary>
        /// A light switch plate on a wall of the current frame (plate faces -z after the yaw) driving ceiling lights at
        /// the given points (same frame). Built as interactive objects when the kit is saved.
        /// </summary>
        public void LightSwitch(Vector3 plate, float yaw, IEnumerable<(Vector3 at, float range)> lamps)
        {
            var list = new List<(Vector3, float)>();
            foreach ((Vector3 at, float range) in lamps) list.Add((m_Matrix.MultiplyPoint3x4(at), range));
            m_Switches.Add((m_Matrix * Matrix4x4.TRS(plate, Quaternion.Euler(0f, yaw, 0f), Vector3.one), list));
        }

        static Mesh s_Cube;

        /// <summary>Instantiates the recorded switches and their (switched off) lights under the building.</summary>
        void PlaceSwitches(Transform building, System.Predicate<Vector3> here)
        {
            if (!m_Switches.Exists(s => here(s.plate.GetColumn(3)))) return;
            s_Cube ??= Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var group = new GameObject("Light Switches").transform;
            group.SetParent(building, false);
            Material plateMaterial = BuildingMaterials.WhitePaint, rockerMaterial = BuildingMaterials.Plain("M_B_SwitchRocker", new Color(0.86f, 0.86f, 0.84f), 0.4f);
            int n = 0;
            foreach ((Matrix4x4 at, List<(Vector3 at, float range)> lamps) in m_Switches)
            {
                if (!here(at.GetColumn(3))) continue;
                var plate = new GameObject("Light Switch " + ++n, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
                plate.transform.SetParent(group, false);
                plate.transform.localPosition = at.GetColumn(3);
                plate.transform.localRotation = at.rotation;
                plate.GetComponent<MeshFilter>().sharedMesh = s_Cube;
                plate.GetComponent<MeshRenderer>().sharedMaterial = plateMaterial;
                plate.transform.localScale = new Vector3(0.09f, 0.13f, 0.015f);
                var rocker = new GameObject("Rocker", typeof(MeshFilter), typeof(MeshRenderer));
                rocker.transform.SetParent(plate.transform, false);
                rocker.transform.localPosition = new Vector3(0f, 0f, -0.6f);
                rocker.transform.localScale = new Vector3(0.45f, 0.55f, 1f);
                rocker.GetComponent<MeshFilter>().sharedMesh = s_Cube;
                rocker.GetComponent<MeshRenderer>().sharedMaterial = rockerMaterial;
                var lights = new List<Light>();
                foreach ((Vector3 lampAt, float range) in lamps)
                {
                    var light = new GameObject("Room Light").AddComponent<Light>();
                    light.transform.SetParent(plate.transform.parent, false);
                    light.transform.localPosition = lampAt;
                    light.type = LightType.Point;
                    light.range = range;
                    light.intensity = 1.6f;
                    light.color = new Color(1f, 0.92f, 0.8f);
                    light.shadows = LightShadows.None;
                    light.lightmapBakeType = LightmapBakeType.Realtime;
                    lights.Add(light);
                }
                plate.AddComponent<Game.Interaction.LightSwitch>().Configure(lights.ToArray(), rocker.transform, false);
            }
        }
    }
}
