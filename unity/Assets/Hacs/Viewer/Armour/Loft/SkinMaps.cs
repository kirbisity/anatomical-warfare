using System;
using System.Globalization;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary><see cref="SkinRelief"/>'s maps as textures, and a bare skin's material given them and its own <see cref="SkinBuild"/> (HacsUrpForward.hlsl, HacsSkinRelief).</summary>
    public static class SkinMaps
    {
        private static readonly int SlopesId = Shader.PropertyToID("_SkinSlopes"), FormId = Shader.PropertyToID("_SkinForm"), BuildId = Shader.PropertyToID("_SkinBuild");
        private static readonly Texture2D[] Slopes = new Texture2D[2], Form = new Texture2D[2];

        /// <summary>How much of the true height is drawn (-hacsSkinRelief n; 0: the plain skin).</summary>
        public static float Strength = Asked();

        private static float Asked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? Array.Empty<string>();
            int at = Array.IndexOf(args, "-hacsSkinRelief");
            return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : 1.3f;
        }

        /// <summary>A bare body's shine: x the sun's broad satin band over a muscle, y the sky's dim mirror, z the small sharp glint, w how deep and red the hollows are (-hacsSkinShine x,y,z,w; 0,0,0,0: as before).</summary>
        public static Vector4 Shine = ShineAsked();
        private static readonly int ShineId = Shader.PropertyToID("_HacsSkinShine");

        private static Vector4 ShineAsked()
        {
            var shine = new Vector4(3.2f, 0.9f, 0.8f, 0.9f);
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? Array.Empty<string>();
            int at = Array.IndexOf(args, "-hacsSkinShine");
            if (at < 0 || at + 1 >= args.Length) return shine;
            string[] parts = args[at + 1].Split(',');
            for (int i = 0; i < 4 && i < parts.Length; i++) if (float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float n)) shine[i] = n;
            return shine;
        }

        /// <summary>The main thread; the maps wait on their worker, begun with the first paint of a body of that sex.</summary>
        public static void Set(Material material, SkinBuild build, bool female)
        {
            if (build == null) return;
            int sex = female ? 1 : 0;
            if (Slopes[sex] == null)
            {
                SkinRelief.Maps maps = SkinRelief.Of(female).Result;
                var halves = new ushort[maps.Slopes.Length];
                // (in millimetres a texel: a half holds them finely)
                for (int i = 0; i < halves.Length; i++) halves[i] = Mathf.FloatToHalf(maps.Slopes[i] * 1000f);
                Slopes[sex] = Map(TextureFormat.RGBAHalf, "slopes", texture => texture.SetPixelData(halves, 0));
                Form[sex] = Map(TextureFormat.RGBA32, "form", texture => texture.SetPixelData(maps.Form, 0));
            }
            var rows = new Vector4[SkinBuild.Regions];
            for (int r = 0; r < rows.Length; r++) rows[r] = new Vector4(build.Muscle[r] * Strength, build.Bone[r] * Strength, 0f, 0f);
            material.SetTexture(SlopesId, Slopes[sex]);
            material.SetTexture(FormId, Form[sex]);
            material.SetVectorArray(BuildId, rows);
            SetShine();
        }

        /// <summary>The shine is every skin's: the bodies', the hands' and feet's, and a face's where it meets the neck.</summary>
        public static void SetShine() => Shader.SetGlobalVector(ShineId, Shine);

        private static Texture2D Map(TextureFormat format, string name, Action<Texture2D> fill)
        {
            // (three levels: past them the tiles run into each other, and the shader has let the relief go)
            var texture = new Texture2D(SkinRelief.Width, SkinRelief.Height, format, 3, true)
            {
                name = "Hacs skin " + name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            fill(texture);
            texture.Apply(true, true);
            return texture;
        }
    }
}
