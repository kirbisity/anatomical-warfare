// The rings at the men's feet (src/siderings.js): a thin crisp line with a faint glow, in the side's colour. Drawn a hand nearer the eye along its own ray (the same place
// on the screen), so that it wins over grass and clods round his feet while a man or a bank before it still hides it. Under Resources so a player build keeps it.
//   uv0: the square, -1..1; colour: the side's, a: how strongly
Shader "Hacs/Hud/SideRings"
{
    Properties
    {
        _Gain ("Against the exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Offset -2, -2
        Pass
        {
            Name "Rings"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Gain;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float4 colour : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 spot : TEXCOORD0; float4 colour : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position.xyz), ray = world - _WorldSpaceCameraPos;
                float far = length(ray);
                o.position = TransformWorldToHClip(_WorldSpaceCameraPos + ray * max(0.05, far - 0.35) / max(far, 1e-3));
                o.spot = input.uv * 0.5;
                float3 c = input.colour.rgb;
                // (lifted to glow: siderings.js glowColour)
                o.colour.rgb = 1.7 * (c * c * (c * 0.305306011 + 0.682171111) + 0.012522878 * c);
                // (at the player's own feet, or past the lens, it is only in the way)
                o.colour.a = input.colour.a * smoothstep(1.2, 3.2, far);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.spot), d = abs(r - 0.34), aa = fwidth(r) * 1.2;
                float ring = 1.0 - smoothstep(0.012 - aa, 0.012 + aa, d), glow = exp(-d * d / 0.0016) * 0.22;
                // (far off the line is thinner than a pixel and spread over two: held up there)
                float alpha = max(ring * lerp(0.82, 1.0, saturate(aa * 40.0)), glow) * input.colour.a;
                clip(alpha - 0.003);
                return half4(input.colour.rgb * _Gain, alpha);
            }
            ENDHLSL
        }
    }
}
