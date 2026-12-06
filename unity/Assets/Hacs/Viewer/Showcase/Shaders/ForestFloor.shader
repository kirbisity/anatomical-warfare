// The flagship wood's floor (slice F4): the forest's litter and, where the men fight, wet trodden mud with standing water (the user's mud reference: churned
// earth, puddles, a low raking sun in them), two scanned grounds (Poly Haven, CC0) laid by the world's own x and z and mixed by the mesh's colour (r: mud),
// lit by URP's physically based light. Hand-written; not a twin.
// F6: the floor is grass all through (the user; the web's Sekigahara and the reference). Where the earth shows is no longer the mesh's colour but the wear's picture
// (ShowcaseForest.Wear: r scuffed bare, g trodden, b the floor's short grass): mud and standing water only in the bare patches' lows, trodden ground toward dry
// earth, and between the floor's blades the ground wears the grass's own colour.
Shader "Hacs/Showcase/ForestFloor"
{
    Properties
    {
        _GroundMap ("Forest ground: colour", 2D) = "white" {}
        _GroundNormal ("Forest ground: normal", 2D) = "bump" {}
        _GroundArm ("Forest ground: occlusion, roughness, metal", 2D) = "white" {}
        _MudMap ("Mud: colour", 2D) = "white" {}
        _MudNormal ("Mud: normal", 2D) = "bump" {}
        _MudArm ("Mud: occlusion, roughness, metal", 2D) = "white" {}
        _LeafMap ("Leaves on the mud: colour", 2D) = "white" {}
        _WearMap ("Wear: bare, trodden, the floor's grass", 2D) = "black" {}
        _WearArea ("Wear: 1 / its side (m), trodden ground toward earth", Vector) = (0.02, 0.5, 0, 0)
        _Sward ("The ground under the floor's grass (rgb), its share (a)", Color) = (0.34, 0.42, 0.16, 0.75)
        _Vary ("Variation: leaves on the mud (noise from, to), the ground's light and dark, the mud's relief", Vector) = (0.5, 0.75, 0.35, 0)
        _GroundTint ("Forest ground tint", Color) = (1, 1, 1, 1)
        _MudTint ("Mud tint", Color) = (1, 1, 1, 1)
        _Tiling ("Tiles a metre: ground, mud; normal scale; wet darkening", Vector) = (0.3, 0.25, 1, 0.6)
        _Wet ("Wet: mud's roughness scale, puddles from, puddles to, puddle scale 1/m", Vector) = (0.5, 0.55, 0.7, 0.3)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_GroundMap); SAMPLER(sampler_GroundMap);
        TEXTURE2D(_GroundNormal); TEXTURE2D(_GroundArm);
        TEXTURE2D(_MudMap); TEXTURE2D(_MudNormal); TEXTURE2D(_MudArm); TEXTURE2D(_LeafMap);
        TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);
        CBUFFER_START(UnityPerMaterial)
        half4 _GroundTint;
        half4 _MudTint;
        float4 _Tiling;
        float4 _Wet;
        float4 _Vary;
        float4 _WearArea;
        half4 _Sward;
        CBUFFER_END

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
        }
        float Fbm(float2 p) { return Noise(p) * 0.5 + Noise(p * 2.13 + 7.1) * 0.3 + Noise(p * 4.7 + 3.3) * 0.2; }
        // (F5) the trodden mud's own relief, 0 low to 1 high: ruts along the floor's long way, the hollows feet leave, broad swells
        float Relief(float2 at)
        {
            float ruts = Noise(float2(at.x * 0.3 + Noise(at * 0.4) * 2.5, at.y * 1.7 + Noise(at * 0.3 + 4.0) * 2.0) + 11.0);
            float trodden = Noise(at * 3.1 + 5.0) * 0.6 + Noise(at * 6.3 + 2.0) * 0.4;
            return ruts * 0.25 + trodden * 0.3 + Noise(at * 0.5 + 17.0) * 0.45;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 colour : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 colour : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.colour = input.colour;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                // each ground laid twice at unlike scales and turned, mixed by a slow noise: no tile to be seen
                float2 uvA = at * _Tiling.x, uvA2 = float2(at.y, -at.x) * _Tiling.x * 0.37 + 0.31;
                float2 uvB = at * _Tiling.y, uvB2 = float2(-at.y, at.x) * _Tiling.y * 0.41 + 0.57;
                half mixA = smoothstep(0.3, 0.7, Fbm(at * 0.21)), mixB = smoothstep(0.3, 0.7, Fbm(at * 0.17 + 9.0));
                half3 groundColour = lerp(SAMPLE_TEXTURE2D(_GroundMap, sampler_GroundMap, uvA).rgb, SAMPLE_TEXTURE2D(_GroundMap, sampler_GroundMap, uvA2).rgb, mixA) * _GroundTint.rgb;
                half3 groundArm = lerp(SAMPLE_TEXTURE2D(_GroundArm, sampler_GroundMap, uvA).rgb, SAMPLE_TEXTURE2D(_GroundArm, sampler_GroundMap, uvA2).rgb, mixA);
                half3 groundNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_GroundNormal, sampler_GroundMap, uvA), _Tiling.z);
                half3 mudColour = lerp(SAMPLE_TEXTURE2D(_MudMap, sampler_GroundMap, uvB).rgb, SAMPLE_TEXTURE2D(_MudMap, sampler_GroundMap, uvB2).rgb, mixB) * _MudTint.rgb;
                half3 mudArm = lerp(SAMPLE_TEXTURE2D(_MudArm, sampler_GroundMap, uvB).rgb, SAMPLE_TEXTURE2D(_MudArm, sampler_GroundMap, uvB2).rgb, mixB);
                half3 mudNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_MudNormal, sampler_GroundMap, uvB), _Tiling.z);

                // the mud's edge ragged: the mesh's mud share against a noise and the litter's own relief
                half3 wear = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, at * _WearArea.x + 0.5).rgb;
                half ragged = Fbm(at * 0.9) - 0.5;
                half mud = smoothstep(0.42, 0.58, wear.r + ragged * 0.5 + (groundArm.r - 0.5) * 0.2);
                // between the floor's blades: thatch and moss in the grass's colour, the litter's own light and dark kept; where trodden, toward dry earth
                half trodden = saturate(wear.g + ragged * 0.3 * wear.g);
                half3 thatch = _Sward.rgb * (0.45 + 1.6 * dot(groundColour, half3(0.3, 0.6, 0.1)));
                groundColour = lerp(groundColour, thatch, wear.b * _Sward.a * (1.0 - 0.6 * trodden));
                groundColour = lerp(groundColour, mudColour * 1.15, trodden * _WearArea.y);
                // (F5) the mud's relief: its slope tilts the light, its lows hold the wet, its ridges dry paler
                float high = Relief(at);
                float2 slope = float2(Relief(at + float2(0.06, 0)) - high, Relief(at + float2(0, 0.06)) - high) / 0.06;
                // standing water in the mud's lows
                half water = smoothstep(_Wet.y, _Wet.z, Fbm(at * _Wet.w + 3.7) * 0.6 + (1.0 - mudArm.r) * 0.2 + (1.0 - high) * 0.2 * saturate(_Vary.w * 4.0) + 0.1 * (1.0 - saturate(_Vary.w * 4.0))) * mud;
                // fallen leaves trodden into the mud in drifts, never under water; the whole floor lighter and darker in slow patches
                half leaves = smoothstep(_Vary.x, _Vary.y, Fbm(at * 0.31 + 21.0)) * (1.0 - water);
                mudColour = lerp(mudColour, SAMPLE_TEXTURE2D(_LeafMap, sampler_GroundMap, at * _Tiling.y * 1.3 + 0.2).rgb * _MudTint.rgb * 1.25, leaves * 0.85);
                half patch = 1.0 + _Vary.z * (Fbm(at * 0.09 + 40.0) * 2.0 - 1.0);
                groundColour *= patch; mudColour *= patch;
                half3 albedo = lerp(groundColour, mudColour * lerp(1.0, 1.0 - _Tiling.w, saturate(water * 1.5 + 0.35)), mud);
                half roughness = lerp(groundArm.g, lerp(saturate(mudArm.g * _Wet.x), 0.03, water), mud);
                half occlusion = lerp(groundArm.r, lerp(mudArm.r, 1.0, water), mud);
                mudColour *= lerp(1.0, 0.72 + 0.5 * high, saturate(_Vary.w * 4.0));
                albedo = lerp(groundColour, mudColour * lerp(1.0, 1.0 - _Tiling.w, saturate(water * 1.5 + 0.35)), mud);
                mudNormal = normalize(half3(mudNormal.xy - slope * _Vary.w, mudNormal.z));
                occlusion *= lerp(1.0, 0.7 + 0.3 * smoothstep(0.2, 0.6, high), mud * saturate(_Vary.w * 4.0) * (1.0 - water));
                half3 normalTS = lerp(groundNormal, lerp(mudNormal, half3(0, 0, 1), water * 0.95), mud);
                half3 n = normalize(input.normalWS);
                half3 normalWS = normalize(n * normalTS.z + half3(normalTS.x, 0, normalTS.y));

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
                surface.smoothness = 1.0 - roughness;
                surface.occlusion = occlusion;
                surface.alpha = 1;
                surface.normalTS = normalTS;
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
            ZWrite On ColorMask R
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
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
