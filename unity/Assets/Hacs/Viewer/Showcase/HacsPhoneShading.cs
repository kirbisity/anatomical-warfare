using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The iPhone tier's cheaper shading (lane 6): the armour and helmets' finish reads its value noise from one texture fetch (HacsUrpForward.hlsl
    /// HacsFinishNoiseTex) in place of eight hashes a call, five calls a steel pixel. <see cref="Apply"/> sets the globals the shader reads: _HacsPhone
    /// (1 on the phone) and _HacsNoise, a 256x256 RG texture whose G is a value noise and whose R is the same noise 37, 17 texels on (one bilinear fetch
    /// gives two z slices of a 3D noise). Off, the PC's arithmetic noise is drawn as before.
    /// </summary>
    public static class HacsPhoneShading
    {
        public const int Size = 256, OffsetX = 37, OffsetY = 17;
        public static readonly int PhoneId = Shader.PropertyToID("_HacsPhone"), NoiseId = Shader.PropertyToID("_HacsNoise");
        private static Texture2D _noise;

        /// <summary>Is the phone's shading on now?</summary>
        public static bool On => Shader.GetGlobalFloat(PhoneId) > 0.5f;

        public static void Apply(bool phone)
        {
            if (phone)
            {
                if (_noise == null) _noise = MakeNoise(12345);
                Shader.SetGlobalTexture(NoiseId, _noise);
            }
            Shader.SetGlobalFloat(PhoneId, phone ? 1f : 0f);
        }

        /// <summary>The noise texture: G a white noise per texel (seeded), R the G of the texel (x + 37, y + 17), wrapping; bilinear, repeating, linear, no mips.</summary>
        public static Texture2D MakeNoise(int seed, bool readable = false)
        {
            var values = new byte[Size * Size];
            var random = new System.Random(seed);
            random.NextBytes(values);
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    byte g = values[y * Size + x];
                    byte r = values[((y + OffsetY) % Size) * Size + (x + OffsetX) % Size];
                    pixels[y * Size + x] = new Color32(r, g, 0, 255);
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
            {
                name = "HacsPhoneNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, !readable);
            return texture;
        }
    }
}
