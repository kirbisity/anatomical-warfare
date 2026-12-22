// (final rounds, the Colosseum) An arena's sand, for any place that fights on raked sand: a fine scan laid in the world's metres twice over (two scales, one turned,
// so no tile reads), its colour moved slowly over metres (paler dry drifts, darker damper hollows), the rake's lines in the normal where nobody has trodden, and
// where men have (the wear map: r scuffed by planted feet, g trodden; ShowcaseForest.Wear, and the live prints of ArenaPrints) the crust broken: churned, pitted,
// darker sand with pebbles showing. Lit by URP's own light (the sun through the awning's cookie, the fight's probe). Hand-written; under Resources so a player keeps it.
Shader "Hacs/Places/ArenaSand"
{
    Properties
    {
        _BaseMap ("Fine sand: colour", 2D) = "white" {}
        _NormalMap ("Fine sand: normal", 2D) = "bump" {}
        _CoarseMap ("Churned sand: colour", 2D) = "white" {}
        _CoarseNormal ("Churned sand: normal", 2D) = "bump" {}
        _WearMap ("Wear: scuffed, trodden", 2D) = "black" {}
        _PrintMap ("Live prints: r pressed, g thrown up", 2D) = "black" {}
        _Tint ("The dry sand's colour (times the scan over its mean)", Color) = (0.8, 0.68, 0.5, 1)
        _Churned ("The churned sand's colour (times the scan over its mean)", Color) = (0.6, 0.48, 0.34, 1)
        _MeanFine ("The fine scan's mean colour (the tint is over it)", Color) = (0.6, 0.45, 0.32, 1)
        _MeanCoarse ("The coarse scan's mean colour", Color) = (0.57, 0.43, 0.3, 1)
        _Tiles ("Metres a tile: x fine, y the second laying, z coarse", Vector) = (1.7, 4.3, 2.2, 0)
        _WearArea ("x: 0.5 / the wear map's half side (m); y: 0.5 / the prints' half side; z: the wear everywhere (the arena's use before the fight)", Vector) = (0.02, 0.02, 0.2, 0)
        _Rake ("The rake: x spacing m, y depth (the normal's tilt), z how far its lines wander (m), w their shade", Vector) = (0.11, 0.5, 0.25, 0.06)
        _Relief ("x: the fine normal's scale, y: the coarse normal's, z: the pits' depth where churned, w: the drifts' (metres across, a slow swell)", Vector) = (1, 1.4, 0.8, 0.25)
        _Vary ("x: the colour's slow change (share), y: its warmth's, z: roughness", Vector) = (0.16, 0.06, 0.95, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_CoarseMap); SAMPLER(sampler_CoarseMap);
        TEXTURE2D(_CoarseNormal); SAMPLER(sampler_CoarseNormal);
        TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);
        TEXTURE2D(_PrintMap); SAMPLER(sampler_PrintMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Tint;
        half4 _Churned;
        half4 _MeanFine;
        half4 _MeanCoarse;
        float4 _Tiles;
        float4 _WearArea;
        float4 _Rake;
        float4 _Relief;
        float4 _Vary;
        float4 _PrintMap_TexelSize;
        CBUFFER_END

        float SandHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
        float SandNoise(float2 x)
        {
            float2 i = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(SandHash(i), SandHash(i + float2(1, 0)), f.x), lerp(SandHash(i + float2(0, 1)), SandHash(i + float2(1, 1)), f.x), f.y);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                // the sand laid twice (the second larger and turned), each weighted by a slow noise: the scan's own tile is never seen
                float2 uvA = p / _Tiles.x, uvB = float2(p.x * 0.819 - p.y * 0.574, p.x * 0.574 + p.y * 0.819) / _Tiles.y + 0.37;
                float mix = smoothstep(0.3, 0.7, SandNoise(p * 0.37 + 11.0));
                half3 fine = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvA).rgb, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb, mix) / max(_MeanFine.rgb, 0.01);
                half3 fineN = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvA), _Relief.x), UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvB), _Relief.x), mix);
                float2 uvC = p / _Tiles.z + 0.11;
                half3 coarse = SAMPLE_TEXTURE2D(_CoarseMap, sampler_CoarseMap, uvC).rgb / max(_MeanCoarse.rgb, 0.01);
                half3 coarseN = UnpackNormalScale(SAMPLE_TEXTURE2D(_CoarseNormal, sampler_CoarseNormal, uvC), _Relief.y);

                // the wear: the record's (the map), the fight's own prints, and the arena's use before it (patches, thicker toward the middle where bouts are fought)
                half2 worn = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, p * _WearArea.x + 0.5).rg;
                half2 prints = SAMPLE_TEXTURE2D(_PrintMap, sampler_PrintMap, p * _WearArea.y + 0.5).rg;
                float n1 = SandNoise(p * 0.21 + 3.7), n2 = SandNoise(p * 0.9 + 19.3), n3 = SandNoise(p * 3.1 + 7.1);
                float used = saturate((n1 * 0.65 + n2 * 0.35 - 0.52) * 3.0) * _WearArea.z;
                float churn = saturate(worn.r * 1.3 + worn.g * 0.7 + used + prints.g);
                // (the crust breaks in lumps, not as a fog: the churn's edge is pushed by the fine noise)
                churn = saturate((churn - 0.25 + (n3 - 0.5) * 0.5) * 2.2);

                // the colour: dry and pale, moved slowly (drifts paler, hollows darker and a little warmer); churned, the darker sand from under the crust
                float slow = SandNoise(p * 0.07 + 41.0) * 0.6 + n1 * 0.4 - 0.5;
                half3 dry = fine * _Tint.rgb * (1.0 + slow * 2.0 * _Vary.x) * half3(1.0 + slow * _Vary.y, 1.0, 1.0 - slow * _Vary.y);
                half3 albedo = lerp(dry, coarse * _Churned.rgb, churn * 0.85);

                // the relief: the rake's lines (wandering a little, gone where trodden), the pits where churned, a slow swell everywhere, a print's dish and rim
                float along = p.y + sin(p.x * 0.31 + n1 * 2.0) * _Rake.z + (n2 - 0.5) * 0.06;
                float phase = along / max(_Rake.x, 0.01) * 6.2832;
                float raked = (1.0 - churn) * saturate(1.0 - used * 1.5);
                // (far off the lines are finer than a pixel: they fade into the sand's own roughness, and never shimmer)
                float pixel = length(fwidth(p));
                raked *= saturate(1.0 - pixel / (_Rake.x * 0.45));
                float2 slope = float2(0.0, cos(phase) * _Rake.y * raked);
                albedo *= 1.0 - _Rake.w * raked * (0.5 - 0.5 * sin(phase));
                float e = 0.06;
                float pit0 = SandNoise(p * 5.3 + 1.7) * 0.6 + SandNoise(p * 13.0 + 9.1) * 0.4;
                float pitX = SandNoise((p + float2(e, 0)) * 5.3 + 1.7) * 0.6 + SandNoise((p + float2(e, 0)) * 13.0 + 9.1) * 0.4;
                float pitZ = SandNoise((p + float2(0, e)) * 5.3 + 1.7) * 0.6 + SandNoise((p + float2(0, e)) * 13.0 + 9.1) * 0.4;
                slope += float2(pitX - pit0, pitZ - pit0) / e * 0.12 * _Relief.z * (0.25 + churn);
                float e2 = 0.4;
                float sw0 = SandNoise(p * 0.55 + 23.0);
                slope += float2(SandNoise((p + float2(e2, 0)) * 0.55 + 23.0) - sw0, SandNoise((p + float2(0, e2)) * 0.55 + 23.0) - sw0) / e2 * _Relief.w;
                float2 texel = _PrintMap_TexelSize.xy / max(_WearArea.y, 1e-5);
                float pr0 = prints.r;
                float prX = SAMPLE_TEXTURE2D(_PrintMap, sampler_PrintMap, (p + float2(texel.x, 0)) * _WearArea.y + 0.5).r;
                float prZ = SAMPLE_TEXTURE2D(_PrintMap, sampler_PrintMap, (p + float2(0, texel.y)) * _WearArea.y + 0.5).r;
                slope += float2(prX - pr0, prZ - pr0) * 1.6;
                albedo *= 1.0 - 0.22 * pr0;

                half3 detail = lerp(fineN, coarseN, churn);
                // (the ground is level: tangent x, bitangent z)
                half3 normalWS = normalize(half3(detail.x - slope.x, detail.z, detail.y - slope.y));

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
                surface.specular = 0;
                surface.smoothness = 1.0 - saturate(_Vary.z);
                // (the pits and the grooves hold their own shade: the sky's fill does not reach their floors)
                surface.occlusion = saturate(1.0 - 0.35 * churn * (1.0 - pit0) - 0.15 * raked * (0.5 - 0.5 * sin(phase)));
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.fog);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
