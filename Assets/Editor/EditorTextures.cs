using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Shared editor generated textures.</summary>
    public static class EditorTextures
    {
        const string k_WhitePath = "Assets/_Game/Art/Textures/T_White.asset";

        const string k_PlaceholderPath = "Assets/_Game/Resources/" + Game.Util.PlaceholderMaterial.k_ResourceName + ".mat";

        /// <summary>Creates or refreshes the runtime placeholder material (URP Lit, white base map) in Resources.</summary>
        public static Material RuntimePlaceholderMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_PlaceholderPath);
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(k_PlaceholderPath)!);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, k_PlaceholderPath);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", White());
            material.SetFloat("_Smoothness", 0.2f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A 4 by 4 white texture asset. Builder materials always get a base map: with the SRP Batcher on Metal,
        /// a Lit material whose _BaseMap is empty showed the previous draw's texture (DECISIONS D-121).
        /// </summary>
        public static Texture2D White()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(k_WhitePath);
            if (texture != null) return texture;
            Directory.CreateDirectory(Path.GetDirectoryName(k_WhitePath)!);
            texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "White" };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, k_WhitePath);
            return texture;
        }
    }
}
