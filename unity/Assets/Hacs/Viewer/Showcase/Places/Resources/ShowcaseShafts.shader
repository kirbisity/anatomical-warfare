// The sun's shafts in the screen (next20, ShowcaseShafts): the bright sky of the frame (the storm's break round the sun, its lit cloud edges) kept, the rest
// black, at a quarter of the frame's size; smeared out from the sun's place on the screen in two passes (each a run of samples toward the sun, the second
// finer), so each bright gap throws rays down across the land; laid over the frame in the sun's colour. Hand-written. Drawn by ShowcaseShafts before the
// post effects (the scene's light, before the grade and the tone curve).
//   _HacsShaftSun:  xy the sun's place on the screen (0..1, may lie off it), z the shafts' strength (0: none), w the sky's light a pixel must pass to throw one
//   _HacsShaftTint: rgb the sun's colour (its light), w the run's length as a share of the way to the sun
//   _HacsShaftStep: x this pass's samples' spread (1 the first pass, a fraction the second), y the decay along the run
Shader "Hacs/Showcase/Shafts"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HacsShaftSun;
            float4 _HacsShaftTint;
            float4 _HacsShaftStep;
            TEXTURE2D(_HacsShaftMask);
            float _HacsShaftReach; // (round 2) x the bright sky throws rays only this far from the sun's place (screen heights; 0: anywhere)

            #define SHAFT_SAMPLES 24
        ENDHLSL

        // 0: the bright sky only (nothing in front of it), above the threshold, a quarter size
        Pass
        {
            Name "Shafts mask"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                float sky = raw <= 1e-6 ? 1.0 : 0.0;
            #else
                float sky = raw >= 1.0 - 1e-6 ? 1.0 : 0.0;
            #endif
                float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float light = dot(c, float3(0.2126, 0.7152, 0.0722));
                float over = max(0.0, light - _HacsShaftSun.w) / max(_HacsShaftSun.w, 1e-4);
                // (fading toward the screen's edge: a ray must not start at the frame's border)
                float2 edge = min(uv, 1.0 - uv);
                float inside = saturate(min(edge.x, edge.y) * 20.0);
                // (round 2: only the break near the sun throws rays: the bright haze along the horizon smeared into a cream wall over the frame)
                float2 off = (uv - _HacsShaftSun.xy) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float near = _HacsShaftReach > 0.0 ? saturate(1.0 - length(off) / _HacsShaftReach) : 1.0;
                return half4(sky * inside * near * near * saturate(over).xxx, 1.0);
            }
            ENDHLSL
        }

        // 1: smeared toward the sun (a run of samples from the pixel toward the sun's place), _BlitTexture the mask or the first pass
        Pass
        {
            Name "Shafts smear"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 toward = (_HacsShaftSun.xy - uv) * _HacsShaftTint.w * _HacsShaftStep.x / SHAFT_SAMPLES;
                float3 sum = 0;
                float weight = 1.0, total = 0.0;
                [unroll] for (int i = 0; i < SHAFT_SAMPLES; i++)
                {
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb * weight;
                    total += weight;
                    weight *= _HacsShaftStep.y;
                    uv += toward;
                }
                return half4(sum / max(total, 1e-4), 1.0);
            }
            ENDHLSL
        }

        // 2: laid over the frame: the frame plus the rays in the sun's light
        Pass
        {
            Name "Shafts over"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float3 rays = SAMPLE_TEXTURE2D_LOD(_HacsShaftMask, sampler_LinearClamp, uv, 0).rgb;
                c.rgb += rays * _HacsShaftTint.rgb * _HacsShaftSun.z;
                return c;
            }
            ENDHLSL
        }
    }
}
