// Hacs/Showcase/Props: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "Hacs/Showcase/Props"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Gain ("Gain", Float) = 1
        // (the rattan shield's face: coils from its middle to its rim, 0 for everything else; seen from both sides)
        _Coils ("Coils", Float) = 0
        _CoilRadius ("Coiled face's radius (m)", Float) = 0.3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Cull [_Cull]
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ForwardVertex
            #pragma fragment ForwardFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local_vertex _ _SHOE_PAINT
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define HACS_INST_COLOR
            #define HACS_FIGURE
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Gain, _Coils, _CoilRadius;

            void HacsSurface(Varyings i, inout HacsSurf s)
            {
                float3 side = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
                s.albedo = i.color.rgb * lerp(float3(1, 1, 1), side, i.color.a);
                s.metallic = saturate(i.uv.y);
                s.smoothness = saturate(i.uv.x) * 0.93;
                s.coat = s.metallic > 0.5 ? 0.5 : 0;
                // (a banner's cloth, staves, straps: they drink the rain; only what is polished past them sheds it)
                s.drink = s.metallic > 0.5 ? 0 : 1 - smoothstep(0.62, 0.75, s.smoothness);
                if (_Coils > 0)
                {
                    // rattan coiled round and round from the middle and sewn, six canes bound across it (HacsPropsCoil.shader, the first pipeline's)
                    float3 local = TransformWorldToObject(i.positionWS);
                    float2 p = local.xy;
                    float r = length(p) + 1e-5, at = r / _CoilRadius * _Coils, h = sin(3.14159 * frac(at)), sector = 6.28318 / 6.0;
                    // (a coil thinner than two pixels is its mean)
                    float seen = saturate(1.5 - 1.2 * fwidth(at));
                    float off = (frac((atan2(p.y, p.x) - 1.5708) / sector + 0.5) - 0.5) * sector * r;
                    float spoke = (1 - smoothstep(0.004, 0.0065, abs(off))) * step(0.03, r);
                    s.albedo *= lerp(lerp(0.82, 0.55 + 0.55 * h, seen), 1.35 - 0.35 * step(0.5, frac(at * 0.5)) * seen, spoke);
                    float3 out3 = TransformObjectToWorldDir(float3(p / r, 0));
                    s.normalWS = normalize(s.normalWS * (s.facing > 0 ? 1 : -1) - out3 * cos(3.14159 * frac(at)) * 0.45 * seen * (1 - spoke));
                    s.metallic = 0;
                    s.smoothness = 0.28;
                    s.coat = 0;
                }
            }
            #include "HacsUrpForward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Cull [_Cull]
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define HACS_INST_COLOR
            #define HACS_FIGURE
            #define HACS_PASS_SHADOW
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Cull [_Cull]
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #define HACS_INST_COLOR
            #define HACS_FIGURE
            #define HACS_PASS_DEPTH
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Cull [_Cull]
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #define HACS_INST_COLOR
            #define HACS_FIGURE
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
