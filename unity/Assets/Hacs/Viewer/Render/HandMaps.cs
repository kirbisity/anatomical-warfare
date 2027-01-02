using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary><see cref="HandSkin"/>'s maps as textures, for every bare hand and foot (HacsUrpForward.hlsl, HacsHandRelief), and a man's own share of them.</summary>
    public static class HandMaps
    {
        public static readonly int BuildId = Shader.PropertyToID("_SkinHand");
        private static readonly int SlopesId = Shader.PropertyToID("_HandSlopes"), FormId = Shader.PropertyToID("_HandForm");
        private static Texture2D _slopes, _form;

        /// <summary>How much of the tendons and of the bones his hands show over an ordinary man's (the shader's own 0.35 and none).</summary>
        public static Vector4 Build(SkinBuild build) => new Vector4((HandSkin.Shows(build.Muscle[2], build.Bone[2]) - 0.35f) * SkinMaps.Strength, build.Bone[2] * SkinMaps.Strength, 0f, 0f);

        /// <summary>The main thread; waits on the worker that draws them, begun with the renderer.</summary>
        public static void Set()
        {
            if (_slopes == null)
            {
                HandSkin.Maps maps = HandSkin.Of().Result;
                var halves = new ushort[maps.Slopes.Length];
                // (in millimetres a texel: a half holds them finely)
                for (int i = 0; i < halves.Length; i++) halves[i] = Mathf.FloatToHalf(maps.Slopes[i] * 1000f);
                _slopes = Map(TextureFormat.RGBAHalf, "slopes");
                _slopes.SetPixelData(halves, 0);
                _slopes.Apply(true, true);
                _form = Map(TextureFormat.RGBA32, "form");
                _form.SetPixelData(maps.Form, 0);
                _form.Apply(true, true);
            }
            Shader.SetGlobalTexture(SlopesId, _slopes);
            Shader.SetGlobalTexture(FormId, _form);
            SkinMaps.SetShine();
        }

        private static Texture2D Map(TextureFormat format, string name) => new Texture2D(HandSkin.Size, HandSkin.Size, format, 3, true)
        {
            name = "Hacs hands " + name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
    }
}
