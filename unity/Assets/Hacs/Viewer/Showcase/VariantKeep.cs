using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Materials the player build holds only so that their shader variants are kept (slice LS7). The showcase makes materials in code and turns keywords on
    /// (a particle material's _SURFACE_TYPE_TRANSPARENT and _BLENDMODE_ADD, the Lit shader's _NORMALMAP, the leaf's _GLOW); a variant no material of the build uses is
    /// stripped, and the particle then draws opaque or magenta. The editor has every variant, so nothing is held there: the player build makes this asset under
    /// Resources, builds, and removes it (PlayerBuild).
    /// </summary>
    public sealed class VariantKeep : ScriptableObject
    {
        public const string ResourcesName = "hacs-variantkeep";
        public Material[] Materials = System.Array.Empty<Material>();
    }
}
