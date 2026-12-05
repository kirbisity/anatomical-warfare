// The trunks and limbs of the trees of the official look (src/env/trees.js ENV_TRUNK_VERTEX): a tube an instance, from aFrom to aTo (m from the tree's foot).
// The mesh is the unit tube of three's CylinderGeometry moved up by a half (position.y 0..1; x, z the unit circle). A second pass writes depth for the frame's depth
// texture (no shadow is cast: the page's trees cast none). Built-in render pipeline.
Shader "Hacs/Trunks"
{
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        CGINCLUDE
        #include "HacsPlantsEnv.cginc"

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
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return float4(i.colour + i.air, 1.0); }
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
