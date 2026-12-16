// Hacs/Showcase/Face: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "Hacs/Showcase/Face"
{
    Properties
    {
        _Color ("Skin over the atlas neutral", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "gray" {}
        _Relief ("Relief (the head model's normal map)", 2D) = "bump" {}
        _Rough ("Roughness (green)", 2D) = "white" {}
        _Fine ("The face's own normal map (blue: where the eye is open)", 2D) = "bump" {}
        _Detail ("Detail masks", 2D) = "black" {}
        _Wrinkle ("Wrinkle map", 2D) = "bump" {}
        _Pores ("Pores", 2D) = "gray" {}
        _FineGain ("Fine relief gain", Float) = 0.5
        _Fill ("Ambient fill", Float) = 1
        _Scatter ("Light let through the skin", Float) = 0.5
        _Neutral ("Atlas neutral", Float) = 0.45
        _Seed ("Detail seed", Float) = 0
        _Stubble ("Stubble", Float) = 0
        _Freckles ("Freckles", Float) = 0
        _Moles ("Moles", Float) = 0
        _Redness ("Redness", Float) = 0
        _Wrinkles ("Wrinkles", Float) = 0
        _HairTint ("Hair over the skin", Vector) = (1, 1, 1, 0)
        _Hairline ("Hairline", Float) = 0.2
        _Temple ("Temple", Float) = 0
        _Sideburn ("Sideburn", Float) = 0.5
        _HairNape ("Nape", Float) = 0.64
        _HairDensity ("Hair density", Float) = 0
        _Crown ("Crown", Float) = 0
        _HairSeed ("Hair seed", Float) = 0
        _Beard ("Beard", Float) = 0
        _Mustache ("Mustache", Float) = 0
        _Lid ("Lid (0 open to 1 shut)", Float) = 0
        _Mouth ("Mouth (open, rest tall)", Vector) = (0, 1, 0, 0)
        _MouthBare ("Mouth bare", Vector) = (0, 0, 0, 0)
        _MouthBand ("Mouth band", Vector) = (0.69, 0.7, 0.05, 1)
        _Gaze ("Gaze", Vector) = (0, 0, 0, 0)
        _Flush ("Flush (effort, 0..1)", Float) = 0
        _Bruise ("Bruise (head damage times the bruise share)", Float) = 0
        _BruiseSide ("Bruise side (0 seeded, 1 u above 0.5, -1 below, 2 front)", Float) = 0
        _ScatterTint ("The colour light takes through the skin", Color) = (1, 0.62, 0.52, 1)
        _SkinEnv ("The sky's reflection on the skin (of the ambient)", Float) = 0.55
        _Catchlight ("The eyes' catchlight", Float) = 0.5
        _Age ("Age (years)", Float) = 30
        _Female ("Female", Float) = 0
        _Sheen ("The second, sharper lobe's weight", Float) = 0.25
        _HairGrey ("The share of the hairs gone grey", Float) = 0
        _GreyTint ("A grey hair over the skin", Vector) = (1, 1, 1, 0)
        _Shaved ("A shaved pate (queue, sakayaki, kegul): drawn as stubble", Float) = 0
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
            #pragma multi_compile _ _PAINTED
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_local_vertex _ _HEAD_BANK
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
            #include "HacsFaceSurf.g.hlsl"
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
            #pragma multi_compile_local_vertex _ _HEAD_BANK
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
            #pragma multi_compile_local_vertex _ _HEAD_BANK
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
            #pragma multi_compile_local_vertex _ _HEAD_BANK
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
