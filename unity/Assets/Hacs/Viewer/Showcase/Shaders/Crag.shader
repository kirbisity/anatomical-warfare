// A sea rock drawn as one weathered mass (Places/ScotsCrag.cs: Dunnottar's conglomerate, baked by Tools~/story/make_dunnottar_crag.py), lit by URP's own light as the
// kit's walls are (Forest.shader). It has no seams and no papers: the scan is laid from three sides at two sizes, and what the rock is at a point is read from where the
// point is: turf where it lies back and hangs over the brink, bare stone where it is steep, lichen above, black with wet and weed at the tide. Vertex colour: r how open the
// place is to the sky (a cleft is dark), g how near under the brink, b 0 on the mass; a box of the same rock (stairs, a cave's walls: the kit's mesh, b its shade) is bare stone.
Shader "Hacs/Showcase/Crag"
{
    Properties
    {
        _BaseMap ("Rock colour", 2D) = "white" {}
        _NormalMap ("Rock normal", 2D) = "bump" {}
        _ArmMap ("Rock occlusion, roughness, metal", 2D) = "white" {}
        _TurfMap ("Turf colour", 2D) = "white" {}
        _TurfNormal ("Turf normal", 2D) = "bump" {}
        _Rock ("Rock", Color) = (0.62, 0.54, 0.5, 1)
        _RockRed ("Its redder beds", Color) = (0.66, 0.45, 0.36, 1)
        _Turf ("Turf", Color) = (0.46, 0.44, 0.27, 1)
        _TurfDead ("Turf, last year's", Color) = (0.6, 0.5, 0.33, 1)
        _Tide ("x the high water (m), y how high the splash goes over it, z the low water, w how dark wet rock is", Vector) = (3.5, 5, 0, 0.42)
        _Scale ("x the scan's size (m), y its second size, z the turf's, w the normal's strength", Vector) = (4.2, 15, 2.6, 1.5)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);
        TEXTURE2D(_ArmMap);
        TEXTURE2D(_TurfMap);
        TEXTURE2D(_TurfNormal);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Rock, _RockRed, _Turf, _TurfDead;
        float4 _Tide, _Scale;
        CBUFFER_END
        float _HacsRain;
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "FlameLights.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // a map laid from the three sides, weighed by the way the rock faces
            half4 Three(TEXTURE2D_PARAM(map, s), float3 p, half3 w)
            {
                return SAMPLE_TEXTURE2D(map, s, p.zy) * w.x + SAMPLE_TEXTURE2D(map, s, p.xz) * w.y + SAMPLE_TEXTURE2D(map, s, p.xy) * w.z;
            }
            // (each side's bumps laid over the surface's own normal in that side's plane)
            half3 ThreeNormal(TEXTURE2D_PARAM(map, s), float3 p, half3 w, half3 n, half strength)
            {
                half3 x = UnpackNormalScale(SAMPLE_TEXTURE2D(map, s, p.zy), strength);
                half3 y = UnpackNormalScale(SAMPLE_TEXTURE2D(map, s, p.xz), strength);
                half3 z = UnpackNormalScale(SAMPLE_TEXTURE2D(map, s, p.xy), strength);
                return normalize(half3(0, x.y, x.x) * w.x + half3(y.x, 0, y.y) * w.y + half3(z.x, z.y, 0) * w.z + n);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                half3 w = pow(abs(n), 5.0);
                w /= w.x + w.y + w.z;
                float broad = Noise(p * float3(0.11, 0.07, 0.11) + 3.1), patch = Noise(p * 0.37 + 11.0), small = Noise(p * 1.9 + 5.0);
                float eye = distance(p, _WorldSpaceCameraPos);

                // ---- the stone: the scan near by, its second laying, turned and three times as large, taking over with the distance, so that no tile is counted from the beach
                float3 near = p / _Scale.x, wide = float3(p.x * 0.8 + p.z * 0.6, p.y, p.z * 0.8 - p.x * 0.6) / _Scale.y + 0.37;
                half far = saturate((eye - 12.0) / 60.0) * 0.6 + 0.3;
                half3 scan = lerp(Three(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), near, w).rgb, Three(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), wide, w).rgb, far);
                half3 arm = Three(TEXTURE2D_ARGS(_ArmMap, sampler_BaseMap), near, w).rgb;
                half tone = dot(scan, half3(0.3, 0.55, 0.15));
                // (one rock: the scan's own colour halved toward its light and dark, so that the beds and not the scan say what is red)
                half3 stone = lerp(tone.xxx, scan, 0.45) * lerp(_Rock.rgb, _RockRed.rgb, smoothstep(0.35, 0.75, broad + 0.25 * (patch - 0.5)));
                stone *= 0.72 + 0.56 * patch;
                // (grey-green lichen high up, out of the salt; black runs where water comes down)
                float high = saturate((p.y - _Tide.x - _Tide.y) / 14.0);
                stone = lerp(stone, half3(0.20, 0.21, 0.17) * (0.5 + tone * 2.0), high * smoothstep(0.55, 0.8, small * 0.5 + patch * 0.6) * 0.55);
                float run = Noise(float3(p.x * 0.9 + p.z * 0.9, p.y * 0.06, p.z * 0.9 - p.x * 0.9) + 21.0);
                stone *= 1.0 - 0.5 * smoothstep(0.58, 0.82, run) * saturate(1.0 - n.y * 1.5);

                half3 bump = ThreeNormal(TEXTURE2D_ARGS(_NormalMap, sampler_BaseMap), near, w, n, _Scale.w * (1.0 - 0.5 * far));
                bump = ThreeNormal(TEXTURE2D_ARGS(_NormalMap, sampler_BaseMap), wide, w, bump, _Scale.w * 1.3);

                // ---- turf: where the rock lies back, in the hollows of the slopes, and over the brink's lip; its edge ragged by the blade, not by the mesh
                float3 blade = p / _Scale.z;
                half4 sod = SAMPLE_TEXTURE2D(_TurfMap, sampler_BaseMap, blade.xz) * w.y + SAMPLE_TEXTURE2D(_TurfMap, sampler_BaseMap, blade.zy * float2(1, 0.45)) * w.x + SAMPLE_TEXTURE2D(_TurfMap, sampler_BaseMap, blade.xy * float2(1, 0.45)) * w.z;
                half sodTone = dot(sod.rgb, half3(0.3, 0.55, 0.15));
                float lies = n.y * 1.25 + bump.y * 0.25 + (patch - 0.5) * 0.5 + (broad - 0.5) * 0.5 + (small - 0.5) * 0.3 + (sodTone - 0.25) * 0.5;
                // (it hangs over the lip: how far down by the place)
                half mass = step(i.color.b, 0.02);
                lies += saturate(i.color.g * 1.5 - 0.5 - 0.8 * patch) * 0.55;
                half turf = mass * smoothstep(0.66, 0.86, lies) * saturate((p.y - _Tide.x - 2.0 - 3.0 * patch) / 2.5);
                half3 grass = sod.rgb * lerp(_Turf.rgb, _TurfDead.rgb, smoothstep(0.3, 0.75, patch * 0.6 + small * 0.5)) * (0.65 + 0.7 * small);
                half3 albedo = lerp(stone, grass, turf);
                half3 normalWS = normalize(lerp(bump, normalize(n + half3(0, 0.35, 0) + (half3(sodTone, 0, sod.g) - 0.25) * 0.8), turf));

                // ---- the sea's work: wet black rock to the tide's line and the splash over it, a band of weed at the ebb, pale barnacles between
                float line0 = _Tide.x + (patch - 0.5) * 1.2 + (small - 0.5) * 0.5;
                half wet = 1.0 - smoothstep(line0 - 0.3, line0 + _Tide.y * (0.35 + 0.65 * broad), p.y);
                half weed = (1.0 - smoothstep(_Tide.z + 0.9, _Tide.z + 1.9, p.y + (small - 0.5))) * smoothstep(0.35, 0.6, small + n.y * 0.25);
                half barnacle = smoothstep(0.6, 0.85, Noise(p * 6.5)) * smoothstep(_Tide.z + 1.2, _Tide.z + 2.0, p.y) * (1.0 - smoothstep(line0 - 0.8, line0, p.y));
                albedo = lerp(albedo, albedo * half3(0.95, 1.0, 1.06) * _Tide.w, wet);
                albedo = lerp(albedo, half3(0.030, 0.034, 0.014) * (0.6 + tone * 2.0), weed * 0.85);
                albedo = lerp(albedo, half3(0.17, 0.165, 0.15), barnacle * 0.35);
                // (rain: every face that looks up at it)
                half rain = saturate(_HacsRain) * saturate(0.45 + n.y);
                albedo *= 1.0 - 0.32 * rain * (1.0 - wet) * (1.0 - 0.5 * turf);

                half open = lerp(0.55 + 0.45 * i.color.r, i.color.r, mass);
                albedo *= 0.35 + 0.65 * open;

                InputData d = (InputData)0;
                d.positionWS = p;
                d.positionCS = i.positionCS;
                d.normalWS = normalWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                d.shadowCoord = TransformWorldToShadowCoord(p);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                // (a film of water shines where it lies, in the scan's own hollows less)
                s.smoothness = lerp(1.0 - saturate(arm.g), 0.72, max(wet * 0.8, rain * 0.5) * (1.0 - turf) * (0.5 + 0.5 * small));
                s.occlusion = lerp(1.0, arm.r, 0.7) * (0.3 + 0.7 * open);
                s.alpha = 1;
                half4 colour = UniversalFragmentPBR(d, s);
                colour.rgb = MixFog(colour.rgb, i.fog);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 Vert(Attributes i) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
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
                return positionCS;
            }
            half4 Frag() : SV_Target { return 0; }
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
            float4 Vert(Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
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
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
