using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Where the viewer's renderers that make their own materials (helmets, the land, the plants, the horses' tack) find a shader by name. The parity look finds
    /// them as it always did (Shader.Find); the showcase look (slice S1, Universal Render Pipeline) sets <see cref="Override"/> to answer with its URP twin of each,
    /// before the viewer is made. An override's answer is final: null means "none", and the caller does without (the land is not stood, as where the shader is not there).
    /// </summary>
    public static class ShaderLookup
    {
        /// <summary>Null (the parity look): Shader.Find. Else the shader for a name, or null for none.</summary>
        public static Func<string, Shader> Override;

        public static Shader Find(string name) => Override != null ? Override(name) : Shader.Find(name);
    }
}
