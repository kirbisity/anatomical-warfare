// Hacs/Showcase/Rocks: the showcase look's twin of Hacs/Rocks (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/Rocks"
{
    Properties
    {

    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragUrp
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define HACS_PASS_FORWARD
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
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

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(HacsDirUnity(i.face)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragDepth
            #define HACS_PASS_SHADOW
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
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

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(HacsDirUnity(i.face)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragDepthUrp
            #define HACS_PASS_DEPTH
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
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

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(HacsDirUnity(i.face)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragNormalsUrp
            #define HACS_PASS_NORMALS
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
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

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(HacsDirUnity(i.face)), 0.0); }
            ENDHLSL
        }
    }
    Fallback Off
}
