// The land's aerial perspective (live3, ShowcaseAerial): every pixel of what stands in the open air seen through the place's haze as the page sees it (air.js
// envHazeWalk): the haze thick at the ground and thinning with height (its column along the sight line), blue taken first (the haze's and the clear air's
// extinction by colour), and what the haze takes replaced by the sky's own light at the horizon that way (envAirlightRising: brighter toward the sun), in the
// dome's units (the director's dome gain, the finish's sky tint), so the far land melts into the sky behind it, ridge behind ridge paler and bluer. Unity's fog
// knows one colour and no height: under it the far land stood as a flat wall darker than the sky over it. A low mist in the hollows (_HacsAerialMist) is
// laid in the same sight line. The sky (nothing drawn) is left as the dome drew it, its own haze already in it. Drawn by ShowcaseAerial before the volumetric
// march and the post effects (the scene's light, before the grade and the tone curve).
//   _HacsAerial:     x the haze's extinction times this (the finish's share of the page's), y the clear air's (Rayleigh) times this, z the air's light times this,
//                    w the share of the sun on the air (1 all lit; the shade of the deck takes the rest)
//   _HacsAerialTint: rgb the air's light scaled (the finish's sky tint and haze colour), w the sky's own horizon washed toward the air's light (0 none)
//   _HacsAerialMist: x a ground mist's extinction (1/m) at its floor, y its height scale (m), z its floor (m, world y), w how fast the sky's wash falls off upward (12 when 0)
Shader "Hacs/Showcase/Aerial"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Aerial"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"

            float4 _HacsAerial;
            float4 _HacsAerialTint;
            float4 _HacsAerialMist;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                bool sky = raw <= 1e-6;
            #else
                bool sky = raw >= 1.0 - 1e-6;
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                HacsUrpAirBegin();
                float3 eye = GetCameraPositionWS();
                float3 seen = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 ray = seen - eye;
                float distance_ = length(ray);
                float3 dirU = ray / max(distance_, 1e-4);
                float3 dir = HacsDirJs(dirU);
                float share = uEnvShade.w >= 0.0 ? uEnvShade.w : _HacsAerial.w;
                if (sky)
                {
                    // (the dome's own horizon washed a little more toward the air's light: the land's haze and the sky's meet without a seam)
                    if (_HacsAerialTint.w <= 0.0) return scene;
                    float3 lightS = envAirlightIn(float3(dir.x, max(dir.y, 0.0), dir.z), share) * _HacsAerialTint.rgb * _HacsAerial.z;
                    float wash = _HacsAerialTint.w * exp(-max(dir.y, 0.0) * (_HacsAerialMist.w > 0.0 ? _HacsAerialMist.w : 12.0));
                    return half4(lerp(scene.rgb, lightS, saturate(wash)), scene.a);
                }
                float fromY = max(eye.y, 0.0), toY = max(seen.y, 0.0);
                float3 depth = (uEnvRayleigh.rgb * _HacsAerial.y + uEnvHaze.rgb * (envHazeColumn(fromY, toY) * _HacsAerial.x)) * distance_;
                if (_HacsAerialMist.x > 0.0)
                {
                    // (the hollows' mist: its own column over its floor, the same for every colour)
                    float h = max(0.1, _HacsAerialMist.y);
                    float a = max(eye.y - _HacsAerialMist.z, 0.0) / h, b = max(seen.y - _HacsAerialMist.z, 0.0) / h, d = b - a;
                    float column = abs(d) < 1e-3 ? exp(-a) : (exp(-a) - exp(-b)) / d;
                    depth += _HacsAerialMist.x * column * distance_;
                }
                float3 through = exp(-depth);
                float3 light = envAirlightRising(dir, share, envAirRise(distance_, depth)) * _HacsAerialTint.rgb * _HacsAerial.z;
                return half4(max(0.0, scene.rgb * through + light * (1.0 - through)), scene.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
