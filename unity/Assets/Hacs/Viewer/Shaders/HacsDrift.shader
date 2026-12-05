// What falls and drifts in the air of a place in the official look (src/env/particles.js ENV_PARTICLE_VERTEX / ENV_PARTICLE_FRAGMENT, slice P1): one instanced quad a particle, its seed (x, y, z in the
// box, a random number) a StructuredBuffer set by EnvDrift. Nothing is simulated: where a particle is now is its seed carried by the wind travel the gusts ride and by its own fall. Everything is in the
// JS's axes (HacsPlantsEnv.cginc): the vertex stage ends with HacsPlantsClip, which mirrors z for Unity. STYLE 0 streak, 1 dot, 2 flake; GLOW 1 adds light (a mote in a sunbeam); LIFT 1 lies on the
// ground until a gust lifts it (litter). Not ported: the roof picture (a place's `cover` holds nothing over a wood's floor: the page's own 1x1 stand-in reads -1000 m), and the late draw of what the
// air's shade is taken off before (rain, snow, dust: the page draws them after the film's unshade; here they are drawn with the scene). Built-in render pipeline.
Shader "Hacs/Drift"
{
    Properties
    {
        uStyle ("style 0 streak 1 dot 2 flake, glow, lift, soft", Vector) = (2, 0, 0, 0.35)
        uLift ("lift", Vector) = (0, 0, 0, 0)
        uGusts ("gusts", Vector) = (1, 0, 0, 0)
        uBox ("box", Vector) = (10, 10, 10, 0)
        uMove ("fall, ride, size, streak", Vector) = (0, 0, 0.05, 0)
        uDrawn ("wander, alpha, pixel, low", Vector) = (0, 1, 0.001, 0)
        uThrough ("through, sizes", Vector) = (0, 1, 0, 0)
        uColourCount ("colours", Float) = 1
        [HideInInspector] _SrcBlend ("src", Float) = 1
        [HideInInspector] _DstBlend ("dst", Float) = 0
        [HideInInspector] _ZWrite ("zwrite", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "HacsPlantsEnv.cginc"

            float4 uStyle;     // x style, y glow, z lift, w soft
            float4 uLift;
            float4 uGusts;
            float4 uBox;
            float4 uMove;
            float4 uDrawn;
            float4 uThrough;
            float4 uColours[4];
            float uColourCount;
            StructuredBuffer<float4> bSeed;

            struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 colour : TEXCOORD1; };

            float3 hmod(float3 x, float3 y) { return x - y * floor(x / y); }
            float2 hmod2(float2 x, float2 y) { return x - y * floor(x / y); }

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                float2 corner = v.vertex.xy;
                float4 seed = bSeed[v.id];
                float r = seed.w;
                float r2 = frac(r * 91.7 + seed.x * 13.1);
                float r3 = frac(r * 57.3 + seed.z * 29.9);
                float3 box = uBox.xyz;
                float3 start = float3(seed.x, lerp(seed.y, seed.y * seed.y, uDrawn.w), seed.z) * box;
                // Carried by the wind and its own fall, and straying about that path.
                float3 travel = float3(uEnvWindTravel.x * uMove.y, -uMove.x * uEnvTime * (0.8 + 0.4 * r2), uEnvWindTravel.y * uMove.y);
                float3 stray = float3(sin(uEnvTime * (0.7 + r) + r * 40.0), 0.4 * sin(uEnvTime * (0.5 + r2) + r2 * 30.0), cos(uEnvTime * (0.6 + r2) + r * 20.0)) * uDrawn.x;
                // The box stands on the ground ahead of the camera; a particle leaving one face comes in at the other.
                float3 cam = cameraPosition;
                float3 centre = float3(cam.x + uEnvLook.x * box.x * 0.3, envMap(cam.xz).r + box.y * 0.5 - 0.4, cam.z + uEnvLook.y * box.z * 0.3);
                float3 rel = hmod(start + travel + stray - centre + box * 0.5, box) - box * 0.5;
                float3 middle = centre + rel;
                float3 edge = abs(rel) / box * 2.0;
                float fade = (1.0 - smoothstep(0.8, 1.0, max(edge.x, edge.z))) * (1.0 - smoothstep(0.85, 1.0, edge.y));
                float top = -1000.0;
                if (uDrawn.w > 0.5)
                {
                    // What the wind lifts keeps near what it lay on, rising and settling as it strays.
                    middle.y = max(envMap(middle.xz).r, top) + start.y * (0.6 + 0.4 * sin(uEnvTime * (0.3 + 0.4 * r2) + r * 50.0));
                    fade = 1.0 - smoothstep(0.8, 1.0, max(edge.x, edge.z));
                }
                else
                {
                    // Nothing falls through a roof.
                    fade *= smoothstep(-0.3, 0.0, middle.y - top);
                }
                float aloft = 1.0;
                if (uStyle.z > 0.5)
                {
                    // Lying where the wind has crept it to, until the air there is fast enough for a thing of its weight: then up and downwind with the gust, and down again as it passes.
                    rel.xz = hmod2(start.xz + travel.xz - centre.xz + box.xz * 0.5, box.xz) - box.xz * 0.5;
                    middle.xz = centre.xz + rel.xz;
                    aloft = smoothstep(uLift.x, uLift.y, envGust(middle.xz) * (0.7 + 0.6 * r));
                    middle.xz += uEnvWind.xy * uLift.w * aloft * (0.4 + r2) + stray.xz * aloft;
                    middle.y = envMap(middle.xz).r + 0.02 + uLift.z * aloft * r3 * (1.0 + 0.3 * stray.y);
                    edge = abs(rel) / box * 2.0;
                    fade = (1.0 - smoothstep(0.8, 1.0, max(edge.x, edge.z))) * envInMap(middle.xz);
                }

                float3 toEye = cam - middle;
                float away = length(toEye);
                toEye /= max(away, 1e-3);
                // Nothing is drawn thinner than a pixel and a bit: it is drawn that wide and as much fainter.
                float least = away * uDrawn.z * 1.3;
                // (Few large pieces, many small: the size about its mean, by a seed squared.)
                float own = uMove.z * lerp(1.0, uThrough.y, r3 * r3) * 2.0 / (1.0 + uThrough.y * 0.5 + 0.5);
                float size = max(own, least);
                float alpha = uDrawn.y * fade * min(1.0, own / least) * smoothstep(0.25, 0.9, away);
                float local = envGust(middle.xz);
                // The share of it the gusts bring is there only where the wind is that strong: a curtain crossing with the gust.
                float needs = lerp(uGusts.y, uGusts.z, clamp((r - uGusts.x) / max(1.0 - uGusts.x, 1e-3), 0.0, 1.0));
                alpha *= r < uGusts.x ? 1.0 : smoothstep(0.85, 1.0, local / lerp(1.0, max(uEnvWind.z, 0.05), uGusts.w) / max(needs, 1e-3));
                float3 world;
                float facing = 1.0;
                // The camera's right and up in the JS's axes.
                float3 right = HacsDirJs(UNITY_MATRIX_V[0].xyz);
                float3 up = HacsDirJs(UNITY_MATRIX_V[1].xyz);
                if (uStyle.x < 0.5)
                {
                    // A drop over the exposure: a line along its velocity, the wind's where it is.
                    float3 velocity = float3(uEnvWind.x * local * uMove.y, -uMove.x, uEnvWind.y * local * uMove.y);
                    float3 across = normalize(cross(velocity, toEye));
                    world = middle + (velocity * uMove.w + normalize(velocity) * size) * corner.y * 0.5 + across * corner.x * size * 0.5;
                }
                else if (uStyle.x < 1.5)
                {
                    world = middle + (right * corner.x + up * corner.y) * size * 0.5;
                }
                else
                {
                    // Tumbling about its own axis, faster in faster air.
                    float spin = uEnvTime * (1.5 + 3.0 * r2) * (0.5 + 0.2 * local) + r * 50.0;
                    // Flat on the ground at rest, turning over as it rises and falls.
                    if (uStyle.z > 0.5) spin = aloft * (5.0 + 14.0 * r2);
                    float lie = r3 * 6.2831853;
                    float3 axis = normalize(float3(cos(lie), 0.35 * (r - 0.5), sin(lie)));
                    float3 flat_ = normalize(cross(axis, float3(0.0, 1.0, 0.0)));
                    float3 other = flat_ * cos(spin) + cross(axis, flat_) * sin(spin);
                    world = middle + (axis * corner.x + other * corner.y * 0.62) * size * 0.5;
                    facing = 0.45 + 0.55 * abs(dot(cross(axis, other), uEnvSunDir));
                }

                // Its light: the sun where the clouds and what stands sunward of it (a crown, a trunk, a roof) let it through, and the sky.
                float sunShare = envAirSun(middle);
                float toSun = max(dot(-toEye, uEnvSunDir), 0.0);
                float3 light = uEnvSunColour * sunShare * (facing + uThrough.x * pow(toSun, 9.0)) + uEnvSkyLight;
                float3 colour = uColours[(int)min(floor(r3 * uColourCount), 3.0)].rgb;
                if (uStyle.y > 0.5)
                {
                    // A mote is seen by the sunlight it throws forward: bright toward the sun, nothing in shade.
                    float twinkle = 0.55 + 0.45 * sin(uEnvTime * (2.0 + 5.0 * r) + r2 * 60.0);
                    colour *= uEnvSunColour * sunShare * (0.12 + 1.6 * pow(toSun, 5.0)) * twinkle;
                    float3 gone = exp(-(uEnvRayleigh.rgb + uEnvHaze.rgb * envHazeColumn(max(cam.y, 0.0), max(middle.y, 0.0))) * away);
                    o.colour = float4(colour * gone, alpha);
                }
                else
                {
                    o.colour = float4(envHaze(colour * light, _WorldSpaceCameraPos, HacsDirJs(middle)), alpha);
                }
                o.uv = corner;
                o.pos = HacsPlantsClip(world);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float cover;
                if (uStyle.x < 0.5) cover = (1.0 - abs(i.uv.x)) * (1.0 - i.uv.y * i.uv.y);
                else if (uStyle.x < 1.5) cover = 1.0 - smoothstep(uStyle.w, 1.0, length(i.uv));
                else
                {
                    // A leaf's outline: pointed at both ends.
                    clip(1.0 - i.uv.x * i.uv.x - abs(i.uv.y));
                    cover = 1.0;
                }
                return float4(i.colour.rgb, i.colour.a * cover);
            }
            ENDCG
        }
    }
}
