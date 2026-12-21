// (round 14) A far tree of the flagship wood as crossed cards (ShowcaseForest.Impostor): the real tree's colour and normals baked from three sides at load into
// _BaseMap and _NormalMap (view space of each bake, packed), drawn with the same light as the wood's own plants (Hacs/Showcase/Forest: the sun through its
// cascades, the leaf's let-through light, the wind), cut where the bake drew nothing, and casting its cut shadow. The cards' tangent is each bake's right, their
// normal its eye; the back of a card mirrors the normal's depth.
Shader "Hacs/Showcase/ForestImpostor"
{
    Properties
    {
        _BaseMap ("Baked colour (a: drawn)", 2D) = "white" {}
        _NormalMap ("Baked normal (view space, packed)", 2D) = "bump" {}
        _Cutoff ("Cut", Float) = 0.4
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Tint2 ("Second tint", Color) = (1, 1, 1, 1)
        _Rough ("Roughness", Float) = 0.8
        _Translucency ("Sun let through (rgb, a: how tight toward the sun)", Color) = (0, 0, 0, 4)
        _Wind ("Wind: sway m, flutter m, height m of full sway, 0", Vector) = (0, 0, 1, 0)
        _Snow ("Snow lying on what faces the sky (0..1)", Float) = 0
        _SnowColour ("Snow's colour", Color) = (0.86, 0.9, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // (12-21) the landscape's far trees are drawn from one buffer of their places (PlaceLandscapeStage, as Hacs/Showcase/Forest's tufts); the wood's own stand as objects
        #pragma instancing_options procedural:ForestTuft
        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
        StructuredBuffer<float4x4> _HacsTufts;
        int _HacsTuftBase;
        #endif
        void ForestTuft()
        {
        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
            float4x4 m = _HacsTufts[unity_InstanceID + _HacsTuftBase];
            unity_ObjectToWorld = m;
            float3x3 r = (float3x3)m;
            float3 c0 = cross(r[1], r[2]), c1 = cross(r[2], r[0]), c2 = cross(r[0], r[1]);
            float3x3 inverse = transpose(float3x3(c0, c1, c2)) / dot(r[0], c0);
            float3 back = -mul(inverse, float3(m._14, m._24, m._34));
            unity_WorldToObject = float4x4(float4(inverse[0], back.x), float4(inverse[1], back.y), float4(inverse[2], back.z), float4(0, 0, 0, 1));
        #endif
        }
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Tint;
        half4 _Tint2;
        half4 _Translucency;
        float4 _Wind;
        half _Cutoff;
        half _Rough;
        half _Snow;
        half4 _SnowColour;
        CBUFFER_END
        float4 _HacsWind;

        // the wood's sway (Hacs/Showcase/Forest's Blown, its shake left out: a card has no needles to shake)
        float3 Blown(float3 positionWS, float3 positionOS)
        {
            if (_Wind.x <= 0.0) return positionWS;
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float t = _HacsWind.y, strength = _HacsWind.w;
            float2 way = _HacsWind.xz;
            float high = saturate(positionOS.y / max(_Wind.z, 0.01));
            high *= high;
            float phase = dot(origin.xz, float2(0.37, 0.23));
            float gust = 0.5 + 0.5 * sin(t * 0.6 - dot(positionWS.xz, way) * 0.11 + sin(dot(positionWS.xz, float2(-way.y, way.x)) * 0.07) * 2.0);
            float sway = (0.55 + 0.45 * sin(t * 1.3 + phase)) * (0.35 + 0.65 * gust) + 0.18 * sin(t * 2.7 + phase * 1.7);
            positionWS.xz += way * (sway * _Wind.x * high * strength);
            return positionWS;
        }
        void Cut(float2 uv) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 tangentWS : TEXCOORD3;
                half fog : TEXCOORD4;
                half vary : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = Blown(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                o.fog = ComputeFogFactor(o.positionCS.z);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.vary = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(base.a - _Cutoff);
                half3 albedo = base.rgb * lerp(_Tint.rgb, _Tint2.rgb, input.vary);
                // the baked normal: x along the card's tangent, y up, z toward the bake's eye (the card's normal); seen from behind, its depth mirrored
                half3 baked = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv).xyz * 2.0 - 1.0;
                half3 n = normalize(input.normalWS), t = normalize(input.tangentWS);
                half3 normalWS = normalize(t * baked.x + half3(0, 1, 0) * baked.y + n * (front ? baked.z : -baked.z));
                // (next17) the snow on the crown's tops, by the baked normal (Hacs/Showcase/Forest's own)
                if (_Snow > 0.0) albedo = lerp(albedo, _SnowColour.rgb, _Snow * saturate((normalWS.y - 0.15) * 2.0));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fog;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.smoothness = 1.0 - saturate(_Rough);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 colour = UniversalFragmentPBR(inputData, surface);
                if (_Translucency.r + _Translucency.g + _Translucency.b > 0.0)
                {
                    Light sun = GetMainLight(inputData.shadowCoord, input.positionWS, inputData.shadowMask);
                    half toward = pow(saturate(dot(inputData.viewDirectionWS, -sun.direction)), max(1.0, _Translucency.a));
                    half lit = saturate(dot(-normalWS, sun.direction)) * 0.6 + 0.4;
                    colour.rgb += albedo * _Translucency.rgb * sun.color * (sun.shadowAttenuation * lit * (0.25 + toward));
                }
                colour.rgb = MixFog(colour.rgb, input.fog);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = Blown(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { Cut(input.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformWorldToHClip(Blown(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { Cut(input.uv); return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformWorldToHClip(Blown(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                Cut(input.uv);
                half3 n = normalize(input.normalWS);
                return half4(front ? n : -n, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
