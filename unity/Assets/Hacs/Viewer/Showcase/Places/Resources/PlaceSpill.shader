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
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float2 near : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float3 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.uv = float3(input.uv, input.near.x);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // (soft at its sides, as a lamp's light through paper spreads; falling off fast outward, gone before the quad's far edge)
                float across = smoothstep(0.0, 0.4, input.uv.x) * smoothstep(1.0, 0.6, input.uv.x);
                float out_ = input.uv.y;
                float fall = input.uv.z * exp(-out_ * 3.2) * (1.0 - out_) * (1.0 - out_);
                // (live11: its tail yellower: the amber's red outlasting its green over the blue snow drew a magenta rim where the pool met the shade, so the
                // colour's green and blue are raised toward its red as the light falls off)
                float share = saturate(fall / max(input.uv.z, 1e-3));
                float3 c = _SpillColour.rgb;
                c.g = lerp(c.r * 0.82, c.g, share);
                c.b = lerp(c.r * 0.5, c.b, share);
                float3 light = c * across * fall;
                // (thinned by the night's haze as the scene is: the fog's share of it lost)
                light *= ComputeFogIntensity(input.fog);
                return half4(light, 0.0);
            }
            ENDHLSL
        }
    }
}
