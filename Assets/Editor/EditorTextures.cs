using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Shared editor generated textures.</summary>
    public static class EditorTextures
    {
        const string k_WhitePath = "Assets/_Game/Art/Textures/T_White.asset";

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
