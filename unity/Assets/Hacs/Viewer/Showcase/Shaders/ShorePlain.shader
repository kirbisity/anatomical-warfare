// The shore shader as it stood before the breakers (848b9c59a), kept whole under its own name: what PlaceSea.Surface falls back to with PlaceSea.Breakers off, or where the new one does not run.
// Water against rock and shore (PlaceShore, ShoreRules: the same numbers): the swash running up and draining off, its foam line and the lace behind it,
// the film that mirrors on what the water has just left, and the ground dark as far as the last waves reached. One slab about the eye, drawn from
// inside over whatever the frame's depth holds there (terrain, cliff, wall, hull, pier): the world's point under each pixel is read back from the
// depth, and by its height over the still water and the wave now at that stretch of shore it is under the swash, wet, or dry.
// What stands in the band and is thin (a shin, a spear, a post under half a metre: the frame's depth falls away on both sides of it) is wet and
// dark as the rest but carries no foam and no mirror. The face read from the depth is lvl over each triangle of a low rock: it is broken by a grain
// of the rock's size before any light is reckoned, and the mirror shows only where the ground is near level (sand, a ledge); steep rock has a dull sheen.
//   _Shore: x the still water's level (world y, m), y the biggest wave's run-up (m), z the swell's clock (periods gone by), w its period (s)
//   _Shore2: x the wet line (world y), y the sea's wind (0 calm .. 1 storm), z the damp band over the wet line (m), w how far from the eye it is drawn (m)
//   _Shore3: x, y how much of its light wet sand and wet rock lose, z the rain falling (0..1)
Shader "Hacs/Showcase/ShorePlain"
{
    Properties
    {
        _ShoreFoam ("Foam colour", Color) = (0.86, 0.9, 0.9, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // (premultiplied: rgb is the light added, alpha the share of the ground's own light taken away)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _ShoreFoam;
            float4 _Shore;
            float4 _Shore2;
            float4 _Shore3;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y;
            }

            // (ShoreRules.Uprush, Level: up fast and easing, down slower)
            #define SHORE_UPRUSH 0.3
            float ShoreLevel(float through)
            {
                float u = 1.0 - through / SHORE_UPRUSH;
                float d = saturate(1.0 - (through - SHORE_UPRUSH) / (1.0 - SHORE_UPRUSH));
                return through < SHORE_UPRUSH ? 1.0 - u * u : d * sqrt(d);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(uv), stored = raw;
                // (the sky: nothing there)
                clip(raw == UNITY_RAW_FAR_CLIP_VALUE ? -1.0 : 1.0);
                #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                #endif
                float3 at = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float h = at.y - _Shore.x;
                float markH = _Shore2.x - _Shore.x;
                // (under the water the sea draws; over the damp band it is dry)
                clip(h + 0.12);
                clip(markH + _Shore2.z + 0.3 - h);
                float3 toEye = _WorldSpaceCameraPos - at;
                float dist = length(toEye);
                float near = 1.0 - smoothstep(_Shore2.w * 0.6, _Shore2.w, dist);
                clip(near - 0.002);
                float3 v = toEye / max(dist, 1e-4);

                // the ground's own face, from the depth's fall across the pixel (toward the eye), and how steep it is
                float3 n = normalize(cross(ddy(at), ddx(at)));
                n = dot(n, v) < 0.0 ? -n : n;
                float up = saturate(n.y);
                float steep = sqrt(saturate(1.0 - up * up)) / max(up, 0.04);
                // (how level: 1 on sand and ledges, 0 from some forty degrees; and the face the light sees, the rock's grain on it: coarse lumps and a fine tooth)
                float lvl = smoothstep(0.78, 0.96, up);
                float3 q1 = at * 1.4, q2 = at * 5.3;
                float3 grain = (float3(Noise(q1.yz + 3.1), Noise(q1.xz + 7.7), Noise(q1.xy + 1.3)) - 0.5) * 0.9
                             + (float3(Noise(q2.yz + 5.9), Noise(q2.xz + 2.3), Noise(q2.xy + 8.1)) - 0.5) * 0.6;
                float3 face = normalize(n + grain * lerp(1.0, 0.05, lvl));
                float faceUp = saturate(face.y);
                float faceSteep = sqrt(saturate(1.0 - faceUp * faceUp)) / max(faceUp, 0.04);

                // a thin thing standing in the band (a man's shin): a quarter metre to either side the depth lies well behind it
                float eyeDepth = LinearEyeDepth(stored, _ZBufferParams);
                float2 aside = float2(0.125 * abs(UNITY_MATRIX_P[0][0]) / max(eyeDepth, 0.3), 0.0);
                float gapA = LinearEyeDepth(SampleSceneDepth(uv + aside), _ZBufferParams) - eyeDepth;
                float gapB = LinearEyeDepth(SampleSceneDepth(uv - aside), _ZBufferParams) - eyeDepth;
                float thin = smoothstep(0.12, 0.3, min(gapA, gapB));

                // the wave at this stretch of shore (ShoreRules.Phase, Amplitude)
                float phase = _Shore.z + 0.35 * sin(at.x * 0.031 + at.z * 0.017) + 0.25 * sin(at.x * -0.013 + at.z * 0.027 + 1.7);
                float wave = floor(phase), through = phase - wave;
                float amplitude = 0.62 + 0.38 * sin(wave * 2.4 + at.x * 0.011 + at.z * 0.007);
                float reach = max(_Shore.y * amplitude, 1e-3);
                // (its front ragged: tongues a metre or two wide, each wave its own, and a finer fray)
                float rag = (Noise(at.xz * 0.6 + wave * 7.3) - 0.5) * 0.5 + (Noise(at.xz * 3.1 + wave * 1.9) - 0.5) * 0.14;
                float level = ShoreLevel(through);
                float now = reach * saturate(level * (1.0 + rag));
                float under = now - h;
                float covered = step(0.0, under) * step(0.004, now);
                // how far behind the front along the ground (m)
                float run = max(under, 0.0) / max(steep, 0.03);
                float wind = saturate(_Shore2.y);
                float back = saturate((through - SHORE_UPRUSH) / (1.0 - SHORE_UPRUSH));
                float rising = step(through, SHORE_UPRUSH);

                // foam: a line at the front, 5 to 20 cm of it, that breaks up soon after the wave turns; behind it a lace whose holes grow as it thins
                float thick = 0.05 + 0.15 * wind;
                float fray = Noise(at.xz * 7.0 + wave * 3.0);
                float front = covered * (1.0 - smoothstep(thick * 0.4, thick * (0.8 + 0.6 * fray), run)) * lerp(saturate(1.0 - back * 3.0) * smoothstep(0.25 + back, 0.5 + back, fray + 0.3), 1.0, rising);
                float web = Noise(at.xz * 2.1 + float2(0.0, _Shore.z * 0.7)) * 0.6 + Noise(at.xz * 6.3 - _Shore.z * 0.5) * 0.4;
                float behind = saturate(1.0 - run / (1.2 + 3.5 * wind));
                float lace = covered * smoothstep(0.42 + 0.4 * back, 0.6 + 0.4 * back, web + 0.3 * behind) * (1.0 - back * back) * (0.45 + 0.55 * wind + 0.3 * behind);
                // (on a wall the water is thrown and runs down in white streaks; no lace hangs there)
                float foam = saturate(max(front, lace * lerp(0.5, 1.0, saturate(up * 2.0)))) * (1.0 - thin);

                // wet: to the wet line and fading out over the damp band above it, its edge ragged
                float edge = (Noise(at.xz * 1.3 + 11.0) - 0.5) * 0.3 + (Noise(at.xz * 5.7 + 3.0) - 0.5) * 0.08;
                float wet = 1.0 - smoothstep(markH - 0.04 + edge, markH + max(_Shore2.z, 0.05) + edge, h);
                // the film: under the swash, and for some seconds on what it has just left (a mirror, then dark and dull); rain keeps a film everywhere
                float hn = saturate(h / reach);
                float left = SHORE_UPRUSH + (1.0 - SHORE_UPRUSH) * (1.0 - pow(hn, 0.6667));
                float since = (through > left ? through - left : through + 1.0 - left) * _Shore.w;
                since = h > reach ? 30.0 : since;
                float film = max(covered, wet * exp(-since / 3.5) * saturate(1.5 - steep));
                film = max(film, wet * 0.5 * saturate(_Shore3.z * 2.0));

                // what it does to the light: the wet ground loses a share of its own (sand little, rock half), the film mirrors sky and sun, the foam is white in the day's light
                float dark = wet * lerp(_Shore3.x, _Shore3.y, saturate(faceSteep * 0.7)) * (1.0 - 0.3 * film * lvl);
                float nv = saturate(dot(face, v));
                float fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                float3 r = reflect(-v, face);
                // (level and under a film: a mirror; steep rock: rough, a sheen)
                float rough = lerp(lerp(0.75, 0.5, film), lerp(0.35, 0.06, film), lvl);
                half3 sky = GlossyEnvironmentReflection(half3(r), at, half(rough), 1.0h);
                float4 shadowCoord = TransformWorldToShadowCoord(at);
                Light sun = GetMainLight(shadowCoord, at, half4(1, 1, 1, 1));
                half shade = sun.shadowAttenuation * sun.distanceAttenuation;
                float3 halfway = normalize(sun.direction + v);
                float glint = pow(saturate(dot(face, halfway)), lerp(lerp(10.0, 48.0, film), lerp(40.0, 400.0, film), lvl)) * lerp(lerp(0.15, 0.7, film), lerp(0.4, 6.0, film), lvl);
                half3 mirror = (sky * fresnel + sun.color * (shade * glint * (0.04 + fresnel))) * max(film * lerp(0.35, 1.0, lvl), wet * 0.3) * (1.0 - 0.8 * thin);
                half3 foamLit = _ShoreFoam.rgb * (SampleSH(half3(0, 1, 0)) + sun.color * (saturate(dot(face, sun.direction) * 0.8 + 0.2) * shade));

                float take = 1.0 - (1.0 - dark) * (1.0 - foam);
                half3 add = mirror * (1.0 - foam) + foamLit * foam;
                // (at the water's edge it meets the sea's own lace: no step)
                float join = smoothstep(-0.12, 0.0, h);
                return half4(add * (near * join), saturate(take * near * join));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
