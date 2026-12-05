// The rocks of the official look (src/env/trees.js ENV_ROCK_VERTEX / ENV_ROCK_FRAGMENT): one mesh of flat faces, its positions and normals in the JS's axes
// (world already), TEXCOORD0 = aRock (colour; sun share), TEXCOORD1.x = aUp. A second pass writes depth for the frame's depth texture. Built-in render pipeline.
Shader "Hacs/Rocks"
{
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        CGINCLUDE
        #include "HacsPlantsEnv.cginc"

        struct appdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 aRock : TEXCOORD0;
            float2 aUp : TEXCOORD1;
        };
        struct v2f
        {
            float4 pos : SV_POSITION;
            float3 light : TEXCOORD0;
            float3 air : TEXCOORD1;
            float3 world : TEXCOORD2;
            float3 face : TEXCOORD3;
            float3 tone : TEXCOORD4;
        };

        v2f vert(appdata v)
        {
            v2f o;
            float3 world = v.vertex.xyz;
            float3 face = normalize(v.normal);
            float foot = lerp(PL_ROCK_FOOT, 1.0, smoothstep(0.0, 0.5, v.aUp.x));
            float3 light = uEnvSunColour * max(dot(face, uEnvSunDir), 0.0) * v.aRock.w * envSunShare(world) * envSunward(world).x
                + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * face.y) * foot;
            float3 through_;
            envHazeSplit(world, through_, o.air);
            o.light = light * through_;
            o.world = world;
            o.face = face;
            o.tone = v.aRock.rgb;
            o.pos = HacsPlantsClip(world);
            return o;
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target
            {
                // The stone's grain, read on the level and on the upright as the face lies; lichen in blotches; moss on what faces up.
                float grit = lerp(tex2D(uEnvNoise, float2(i.world.x + i.world.z, i.world.y) * 0.83).a, tex2D(uEnvNoise, i.world.xz * 0.83).a, abs(i.face.y));
                float blotch = tex2D(uEnvNoise, i.world.xz * 0.19 + i.world.y * 0.11).b;
                float damp = tex2D(uEnvNoise, i.world.xz * 0.31 + 0.4).b;
                float3 colour = i.tone * (0.74 + 0.52 * grit);
                colour = lerp(colour, PL_ROCK_LICHEN, smoothstep(0.52, 0.66, blotch) * 0.55);
                colour = lerp(colour, PL_ROCK_MOSS * (0.8 + 0.4 * grit), smoothstep(0.35, 0.85, i.face.y) * smoothstep(0.42, 0.6, damp) * 0.8);
                colour *= 1.0 - 0.35 * uEnvWet.x;
                colour = lerp(colour, float3(0.9, 0.92, 0.96), uEnvWet.y * smoothstep(0.25, 0.75, i.face.y));
                return float4(colour * i.light + i.air, 1.0);
            }
            ENDCG
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment fragDepth
            float4 fragDepth(v2f i) : SV_Target { return 0; }
            ENDCG
        }
    }
}
