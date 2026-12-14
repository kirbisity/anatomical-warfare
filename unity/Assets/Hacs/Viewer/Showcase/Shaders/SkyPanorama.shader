// Hacs/Showcase/SkyPanorama: a Poly Haven HDRI as the sky, Unity's Skybox/Panoramic (latitude-longitude, no mips' seam) with its radiance held under
// half precision's top. Written by hand (lane 6), not by Tools~/showcase-shaders.mjs.
// Why: the HDRIs' sun reaches past half's 65504 (kloofendal_43d_clear_puresky: 117248 at its disc, 31 texels over). On the iPhone a shader's half is
// real half, so Skybox/Panoramic gave infinity there; the fight's reflection probe (B10G11R11) took it, its convolution spread it over the whole cube,
// and every surface that mirrors the probe (the gladiators' URP Lit kit) drew white. Held at HACS_SKY_MOST the sun still saturates every picture
// (the tonemapper, the bloom's own clamp of 65472), so the PC draws as before.
Shader "Hacs/Showcase/SkyPanorama"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        _Rotation ("Rotation", Range(0, 360)) = 0
        [NoScaleOffset] _MainTex ("Spherical (HDR)", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            // (UnityCG's unity_ColorSpaceDouble in linear space: Skybox/Panoramic's tint of 0.5 is 1)
            #define HACS_COLOR_SPACE_DOUBLE 4.59479380
            // under half's 65504 and B10G11R11's 65024
            #define HACS_SKY_MOST 60000.0
            // the iPhone tier's (_HacsPhone, HacsPhoneShading): 60000 still blew the probe out there (its prefilter sums texels in half), so the phone holds the
            // sun at 512, far over anything the tonemapper shows (the sky's own light is 1 to 20; the disc stays white)
            #define HACS_SKY_MOST_PHONE 512.0
            float _HacsPhone;

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_HDR;
            float4 _Tint;
            float _Exposure, _Rotation;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 way : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes a)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // (as Skybox/Panoramic: the sphere turned about y, the picture read along the unturned way)
                float turn = _Rotation * PI / 180.0, s = sin(turn), c = cos(turn);
                float3 p = a.positionOS.xyz;
                float3 turned = float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z);
                o.positionCS = TransformObjectToHClip(turned);
                o.way = p;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 way = normalize(i.way);
                float latitude = acos(clamp(way.y, -1.0, 1.0));
                float longitude = atan2(way.z, way.x);
                float2 uv = float2(0.5, 1.0) - float2(longitude, latitude) * float2(0.5 / PI, 1.0 / PI);
                // (the mip chosen from the gradients with u's jump at the seam taken out, else the mips' choice draws a line down it)
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x); dy.x -= round(dy.x);
                float4 texel = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy);
                float3 sky = DecodeHDREnvironment(texel, _MainTex_HDR) * _Tint.rgb * HACS_COLOR_SPACE_DOUBLE * _Exposure;
                return half4(min(sky, _HacsPhone > 0.5 ? HACS_SKY_MOST_PHONE : HACS_SKY_MOST), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
