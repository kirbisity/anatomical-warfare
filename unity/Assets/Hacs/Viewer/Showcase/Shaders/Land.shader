// Hacs/Showcase/Land: the showcase look's twin of Hacs/Land (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/Land"
{
    Properties
    {
        uGrass ("Grass", Color) = (0.28, 0.38, 0.18, 1)
        uDry ("Dry grass", Color) = (0.56, 0.53, 0.27, 1)
        uSoil ("Soil", Color) = (0.45, 0.38, 0.24, 1)
        uRock ("Rock", Color) = (0.49, 0.48, 0.44, 1)
        uWoodsColour ("Woods", Color) = (0.22, 0.32, 0.17, 1)
        // x: loose dry ground (sand, grit), y: its ripple (m), z: the wear beyond the near map (a desert's bare horizon)
        uEnvLoose ("Loose, ripple, wear", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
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
            // ---- what ENV gives the land (generated figures, terrain.js and config.js) ----
            #define ROCK_FROM 0.55
            #define ROCK_TO 0.95
            #define WET_DARKEN 0.58
            #define WET_SHEEN 0.25
            #define PUDDLES 0.4
            #define RIPPLE 0.11
            #define LOOSE_PRINT_0 1.0
            #define LOOSE_PRINT_1 0.2
            #define SKYLINE_MOST 2.0
            #define MIRROR_WOOD 0.5
            #define MIRROR_NEAR 25.0
            #define MIRROR_FAR 70.0
            #define UNDER_SHADE 0.5
            #define GRASS_TILE_0 16.0
            #define GRASS_TILE_1 46.0
            #define BODY_COUNT 20
            #define SHADOW_CONTACT 1.6
            #define SHADOW_TREAD 0.3
            #define DAPPLE 0.55
            #define DAPPLE_SWAY 0.06
            #define BOUGH_SHARE 0.5
            static const float3 SNOW_COLOUR = float3(0.9, 0.92, 0.96);

            TEXTURE2D(uEnvSkyline); SAMPLER(sampleruEnvSkyline);  // the far woods' line (trees.js envBuildSkyline, L3); white while there is none
            float4 uGrass, uDry, uSoil, uRock, uWoodsColour, uEnvLoose;

            // ---- terrain.js ENV_GLSL_MAP (positions here are the JS's xz) ----
            float2 envCover(float2 xz)
            {
                float4 over = envCoverRead(xz / HACS_MAP_SPAN + 0.5, 0.0);
                float2 p = xz + uEnvWind.xy * envGust(xz) * DAPPLE_SWAY;
                float gaps = tex2D(uEnvNoise, p / (DAPPLE * 16.0)).g * 0.6 + tex2D(uEnvNoise, p / (DAPPLE * 5.3) + 0.37).a * 0.4;
                // (The boughs' gaps under the leaves': a shaft in the air comes down on a patch of sun.)
                gaps = lerp(gaps, envBoughs(xz + uEnvShadeSway), BOUGH_SHARE);
                float least = 0.5 + (over.g - 0.5) * 0.62;
                float2 flecked = float2(over.r, over.b * (1.0 - min(over.g * 2.5, 1.0) * (1.0 - smoothstep(least - 0.03, least + 0.05, gaps))));
                return over.g < 0.004 ? float2(over.r, over.b) : flecked;
            }

            // What the bodies standing on the ground leave of the sky (z); the bodies are the JS's spheres.
            float envBodiesSky(float3 ground)
            {
                float3 from = uEnvBodiesAt.xyz - ground;
                if (dot(from, from) > uEnvBodiesAt.w * uEnvBodiesAt.w) return 1.0;
                float by = 0.0;
                [loop] for (int i = 0; i < BODY_COUNT; i++)
                {
                    float4 body = uEnvBodies[i];
                    float3 to = body.xyz - ground;
                    float d2 = dot(to, to) + 1e-4;
                    by += body.w * body.w * max(to.y, 0.0) / (d2 * sqrt(d2));
                }
                return 1.0 - min(by * SHADOW_CONTACT, 0.92);
            }

            float4 envMap(float2 xz) { return tex2Dlod(uEnvMap, float4(xz / HACS_MAP_SPAN + 0.5, 0.0, 0.0)); }

            float envInMap(float2 xz)
            {
                float2 edge = abs(xz) / (HACS_MAP_SPAN * 0.5);
                return 1.0 - smoothstep(0.86, 0.98, max(edge.x, edge.y));
            }

            // Where grass has gone to straw, 0..1: broad patches, the same for the blades and the ground under them.
            float envDryAt(float2 xz)
            {
                float broad = tex2D(uEnvNoise, xz / 620.0).b;
                float fine = tex2D(uEnvNoise, xz / 61.0 + float2(0.13, 0.57)).a;
                return smoothstep(-0.2, 0.2, broad * 0.6 + fine * 0.4 - 0.75 + 0.5 * uEnvDry);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 shadeWoods : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 shadeWoods : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.world = world.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.shadeWoods = v.shadeWoods;
                o.pos = mul(UNITY_MATRIX_VP, world);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 normalU = normalize(i.normal);
                float3 normal = HacsDirJs(normalU);
                float3 worldJs = HacsJs(i.world);
                float2 xz = worldJs.xz;
                float dist = length(i.world - _WorldSpaceCameraPos);
                float inMap = envInMap(xz);
                float4 map = envMap(xz);
                // (Beyond the near map a land that is mostly bare is drawn bare: a desert has no green horizon.)
                float worn = lerp(uEnvLoose.z, map.a, inMap);
                float shade = lerp(i.shadeWoods.x, map.b, inMap);

                // The grain of the ground at three sizes; the finest fades before it would shimmer.
                float coarse = tex2D(uEnvNoise, xz / 190.0).a;
                float medium = tex2D(uEnvNoise, xz / 23.0 + float2(0.4, 0.2)).b;
                float fine = tex2D(uEnvNoise, xz / 2.9).a;
                float nearShare = 1.0 - smoothstep(20.0, 90.0, dist);

                // Grass as it looks from above: its tips' colour, a little shaded by its own depth.
                float3 grass = lerp(uGrass.rgb, uDry.rgb, envDryAt(xz)) * (0.78 + 0.3 * medium);
                grass *= lerp(1.0, 0.82 + 0.36 * fine, nearShare);
                // Under blades that are drawn the ground is in their shade; beyond them it is the grass's own colour.
                grass *= 1.0 - (1.0 - UNDER_SHADE) * sqrt(map.g) * inMap * (1.0 - smoothstep(GRASS_TILE_0 * 0.45, GRASS_TILE_1 * 0.45, dist));
                float3 soil = uSoil.rgb * (0.72 + 0.5 * lerp(medium, fine, 0.5 * nearShare));
                float3 colour = lerp(grass, soil, worn);

                // Woods on the far land: a darker, rougher cover, thinning uphill onto rock.
                float woods = smoothstep(0.35, 0.65, i.shadeWoods.y + (medium - 0.5) * 0.5) * (1.0 - inMap);
                colour = lerp(colour, uWoodsColour.rgb * (0.7 + 0.6 * medium), woods);

                // Rock where the ground is too steep to hold soil.
                float slope = sqrt(max(1.0 - normal.y * normal.y, 0.0)) / max(normal.y, 0.05);
                float rock = smoothstep(ROCK_FROM, ROCK_TO, slope + (coarse - 0.5) * 0.3);
                colour = lerp(colour, uRock.rgb * (0.7 + 0.55 * medium), rock);

                // Snow lies on what is level, first in the lee of the grain.
                float snow = uEnvWet.y * smoothstep(0.25, 0.6, normal.y - 0.45 + (fine - 0.5) * 0.4 * nearShare + 0.5 * uEnvWet.y) * (1.0 - 0.35 * woods);
                // Loose dry ground (sand, grit) where it lies bare: the wind lays it in ripples a hand apart across its way, seen only near.
                float loose = uEnvLoose.x * worn * (1.0 - uEnvWet.x) * step(snow, 0.02);
                float closeBy = 1.0 - smoothstep(5.0, 16.0, dist);
                if (loose * closeBy * uEnvLoose.y > 0.0)
                {
                    float2 across = normalize(uEnvWind.xy + float2(1e-4, 0.0));
                    float phase = dot(xz, across) * (6.2831853 / RIPPLE) + (medium + fine) * 5.0;
                    normal = normalize(normal - float3(across.x, 0.0, across.y) * cos(phase) * uEnvLoose.y * loose * closeBy * (0.5 + medium));
                }
                // The pressed ground (press.js, L4) is not read yet: no print; the print's bed sees all the sky.
                float printSky = 1.0;
                colour = lerp(colour, SNOW_COLOUR, snow);

                // Rain: the earth darkens (more than the grass, which sheds it), and water stands in the worn hollows.
                float wet = uEnvWet.x;
                colour *= 1.0 - wet * (1.0 - WET_DARKEN) * lerp(0.35, 1.0, worn);

                float2 over = lerp(float2(1.0, 1.0), envCover(xz), inMap);
                UNITY_LIGHT_ATTENUATION(shadowMask, i, i.world);
                float sunShare = shade * over.y * envSunShare(worldJs) * shadowMask;
                float facing = max(dot(normal, uEnvSunDir), 0.0);
                float bodiesSky = nearShare > 0.0 ? envBodiesSky(worldJs) : 1.0;
                float3 light = uEnvSunColour * facing * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * over.x * printSky * bodiesSky;
                colour *= light;

                float3 viewJs = normalize(worldJs - HacsJs(_WorldSpaceCameraPos));
                // Water stands only in the hollows of worn, level ground: dips about a metre across, filled up to a level, their shores drawn by the ground's grain.
                float hollow = tex2D(uEnvNoise, xz / 14.0 + float2(0.71, 0.29)).r + (fine - 0.5) * 0.05;
                float puddle = wet * (1.0 - smoothstep(PUDDLES - 0.02, PUDDLES + 0.02, hollow)) * smoothstep(0.3, 0.6, worn) * nearShare * step(0.97, normal.y);
                float fresnel = 0.04 + 0.96 * pow(1.0 - max(dot(-viewJs, normal), 0.0), 5.0);
                // What the water mirrors: the sky over what stands round the floor, and under that line the wood itself.
                float3 back = reflect(viewJs, normal);
                float skyLine = tex2Dlod(uEnvSkyline, float4(atan2(back.z, back.x) / 6.2832 + 0.5, 0.5, 0.0, 0.0)).r * SKYLINE_MOST;
                float clearSky = smoothstep(skyLine * 0.7, skyLine * 1.1 + 0.02, back.y / max(length(back.xz), 1e-3));
                clearSky = lerp(clearSky, 1.0, smoothstep(MIRROR_NEAR, MIRROR_FAR, length(xz)));
                float3 mirrored = lerp(uWoodsColour.rgb * uEnvSkyLight * MIRROR_WOOD, envSky(back), clearSky);
                colour = lerp(colour, mirrored, clamp(fresnel * (puddle + wet * WET_SHEEN * (0.3 + 0.7 * worn)), 0.0, 1.0));

                colour = envHazeGrain(colour, _WorldSpaceCameraPos, i.world, envGrain(i.pos.xy));
                return fixed4(colour, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(i.normal), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragDepthUrp
            #define HACS_PASS_DEPTH
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            // ---- what ENV gives the land (generated figures, terrain.js and config.js) ----
            #define ROCK_FROM 0.55
            #define ROCK_TO 0.95
            #define WET_DARKEN 0.58
            #define WET_SHEEN 0.25
            #define PUDDLES 0.4
            #define RIPPLE 0.11
            #define LOOSE_PRINT_0 1.0
            #define LOOSE_PRINT_1 0.2
            #define SKYLINE_MOST 2.0
            #define MIRROR_WOOD 0.5
            #define MIRROR_NEAR 25.0
            #define MIRROR_FAR 70.0
            #define UNDER_SHADE 0.5
            #define GRASS_TILE_0 16.0
            #define GRASS_TILE_1 46.0
            #define BODY_COUNT 20
            #define SHADOW_CONTACT 1.6
            #define SHADOW_TREAD 0.3
            #define DAPPLE 0.55
            #define DAPPLE_SWAY 0.06
            #define BOUGH_SHARE 0.5
            static const float3 SNOW_COLOUR = float3(0.9, 0.92, 0.96);

            TEXTURE2D(uEnvSkyline); SAMPLER(sampleruEnvSkyline);  // the far woods' line (trees.js envBuildSkyline, L3); white while there is none
            float4 uGrass, uDry, uSoil, uRock, uWoodsColour, uEnvLoose;

            // ---- terrain.js ENV_GLSL_MAP (positions here are the JS's xz) ----
            float2 envCover(float2 xz)
            {
                float4 over = envCoverRead(xz / HACS_MAP_SPAN + 0.5, 0.0);
                float2 p = xz + uEnvWind.xy * envGust(xz) * DAPPLE_SWAY;
                float gaps = tex2D(uEnvNoise, p / (DAPPLE * 16.0)).g * 0.6 + tex2D(uEnvNoise, p / (DAPPLE * 5.3) + 0.37).a * 0.4;
                // (The boughs' gaps under the leaves': a shaft in the air comes down on a patch of sun.)
                gaps = lerp(gaps, envBoughs(xz + uEnvShadeSway), BOUGH_SHARE);
                float least = 0.5 + (over.g - 0.5) * 0.62;
                float2 flecked = float2(over.r, over.b * (1.0 - min(over.g * 2.5, 1.0) * (1.0 - smoothstep(least - 0.03, least + 0.05, gaps))));
                return over.g < 0.004 ? float2(over.r, over.b) : flecked;
            }

            // What the bodies standing on the ground leave of the sky (z); the bodies are the JS's spheres.
            float envBodiesSky(float3 ground)
            {
                float3 from = uEnvBodiesAt.xyz - ground;
                if (dot(from, from) > uEnvBodiesAt.w * uEnvBodiesAt.w) return 1.0;
                float by = 0.0;
                [loop] for (int i = 0; i < BODY_COUNT; i++)
                {
                    float4 body = uEnvBodies[i];
                    float3 to = body.xyz - ground;
                    float d2 = dot(to, to) + 1e-4;
                    by += body.w * body.w * max(to.y, 0.0) / (d2 * sqrt(d2));
                }
                return 1.0 - min(by * SHADOW_CONTACT, 0.92);
            }

            float4 envMap(float2 xz) { return tex2Dlod(uEnvMap, float4(xz / HACS_MAP_SPAN + 0.5, 0.0, 0.0)); }

            float envInMap(float2 xz)
            {
                float2 edge = abs(xz) / (HACS_MAP_SPAN * 0.5);
                return 1.0 - smoothstep(0.86, 0.98, max(edge.x, edge.y));
            }

            // Where grass has gone to straw, 0..1: broad patches, the same for the blades and the ground under them.
            float envDryAt(float2 xz)
            {
                float broad = tex2D(uEnvNoise, xz / 620.0).b;
                float fine = tex2D(uEnvNoise, xz / 61.0 + float2(0.13, 0.57)).a;
                return smoothstep(-0.2, 0.2, broad * 0.6 + fine * 0.4 - 0.75 + 0.5 * uEnvDry);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 shadeWoods : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 shadeWoods : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.world = world.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.shadeWoods = v.shadeWoods;
                o.pos = mul(UNITY_MATRIX_VP, world);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 normalU = normalize(i.normal);
                float3 normal = HacsDirJs(normalU);
                float3 worldJs = HacsJs(i.world);
                float2 xz = worldJs.xz;
                float dist = length(i.world - _WorldSpaceCameraPos);
                float inMap = envInMap(xz);
                float4 map = envMap(xz);
                // (Beyond the near map a land that is mostly bare is drawn bare: a desert has no green horizon.)
                float worn = lerp(uEnvLoose.z, map.a, inMap);
                float shade = lerp(i.shadeWoods.x, map.b, inMap);

                // The grain of the ground at three sizes; the finest fades before it would shimmer.
                float coarse = tex2D(uEnvNoise, xz / 190.0).a;
                float medium = tex2D(uEnvNoise, xz / 23.0 + float2(0.4, 0.2)).b;
                float fine = tex2D(uEnvNoise, xz / 2.9).a;
                float nearShare = 1.0 - smoothstep(20.0, 90.0, dist);

                // Grass as it looks from above: its tips' colour, a little shaded by its own depth.
                float3 grass = lerp(uGrass.rgb, uDry.rgb, envDryAt(xz)) * (0.78 + 0.3 * medium);
                grass *= lerp(1.0, 0.82 + 0.36 * fine, nearShare);
                // Under blades that are drawn the ground is in their shade; beyond them it is the grass's own colour.
                grass *= 1.0 - (1.0 - UNDER_SHADE) * sqrt(map.g) * inMap * (1.0 - smoothstep(GRASS_TILE_0 * 0.45, GRASS_TILE_1 * 0.45, dist));
                float3 soil = uSoil.rgb * (0.72 + 0.5 * lerp(medium, fine, 0.5 * nearShare));
                float3 colour = lerp(grass, soil, worn);

                // Woods on the far land: a darker, rougher cover, thinning uphill onto rock.
                float woods = smoothstep(0.35, 0.65, i.shadeWoods.y + (medium - 0.5) * 0.5) * (1.0 - inMap);
                colour = lerp(colour, uWoodsColour.rgb * (0.7 + 0.6 * medium), woods);

                // Rock where the ground is too steep to hold soil.
                float slope = sqrt(max(1.0 - normal.y * normal.y, 0.0)) / max(normal.y, 0.05);
                float rock = smoothstep(ROCK_FROM, ROCK_TO, slope + (coarse - 0.5) * 0.3);
                colour = lerp(colour, uRock.rgb * (0.7 + 0.55 * medium), rock);

                // Snow lies on what is level, first in the lee of the grain.
                float snow = uEnvWet.y * smoothstep(0.25, 0.6, normal.y - 0.45 + (fine - 0.5) * 0.4 * nearShare + 0.5 * uEnvWet.y) * (1.0 - 0.35 * woods);
                // Loose dry ground (sand, grit) where it lies bare: the wind lays it in ripples a hand apart across its way, seen only near.
                float loose = uEnvLoose.x * worn * (1.0 - uEnvWet.x) * step(snow, 0.02);
                float closeBy = 1.0 - smoothstep(5.0, 16.0, dist);
                if (loose * closeBy * uEnvLoose.y > 0.0)
                {
                    float2 across = normalize(uEnvWind.xy + float2(1e-4, 0.0));
                    float phase = dot(xz, across) * (6.2831853 / RIPPLE) + (medium + fine) * 5.0;
                    normal = normalize(normal - float3(across.x, 0.0, across.y) * cos(phase) * uEnvLoose.y * loose * closeBy * (0.5 + medium));
                }
                // The pressed ground (press.js, L4) is not read yet: no print; the print's bed sees all the sky.
                float printSky = 1.0;
                colour = lerp(colour, SNOW_COLOUR, snow);

                // Rain: the earth darkens (more than the grass, which sheds it), and water stands in the worn hollows.
                float wet = uEnvWet.x;
                colour *= 1.0 - wet * (1.0 - WET_DARKEN) * lerp(0.35, 1.0, worn);

                float2 over = lerp(float2(1.0, 1.0), envCover(xz), inMap);
                UNITY_LIGHT_ATTENUATION(shadowMask, i, i.world);
                float sunShare = shade * over.y * envSunShare(worldJs) * shadowMask;
                float facing = max(dot(normal, uEnvSunDir), 0.0);
                float bodiesSky = nearShare > 0.0 ? envBodiesSky(worldJs) : 1.0;
                float3 light = uEnvSunColour * facing * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * over.x * printSky * bodiesSky;
                colour *= light;

                float3 viewJs = normalize(worldJs - HacsJs(_WorldSpaceCameraPos));
                // Water stands only in the hollows of worn, level ground: dips about a metre across, filled up to a level, their shores drawn by the ground's grain.
                float hollow = tex2D(uEnvNoise, xz / 14.0 + float2(0.71, 0.29)).r + (fine - 0.5) * 0.05;
                float puddle = wet * (1.0 - smoothstep(PUDDLES - 0.02, PUDDLES + 0.02, hollow)) * smoothstep(0.3, 0.6, worn) * nearShare * step(0.97, normal.y);
                float fresnel = 0.04 + 0.96 * pow(1.0 - max(dot(-viewJs, normal), 0.0), 5.0);
                // What the water mirrors: the sky over what stands round the floor, and under that line the wood itself.
                float3 back = reflect(viewJs, normal);
                float skyLine = tex2Dlod(uEnvSkyline, float4(atan2(back.z, back.x) / 6.2832 + 0.5, 0.5, 0.0, 0.0)).r * SKYLINE_MOST;
                float clearSky = smoothstep(skyLine * 0.7, skyLine * 1.1 + 0.02, back.y / max(length(back.xz), 1e-3));
                clearSky = lerp(clearSky, 1.0, smoothstep(MIRROR_NEAR, MIRROR_FAR, length(xz)));
                float3 mirrored = lerp(uWoodsColour.rgb * uEnvSkyLight * MIRROR_WOOD, envSky(back), clearSky);
                colour = lerp(colour, mirrored, clamp(fresnel * (puddle + wet * WET_SHEEN * (0.3 + 0.7 * worn)), 0.0, 1.0));

                colour = envHazeGrain(colour, _WorldSpaceCameraPos, i.world, envGrain(i.pos.xy));
                return fixed4(colour, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(i.normal), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragNormalsUrp
            #define HACS_PASS_NORMALS
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            // ---- what ENV gives the land (generated figures, terrain.js and config.js) ----
            #define ROCK_FROM 0.55
            #define ROCK_TO 0.95
            #define WET_DARKEN 0.58
            #define WET_SHEEN 0.25
            #define PUDDLES 0.4
            #define RIPPLE 0.11
            #define LOOSE_PRINT_0 1.0
            #define LOOSE_PRINT_1 0.2
            #define SKYLINE_MOST 2.0
            #define MIRROR_WOOD 0.5
            #define MIRROR_NEAR 25.0
            #define MIRROR_FAR 70.0
            #define UNDER_SHADE 0.5
            #define GRASS_TILE_0 16.0
            #define GRASS_TILE_1 46.0
            #define BODY_COUNT 20
            #define SHADOW_CONTACT 1.6
            #define SHADOW_TREAD 0.3
            #define DAPPLE 0.55
            #define DAPPLE_SWAY 0.06
            #define BOUGH_SHARE 0.5
            static const float3 SNOW_COLOUR = float3(0.9, 0.92, 0.96);

            TEXTURE2D(uEnvSkyline); SAMPLER(sampleruEnvSkyline);  // the far woods' line (trees.js envBuildSkyline, L3); white while there is none
            float4 uGrass, uDry, uSoil, uRock, uWoodsColour, uEnvLoose;

            // ---- terrain.js ENV_GLSL_MAP (positions here are the JS's xz) ----
            float2 envCover(float2 xz)
            {
                float4 over = envCoverRead(xz / HACS_MAP_SPAN + 0.5, 0.0);
                float2 p = xz + uEnvWind.xy * envGust(xz) * DAPPLE_SWAY;
                float gaps = tex2D(uEnvNoise, p / (DAPPLE * 16.0)).g * 0.6 + tex2D(uEnvNoise, p / (DAPPLE * 5.3) + 0.37).a * 0.4;
                // (The boughs' gaps under the leaves': a shaft in the air comes down on a patch of sun.)
                gaps = lerp(gaps, envBoughs(xz + uEnvShadeSway), BOUGH_SHARE);
                float least = 0.5 + (over.g - 0.5) * 0.62;
                float2 flecked = float2(over.r, over.b * (1.0 - min(over.g * 2.5, 1.0) * (1.0 - smoothstep(least - 0.03, least + 0.05, gaps))));
                return over.g < 0.004 ? float2(over.r, over.b) : flecked;
            }

            // What the bodies standing on the ground leave of the sky (z); the bodies are the JS's spheres.
            float envBodiesSky(float3 ground)
            {
                float3 from = uEnvBodiesAt.xyz - ground;
                if (dot(from, from) > uEnvBodiesAt.w * uEnvBodiesAt.w) return 1.0;
                float by = 0.0;
                [loop] for (int i = 0; i < BODY_COUNT; i++)
                {
                    float4 body = uEnvBodies[i];
                    float3 to = body.xyz - ground;
                    float d2 = dot(to, to) + 1e-4;
                    by += body.w * body.w * max(to.y, 0.0) / (d2 * sqrt(d2));
                }
                return 1.0 - min(by * SHADOW_CONTACT, 0.92);
            }

            float4 envMap(float2 xz) { return tex2Dlod(uEnvMap, float4(xz / HACS_MAP_SPAN + 0.5, 0.0, 0.0)); }

            float envInMap(float2 xz)
            {
                float2 edge = abs(xz) / (HACS_MAP_SPAN * 0.5);
                return 1.0 - smoothstep(0.86, 0.98, max(edge.x, edge.y));
            }

            // Where grass has gone to straw, 0..1: broad patches, the same for the blades and the ground under them.
            float envDryAt(float2 xz)
            {
                float broad = tex2D(uEnvNoise, xz / 620.0).b;
                float fine = tex2D(uEnvNoise, xz / 61.0 + float2(0.13, 0.57)).a;
                return smoothstep(-0.2, 0.2, broad * 0.6 + fine * 0.4 - 0.75 + 0.5 * uEnvDry);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 shadeWoods : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 shadeWoods : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.world = world.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.shadeWoods = v.shadeWoods;
                o.pos = mul(UNITY_MATRIX_VP, world);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 normalU = normalize(i.normal);
                float3 normal = HacsDirJs(normalU);
                float3 worldJs = HacsJs(i.world);
                float2 xz = worldJs.xz;
                float dist = length(i.world - _WorldSpaceCameraPos);
                float inMap = envInMap(xz);
                float4 map = envMap(xz);
                // (Beyond the near map a land that is mostly bare is drawn bare: a desert has no green horizon.)
                float worn = lerp(uEnvLoose.z, map.a, inMap);
                float shade = lerp(i.shadeWoods.x, map.b, inMap);

                // The grain of the ground at three sizes; the finest fades before it would shimmer.
                float coarse = tex2D(uEnvNoise, xz / 190.0).a;
                float medium = tex2D(uEnvNoise, xz / 23.0 + float2(0.4, 0.2)).b;
                float fine = tex2D(uEnvNoise, xz / 2.9).a;
                float nearShare = 1.0 - smoothstep(20.0, 90.0, dist);

                // Grass as it looks from above: its tips' colour, a little shaded by its own depth.
                float3 grass = lerp(uGrass.rgb, uDry.rgb, envDryAt(xz)) * (0.78 + 0.3 * medium);
                grass *= lerp(1.0, 0.82 + 0.36 * fine, nearShare);
                // Under blades that are drawn the ground is in their shade; beyond them it is the grass's own colour.
                grass *= 1.0 - (1.0 - UNDER_SHADE) * sqrt(map.g) * inMap * (1.0 - smoothstep(GRASS_TILE_0 * 0.45, GRASS_TILE_1 * 0.45, dist));
                float3 soil = uSoil.rgb * (0.72 + 0.5 * lerp(medium, fine, 0.5 * nearShare));
                float3 colour = lerp(grass, soil, worn);

                // Woods on the far land: a darker, rougher cover, thinning uphill onto rock.
                float woods = smoothstep(0.35, 0.65, i.shadeWoods.y + (medium - 0.5) * 0.5) * (1.0 - inMap);
                colour = lerp(colour, uWoodsColour.rgb * (0.7 + 0.6 * medium), woods);

                // Rock where the ground is too steep to hold soil.
                float slope = sqrt(max(1.0 - normal.y * normal.y, 0.0)) / max(normal.y, 0.05);
                float rock = smoothstep(ROCK_FROM, ROCK_TO, slope + (coarse - 0.5) * 0.3);
                colour = lerp(colour, uRock.rgb * (0.7 + 0.55 * medium), rock);

                // Snow lies on what is level, first in the lee of the grain.
                float snow = uEnvWet.y * smoothstep(0.25, 0.6, normal.y - 0.45 + (fine - 0.5) * 0.4 * nearShare + 0.5 * uEnvWet.y) * (1.0 - 0.35 * woods);
                // Loose dry ground (sand, grit) where it lies bare: the wind lays it in ripples a hand apart across its way, seen only near.
                float loose = uEnvLoose.x * worn * (1.0 - uEnvWet.x) * step(snow, 0.02);
                float closeBy = 1.0 - smoothstep(5.0, 16.0, dist);
                if (loose * closeBy * uEnvLoose.y > 0.0)
                {
                    float2 across = normalize(uEnvWind.xy + float2(1e-4, 0.0));
                    float phase = dot(xz, across) * (6.2831853 / RIPPLE) + (medium + fine) * 5.0;
                    normal = normalize(normal - float3(across.x, 0.0, across.y) * cos(phase) * uEnvLoose.y * loose * closeBy * (0.5 + medium));
                }
                // The pressed ground (press.js, L4) is not read yet: no print; the print's bed sees all the sky.
                float printSky = 1.0;
                colour = lerp(colour, SNOW_COLOUR, snow);

                // Rain: the earth darkens (more than the grass, which sheds it), and water stands in the worn hollows.
                float wet = uEnvWet.x;
                colour *= 1.0 - wet * (1.0 - WET_DARKEN) * lerp(0.35, 1.0, worn);

                float2 over = lerp(float2(1.0, 1.0), envCover(xz), inMap);
                UNITY_LIGHT_ATTENUATION(shadowMask, i, i.world);
                float sunShare = shade * over.y * envSunShare(worldJs) * shadowMask;
                float facing = max(dot(normal, uEnvSunDir), 0.0);
                float bodiesSky = nearShare > 0.0 ? envBodiesSky(worldJs) : 1.0;
                float3 light = uEnvSunColour * facing * sunShare + lerp(uEnvBounce, uEnvSkyLight, 0.5 + 0.5 * normal.y) * over.x * printSky * bodiesSky;
                colour *= light;

                float3 viewJs = normalize(worldJs - HacsJs(_WorldSpaceCameraPos));
                // Water stands only in the hollows of worn, level ground: dips about a metre across, filled up to a level, their shores drawn by the ground's grain.
                float hollow = tex2D(uEnvNoise, xz / 14.0 + float2(0.71, 0.29)).r + (fine - 0.5) * 0.05;
                float puddle = wet * (1.0 - smoothstep(PUDDLES - 0.02, PUDDLES + 0.02, hollow)) * smoothstep(0.3, 0.6, worn) * nearShare * step(0.97, normal.y);
                float fresnel = 0.04 + 0.96 * pow(1.0 - max(dot(-viewJs, normal), 0.0), 5.0);
                // What the water mirrors: the sky over what stands round the floor, and under that line the wood itself.
                float3 back = reflect(viewJs, normal);
                float skyLine = tex2Dlod(uEnvSkyline, float4(atan2(back.z, back.x) / 6.2832 + 0.5, 0.5, 0.0, 0.0)).r * SKYLINE_MOST;
                float clearSky = smoothstep(skyLine * 0.7, skyLine * 1.1 + 0.02, back.y / max(length(back.xz), 1e-3));
                clearSky = lerp(clearSky, 1.0, smoothstep(MIRROR_NEAR, MIRROR_FAR, length(xz)));
                float3 mirrored = lerp(uWoodsColour.rgb * uEnvSkyLight * MIRROR_WOOD, envSky(back), clearSky);
                colour = lerp(colour, mirrored, clamp(fresnel * (puddle + wet * WET_SHEEN * (0.3 + 0.7 * worn)), 0.0, 1.0));

                colour = envHazeGrain(colour, _WorldSpaceCameraPos, i.world, envGrain(i.pos.xy));
                return fixed4(colour, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(i.normal), 0.0); }
            ENDHLSL
        }
    }
    Fallback Off
}
