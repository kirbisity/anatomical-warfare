// The flagship wood's real plants (slice F4): trunks, needles, saplings, ferns, shrubs, grass, stumps and roots (Poly Haven's scans, CC0), lit by URP's own
// physically based light (the sun through its cascades, the fight's probe as ambient and mirror), with what a plant needs over a stone: both faces lit, the
// sun let through a leaf toward the eye (the bright green backlit leaves of the video), and the place's wind in the vertices. Hand-written; not a twin.
//   _HacsWind: xz the wind's way, y the fight's clock (s), w its strength.
Shader "Hacs/Showcase/Forest"
{
    Properties
    {
        _BaseMap ("Base colour", 2D) = "white" {}
        _NormalMap ("Normal", 2D) = "bump" {}
        _ArmMap ("Occlusion, roughness, metal", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Tint2 ("Second tint (plants: varied by where each stands)", Color) = (1, 1, 1, 1)
        _NormalScale ("Normal scale", Float) = 1
        _Rough ("Roughness scale", Float) = 1
        _Foliage ("Foliage: both faces, the normal turned up by this share", Float) = 0
        _Translucency ("Sun let through (rgb, a: how tight toward the sun)", Color) = (0, 0, 0, 4)
        _Wind ("Wind: sway m, flutter m, height m of full sway, 0", Vector) = (0, 0, 1, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Cutoff ("Leaf cards: the base map's alpha cut here (keyword _HACS_CUT)", Float) = 0.5
        _Snow ("Snow lying on what faces the sky (0..1)", Float) = 0
        _SnowColour ("Snow's colour", Color) = (0.86, 0.9, 0.95, 1)
        _VertexShade ("The vertex colour's shade on the albedo (0: none; the round crowns' baked inside and underside)", Float) = 0
        _Wrap ("The sun wrapped round (0: Lambert; 1: the page's crown light, n.l x 0.7 + 0.3)", Float) = 0
        _NearFade ("Fades out at the lens (1: a plant; 0: pebbles, flowers, the rest)", Float) = 0
        _Age ("Weathered (0..1): patchy grime, rain streaks and a ragged damp line over the vertex shade (the kit's old walls, timber and thatch)", Float) = 0
        _AgeTint ("The grime's colour (times the albedo where it lies)", Color) = (0.72, 0.68, 0.56, 1)
        _AgeDamp ("The damp: x the vertex shade's darkening it starts at, y how fast it comes on; z the broad weathering (patches and runs that read from afar); w dressed limestone's run-off, ochre and pitting", Vector) = (0.05, 3.2, 0, 0)
        _MossTint ("The damp's and moss's colour (times the albedo low down, where the vertex shade is dark)", Color) = (0.55, 0.6, 0.42, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // (F5) the grass's tufts are drawn from one buffer of their places on the graphics card (ShowcaseForest.Draw: no list of matrices sent each frame)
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
        TEXTURE2D(_ArmMap); SAMPLER(sampler_ArmMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Tint;
        half4 _Tint2;
        half4 _Translucency;
        float4 _Wind;
        half _NormalScale;
        half _Rough;
        half _Foliage;
        half _Cull;
        half _Cutoff;
        half _Snow;
        half4 _SnowColour;
        half _VertexShade;
        half _Wrap;
        half _NearFade;
        half _Age;
        half4 _AgeTint;
        half4 _MossTint;
        half4 _AgeDamp;
        CBUFFER_END
        float4 _HacsWind;
        float _HacsFoliageFillMore;

        // (live7) the kit's weathering, in the world's metres so no two walls age alike and no tile repeats: patches of grime (two octaves of value noise, a metre
        // and a third of one), rain streaks run down from the tops (noise stretched tall), and the vertex shade's damp line made ragged and tinted with moss
        float AgeHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float AgeNoise(float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(AgeHash(i), AgeHash(i + float3(1, 0, 0)), f.x), lerp(AgeHash(i + float3(0, 1, 0)), AgeHash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(AgeHash(i + float3(0, 0, 1)), AgeHash(i + float3(1, 0, 1)), f.x), lerp(AgeHash(i + float3(0, 1, 1)), AgeHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }
        // (final, the coastal fort) rain runs, each its own: the ground plan cut in cells of 1 / freq m, a run down the middle of some, each cell's run with its own width,
        // strength, and its own stretches of the wall's height (a stretched noise drew every run the same long blob, side by side in rows)
        float AgeRuns(float3 p, float freq, float tall)
        {
            float2 g = float2(p.x + p.z, p.z - p.x) * (0.7071 * freq);
            float2 cell = floor(g), f = frac(g) - 0.5;
            float h = AgeHash(float3(cell.x, 5.0, cell.y)), k = frac(h * 37.31), w = frac(h * 91.7);
            float y = p.y * tall + h * 61.0, yi = floor(y), yf = frac(y);
            yf = yf * yf * (3.0 - 2.0 * yf);
            float along = lerp(AgeHash(float3(yi, cell.x, cell.y)), AgeHash(float3(yi + 1.0, cell.x, cell.y)), yf);
            float body = saturate(1.0 - length(f + float2(k - 0.5, w - 0.5) * 0.3) / (0.14 + 0.2 * w));
            return body * body * saturate((along - (0.25 + 0.5 * k)) * 3.0) * step(0.35, h);
        }
        // the albedo weathered: shade is the vertex shade (1 high and clean, under 1 toward the foot or the eaves)
        half3 Aged(half3 albedo, float3 p, half shade)
        {
            if (_Age <= 0.0) return albedo * shade;
            float patch = AgeNoise(p * 0.9) * 0.65 + AgeNoise(p * 2.7 + 13.1) * 0.35;
            float streak = AgeNoise(float3(p.x * 3.1 + p.z * 3.1, p.y * 0.22, p.z * 0.7 - p.x * 0.7));
            float grime = saturate((patch - 0.38) * 2.2) * 0.75 + saturate((streak - 0.55) * 3.0) * 0.45;
            albedo = lerp(albedo, albedo * _AgeTint.rgb, saturate(grime * _Age));
            // (live8) the broad weathering (_AgeDamp.z, a limewash's): the grime above is a metre's and reads at the door; from 30 to 80 m it averages out and
            // the wall read clean. Discoloured patches a few metres across and long grey rain runs, a hand to half a metre wide, from the eaves down
            if (_AgeDamp.z > 0.0)
            {
                float broad = AgeNoise(p * 0.33 + 5.3) * 0.6 + AgeNoise(p * 0.12 + 2.1) * 0.4;
                float runs = AgeNoise(float3(p.x * 1.4 + p.z * 1.4, p.y * 0.12, p.z * 0.45 - p.x * 0.45));
                float dirt = saturate((broad - 0.36) * 1.9) * 0.7 + saturate((runs - 0.48) * 2.6) * 0.6;
                albedo = lerp(albedo, albedo * _AgeTint.rgb * half3(0.8, 0.82, 0.8), saturate(dirt * _AgeDamp.z));
            }
            // (final, the coastal fort) dressed limestone (_AgeDamp.w): black run-off from the wall's head in tall narrow streaks, gathered in broad dirty stretches and
            // clean ones; ochre washes where the stone weeps iron; the courses each a little their own tone (0.42 m); the face pitted in small dark hollows
            if (_AgeDamp.w > 0.0)
            {
                float across = p.x * 0.7071 + p.z * 0.7071, other = p.z * 0.7071 - p.x * 0.7071;
                float stretch = AgeNoise(float3(across * 0.16, p.y * 0.05, other * 0.16) + 9.7);
                float run = max(AgeRuns(p, 1.6, 0.13), AgeRuns(p + 7.3, 4.5, 0.22) * 0.7);
                float black = saturate(run * 1.6) * saturate((stretch - 0.36) * 3.0 + 0.15);
                float rust = saturate((AgeNoise(float3(across * 1.3, p.y * 0.16, other * 1.3) + 21.0) - 0.56) * 3.2) * saturate((0.62 - stretch) * 4.0 + 0.3);
                float course = AgeHash(float3(floor(p.y / 0.42), 3.0, floor((across + other * 0.3) * 0.9 + floor(p.y / 0.42) * 0.37)));
                float pit = saturate((AgeNoise(p * 9.0) * 0.6 + AgeNoise(p * 23.0 + 5.0) * 0.4 - 0.66) * 7.0) * saturate((AgeNoise(p * 0.7 + 31.0) - 0.35) * 2.5);
                half s = saturate(_AgeDamp.w);
                // (the scan's own brown blotches, a tile's across and so the same in every course, drawn two thirds toward its mean: dressed limestone is one even
                // cream, its marks the courses and the run-off under its edges)
                albedo = lerp(albedo, _Tint.rgb * half3(0.29, 0.235, 0.14), 0.66 * s);
                albedo *= lerp(1.0, 0.9 + 0.2 * course, s);
                albedo = lerp(albedo, albedo * half3(1.08, 0.78, 0.46), saturate(rust * 0.3 * _AgeDamp.w));
                albedo = lerp(albedo, albedo * half3(0.2, 0.19, 0.18), saturate(black * 0.8 * _AgeDamp.w));
                albedo *= 1.0 - 0.55 * pit * s;
            }
            // the damp: the vertex shade's gradient pushed by the noise into a ragged tide line, below it the moss's colour and the shade
            float wet = saturate((1.0 - shade - _AgeDamp.x) * _AgeDamp.y + (patch - 0.5) * 0.9 * _Age);
            albedo = lerp(albedo, albedo * _MossTint.rgb, saturate(wet * _Age));
            return albedo * lerp(shade, saturate(shade + (patch - 0.5) * 0.25), saturate(_Age));
        }

        // the wind on a vertex: the whole plant leaning with the gusts (more the higher), its ends shaking
        float3 Blown(float3 positionWS, float3 positionOS)
        {
            if (_Wind.x + _Wind.y <= 0.0) return positionWS;
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float t = _HacsWind.y, strength = _HacsWind.w;
            float2 way = _HacsWind.xz;
            float high = saturate(positionOS.y / max(_Wind.z, 0.01));
            high *= high;
            float phase = dot(origin.xz, float2(0.37, 0.23));
            float gust = 0.5 + 0.5 * sin(t * 0.6 - dot(positionWS.xz, way) * 0.11 + sin(dot(positionWS.xz, float2(-way.y, way.x)) * 0.07) * 2.0);
            float sway = (0.55 + 0.45 * sin(t * 1.3 + phase)) * (0.35 + 0.65 * gust) + 0.18 * sin(t * 2.7 + phase * 1.7);
            positionWS.xz += way * (sway * _Wind.x * high * strength);
            float away = saturate(length(positionOS.xz) * 0.8) + high;
            float3 shake = float3(sin(t * 6.1 + positionWS.x * 2.9 + positionWS.y * 1.7), sin(t * 5.3 + positionWS.z * 3.1 + positionWS.x * 1.3) * 0.6, sin(t * 6.7 + positionWS.z * 2.3 + positionWS.y * 2.1));
            positionWS += shake * (_Wind.y * away * strength * (0.4 + 0.6 * gust));
            return positionWS;
        }

        // (12-21) leaf cards (the island tree's leaves and twigs): the base map's alpha cut, only where the material has _HACS_CUT (the needles and the kit stay opaque)
        // (12-25, Pavia: the camera behind the general stood inside a wood's bushes, the frame black leaves; Sekigahara's twigs pure white before the lens.) A plant
        // at the lens fades out, dithered as one body fades into another (HacsUrp.hlsl): gone under _HacsLeafNear.x m of the eye's depth, whole from .y m beyond it.
        // Unset (0, 0): no fade. Never in the shadow pass (its depth is the light's): the plant's shadow stays.
        float4 _HacsLeafNear;
        void NearCut(float4 positionCS)
        {
            float share = saturate((positionCS.w - _HacsLeafNear.x) / max(_HacsLeafNear.y, 1e-3));
            if (_NearFade > 0.5 && share < 1.0)
            {
                float dither = frac(52.9829189 * frac(dot(floor(positionCS.xy), float2(0.06711056, 0.00583715))));
                clip(share - dither - 1e-4);
            }
        }
        void Cut(float2 uv)
        {
        #if defined(_HACS_CUT)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            // (round 15: the lamps, torches and floodlights too. Without these the kit drawn in this shader (the places' boxes, the port's containers and cranes, the
            // subway's walls, the arena's stands) took the sun and the ambient only, so the Night family's lamps lit the floor (its Terrain) and the men (URP Lit) and
            // left every built thing black against the sky)
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP   // (the phone renderer is Forward+)
            #pragma multi_compile_local _ _HACS_CUT
            #include "FlameLights.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half fog : TEXCOORD4;
                half vary : TEXCOORD5;
                half shade : TEXCOORD6;
                half occlusion : TEXCOORD7;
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
                o.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(o.positionCS.z);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.vary = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
                o.shade = lerp(1.0, input.color.r, _VertexShade);
                o.occlusion = lerp(1.0, input.color.a, _VertexShade);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                NearCut(input.positionCS);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
            #if defined(_HACS_CUT)
                clip(base.a - _Cutoff);
            #endif
                half3 albedo = Aged(base.rgb * lerp(_Tint.rgb, _Tint2.rgb, input.vary), input.positionWS, input.shade);
                half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, input.uv).rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
                half3 n = normalize(input.normalWS);
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = cross(n, tangent) * input.tangentWS.w;
                half3 normalWS = normalize(tangent * normalTS.x + bitangent * normalTS.y + n * normalTS.z);
                if (_Foliage > 0.0)
                {
                    if (!front) normalWS = -normalWS;
                    normalWS = normalize(lerp(normalWS, half3(0, 1, 0), _Foliage));
                }
                // (next17) snow lying on what faces the sky: a snowy place's crowns and boughs white on their tops (PlaceLandscapeStage: the place's snow share)
                if (_Snow > 0.0)
                {
                    half3 g = front ? n : -n;
                    albedo = lerp(albedo, _SnowColour.rgb, _Snow * saturate((g.y - 0.15) * 2.0));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fog;
                inputData.bakedGI = SampleSH(normalWS);
                // (final, Edo pass 3) a night's needles and leaves lit by more of the sky than the land (PlaceWeatherLook.FoliageFill): black against the sky else
                if (_Foliage > 0.0 || _Snow > 0.0 || _Wrap > 0.0) inputData.bakedGI *= (1.0 + _HacsFoliageFillMore);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.smoothness = 1.0 - saturate(arm.g * _Rough);
                surface.occlusion = arm.r * input.occlusion;
                surface.alpha = 1;
                surface.normalTS = normalTS;

                half4 colour = UniversalFragmentPBR(inputData, surface);
                if (_Translucency.r + _Translucency.g + _Translucency.b > 0.0)
                {
                    // the sun through the leaf: strongest looking toward the sun, cut by the sun's shadow
                    Light sun = GetMainLight(inputData.shadowCoord, input.positionWS, inputData.shadowMask);
                    half toward = pow(saturate(dot(inputData.viewDirectionWS, -sun.direction)), max(1.0, _Translucency.a));
                    half lit = saturate(dot(-normalWS, sun.direction)) * 0.6 + 0.4;
                    colour.rgb += albedo * _Translucency.rgb * sun.color * (sun.shadowAttenuation * lit * (0.25 + toward));
                }
                if (_Wrap > 0.0)
                {
                    // (next18) the page's crown light: the sun wrapped round the mass (n.l x 0.7 + 0.3), less what Lambert already gave
                    Light sunW = GetMainLight(inputData.shadowCoord, input.positionWS, inputData.shadowMask);
                    half nl = dot(normalWS, sunW.direction);
                    half wrap = max(nl * 0.7 + 0.3, 0.0) - saturate(nl);
                    colour.rgb += albedo * sunW.color * (sunW.shadowAttenuation * sunW.distanceAttenuation * wrap * _Wrap);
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
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_local _ _HACS_CUT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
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
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { Cut(input.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _HACS_CUT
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
            half4 Frag(Varyings input) : SV_Target { NearCut(input.positionCS); Cut(input.uv); return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _HACS_CUT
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
                NearCut(input.positionCS);
                Cut(input.uv);
                half3 n = normalize(input.normalWS);
                if (_Foliage > 0.0) n = normalize(lerp(front ? n : -n, half3(0, 1, 0), _Foliage));
                return half4(n, 0);
            }
            ENDHLSL
        }

        // (round 14) the plant's own colour or its normal, unlit, for ShowcaseForest's impostor bake (drawn only by its command buffer: no pipeline draws this pass).
        // _HacsBakeNormal 0: the albedo (the base map times the mean of the two tints); 1: the normal in the bake's view space, packed 0..1. Alpha 1 where drawn.
        Pass
        {
            Name "HacsBake"
            Tags { "LightMode" = "HacsBake" }
            ZWrite On ZTest LEqual Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _HACS_CUT
            float _HacsBakeNormal;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalVS : TEXCOORD1; half shade : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalVS = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(input.normalOS));
                o.shade = lerp(1.0, input.color.r, _VertexShade);
                return o;
            }
            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                Cut(input.uv);
                if (_HacsBakeNormal > 0.5)
                {
                    float3 n = normalize(front ? input.normalVS : -input.normalVS);
                    // (view space looks down -z: a face toward the bake's eye has +z)
                    if (_Foliage > 0.0) n = normalize(lerp(n, mul((float3x3)UNITY_MATRIX_V, float3(0, 1, 0)), _Foliage));
                    return half4(n * 0.5 + 0.5, 1);
                }
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                return half4(base.rgb * (_Tint.rgb + _Tint2.rgb) * 0.5 * input.shade, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
