// Hacs/Showcase/Trunks: the showcase look's twin of Hacs/Trunks (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/Trunks"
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
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bFrom;
            StructuredBuffer<float4> bTo;
            StructuredBuffer<float4> bBark;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 colour : TEXCOORD0;
                float3 air : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 aTree = bTree[v.id];
                float4 aFrom = bFrom[v.id];
                float4 aTo = bTo[v.id];
                float4 aBark = bBark[v.id];
                float3 position = v.vertex.xyz;
                float t = position.y;
                // A limb goes out before it goes up; the trunk (which starts in the ground) flares at its foot.
                float3 along = float3(lerp(aFrom.xz, aTo.xz, pow(t, 0.7)), lerp(aFrom.y, aTo.y, t)).xzy;
                float radius = lerp(aFrom.w, aTo.w, t) + aFrom.w * 0.5 * pow(1.0 - t, 6.0) * step(aFrom.y, 0.0);
                float3 world = aTree.xyz + along + float3(position.x * radius, 0.0, position.z * radius) + envSway(aTree.xyz, aTree.w, along.y);
                float3 normal = normalize(float3(position.x, 0.0, position.z));
                // Under its own crown: little sun, the sky's light cut by the leaves above.
                float shade = lerp(0.9, 0.4, clamp(along.y / aTree.w * 1.6, 0.0, 1.0));
                // (The crowns sunward of it shade a trunk; its own band on the map is not asked, which it would always stand in.)
                float3 light = uEnvSunColour * max(dot(normal, uEnvSunDir), 0.0) * aBark.w * envSunShare(world) * envSunward(world).x * shade + lerp(uEnvBounce, uEnvSkyLight, 0.5) * shade;
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = aBark.rgb * (1.0 - 0.3 * uEnvWet.x) * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target { return float4(i.colour + i.air, 1.0); }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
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
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bFrom;
            StructuredBuffer<float4> bTo;
            StructuredBuffer<float4> bBark;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 colour : TEXCOORD0;
                float3 air : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 aTree = bTree[v.id];
                float4 aFrom = bFrom[v.id];
                float4 aTo = bTo[v.id];
                float4 aBark = bBark[v.id];
                float3 position = v.vertex.xyz;
                float t = position.y;
                // A limb goes out before it goes up; the trunk (which starts in the ground) flares at its foot.
                float3 along = float3(lerp(aFrom.xz, aTo.xz, pow(t, 0.7)), lerp(aFrom.y, aTo.y, t)).xzy;
                float radius = lerp(aFrom.w, aTo.w, t) + aFrom.w * 0.5 * pow(1.0 - t, 6.0) * step(aFrom.y, 0.0);
                float3 world = aTree.xyz + along + float3(position.x * radius, 0.0, position.z * radius) + envSway(aTree.xyz, aTree.w, along.y);
                float3 normal = normalize(float3(position.x, 0.0, position.z));
                // Under its own crown: little sun, the sky's light cut by the leaves above.
                float shade = lerp(0.9, 0.4, clamp(along.y / aTree.w * 1.6, 0.0, 1.0));
                // (The crowns sunward of it shade a trunk; its own band on the map is not asked, which it would always stand in.)
                float3 light = uEnvSunColour * max(dot(normal, uEnvSunDir), 0.0) * aBark.w * envSunShare(world) * envSunward(world).x * shade + lerp(uEnvBounce, uEnvSkyLight, 0.5) * shade;
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = aBark.rgb * (1.0 - 0.3 * uEnvWet.x) * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target { return float4(i.colour + i.air, 1.0); }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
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
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bFrom;
            StructuredBuffer<float4> bTo;
            StructuredBuffer<float4> bBark;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 colour : TEXCOORD0;
                float3 air : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 aTree = bTree[v.id];
                float4 aFrom = bFrom[v.id];
                float4 aTo = bTo[v.id];
                float4 aBark = bBark[v.id];
                float3 position = v.vertex.xyz;
                float t = position.y;
                // A limb goes out before it goes up; the trunk (which starts in the ground) flares at its foot.
                float3 along = float3(lerp(aFrom.xz, aTo.xz, pow(t, 0.7)), lerp(aFrom.y, aTo.y, t)).xzy;
                float radius = lerp(aFrom.w, aTo.w, t) + aFrom.w * 0.5 * pow(1.0 - t, 6.0) * step(aFrom.y, 0.0);
                float3 world = aTree.xyz + along + float3(position.x * radius, 0.0, position.z * radius) + envSway(aTree.xyz, aTree.w, along.y);
                float3 normal = normalize(float3(position.x, 0.0, position.z));
                // Under its own crown: little sun, the sky's light cut by the leaves above.
                float shade = lerp(0.9, 0.4, clamp(along.y / aTree.w * 1.6, 0.0, 1.0));
                // (The crowns sunward of it shade a trunk; its own band on the map is not asked, which it would always stand in.)
                float3 light = uEnvSunColour * max(dot(normal, uEnvSunDir), 0.0) * aBark.w * envSunShare(world) * envSunward(world).x * shade + lerp(uEnvBounce, uEnvSkyLight, 0.5) * shade;
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = aBark.rgb * (1.0 - 0.3 * uEnvWet.x) * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target { return float4(i.colour + i.air, 1.0); }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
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
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bFrom;
            StructuredBuffer<float4> bTo;
            StructuredBuffer<float4> bBark;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 colour : TEXCOORD0;
                float3 air : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 aTree = bTree[v.id];
                float4 aFrom = bFrom[v.id];
                float4 aTo = bTo[v.id];
                float4 aBark = bBark[v.id];
                float3 position = v.vertex.xyz;
                float t = position.y;
                // A limb goes out before it goes up; the trunk (which starts in the ground) flares at its foot.
                float3 along = float3(lerp(aFrom.xz, aTo.xz, pow(t, 0.7)), lerp(aFrom.y, aTo.y, t)).xzy;
                float radius = lerp(aFrom.w, aTo.w, t) + aFrom.w * 0.5 * pow(1.0 - t, 6.0) * step(aFrom.y, 0.0);
                float3 world = aTree.xyz + along + float3(position.x * radius, 0.0, position.z * radius) + envSway(aTree.xyz, aTree.w, along.y);
                float3 normal = normalize(float3(position.x, 0.0, position.z));
                // Under its own crown: little sun, the sky's light cut by the leaves above.
                float shade = lerp(0.9, 0.4, clamp(along.y / aTree.w * 1.6, 0.0, 1.0));
                // (The crowns sunward of it shade a trunk; its own band on the map is not asked, which it would always stand in.)
                float3 light = uEnvSunColour * max(dot(normal, uEnvSunDir), 0.0) * aBark.w * envSunShare(world) * envSunward(world).x * shade + lerp(uEnvBounce, uEnvSkyLight, 0.5) * shade;
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = aBark.rgb * (1.0 - 0.3 * uEnvWet.x) * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target { return float4(i.colour + i.air, 1.0); }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
            ENDHLSL
        }
    }
    Fallback Off
}
