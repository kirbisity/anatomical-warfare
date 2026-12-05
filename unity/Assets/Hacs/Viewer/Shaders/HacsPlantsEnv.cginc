// What the plants' shaders ask of the air and the land (src/env/air.js, terrain.js, press.js GLSL), under the JS's names. Slice L3 phase 1: the haze, the cloud
// shade, the near map and the press record are left NEUTRAL here (no haze, full sun, level ground at y = 0, nothing pressed); phase 2 replaces this file's
// functions with L1's HacsEnv.cginc and keeps the uniform names. Everything is in the JS's axes (right-handed): a vertex stage computes `world` in them and
// ends with HacsPlantsClip, which mirrors z for Unity; `cameraPosition` is Unity's camera with z negated.
#ifndef HACS_PLANTS_ENV_INCLUDED
#define HACS_PLANTS_ENV_INCLUDED
#include "UnityCG.cginc"
#include "HacsPlantsConst.cginc"

float uEnvTime;
float2 uEnvWind;        // the wind's push (x, z of the JS), 0..1 of the gale
float3 uEnvSunDir;      // toward the sun, JS axes
float3 uEnvSunColour;
float3 uEnvBounce;
float3 uEnvSkyLight;
float2 uEnvWet;         // x: rain's wetness; y: snow's cover
float2 uEnvLook;
float4 uEnvRayleigh;
float4 uEnvHaze;
float uEnvGale;         // how hard the gust runs (stands in for air.js envGust until L1's)

float3 HacsPlantsCamera()
{
    return float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, -_WorldSpaceCameraPos.z);
}
#define cameraPosition HacsPlantsCamera()

float4 HacsPlantsClip(float3 world)
{
    return mul(UNITY_MATRIX_VP, float4(world.x, world.y, -world.z, 1.0));
}

// air.js envGust: the wind's speed at a point (neutral: the same everywhere).
float envGust(float2 xz) { return uEnvGale; }
float envSunShare(float3 world) { return 1.0; }
float3 envSunward(float3 world) { return float3(1.0, 1.0, 1.0); }

// terrain.js envMap: r the ground's height, g how much grass it carries (0..1), b the sun reaching it past the land and the crowns, a unused (neutral).
float4 envMap(float2 xz) { return float4(0.0, 1.0, 1.0, 0.0); }
float envInMap(float2 xz) { return 1.0; }
float2 envCover(float2 xz) { return float2(1.0, 1.0); }
float3 envBodies(float3 world) { return float3(0.0, 0.0, 1.0); }
float envDryAt(float2 xz) { return 0.0; }
float4 envPress(float2 xz) { return float4(1e4, 1e4, 0.0, 0.0); }
float uEnvPressClockW;
// The stone's grain and the grass's rank noise (terrain.js uEnvNoise): neutral is a value hash.
float envNoiseHash(float2 p) { return frac(sin(dot(floor(p), float2(12.9898, 78.233))) * 43758.5453); }
float4 envNoise(float2 p) { return float4(envNoiseHash(p), envNoiseHash(p + 17.0), envNoiseHash(p + 31.0), envNoiseHash(p + 53.0)); }

// The haze once a vertex (trees.js ENV_GLSL_HAZE_SPLIT): neutral, the surface's own light all through and no air's light.
void envHazeSplit(float3 world, out float3 through_, out float3 air_)
{
    through_ = float3(1.0, 1.0, 1.0);
    air_ = float3(0.0, 0.0, 0.0);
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
