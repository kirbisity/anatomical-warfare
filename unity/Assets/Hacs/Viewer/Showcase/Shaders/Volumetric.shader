// The showcase's volumetric light (slice F2): the air between the camera and what it sees, ray-marched per pixel and lit by the sun through its own
// cascaded shadow map, so the crowns, the trunks and the men cut shafts in the mist, in three dimensions (the page fakes them: a 2D cover map and
// screen-space shafts). Hand-written (not one of the parity shaders' twins). Drawn by ShowcaseVolumetric before the post effects: the scene's colour in,
// the scene seen through the lit air out.
//   _HacsVolAir:   x the air's extinction at the ground (1/m), y its scale height (m: thinner as it rises), z the ground's height it is measured from (m),
//                  w the Henyey-Greenstein anisotropy (forward: the mist burns white toward the sun)
//   _HacsVolLight: rgb the sun's light the air scatters (the light's colour times its strength), w the share of the scene's own extinction applied
//                  (the showcase's fog and the air's haze already dim what is far: 1 would dim it twice)
//   _HacsVolSky:   rgb the sky's light the air scatters (all directions, unshadowed), w the march's steps
//   _HacsVolMarch: x the farthest the march goes (m), y the frame's jitter seed, z the sky's own share (a pixel with nothing on it: how much air it is
//                  seen through, as a share of the march), w the share of the sun the scene's own haze already lights its air with (the twins' envHaze:
//                  the page's airlight): the march adds the difference, lit air brighter than that and shadowed air darker, so the shafts are cut out of
//                  the haze's light and not laid over it a second time
Shader "Hacs/Showcase/Volumetric"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HacsVolAir;
            float4 _HacsVolLight;
            float4 _HacsVolSky;
            float4 _HacsVolMarch;
            // x the share of the sun scattered evenly to all sides, y the mist's unevenness, z its scale (1/m), w the clock (s)
            float4 _HacsVolWisp;
            // (F5) 1 while the sun wears the canopy's gaps as its cookie (ShowcaseGobo): the march reads the same picture through the same matrix
            float _HacsGobo;

            float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // the share of the sun's light scattered toward the eye at the angle between the view ray and the sun (Henyey-Greenstein, normalised to 1 over the sphere x 4 pi)
            float Phase(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / pow(max(1e-4, 1.0 + g2 - 2.0 * g * cosTheta), 1.5);
            }

            // the sun at a point of the air: 1 lit, 0 in a shadow (the main light's cascades; beyond the shadows' reach, lit)
            float SunAt(float3 positionWS)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 coord = TransformWorldToShadowCoord(positionWS);
                float lit = MainLightRealtimeShadow(coord);
                if (_HacsGobo > 0.5)
                {
                    float2 uv = mul(_MainLightWorldToLight, float4(positionWS, 1.0)).xy * 0.5 + 0.5;
                    lit *= SAMPLE_TEXTURE2D_LOD(_MainLightCookieTexture, sampler_MainLightCookieTexture, uv, 1.0).a;
                }
                return lit;
            #else
                return 1.0;
            #endif
            }

            // the air of one pixel: rgb the light it scatters to the eye, a what it lets through of the scene behind
            float4 March(float2 uv, float2 pixel)
            {
                float depth = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
            #endif
                float3 eye = GetCameraPositionWS();
                float3 seen = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = seen - eye;
                float distance = length(ray);
                float3 dir = ray / max(distance, 1e-4);
            #if UNITY_REVERSED_Z
                bool sky = depth <= 1e-6;
            #else
                bool sky = depth >= 1.0 - 1e-6;
            #endif
                float reach = _HacsVolMarch.x;
                float length0 = sky ? reach * _HacsVolMarch.z : min(distance, reach);
                int steps = max(4, (int)_HacsVolSky.w);
                float step = length0 / steps;
                float jitter = InterleavedGradientNoise(pixel, (uint)_HacsVolMarch.y);

                Light sun = GetMainLight();
                float phase = lerp(Phase(dot(dir, sun.direction), _HacsVolAir.w), 1.0, _HacsVolWisp.x);
                float3 drift = float3(0.8, 0.05, 0.6) * (_HacsVolWisp.w * 0.35);
                float sigma0 = _HacsVolAir.x, height = max(0.1, _HacsVolAir.y), ground = _HacsVolAir.z;
                float3 sunLight = _HacsVolLight.rgb * phase, skyLight = _HacsVolSky.rgb;
                float transmittance = 1.0;
                float3 inscatter = 0;
                [loop]
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + jitter) * step;
                    float3 p = eye + dir * t;
                    float sigma = sigma0 * exp(-max(0.0, p.y - ground) / height);
                    if (_HacsVolWisp.y > 0.0)
                    {
                        float3 q = p * _HacsVolWisp.z + drift * _HacsVolWisp.z;
                        float wisp = Noise3(q) * 0.65 + Noise3(q * 2.7 + 5.3) * 0.35;
                        sigma *= max(0.0, 1.0 + _HacsVolWisp.y * (wisp * 2.0 - 1.0));
                    }
                    float lit = SunAt(p);
                    float through = exp(-sigma * step);
                    // (the light scattered in this step, energy kept: what the step takes out of the beam, (1 - through), is what it scatters)
                    float3 light = sunLight * (lit - _HacsVolMarch.w) + skyLight;
                    inscatter += transmittance * light * (1.0 - through);
                    transmittance *= through;
                }
                return float4(inscatter, lerp(1.0, transmittance, _HacsVolLight.w));
            }
            // (slice V1, 60 fps) the march at half the picture's size, laid over the whole picture by its depth: _HacsVolHalf the march, _HacsVolHalfSize its size in pixels
            TEXTURE2D(_HacsVolHalf);
            float4 _HacsVolHalfSize;

            float4 Wide(float2 uv)
            {
                float2 at = uv * _HacsVolHalfSize.xy - 0.5;
                float2 corner = floor(at), f = at - corner;
                float here = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float4 sum = 0;
                float weights = 0;
                for (int i = 0; i < 4; i++)
                {
                    float2 o = float2(i & 1, i >> 1);
                    float2 c = (corner + o + 0.5) * _HacsVolHalfSize.zw;
                    float there = LinearEyeDepth(SampleSceneDepth(c), _ZBufferParams);
                    float2 b = lerp(1.0 - f, f, o);
                    // (a neighbour at another depth, a trunk's edge against the far mist, counts little: the shafts keep the picture's edges)
                    float w = (b.x * b.y + 1e-3) / (0.02 + abs(here - there) / max(here, 0.1));
                    sum += SAMPLE_TEXTURE2D_LOD(_HacsVolHalf, sampler_PointClamp, c, 0) * w;
                    weights += w;
                }
                return sum / weights;
            }
        ENDHLSL

        // 0: the whole picture marched (every pixel its own march)
        Pass
        {
            Name "VolumetricLight"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                float4 air = March(input.texcoord, input.positionCS.xy);
                return half4(max(0.0, scene.rgb * air.a + air.rgb), scene.a);
            }
            ENDHLSL
        }

        // 1: the march alone, into a target of half the size
        Pass
        {
            Name "VolumetricMarch"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return March(input.texcoord, input.positionCS.xy);
            }
            ENDHLSL
        }

        // 2: the half-size march over the scene
        Pass
        {
            Name "VolumetricOver"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                float4 air = Wide(input.texcoord);
                return half4(max(0.0, scene.rgb * air.a + air.rgb), scene.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
