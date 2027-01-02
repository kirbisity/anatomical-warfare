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
// Lane 2, after the Fable review 1 (2026-12-12): age shown (grey brows, mottling and spots, the nasolabial fold, thinner lips, a thinner hairline);
// a teeth row in shadow under the upper lip, darker at the corners, a lower row when the jaw drops, men's lips less saturated; the catchlight as strong
// as the key light, smaller and not the same in both eyes, whiter whites and a grey-pink inner corner; the photo's baked shadow under the nose and brow
// lifted; the bruise on one side (a darker blue-purple core, a yellow-green rim, the struck side's lid half down, a sheen); a faint lasting redness on
// cheeks, nose and ears; a second, sharper specular lobe on the forehead, nose and cheekbones; a tighter wrap and a faint warm fill under a weak key
// (a moon); and a hairline broken by a 4-6 mm noise (a stopgap until hair has volume).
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
        _BruiseSide ("Bruise side (0 seeded, 1 u above 0.5, -1 below, 2 front)", Float) = 0
        _ScatterTint ("The colour light takes through the skin", Color) = (1, 0.62, 0.52, 1)
        _SkinEnv ("The sky's reflection on the skin (of the ambient)", Float) = 0.55
        _Catchlight ("The eyes' catchlight", Float) = 0.5
        _Age ("Age (years)", Float) = 30
        _Female ("Female", Float) = 0
        _Sheen ("The second, sharper lobe's weight", Float) = 0.25
        _HairGrey ("The share of the hairs gone grey", Float) = 0
        _GreyTint ("A grey hair over the skin", Vector) = (1, 1, 1, 0)
        _Shaved ("A shaved pate (queue, sakayaki, kegul): drawn as stubble", Float) = 0
        // A made face (the face customiser, HeadRenderer.SetPaint): its surface sliders and its makeup. The defaults draw every other face as before.
        _NormalStrength ("Relief strength (a made face's)", Float) = 1
        _NormalBlend ("Relief blend (-1 bare .. 1 more fine relief)", Float) = 0
        _Luster ("Luster (the oily lobe's and the sky's reflection)", Float) = 1
        _RoughScale ("Roughness factor", Float) = 1
        _MkOn ("Makeup worn", Float) = 0
        _MkBlushC ("Makeup: blush", Vector) = (0, 0, 0, 0)
        _MkShadowC ("Makeup: eye shadow", Vector) = (0, 0, 0, 0)
        _MkCreaseC ("Makeup: crease", Vector) = (0, 0, 0, 0)
        _MkLipC ("Makeup: lip", Vector) = (0, 0, 0, 0)
        _MkLinerC ("Makeup: liner", Vector) = (0, 0, 0, 0)
        _MkContourC ("Makeup: contour", Vector) = (0, 0, 0, 0)
        _MkHighC ("Makeup: highlight", Vector) = (0, 0, 0, 0)
        _MkPaleC ("Makeup: pale base", Vector) = (0, 0, 0, 0)
        _MkBase ("Makeup: cover, finish, pale, under", Vector) = (0, 0, 0, 0)
        _MkFace ("Makeup: highlight, contour, brow, lashes", Vector) = (0, 0, 0, 0)
        _MkBlush ("Makeup: blush, row, out, size", Vector) = (0, 0, 0, 0)
        _MkBlushLift ("Makeup: blush lift", Float) = 0
        _MkShadow ("Makeup: shadow, reach, smoke, lower", Vector) = (0, 0, 0, 0)
        _MkShine ("Makeup: shimmer, metal", Vector) = (0, 0, 0, 0)
        _MkLiner ("Makeup: liner, wing, lower", Vector) = (0, 0, 0, 0)
        _MkLip ("Makeup: lip, gloss, gradient, over", Vector) = (0, 0, 0, 0)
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
        float _Flush, _Bruise, _BruiseSide, _SkinEnv, _Catchlight, _Age, _Female, _Sheen, _HairGrey, _Shaved;
        float4 _GreyTint;
        float4 _ScatterTint;
        float _HacsEyesAsBefore;
        float _NormalStrength, _NormalBlend, _Luster, _RoughScale, _MkOn, _MkBlushLift;
        float4 _MkBlushC, _MkShadowC, _MkCreaseC, _MkLipC, _MkLinerC, _MkContourC, _MkHighC, _MkPaleC;
        float4 _MkBase, _MkFace, _MkBlush, _MkShadow, _MkShine, _MkLiner, _MkLip;

        // Standard's output and the oily zone's weight (the second lobe's: forehead, nose, cheekbones)
        struct SurfaceOutputSkin
        {
            fixed3 Albedo;
            float3 Normal;
            half3 Emission;
            half Metallic;
            half Smoothness;
            half Occlusion;
            fixed Alpha;
            half Oily;
            half Eye;
            // (lane 2, owner 2026-12-13) how thin the skin is (the ears' rim: vertex alpha, one less it): light from behind comes through it red
            half Thin;
        };

        SurfaceOutputStandard Std(SurfaceOutputSkin s)
        {
            SurfaceOutputStandard o;
            o.Albedo = s.Albedo; o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic; o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha;
            return o;
        }

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutputSkin o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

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
            // (lane 2: a hairline broken by a 2D noise some 5 mm deep (the atlas's row is about 270 mm): tufts and gaps, not a ruled edge; thinner with age)
            hairEdge += (faceNoise(float2(uv.x * 420.0, row * 210.0 + _HairSeed)) - 0.5) * 0.02 + (faceNoise(float2(uv.x * 1500.0, row * 750.0 + _HairSeed * 3.0)) - 0.5) * 0.008;
            float edge = sstep(hairEdge + 0.02, hairEdge - 0.034 - fade, row);
            edge *= 1.0 - 0.35 * sstep(55.0, 80.0, _Age) * sstep(hairEdge - 0.06, hairEdge, row);
            float2 hairCell = uv * float2(1400.0, 700.0);
            float perPixel = max(fwidth(hairCell.x), fwidth(hairCell.y));
            float hairs = lerp(step(faceHash(floor(hairCell) * 0.37 + _HairSeed), edge * 1.15), min(1.0, edge * 1.15), sstep(0.35, 1.0, perPixel)) * step(0.002, edge);
            return lerp(hairs, 1.0, sstep(hairEdge - 0.02 - fade, hairEdge - 0.06 - fade, row)) * (1.0 - ear) * crown * _HairDensity;
        }

        // (lane hair) Where a man's own hairline would put hair (a short cut's: photohair.js, no balding): on a shaved pate, what is shaved to stubble.
        float faceNaturalScalp(float2 uv)
        {
            float du = abs(uv.x - 0.5);
            float row = 1.0 - uv.y;
            float front = 0.215 + 0.02 * sstep(0.03, 0.1, du) * (1.0 - sstep(0.12, 0.16, du));
            float side = lerp(front, 0.5, pow(sstep(0.115, 0.235, du), 1.7));
            float hairEdge = lerp(side, 0.66, sstep(0.24, 0.32, du));
            hairEdge += (faceNoise(float2(uv.x * 140.0, _HairSeed + 11.0)) - 0.5) * 0.016;
            float ear = sstep(1.0, 0.6, length(float2((du - 0.258) / 0.035, (row - 0.48) / 0.09)));
            return sstep(hairEdge + 0.012, hairEdge - 0.02, row) * (1.0 - ear);
        }

        // A made face's makeup (photoface.js makeupGLSL's helpers). The texel is linear and _Neutral is the atlas's neutral made linear, so a ratio of colours is
        // the page's ratio made linear; a factor the page multiplies a colour by is raised to 2.2 here (mkLay's shade's bounds, the lifts and darkenings).
        float mkLum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
        float mkSq(float x) { return x * x; }
        float mkEllipse(float2 p, float2 c, float2 r) { return length((p - c) / r); }
        float mkBlob(float2 p, float2 c, float2 r) { float2 d = (p - c) / r; return exp(-dot(d, d)); }
        float2 mkSegment(float2 p, float2 a, float2 b) { float2 ab = b - a; float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-8)); return float2(length(p - a - ab * t), t); }
        float mkFall(float near, float far, float x) { return 1.0 - sstep(near, far, x); }
        float3 mkLay(float3 base, float3 pigment, float a)
        {
            float shade = clamp(sqrt(mkLum(base) / max(_Neutral, 1e-4)), 0.27, 1.78);
            return lerp(base, pigment * shade, saturate(a));
        }

        // The sun let a way through the skin: the term the light's cosine is replaced by (PHOTO_FACES.scatter), the whole no brighter for it.
        half Key(half3 light) { return dot(light, half3(0.3, 0.59, 0.11)); }

        half4 LightingHacsSkin(SurfaceOutputSkin so, half3 viewDir, UnityGI gi)
        {
            SurfaceOutputStandard s = Std(so);
        #ifdef _PAINTED
            return LightingStandard(s, viewDir, gi);
        #else
            half4 c = LightingStandard(s, viewDir, gi);
            half nl = dot(s.Normal, gi.light.dir);
            // (lane 2: under a weak key (a moon at 0.35: its brightness about 0.2, a low sun's 0.4) the wrap is tighter, 0.3, so the face keeps its form)
            half scatter = lerp(0.3, _Scatter, saturate((Key(gi.light.color) - 0.22) / 0.13));
            half wrap = saturate((nl + scatter) / ((1.0 + scatter) * (1.0 + scatter)));
            // (lane 2: the light let through the skin comes out red, as blood colours it: the terminator warm, not grey; the most where the light grazes)
            half3 through = lerp(half3(1, 1, 1), _ScatterTint.rgb, saturate(1.0 - abs(nl) * 1.6));
            c.rgb += s.Albedo * gi.light.color * through * max(0.0, wrap - saturate(nl));
            // (lane 2) A second, sharper lobe where skin is oily (forehead, nose, cheekbones): smoothness 0.6, a quarter's weight.
            half3 h = normalize(gi.light.dir + viewDir);
            half nh = saturate(dot(s.Normal, h));
            half power = 120.0;
            half fresnel = 0.028 + 0.972 * pow(1.0 - saturate(dot(h, viewDir)), 5.0);
            c.rgb += gi.light.color * (so.Oily * _Sheen * (power + 8.0) / 25.13 * pow(nh, power) * saturate(nl) * fresnel);
            // (lane 2, owner 2026-12-13) the ear's rim lit through from behind, red, and a little of it always (the ear's thin cartilage glows on any side)
            half behind = pow(saturate(dot(viewDir, -normalize(gi.light.dir + s.Normal * 0.4))), 3.0);
            c.rgb += so.Thin * s.Albedo * gi.light.color * _ScatterTint.rgb * _ScatterTint.rgb * (behind * 1.2 + 0.2 * saturate(1.0 - nl));
            return c;
        #endif
        }

        void LightingHacsSkin_GI(SurfaceOutputSkin so, UnityGIInput data, inout UnityGI gi)
        {
            SurfaceOutputStandard s = Std(so);
            LightingStandard_GI(s, data, gi);
            // the official look: the page's light probe (three r128: irradiance / pi times the albedo), as the other skins have it
            if (uHacsLook > 0.5) gi.indirect.diffuse = HacsProbeIrradiance(s.Normal) / UNITY_PI * s.Occlusion;
        #ifndef _PAINTED
            gi.indirect.diffuse *= _Fill;
            // (a made face's luster: how much of the sky its skin throws back)
            gi.indirect.specular *= _Luster;
            // (lane 2: a faint warm fill from the key's other side under a weak key: a fire or a lamp somewhere, so a moonlit face is not one flat grey brown)
            half weak = 1.0 - saturate((Key(data.light.color) - 0.22) / 0.13);
            float3 fillDir = normalize(float3(-data.light.dir.x, 0.25, -data.light.dir.z) + float3(0, 1e-3, 0));
            // (and the hall's flat ambient shaped by the key's side, so the moon gives the face a lit and a shaded half)
            gi.indirect.diffuse *= lerp(1.0, 0.45 + 0.8 * saturate(dot(s.Normal, data.light.dir) * 0.5 + 0.5), weak);
            gi.indirect.diffuse += half3(1.0, 0.72, 0.5) * 0.07 * weak * saturate(dot(s.Normal, fillDir) * 0.7 + 0.3) * s.Occlusion;
            // (lane 2: the sky the skin reflects is the place's own ambient seen along the reflection, not Unity's default skybox, which no place draws:
            // that cube's bright blue-white made a milky veil over every face, frosting the brows, lids and lips)
            float3 seen = reflect(-data.worldViewDir, s.Normal);
            float3 sky = uHacsLook > 0.5 ? HacsProbeIrradiance(seen) / UNITY_PI : ShadeSH9(float4(seen, 1.0));
            gi.indirect.specular = max(0.0, sky) * _SkinEnv * s.Occlusion;
        #endif
        }

        float lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

        void surf(Input IN, inout SurfaceOutputSkin o)
        {
        #ifdef _PAINTED
            o.Albedo = IN.color.rgb;
            o.Metallic = 0;
            o.Smoothness = 0;
            o.Alpha = 1;
            o.Oily = 0;
            o.Eye = 0;
            o.Thin = 0;
        #else
            float2 uv = IN.uv_MainTex;
            // the atlas's place: round from the face's middle (du) and down from the crown (row)
            float du = abs(uv.x - 0.5);
            float row = 1.0 - uv.y;
            float old = sstep(45.0, 75.0, _Age);
            // (lane 2) the struck side of a bruised head: one side, by his seed
            // (v13: the last blow's side where the record has it, _BruiseSide 1 the u above the middle (his left), -1 below, 2 the front: both sides, centred)
            float struckRight = abs(_BruiseSide) < 0.5 ? step(0.5, faceHash(float2(_Seed, 2.0))) : step(0.0, _BruiseSide);
            float struckFront = step(1.5, _BruiseSide);
            float bruiseK = saturate(_Bruise / 0.6);
            // Where the eye is open (the face's own map says), and the upper lid's shade along its top.
            float faceEyeOpen = 1.0 - tex2D(_Fine, uv).b;
        #ifdef HACS_SHOWCASE
            // (faces near) How near the face is, by the atlas rows one pixel covers (a head is about a quarter of a metre tall: 0.008 is some 3 m and 0.016 some
            // 6 m on a 1080-line screen): whole within about 3.5 m, nothing past about 7 m, and less at a grazing edge. A crowd's painted head never comes here.
            float faceNear = sstep(0.019, 0.0095, fwidth(uv.y));
            if (faceNear > 0.0)
            {
                // the lid's edge read off a 768-wide map came out in steps: four taps half a texel round it
                float2 half_ = float2(0.00065, 0.0013);
                float softLid = 0.25 * (tex2Dlod(_Fine, float4(uv + half_, 0, 0)).b + tex2Dlod(_Fine, float4(uv - half_, 0, 0)).b + tex2Dlod(_Fine, float4(uv + float2(half_.x, -half_.y), 0, 0)).b + tex2Dlod(_Fine, float4(uv - float2(half_.x, -half_.y), 0, 0)).b);
                faceEyeOpen = lerp(faceEyeOpen, 1.0 - softLid, faceNear);
            }
        #endif
            float2 eyeAt = (float2(du, uv.y) - float2(EyeU, 1.0 - EyeRow)) / EyeHalf;
            float eyeIn = sstep(0.0, 0.4, 1.0 - dot(eyeAt, eyeAt) / 1.7);
            float4 texel = tex2D(_MainTex, uv - _Gaze.xy * EyeHalf * eyeIn * sstep(0.3, 0.7, faceEyeOpen));
            texel.rgb *= 1.0 - 0.35 * faceEyeOpen * tex2D(_Fine, uv + float2(0.0, 0.006)).b;
            // (lane 2) The photo's own baked shadow lifted where the real light shades it again (under the nose and the brow, the forehead's patches): the
            // texel is held to no darker than a share of the cheeks' tone there.
            float3 cheekTone = 0.5 * (tex2Dlod(_MainTex, float4(0.39, 1.0 - 0.56, 0, 5)).rgb + tex2Dlod(_MainTex, float4(0.61, 1.0 - 0.56, 0, 5)).rgb);
            float underNose = exp(-pow(du / 0.04, 2.0) - pow((row - 0.637) / 0.022, 2.0));
            float underBrow = exp(-pow((du - 0.068) / 0.045, 2.0) - pow((row - 0.414) / 0.013, 2.0)) * (1.0 - eyeIn);
            float forehead = exp(-pow(du / 0.11, 2.0) - pow((row - 0.3) / 0.055, 2.0));
            float delight = max(max(underNose, underBrow) * 0.8, forehead * 0.68);
            float texLum = max(1e-3, lum(texel.rgb));
            float floorLum = lum(cheekTone) * delight;
            texel.rgb *= lerp(1.0, min(1.6, max(1.0, floorLum / texLum)), saturate(max(max(underNose, underBrow), forehead) * 1.2));
            // (lane 2) Eyes: the whites a sixth brighter and less tinted, the inner corner's wet pink a grey pink, not orange.
            float texSat = (max(texel.r, max(texel.g, texel.b)) - min(texel.r, min(texel.g, texel.b))) / max(1e-3, max(texel.r, max(texel.g, texel.b)));
            float white = sstep(0.3, 0.7, faceEyeOpen) * sstep(0.5, 0.85, lum(texel.rgb) / max(1e-3, lum(cheekTone))) * (1.0 - sstep(0.18, 0.4, texSat));
            texel.rgb = lerp(texel.rgb, lum(texel.rgb) * float3(1.0, 0.99, 0.97), white * 0.6) * (1.0 + 0.18 * white);
        #ifdef HACS_SHOWCASE
            // (faces near 2) An eye in the shade of a brim or a helmet must still read as an eye: a white each side of the iris and an iris that is not a hole.
            // A photograph's whites are often as dark as its lids (narrow eyes, lashes, its own shade) and were then not found by their brightness, so the whole
            // opening went as dark as the iris. The white is also where the opening is, clear of where irises are (their middles measured over 52 eyes: 0.1 of
            // the half width inward of the opening's, never further than 0.4 from there); it is brought up to the ball's own tone, a little under the cheek's,
            // and the iris to a tenth of it. The lid, the brow and the brim still shade it: that is the light's work, below.
            // (round 3: the white's place starts further out, and near, a texel well darker than what lies round it is the iris's dark rim or a lash and stays)
            float3 round_ = texel.rgb;
            if (faceNear > 0.0) round_ = lerp(texel.rgb, tex2Dlod(_MainTex, float4(uv, 0, 3)).rgb, faceNear);
            float overRound = lum(texel.rgb) / max(1e-3, lum(round_));
            float whiteAt = sstep(0.3, 0.7, faceEyeOpen) * sstep(0.45, 0.75, abs(eyeAt.x + 0.1)) * (1.0 - sstep(0.3, 0.55, texSat)) * sstep(0.35, 0.6, overRound);
            float3 ballTone = lum(cheekTone) * float3(0.95, 0.93, 0.9);
            texel.rgb = lerp(texel.rgb, max(texel.rgb, ballTone), whiteAt);
            white = max(white, whiteAt);
            // (round 3: no floor under the iris: it was above a tenth of the cheek already on the faces measured, and the floor lifted only the pupil, which is black)
            // (one catchlight: the photograph's own, baked in the iris, is taken out near, where the light's own is drawn (HacsUrpForward, the cornea's lobe):
            // a texel well brighter than its surroundings in the iris's place goes to them)
            float baked = sstep(1.35, 1.9, overRound) * (1.0 - sstep(0.4, 0.6, abs(eyeAt.x + 0.1))) * sstep(0.5, 0.9, faceEyeOpen) * faceNear;
            texel.rgb = lerp(texel.rgb, round_ * 0.85, baked);
        #endif
            float caruncle = exp(-pow((du - (EyeU - 0.022)) / 0.008, 2.0) - pow((row - EyeRow - 0.002) / 0.008, 2.0));
            texel.rgb = lerp(texel.rgb, lum(texel.rgb) * float3(1.1, 0.95, 0.95), caruncle * 0.75);
            float4 area = tex2D(_Detail, uv);
            // Skin grain; ruddy nose and cheeks; stubble; freckles; moles; age lines.
            texel.rgb *= 1.0 + (tex2D(_Pores, uv * float2(40.0, 20.0)).b - 0.5) * 0.12 * area.a;
            texel.rgb = lerp(texel.rgb, texel.rgb * float3(1.05, 0.88, 0.88), area.g * _Redness);
            // (lane 2) A faint lasting redness on every skin: cheeks, nose and ears.
            float earAt = sstep(1.0, 0.4, length(float2((du - 0.258) / 0.04, (row - 0.48) / 0.1)));
            // (tone: the ears' blood shows through a fair skin; a dark skin's melanin hides most of it, so a dark face's ears keep its colour and are not
            // drawn pink on it: the ears' redness, baked and painted, and the red light through their rim go with how fair the skin is. _Color x _Neutral
            // is the toned skin, linear: a made face's tone slider moves it)
            float fair = sstep(0.06, 0.3, lum(_Color.rgb) * _Neutral);
            float earShell = step(IN.color.a, 0.99);
            float lasting = saturate(area.g * 0.6 + earAt * 0.7 * fair);
            texel.rgb *= lerp(float3(1, 1, 1), float3(1.03, 0.94, 0.93), lasting);
        #ifdef HACS_SHOWCASE
            // (faces near) Skin is not one tone. Outside the photo's small patch the atlas is its neutral, so the skull, the ears' ground, the jaw and the neck's
            // skirt were one flat colour, and the photo's own blood was the 6 % above. Blood near the surface at the nose, the cheeks' apples, the chin and the
            // ears; a sallow forehead; the thin skin of the orbit darker and cooler; a man's shaven jaw cooler (the hair under the skin); and slow blotches over
            // all of it. Melanin hides most of the blood: by how fair the skin is, never none.
            float bloodShow = lerp(0.3, 1.0, fair);
            float noseRed = exp(-pow(du / 0.034, 2.0) - pow((row - 0.6) / 0.042, 2.0));
            float cheekRed = exp(-pow((du - 0.105) / 0.05, 2.0) - pow((row - 0.57) / 0.06, 2.0));
            float chinRed = exp(-pow(du / 0.05, 2.0) - pow((row - 0.83) / 0.035, 2.0));
            float blood = saturate(max(max(noseRed, cheekRed * 0.8), max(chinRed * 0.5, earAt * 0.8))) * (1.0 - eyeIn);
            texel.rgb *= lerp(float3(1, 1, 1), float3(1.07, 0.9, 0.87), blood * 0.75 * bloodShow);
            texel.rgb *= lerp(float3(1, 1, 1), float3(1.02, 1.0, 0.93), forehead * 0.6 * bloodShow);
            float orbit = exp(-pow((du - EyeU) / 0.045, 2.0) - pow((row - EyeRow - 0.004) / 0.028, 2.0)) * (1.0 - eyeIn);
            texel.rgb *= lerp(float3(1, 1, 1), float3(0.9, 0.86, 0.88), orbit * 0.5);
            texel.rgb *= lerp(float3(1, 1, 1), float3(0.93, 0.95, 0.98), area.r * (1.0 - _Female) * 0.6 * bloodShow);
            texel.rgb *= 1.0 + (faceNoise(uv * float2(26.0, 13.0) + _Seed) - 0.5) * float3(0.04, 0.075, 0.085);
            // (faces near 2: the photograph's mean is the atlas's neutral only to a few per cent (cheek over neutral 1.00, sd 0.03 red to 0.07 blue over 58
            // faces): outside the photograph's patch the skull, the jaw's sides and the skirt take the cheeks' own cast, so the head is one man's)
            float photoAt = sstep(0.17, 0.1, du) * sstep(0.27, 0.34, row) * sstep(0.93, 0.85, row);
            // (and back to the plain tone over the skirt's last rows, where it meets the body's neck, which has no such cast)
            texel.rgb *= lerp(clamp(cheekTone / max(_Neutral, 1e-3), 0.8, 1.25), float3(1, 1, 1), max(photoAt, sstep(0.9, 0.98, row)));
        #endif
            float hairDot = step(0.5, faceHash(floor(uv * float2(1100.0, 550.0)) + _Seed));
            texel.rgb *= lerp(float3(1, 1, 1), _HairTint.rgb, area.r * _Stubble * (0.3 + 0.55 * hairDot));
            float2 freckleCell = uv * float2(560.0, 280.0);
            float freckle = step(faceHash(floor(freckleCell) + _Seed * 1.7), 0.2) * sstep(0.42, 0.18, length(frac(freckleCell) - 0.5));
            texel.rgb *= 1.0 - float3(0.12, 0.17, 0.2) * freckle * _Freckles * area.a;
            float2 moleCell = uv * float2(110.0, 55.0);
            float mole = step(faceHash(floor(moleCell) + _Seed * 3.3), _Moles) * sstep(0.2, 0.1, length(frac(moleCell) - 0.5));
            texel.rgb *= 1.0 - float3(0.45, 0.5, 0.5) * mole * area.a;
            // (lane 2: age lines deeper than the page's 0.1 and 0.2, which left a man of 75 with a 30-year-old's skin)
            // (face polish: each line broken along its length, deeper here and fainter there, so the map's four even bars read as fine lines, not ridges)
            float ageBreak = lerp(0.3, 1.0, faceNoise(float2(uv.x * 90.0, uv.y * 14.0 + _Seed * 2.3)));
            texel.rgb *= 1.0 - area.b * _Wrinkles * 0.2 * ageBreak;
            // (lane 2) Age: mottled skin and brown spots on the forehead, temples and cheeks; the nasolabial fold; the brows greying; the lips thinning.
            float faceSkin = sstep(0.3, 0.2, du) * sstep(0.17, 0.24, row) * sstep(0.95, 0.85, row);
            float mottle = faceNoise(uv * float2(120.0, 60.0) + _Seed) - 0.5;
            texel.rgb *= 1.0 + float3(0.09, 0.12, 0.13) * mottle * old * faceSkin;
            float2 spotCell = uv * float2(170.0, 85.0);
            float spotPlace = max(forehead, exp(-pow((du - 0.13) / 0.07, 2.0) - pow((row - 0.48) / 0.08, 2.0)));
            float spot = step(faceHash(floor(spotCell) + _Seed * 5.1), 0.09) * sstep(0.38, 0.15, length(frac(spotCell) - 0.5 + (faceHash(floor(spotCell) + 9.0) - 0.5) * 0.3));
            texel.rgb *= 1.0 - float3(0.16, 0.24, 0.3) * spot * old * spotPlace;
            // (lane hair 2: the war cry's weight, for the folds, the lips and the lids below as well as the mouth)
            float cryK = saturate(_MouthBare.w);
            // (lane hair 2: the war cry deepens the nasolabial folds, the cheeks pushed up and out over them, the fold running lower past the corners)
            float foldLine = du - (0.042 + 0.024 * saturate((row - 0.6) / 0.12) + 0.007 * cryK);
            float foldAt = exp(-pow(foldLine / lerp(0.008, 0.011, cryK), 2.0)) * sstep(0.59, 0.62, row) * sstep(lerp(0.74, 0.78, cryK), lerp(0.7, 0.73, cryK), row);
            float foldDeep = saturate(old + _Wrinkles * 0.25 + 0.75 * cryK);
            texel.rgb *= 1.0 - float3(0.28, 0.36, 0.36) * foldAt * foldDeep;
            // the lower lids' bags: a shadowed crescent under each eye
            float bagAt = exp(-pow((du - EyeU - 0.004) / 0.032, 2.0) - pow((row - EyeRow - 0.032) / 0.009, 2.0)) * (1.0 - eyeIn);
            texel.rgb *= 1.0 - float3(0.16, 0.2, 0.18) * bagAt * old;
            float browAt = exp(-pow((du - 0.068) / 0.055, 2.0) - pow((row - 0.382) / 0.022, 2.0)) * (1.0 - eyeIn);
            float browHair = browAt * sstep(0.85, 0.5, lum(texel.rgb) / max(1e-3, lum(cheekTone)));
            texel.rgb = lerp(texel.rgb, _GreyTint.rgb * _Neutral * 0.9, browHair * _HairGrey * 0.85);
            float lipAt = sstep(_MouthBand.z * 1.15, _MouthBand.z * 0.7, du) * sstep(_MouthBand.x - 0.03, _MouthBand.x - 0.012, row) * sstep(_MouthBand.y + 0.035, _MouthBand.y + 0.012, row);
            float lipRed = saturate((texel.r - 0.5 * (texel.g + texel.b)) / max(1e-3, texel.r) * 3.0);
            float lipFade = lipAt * sstep(0.0, 0.25, lipRed) * saturate(0.3 * (1.0 - _Female) + 0.35 * old);
            texel.rgb = lerp(texel.rgb, lerp(float3(1, 1, 1) * lum(texel.rgb), cheekTone * lum(texel.rgb) / max(1e-3, lum(cheekTone)), 0.6), lipFade);
            // (lane hair 2, the lead's review: in a war cry the lips stretch thin over the teeth: the vermilion narrows to a strip at the opening, paler,
            // its outer part going to skin, so no rolled band of lip shows above and below the teeth)
            float upperOuter = sstep(_MouthBand.x - 0.005, _MouthBand.x - 0.014, row) * sstep(_MouthBand.x - 0.05, _MouthBand.x - 0.034, row);
            float lowerOuter = sstep(_MouthBand.y + 0.02, _MouthBand.y + 0.032, row) * sstep(_MouthBand.y + 0.06, _MouthBand.y + 0.045, row);
            float lipBand = sstep(_MouthBand.z * 1.35, _MouthBand.z * 0.85, du) * sstep(_MouthBand.x - 0.05, _MouthBand.x - 0.034, row) * sstep(_MouthBand.y + 0.055, _MouthBand.y + 0.04, row);
            float3 lipSkin = cheekTone * lum(texel.rgb) / max(1e-3, lum(cheekTone));
            texel.rgb = lerp(texel.rgb, lipSkin * 1.04, cryK * 0.85 * max(upperOuter, lowerOuter) * sstep(_MouthBand.z * 1.35, _MouthBand.z * 0.85, du));
            texel.rgb = lerp(texel.rgb, lerp(texel.rgb, lipSkin, 0.35) * 1.05, cryK * lipBand);
            // A made face's makeup (photoface.js makeupGLSL, PHOTO_MAKEUP): foundation, the pale base, concealer, highlight, contour, blush, eye shadow and
            // its crease, shimmer and glitter, liner and its wing, mascara, brow fill, lip colour and its gloss, and the base's finish, each at the atlas's own
            // landmarks. (The page's level rows of a sculpted head, vFaceRow, are not carried: the face's laid-over parts go by the atlas's rows too.)
            float mkRough = 1.0;
            if (_MkOn > 0.5)
            {
                float2 mkP = float2(du * 2.0, row);
                float2 mkF = mkP;
                float2 mkE = float2(EyeU * 2.0, EyeRow);
                float2 mkH = float2(EyeHalf.x * 2.0, EyeHalf.y);
                float2 mkQ = (mkP - mkE) / mkH;
                float mkAlmond = mkQ.x * mkQ.x + mkQ.y * mkQ.y * (1.0 + 0.8 * mkQ.x * mkQ.x);
                float mkBare = sstep(0.8, 1.0, mkAlmond);
                float3 mkBase = texel.rgb;
                float mkRedness = texel.r / max(texel.g, 1e-3);
                // Foundation: the skin's detail smoothed (a blurred mip), its colour cast greyed to the skin's own, off the beard's stubble.
                float3 mkEven = tex2Dlod(_MainTex, float4(uv, 0, 3)).rgb;
                float mkCover = _MkBase.x * area.a * (1.0 - area.r * _Stubble) * mkBare;
                mkBase = mkEven + (mkBase - mkEven) * (1.0 - 0.75 * mkCover);
                mkBase = lerp(mkBase, mkLum(mkBase).xxx, 0.45 * mkCover);
                // The lips' place (the pale base is kept off them; the lip colour goes on them last).
                float mkOver = _MkLip.w;
                float mkLipD = mkEllipse(mkP, float2(0.0, MouthRow + 0.004), float2(0.11, 0.024) * float2(1.0 + 0.1 * mkOver, 1.0 + 0.18 * mkOver));
                float mkLips = mkFall(0.7, 1.0, mkLipD) * lerp(0.7 + 0.4 * mkOver, 1.0, sstep(1.02, 1.15, mkRedness));
                // A pale base over the face's front.
                float mkFront = mkFall(0.297, 0.54, mkF.x) * sstep(0.14, 0.24, mkF.y) * mkFall(0.87, 0.97, mkF.y);
                mkBase = lerp(mkBase, mkBase * _MkPaleC.rgb / _Neutral, _MkBase.z * mkFront * mkBare * (1.0 - mkLips));
                // Concealer under the eyes.
                float mkUnder = mkBlob(mkP, mkE + mkH * float2(-0.1, 2.3), mkH * float2(1.2, 1.3)) * mkBare * _MkBase.w;
                mkBase = lerp(mkBase, lerp(mkBase, mkLum(mkBase).xxx, 0.2) * 1.233, mkUnder);
                // Highlight (cheekbones, the nose's bridge, under the brow's tail, the cupid's bow, the chin; the forehead broad and not glossed) and contour.
                float mkHigh = mkBlob(mkF, float2(0.22, 0.52), float2(0.05, 0.012));
                mkHigh = max(mkHigh, mkBlob(mkF, float2(0.0, 0.53), float2(0.012, 0.055)));
                mkHigh = max(mkHigh, mkBlob(mkP, mkE + float2(0.04, -0.03), float2(0.035, 0.006)));
                mkHigh = max(mkHigh, mkBlob(mkP, float2(0.0, MouthRow - 0.026), float2(0.018, 0.004)));
                mkHigh = max(mkHigh, mkBlob(mkF, float2(0.0, 0.835), float2(0.03, 0.012)));
                float mkGloss = mkHigh * _MkFace.x * mkBare;
                mkHigh = max(mkHigh, 0.7 * mkBlob(mkF, float2(0.0, 0.33), float2(0.05, 0.04)));
                mkHigh *= _MkFace.x * mkBare;
                mkBase = lerp(mkBase, mkBase * _MkHighC.rgb / _Neutral, 0.6 * mkHigh);
                mkRough *= 1.0 - 0.55 * mkGloss;
                float2 mkS = mkSegment(mkF, float2(0.3, 0.52), float2(0.17, 0.6));
                float mkShade = exp(-mkSq(mkS.x / 0.022)) * (1.0 - 0.5 * mkS.y);
                mkS = mkSegment(mkF, float2(0.022, 0.47), float2(0.03, 0.585));
                mkShade = max(mkShade, 0.7 * exp(-mkSq(mkS.x / 0.006)));
                mkS = mkSegment(mkF, float2(0.3, 0.7), float2(0.14, 0.86));
                mkShade = max(mkShade, 0.8 * exp(-mkSq(mkS.x / 0.025)));
                mkShade = max(mkShade, 0.6 * mkBlob(mkF, float2(0.3, 0.3), float2(0.07, 0.05)));
                mkBase = lerp(mkBase, mkBase * _MkContourC.rgb / _Neutral, 0.7 * mkShade * _MkFace.y * mkBare);
                // Blush: an ellipse at its place, swept up toward the temple by its lift, laid sheer over the skin (a tint, its luminance held to 1).
                float mkTilt = 0.5 * _MkBlushLift;
                float2 mkD = mkF - float2(_MkBlush.z * 2.0, _MkBlush.y);
                mkD = float2(dot(mkD, float2(cos(mkTilt), -sin(mkTilt))), dot(mkD, float2(sin(mkTilt), cos(mkTilt))));
                float2 mkR = max(float2(_MkBlush.w * 1.25 * (1.0 + 0.5 * _MkBlushLift), _MkBlush.w), 1e-4);
                float mkBell = exp(-0.5 * dot(mkD / mkR, mkD / mkR));
                float mkBlushA = mkBell * mkBell * mkBell * min(1.0, _MkBlush.x) * mkBare;
                float3 mkTint = pow(max(_MkBlushC.rgb / _Neutral, 1e-4), 1.6);
                mkTint /= max(1.0, mkLum(mkTint));
                mkBase *= lerp(float3(1, 1, 1), mkTint, mkBlushA);
                // Eye shadow: the lid's ellipse raised and widened by its reach and smoke; the lower lid's; the crease colour at the outer corner, high, and under.
                float mkSmoke = _MkShadow.z;
                float mkReach = _MkShadow.y;
                float mkLid = mkFall(0.55 - 0.3 * mkSmoke, 1.0, mkEllipse(mkP, mkE + mkH * float2(0.15 * mkSmoke, -0.4 - 1.3 * mkReach), mkH * float2(1.3 + 0.5 * mkSmoke, 1.7 + 3.2 * mkReach)));
                float mkLow = mkFall(0.45, 1.0, mkEllipse(mkP, mkE + mkH * float2(0.15, 0.45), mkH * float2(1.2 + 0.2 * mkSmoke, 1.0 + 0.8 * _MkShadow.w))) * _MkShadow.w * sstep(-0.4, 0.2, mkQ.y);
                float mkShadowA = max(mkLid, mkLow) * mkBare * _MkShadow.x;
                float mkCrease = saturate(mkSmoke * (0.9 * sstep(-0.5, 1.1, mkQ.x) + 0.8 * mkFall(-2.2, -0.9, mkQ.y) + 0.9 * mkLow / max(max(mkLid, mkLow), 1e-3)));
                float3 mkShadowC = lerp(_MkShadowC.rgb, _MkCreaseC.rgb, mkCrease);
                mkBase = mkLay(mkBase, mkShadowC, mkShadowA);
                mkBase *= 1.0 + 0.26 * _MkShine.x * mkShadowA * (1.0 - mkCrease);
                mkRough *= (1.0 - 0.6 * _MkShine.x * mkShadowA) * (1.0 - 0.85 * _MkShine.y * mkShadowA);
                // Glitter: specks over the foil, scattered out and down onto the cheek.
                float2 mkCell = uv * float2(900.0, 450.0);
                float mkSpeckHash = faceHash(floor(mkCell) + 7.1);
                float mkSpeck = step(0.9, mkSpeckHash) * mkFall(0.15, 0.45, length(frac(mkCell) - 0.5));
                float mkScatter = mkFall(0.6, 1.0, mkEllipse(mkP, mkE + mkH * float2(1.2, 3.5), mkH * float2(2.6, 4.0)));
                float mkGlitter = _MkShine.y * mkSpeck * max(mkShadowA, 0.6 * mkScatter) * mkBare;
                mkBase = lerp(mkBase, lerp(_MkShadowC.rgb, _MkCreaseC.rgb, step(0.95, mkSpeckHash)) * 2.44, mkGlitter);
                mkRough *= 1.0 - 0.9 * mkGlitter;
                // Liner along the upper rim, thicker to the outer corner; its wing; the lower rim's.
                float mkRimW = 0.12 + 0.22 * _MkLiner.x * (0.6 + 0.4 * saturate(mkQ.x));
                float mkLine = exp(-mkSq((mkAlmond - 1.0) / mkRimW)) * mkFall(-0.1, 0.35, mkQ.y) * _MkLiner.x;
                mkLine = max(mkLine, exp(-mkSq((mkAlmond - 1.0) / 0.14)) * sstep(-0.05, 0.4, mkQ.y) * _MkLiner.z);
                float2 mkWing = mkSegment(mkP, mkE + mkH * float2(0.92, -0.05), mkE + mkH * float2(0.92 + _MkLiner.y, -0.05 - 1.4 * _MkLiner.y));
                mkLine = max(mkLine, exp(-mkSq(mkWing.x / (mkH.y * 0.32 * (1.0 - 0.8 * mkWing.y) + 1e-4))) * step(0.01, _MkLiner.y) * _MkLiner.x * step(0.9, mkQ.x));
                mkBase = lerp(mkBase, _MkLinerC.rgb, saturate(mkLine) * (1.0 - 0.7 * (1.0 - mkBare)));
                // Mascara: the lash line darkened in strands just outside the upper rim.
                float mkLash = exp(-mkSq((mkAlmond - 1.2) / 0.35)) * mkFall(-0.3, 0.1, mkQ.y) * (0.55 + 0.45 * step(0.45, faceHash(float2(floor(mkQ.x * 16.0), 3.0))));
                mkBase *= pow(saturate(1.0 - 0.65 * _MkFace.w * mkLash * mkBare), 2.2);
                // Brow fill: the brow's stroke darkened toward a soft brown-black.
                float2 mkBrow = mkSegment(mkP, float2((EyeU - 0.034) * 2.0, EyeRow - 0.047), float2((EyeU + 0.04) * 2.0, EyeRow - 0.05));
                float mkBrowA = exp(-mkSq(mkBrow.x / 0.0085)) * sqrt(sin(3.14159 * saturate(mkBrow.y * 0.9 + 0.05)));
                mkBase = lerp(mkBase, mkBase * float3(0.149, 0.119, 0.105), 0.75 * _MkFace.z * mkBrowA);
                // Lips: the colour (stronger at the middle for a gradient lip), its gloss or matte on the roughness; the base's finish on the face's skin.
                float mkLipA = _MkLip.x * mkLips * lerp(1.0, mkFall(0.3, 1.0, mkLipD), _MkLip.z);
                mkBase = mkLay(mkBase, _MkLipC.rgb, mkLipA);
                mkRough *= lerp(1.0, _MkLip.y > 0.0 ? 1.0 - 0.85 * _MkLip.y : 1.0 - 0.6 * _MkLip.y, mkLips);
                mkRough *= lerp(1.0, _MkBase.y > 0.0 ? 1.0 - 0.5 * _MkBase.y : 1.0 - 0.6 * _MkBase.y, area.a * mkBare);
                texel.rgb = mkBase;
            }
            // The scalp's hair, painted to an irregular hairline, and a beard's or moustache's density under its cards.
            float strandTone = faceNoise(float2(uv.x * 900.0, (1.0 - uv.y) * 45.0 + _HairSeed));
            // (lane 2: grey comes hair by hair, salt and pepper, the share of grey hairs rising with age; a grey hair a neutral white, not the page's brownish blond)
            // (a hash can come out exactly 0: strictly under the share, so none is grey at a share of 0; the hairs averaged where a pixel holds several)
            float2 greyCell = uv * float2(1400.0, 700.0);
            float greyPerPixel = max(fwidth(greyCell.x), fwidth(greyCell.y));
            float greyHair = lerp(1.0 - step(_HairGrey, faceHash(floor(greyCell) * 0.71 + _HairSeed * 0.13)), _HairGrey, sstep(0.3, 1.0, greyPerPixel));
            float3 hairTone = lerp(_HairTint.rgb, _GreyTint.rgb, greyHair) * _Neutral * (0.65 + 0.7 * strandTone);
            // (lane 2, owner 2026-12-13: no painted hair on the ear's shell (vertex alpha under 1), whose texture coordinates are the scalp's beside it)
            float scalp = faceScalp(uv) * step(0.99, IN.color.a);
            // (lane hair) A shaved pate (the queue's front, the sakayaki, the kegul's band): the photo's pale pate drawn as a scalp shaved a day or two ago, the
            // skin a little grey and cool under the dark of the stubble, the stubble's dots in the hair's colour
            float shavedAt = _Shaved * saturate(faceNaturalScalp(uv) - scalp) * step(0.99, IN.color.a);
            float stubbleDot = step(0.42, faceHash(floor(uv * float2(1800.0, 900.0)) + _Seed));
            float2 stubbleCell = uv * float2(1800.0, 900.0);
            float stubblePerPixel = max(fwidth(stubbleCell.x), fwidth(stubbleCell.y));
            stubbleDot = lerp(stubbleDot, 0.58, sstep(0.35, 1.0, stubblePerPixel));
            float3 bareScalp = cheekTone * float3(0.86, 0.89, 0.95) * 0.92;
            float3 stubbleTone = lerp(bareScalp, _HairTint.rgb * _Neutral, 0.22 + 0.45 * stubbleDot);
            texel.rgb = lerp(texel.rgb, stubbleTone, shavedAt);
            texel.rgb = lerp(texel.rgb, hairTone, scalp);
            float beardCover = area.r * saturate(_Beard + _Mustache * step(1.0 - uv.y, MouthRow - 0.006));
            texel.rgb = lerp(texel.rgb, hairTone, beardCover * (0.5 + 0.45 * step(0.45, faceHash(floor(uv * float2(1100.0, 550.0)) + _Seed))));
            // The eyelids: down over each eye's opening from its top as far as the lid (the struck side's half down on a bruised head), in the face's own
            // skin from above the eye, the lashes along the lid's edge.
            float lidDown = 0.0;
            for (int side = -1; side <= 1; side += 2)
            {
                float struckHere = side > 0 ? struckRight : 1.0 - struckRight;
                // (lane hair 2: a war cry narrows the eyes, the upper lid a little down over them as the cheeks come up under them)
                float lid = max(max(_Lid, 0.3 * bruiseK * struckHere), 0.24 * cryK);
                float2 eye = float2(0.5 + side * EyeU, 1.0 - EyeRow);
                float2 d = (uv - eye) / float2(EyeHalf.x * 1.25, EyeHalf.y * 1.6);
                float lidEdge = d.y - (1.0 - 2.0 * lid);
                float lidOver = sstep(0.0, 0.25, 1.0 - tex2D(_Fine, uv).b);
                if (lid > 0.02 && dot(d, d) < 2.5)
                {
                    for (int rung = 1; rung <= 4; rung++)
                        lidOver = max(lidOver, (1.0 - 0.22 * rung) * sstep(0.0, 0.25, 1.0 - tex2D(_Fine, uv - float2(0.0, EyeHalf.y * 1.1 * 0.25 * rung)).b));
                }
                float shut = step(dot(d, d), 2.5) * step(0.0, lidEdge) * step(0.02, lid) * lidOver;
                float3 lidPaint = tex2D(_MainTex, float2(uv.x, eye.y - 0.042 + (uv.y - eye.y) * 0.4)).rgb * 0.96;
                float lidRim = 1.0 - (1.0 - tex2D(_Fine, uv - float2(0.0, EyeHalf.y * 0.2)).b);
                float lash = max(1.0 - sstep(0.0, 0.2, lidEdge), lidRim * sstep(0.0, 0.25, faceEyeOpen));
                if (_MkOn > 0.5)
                {
                    // (photoface.js makeupLidGLSL: the shut lid's pale base and shadow, the liner along its moving edge)
                    lidPaint = lerp(lidPaint, lidPaint * _MkPaleC.rgb / _Neutral, _MkBase.z);
                    lidPaint = mkLay(lidPaint, lerp(_MkShadowC.rgb, _MkCreaseC.rgb, 0.45 * _MkShadow.z), 0.95 * _MkShadow.x);
                    float lidToEdge = min(d.y - (1.0 - 2.0 * lid), d.y < 0.0 ? 1.0 - length(d) : 9.0);
                    float lidLine = exp(-mkSq(lidToEdge / (0.1 + 0.25 * _MkLiner.x))) * max(_MkLiner.x, 0.8 * _MkFace.w);
                    lidPaint = lerp(lidPaint, _MkLinerC.rgb, saturate(lidLine));
                }
                lidPaint *= 1.0 - 0.7 * lash;
                texel.rgb = lerp(texel.rgb, lidPaint, shut);
                faceEyeOpen *= 1.0 - shut;
                lidDown = max(lidDown, shut);
            }
            // (lane 2) The flush of effort: blood up in the cheeks, nose and ears (the detail map's ruddy areas, and some over the whole face).
            float flushAt = saturate(0.35 + area.g * 0.9 + earAt * 0.6 * fair) * (1.0 - scalp) * (1.0 - faceEyeOpen);
            texel.rgb *= lerp(float3(1, 1, 1), float3(1.06, 0.8, 0.78), saturate(_Flush * 1.2) * flushAt);
            // A bruised head (_Bruise: the damage times the bruise share, at most 0.6): blotches round the struck side's eye socket, over its cheekbone and one
            // off-centre patch on its brow, the other side a third as much; a dark blue-purple core with a yellow-green rim, and a swollen sheen.
            float bruiseShine = 0.0;
            if (bruiseK > 0.001)
            {
                float sideK = max(struckFront, lerp(0.3, 1.0, uv.x > 0.5 ? struckRight : 1.0 - struckRight));
                float socket = exp(-pow((du - EyeU) / 0.048, 2.0) - pow((row - EyeRow - 0.01) / 0.032, 2.0));
                float cheekbone = exp(-pow((du - 0.12) / 0.042, 2.0) - pow((row - 0.5) / 0.038, 2.0));
                float browPatch = exp(-pow((uv.x - 0.5 - (1.0 - struckFront) * (struckRight * 2.0 - 1.0) * 0.075) / 0.035, 2.0) - pow((row - 0.33) / 0.03, 2.0));
                float shape = (socket + cheekbone * 0.75) * sideK + browPatch * 0.7;
                float blot = saturate(shape * (0.6 + 0.8 * faceNoise(uv * float2(90.0, 45.0) + _Seed)));
                float b = saturate(blot * bruiseK * 1.3) * (1.0 - scalp) * (1.0 - faceEyeOpen);
                float core = sstep(0.45, 0.85, b);
                float rim = sstep(0.12, 0.4, b) * (1.0 - core);
                texel.rgb *= lerp(float3(1, 1, 1), float3(0.9, 0.95, 0.68), rim * 0.8);
                texel.rgb *= lerp(float3(1, 1, 1), float3(0.5, 0.4, 0.62), core);
                bruiseShine = sstep(0.2, 0.7, b);
            }
            float3 skinTone = _Color.rgb;
            // (lane 2: the eye's white not taken all the way to the skin's tone, which greys it on a dark face)
        #ifdef HACS_SHOWCASE
            // (round 3: toward its corners the white keeps the skin's own cast, as the lid beside it: in a shadowed corner a neutral white read grey-blue against the warm lid)
            skinTone = lerp(skinTone, lum(skinTone) * float3(1, 1, 1) + 0.15 * (1.0 - lum(skinTone)), sstep(0.3, 0.7, faceEyeOpen) * 0.6 * (1.0 - 0.35 * sstep(0.35, 1.15, abs(eyeAt.x))));
        #else
            skinTone = lerp(skinTone, lum(skinTone) * float3(1, 1, 1) + 0.15 * (1.0 - lum(skinTone)), sstep(0.3, 0.7, faceEyeOpen) * 0.6);
        #endif
            // (the sculpted ear's vertex colours: its shade, and its redness (HeadGeometries; the shell, its vertex alpha under 1) only as much as the skin is fair)
            float3 vertexPaint = lerp(IN.color.rrr, IN.color.rgb, lerp(1.0, fair, earShell));
            float3 albedo = skinTone * texel.rgb * vertexPaint;
            // The mouth's inside: the lip line's strip, as far as the jaw has pulled it open here (rest: shut, nothing drawn).
            float mouthT = (row - _MouthBand.x) / (_MouthBand.y - _MouthBand.x);
            float cry = cryK;
            // (lane 2, owner 2026-12-13, softened after the lead's review (lane hair 2): a battle cry's mouth is wider than the page's lens, but still opens
            // more at the centre than at the corners, not a flat slot)
            float mouthOut = du / (_MouthBand.z * (1.0 + 0.2 * cry));
            float mouthOpen = _Mouth.x * pow(max(0.0, 1.0 - mouthOut * mouthOut), _MouthBand.w * lerp(1.0, 0.8, cry));
            float mouthTall = _Mouth.y + mouthOpen;
            float mouthEdge = min(0.5, 0.8 / mouthTall);
            float mouthIn = step(0.0, mouthT) * step(mouthT, 1.0) * sstep(0.0, mouthEdge, mouthT) * sstep(0.0, mouthEdge, 1.0 - mouthT) * sstep(0.6, 3.0, mouthOpen);
            float mouthLens = mouthOpen / max(_Mouth.x, 1e-4);
            float mouthY = mouthT * mouthTall;
            // ---- the page's mouth (no cry): a teeth row under the upper lip, a lower row when the jaw drops, a deep red inside
            float upperRow = 3.5 + _MouthBare.x * mouthLens;
            // (lane 2: the lower row shows once the jaw is well down, a shout's, not only past the page's 5 mm of the jaw's own drop)
            float lowerRow = max(2.5 * sstep(5.0, 13.0, _MouthBare.z), 2.2 * sstep(7.0, 14.0, mouthTall)) + _MouthBare.y * mouthLens;
            float upperTeeth = 1.0 - sstep(upperRow - 0.9, upperRow, mouthY);
            float lowerTeeth = sstep(mouthTall - lowerRow, mouthTall - lowerRow + 0.9, mouthY) * step(upperRow, mouthY) * step(0.05, lowerRow);
            float teeth = max(upperTeeth, 0.85 * lowerTeeth) * (1.0 - sstep(0.5, 0.72, mouthOut)) * sstep(1.2, 3.0, mouthOpen);
            teeth *= 1.0 - 0.12 * sstep(0.36, 0.5, abs(frac((uv.x - 0.5) / 0.0165) - 0.5));
            float teethShade = lerp(0.45, 1.0, sstep(0.0, mouthTall * 0.33, mouthY)) * (1.0 - 0.55 * sstep(0.25, 0.7, mouthOut));
            float3 teethTone = float3(0.78, 0.72, 0.62) * teethShade * 0.68;
            float3 inside = lerp(float3(0.16, 0.04, 0.04), float3(0.03, 0.006, 0.006), sstep(0.0, 0.5, min(mouthT, 1.0 - mouthT)) * sstep(0.2, 0.0, mouthOut));
            float3 pageMouth = lerp(inside, teethTone, teeth);
            // ---- (lane hair 2, the lead's review) the war cry's mouth, drawn tooth by tooth in millimetres from the midline (the rest mouth's corner is
            // about 25 mm out): the upper teeth bared, each its own (the centrals widest, the laterals a little shorter, the canines longer and pointed),
            // a darker line between them; the lower incisors narrower and partly behind the lower lip; the tongue low in the mouth; the cavity darkening
            // toward the throat
            float mm = du * 25.0 / max(_MouthBand.z, 1e-4);
            float cUpper = min(9.0, mouthTall * 0.42);
            float cLower = min(4.2, mouthTall * 0.17);
            float uIdx = step(8.5, mm) + step(15.0, mm) + step(22.5, mm) + step(29.5, mm);
            float uLo = uIdx < 0.5 ? 0.0 : uIdx < 1.5 ? 8.5 : uIdx < 2.5 ? 15.0 : uIdx < 3.5 ? 22.5 : 29.5;
            float uHi = uIdx < 0.5 ? 8.5 : uIdx < 1.5 ? 15.0 : uIdx < 2.5 ? 22.5 : uIdx < 3.5 ? 29.5 : 36.5;
            float uT = saturate((mm - uLo) / (uHi - uLo));
            float uLen = uIdx < 0.5 ? 1.0 : uIdx < 1.5 ? 0.88 : uIdx < 2.5 ? 1.06 : 0.84;
            float uRound = abs(2.0 * uT - 1.0);
            // (the incisal edges a smile's curve: the centre teeth reach lower than the side teeth)
            float uEdge = cUpper * uLen + 1.6 * (1.0 - saturate(mm / 26.0)) * (1.0 - saturate(mm / 26.0)) - (uIdx > 1.5 && uIdx < 2.5 ? 1.3 * uRound : 0.8 * pow(uRound, 4.0));
            float cUpperTeeth = 1.0 - sstep(uEdge - 0.45, uEdge, mouthY);
            float uGap = exp(-pow(min(mm - uLo, uHi - mm) / 0.3, 2.0));
            float lIdx = step(5.5, mm) + step(11.5, mm) + step(18.5, mm);
            float lLo = lIdx < 0.5 ? 0.0 : lIdx < 1.5 ? 5.5 : lIdx < 2.5 ? 11.5 : 18.5;
            float lHi = lIdx < 0.5 ? 5.5 : lIdx < 1.5 ? 11.5 : lIdx < 2.5 ? 18.5 : 25.5;
            float lT = saturate((mm - lLo) / (lHi - lLo));
            float lTop = mouthTall - cLower * (lIdx > 1.5 && lIdx < 2.5 ? 1.1 : 1.0) + 0.5 * pow(abs(2.0 * lT - 1.0), 4.0);
            float cLowerTeeth = sstep(lTop, lTop + 0.45, mouthY) * step(0.05, cLower);
            float lGap = exp(-pow(min(mm - lLo, lHi - mm) / 0.28, 2.0));
            // (the teeth past the canines turn away into the cheek's shadow and are lost in it before the corners)
            float cBack = max(sstep(0.4, 0.85, mouthOut), sstep(13.0, 26.0, mm));
            float cTeeth = max(cUpperTeeth, cLowerTeeth) * (1.0 - sstep(0.6, 0.85, mouthOut)) * (1.0 - sstep(24.0, 30.0, mm)) * sstep(1.2, 3.0, mouthOpen);
            float cTeethShade = lerp(0.62, 1.0, sstep(0.0, cUpper * 0.4, mouthY)) * (1.0 - 0.5 * cBack);
            cTeethShade *= 1.0 - 0.55 * (cUpperTeeth > cLowerTeeth ? uGap : lGap);
            cTeethShade *= cUpperTeeth > cLowerTeeth ? 1.0 - 0.15 * sstep(uEdge - 1.5, uEdge, mouthY) : lerp(0.62, 0.8, sstep(lTop, lTop + 2.0, mouthY));
            float3 cTeethTone = float3(0.8, 0.74, 0.63) * cTeethShade * 0.7 * lerp(0.96, 1.04, faceHash(float2(uIdx + lIdx * 7.0, _Seed)));
            // (the incisal edge a little grey and see-through; a sliver of gum under the raised upper lip)
            cTeethTone = lerp(cTeethTone, cTeethTone * float3(0.82, 0.84, 0.9), cUpperTeeth * sstep(uEdge - 1.2, uEdge - 0.2, mouthY));
            cTeethTone = lerp(cTeethTone, float3(0.42, 0.2, 0.19) * cTeethShade, cUpperTeeth * sstep(0.9, 0.2, mouthY) * sstep(18.0, 6.0, mm) * 0.8);
            float gapH = max(0.0, (mouthTall - cLower) - cUpper);
            float tongueH = min(3.2, gapH * 0.3);
            float tongueTop = mouthTall - cLower - tongueH * max(0.0, 1.0 - pow(mouthOut / 0.45, 2.0));
            float tongue = sstep(tongueTop - 0.4, tongueTop + 0.4, mouthY) * sstep(0.48, 0.3, mouthOut) * step(0.5, tongueH);
            float3 tongueTone = float3(0.34, 0.11, 0.1) * lerp(0.45, 0.8, sstep(tongueTop, tongueTop + tongueH, mouthY)) * (1.0 - 0.4 * cBack);
            float depth = sstep(0.0, 2.0, min(mouthY - cUpper, mouthTall - cLower - mouthY)) * sstep(0.9, 0.35, mouthOut);
            float3 cInside = lerp(float3(0.1, 0.026, 0.024), float3(0.014, 0.003, 0.003), depth);
            cInside = lerp(cInside, tongueTone, tongue);
            float3 cryMouth = lerp(cInside, cTeethTone, cTeeth);
            albedo = lerp(albedo, lerp(pageMouth, cryMouth, cry), mouthIn);
            o.Albedo = albedo;
            o.Metallic = 0;
            // (lane 2, owner 2026-12-13: painted hair shades itself and does not mirror the sky as skin does: a black head of hair read brown in daylight)
            o.Occlusion = lerp(1.0, 0.55, mouthIn) * lerp(1.0, 0.7, scalp);
            // The relief: the head model's, the face's own fine relief, age lines and pores over it; flat over an open eye, a shut lid and the mouth's inside.
            float3 mapN = tex2D(_Relief, uv).xyz * 2.0 - 1.0;
            mapN.xy += (tex2D(_Fine, uv).xy * 2.0 - 1.0) * _FineGain;
            mapN.xy += (tex2D(_Pores, uv * float2(40.0, 20.0)).xy * 2.0 - 1.0) * 0.5 * area.a;
            // (lane 2: the fold's crease, the cheek above it standing over it)
            mapN.x += sign(uv.x - 0.5) * foldAt * foldDeep * 0.5 * sign(foldLine);
            // (a made face's relief: its blend toward the head model's bare relief (below neutral) or more of the face's own fine relief (above: the page's
            // procedural folds are not drawn here), then its strength; at their defaults, 0 and 1, nothing changes)
            mapN.xy = lerp(mapN.xy, tex2D(_Relief, uv).xy * 2.0 - 1.0, saturate(-_NormalBlend));
            mapN.xy += (tex2D(_Fine, uv).xy * 2.0 - 1.0) * _FineGain * saturate(_NormalBlend);
            mapN.xy *= _NormalStrength;
            // (face polish: the age lines after the relief's strength, which flattens them but never deepens them: at 0.45 and the strength slider's
            // up to 4x a made face of 75 had the map's four forehead bars carved as ridges; the page's 0.2, a little more for a crowd's old men)
            mapN.xy += (tex2D(_Wrinkle, uv).xy * 2.0 - 1.0) * _Wrinkles * 0.28 * ageBreak * min(_NormalStrength, 1.0);
            mapN = lerp(mapN, float3(0, 0, 1), max(max(faceEyeOpen, lidDown), mouthIn));
        #ifdef HACS_SHOWCASE
            // (faces near 2) The ball is round: its normal leans out from the opening's middle, to its corners and, by the cornea's tighter curve, up and down (a 12 mm ball in a 29 by
            // 7 mm opening), so the light shades it as a ball and its one catchlight sits where the light is, and is not there when the light is not.
            float eyeX = (uv.x - 0.5 - sign(uv.x - 0.5) * EyeU) / EyeHalf.x;
            mapN = lerp(mapN, normalize(float3(clamp(eyeX, -0.75, 0.75) * 0.7, eyeAt.y * 0.55, 1.0)), faceEyeOpen * (1.0 - lidDown));
        #endif
            mapN.x += (faceNoise(float2(uv.x * 900.0, (1.0 - uv.y) * 45.0 + _HairSeed)) - 0.5) * 1.2 * scalp;
            o.Normal = normalize(mapN);
            float roughness = saturate(tex2D(_Rough, uv).g * _RoughScale);
            roughness = lerp(roughness, max(roughness, 0.7), scalp);
            roughness = lerp(roughness, 0.12, faceEyeOpen);
            roughness = lerp(roughness, 0.45, mouthIn);
            roughness = lerp(roughness, min(roughness, 0.5), bruiseShine * 0.8);
            if (_MkOn > 0.5) roughness = clamp(roughness * mkRough, 0.05, 1.0);
        #ifdef HACS_SHOWCASE
            // (round 20, the showcase look only: its URP twin defines HACS_SHOWCASE; the parity looks are as they were) the painted beard under the beard's
            // strands is hair, matte, not skin: with the skin's gloss (and the oily lobe) it shone as one smooth black slab
            roughness = lerp(roughness, max(roughness, 0.85), saturate(beardCover * 1.5));
        #endif
            // (lane 2) The oily zone the second lobe shines on: the forehead, the nose and the cheekbones.
            float tZone = max(max(forehead * 0.9, exp(-pow(du / 0.03, 2.0) - pow((row - 0.52) / 0.09, 2.0))), exp(-pow((du - 0.12) / 0.04, 2.0) - pow((row - 0.5) / 0.035, 2.0)) * 0.7);
            o.Oily = (tZone * (1.0 - scalp) * (1.0 - faceEyeOpen) * (1.0 - mouthIn) + bruiseShine * 0.6) * _Luster;
        #ifdef HACS_SHOWCASE
            o.Oily *= 1.0 - saturate(beardCover * 1.5);
            // An open eye under its lid and brow: they keep most of the sky off it, more at its top; its white is off white. What the cornea mirrors is a few
            // per cent of that (HacsUrpForward, s.eye), and the one bright spot is the catchlight's. Lit as bare skin is, with a polish's whole mirror of the
            // sky, a dark brown iris read blue.
            o.Eye = faceEyeOpen * (1.0 - _HacsEyesAsBefore);
            float underLid = sstep(-0.9, 0.7, eyeAt.y);
            o.Occlusion *= lerp(1.0, lerp(0.6, 0.3, underLid), o.Eye);
            o.Albedo *= lerp(float3(1, 1, 1), lerp(float3(0.92, 0.88, 0.83), float3(1, 1, 1), 1.0 - white) * lerp(1.0, 0.7, underLid), o.Eye);
            // (faces near) The eye, near. The upper lid and its lashes shade the top of the ball (three taps up the lid's map, not the one thin line); the ball
            // turns away to its corners, where the white is darker and pink with its vessels; and the lower lid's rim is wet: a pink margin a millimetre
            // deep under the opening, glossy, which takes the sharp lobe's glint. (The iris and the pupil stay the photograph's own: their place differs from
            // face to face by half an iris, measured over 52 eyes, so a drawn pupil would squint.)
            if (faceNear > 0.0)
            {
                float lidAbove = (tex2Dlod(_Fine, float4(uv + float2(0.0, 0.0035), 0, 0)).b + tex2Dlod(_Fine, float4(uv + float2(0.0, 0.007), 0, 0)).b + tex2Dlod(_Fine, float4(uv + float2(0.0, 0.011), 0, 0)).b) / 3.0;
                float corner = sstep(0.35, 1.15, abs(eyeAt.x));
                float3 ball = lerp(float3(1, 1, 1), float3(0.8, 0.7, 0.68), corner * white) * (1.0 - 0.35 * lidAbove);
                o.Albedo *= lerp(float3(1, 1, 1), ball, faceNear * o.Eye);
                float openAbove = 1.0 - tex2Dlod(_Fine, float4(uv + float2(0.0, 0.0045), 0, 0)).b;
                float wetRim = sstep(0.3, 0.7, openAbove) * (1.0 - sstep(0.3, 0.7, faceEyeOpen)) * step(eyeAt.y, 0.2) * step(abs(eyeAt.x), 1.3) * (1.0 - lidDown) * faceNear;
                o.Albedo *= lerp(float3(1, 1, 1), float3(1.06, 0.88, 0.88), wetRim * 0.7);
                roughness = lerp(roughness, 0.22, wetRim);
                o.Oily = max(o.Oily, 0.9 * wetRim * _Luster);
            }
            // the oil's lobe broken by the pores, not one even film (outside the branch: it reads the pores' own mip)
            o.Oily *= lerp(1.0, 0.55 + 0.9 * tex2D(_Pores, uv * float2(40.0, 20.0)).b, faceNear);
        #endif
            // The eyes' catchlight: the key light's bright spot on the wet cornea, above and beside the iris (it moves with the gaze, the lids cover it).
            // (lane 2: as strong as the key and the sky (none in the dark), smaller, and not the same in both eyes: the corneas curve away from each other)
            float glintAt = 0.0;
            for (int eyeSide = -1; eyeSide <= 1; eyeSide += 2)
            {
                float near = eyeSide > 0 ? 1.0 : 0.0;
                float2 g = (uv - float2(0.5 + eyeSide * EyeU + lerp(0.0028, 0.0042, near), 1.0 - EyeRow + lerp(0.004, 0.0048, near)) - _Gaze.xy * EyeHalf) / (float2(0.0026, 0.0035) * lerp(0.85, 1.0, near));
                glintAt = max(glintAt, sstep(1.0, 0.2, dot(g, g)) * lerp(0.75, 1.0, near));
            }
            float3 sky = uHacsLook > 0.5 ? HacsProbeIrradiance(float3(0, 1, 0)) / UNITY_PI : ShadeSH9(float4(0, 1, 0, 1));
            float keyLight = saturate(Key(_LightColor0.rgb));
            o.Emission = _Catchlight * glintAt * sstep(0.4, 0.8, faceEyeOpen) * float3(0.95, 0.97, 1.0) * (sky * 0.5 + _LightColor0.rgb * 0.5) * sstep(0.05, 0.6, keyLight + lum(sky) * 0.5);
        #ifdef HACS_SHOWCASE
            // (faces near 2: near, the catchlight is the light's own on the round cornea; the painted one is the far head's)
            o.Emission *= 1.0 - faceNear;
        #endif
            o.Smoothness = 1.0 - roughness;
            o.Thin = (1.0 - IN.color.a) * lerp(0.4, 1.0, fair);
            o.Alpha = 1;
        #endif
        }
        ENDCG
    }
    Fallback Off
}
