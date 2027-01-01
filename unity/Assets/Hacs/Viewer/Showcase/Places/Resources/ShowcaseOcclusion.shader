// The phone's ambient occlusion (ShowcaseOcclusion), over the opaque picture. URP's own, laid there, darkens the sun's light with the sky's, has no bound on how wide it
// reaches on the screen (0.8 m from a man at 2 m was most of the picture, in eight samples) and blurs across depths: black blotches over a near man's skin.
//   0  at half size: how much of the sky the near surfaces take, in a radius held in metres and in the screen; with it the eye depth
//   1  a blur along x that keeps to one depth
//   2  the same along y, to full size, over the picture: only the sky's share of the light is taken. The sun's, where it reaches the surface, is left
//   _HacsAo:      x the radius (m), y its most as a share of the picture's height, z strength, w what the sun's light keeps (1 all of it)
//   _HacsAoSize:  xy the half picture's size (px), zw one over it
//   _HacsAoRange: x to y the near eye depths (m) over which it comes in from z, w where it has faded out far off
Shader "Hacs/Showcase/Occlusion"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HacsAo;
            float4 _HacsAoSize;
            float4 _HacsAoRange;

            float RawDepth(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }
            float EyeDepth(float raw) { return LinearEyeDepth(raw, _ZBufferParams); }
            float3 WorldAt(float2 uv, float raw)
            {
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            }
            float3 WorldAt(float2 uv) { return WorldAt(uv, RawDepth(uv)); }

            // how much a neighbour at this depth counts for a pixel at that one: a few centimetres near, more far off, where a pixel covers more
            float Near(float at, float other) { return saturate(1.0 - abs(at - other) / (0.03 + 0.025 * at)); }

            // seven taps along a line, each by its depth: the occlusion, over the pixel's own depth
            float Blurred(float2 uv, float2 along, float depth)
            {
                static const float weights[4] = { 0.28, 0.22, 0.12, 0.05 };
                float sum = 0.0, all = 0.0;
                [unroll] for (int k = -3; k <= 3; k++)
                {
                    float2 tap = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv + along * k, 0).rg;
                    float w = weights[abs(k)] * Near(depth, tap.g) + 1e-5;
                    sum += tap.r * w;
                    all += w;
                }
                return sum / all;
            }
        ENDHLSL

        Pass
        {
            Name "Occlusion"
            Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #define SAMPLES 10

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float raw = RawDepth(uv), depth = EyeDepth(raw);
                if (depth >= _HacsAoRange.w) return float4(1.0, depth, 0.0, 0.0);
                float3 at = WorldAt(uv, raw);
                // (the surface's way from the nearer neighbour each side, so an edge does not bend it)
                float2 px = _HacsAoSize.zw;
                float3 r = WorldAt(uv + float2(px.x, 0)) - at, l = at - WorldAt(uv - float2(px.x, 0));
                float3 u = WorldAt(uv + float2(0, px.y)) - at, d = at - WorldAt(uv - float2(0, px.y));
                float3 dx = dot(r, r) < dot(l, l) ? r : l, dy = dot(u, u) < dot(d, d) ? u : d;
                float3 normal = normalize(cross(dx, dy) + float3(0.0, 1e-9, 0.0));
                if (dot(normal, at - GetCameraPositionWS()) > 0.0) normal = -normal;

                // (the radius in pixels, at most its share of the picture, and in metres what is left of it then)
                float perMetre = 0.5 * _HacsAoSize.y * abs(UNITY_MATRIX_P._m11) / max(depth, 0.05);
                float reach = min(_HacsAo.x * perMetre, _HacsAo.y * _HacsAoSize.y);
                float radius = reach / perMetre, square = radius * radius;
                if (reach < 1.0) return float4(1.0, depth, 0.0, 0.0);
                // (a turn for each pixel: fixed in the picture, spread by the blur)
                float turn = 6.2831853 * frac(52.9829189 * frac(dot(floor(uv * _HacsAoSize.xy), float2(0.06711056, 0.00583715))));
                // (what stands less than this out of the surface is its own facets and the depth's steps)
                float least = 0.008 + 0.002 * depth;
                float sum = 0.0;
                [unroll] for (int k = 0; k < SAMPLES; k++)
                {
                    float share = (k + 0.5) / SAMPLES, angle = turn + k * 2.3999632;
                    float2 tap = uv + float2(cos(angle), sin(angle)) * (share * reach) * px;
                    float3 v = WorldAt(tap) - at;
                    float vv = dot(v, v), f = max(square - vv, 0.0) / square;
                    sum += f * f * f * max(dot(v, normal) - least, 0.0) * radius / (vv + 0.01 * square);
                }
                float open = saturate(1.0 - _HacsAo.z * 1.5 * sum / SAMPLES);
                float held = lerp(_HacsAoRange.z, 1.0, smoothstep(_HacsAoRange.x, _HacsAoRange.y, depth)) * (1.0 - smoothstep(0.6 * _HacsAoRange.w, _HacsAoRange.w, depth));
                return float4(lerp(1.0, open, held), depth, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Occlusion blur"
            Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float depth = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0).g;
                return float4(Blurred(input.texcoord, float2(_HacsAoSize.z, 0.0), depth), depth, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Occlusion over the picture"
            Blend Zero SrcColor, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float raw = RawDepth(uv), depth = EyeDepth(raw);
                float3 at = WorldAt(uv, raw);
                float3 normal = normalize(cross(ddx(at), ddy(at)) + float3(0.0, 1e-9, 0.0));
                if (depth >= _HacsAoRange.w) return half4(1, 1, 1, 1);
                if (dot(normal, at - GetCameraPositionWS()) > 0.0) normal = -normal;
                float open = Blurred(uv, float2(0.0, _HacsAoSize.w), depth);
                // (the sun's share of the light here, by its shadow map: that share keeps its light)
                float sun = Luminance(_MainLightColor.rgb) * saturate(dot(normal, _MainLightPosition.xyz));
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                sun *= MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
            #endif
                float share = sun / (sun + Luminance(_GlossyEnvironmentColor.rgb) + 1e-3);
                float light = lerp(open, 1.0, share * _HacsAo.w);
                return half4(light, light, light, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
