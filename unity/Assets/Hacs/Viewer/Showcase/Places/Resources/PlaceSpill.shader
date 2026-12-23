// (live10) The lit screens' light thrown on the ground in front of them (PlaceDressing.Spill): quads laid over the verandah and the snow, their light added to the
// scene's (HDR, before the grade), brightest at the screen and across its middle, falling off outward. The phone's budget allows four real-time lamps; a night's
// row of lit screens needs a pool in front of each. Hand-written; under Resources so a player build keeps it.
//   _SpillColour: rgb the light (the screens' emission times the finish's gain)
//   uv0: x across the screen (0..1), y out from it (0 at the screen, 1 at the quad's far edge); uv1.x the quad's light at its near edge (a share)
Shader "Hacs/Places/Spill"
{
    Properties
    {
        _SpillColour ("Light", Color) = (1, 0.5, 0.15, 1)
        _Glint ("Glints", Float) = 0
        _Fall ("Fall outward", Float) = 3.2
        _TailGreen ("Tail green", Float) = 0.82
        _TailBlue ("Tail blue", Float) = 0.5
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off ZTest LEqual Cull Off Blend One One

        Pass
        {
            Name "Spill"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _SpillColour;
            float _Glint;
            float _Fall;
            float _TailGreen;
            float _TailBlue;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float2 near : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float3 uv : TEXCOORD0; float fog : TEXCOORD1; float3 world : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.uv = float3(input.uv, input.near.x);
                o.fog = ComputeFogFactor(o.position.z);
                o.world = world;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // (soft at its sides, as a lamp's light through paper spreads; falling off fast outward, gone before the quad's far edge)
                float across = smoothstep(0.0, 0.4, input.uv.x) * smoothstep(1.0, 0.6, input.uv.x);
                float out_ = input.uv.y;
                float fall = input.uv.z * exp(-out_ * _Fall) * (1.0 - out_) * (1.0 - out_);
                // (live11: its tail yellower: the amber's red outlasting its green over the blue snow drew a magenta rim where the pool met the shade, so the
                // colour's green and blue are raised toward its red as the light falls off)
                float share = saturate(fall / max(input.uv.z, 1e-3));
                float3 c = _SpillColour.rgb;
                c.g = lerp(c.r * _TailGreen, c.g, share);
                c.b = lerp(c.r * _TailBlue, c.b, share);
                float3 light = c * across * fall;
                // (live12: the snow's crystals glinting in a lamp's light, as fresh snow does near a lantern: a few cells in a hundred, a couple of centimetres
                // each, catch the light toward the eye, which ones by where the eye stands, so they twinkle as it moves; gone with the distance, where a cell is
                // under a pixel and would only shimmer)
                if (_Glint > 0.0)
                {
                    float2 cell = floor(input.world.xz * 36.0);
                    float h = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                    float3 eye = normalize(_WorldSpaceCameraPos - input.world);
                    float catchIt = frac(h * 91.7 + dot(eye, float3(3.1, 5.7, 2.3)) * 3.0);
                    float near = saturate(1.0 - distance(_WorldSpaceCameraPos, input.world) / 40.0);
                    light += c * fall * across * _Glint * step(0.975, h) * smoothstep(0.7, 0.95, catchIt) * near;
                }
                // (thinned by the night's haze as the scene is: the fog's share of it lost)
                light *= ComputeFogIntensity(input.fog);
                return half4(light, 0.0);
            }
            ENDHLSL
        }
    }
}
