using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// What the scene's reflections show where no place's sky has been baked for steel (<see cref="EnvSteel"/>): the place's own ambient light, as a small
    /// cube (up the sky colour, round the horizon the equator's, down the ground's; a flat ambient everywhere alike). Before this the scenes reflected
    /// Unity's default procedural skybox, a bright blue-white sky no place draws: in a dim place (a night, a hall) skin and cloth took a milky veil from it.
    /// Published when a place is lit, when its steel's cube is baked and when it is let go (<see cref="EnvSteel"/>). In the official look the ambient is the
    /// page's light probe (uHacsSH, the nine coefficients in the JS axes), so the cube is its radiance (irradiance / pi); the steel's own cube (a hall's
    /// mirror of its lamps and walls, the open air's sky and land) is no longer the scene's: only steel takes it (uHacsSteelCube, HacsEnvLit.cginc), not skin.
    /// </summary>
    public static class AmbientReflection
    {
        public const int Size = 8;
        private static Cubemap _map;

        /// <summary>Whether the scene's reflection is this one (or the default skybox, or none): a place being lit may put its ambient in.</summary>
        public static bool Replaceable =>
            RenderSettings.defaultReflectionMode == DefaultReflectionMode.Skybox || RenderSettings.customReflectionTexture == null || (_map != null && RenderSettings.customReflectionTexture == _map);

        /// <summary>The probe's radiance along <paramref name="dirUnity"/> (Unity axes): HacsEnv.cginc HacsProbeIrradiance over pi; <paramref name="sh"/> nine rgb coefficients, JS axes.</summary>
        public static Color ProbeRadiance(Vector3 dirUnity, Vector4[] sh)
        {
            float x = dirUnity.x, y = dirUnity.y, z = -dirUnity.z;
            Vector4 r = sh[0] * 0.886227f + sh[1] * (2f * 0.511664f * y) + sh[2] * (2f * 0.511664f * z) + sh[3] * (2f * 0.511664f * x)
                + sh[4] * (2f * 0.429043f * x * y) + sh[5] * (2f * 0.429043f * y * z) + sh[6] * (0.743125f * z * z - 0.247708f)
                + sh[7] * (2f * 0.429043f * x * z) + sh[8] * (0.429043f * (x * x - y * y));
            return new Color(Mathf.Max(0, r.x), Mathf.Max(0, r.y), Mathf.Max(0, r.z), 1) * (1f / Mathf.PI);
        }

        /// <summary>The ambient's radiance looking along <paramref name="dir"/> (unit, y up): Trilight blends sky, equator and ground by height; Flat (and any other) the flat colour.</summary>
        public static Color ColourFor(Vector3 dir, AmbientMode mode, Color sky, Color equator, Color ground, Color flat)
        {
            if (mode != AmbientMode.Trilight) return flat;
            float y = Mathf.Clamp(dir.y, -1f, 1f);
            return y >= 0 ? Color.Lerp(equator, sky, y) : Color.Lerp(equator, ground, -y);
        }

        /// <summary>Make the scene's reflection the current ambient's cube (if <see cref="Replaceable"/>).</summary>
        public static void Publish()
        {
            using (LoadLap.Time("ambient reflection published")) Make();
        }

        private static void Make()
        {
            if (!Replaceable) return;
            if (_map == null) _map = new Cubemap(Size, TextureFormat.RGBAHalf, false) { name = "HacsAmbientReflection", hideFlags = HideFlags.HideAndDontSave };
            AmbientMode mode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor, flat = RenderSettings.ambientLight;
            if (mode == AmbientMode.Skybox) flat = sky;
            Vector4[] sh = Shader.GetGlobalFloat(EnvGlobals.HacsLook) > 0.5f ? Shader.GetGlobalVectorArray(EnvGlobals.HacsSH) : null;
            if (sh != null && sh.Length < 9) sh = null;
            var pixels = new Color[Size * Size];
            for (int face = 0; face < 6; face++)
            {
                for (int v = 0; v < Size; v++)
                    for (int u = 0; u < Size; u++)
                    {
                        float a = (u + 0.5f) / Size * 2 - 1, b = (v + 0.5f) / Size * 2 - 1;
                        Vector3 dir = Direction((CubemapFace)face, a, b);
                        // (the probe's coefficients are linear already; the RenderSettings colours are gamma)
                        pixels[v * Size + u] = sh != null ? ProbeRadiance(dir, sh) : ColourFor(dir, mode, sky, equator, ground, flat).linear;
                    }
                _map.SetPixels(pixels, (CubemapFace)face);
            }
            _map.Apply(false);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _map;
            RenderSettings.reflectionIntensity = 1f;
        }

        /// <summary>The direction through texel (a, b) in -1..1 of a cube face (Unity's convention).</summary>
        public static Vector3 Direction(CubemapFace face, float a, float b)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1, -b, -a).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1, -b, a).normalized;
                case CubemapFace.PositiveY: return new Vector3(a, 1, b).normalized;
                case CubemapFace.NegativeY: return new Vector3(a, -1, -b).normalized;
                case CubemapFace.PositiveZ: return new Vector3(a, -b, 1).normalized;
                default: return new Vector3(-a, -b, -1).normalized;
            }
        }
    }
}
