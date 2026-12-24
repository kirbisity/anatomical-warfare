// Hacs/Showcase/Armour: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "Hacs/Showcase/Armour"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0 body, 1 steel, 2 tile, 3 cloth, 4 foil)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (0 off: the page's doubleSided; 2 back: its single-sided skin)", Float) = 0
        _Metallic ("Metalness", Range(0, 1)) = 0
        _Roughness ("Roughness", Range(0, 1)) = 1
        _OfficialRoughness ("Steel's roughness in the official look (probe-lite.js steel; negative: _Roughness)", Float) = -1
        _MainTex ("Tile albedo (A: lace mask)", 2D) = "white" {}
        _BumpMap ("Tile normal (A: second mask)", 2D) = "bump" {}
        _OrmTex ("Tile ORM", 2D) = "white" {}
        _CordA ("Lace colour A", Color) = (1, 1, 1, 1)
        _CordB ("Lace colour B", Color) = (1, 1, 1, 1)
        _Plates ("Laced plates across, rows (0: no tones)", Vector) = (0, 0, 0, 0)
        _Fabric ("Cloth over plates (a brigandine's shell: matte quilted cloth, the tile's metal its rivet heads alone in _CordA)", Float) = 0
        _Atlas ("Cloth atlas", 2D) = "white" {}
        _AtlasInfo ("Cloth atlas: grid, cell px, pad px, size px", Vector) = (8, 256, 16, 2048)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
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
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define HACS_SKINNED
            #define HACS_INST_COLOR
            #define HACS_ARMOUR
            #define HACS_FINISH
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
            #include "HacsArmourSurf.g.hlsl"
            #include "HacsUrpForward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define HACS_SKINNED
            #define HACS_INST_COLOR
            #define HACS_ARMOUR
            #define HACS_FINISH
            #define HACS_PASS_SHADOW
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #define HACS_SKINNED
            #define HACS_INST_COLOR
            #define HACS_ARMOUR
            #define HACS_FINISH
            #define HACS_PASS_DEPTH
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _HACS_FADE
            #define HACS_SKINNED
            #define HACS_INST_COLOR
            #define HACS_ARMOUR
            #define HACS_FINISH
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
