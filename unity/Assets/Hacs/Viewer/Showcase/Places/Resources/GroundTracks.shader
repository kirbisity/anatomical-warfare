// (12-24) The marks feet and fallen men press in ground that keeps them (snow: PlaceDress.Tracks; Fx.GroundTracks lays the quads). Each mark is a small hollow: the
// texture holds its slope (rg, in the mark's own frame) and its depth (a), and the hollow is shaded by the scene's own sun: the wall facing the sun lighter, the wall
// turned from it and the floor darker and blue, for the floor lies in the wall's own shadow and sees only a part of the sky. Drawn over the ground by twice-multiply (0.5 leaves the ground as it is), so it takes the ground's light, shade
// and fog at any hour without a light of its own. Hand-written; under Resources so a player build keeps it.
//   (12-25: three squares side by side in the texture: a shod sole, a churned hollow, a bare or wrapped foot)
//   uv0: the mark's own square; uv1: the cosine and sine of its turn on the ground; colour a: how deep (0..1)
Shader "Hacs/Places/GroundTracks"
{
    Properties
    {
        _MainTex ("Slope (rg) and depth (a)", 2D) = "gray" {}
        _Shade ("Floor's light lost", Float) = 0.55
        _Relief ("Wall relief", Float) = 0.5
        _Cool ("Shade blue", Float) = 0.22
        _Fade ("Fades from, to (m)", Vector) = (40, 70, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off ZTest LEqual Cull Off Blend DstColor SrcColor
        Offset -1, -1

        // (where feet have trodden over one another the snow is pressed once: the first hollow laid keeps the place, or a path of prints went black)
        Pass
        {
            Name "Tracks"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Replace }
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
            #ifdef TRACKS_RIM
                clip(0.18 - t.a);
            #else
                clip(t.a - 0.18);
            #endif
                float2 slope = t.rg * 2.0 - 1.0;
                // (the mark's slope turned onto the ground: x across it, y along its way)
                float2 lie = float2(slope.x * input.turn.x - slope.y * input.turn.y, slope.x * input.turn.y + slope.y * input.turn.x);
                float3 sun = _MainLightPosition.xyz;
                // (a low sun rakes it: the same slope shows more)
                float lit = dot(lie, sun.xz) / max(0.3, sun.y + 0.3);
                float deep = input.turn.z;
                // (the wall towards the sun throws its shadow in: what lies that way, within the shadow's length, is it less deep than here)
                float2 to = sun.xz / max(length(sun.xz), 1e-3), own = float2(to.x * input.turn.x + to.y * input.turn.y, -to.x * input.turn.y + to.y * input.turn.x);
                float reach = clamp(0.10 * length(sun.xz) / max(sun.y, 0.15), 0.04, 0.34), cell = floor(min(input.uv.x, 0.999) * 3.0) / 3.0;
                float2 at = input.uv + own * reach * float2(0.1667, 0.5);
                at.x = clamp(at.x, cell + 0.003, cell + 0.330);
                float wall = 1.0 - SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, saturate(at), 1).a, near = 1.0 - SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, saturate(lerp(input.uv, at, 0.5)), 1).a;
                float cast = t.a * saturate(max(wall, near) * 1.3), hollow = t.a * deep;
                float lost = _Shade * hollow * (0.62 + 0.38 * cast);
                float shade = 0.5 * (1.0 - lost) * (1.0 + _Relief * lit * deep * (1.0 - 0.55 * cast));
                // (12-25: no wall or rim more than a sixth lighter than the snow round it: at 0.72 the pushed-up rim shone as if wet)
                shade = clamp(shade, 0.12, 0.58);
                float dark = saturate(lost * 1.6);
                return half4(shade * (1.0 - _Cool * dark), shade * (1.0 - 0.25 * _Cool * dark), shade * (1.0 + _Cool * dark), 1.0);
            }
            ENDHLSL
        }
        // the pushed-up rims, on what no foot has pressed
        Pass
        {
            Name "Rims"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Keep }
            HLSLPROGRAM
            #define TRACKS_RIM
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
            #ifdef TRACKS_RIM
                clip(0.18 - t.a);
            #else
                clip(t.a - 0.18);
            #endif
                float2 slope = t.rg * 2.0 - 1.0;
                // (the mark's slope turned onto the ground: x across it, y along its way)
                float2 lie = float2(slope.x * input.turn.x - slope.y * input.turn.y, slope.x * input.turn.y + slope.y * input.turn.x);
                float3 sun = _MainLightPosition.xyz;
                // (a low sun rakes it: the same slope shows more)
                float lit = dot(lie, sun.xz) / max(0.3, sun.y + 0.3);
                float deep = input.turn.z;
                // (the wall towards the sun throws its shadow in: what lies that way, within the shadow's length, is it less deep than here)
                float2 to = sun.xz / max(length(sun.xz), 1e-3), own = float2(to.x * input.turn.x + to.y * input.turn.y, -to.x * input.turn.y + to.y * input.turn.x);
                float reach = clamp(0.10 * length(sun.xz) / max(sun.y, 0.15), 0.04, 0.34), cell = floor(min(input.uv.x, 0.999) * 3.0) / 3.0;
                float2 at = input.uv + own * reach * float2(0.1667, 0.5);
                at.x = clamp(at.x, cell + 0.003, cell + 0.330);
                float wall = 1.0 - SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, saturate(at), 1).a, near = 1.0 - SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, saturate(lerp(input.uv, at, 0.5)), 1).a;
                float cast = t.a * saturate(max(wall, near) * 1.3), hollow = t.a * deep;
                float lost = _Shade * hollow * (0.62 + 0.38 * cast);
                float shade = 0.5 * (1.0 - lost) * (1.0 + _Relief * lit * deep * (1.0 - 0.55 * cast));
                // (12-25: no wall or rim more than a sixth lighter than the snow round it: at 0.72 the pushed-up rim shone as if wet)
                shade = clamp(shade, 0.12, 0.58);
                float dark = saturate(lost * 1.6);
                return half4(shade * (1.0 - _Cool * dark), shade * (1.0 - 0.25 * _Cool * dark), shade * (1.0 + _Cool * dark), 1.0);
            }
            ENDHLSL
        }
    }
}
