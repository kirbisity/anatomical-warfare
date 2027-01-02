// The hair cards (lane hair): shell layers, cards, plaits and knots (Face/HairCards.cs), alpha to coverage with a clip under it, strand highlights along the
// hair (HacsHairStrands.hlsl). Two SubShaders: the Universal Render Pipeline's (the showcase look) and the built-in pipeline's (the battle viewer's looks,
// lit as the faces are: the place's probe in the official look, its haze). The per-man numbers come in a property block (HeadRenderer.HairBlock).
Shader "Hacs/Hair"
{
    Properties
    {
        _HairColor ("Hair", Color) = (0.2, 0.13, 0.08, 1)
        _GreyColor ("Grey hair", Color) = (0.64, 0.65, 0.67, 1)
        _HairGrey ("The share of the hairs gone grey", Float) = 0
        _HairSeed ("Seed", Float) = 0
        _Hairline ("Hairline", Float) = 0.2
        _Temple ("Temple", Float) = 0
        _Sideburn ("Sideburn", Float) = 0.5
        _HairNape ("Nape", Float) = 0.64
        _HairDensity ("Density", Float) = 1
        _Crown ("Crown bare", Float) = 0
        _Age ("Age", Float) = 30
        _Cutoff ("Clip under", Range(0, 1)) = 0.35
        _Spec1 ("The white highlight", Float) = 0.22
        _Spec2 ("The coloured highlight", Float) = 0.45
        _Volume ("A bare head's fuller cap (the showcase look)", Float) = 0
    }

    // ---- the Universal Render Pipeline
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "../Showcase/Shaders/FlameLights.hlsl"
            #include "HacsHairStrands.hlsl"
            #include "../Showcase/Shaders/HacsWet.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _HairColor, _GreyColor;
            float _HairGrey, _HairSeed, _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _Age, _Cutoff, _Spec1, _Spec2, _Volume;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float4 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 hair : TEXCOORD0; float4 color : TEXCOORD1; float3 positionWS : TEXCOORD2; float3 normalWS : TEXCOORD3; float3 strandWS : TEXCOORD4; float fog : TEXCOORD5; float2 strandUv : TEXCOORD6; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                // (round 20, the Fable review's hair volume) a bare head's cap layers stand further off the skull, the outer ones most (_Volume x 2 cm: a short cut 1 cm, a long one 2.4), so
                // the hair is a mass over the head and not a skull-cap painted on it; the cards root inside it as before
                if (v.uv2.y < 1.5) v.positionOS.xyz += normalize(v.normalOS) * (0.02 * _Volume * v.uv2.x * v.uv2.x);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.strandWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.hair = float4(v.uv.xy, v.uv2);
                o.strandUv = v.uv.zw;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float cover = HairScalpCover(i.hair.xy, _Hairline, _Temple, _Sideburn, _HairNape, _Crown, _HairSeed);
                float alpha, along, strand, shade, blur;
                hhShowcase = 1.0;
                // (wet and water: the rain's soak on his head, a beard a little after the crown: hair lies flatter, clumps, darkens and shines, HairWet)
                hhWet = HacsWetTop(i.positionWS, i.hair.w > 6.5 ? 0.4 : 1.0);
                HairStrands(float4(i.hair.xy, i.strandUv), i.hair.zw, i.color, cover, _HairSeed, alpha, along, strand, shade, blur);
                float cut = HairCut(_Cutoff, blur);
                clip(alpha - cut);
                float3 albedo = HairAlbedo(_HairColor.rgb, _GreyColor.rgb, _HairGrey, strand, along, shade, i.hair.w, i.color.rgb, blur);
                if (i.hair.w < 4.5 || i.hair.w > 5.5) albedo = HairSoot(albedo, strand, blur);   // (not a band or a pin, kind 5: the vertex's own colour)
                albedo = HairWet(albedo);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 N = normalize(i.normalWS);
                // (round 20) each strand its own round normal across the mass (turned about the strand by its own number): a fibre catches the light
                // at its own angle, so a shell or a card reads as strands and depth and not one smooth sheet; none where a pixel holds several
                float3 across = cross(normalize(i.strandWS), N);
                // (a beard's averaged pixels keep half of it, turned by their clump: a moustache seen edge-on is tufts, not a plate)
                float beardShell = i.hair.w > 6.5 ? 1.0 : 0.0;
                // (hair 2: and bound hair's averaged pixels keep half, turned by its clump, as a beard's: the cap's one even shine broken into clumps)
                float bound = HairBound(float4(i.hair.xy, i.strandUv), i.hair.w);
                // (hair 4) a hanging card: its strands' lean, its highlight capped by the hair's darkness, its ring's depth
                float hang = HairHangCard(i.hair.w, i.color.a);
                if (dot(across, across) > 1e-4) N = normalize(N + normalize(across) * (strand - 0.5) * 1.1 * (1.0 - blur * lerp(1.0, 0.5, max(beardShell, bound))));
                // (and the near-black of the looks' hair is darker than any hair: black hair's albedo is a few percent, its sheen is what shows)
                if (i.hair.w < 4.5 || i.hair.w > 5.5) albedo = max(albedo, float3(0.016, 0.012, 0.010) * shade);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 ambient = SampleSH(N);
                float occlusion = (i.hair.w < 1.5 || i.hair.w > 6.5 ? lerp(lerp(0.55, 1.0, i.hair.z), 0.85, blur) : 1.0) * HairCardOcclusion(hang, i.color.a, strand, blur);
                float shift = HairShift(hang, strand, along, blur) + HairCapShift(float4(i.hair.xy, i.strandUv), i.hair.w, strand);
                float2 cardSpec = HairCardSpec(hang, albedo, shade, blur) * HairCapSpec(float4(i.hair.xy, i.strandUv), i.hair.w, albedo, shade);
                // (round 21) a dense beard's averaged sheen is broken and dimmer: the even band across it read as a glossy black plate
                float beardSheen = lerp(1.0, lerp(1.0, 0.35 + 0.5 * strand, blur), beardShell);
                // (hair 2) bound hair's averaged sheen broken by its clumps too (HairSheen)
                float specMask = HairSpecMask(i.hair.w, shade) * beardSheen * HairSheen(strand, blur, bound) * lerp(1.0, 0.4, HairSootShare(strand, blur));   // (sooty hair is dull)
                float3 T = normalize(i.strandWS);
                float3 c = HairShade(albedo, N, T, light.direction, V, light.color * light.shadowAttenuation, ambient, occlusion, shift, _Spec1 * cardSpec.x * HairWetShine(), _Spec2 * cardSpec.y * HairWetShine(), specMask);
                // (hair 5) the sky's sheen on the strands (HairSkySheen), the ambient's light where their reflection looks up
                float3 skyDir = HairSkyDir(N, T, V, shift);
                c += HairSkySheen(albedo, N, skyDir, SampleSH(skyDir), occlusion, HairSkyOwn(strand, blur), _Spec1 * cardSpec.x * HairWetShine(), _Spec2 * cardSpec.y * HairWetShine(), specMask);
            #if defined(_ADDITIONAL_LIGHTS)
                // (hair 2) the two first lights that reach him (fires, torches: URP sorts them by what they give him) lit as the moon is, without the ambient again
                uint fires = min(GetAdditionalLightsCount(), 2u);
                for (uint k = 0u; k < fires; k++)
                {
                    Light fire = GetAdditionalLight(k, i.positionWS, half4(1, 1, 1, 1));
                    c += HairShade(albedo, N, T, fire.direction, V, fire.color * (fire.distanceAttenuation * fire.shadowAttenuation), float3(0, 0, 0), occlusion, shift, _Spec1 * cardSpec.x * HairWetShine(), _Spec2 * cardSpec.y * HairWetShine(), specMask);
                }
            #endif
                c = MixFog(c, i.fog);
                return half4(c, saturate((alpha - cut) / (1.0 - cut) + lerp(0.3, 0.0, blur)));
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "../Showcase/Shaders/FlameLights.hlsl"
            #include "HacsHairStrands.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _HairColor, _GreyColor;
            float _HairGrey, _HairSeed, _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _Age, _Cutoff, _Spec1, _Spec2, _Volume;
            CBUFFER_END
            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 hair : TEXCOORD0; float4 color : TEXCOORD1; float2 strandUv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                if (v.uv2.y < 1.5) v.positionOS.xyz += normalize(v.normalOS) * (0.02 * _Volume * v.uv2.x * v.uv2.x);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(ws, nws, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.hair = float4(v.uv.xy, v.uv2);
                o.strandUv = v.uv.zw;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float cover = HairScalpCover(i.hair.xy, _Hairline, _Temple, _Sideburn, _HairNape, _Crown, _HairSeed);
                float alpha, along, strand, shade, blur;
                HairStrands(float4(i.hair.xy, i.strandUv), i.hair.zw, i.color, cover, _HairSeed, alpha, along, strand, shade, blur);
                clip(alpha - 0.5);
                return 0;
            }
            ENDHLSL
        }
        // (the hair in the camera's depth, as its shadow is: without it the depth of field and the screen's shade took a knot, and the edge of all hair, for what stands behind it)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "../Showcase/Shaders/FlameLights.hlsl"
            #include "HacsHairStrands.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _HairColor, _GreyColor;
            float _HairGrey, _HairSeed, _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _Age, _Cutoff, _Spec1, _Spec2, _Volume;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 hair : TEXCOORD0; float4 color : TEXCOORD1; float2 strandUv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                if (v.uv2.y < 1.5) v.positionOS.xyz += normalize(v.normalOS) * (0.02 * _Volume * v.uv2.x * v.uv2.x);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.hair = float4(v.uv.xy, v.uv2);
                o.strandUv = v.uv.zw;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float cover = HairScalpCover(i.hair.xy, _Hairline, _Temple, _Sideburn, _HairNape, _Crown, _HairSeed);
                float alpha, along, strand, shade, blur;
                HairStrands(float4(i.hair.xy, i.strandUv), i.hair.zw, i.color, cover, _HairSeed, alpha, along, strand, shade, blur);
                clip(alpha - 0.5);
                return i.positionCS.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "../Showcase/Shaders/FlameLights.hlsl"
            #include "HacsHairStrands.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _HairColor, _GreyColor;
            float _HairGrey, _HairSeed, _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _Age, _Cutoff, _Spec1, _Spec2, _Volume;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 hair : TEXCOORD0; float4 color : TEXCOORD1; float3 normalWS : TEXCOORD2; float2 strandUv : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                if (v.uv2.y < 1.5) v.positionOS.xyz += normalize(v.normalOS) * (0.02 * _Volume * v.uv2.x * v.uv2.x);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = nws;
                o.hair = float4(v.uv.xy, v.uv2);
                o.strandUv = v.uv.zw;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float cover = HairScalpCover(i.hair.xy, _Hairline, _Temple, _Sideburn, _HairNape, _Crown, _HairSeed);
                float alpha, along, strand, shade, blur;
                HairStrands(float4(i.hair.xy, i.strandUv), i.hair.zw, i.color, cover, _HairSeed, alpha, along, strand, shade, blur);
                clip(alpha - 0.5);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0);
            }
            ENDHLSL
        }
    }

    // ---- the built-in pipeline (the battle viewer), gamma space like the faces
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        AlphaToMask On
        CGPROGRAM
        #pragma surface surf HacsHair vertex:vert addshadow fullforwardshadows keepalpha finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "HacsEnvLit.cginc"
        #include "HacsHairStrands.hlsl"

        float4 _HairColor, _GreyColor;
        float _HairGrey, _HairSeed, _Hairline, _Temple, _Sideburn, _HairNape, _HairDensity, _Crown, _Age, _Cutoff, _Spec1, _Spec2;

        struct SurfaceOutputHair
        {
            fixed3 Albedo;
            float3 Normal;
            half3 Emission;
            fixed Alpha;
            half3 Strand;
            half Occlusion;
            half Shift;
            half SpecMask;
            half2 CardSpec;
            half SkyOwn;
        };

        struct Input
        {
            float4 hair;
            float4 color : COLOR;
            float3 strand;
            float3 worldPos;
            float2 strandUv;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.hair = float4(v.texcoord.xy, v.texcoord1.xy);
            o.strandUv = v.texcoord.zw;
            o.strand = UnityObjectToWorldDir(v.tangent.xyz);
        }

        void hacsFinal(Input IN, SurfaceOutputHair o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        half4 LightingHacsHair(SurfaceOutputHair s, half3 viewDir, UnityGI gi)
        {
            hhWet = saturate(uEnvWet.x);
            float3 c = HairShade(s.Albedo, s.Normal, normalize(s.Strand), gi.light.dir, viewDir, gi.light.color, gi.indirect.diffuse, s.Occlusion, s.Shift, _Spec1 * HairWetShine() * s.CardSpec.x, _Spec2 * HairWetShine() * s.CardSpec.y, s.SpecMask);
        #if defined(UNITY_PASS_FORWARDBASE)
            // (hair 5) the sky's sheen on the strands, once (the base pass): the place's probe in the official look, the ambient's harmonics else
            float3 skyDir = HairSkyDir(s.Normal, normalize(s.Strand), viewDir, s.Shift);
            float3 sky = uHacsLook > 0.5 ? HacsProbeIrradiance(skyDir) / UNITY_PI : ShadeSH9(float4(skyDir, 1.0));
            c += HairSkySheen(s.Albedo, s.Normal, skyDir, sky, s.Occlusion, s.SkyOwn, _Spec1 * HairWetShine() * s.CardSpec.x, _Spec2 * HairWetShine() * s.CardSpec.y, s.SpecMask);
        #endif
            return half4(c, s.Alpha);
        }

        void LightingHacsHair_GI(SurfaceOutputHair s, UnityGIInput data, inout UnityGI gi)
        {
            gi = UnityGI_Base(data, 1.0, s.Normal);
            // the official look: the place's light probe, as the faces and the skins take it
            if (uHacsLook > 0.5) gi.indirect.diffuse = HacsProbeIrradiance(s.Normal) / UNITY_PI;
        }

        void surf(Input IN, inout SurfaceOutputHair o)
        {
            hhWet = saturate(uEnvWet.x);
            float cover = HairScalpCover(IN.hair.xy, _Hairline, _Temple, _Sideburn, _HairNape, _Crown, _HairSeed);
            float alpha, along, strand, shade, blur;
            HairStrands(float4(IN.hair.xy, IN.strandUv), IN.hair.zw, IN.color, cover, _HairSeed, alpha, along, strand, shade, blur);
            float cut = HairCut(_Cutoff, blur);
            clip(alpha - cut);
            o.Albedo = HairWet(HairAlbedo(_HairColor.rgb, _GreyColor.rgb, _HairGrey, strand, along, shade, IN.hair.w, IN.color.rgb, blur));
            o.Strand = IN.strand;
            // (lane hair 2: far off the layers' own shade is averaged, so a shell reads the tone the painted scalp under it has)
            float hang = HairHangCard(IN.hair.w, IN.color.a);
            o.Occlusion = (IN.hair.w < 1.5 || IN.hair.w > 6.5 ? lerp(lerp(0.55, 1.0, IN.hair.z), 0.85, blur) : 1.0) * HairCardOcclusion(hang, IN.color.a, strand, blur);
            o.Shift = HairShift(hang, strand, along, blur);
            o.CardSpec = HairCardSpec(hang, o.Albedo, shade, blur);
            o.SkyOwn = HairSkyOwn(strand, blur);
            o.SpecMask = HairSpecMask(IN.hair.w, shade) * HairSheen(strand, blur, HairBound(float4(IN.hair.xy, IN.strandUv), IN.hair.w));
            o.Emission = 0;
            o.Alpha = saturate((alpha - cut) / (1.0 - cut) + lerp(0.3, 0.0, blur));
        }
        ENDCG
    }
    Fallback Off
}
