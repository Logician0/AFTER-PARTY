using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Shared import code for the converted Sketchfab models (D-138): the manifest written by
    /// tools/art/blender_sketchfab.py and paint_sketchfab.py, and URP Lit materials built from its entries.
    /// </summary>
    public static class ImportedModels
    {
        [System.Serializable]
        public class Manifest
        {
            public string kind, root;
            public float scale = 1f, ground;
            public float[] size;
            public string[] clips;
            public MaterialEntry[] materials;
            public int tris;

            /// <summary>Width, height, length in metres (x, y, z in Unity).</summary>
            public Vector3 Size => size != null && size.Length == 3 ? new Vector3(size[0], size[1], size[2]) : Vector3.one;
        }

        [System.Serializable]
        public class MaterialEntry
        {
            public string name, diff, zdiff, nor, mr, alpha;
            public float[] color;
            public float metal, rough;
        }

        /// <summary>Reads &lt;folder&gt;/&lt;id&gt;.json.</summary>
        public static Manifest Read(string folder, string id)
        {
            string path = $"{folder}/{id}.json";
            if (!File.Exists(path)) throw new FileNotFoundException("[ImportedModels] Missing " + path + " (run tools/art/paint_sketchfab.py)");
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
        }

        /// <summary>Finds a material entry by the name the FBX gave the submesh (Unity may append " (Instance)" etc.).</summary>
        public static MaterialEntry Find(Manifest manifest, string materialName)
        {
            foreach (MaterialEntry e in manifest.materials)
                if (e.name == materialName) return e;
            foreach (MaterialEntry e in manifest.materials)
                if (materialName.StartsWith(e.name) || e.name.StartsWith(materialName)) return e;
            return manifest.materials.Length > 0 ? manifest.materials[0] : null;
        }

        /// <summary>URP Lit material for one entry, saved in &lt;folder&gt;/Materials. Zombie uses the Z_ base map when present.</summary>
        public static Material Build(string folder, string id, MaterialEntry entry, bool zombie)
        {
            Directory.CreateDirectory($"{folder}/Materials");
            string suffix = zombie && !string.IsNullOrEmpty(entry.zdiff) ? "_Z" : "";
            string path = $"{folder}/Materials/M_{id}_{Clean(entry.name)}{suffix}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            bool clip = entry.alpha == "CLIP", blend = entry.alpha == "BLEND";
            string diff = zombie && !string.IsNullOrEmpty(entry.zdiff) ? entry.zdiff : entry.diff;
            Color colour = entry.color != null && entry.color.Length == 4 ? new Color(entry.color[0], entry.color[1], entry.color[2], entry.color[3]) : Color.white;
            m.SetTexture("_BaseMap", string.IsNullOrEmpty(diff) ? null : NatureAssets.Texture($"{folder}/{diff}", false, clip || blend, 2048));
            m.SetColor("_BaseColor", string.IsNullOrEmpty(diff) ? colour : new Color(1f, 1f, 1f, colour.a));
            if (!string.IsNullOrEmpty(entry.nor))
            {
                m.SetTexture("_BumpMap", NatureAssets.Texture($"{folder}/{entry.nor}", true, false, 1024));
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            if (!string.IsNullOrEmpty(entry.mr))
            {
                m.SetTexture("_MetallicGlossMap", NatureAssets.Texture($"{folder}/{entry.mr}", false, false, 1024));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f);
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", null);
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", entry.metal);
                m.SetFloat("_Smoothness", 1f - entry.rough);
            }
            if (zombie) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.45f)); // matted, dirty coats
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            if (clip)
            {
                m.SetFloat("_Cutoff", 0.45f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }
            else m.DisableKeyword("_ALPHATEST_ON");
            if (blend)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static string Clean(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Replace(' ', '_').Replace('#', '_').Replace('.', '_');
        }
    }
}
