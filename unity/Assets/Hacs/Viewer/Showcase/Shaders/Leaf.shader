// The showcase's leaves and motes in the air (slice F2, ShowcaseLeaves): drawn by Unity's ParticleSystem, lit as the page lights its drift
// (src/env/particles.js ENV_PARTICLE_VERTEX), per pixel and through the sun's own shadow cascades, so a leaf in a shaft is lit and one in a crown's
// shade is not. Hand-written (not one of the parity shaders' twins).
//   A leaf (_GLOW off): the page's outline (pointed at both ends), two-sided; the sun on it as it faces the sun (0.45 + 0.55 |n.l|, the page's) and
//   the sun let through it toward an eye looking up the light (_Through x the page's pow(toward the sun, 9): lit like a lamp's shade), and the sky.
//   A mote (_GLOW on): a soft dot, added; seen only by the sunlight it throws forward (the page's 0.12 + 1.6 pow(toward, 5)), twinkling, none in shade.
// Each particle's colour (rgb) is its own (the place's drift colours), its alpha a seed for the twinkle.
Shader "Hacs/Showcase/Leaf"
{
    Properties
    {
        _Through ("Sun let through toward the sun", Float) = 1.6
        _MoteSize ("A mote's size (m)", Float) = 0.008
        _MoteNear ("A mote's fade in from the eye (x to y m)", Vector) = (2, 4, 0, 0)
        _MoteCap ("A mote's brightest", Float) = 0.25
        [Toggle(_GLOW)] _Glow ("Mote (added, seen by forward scatter)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Name "Leaf"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _GLOW
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _Through;
            float _MoteSize;
            float4 _MoteNear;   // (x, y: a mote's fade in from x to y metres from the eye)
            float _MoteCap;     // (a mote's brightest)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                // (a particle's vertices come world space: the system simulates in the world, its renderer's matrix the identity)
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uv = input.uv * 2.0 - 1.0;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 eye = GetCameraPositionWS();
                float3 fromEye = normalize(input.positionWS - eye);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float lit = sun.shadowAttenuation * sun.distanceAttenuation;
                float toward = saturate(dot(fromEye, sun.direction));
                // (nothing drawn at the eye: the page's fade within 0.25 to 0.9 m of it)
                float near = smoothstep(0.25, 0.9, distance(input.positionWS, eye));
            #if defined(_GLOW)
                // (live9, a deliberate difference from the page: a mote within a few metres of the eye drew as a glowing green-yellow orb, a bokeh ball
                // the page's tiny points never make. Motes fade out closer than 4 m (gone by 2 m), so the drift reads as motes in the sun at range only)
                float dEye = distance(input.positionWS, eye);
                float cover = (1.0 - smoothstep(0.35, 1.0, length(uv))) * smoothstep(_MoteNear.x, _MoteNear.y, dEye);
                float seed = input.color.a;
                float twinkle = 0.55 + 0.45 * sin(_Time.y * (2.0 + 5.0 * seed) + seed * 60.0);
                float3 colour = input.color.rgb * sun.color * lit * (0.12 + 1.6 * pow(toward, 5.0)) * twinkle * cover;
                // (round 19: a mote smaller than a pixel landed whole on the one pixel it happened to cover, three times white against the sun: the frame's fireflies,
                // bloomed. Its light now spread as its share of that pixel, and no mote brighter than the bloom's knee)
                float px = _MoteSize * UNITY_MATRIX_P[1][1] * _ScreenParams.y * 0.5 / max(distance(input.positionWS, eye), 1e-3);
                // (live9: and none brighter than a third of the bloom's knee, so no mote blooms into an orb at any range)
                colour = min(colour * saturate(px * px), _MoteCap);
                colour = MixFogColor(colour, 0, input.fog);
                return half4(colour, 1.0);
            #else
                // a leaf's outline: pointed at both ends (the page's)
                clip(1.0 - uv.x * uv.x - abs(uv.y));
                clip(near - 0.5);
                float3 n = normalize(input.normalWS);
                float facing = 0.45 + 0.55 * abs(dot(n, sun.direction));
                float3 light = sun.color * lit * (facing + _Through * pow(toward, 9.0)) + SampleSH(n * sign(dot(n, -fromEye) + 1e-4));
                float3 colour = MixFog(input.color.rgb * light, input.fog);
                return half4(colour, 1.0);
            #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
