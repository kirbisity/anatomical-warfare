// Hacs/Showcase/Ground: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "Hacs/Showcase/Ground"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Gain ("Gain", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define HACS_INST_COLOR
            #define HACS_WET_OFF
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Gain;

            void HacsSurface(Varyings i, inout HacsSurf s)
            {
                float2 uv = i.uv.xy;
                float3 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float2 e = _MainTex_TexelSize.xy * 1.5;
                float h = dot(t, 0.3333);
                float hx = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(e.x, 0)).rgb, 0.3333);
                float hz = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, e.y)).rgb, 0.3333);
                float patch = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * 0.043 + 0.37).g;
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                s.albedo = t * tint.rgb * lerp(0.8, 1.14, patch);
                s.normalWS = normalize(s.normalWS + half3(h - hx, 0, h - hz) * 7.0);
                s.metallic = 0;
                s.smoothness = 0.08 + 0.12 * h;
            }
            #include "HacsUrpForward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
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
            #define HACS_WET_OFF
            #define HACS_PASS_SHADOW
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #define HACS_INST_COLOR
            #define HACS_WET_OFF
            #define HACS_PASS_DEPTH
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #define HACS_INST_COLOR
            #define HACS_WET_OFF
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
