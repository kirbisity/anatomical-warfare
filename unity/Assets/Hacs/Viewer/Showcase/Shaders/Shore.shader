// Water against rock and shore (PlaceShore, ShoreRules: the same numbers): the swash running up and draining off, its foam line and the lace behind it,
// the film that mirrors on what the water has just left, and the ground dark as far as the last waves reached. One slab about the eye, drawn from
// inside over whatever the frame's depth holds there (terrain, cliff, wall, hull, pier): the world's point under each pixel is read back from the
// depth, and by its height over the still water and the wave now at that stretch of shore it is under the swash, wet, or dry.
// What stands in the band and is thin (a shin, a spear, a post under half a metre: the frame's depth falls away on both sides of it) is wet and
// dark as the rest but carries no foam and no mirror. The face read from the depth is lvl over each triangle of a low rock: it is broken by a grain
// of the rock's size before any light is reckoned, and the mirror shows only where the ground is near level (sand, a ledge); steep rock has a dull sheen.
// Foam (HacsFoam.hlsl, the sea's own) is a net reckoned by the water's height over the ground, never by the ground's slope (a triangle's slope cut it
// in straight steps): a rim at the front, a lace behind it whose holes open as the wave drains; none on what is steeper than some forty degrees
// (a rock's side, a hull, a wall: wet, not white). Where the sea has its map (PlaceSea) the swash is the breaker's own wave, arriving with its crest.
//   _Shore: x the still water's level (world y, m), y the biggest wave's run-up (m), z the swell's clock (periods gone by), w its period (s)
//   _Shore2: x the wet line (world y), y the sea's wind (0 calm .. 1 storm), z the damp band over the wet line (m), w how far from the eye it is drawn (m)
//   _Shore3: x, y how much of its light wet sand and wet rock lose, z the rain falling (0..1), w how much of a mirror the film is here (sand 1, rock less)
//   _ShoreWay: xy the wind's way over the ground (the foam is drawn out along it)
Shader "Hacs/Showcase/Shore"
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
            float4 _ShoreWay;
            CBUFFER_END

            #include "HacsFoam.hlsl"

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

                // the wave at this stretch of shore: the sea's own where it has a map (the crest's arrival at the water before this ground), else ShoreRules.Phase, Amplitude
                float wind = saturate(_Shore2.y);
                float phase = _Shore.z + 0.35 * sin(at.x * 0.031 + at.z * 0.017) + 0.25 * sin(at.x * -0.013 + at.z * 0.027 + 1.7);
                float mapped = step(0.5, _SeaMapAt.w);
                if (mapped > 0.5)
                    phase = _SeaClock.x - SAMPLE_TEXTURE2D_LOD(_SeaMap, sampler_SeaMap, (at.xz - _SeaMapAt.xy) * _SeaMapAt.z + 0.5, 0).r / max(_SeaClock.w, 0.1);
                float wave = floor(phase), through = phase - wave;
                float amplitude = mapped > 0.5 ? SeaShare(wave) : 0.62 + 0.38 * sin(wave * 2.4 + at.x * 0.011 + at.z * 0.007);
                float reach = max(_Shore.y * amplitude, 1e-3);
                // (its front in lobes half a metre to two metres wide, each wave its own; a storm's front is straighter)
                float2 lobes = FoamTurn(at.xz, 0.7);
                float rag = (FoamNoise(lobes * 0.55 + float2(wave * 7.3, 0.0)) * 0.55 + FoamNoise(lobes * 1.7 + float2(-wave * 1.9, 4.0)) * 0.22) * (1.0 - 0.45 * wind);
                float level = ShoreLevel(through);
                float now = reach * saturate(level * (1.0 + rag));
                float under = now - h;
                float covered = smoothstep(0.0, 0.006, under) * step(0.004, now);
                float back = saturate((through - SHORE_UPRUSH) / (1.0 - SHORE_UPRUSH));

                // foam: a rim at the front, a hand to a forearm of ground wide, breaking up soon after the wave turns; behind it a lace that thins with the
                // water's depth over the ground and with the time since the wave turned
                // (12-25, seen: the rim was a white rope of one thickness. The front is a thin glassy tongue; on it a broken line of bubbles, here and there none)
                float rimHigh = (0.006 + 0.012 * wind) * (1.0 + 0.6 * rag);
                float rim = (1.0 - smoothstep(rimHigh * 0.5, rimHigh * 1.6, under)) * (1.0 - 0.75 * smoothstep(0.15, 0.7, back));
                float behind = exp(-max(under, 0.0) / (0.07 + 0.18 * wind));
                float bubbles = rim * smoothstep(-0.05, 0.35, FoamNoise(at.xz * 5.5 + float2(wave * 3.1, 0.0)) + FoamNoise(at.xz * 17.0) * 0.5);
                float fullness = max(bubbles * 0.5, (0.34 + 0.3 * wind) * behind * pow(1.0 - back, 0.7) * smoothstep(0.0, rimHigh * 3.0, under) + 0.12 * wind * smoothstep(0.0, rimHigh * 3.0, under));
                float2 way = dot(_ShoreWay.xy, _ShoreWay.xy) > 1e-4 ? normalize(_ShoreWay.xy) : float2(0.8, 0.6);
                float foam = 0.0;
                // (none on what is steeper than some forty degrees, none on a thin thing; never a closed white: grey-white and thin, more of it in a storm)
                float lies = covered * smoothstep(0.70, 0.82, up) * (1.0 - thin);
                if (lies > 0.01)
                {
                    float net = FoamLace(at.xz, way, 1.0 + 0.5 * wind, _Shore.z * _Shore.w * 0.25, fullness, 0.45);
                    foam = saturate(max(net, bubbles * 0.5 * (1.0 - back))) * lies * (0.62 + 0.3 * wind);
                }

                // wet: to the wet line and fading out over the damp band above it, its edge ragged
                float edge = FoamNoise(at.xz * 0.9 + float2(11.0, 0.0)) * 0.05 + FoamNoise(at.xz * 4.1 + float2(3.0, 0.0)) * 0.016;
                float wet = 1.0 - smoothstep(markH - 0.01 + edge, markH + max(_Shore2.z, 0.035) + edge, h);
                // the film: under the swash, and for some seconds on what it has just left (a mirror, then dark and dull); rain keeps a film everywhere
                float hn = saturate(h / reach);
                float left = SHORE_UPRUSH + (1.0 - SHORE_UPRUSH) * (1.0 - pow(hn, 0.6667));
                float since = (through > left ? through - left : through + 1.0 - left) * _Shore.w;
                since = h > reach ? 30.0 : since;
                float film = max(covered * lvl, wet * exp(-since / 3.5) * saturate(1.5 - steep));
                film = max(film, wet * 0.5 * saturate(_Shore3.z * 2.0));

                // what it does to the light: the wet ground loses a share of its own (sand little, rock half), the film mirrors sky and sun, the foam is white in the day's light
                float dark = wet * lerp(_Shore3.x, _Shore3.y, saturate(faceSteep * 0.7)) * (1.0 - 0.3 * film * lvl);
                float nv = saturate(dot(face, v));
                // (the face is read from the depth: looked along it is not to be trusted, and a low rock lay under white plates. No more than 0.6, and none at the very graze)
                float fresnel = min(0.02 + 0.98 * pow(1.0 - nv, 5.0), 0.6) * smoothstep(0.04, 0.22, nv);
                float3 r = reflect(-v, face);
                // (level and under a film: a mirror; steep rock: rough, a sheen)
                float rough = lerp(lerp(0.75, 0.5, film), lerp(0.35, 0.06, film), lvl);
                half3 sky = GlossyEnvironmentReflection(half3(r), at, half(rough), 1.0h);
                float4 shadowCoord = TransformWorldToShadowCoord(at);
                Light sun = GetMainLight(shadowCoord, at, half4(1, 1, 1, 1));
                half shade = sun.shadowAttenuation * sun.distanceAttenuation;
                float3 halfway = normalize(sun.direction + v);
                float glint = pow(saturate(dot(face, halfway)), lerp(lerp(10.0, 48.0, film), lerp(40.0, 400.0, film), lvl)) * lerp(lerp(0.15, 0.7, film), lerp(0.4, 6.0, film), lvl);
                half3 mirror = (sky * fresnel + sun.color * (shade * glint * (0.04 + fresnel))) * max(film * lerp(0.35, 1.0, lvl), wet * 0.3) * (1.0 - 0.8 * thin) * _Shore3.w;
                half3 foamLit = FoamLight(_ShoreFoam.rgb, SampleSH(half3(0, 1, 0)) + sun.color * (saturate(sun.direction.y * 0.8 + 0.2) * shade));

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
