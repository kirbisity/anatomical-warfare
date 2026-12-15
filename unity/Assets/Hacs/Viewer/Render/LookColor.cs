using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// (D61) The one door every look colour (skin, cloth, hair, armour paint, kit, coat, tack) goes through on its way to a shader. The project draws
    /// in linear colour space, and every look colour is an sRGB value (a hex from the records, the JS's palettes): handed to a shader as it is, it
    /// is read as linear and comes out lighter than meant (the silverback's #1f1e22 a mid grey, the macaque's #8a7656 cream). A colour that reaches
    /// the GPU through a vector, a vector array or a vertex colour is converted here. A colour set with <c>SetColor</c> (a Material's or a
    /// MaterialPropertyBlock's) or <c>material.color</c> is not: Unity converts those itself, and converting it here as well would draw it too dark.
    /// Alpha is never converted (it carries a weight: how much of the side colour a vertex takes, how thin the skin is).
    /// </summary>
    public static class LookColor
    {
        /// <summary>The power a multiple of a colour (a tint over a base, a gain, a shade) is raised to: sRGB is close to a 2.2 gamma, under which
        /// (base x m) in sRGB is base_linear x m^2.2 in linear.</summary>
        public const float Gamma = 2.2f;

        /// <summary>An sRGB colour as the linear value a shader wants; alpha kept.</summary>
        public static Color ToLinear(Color srgb) => new Color(Mathf.GammaToLinearSpace(srgb.r), Mathf.GammaToLinearSpace(srgb.g), Mathf.GammaToLinearSpace(srgb.b), srgb.a);

        public static Color ToLinear(Color32 srgb) => ToLinear((Color)srgb);

        /// <summary>A 0xrrggbb hex as the linear value; alpha 1.</summary>
        public static Color ToLinear(int hex) => ToLinear(new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255));

        /// <summary>A colour held as a vector (rgb sRGB, w kept) as the linear vector.</summary>
        public static Vector4 ToLinear(Vector4 srgb) => new Vector4(Mathf.GammaToLinearSpace(srgb.x), Mathf.GammaToLinearSpace(srgb.y), Mathf.GammaToLinearSpace(srgb.z), srgb.w);

        /// <summary>A single sRGB level (0..1) as linear.</summary>
        public static float ToLinear(float srgb) => Mathf.GammaToLinearSpace(srgb);

        /// <summary>Vertex colours as linear (float colours: 8 bits a channel in linear would band the darks).</summary>
        public static Color[] ToLinear(Color32[] srgb)
        {
            var linear = new Color[srgb.Length];
            for (int i = 0; i < srgb.Length; i++) linear[i] = ToLinear(srgb[i]);
            return linear;
        }

        public static List<Color> ToLinear(List<Color32> srgb)
        {
            var linear = new List<Color>(srgb.Count);
            ToLinear(srgb, linear);
            return linear;
        }

        /// <summary>The same into <paramref name="linear"/> (cleared first): a list reused, nothing allocated once it has grown.</summary>
        public static void ToLinear(List<Color32> srgb, List<Color> linear)
        {
            linear.Clear();
            for (int i = 0; i < srgb.Count; i++) linear.Add(ToLinear(srgb[i]));
        }

        /// <summary>A multiple of an sRGB colour (a gain over a base not known here; may pass 1) as the multiple of its linear value, by the 2.2 power:
        /// close for mid and light bases, too dark over a very dark one (use <see cref="Over"/> where the base is known).</summary>
        public static float Multiple(float srgbMultiple) => srgbMultiple <= 0f ? 0f : Mathf.Pow(srgbMultiple, Gamma);

        /// <summary>The linear multiple of <paramref name="underSrgb"/> that gives <paramref name="srgb"/>: exact, where the base a tint is over is known.</summary>
        public static float Over(float srgb, float underSrgb) => ToLinear(srgb) / Mathf.Max(1e-5f, ToLinear(underSrgb));

        /// <summary>Tints a vertex (rgb multiples of <paramref name="baseSrgb"/>, sRGB) as the multiples of its linear value: exact, the vertex drawn at linear(base x tint).</summary>
        public static float[] Multiples(float[] tint, Color baseSrgb)
        {
            var linear = new float[tint.Length];
            for (int i = 0; i < tint.Length; i++)
            {
                float under = i % 3 == 0 ? baseSrgb.r : i % 3 == 1 ? baseSrgb.g : baseSrgb.b;
                linear[i] = Over(tint[i] * under, under);
            }
            return linear;
        }

        public static Vector4 Multiple(Vector4 srgbMultiple) => new Vector4(Multiple(srgbMultiple.x), Multiple(srgbMultiple.y), Multiple(srgbMultiple.z), srgbMultiple.w);
    }
}
