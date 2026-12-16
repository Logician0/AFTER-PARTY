using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.World
{
    /// <summary>
    /// Draws the blade grass of one terrain tile (DECISIONS D-155). The terrain's own detail drawing gives a blade 90 m away
    /// as many triangles as one at your feet; here the ground round the camera is cut into small squares, and squares further
    /// off use meshes with fewer, simpler blades. Those meshes hold exactly the blades Game/Grass still shows at that
    /// distance, so nothing pops. Planted numbers come from the world builder, 0.49 m cells, packed in one asset per tile.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Terrain))]
    public sealed class GrassField : MonoBehaviour
    {
        /// <summary>One way grass grows: a mesh for each of k_From, its material and the size range of a patch.</summary>
        [System.Serializable]
        public sealed class Kind
        {
            public Mesh[] Lods;
            public Material Material;
            public Vector2 Scale = Vector2.one;
        }

        /// <summary>Blades are gone at this distance in metres (the material's _FadeEnd).</summary>
        public const float k_Distance = 90f;
        /// <summary>
        /// From these distances the meshes take over. Each holds only the blades Game/Grass still shows there (Kept), so going
        /// from one to the next changes nothing in the picture; many steps mean few blades are worked out for nothing (D-158).
        /// </summary>
        public static readonly float[] k_From = { 0f, 10f, 13f, 16f, 22f, 32f, 48f, 66f };
        /// <summary>Squares closer than this are drawn in quarters, so that full detail ends close to where it has to.</summary>
        const float k_Quarters = 24f;
        const int k_ChunkCells = 16;
        const int k_ChunksPerFrame = 4; // while walking; the first view fills at once

        [SerializeField] TextAsset m_Planted;
        [SerializeField] Kind[] m_Kinds;
        [SerializeField] int m_Resolution;

        struct Patch
        {
            public Vector4 PlaceYaw;  // world position, turn in radians
            public Vector4 ScaleLean; // size, ground normal x and z, random
            public Vector4 Tone;      // lighter or darker ground, drier ground (0..1, soft patches over the land)
        }

        sealed class Chunk
        {
            public GraphicsBuffer Buffer;
            public Bounds Bounds;
            public Bounds[] Quarter;
            public int[] Count;                        // per kind and quarter
            public MaterialPropertyBlock[] Properties; // the same; a kind's quarters lie one after the other
        }

        static readonly int s_Patches = Shader.PropertyToID("_Patches"), s_First = Shader.PropertyToID("_First"),
                            s_Sky = Shader.PropertyToID("_GrassSky"), s_Side = Shader.PropertyToID("_GrassSide");
        static readonly Vector3[] s_Directions = { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly Color[] s_Ambient = new Color[5];

        readonly Dictionary<int, Chunk> m_Chunks = new Dictionary<int, Chunk>();
        readonly List<int> m_Old = new List<int>();
        readonly List<Patch> m_Patches = new List<Patch>();
        byte[] m_Cells;
        float[,] m_Heights;
        Vector3 m_Origin, m_Size;
        int m_BuildFrame;
        int m_BuiltThisFrame;

        /// <summary>Share of the blades the shader still shows at a distance (Game/Grass, "keep"), with a little to spare.</summary>
        public static float Kept(float distance) => distance <= 9f ? 1f : Mathf.Min(1f, Mathf.Pow(9f / distance, 1.25f) + 0.02f);

        static int Lod(float near)
        {
            int lod = k_From.Length - 1;
            while (near < k_From[lod]) lod--;
            return lod;
        }

        static float Gap(float at, float low, float size) => Mathf.Max(0f, Mathf.Max(low - at, at - low - size));

        /// <summary>Number of squares with blades ready to draw (tests and profiling).</summary>
        public int ChunkCount => m_Chunks.Count;

        /// <summary>Sets what grows where; cells hold patch counts, kind after kind, row by row.</summary>
        public void Set(TextAsset planted, Kind[] kinds, int resolution)
        {
            m_Planted = planted;
            m_Kinds = kinds;
            m_Resolution = resolution;
        }

        /// <summary>Packs patch counts for the asset (gzip: large parts of a tile are bare or alike).</summary>
        public static byte[] Pack(byte[] cells)
        {
            using var stream = new MemoryStream();
            using (var zip = new GZipStream(stream, System.IO.Compression.CompressionLevel.Optimal)) zip.Write(cells, 0, cells.Length);
            return stream.ToArray();
        }

        /// <summary>The counts packed by <see cref="Pack"/>.</summary>
        public static byte[] Unpack(byte[] packed, int length)
        {
            var cells = new byte[length];
            using var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            int at = 0, read;
            while (at < length && (read = zip.Read(cells, at, length - at)) > 0) at += read;
            return cells;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            foreach (Chunk chunk in m_Chunks.Values) chunk.Buffer?.Release();
            m_Chunks.Clear();
            m_Cells = null;
        }

        bool Load()
        {
            if (m_Cells != null) return true;
            TerrainData data = GetComponent<Terrain>().terrainData;
            if (m_Planted == null || data == null || m_Kinds == null) return false;
            m_Cells = Unpack(m_Planted.bytes, m_Kinds.Length * m_Resolution * m_Resolution);
            m_Heights = data.GetHeights(0, 0, data.heightmapResolution, data.heightmapResolution);
            m_Origin = transform.position;
            m_Size = data.size;
            return true;
        }

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            Vector3 eye = camera.transform.position;
            Vector3 corner = transform.position;
            float size = GetComponent<Terrain>().terrainData.size.x;
            if (eye.x < corner.x - k_Distance || eye.z < corner.z - k_Distance || eye.x > corner.x + size + k_Distance || eye.z > corner.z + size + k_Distance) return;
            if (!Load()) return;

            for (int i = 0; i < s_Directions.Length; i++) s_Ambient[i] = Color.black;
            RenderSettings.ambientProbe.Evaluate(s_Directions, s_Ambient);
            Color side = (s_Ambient[1] + s_Ambient[2] + s_Ambient[3] + s_Ambient[4]) * 0.25f;
            Shader.SetGlobalColor(s_Sky, s_Ambient[0] * RenderSettings.ambientIntensity);
            Shader.SetGlobalColor(s_Side, side * RenderSettings.ambientIntensity);

            if (m_BuildFrame != Time.frameCount) { m_BuildFrame = Time.frameCount; m_BuiltThisFrame = 0; }
            bool fill = !Application.isPlaying || m_Chunks.Count == 0;
            int chunks = m_Resolution / k_ChunkCells;
            float metres = m_Size.x / chunks;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((eye.x - k_Distance - m_Origin.x) / metres)), x1 = Mathf.Min(chunks - 1, Mathf.FloorToInt((eye.x + k_Distance - m_Origin.x) / metres));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((eye.z - k_Distance - m_Origin.z) / metres)), z1 = Mathf.Min(chunks - 1, Mathf.FloorToInt((eye.z + k_Distance - m_Origin.z) / metres));
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                float x = m_Origin.x + cx * metres, z = m_Origin.z + cz * metres;
                float dx = Gap(eye.x, x, metres), dz = Gap(eye.z, z, metres);
                float flat = dx * dx + dz * dz;
                if (flat > k_Distance * k_Distance) continue;
                int key = cz * chunks + cx;
                if (!m_Chunks.TryGetValue(key, out Chunk chunk))
                {
                    if (!fill && m_BuiltThisFrame >= k_ChunksPerFrame) continue;
                    m_BuiltThisFrame++;
                    m_Chunks[key] = chunk = Build(cx, cz, metres);
                }
                if (chunk.Buffer == null) continue;
                float dy = Mathf.Max(0f, Mathf.Max(chunk.Bounds.min.y - eye.y, eye.y - chunk.Bounds.max.y));
                float near = Mathf.Sqrt(flat + dy * dy);
                if (near > k_Distance) continue;
                if (near >= k_Quarters)
                {
                    int lod = Lod(near);
                    for (int k = 0; k < m_Kinds.Length; k++)
                    {
                        int all = 0;
                        for (int q = 0; q < 4; q++) all += chunk.Count[k * 4 + q];
                        DrawPatches(camera, k, lod, chunk.Properties[k * 4], all, chunk.Bounds);
                    }
                    continue;
                }
                float half = metres * 0.5f;
                for (int q = 0; q < 4; q++)
                {
                    float qx = Gap(eye.x, x + (q & 1) * half, half), qz = Gap(eye.z, z + (q >> 1) * half, half);
                    int lod = Lod(Mathf.Sqrt(qx * qx + qz * qz + dy * dy));
                    for (int k = 0; k < m_Kinds.Length; k++) DrawPatches(camera, k, lod, chunk.Properties[k * 4 + q], chunk.Count[k * 4 + q], chunk.Quarter[q]);
                }
            }
            Forget(eye, chunks, metres);
        }

        void DrawPatches(Camera camera, int kind, int lod, MaterialPropertyBlock properties, int count, Bounds bounds)
        {
            if (count == 0) return;
            var render = new RenderParams(m_Kinds[kind].Material)
            {
                camera = camera, worldBounds = bounds, matProps = properties, layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off,
            };
            Graphics.RenderMeshPrimitives(render, m_Kinds[kind].Lods[lod], 0, count);
        }

        /// <summary>Frees squares well behind the camera.</summary>
        void Forget(Vector3 eye, int chunks, float metres)
        {
            if (m_Chunks.Count < 700) return;
            m_Old.Clear();
            foreach (KeyValuePair<int, Chunk> pair in m_Chunks)
            {
                float dx = m_Origin.x + (pair.Key % chunks + 0.5f) * metres - eye.x, dz = m_Origin.z + (pair.Key / chunks + 0.5f) * metres - eye.z;
                if (dx * dx + dz * dz > (k_Distance + 30f) * (k_Distance + 30f)) m_Old.Add(pair.Key);
            }
            foreach (int key in m_Old)
            {
                m_Chunks[key].Buffer?.Release();
                m_Chunks.Remove(key);
            }
        }

        Chunk Build(int cx, int cz, float metres)
        {
            int parts = m_Kinds.Length * 4, half = k_ChunkCells / 2;
            var chunk = new Chunk { Count = new int[parts], Properties = new MaterialPropertyBlock[parts], Quarter = new Bounds[4] };
            var first = new int[parts];
            m_Patches.Clear();
            float cell = metres / k_ChunkCells, low = float.MaxValue, high = float.MinValue;
            for (int part = 0; part < parts; part++)
            {
                int k = part / 4, i0 = cx * k_ChunkCells + (part & 1) * half, j0 = cz * k_ChunkCells + (part >> 1 & 1) * half;
                first[part] = m_Patches.Count;
                int layer = k * m_Resolution * m_Resolution;
                Vector2 scale = m_Kinds[k].Scale;
                for (int j = j0; j < j0 + half; j++)
                for (int i = i0; i < i0 + half; i++)
                {
                    int count = m_Cells[layer + j * m_Resolution + i];
                    for (int n = 0; n < count; n++)
                    {
                        uint h = Hash((uint)i, (uint)j, (uint)(k * 64 + n));
                        float x = (i + Part(ref h)) * cell, z = (j + Part(ref h)) * cell;
                        float y = Ground(x, z, out float nx, out float nz);
                        float wx = m_Origin.x + x, wz = m_Origin.z + z;
                        // Grass grows taller and shorter over a few metres, not blade by blade.
                        float grown = Mathf.PerlinNoise(wx * 0.19f + 3.3f, wz * 0.19f + 7.9f) * 0.65f + Part(ref h) * 0.35f;
                        m_Patches.Add(new Patch
                        {
                            PlaceYaw = new Vector4(wx, y, wz, Part(ref h) * Mathf.PI * 2f),
                            ScaleLean = new Vector4(Mathf.Lerp(scale.x, scale.y, grown), nx, nz, Part(ref h)),
                            Tone = new Vector4(Noise(wx * 0.06f, wz * 0.06f), Noise(wx * 0.013f + 17.3f, wz * 0.013f + 17.3f)),
                        });
                        low = Mathf.Min(low, y);
                        high = Mathf.Max(high, y);
                    }
                }
                chunk.Count[part] = m_Patches.Count - first[part];
            }
            if (m_Patches.Count == 0) return chunk;
            chunk.Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_Patches.Count, 48);
            chunk.Buffer.SetData(m_Patches);
            var centre = new Vector3(m_Origin.x + (cx + 0.5f) * metres, (low + high) * 0.5f + 0.5f, m_Origin.z + (cz + 0.5f) * metres);
            chunk.Bounds = new Bounds(centre, new Vector3(metres + 2f, high - low + 1.6f, metres + 2f));
            for (int q = 0; q < 4; q++)
                chunk.Quarter[q] = new Bounds(centre + new Vector3(((q & 1) - 0.5f) * metres * 0.5f, 0f, ((q >> 1) - 0.5f) * metres * 0.5f), new Vector3(metres * 0.5f + 2f, high - low + 1.6f, metres * 0.5f + 2f));
            for (int part = 0; part < parts; part++)
            {
                chunk.Properties[part] = new MaterialPropertyBlock();
                chunk.Properties[part].SetBuffer(s_Patches, chunk.Buffer);
                chunk.Properties[part].SetInteger(s_First, first[part]);
            }
            return chunk;
        }

        /// <summary>World height and the slope part of the ground normal at a place in the tile.</summary>
        float Ground(float x, float z, out float nx, out float nz)
        {
            int last = m_Heights.GetLength(0) - 1;
            float spacing = m_Size.x / last, fx = Mathf.Clamp(x / spacing, 0f, last - 0.001f), fz = Mathf.Clamp(z / spacing, 0f, last - 0.001f);
            int i = (int)fx, j = (int)fz;
            fx -= i;
            fz -= j;
            float a = m_Heights[j, i], b = m_Heights[j, i + 1], c = m_Heights[j + 1, i], d = m_Heights[j + 1, i + 1];
            float ex = Mathf.Lerp(b - a, d - c, fz) * m_Size.y / spacing, ez = Mathf.Lerp(c - a, d - b, fx) * m_Size.y / spacing;
            float up = 1f / Mathf.Sqrt(1f + ex * ex + ez * ez);
            nx = -ex * up;
            nz = -ez * up;
            return m_Origin.y + Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz) * m_Size.y;
        }

        /// <summary>Soft noise 0..1 over the land, one value per metre of its scale.</summary>
        static float Noise(float x, float z)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
            float u = x - i, v = z - j;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Corner(i, j), Corner(i + 1, j), u), Mathf.Lerp(Corner(i, j + 1), Corner(i + 1, j + 1), u), v);
        }

        static float Corner(int i, int j) => (Hash((uint)i, (uint)j, 911u) >> 8) / 16777216f;

        static uint Hash(uint x, uint z, uint n)
        {
            uint h = x * 0x85EBCA77u ^ z * 0xC2B2AE3Du ^ n * 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }

        /// <summary>Next random number 0..1 of a sequence.</summary>
        static float Part(ref uint h)
        {
            h = h * 1664525u + 1013904223u;
            return (h >> 8) / 16777216f;
        }
    }
}
