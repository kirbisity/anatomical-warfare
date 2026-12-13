// The photo head's skin (slice G5a): src/photoface.js photoSkinMaterial, ported. Standard lighting (metallic 0), the face's albedo times its tone
// (_Color: the cast's skin over the atlas's neutral) times the vertex colours (the body's marks and the face's shadow, photohead.js), the head
// model's relief map in the lattice's own tangents with the face's fine relief (gain 0.5), age lines and pores laid over it, the shared roughness
// map, the detail masks (stubble, ruddiness, freckles, moles, wrinkles), the painted scalp and the beard's density, an open eye lit as an eye, and
// the sun let a way through the skin (PHOTO_FACES.scatter 0.5, in the lighting function). The eyelids, mouth and gaze are the page's own and are
// driven by uniforms (G5c); here they hold their rest values (lid open, mouth shut, gaze centred).
// _PAINTED (a crowd man's coarse head): no maps, Lambert on the vertex colours that paintFromFace and the scalp painted (face.js :654-662).
// Lane 2 (faces as drawn) departs from the page where the look gained: the sky the skin reflects is the place's ambient (not Unity's default skybox),
// the light through the skin is red-shifted, the flush of effort and a blotched bruise are drawn (_Flush, _Bruise), the eyes have a catchlight,
// the teeth are ivory, the age lines deeper.
// Built-in render pipeline, Gamma colour space (the JS page does no colour conversion either).
Shader "Hacs/Face"
{
    Properties
    {
        _Color ("Skin over the atlas neutral", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "gray" {}
        _Relief ("Relief (the head model's normal map)", 2D) = "bump" {}
        _Rough ("Roughness (green)", 2D) = "white" {}
        _Fine ("The face's own normal map (blue: where the eye is open)", 2D) = "bump" {}
        _Detail ("Detail masks", 2D) = "black" {}
        _Wrinkle ("Wrinkle map", 2D) = "bump" {}
        _Pores ("Pores", 2D) = "gray" {}
        _FineGain ("Fine relief gain", Float) = 0.5
        _Fill ("Ambient fill", Float) = 1
        _Scatter ("Light let through the skin", Float) = 0.5
        _Neutral ("Atlas neutral", Float) = 0.45
        _Seed ("Detail seed", Float) = 0
        _Stubble ("Stubble", Float) = 0
        _Freckles ("Freckles", Float) = 0
        _Moles ("Moles", Float) = 0
        _Redness ("Redness", Float) = 0
        _Wrinkles ("Wrinkles", Float) = 0
        _HairTint ("Hair over the skin", Vector) = (1, 1, 1, 0)
        _Hairline ("Hairline", Float) = 0.2
        _Temple ("Temple", Float) = 0
        _Sideburn ("Sideburn", Float) = 0.5
        _HairNape ("Nape", Float) = 0.64
        _HairDensity ("Hair density", Float) = 0
        _Crown ("Crown", Float) = 0
        _HairSeed ("Hair seed", Float) = 0
        _Beard ("Beard", Float) = 0
        _Mustache ("Mustache", Float) = 0
        _Lid ("Lid (0 open to 1 shut)", Float) = 0
        _Mouth ("Mouth (open, rest tall)", Vector) = (0, 1, 0, 0)
        _MouthBare ("Mouth bare", Vector) = (0, 0, 0, 0)
        _MouthBand ("Mouth band", Vector) = (0.69, 0.7, 0.05, 1)
        _Gaze ("Gaze", Vector) = (0, 0, 0, 0)
        _Flush ("Flush (effort, 0..1)", Float) = 0
        _Bruise ("Bruise (head damage times the bruise share)", Float) = 0
        _ScatterTint ("The colour light takes through the skin", Color) = (1, 0.62, 0.52, 1)
        _SkinEnv ("The sky's reflection on the skin (of the ambient)", Float) = 0.55
        _Catchlight ("The eyes' catchlight", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf HacsSkin vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma multi_compile _ _PAINTED
        #pragma target 3.5
        #include "HacsEnvLit.cginc"

        sampler2D _MainTex, _Relief, _Rough, _Fine, _Detail, _Wrinkle, _Pores;
        float4 _Color;
        float _FineGain, _Fill, _Scatter, _Neutral, _Seed, _Stubble, _Freckles, _Moles, _Redness, _Wrinkles;
        float4 _HairTint;
        float _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _HairSeed, _Beard, _Mustache;
        float _Lid;
        float4 _Mouth, _MouthBare, _MouthBand, _Gaze;
        float _Flush, _Bruise, _SkinEnv, _Catchlight;
        float4 _ScatterTint;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        // PHOTO_ATLAS
        static const float EyeU = 0.0668, EyeRow = 0.44, MouthRow = 0.70;
        static const float2 EyeHalf = float2(0.027, 0.013);

        void vert(inout appdata_full v) { }

        float sstep(float a, float b, float x)
        {
            float t = saturate((x - a) / (b - a));
            return t * t * (3.0 - 2.0 * t);
        }

        float faceHash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

        float faceNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(faceHash(i), faceHash(i + float2(1, 0)), f.x), lerp(faceHash(i + float2(0, 1)), faceHash(i + float2(1, 1)), f.x), f.y);
        }

        // photohair.js SCALP_GLSL
        float faceScalp(float2 uv)
        {
            float du = abs(uv.x - 0.5);
            float row = 1.0 - uv.y;
            float front = _Hairline + _Temple * sstep(0.03, 0.1, du) * (1.0 - sstep(0.12, 0.16, du));
            float side = lerp(front, _Sideburn, pow(sstep(0.115, 0.235, du), 1.7));
            float hairEdge = lerp(side, _HairNape, sstep(0.24, 0.32, du));
            hairEdge += (faceNoise(float2(uv.x * 140.0, _HairSeed)) - 0.5) * 0.022 + (faceNoise(float2(uv.x * 600.0, _HairSeed + 7.0)) - 0.5) * 0.008 + (faceNoise(float2(uv.x * 34.0, _HairSeed + 3.0)) - 0.5) * 0.026;
            float ear = sstep(1.0, 0.6, length(float2((du - 0.258) / 0.035, (row - 0.48) / 0.09)));
            float crown = 1.0 - _Crown * sstep(0.16, 0.0, row) * (0.6 + 0.4 * faceNoise(uv * float2(300.0, 150.0)));
            float fade = 0.085 * sstep(0.26, 0.34, du);
            float edge = sstep(hairEdge + 0.02, hairEdge - 0.034 - fade, row);
            float2 hairCell = uv * float2(1400.0, 700.0);
            float perPixel = max(fwidth(hairCell.x), fwidth(hairCell.y));
            float hairs = lerp(step(faceHash(floor(hairCell) * 0.37 + _HairSeed), edge * 1.15), min(1.0, edge * 1.15), sstep(0.35, 1.0, perPixel)) * step(0.002, edge);
            return lerp(hairs, 1.0, sstep(hairEdge - 0.02 - fade, hairEdge - 0.06 - fade, row)) * (1.0 - ear) * crown * _HairDensity;
        }

        // The sun let a way through the skin: the term the light's cosine is replaced by (PHOTO_FACES.scatter), the whole no brighter for it.
        half4 LightingHacsSkin(SurfaceOutputStandard s, half3 viewDir, UnityGI gi)
        {
        #ifdef _PAINTED
            return LightingStandard(s, viewDir, gi);
        #else
            half4 c = LightingStandard(s, viewDir, gi);
            half nl = dot(s.Normal, gi.light.dir);
            half wrap = saturate((nl + _Scatter) / ((1.0 + _Scatter) * (1.0 + _Scatter)));
            // (lane 2: the light let through the skin comes out red, as blood colours it: the terminator warm, not grey; the most where the light grazes)
            half3 through = lerp(half3(1, 1, 1), _ScatterTint.rgb, saturate(1.0 - abs(nl) * 1.6));
            c.rgb += s.Albedo * gi.light.color * through * max(0.0, wrap - saturate(nl));
            return c;
        #endif
        }

        void LightingHacsSkin_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(s, data, gi);
            // the official look: the page's light probe (three r128: irradiance / pi times the albedo), as the other skins have it
            if (uHacsLook > 0.5) gi.indirect.diffuse = HacsProbeIrradiance(s.Normal) / UNITY_PI * s.Occlusion;
        #ifndef _PAINTED
            gi.indirect.diffuse *= _Fill;
            // (lane 2: the sky the skin reflects is the place's own ambient seen along the reflection, not Unity's default skybox, which no place draws:
            // that cube's bright blue-white made a milky veil over every face, frosting the brows, lids and lips)
            float3 seen = reflect(-data.worldViewDir, s.Normal);
            float3 sky = uHacsLook > 0.5 ? HacsProbeIrradiance(seen) / UNITY_PI : ShadeSH9(float4(seen, 1.0));
            gi.indirect.specular = max(0.0, sky) * _SkinEnv * s.Occlusion;
        #endif
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
        #ifdef _PAINTED
            o.Albedo = IN.color.rgb;
            o.Metallic = 0;
            o.Smoothness = 0;
            o.Alpha = 1;
        #else
            float2 uv = IN.uv_MainTex;
            // Where the eye is open (the face's own map says), and the upper lid's shade along its top.
            float faceEyeOpen = 1.0 - tex2D(_Fine, uv).b;
            float2 eyeAt = (float2(abs(uv.x - 0.5), uv.y) - float2(EyeU, 1.0 - EyeRow)) / EyeHalf;
            float eyeIn = sstep(0.0, 0.4, 1.0 - dot(eyeAt, eyeAt) / 1.7);
            float4 texel = tex2D(_MainTex, uv - _Gaze.xy * EyeHalf * eyeIn * sstep(0.3, 0.7, faceEyeOpen));
            texel.rgb *= 1.0 - 0.35 * faceEyeOpen * tex2D(_Fine, uv + float2(0.0, 0.006)).b;
            float4 area = tex2D(_Detail, uv);
            // Skin grain; ruddy nose and cheeks; stubble; freckles; moles; age lines.
            texel.rgb *= 1.0 + (tex2D(_Pores, uv * float2(40.0, 20.0)).b - 0.5) * 0.12 * area.a;
            texel.rgb = lerp(texel.rgb, texel.rgb * float3(1.05, 0.88, 0.88), area.g * _Redness);
            float hairDot = step(0.5, faceHash(floor(uv * float2(1100.0, 550.0)) + _Seed));
            texel.rgb *= lerp(float3(1, 1, 1), _HairTint.rgb, area.r * _Stubble * (0.3 + 0.55 * hairDot));
            float2 freckleCell = uv * float2(560.0, 280.0);
            float freckle = step(faceHash(floor(freckleCell) + _Seed * 1.7), 0.2) * sstep(0.42, 0.18, length(frac(freckleCell) - 0.5));
            texel.rgb *= 1.0 - float3(0.12, 0.17, 0.2) * freckle * _Freckles * area.a;
            float2 moleCell = uv * float2(110.0, 55.0);
            float mole = step(faceHash(floor(moleCell) + _Seed * 3.3), _Moles) * sstep(0.2, 0.1, length(frac(moleCell) - 0.5));
            texel.rgb *= 1.0 - float3(0.45, 0.5, 0.5) * mole * area.a;
            // (lane 2: age lines deeper than the page's 0.1 and 0.2, which left a man of 75 with a 30-year-old's skin)
            texel.rgb *= 1.0 - area.b * _Wrinkles * 0.2;
            // The scalp's hair, painted to an irregular hairline, and a beard's or moustache's density under its cards.
            float strandTone = faceNoise(float2(uv.x * 900.0, (1.0 - uv.y) * 45.0 + _HairSeed));
            float3 hairTone = _HairTint.rgb * _Neutral * (0.65 + 0.7 * strandTone);
            float scalp = faceScalp(uv);
            texel.rgb = lerp(texel.rgb, hairTone, scalp);
            float beardCover = area.r * saturate(_Beard + _Mustache * step(1.0 - uv.y, MouthRow - 0.006));
            texel.rgb = lerp(texel.rgb, hairTone, beardCover * (0.5 + 0.45 * step(0.45, faceHash(floor(uv * float2(1100.0, 550.0)) + _Seed))));
            // The eyelids: down over each eye's opening from its top as far as _Lid, in the face's own skin from above the eye, the lashes along the lid's edge.
            float lidDown = 0.0;
            for (int side = -1; side <= 1; side += 2)
            {
                float2 eye = float2(0.5 + side * EyeU, 1.0 - EyeRow);
                float2 d = (uv - eye) / float2(EyeHalf.x * 1.25, EyeHalf.y * 1.6);
                float lidEdge = d.y - (1.0 - 2.0 * _Lid);
                float lidOver = sstep(0.0, 0.25, 1.0 - tex2D(_Fine, uv).b);
                if (_Lid > 0.02 && dot(d, d) < 2.5)
                {
                    for (int rung = 1; rung <= 4; rung++)
                        lidOver = max(lidOver, (1.0 - 0.22 * rung) * sstep(0.0, 0.25, 1.0 - tex2D(_Fine, uv - float2(0.0, EyeHalf.y * 1.1 * 0.25 * rung)).b));
                }
                float shut = step(dot(d, d), 2.5) * step(0.0, lidEdge) * step(0.02, _Lid) * lidOver;
                float3 lidPaint = tex2D(_MainTex, float2(uv.x, eye.y - 0.042 + (uv.y - eye.y) * 0.4)).rgb * 0.96;
                float lidRim = 1.0 - (1.0 - tex2D(_Fine, uv - float2(0.0, EyeHalf.y * 0.2)).b);
                float lash = max(1.0 - sstep(0.0, 0.2, lidEdge), lidRim * sstep(0.0, 0.25, faceEyeOpen));
                lidPaint *= 1.0 - 0.7 * lash;
                texel.rgb = lerp(texel.rgb, lidPaint, shut);
                faceEyeOpen *= 1.0 - shut;
                lidDown = max(lidDown, shut);
            }
            // (lane 2) The flush of effort: blood up in the cheeks, nose and ears (the detail map's ruddy areas, and some over the whole face).
            float flushAt = saturate(0.35 + area.g * 0.9) * (1.0 - scalp) * (1.0 - faceEyeOpen);
            texel.rgb *= lerp(float3(1, 1, 1), float3(1.06, 0.8, 0.78), saturate(_Flush) * flushAt);
            // A bruised head: blotches round the eyes, over the cheekbones and the brow, not the whole face (_Bruise: the damage times the bruise share, at most 0.6).
            float bruiseK = saturate(_Bruise / 0.6);
            if (bruiseK > 0.001)
            {
                float2 bp = float2(abs(uv.x - 0.5), 1.0 - uv.y);
                float socket = exp(-pow((bp.x - EyeU) / 0.05, 2.0) - pow((bp.y - EyeRow - 0.012) / 0.035, 2.0));
                float cheekbone = exp(-pow((bp.x - 0.12) / 0.045, 2.0) - pow((bp.y - 0.5) / 0.04, 2.0));
                float brow = exp(-pow((bp.x - 0.06) / 0.06, 2.0) - pow((bp.y - 0.36) / 0.03, 2.0));
                float side = uv.x > 0.5 ? 1.0 : 0.55 + 0.45 * faceHash(float2(_Seed, 2.0));
                float blot = saturate((socket + cheekbone * 0.8 + brow * 0.6) * side * (0.55 + 0.9 * faceNoise(uv * float2(90.0, 45.0) + _Seed)));
                float b = saturate(blot * bruiseK * 1.3) * (1.0 - scalp) * (1.0 - faceEyeOpen);
                texel.rgb *= lerp(float3(1, 1, 1), float3(0.72, 0.5, 0.62), b);
                texel.rgb *= lerp(float3(1, 1, 1), float3(1.05, 0.86, 0.9), bruiseK * 0.35 * (1.0 - scalp));
            }
            float3 albedo = _Color.rgb * texel.rgb * IN.color.rgb;
            // The mouth's inside: the lip line's strip, as far as the jaw has pulled it open here (rest: shut, nothing drawn).
            float mouthT = ((1.0 - uv.y) - _MouthBand.x) / (_MouthBand.y - _MouthBand.x);
            float mouthOut = abs(uv.x - 0.5) / _MouthBand.z;
            float mouthOpen = _Mouth.x * pow(max(0.0, 1.0 - mouthOut * mouthOut), _MouthBand.w);
            float mouthTall = _Mouth.y + mouthOpen;
            float mouthEdge = min(0.5, 0.8 / mouthTall);
            float mouthIn = step(0.0, mouthT) * step(mouthT, 1.0) * sstep(0.0, mouthEdge, mouthT) * sstep(0.0, mouthEdge, 1.0 - mouthT) * sstep(0.6, 3.0, mouthOpen);
            float mouthLens = mouthOpen / max(_Mouth.x, 1e-4);
            float mouthY = mouthT * mouthTall;
            float upperRow = 3.5 + _MouthBare.x * mouthLens;
            float lowerRow = 2.5 * sstep(5.0, 13.0, _MouthBare.z) + _MouthBare.y * mouthLens;
            float upperTeeth = 1.0 - sstep(upperRow - 0.6, upperRow, mouthY);
            float lowerTeeth = sstep(mouthTall - lowerRow, mouthTall - lowerRow + 0.6, mouthY) * step(upperRow, mouthY) * step(0.05, lowerRow);
            float teeth = max(upperTeeth, 0.85 * lowerTeeth) * (1.0 - sstep(0.54, 0.72, mouthOut)) * sstep(1.2, 3.0, mouthOpen);
            teeth *= 1.0 - 0.3 * sstep(0.44, 0.5, abs(frac((uv.x - 0.5) / 0.0165) - 0.5));
            // (lane 2: ivory teeth, not khaki, and the mouth's inside a deep red that darkens toward the throat)
            float3 inside = lerp(float3(0.16, 0.04, 0.04), float3(0.03, 0.006, 0.006), sstep(0.0, 0.5, min(mouthT, 1.0 - mouthT)) * sstep(0.2, 0.0, mouthOut));
            albedo = lerp(albedo, lerp(inside, float3(0.66, 0.6, 0.5), teeth), mouthIn);
            o.Albedo = albedo;
            o.Metallic = 0;
            // The relief: the head model's, the face's own fine relief, age lines and pores over it; flat over an open eye, a shut lid and the mouth's inside.
            float3 mapN = tex2D(_Relief, uv).xyz * 2.0 - 1.0;
            mapN.xy += (tex2D(_Fine, uv).xy * 2.0 - 1.0) * _FineGain;
            mapN.xy += (tex2D(_Wrinkle, uv).xy * 2.0 - 1.0) * _Wrinkles * 0.45;
            mapN.xy += (tex2D(_Pores, uv * float2(40.0, 20.0)).xy * 2.0 - 1.0) * 0.5 * area.a;
            mapN = lerp(mapN, float3(0, 0, 1), max(max(faceEyeOpen, lidDown), mouthIn));
            mapN.x += (faceNoise(float2(uv.x * 900.0, (1.0 - uv.y) * 45.0 + _HairSeed)) - 0.5) * 1.2 * scalp;
            o.Normal = normalize(mapN);
            float roughness = tex2D(_Rough, uv).g;
            roughness = lerp(roughness, 0.12, faceEyeOpen);
            roughness = lerp(roughness, 0.45, mouthIn);
            // The eyes' catchlight: the sky's bright spot on the wet cornea, above and beside the iris (it moves with the gaze, the lids cover it).
            float glintAt = 0.0;
            for (int eyeSide = -1; eyeSide <= 1; eyeSide += 2)
            {
                // (the same side of each eye: one light, seen in both)
                float2 g = (uv - float2(0.5 + eyeSide * EyeU + 0.0035, 1.0 - EyeRow + 0.0045) - _Gaze.xy * EyeHalf) / float2(0.0042, 0.0058);
                glintAt = max(glintAt, sstep(1.0, 0.25, dot(g, g)));
            }
            o.Emission = _Catchlight * glintAt * sstep(0.4, 0.8, faceEyeOpen) * float3(0.95, 0.97, 1.0) * (uHacsLook > 0.5 ? HacsProbeIrradiance(float3(0, 1, 0)) / UNITY_PI : ShadeSH9(float4(0, 1, 0, 1)));
            o.Smoothness = 1.0 - roughness;
            o.Alpha = 1;
        #endif
        }
        ENDCG
    }
    Fallback Off
}
