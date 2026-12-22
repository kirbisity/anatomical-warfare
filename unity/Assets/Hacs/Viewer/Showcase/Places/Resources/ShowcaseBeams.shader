// The sun's beams under the storm's break (round 2, ShowcaseBeams): soft sheets of lit air in the world, each along the sun's ray from the cloud's base down
// into the ground, turned about its own axis to face the eye; brightest across its middle, faded at its top (the cloud), where it meets the land (the scene's
// depth) and near the eye; a few streaks along each. Added to the scene's light (HDR, before the grade and the tone curve). Hand-written.
//   _HacsBeamAxis: xyz the way to the sun (unit), w the beams' fade near the eye (m)
//   _HacsBeamTint: rgb the beams' light (the sun's times the finish's strength)
//   vertex: position an end of the beam's axis; uv0 x the side (-1, 1), y along (0 the top, 1 the foot); uv1 x the width (m), y the beam's own light, z its streaks' seed
Shader "Hacs/Showcase/Beams"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off ZTest LEqual Cull Off Blend One One

        Pass
        {
            Name "Beams"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _HacsBeamAxis;
            float4 _HacsBeamTint;

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float4 beam : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float3 uv : TEXCOORD0; float4 beam : TEXCOORD1; float4 screen : TEXCOORD2; float eye : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position.xyz);
                float3 axis = _HacsBeamAxis.xyz;
                float3 view = normalize(_WorldSpaceCameraPos - world);
                float3 side = cross(axis, view);
                side = dot(side, side) > 1e-6 ? normalize(side) : float3(1, 0, 0);
                world += side * input.uv.x * input.beam.x * 0.5;
                o.position = TransformWorldToHClip(world);
                o.uv = float3(input.uv, 0);
                o.beam = input.beam;
                o.screen = ComputeScreenPos(o.position);
                o.eye = distance(world, _WorldSpaceCameraPos);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float across = input.uv.x;
                float along = input.uv.y;
                // (soft across: brightest in the middle; streaks along it, a few per beam)
                float body = exp(-across * across * 2.5);
                float streak = 0.55 + 0.45 * sin(across * (5.0 + 4.0 * frac(input.beam.z * 7.13)) + input.beam.z * 31.0);
                // (faded into the cloud at the top, and lit more toward the land, where the eye looks through more of it)
                float top = smoothstep(0.0, 0.45, along) * smoothstep(1.0, 0.8, along);
                // (faded where it meets what stands in front of it or the land: the scene's depth)
                float2 uv = input.screen.xy / input.screen.w;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float here = LinearEyeDepth(input.position.z, _ZBufferParams);
                float soft = saturate((scene - here) / (40.0 + here * 0.08));
                float near = saturate((input.eye - _HacsBeamAxis.w) / max(_HacsBeamAxis.w, 1.0));
                float light = body * streak * top * soft * near * input.beam.y;
                return half4(_HacsBeamTint.rgb * light, 0.0);
            }
            ENDHLSL
        }
    }
}
