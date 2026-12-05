// Hacs/Showcase/Crowns: the showcase look's twin of Hacs/Crowns (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/Crowns"
{
    Properties
    {
        _Leaves ("Leaf atlas", 2D) = "white" {}
        uCut ("Alpha cut", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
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
            TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
            float uCut;
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bCard;
            StructuredBuffer<float4> bShell;
            StructuredBuffer<float4> bTint;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 colour : TEXCOORD1;
                float3 air : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 aCorner = v.vertex.xy;
                float4 aTree = bTree[v.id];
                float4 aCard = bCard[v.id];
                float4 aShell = bShell[v.id];
                float4 aTint = bTint[v.id];
                float3 base = aTree.xyz;
                float r = frac(sin(dot(aCard.xy, float2(12.9898, 78.233))) * 43758.5453);
                float speed = envGust(base.xz);
                float3 middle = base + aCard.xyz + envSway(base, aTree.w, aCard.y);
                // The leaves' own flutter in the moving air.
                middle += float3(sin(uEnvTime * PL_FLUTTER_A + r * 50.0), sin(uEnvTime * PL_FLUTTER_B + r * 31.0), cos(uEnvTime * PL_FLUTTER_A + r * 17.0))
                    * PL_FLUTTER_REACH * speed * aShell.w;
                float3 toEye = normalize(cameraPosition - middle);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye));
                float3 up = cross(toEye, right);
                float turn = r * 6.2831853 + sin(uEnvTime * 1.7 + r * 9.0) * 0.02 * speed;
                float2 corner = float2(aCorner.x * cos(turn) - aCorner.y * sin(turn), aCorner.x * sin(turn) + aCorner.y * cos(turn));
                float3 world = middle + (right * corner.x + up * corner.y) * aCard.w * 0.5;

                float tile = floor(aTint.w);
                float sunPast = frac(aTint.w) / 0.99;
                o.uv = (float2(fmod(tile, PL_ATLAS), floor(tile / PL_ATLAS)) + aCorner * 0.5 + 0.5) / PL_ATLAS;

                // The crown is lit as a mass: by the way its surface faces, darker inside and beneath, and through its rim against the sun.
                float3 normal = normalize(aShell.xyz + float3(0.0, 0.25, 0.0));
                float depth = aShell.w;
                float facing = max(dot(normal, uEnvSunDir) * 0.7 + 0.3, 0.0);
                float3 view = normalize(middle - cameraPosition);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 4.0) * PL_TREE_THROUGH * depth;
                float open = lerp(1.0 - PL_TREE_INNER, 1.0, depth * depth) * (0.72 + 0.28 * normal.y);
                float sunShare = sunPast * envSunShare(middle);
                float3 light = uEnvSunColour * (facing * open + through) * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * open;
                float3 colour = aTint.rgb * (1.0 - 0.15 * uEnvWet.x);
                colour = lerp(colour, float3(0.9, 0.92, 0.96), uEnvWet.y * smoothstep(0.1, 0.7, normal.y) * 0.7);
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = colour * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 leaf = tex2D(_Leaves, i.uv);
                // The leaf's edge, a pixel wide, handed to the multisampling as coverage (AlphaToMask): a crown's outline is leaves, not squares.
                float cover = clamp((leaf.a - uCut) / max(fwidth(leaf.a), 1e-4) + 0.5, 0.0, 1.0);
                if (cover < 0.02) discard;
                return float4(i.colour * (leaf.rgb * 1.3) + i.air, cover);
            }

            float4 fragDepth(v2f i) : SV_Target
            {
                clip(tex2D(_Leaves, i.uv).a - uCut);
                return 0;
            }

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
            TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
            float uCut;
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bCard;
            StructuredBuffer<float4> bShell;
            StructuredBuffer<float4> bTint;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 colour : TEXCOORD1;
                float3 air : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 aCorner = v.vertex.xy;
                float4 aTree = bTree[v.id];
                float4 aCard = bCard[v.id];
                float4 aShell = bShell[v.id];
                float4 aTint = bTint[v.id];
                float3 base = aTree.xyz;
                float r = frac(sin(dot(aCard.xy, float2(12.9898, 78.233))) * 43758.5453);
                float speed = envGust(base.xz);
                float3 middle = base + aCard.xyz + envSway(base, aTree.w, aCard.y);
                // The leaves' own flutter in the moving air.
                middle += float3(sin(uEnvTime * PL_FLUTTER_A + r * 50.0), sin(uEnvTime * PL_FLUTTER_B + r * 31.0), cos(uEnvTime * PL_FLUTTER_A + r * 17.0))
                    * PL_FLUTTER_REACH * speed * aShell.w;
                float3 toEye = normalize(cameraPosition - middle);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye));
                float3 up = cross(toEye, right);
                float turn = r * 6.2831853 + sin(uEnvTime * 1.7 + r * 9.0) * 0.02 * speed;
                float2 corner = float2(aCorner.x * cos(turn) - aCorner.y * sin(turn), aCorner.x * sin(turn) + aCorner.y * cos(turn));
                float3 world = middle + (right * corner.x + up * corner.y) * aCard.w * 0.5;

                float tile = floor(aTint.w);
                float sunPast = frac(aTint.w) / 0.99;
                o.uv = (float2(fmod(tile, PL_ATLAS), floor(tile / PL_ATLAS)) + aCorner * 0.5 + 0.5) / PL_ATLAS;

                // The crown is lit as a mass: by the way its surface faces, darker inside and beneath, and through its rim against the sun.
                float3 normal = normalize(aShell.xyz + float3(0.0, 0.25, 0.0));
                float depth = aShell.w;
                float facing = max(dot(normal, uEnvSunDir) * 0.7 + 0.3, 0.0);
                float3 view = normalize(middle - cameraPosition);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 4.0) * PL_TREE_THROUGH * depth;
                float open = lerp(1.0 - PL_TREE_INNER, 1.0, depth * depth) * (0.72 + 0.28 * normal.y);
                float sunShare = sunPast * envSunShare(middle);
                float3 light = uEnvSunColour * (facing * open + through) * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * open;
                float3 colour = aTint.rgb * (1.0 - 0.15 * uEnvWet.x);
                colour = lerp(colour, float3(0.9, 0.92, 0.96), uEnvWet.y * smoothstep(0.1, 0.7, normal.y) * 0.7);
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = colour * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 leaf = tex2D(_Leaves, i.uv);
                // The leaf's edge, a pixel wide, handed to the multisampling as coverage (AlphaToMask): a crown's outline is leaves, not squares.
                float cover = clamp((leaf.a - uCut) / max(fwidth(leaf.a), 1e-4) + 0.5, 0.0, 1.0);
                if (cover < 0.02) discard;
                return float4(i.colour * (leaf.rgb * 1.3) + i.air, cover);
            }

            float4 fragDepth(v2f i) : SV_Target
            {
                clip(tex2D(_Leaves, i.uv).a - uCut);
                return 0;
            }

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
            TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
            float uCut;
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bCard;
            StructuredBuffer<float4> bShell;
            StructuredBuffer<float4> bTint;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 colour : TEXCOORD1;
                float3 air : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 aCorner = v.vertex.xy;
                float4 aTree = bTree[v.id];
                float4 aCard = bCard[v.id];
                float4 aShell = bShell[v.id];
                float4 aTint = bTint[v.id];
                float3 base = aTree.xyz;
                float r = frac(sin(dot(aCard.xy, float2(12.9898, 78.233))) * 43758.5453);
                float speed = envGust(base.xz);
                float3 middle = base + aCard.xyz + envSway(base, aTree.w, aCard.y);
                // The leaves' own flutter in the moving air.
                middle += float3(sin(uEnvTime * PL_FLUTTER_A + r * 50.0), sin(uEnvTime * PL_FLUTTER_B + r * 31.0), cos(uEnvTime * PL_FLUTTER_A + r * 17.0))
                    * PL_FLUTTER_REACH * speed * aShell.w;
                float3 toEye = normalize(cameraPosition - middle);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye));
                float3 up = cross(toEye, right);
                float turn = r * 6.2831853 + sin(uEnvTime * 1.7 + r * 9.0) * 0.02 * speed;
                float2 corner = float2(aCorner.x * cos(turn) - aCorner.y * sin(turn), aCorner.x * sin(turn) + aCorner.y * cos(turn));
                float3 world = middle + (right * corner.x + up * corner.y) * aCard.w * 0.5;

                float tile = floor(aTint.w);
                float sunPast = frac(aTint.w) / 0.99;
                o.uv = (float2(fmod(tile, PL_ATLAS), floor(tile / PL_ATLAS)) + aCorner * 0.5 + 0.5) / PL_ATLAS;

                // The crown is lit as a mass: by the way its surface faces, darker inside and beneath, and through its rim against the sun.
                float3 normal = normalize(aShell.xyz + float3(0.0, 0.25, 0.0));
                float depth = aShell.w;
                float facing = max(dot(normal, uEnvSunDir) * 0.7 + 0.3, 0.0);
                float3 view = normalize(middle - cameraPosition);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 4.0) * PL_TREE_THROUGH * depth;
                float open = lerp(1.0 - PL_TREE_INNER, 1.0, depth * depth) * (0.72 + 0.28 * normal.y);
                float sunShare = sunPast * envSunShare(middle);
                float3 light = uEnvSunColour * (facing * open + through) * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * open;
                float3 colour = aTint.rgb * (1.0 - 0.15 * uEnvWet.x);
                colour = lerp(colour, float3(0.9, 0.92, 0.96), uEnvWet.y * smoothstep(0.1, 0.7, normal.y) * 0.7);
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = colour * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 leaf = tex2D(_Leaves, i.uv);
                // The leaf's edge, a pixel wide, handed to the multisampling as coverage (AlphaToMask): a crown's outline is leaves, not squares.
                float cover = clamp((leaf.a - uCut) / max(fwidth(leaf.a), 1e-4) + 0.5, 0.0, 1.0);
                if (cover < 0.02) discard;
                return float4(i.colour * (leaf.rgb * 1.3) + i.air, cover);
            }

            float4 fragDepth(v2f i) : SV_Target
            {
                clip(tex2D(_Leaves, i.uv).a - uCut);
                return 0;
            }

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
            TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
            float uCut;
            StructuredBuffer<float4> bTree;
            StructuredBuffer<float4> bCard;
            StructuredBuffer<float4> bShell;
            StructuredBuffer<float4> bTint;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 colour : TEXCOORD1;
                float3 air : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 aCorner = v.vertex.xy;
                float4 aTree = bTree[v.id];
                float4 aCard = bCard[v.id];
                float4 aShell = bShell[v.id];
                float4 aTint = bTint[v.id];
                float3 base = aTree.xyz;
                float r = frac(sin(dot(aCard.xy, float2(12.9898, 78.233))) * 43758.5453);
                float speed = envGust(base.xz);
                float3 middle = base + aCard.xyz + envSway(base, aTree.w, aCard.y);
                // The leaves' own flutter in the moving air.
                middle += float3(sin(uEnvTime * PL_FLUTTER_A + r * 50.0), sin(uEnvTime * PL_FLUTTER_B + r * 31.0), cos(uEnvTime * PL_FLUTTER_A + r * 17.0))
                    * PL_FLUTTER_REACH * speed * aShell.w;
                float3 toEye = normalize(cameraPosition - middle);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye));
                float3 up = cross(toEye, right);
                float turn = r * 6.2831853 + sin(uEnvTime * 1.7 + r * 9.0) * 0.02 * speed;
                float2 corner = float2(aCorner.x * cos(turn) - aCorner.y * sin(turn), aCorner.x * sin(turn) + aCorner.y * cos(turn));
                float3 world = middle + (right * corner.x + up * corner.y) * aCard.w * 0.5;

                float tile = floor(aTint.w);
                float sunPast = frac(aTint.w) / 0.99;
                o.uv = (float2(fmod(tile, PL_ATLAS), floor(tile / PL_ATLAS)) + aCorner * 0.5 + 0.5) / PL_ATLAS;

                // The crown is lit as a mass: by the way its surface faces, darker inside and beneath, and through its rim against the sun.
                float3 normal = normalize(aShell.xyz + float3(0.0, 0.25, 0.0));
                float depth = aShell.w;
                float facing = max(dot(normal, uEnvSunDir) * 0.7 + 0.3, 0.0);
                float3 view = normalize(middle - cameraPosition);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 4.0) * PL_TREE_THROUGH * depth;
                float open = lerp(1.0 - PL_TREE_INNER, 1.0, depth * depth) * (0.72 + 0.28 * normal.y);
                float sunShare = sunPast * envSunShare(middle);
                float3 light = uEnvSunColour * (facing * open + through) * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * open;
                float3 colour = aTint.rgb * (1.0 - 0.15 * uEnvWet.x);
                colour = lerp(colour, float3(0.9, 0.92, 0.96), uEnvWet.y * smoothstep(0.1, 0.7, normal.y) * 0.7);
                float3 through_;
                envHazeSplit(world, through_, o.air);
                o.colour = colour * light * through_;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 leaf = tex2D(_Leaves, i.uv);
                // The leaf's edge, a pixel wide, handed to the multisampling as coverage (AlphaToMask): a crown's outline is leaves, not squares.
                float cover = clamp((leaf.a - uCut) / max(fwidth(leaf.a), 1e-4) + 0.5, 0.0, 1.0);
                if (cover < 0.02) discard;
                return float4(i.colour * (leaf.rgb * 1.3) + i.air, cover);
            }

            float4 fragDepth(v2f i) : SV_Target
            {
                clip(tex2D(_Leaves, i.uv).a - uCut);
                return 0;
            }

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
