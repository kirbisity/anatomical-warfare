// Hacs/Places/Blades: the indirect blades of a stood place (terrain design S1, section 2.5). PlaceBlades.compute grows them round the camera from the place's
// density map; PlaceBlades.cs draws them with Graphics.RenderMeshIndirect. The look is the page's blade (Shaders/PlaceBlades.hlsl). They cast no shadow (the
// design's budget: they receive the sun's) but a dry steppe's sparse tussocks (live10); they are in the depth and depth-normals passes so the depth prime and SSAO see them. Under Resources so a player
// build keeps it (it is found by name only when PlaceBlades.Enabled).
Shader "Hacs/Places/Blades"
{
    Properties
    {
        uBlades ("low, high, flowers, face", Vector) = (0.3, 0.62, 0, 0.35)
        uRoot ("Root brightness", Float) = 0.3
        uWidth ("Blade width at the root (m)", Float) = 0.018
        uGrass ("Grass", Color) = (0.3, 0.5, 0.2, 1)
        uDry ("Dry", Color) = (0.7, 0.6, 0.3, 1)
        uFlowerA ("Flower A", Color) = (1, 1, 1, 1)
        uFlowerB ("Flower B", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BladeVertUrp
            #pragma fragment BladeFragUrp
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #define HACS_PASS_FORWARD
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpPlants.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/PlaceBlades.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BladeVertUrp
            #pragma fragment BladeFragDepth
            #define HACS_PASS_DEPTH
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpPlants.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/PlaceBlades.hlsl"
            ENDHLSL
        }
        Pass
        {
            // (live10: a dry steppe's sparse tussocks cast the low sun's long shadows, PlaceBlades.CastsShadows; an even sward does not)
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BladeVertUrp
            #pragma fragment BladeFragDepth
            #define HACS_PASS_SHADOW
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpPlants.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/PlaceBlades.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BladeVertUrp
            #pragma fragment BladeFragNormals
            #define HACS_PASS_NORMALS
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpPlants.g.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/PlaceBlades.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
