using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The awning as the sun's cookie (slice C1): where the forest's <see cref="ShowcaseGobo"/> is a noise of crowns, this is the velarium's own plan seen along the sun:
    /// each texel's ray is followed down the sun's way to the awning's sheet and asked whether it meets a width of linen, a gap between two, the open middle or the
    /// wall's rim. One tile over the whole bowl (clamped, not repeated). Every lit surface and the volumetric march (Shaders/Volumetric reads the same picture, its alpha
    /// the air's share) then agree where a shaft is: near-parallel slanted shafts between the widths, one great beam through the middle.
    /// PHASE 2: check the tile's placing against the real awning's shadow once (the cookie's u, v against the sun's own right and up).
    /// </summary>
    public sealed class ColosseumGobo
    {
        private Texture2D _texture;
        private string _made = "";

        public void Apply(Light sun, ColosseumLook look)
        {
            if (sun == null) return;
            bool on = look.GoboHalf > 0f && look.SailShade < 1f;
            Shader.SetGlobalFloat("_HacsGobo", on ? 1f : 0f);
            if (!on) { sun.cookie = null; return; }
            Vector3 middle = sun.transform.InverseTransformPoint(new Vector3(0f, look.Plan.RimY, 0f));
            var offset = new Vector2(middle.x, middle.y);
            string made = JsonUtility.ToJson(look.Plan) + "|" + look.GoboHalf + "|" + look.SailShade + "|" + look.SailAir + "|" + look.OculusAir + "|" + look.GoboSoft + "|" + look.RimShade + "|" + sun.transform.rotation;
            if (_texture == null || made != _made) { Make(sun.transform, offset, look); _made = made; }
            sun.cookie = _texture;
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(look.GoboHalf, look.GoboHalf);
            data.lightCookieOffset = offset;
        }

        /// <summary>The light let through at a point of the awning's sheet (the ellipse's share s, the angle t): x for the surfaces, y for the air. <paramref name="soft"/>: the edge, in the angle's own measure.</summary>
        public static Vector2 Through(ColosseumLook look, float s, float t, float softTurn, float softS)
        {
            ColosseumPlan p = look.Plan;
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.Oculus + softS, p.Oculus - softS, s));
            float turn = Mathf.PI * 2f / p.Sails;
            float f = Mathf.Repeat(t, turn) / turn;
            // (a width covers the bay's first 1 - gap; the rest is sky)
            float cloth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, softTurn, f)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - p.SailGap, 1f - p.SailGap - softTurn, f));
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.OuterS - softS, p.OuterS + softS, s));
            float surface = Mathf.Lerp(Mathf.Lerp(1f, look.SailShade, cloth), look.RimShade, rim);
            float air = Mathf.Lerp(Mathf.Lerp(1f, look.SailAir, cloth), 0f, rim);
            return new Vector2(Mathf.Lerp(surface, 1f, open), Mathf.Lerp(air, look.OculusAir, open));
        }

        private void Make(Transform sun, Vector2 offset, ColosseumLook look)
        {
            const int n = 1024;
            ColosseumPlan p = look.Plan;
            if (_texture == null)
                _texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Velarium", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color32[n * n];
            Vector3 way = sun.forward;
            float mean = (p.Rx + p.Rz) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // the texel's place in the sun's own frame (a tile lies over twice its size, its middle at the offset), then down the sun's way to the awning's sheet
                    var local = new Vector3(offset.x + ((x + 0.5f) / n * 2f - 1f) * look.GoboHalf, offset.y + ((y + 0.5f) / n * 2f - 1f) * look.GoboHalf, 0f);
                    Vector3 at = sun.TransformPoint(local);
                    float height = (p.MastY + p.RimY) * 0.5f, s = 1f, t = 0f;
                    for (int pass = 0; pass < 3; pass++)
                    {
                        Vector3 hit = Mathf.Abs(way.y) > 1e-4f ? at + way * ((height - at.y) / way.y) : at;
                        s = p.ShareOf(hit.x, hit.z); t = p.AngleOf(hit.x, hit.z);
                        height = ColosseumStone.SailHeight(p, Mathf.Clamp01(Mathf.InverseLerp(p.OuterS, p.Oculus, s)));
                    }
                    Vector2 through = Through(look, s, t, look.GoboSoft / Mathf.Max(0.5f, s * mean * Mathf.PI * 2f / p.Sails), look.GoboSoft / mean);
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(through.x) * 255f);
                    pixels[y * n + x] = new Color32(b, b, b, (byte)Mathf.RoundToInt(Mathf.Clamp01(through.y) * 255f));
                }
            _texture.SetPixels32(pixels);
            _texture.Apply(true);
        }

        public void Destroy()
        {
            Shader.SetGlobalFloat("_HacsGobo", 0f);
            if (_texture == null) return;
            if (Application.isPlaying) Object.Destroy(_texture); else Object.DestroyImmediate(_texture);
            _texture = null;
        }
    }
}
