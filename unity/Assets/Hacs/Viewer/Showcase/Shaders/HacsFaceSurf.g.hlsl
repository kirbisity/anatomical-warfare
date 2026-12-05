// Hacs/Showcase/Face: the parity face shader's uniforms, helpers and surface function (slice G5a, G5c).
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

        TEXTURE2D(_Relief); SAMPLER(sampler_Relief);

        TEXTURE2D(_Rough); SAMPLER(sampler_Rough);

        TEXTURE2D(_Fine); SAMPLER(sampler_Fine);

        TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

        TEXTURE2D(_Wrinkle); SAMPLER(sampler_Wrinkle);

        TEXTURE2D(_Pores); SAMPLER(sampler_Pores);
        float4 _Color;
        float _FineGain, _Fill, _Scatter, _Neutral, _Seed, _Stubble, _Freckles, _Moles, _Redness, _Wrinkles;
        float4 _HairTint;
        float _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _HairSeed, _Beard, _Mustache;
        float _Lid;
        float4 _Mouth, _MouthBare, _MouthBand, _Gaze;

        
        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        
        // PHOTO_ATLAS
        static const float EyeU = 0.0668, EyeRow = 0.44, MouthRow = 0.70;
        static const float2 EyeHalf = float2(0.027, 0.013);

        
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
        
        
        void surf(HacsInput IN, inout SurfaceOutputStandard o)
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
            texel.rgb *= 1.0 - area.b * _Wrinkles * 0.1;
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
            albedo = lerp(albedo, lerp(float3(0.035, 0.008, 0.008), float3(0.42, 0.38, 0.31), teeth), mouthIn);
            o.Albedo = albedo;
            o.Metallic = 0;
            // The relief: the head model's, the face's own fine relief, age lines and pores over it; flat over an open eye, a shut lid and the mouth's inside.
            float3 mapN = tex2D(_Relief, uv).xyz * 2.0 - 1.0;
            mapN.xy += (tex2D(_Fine, uv).xy * 2.0 - 1.0) * _FineGain;
            mapN.xy += (tex2D(_Wrinkle, uv).xy * 2.0 - 1.0) * _Wrinkles * 0.2;
            mapN.xy += (tex2D(_Pores, uv * float2(40.0, 20.0)).xy * 2.0 - 1.0) * 0.5 * area.a;
            mapN = lerp(mapN, float3(0, 0, 1), max(max(faceEyeOpen, lidDown), mouthIn));
            mapN.x += (faceNoise(float2(uv.x * 900.0, (1.0 - uv.y) * 45.0 + _HairSeed)) - 0.5) * 1.2 * scalp;
            o.Normal = normalize(mapN);
            float roughness = tex2D(_Rough, uv).g;
            roughness = lerp(roughness, 0.12, faceEyeOpen);
            roughness = lerp(roughness, 0.7, mouthIn);
            o.Smoothness = 1.0 - roughness;
            o.Alpha = 1;
        #endif
        }

void HacsSurface(Varyings i, inout HacsSurf s)
{
    HacsInput IN = (HacsInput)0;
    IN.uv_MainTex = i.uv.xy;
    IN.uv_Albedo = i.uv.xy;
    IN.color = i.color;
    IN.vcolor = i.color;
    IN.pbr = i.uv1.xy;
    IN.worldPos = i.positionWS;
    IN.facing = s.facing;
    SurfaceOutputStandard o = (SurfaceOutputStandard)0;
    o.Occlusion = 1;
    o.Normal = float3(0, 0, 1);
    surf(IN, o);
    s.albedo = o.Albedo;
    s.metallic = o.Metallic;
    s.smoothness = o.Smoothness;
    s.occlusion = o.Occlusion;
    s.emission = o.Emission;
    s.normalTS = o.Normal;
    s.useTS = 1;
    s.skin = 1;
#ifndef _PAINTED
    // (the sun let a way through the skin: LightingHacsSkin's wrap, the look's own wrap in HacsUrpForward.hlsl)
    s.wrap = _Scatter;
    s.wrapTint = half3(1, 1, 1);
#endif
}
