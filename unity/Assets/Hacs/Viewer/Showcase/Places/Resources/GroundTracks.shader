// (12-24) The marks feet and fallen men press in ground that keeps them (snow: PlaceDress.Tracks; Fx.GroundTracks lays the quads). Each mark is a small hollow: the
// texture holds its slope (rg, in the mark's own frame) and its depth (a), and the hollow is shaded by the scene's own sun: the wall facing the sun lighter, the wall
// turned from it and the floor darker and a little blue. Drawn over the ground by twice-multiply (0.5 leaves the ground as it is), so it takes the ground's light, shade
// and fog at any hour without a light of its own. Hand-written; under Resources so a player build keeps it.
//   uv0: the mark's own square; uv1: the cosine and sine of its turn on the ground; colour a: how deep (0..1)
Shader "Hacs/Places/GroundTracks"
{
    Properties
    {
        _MainTex ("Slope (rg) and depth (a)", 2D) = "gray" {}
        _Shade ("Floor shade", Float) = 0.22
        _Relief ("Wall relief", Float) = 0.5
        _Cool ("Shade blue", Float) = 0.06
        _Fade ("Fades from, to (m)", Vector) = (40, 70, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off ZTest LEqual Cull Off Blend DstColor SrcColor
        Offset -1, -1

        Pass
        {
            Name "Tracks"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _Fade;
            float _Shade;
            float _Relief;
            float _Cool;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float2 turn : TEXCOORD1; float4 colour : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 turn : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.uv = input.uv;
                float far = distance(world, _WorldSpaceCameraPos);
                o.turn = float3(input.turn, input.colour.a * (1.0 - smoothstep(_Fade.x, _Fade.y, far)));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float2 slope = t.rg * 2.0 - 1.0;
                // (the mark's slope turned onto the ground: x across it, y along its way)
                float2 lie = float2(slope.x * input.turn.x - slope.y * input.turn.y, slope.x * input.turn.y + slope.y * input.turn.x);
                float3 sun = _MainLightPosition.xyz;
                // (a low sun rakes it: the same slope shows more)
                float lit = dot(lie, sun.xz) / max(0.3, sun.y + 0.3);
                float deep = input.turn.z;
                float shade = 0.5 - 0.5 * _Shade * t.a * deep + 0.5 * _Relief * lit * deep;
                shade = clamp(shade, 0.22, 0.8);
                float dark = saturate((0.5 - shade) * 2.0);
                return half4(shade * (1.0 - _Cool * dark), shade, shade * (1.0 + _Cool * dark), 1.0);
            }
            ENDHLSL
        }
    }
}
