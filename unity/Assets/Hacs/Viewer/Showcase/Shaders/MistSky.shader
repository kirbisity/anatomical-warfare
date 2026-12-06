// The showcase's sky in mist (slice F3): the white-grey sky of a morning in mist, as the video's and the page's (Skybox/Procedural's atmosphere left a deep blue
// above the crowns). Pale at the zenith, paler at the horizon, burning white toward the sun (a wide glow and a soft disc, both HDR: the bloom and the steel's
// mirror take them), with slow, soft cloud in it so it is not one flat card. Hand-written (not one of the parity shaders' twins). The director sets the globals
// from the look (ShowcaseLook.Sky*), so the reflection probe's capture of it and the camera's agree.
//   _HacsSkyZenith, _HacsSkyHorizon: rgb the sky's light overhead and at the horizon; the zenith's a the sky's light opposite the sun as a share of that (mist
//                   scatters the low sun on ahead: the sky behind a man looking into the sun is the darker)
//   _HacsSkyGlow:   rgb the sun's light scattered by the mist toward the eye, a how tight the glow is (the exponent of the cosine to the sun)
//   _HacsSkySunDir: xyz the way to the sun (world), w the cloud's share (0: none)
Shader "Hacs/Showcase/MistSky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _HacsSkyZenith;
            float4 _HacsSkyHorizon;
            float4 _HacsSkyGlow;
            float4 _HacsSkySunDir;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes a)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.dir = a.positionOS.xyz;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }
            float Cloud(float2 p)
            {
                float n = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { n += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return n;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                float3 colour = lerp(_HacsSkyHorizon.rgb, _HacsSkyZenith.rgb, pow(up, 0.6));
                float facing = dot(dir, normalize(_HacsSkySunDir.xyz)) * 0.5 + 0.5;
                colour *= lerp(_HacsSkyZenith.a, 1.0, facing * facing);
                // soft high cloud seen through the mist: the sky's light a little uneven, more so overhead (the horizon is the mist's own white)
                float cloud = Cloud(dir.xz / max(dir.y + 0.35, 0.08) * 1.3);
                colour *= 1.0 + _HacsSkySunDir.w * (cloud - 0.5) * 2.0 * smoothstep(0.02, 0.5, up);
                // the mist's light toward the sun: a wide glow, a tighter one, and the sun's own soft disc
                float mu = saturate(dot(dir, normalize(_HacsSkySunDir.xyz)));
                float glow = pow(mu, _HacsSkyGlow.a) + 0.22 * pow(mu, max(1.0, _HacsSkyGlow.a * 0.12)) + 6.0 * smoothstep(0.9990, 0.9998, mu);
                colour += _HacsSkyGlow.rgb * glow;
                // under the horizon: the mist's own grey (seen only in the steel's mirror and far gaps)
                colour = lerp(colour, _HacsSkyHorizon.rgb * 0.8, saturate(-dir.y * 6.0));
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
