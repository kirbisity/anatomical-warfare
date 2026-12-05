// Hacs/Showcase open air: the parity plants' library (HacsPlantsEnv.cginc, slice L3) on URP's camera and clip (slice F1).
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.
// What the plants' shaders ask of the air and the land (slice L3 phase 2): the air is HacsEnv.cginc's (L1: haze, cloud shade, gust, the sun past crowns, the air walk, the uniforms
// by their JS names, set by EnvGlobals); this file adds what terrain.js's ENV_GLSL_MAP (the near map's readers) and trees.js (ENV_GLSL_SWAY, ENV_GLSL_HAZE_SPLIT) write around them.
// The press record (press.js, slice L4) is neutral: nothing is pressed.
// Everything is in the JS's axes (right-handed): a vertex stage computes `world` in them and ends with HacsPlantsClip, which mirrors z for Unity; `cameraPosition` is Unity's
// camera with z negated. The uniforms of HacsEnv.cginc hold the JS's values, as the JS shaders read them.
#ifndef HACS_PLANTS_ENV_INCLUDED
#define HACS_PLANTS_ENV_INCLUDED
#include "Assets/Hacs/Viewer/Shaders/HacsPlantsConst.cginc"

// ---- the showcase's side (written by showcase-shaders.mjs): the camera and the clip are URP's; in the shadow caster pass the clip is the light's, biased as URP's
// own, and the "camera" is far up the sun's way, so that the leaf cards face the sun in its map ----
#ifdef HACS_PASS_SHADOW
float3 _LightDirection;
#endif


float3 HacsPlantsCamera()
{
    return float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, -_WorldSpaceCameraPos.z);
}
#define cameraPosition HacsPlantsCamera()

float4 HacsPlantsClip(float3 world)
{
    return mul(UNITY_MATRIX_VP, float4(world.x, world.y, -world.z, 1.0));
}

// ---- terrain.js ENV_GLSL_MAP: the near map and what stands over the ground (xz in the JS's axes) ----
float4 envMap(float2 xz) { return tex2Dlod(uEnvMap, float4(xz / (2.0 * PL_MAP_HALF) + 0.5, 0.0, 0.0)); }

float envInMap(float2 xz)
{
    float2 edge = abs(xz) / PL_MAP_HALF;
    return 1.0 - smoothstep(0.86, 0.98, max(edge.x, edge.y));
}

float2 envCover(float2 xz)
{
    float4 over = envCoverRead(xz / (2.0 * PL_MAP_HALF) + 0.5, 0.0);
    if (over.g < 0.004) return float2(over.r, over.b);
    float2 p = xz + uEnvWind.xy * envGust(xz) * PL_DAPPLE_SWAY;
    float gaps = HacsNoise(p / PL_DAPPLE_A).g * 0.6 + HacsNoise(p / PL_DAPPLE_B + 0.37).a * 0.4;
    // (The boughs' gaps under the leaves': a shaft in the air comes down on a patch of sun, air.js envBoughs.)
    gaps = lerp(gaps, envBoughs(xz + uEnvShadeSway), PL_BOUGH_SHARE);
    float least = 0.5 + (over.g - 0.5) * 0.62;
    return float2(over.r, over.b * (1.0 - min(over.g * 2.5, 1.0) * (1.0 - smoothstep(least - 0.03, least + 0.05, gaps))));
}

// What stands on the ground near the camera presses the grass over and hides the sky from the ground (ground: JS axes).
float3 envBodies(float3 ground)
{
    float3 from = uEnvBodiesAt.xyz - ground;
    if (dot(from, from) > uEnvBodiesAt.w * uEnvBodiesAt.w) return float3(0.0, 0.0, 1.0);
    float3 by = float3(0.0, 0.0, 0.0);
    [loop] for (int i = 0; i < (int)PL_BODY_COUNT; i++)
    {
        float4 body = uEnvBodies[i];
        float3 to = body.xyz - ground;
        float d2 = dot(to, to) + 1e-4;
        by.z += body.w * body.w * max(to.y, 0.0) / (d2 * sqrt(d2));
        float level = length(to.xz);
        by.xy -= to.xz / max(level, 1e-3) * (1.0 - smoothstep(body.w, body.w + PL_TREAD, level)) * (1.0 - smoothstep(0.15, 0.4, to.y));
    }
    by.z = 1.0 - min(by.z * PL_CONTACT, 0.92);
    return by;
}

// Where grass has gone to straw, 0..1: broad patches, the same for the blades and the ground under them.
float envDryAt(float2 xz)
{
    float broad = HacsNoise(xz / 620.0).b;
    float fine = HacsNoise(xz / 61.0 + float2(0.13, 0.57)).a;
    return smoothstep(-0.2, 0.2, broad * 0.6 + fine * 0.4 - 0.75 + 0.5 * uEnvDry);
}

// press.js (slice L4): nothing pressed; x the height (m) the body left clear, zw the way it pushed. 1e4 clear, no push.
float4 envPress(float2 xz) { return float4(1e4, 1e4, 0.0, 0.0); }
float envPressClock() { return 0.0; }

// The stone's grain and the grass's rank noise: the noise picture's channels (the JS's texture2D, level 0 in a vertex stage).
float4 envNoise(float2 p) { return HacsNoise(p); }

// ---- trees.js ENV_GLSL_HAZE_SPLIT: the haze once a vertex: what is left of a surface's own light, and the air's light added (world: JS axes) ----
void envHazeSplitSteps(float3 world, float grain, int steps, out float3 through_, out float3 air_)
{
    float3 cam = cameraPosition;
    float3 ray = world - cam;
    float distance_ = length(ray);
    float3 depth_ = (uEnvRayleigh.rgb + uEnvHaze.rgb * envHazeColumn(max(cam.y, 0.0), max(world.y, 0.0))) * distance_;
    through_ = exp(-depth_);
    air_ = envAirlightRising(ray / max(distance_, 1e-3), envAirShare(cam, ray, depth_.g, grain, steps), envAirRise(distance_, depth_)) * (1.0 - through_);
}

void envHazeSplit(float3 world, out float3 through_, out float3 air_)
{
    envHazeSplitSteps(world, 0.5, (int)PL_SHADE_STEPS_TREE, through_, air_);
}

// trees.js ENV_GLSL_SWAY: how a tree moves in the wind: the offset (m) of a point `up` m above its foot `base`, on a tree `tall` m high.
float3 envSway(float3 base, float tall, float up)
{
    float speed = envGust(base.xz);
    float phase = dot(base.xz, float2(0.37, 0.61));
    float rock = 1.0 + 0.4 * sin(uEnvTime * (6.2831853 * 0.31) + phase);
    float reach = PL_TREE_SWAY * speed * speed * (tall / 10.0) * rock;
    float share = up / max(tall, 0.1);
    float2 across = float2(-uEnvWind.y, uEnvWind.x) * sin(uEnvTime * (6.2831853 * 0.23) + phase * 1.7) * 0.3;
    return float3((uEnvWind.xy + across) * reach * share * share, 0.0).xzy;
}

#endif
