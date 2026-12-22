// (live4) The landscape trees' shadows on the land past the sun's shadow maps (PlaceTreeShade): a soft ellipse a tree laid on the ground away from the sun, multiplied
// over the land. Each is as strong as the real shadow has faded there (URP's own fade at the shadow distance: none where the maps draw the tree's shadow) and as the
// sun is there (the cloud's cookie: no sun shadow in a cloud's shade), and fades into the far haze. Vertex colour a: the shadow's strength at that point.
Shader "Hacs/Showcase/TreeShade"
{
    Properties
    {
        _Shade ("The shadow's colour (the land times this where the sun is wholly taken)", Color) = (0.42, 0.47, 0.58, 1)
        _Far ("The distance (m) the shadow fades into the haze over", Float) = 1400
        _Always ("Drawn inside the shadow maps' reach too (0..1: a test)", Float) = 0
        _Soil ("(live7) The contact's colour under a tree (vertex red 0): the land times this, drawn whatever the sun", Color) = (0.5, 0.45, 0.36, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Shade;
            float _Far;
            half _Always;
            half4 _Soil;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half strength : TEXCOORD1; half contact : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.strength = input.color.a;
                o.contact = 1.0 - input.color.r;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                // (none where the shadow maps draw it: URP's fade, 0 inside the shadow distance, 1 past it)
                half past = max(GetMainLightShadowFade(p), _Always);
                half sun = 1.0;
            #if defined(_LIGHT_COOKIES)
                sun = SampleMainLightCookie(p).r;
            #endif
                half away = exp(-distance(p, GetCameraPositionWS()) / max(_Far, 1.0));
                // (and as strong as the sun is: a night's moon lays none)
                half light = saturate(dot(_MainLightColor.rgb, half3(0.2126, 0.7152, 0.0722)) * 0.8);
                half k = saturate(input.strength * lerp(past * sun * light, 1.0, input.contact) * away);
                return half4(lerp(half3(1, 1, 1), lerp(_Shade.rgb, _Soil.rgb, input.contact), k), 1);
            }
            ENDHLSL
        }
    }
}
