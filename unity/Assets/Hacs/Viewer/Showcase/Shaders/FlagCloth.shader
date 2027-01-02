// Hacs/Showcase/FlagCloth: a flag's cloth that wears a picture (FlagCloths, TownMesh.Hung.Picture): Hacs/Showcase/Props (written by hand from it, 12-25) with
// the cloth's fractions in uv0 and an image over them in place of painted pieces; cloth all over (rough, no metal). Lit, shadowed, wetted and hazed as Props.
Shader "Hacs/Showcase/FlagCloth"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Gain ("Gain", Float) = 1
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
                // (the cloth's own fractions in uv: x from the staff to the fly, y from the top down; the picture's first row is the cloth's top)
                // (the picture lies over the cloth's own ground, its alpha how much of it: a hung flag's is the whole cloth, a standard's the charges alone,
                // the ground between them the flag's own colour as the pieces and the crowd have it)
                float4 picture = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(i.uv.x, 1.0 - i.uv.y));
                float3 side = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
                s.albedo = lerp(i.color.rgb * lerp(float3(1, 1, 1), side, i.color.a), picture.rgb * _Gain, picture.a);
                s.metallic = 0;
                s.smoothness = 0.05 * 0.93;
                s.coat = 0;
                s.drink = 1;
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
