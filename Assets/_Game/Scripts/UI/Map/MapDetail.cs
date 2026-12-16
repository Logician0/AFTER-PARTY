using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Colours of the close up map.</summary>
    public enum MapPaint : byte
    {
        Casing, Sidewalk, Street, Highway, Path, Line, Yard, Green, Playground, Water, Home, Shop, Food, Hotel, Office, Work, Public, Roof, Door, Base,
    }

    /// <summary>Sheets the close up map is drawn on, from the ground up.</summary>
    public enum MapSheet : byte { Ground, Street, Marking, Building, Roof }

    /// <summary>One turned rectangle of the close up map: a piece of street, a house, a painted line.</summary>
    public struct MapShape
    {
        public MapSheet Sheet;
        public MapPaint Paint;
        public byte Level;     // zoom level from which it shows (MapDetail.LevelAt)
        public Vector2 World;
        public Vector2 Size;
        public float Yaw;
    }

    /// <summary>A tree seen from above.</summary>
    public struct MapTree
    {
        public Vector2 World;
        public float Radius;
        public byte Shade;
    }

    /// <summary>A name written on the close up map, along its street.</summary>
    public struct MapLabel
    {
        public string Text;
        public Vector2 World;
        public float Yaw;
        public bool Street;
    }

    /// <summary>
    /// The close up map as shapes instead of a picture, in square cells, so that any zoom stays sharp and only the cells on the
    /// screen are read (D-159). Written by the map builder.
    /// </summary>
    public class MapDetail
    {
        public const float k_Cell = 250f;
        /// <summary>Zoom (canvas units per metre) from which each level shows: streets and houses; trees and lanes; roofs and names.</summary>
        public static readonly float[] k_From = { 1.05f, 2f, 3.6f };

        public class Cell
        {
            public readonly List<MapShape> Shapes = new List<MapShape>();
            public readonly List<MapTree> Trees = new List<MapTree>();
            public readonly List<MapLabel> Labels = new List<MapLabel>();
        }

        readonly byte[] m_Bytes;
        readonly int[] m_Start;

        public int Columns { get; }
        public int Rows { get; }

        /// <summary>The level for a zoom, -1 when only the picture is shown.</summary>
        public static int LevelAt(float scale)
        {
            int level = -1;
            foreach (float from in k_From) if (scale >= from) level++;
            return level;
        }

        public MapDetail(byte[] bytes)
        {
            m_Bytes = bytes;
            using var reader = new BinaryReader(new MemoryStream(bytes));
            Columns = reader.ReadInt32();
            Rows = reader.ReadInt32();
            m_Start = new int[Columns * Rows];
            for (int i = 0; i < m_Start.Length; i++) m_Start[i] = reader.ReadInt32();
        }

        /// <summary>Reads one cell.</summary>
        public Cell Read(int column, int row)
        {
            var cell = new Cell();
            using var reader = new BinaryReader(new MemoryStream(m_Bytes, false));
            reader.BaseStream.Position = m_Start[row * Columns + column];
            var origin = new Vector2(column, row) * k_Cell;
            Vector2 Point() => origin + new Vector2(reader.ReadInt16(), reader.ReadInt16()) * 0.02f;
            for (int n = reader.ReadInt32(); n > 0; n--)
                cell.Shapes.Add(new MapShape
                {
                    Sheet = (MapSheet)reader.ReadByte(), Paint = (MapPaint)reader.ReadByte(), Level = reader.ReadByte(),
                    World = Point(), Size = new Vector2(reader.ReadUInt16(), reader.ReadUInt16()) * 0.02f, Yaw = reader.ReadInt16() * 0.01f,
                });
            for (int n = reader.ReadInt32(); n > 0; n--) cell.Trees.Add(new MapTree { World = Point(), Radius = reader.ReadByte() * 0.05f, Shade = reader.ReadByte() });
            for (int n = reader.ReadInt32(); n > 0; n--) cell.Labels.Add(new MapLabel { World = Point(), Yaw = reader.ReadInt16() * 0.01f, Street = reader.ReadBoolean(), Text = reader.ReadString() });
            return cell;
        }

        /// <summary>Sorts everything into cells and packs it.</summary>
        public static byte[] Write(Vector2 worldSize, IEnumerable<MapShape> shapes, IEnumerable<MapTree> trees, IEnumerable<MapLabel> labels)
        {
            int columns = Mathf.CeilToInt(worldSize.x / k_Cell), rows = Mathf.CeilToInt(worldSize.y / k_Cell);
            var cells = new Cell[columns * rows];
            for (int i = 0; i < cells.Length; i++) cells[i] = new Cell();
            Cell At(Vector2 p) => cells[Mathf.Clamp((int)(p.y / k_Cell), 0, rows - 1) * columns + Mathf.Clamp((int)(p.x / k_Cell), 0, columns - 1)];
            foreach (MapShape shape in shapes) At(shape.World).Shapes.Add(shape);
            foreach (MapTree tree in trees) At(tree.World).Trees.Add(tree);
            foreach (MapLabel label in labels) At(label.World).Labels.Add(label);

            var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(columns);
            writer.Write(rows);
            for (int i = 0; i < cells.Length; i++) writer.Write(0);
            var starts = new int[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                starts[i] = (int)stream.Position;
                var origin = new Vector2(i % columns, i / columns) * k_Cell;
                void Point(Vector2 p)
                {
                    p = (p - origin) * 50f;
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(p.x), short.MinValue, short.MaxValue));
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(p.y), short.MinValue, short.MaxValue));
                }
                short Degrees(float yaw) => (short)Mathf.RoundToInt(Mathf.DeltaAngle(0f, yaw) * 100f);
                ushort Length(float metres) => (ushort)Mathf.Clamp(Mathf.RoundToInt(metres * 50f), 0, ushort.MaxValue);
                writer.Write(cells[i].Shapes.Count);
                foreach (MapShape s in cells[i].Shapes)
                {
                    writer.Write((byte)s.Sheet);
                    writer.Write((byte)s.Paint);
                    writer.Write(s.Level);
                    Point(s.World);
                    writer.Write(Length(s.Size.x));
                    writer.Write(Length(s.Size.y));
                    writer.Write(Degrees(s.Yaw));
                }
                writer.Write(cells[i].Trees.Count);
                foreach (MapTree t in cells[i].Trees)
                {
                    Point(t.World);
                    writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(t.Radius * 20f), 1, 255));
                    writer.Write(t.Shade);
                }
                writer.Write(cells[i].Labels.Count);
                foreach (MapLabel l in cells[i].Labels)
                {
                    Point(l.World);
                    writer.Write(Degrees(l.Yaw));
                    writer.Write(l.Street);
                    writer.Write(l.Text);
                }
            }
            stream.Position = 8;
            foreach (int start in starts) writer.Write(start);
            return stream.ToArray();
        }
    }

    /// <summary>The shapes of one sheet of one cell, in metres from the cell's corner; moved and scaled as a whole.</summary>
    public class MapShapeGraphic : MaskableGraphic
    {
        static readonly Color32[] k_Paints =
        {
            new Color32(40, 43, 44, 255), new Color32(126, 128, 124, 255), new Color32(205, 205, 198, 255), new Color32(232, 202, 126, 255), new Color32(184, 164, 130, 255), // casing, sidewalk, street, highway, path
            new Color32(255, 255, 255, 255), new Color32(112, 116, 110, 255), new Color32(84, 130, 76, 255), new Color32(168, 138, 98, 255), new Color32(84, 148, 176, 255),    // line, yard, green, playground, water
            new Color32(150, 146, 138, 255), new Color32(196, 164, 110, 255), new Color32(202, 138, 98, 255), new Color32(124, 146, 182, 255), new Color32(134, 146, 154, 255), // home, shop, food, hotel, office
            new Color32(142, 124, 106, 255), new Color32(164, 152, 176, 255), new Color32(255, 255, 255, 46), new Color32(52, 56, 60, 255), new Color32(96, 172, 134, 255),       // work, public, roof, door, base
        };

        public readonly List<MapShape> Shapes = new List<MapShape>();
        public Vector2 Origin;
        /// <summary>Width of the soft edge in metres: one pixel at the zoom it was drawn for.</summary>
        public float Edge = 0.5f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (MapShape shape in Shapes)
            {
                if (mesh.currentVertCount > 64900) break;
                Vector2 p = shape.World - Origin;
                float a = -shape.Yaw * Mathf.Deg2Rad, e = Edge * 0.5f;
                Vector2 x = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), y = new Vector2(-x.y, x.x);
                Vector2 outer = shape.Size * 0.5f + Vector2.one * e, inner = new Vector2(Mathf.Max(0f, shape.Size.x * 0.5f - e), Mathf.Max(0f, shape.Size.y * 0.5f - e));
                Color32 full = k_Paints[(int)shape.Paint], none = full;
                none.a = 0;
                int v = mesh.currentVertCount;
                for (int ring = 0; ring < 2; ring++)
                for (int c = 0; c < 4; c++)
                {
                    Vector2 h = ring == 0 ? inner : outer;
                    mesh.AddVert(p + x * (c == 0 || c == 3 ? -h.x : h.x) + y * (c < 2 ? -h.y : h.y), ring == 0 ? full : none, Vector2.zero);
                }
                mesh.AddTriangle(v, v + 2, v + 1);
                mesh.AddTriangle(v, v + 3, v + 2);
                for (int c = 0; c < 4; c++)
                {
                    int n = (c + 1) % 4;
                    mesh.AddTriangle(v + c, v + n, v + 4 + n);
                    mesh.AddTriangle(v + c, v + 4 + n, v + 4 + c);
                }
            }
        }
    }

    /// <summary>The trees of one cell, seen from above.</summary>
    public class MapTreeGraphic : MaskableGraphic
    {
        static Texture2D s_Crown;

        public readonly List<MapTree> Trees = new List<MapTree>();
        public Vector2 Origin;

        public override Texture mainTexture => s_Crown != null ? s_Crown : s_Crown = Crown();

        /// <summary>A round crown: lit from the north west, with a soft dark rim.</summary>
        static Texture2D Crown()
        {
            const int n = 64;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Map tree", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                Vector2 p = new Vector2(i + 0.5f, j + 0.5f) / (n * 0.5f) - Vector2.one;
                float angle = Mathf.Atan2(p.y, p.x), edge = 0.9f + 0.055f * Mathf.Sin(angle * 7f), r = p.magnitude;
                byte light = (byte)(255f * Mathf.Clamp(0.82f + 0.28f * (p.y - p.x) * 0.7f - 0.3f * Mathf.SmoothStep(0f, 1f, (r - 0.6f) / 0.3f), 0.3f, 1f));
                pixels[j * n + i] = new Color32(light, light, light, (byte)(255f * Mathf.Clamp01((edge - r) * 14f)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (MapTree tree in Trees)
            {
                if (mesh.currentVertCount > 64900) break;
                Vector2 p = tree.World - Origin;
                float r = tree.Radius, t = tree.Shade / 255f;
                Color32 c = Color.Lerp(new Color(0.22f, 0.40f, 0.20f), new Color(0.44f, 0.62f, 0.32f), t);
                int v = mesh.currentVertCount;
                mesh.AddVert(p + new Vector2(-r, -r), c, new Vector2(0f, 0f));
                mesh.AddVert(p + new Vector2(-r, r), c, new Vector2(0f, 1f));
                mesh.AddVert(p + new Vector2(r, r), c, new Vector2(1f, 1f));
                mesh.AddVert(p + new Vector2(r, -r), c, new Vector2(1f, 0f));
                mesh.AddTriangle(v, v + 1, v + 2);
                mesh.AddTriangle(v, v + 2, v + 3);
            }
        }
    }

    /// <summary>
    /// Puts the close up cells under the big map: those on the screen are read and drawn a few per frame, nearest to the
    /// pointer first, and fade in over the picture; those left behind are dropped again.
    /// </summary>
    public class MapDetailLayer
    {
        const int k_PerFrame = 2;
        const float k_Fade = 5f; // per second

        class Drawn
        {
            public int Level;
            public float Scale;   // zoom its soft edges were made for
            public float Alpha;
            public readonly List<Graphic> Graphics = new List<Graphic>();
            public MapDetail.Cell Cell;
        }

        readonly MapDetail m_Detail;
        readonly RectTransform[] m_Sheets;
        readonly Dictionary<Vector2Int, Drawn> m_Cells = new Dictionary<Vector2Int, Drawn>();
        readonly List<Vector2Int> m_Gone = new List<Vector2Int>(), m_Wanted = new List<Vector2Int>();

        public MapDetailLayer(MapDetail detail, Transform parent)
        {
            m_Detail = detail;
            int sheets = Enum.GetValues(typeof(MapSheet)).Length;
            m_Sheets = new RectTransform[sheets + 1]; // trees on top
            for (int i = 0; i <= sheets; i++)
            {
                m_Sheets[i] = new GameObject(i == sheets ? "Trees" : ((MapSheet)i).ToString(), typeof(RectTransform)).GetComponent<RectTransform>();
                m_Sheets[i].SetParent(parent, false);
                m_Sheets[i].sizeDelta = Vector2.zero;
            }
        }

        /// <summary>Cells drawn at the moment.</summary>
        public int Count => m_Cells.Count;

        /// <summary>True while cells on the screen still wait to be drawn.</summary>
        public bool Loading { get; private set; }

        /// <summary>Names of the cells on the screen.</summary>
        public IEnumerable<MapLabel> Labels
        {
            get
            {
                foreach (Drawn drawn in m_Cells.Values) foreach (MapLabel label in drawn.Cell.Labels) yield return label;
            }
        }

        /// <summary>Follows the view. With atOnce everything is drawn now (editor pictures and tests).</summary>
        public void Show(MapView view, Vector2 pointer, float seconds, bool atOnce = false)
        {
            int level = MapDetail.LevelAt(view.Scale);
            Vector2 a = view.ToWorld(-view.Size * 0.5f), b = view.ToWorld(view.Size * 0.5f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((a.x - 15f) / MapDetail.k_Cell)), x1 = Mathf.Min(m_Detail.Columns - 1, Mathf.FloorToInt((b.x + 15f) / MapDetail.k_Cell));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((a.y - 15f) / MapDetail.k_Cell)), y1 = Mathf.Min(m_Detail.Rows - 1, Mathf.FloorToInt((b.y + 15f) / MapDetail.k_Cell));

            m_Gone.Clear();
            foreach (Vector2Int key in m_Cells.Keys) if (level < 0 || key.x < x0 || key.x > x1 || key.y < y0 || key.y > y1) m_Gone.Add(key);
            foreach (Vector2Int key in m_Gone) Drop(key);
            m_Wanted.Clear();
            if (level >= 0)
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, y);
                    if (!m_Cells.TryGetValue(key, out Drawn old) || old.Level != level || view.Scale > old.Scale * 1.6f || view.Scale < old.Scale / 1.6f) m_Wanted.Add(key);
                }
            Vector2 focus = view.ToWorld(pointer) / MapDetail.k_Cell - Vector2.one * 0.5f;
            m_Wanted.Sort((p, q) => (p - focus).sqrMagnitude.CompareTo((q - focus).sqrMagnitude));
            int now = atOnce ? m_Wanted.Count : Mathf.Min(k_PerFrame, m_Wanted.Count);
            for (int i = 0; i < now; i++) Make(m_Wanted[i], level, view.Scale);
            Loading = m_Wanted.Count > now;

            foreach (KeyValuePair<Vector2Int, Drawn> pair in m_Cells)
            {
                Vector2 at = view.ToLocal((Vector2)pair.Key * MapDetail.k_Cell);
                Drawn drawn = pair.Value;
                drawn.Alpha = atOnce ? 1f : Mathf.Min(1f, drawn.Alpha + seconds * k_Fade);
                foreach (Graphic graphic in drawn.Graphics)
                {
                    graphic.rectTransform.anchoredPosition = at;
                    graphic.rectTransform.localScale = Vector3.one * view.Scale;
                    graphic.canvasRenderer.SetAlpha(drawn.Alpha);
                }
            }
        }

        public void Clear()
        {
            m_Gone.Clear();
            m_Gone.AddRange(m_Cells.Keys);
            foreach (Vector2Int key in m_Gone) Drop(key);
        }

        void Make(Vector2Int key, int level, float scale)
        {
            bool again = m_Cells.TryGetValue(key, out Drawn old);
            var drawn = new Drawn { Level = level, Scale = scale, Alpha = again ? old.Alpha : 0f, Cell = again ? old.Cell : m_Detail.Read(key.x, key.y) };
            if (again) Drop(key);
            Vector2 origin = (Vector2)key * MapDetail.k_Cell;
            for (int sheet = 0; sheet < m_Sheets.Length - 1; sheet++)
            {
                MapShapeGraphic graphic = null;
                foreach (MapShape shape in drawn.Cell.Shapes)
                {
                    if ((int)shape.Sheet != sheet || shape.Level > level) continue;
                    if (graphic == null)
                    {
                        graphic = MiniMap.Add<MapShapeGraphic>(m_Sheets[sheet], $"Cell {key.x} {key.y}");
                        graphic.Origin = origin;
                        graphic.Edge = 1f / scale;
                        drawn.Graphics.Add(graphic);
                    }
                    graphic.Shapes.Add(shape);
                }
            }
            if (level > 0 && drawn.Cell.Trees.Count > 0)
            {
                var trees = MiniMap.Add<MapTreeGraphic>(m_Sheets[m_Sheets.Length - 1], $"Cell {key.x} {key.y}");
                trees.Origin = origin;
                trees.Trees.AddRange(drawn.Cell.Trees);
                drawn.Graphics.Add(trees);
            }
            m_Cells[key] = drawn;
        }

        void Drop(Vector2Int key)
        {
            foreach (Graphic graphic in m_Cells[key].Graphics)
            {
                graphic.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(graphic.gameObject); else UnityEngine.Object.DestroyImmediate(graphic.gameObject);
            }
            m_Cells.Remove(key);
        }
    }
}
