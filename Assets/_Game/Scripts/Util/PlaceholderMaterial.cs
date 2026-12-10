using UnityEngine;

namespace Game.Util
{
    /// <summary>
    /// The one material for shapes made at runtime (placeholder characters, weapon view models). A shape from
    /// CreatePrimitive gets Unity's default material, which a URP player build can render magenta; this asset
    /// lives in Resources so it always ships (DECISIONS D-124). Colour goes through a property block.
    /// </summary>
    public static class PlaceholderMaterial
    {
        public const string k_ResourceName = "M_RuntimePlaceholder";
        static Material s_Material;

        public static Material Shared => s_Material != null ? s_Material : s_Material = Resources.Load<Material>(k_ResourceName);

        /// <summary>Gives the renderer the shared placeholder material in the given colour.</summary>
        public static void Apply(Renderer renderer, Color color)
        {
            renderer.sharedMaterial = Shared;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
