// Hacs/Showcase open air: the parity air library (HacsEnv.cginc, slice L1) with the showcase's light and shadows (slice F1).
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.
// The open air's shader library (slice L1; the contract the other look slices build on): src/env/air.js ENV_GLSL, post.js ENV_GLSL_FILM, written as HLSL
// over the same uniforms by the same names, set by Hacs.Viewer.Env.EnvGlobals. Built-in render pipeline, but nothing here is a surface shader's:
// the functions are pure math over the uniforms, so a URP port includes this file as it is (only UnityCG.cginc's _WorldSpaceCameraPos is the pipeline's).
//
// SPACES. The uniforms hold the JS world's values (x right, y up, z toward the viewer: Unity's z mirrored), as the JS shaders read them. A function that
// takes a *position* takes a UNITY world position (HacsJs mirrors it); a function that takes a *direction* named `dir` takes a JS-space unit vector
// (HacsDirJs mirrors a Unity one). So a shader of the viewer writes `envHazeGrain(colour, _WorldSpaceCameraPos, worldPos, 0.5)` and
// `envSky(HacsDirJs(viewDir))`. The near map and its cover (uEnvMap, uEnvCover) are laid out in JS x and z.
//
// WHAT IS HERE   envSky, envAirlight(Rising), envHaze(Grain), envCloud*, envSunShare, envAirSun, envAirShare, envGust, envFilm, envSplit, the SH probe
// (HacsProbeIrradiance), and the shared uniforms. The look's surface-shader glue is HacsEnvLit.cginc.
// LEFT OUT   the place's own sun map (uEnvPlaceSun: a place that draws itself and casts its own shadows: no pilot place does), the wet and snow layers
// of envDress (no pilot weather has them), the leaf, grass and ground shaders (other slices').
#ifndef HACS_ENV_INCLUDED
#define HACS_ENV_INCLUDED

#include "Assets/Hacs/Viewer/Shaders/HacsEnvConfig.g.cginc"

// ---- the shared uniforms (air.js ENV_UNIFORMS), set globally ----------------------------------------------------------------------------
float uEnvTime;
TEXTURE2D(uEnvNoise); SAMPLER(sampleruEnvNoise);       // 256 x 256 RGBA, repeating, mip-mapped: noise.js envNoiseValues
TEXTURE2D(uEnvSky); SAMPLER(sampleruEnvSky);         // 64 x 32 RGBA, clamped, bilinear: air.js envAirState's table
static float3 uEnvSunDir;  // (the showcase's: HacsUrpAirBegin)
static float3 uEnvSunColour;  // (the showcase's: HacsUrpAirBegin)
static float3 uEnvSkyLight;  // (the showcase's: HacsUrpAirBegin)
static float3 uEnvBounce;  // (the showcase's: HacsUrpAirBegin)
float4 uEnvHaze;           // xyz extinction per metre at the ground by colour; w 1 / haze height
float4 uEnvRayleigh;       // xyz the clear air's per metre; w the haze's for green light
float4 uEnvWind;           // x, y the wind's unit way (x, z); z its speed; w gustiness
float2 uEnvWindTravel;
float4 uEnvCloud;          // x cover; y shadow strength on the land; z 1 / the sheet's scale; w the sheet's height
float2 uEnvCloudTravel;
float4 uEnvCloudForm;      // x small lumps' share; y how far in a base is dark; z the edge's width; w the share of the beam the haze has strewn
float3 uEnvCloudLit;
float3 uEnvCloudDark;
float uEnvLid;             // the closed sky's share (EnvAir.LidOf): the sun's beam behind the cloud
float2 uEnvWet;
float3 uEnvGlare;
float uEnvDry;
float2 uEnvLook;
float uEnvOn;              // 1 while an open-air place is shown
float uEnvFall;
TEXTURE2D(uEnvMap); SAMPLER(sampleruEnvMap);         // the near map: RGBAHalf 512 x 512 (r height m, g grass share, b sun share past the hills, a bareness); neutral until a slice sets it
TEXTURE2D(uEnvCover); SAMPLER(sampleruEnvCover);       // RG8 512 x 512 cover (what stands over the ground); neutral until set
float4 uEnvShade;
float2 uEnvShadeSway;
float uEnvExposure;
float uEnvMirrorShot;
float4 uEnvNight;
float4 uEnvMoon;
float4 uEnvBodies[20];     // what stands on the ground nearest the camera, as spheres (xyz centre, w radius)
float4 uEnvBodiesAt;

// the look's own (HacsEnvLit.cginc reads them)
#ifndef HACS_LOOK_GLOBAL
#define HACS_LOOK_GLOBAL
float uHacsLook;
#endif
float4 uHacsSH[9];         // the light probe's nine coefficients (rgb), the JS's own basis; w unused
float uHacsProbe;          // the probe's intensity

// ---- space ------------------------------------------------------------------------------------------------------------------------------
float3 HacsJs(float3 unityPosition) { return float3(unityPosition.x, unityPosition.y, -unityPosition.z); }
float3 HacsDirJs(float3 unityDirection) { return float3(unityDirection.x, unityDirection.y, -unityDirection.z); }
float3 HacsDirUnity(float3 jsDirection) { return float3(jsDirection.x, jsDirection.y, -jsDirection.z); }

// GLSL's smoothstep with its edges either way round (the sun's disc and the stars use the reversed form)
float HacsSmooth(float a, float b, float x)
{
    float t = saturate((x - a) / (b - a));
    return t * t * (3.0 - 2.0 * t);
}

// ---- the noise picture, read as a shader reads it ---------------------------------------------------------------------------------------
// Level 0 (a loop or a vertex cannot ask for derivatives); the sky sets these two to the sheet's own, and the sheet's reads then take their level from them.
static float2 gHacsGradX = float2(0, 0);
static float2 gHacsGradY = float2(0, 0);

float4 HacsNoise(float2 uv) { return tex2Dlod(uEnvNoise, float4(uv, 0, 0)); }
float4 HacsNoiseSheet(float2 sheet, float scale, float2 offset)
{
    return tex2Dgrad(uEnvNoise, sheet * scale + offset, gHacsGradX * scale, gHacsGradY * scale);
}

float4 _HacsAirTone;
float3 HacsUrpAirTone(float3 dir, float3 sun)
{
    // (all round, toward the sun too: there the air is white where the sun reaches it, which is the volumetric light's to add, so the crowns' shadows cut it)
    return lerp(float3(1.0, 1.0, 1.0), _HacsAirTone.rgb, _HacsAirTone.a);
}

// ---- the sky ----------------------------------------------------------------------------------------------------------------------------
float3 envSky(float3 dir)
{
    float2 level = normalize(dir.xz + float2(1e-5, 0.0));
    float across = acos(clamp(dot(level, normalize(uEnvSunDir.xz)), -1.0, 1.0)) / 3.14159265;
    return tex2Dlod(uEnvSky, float4(across, sqrt(saturate(dir.y)), 0, 0)).rgb * HACS_SKY_MOST * uEnvNight.rgb;
}

// (12-26, the owner: "even in sunny weather a white, light blueish fog at a far distance") The air's own colour led toward a white-blue of the same light, all of it away
// from the sun and none within some 15 degrees of it: rgb that colour (its luma 1), a how far. 0, unset: the page's. The land's haze and the sky dome's both read it.
float4 uHacsAirCool;
float3 envAirCool(float3 sky, float3 dir)
{
    float away = 1.0 - HacsSmooth(0.5, 0.966, dot(normalize(dir), uEnvSunDir));
    return lerp(sky, dot(sky, float3(0.2126, 0.7152, 0.0722)) * uHacsAirCool.rgb, uHacsAirCool.a * away);
}

// The air's light into a sight line, share of the sun on the air along it (envAirShare).
float3 envAirlightRising(float3 dir, float share, float3 rise)
{
    float3 sun = uEnvSunDir;
    float level = dot(normalize(dir.xz + float2(1e-5, 0.0)), sun.xz);
    float lobe = pow((HACS_HAZE_G_NUM - HACS_HAZE_G_TWO * level) / (HACS_HAZE_G_NUM - HACS_HAZE_G_TWO * dot(normalize(dir), sun)), 1.5);
    // (12-20: the forward glow is the sun's beam scattered on through the haze: under a closed sky the beam is behind the cloud and there is none. Its whole
    // 0.45 under Sanyuanli's rain round a sun 58 degrees up tripled the dome's light from above (0.40 to 1.20) and the probe's fill (up 1.98), and the meter stopped
    // the frame down two stops: a slate-navy sky over a lurid green field)
    float aureole = HACS_AUREOLE * (1.0 - saturate(uEnvLid));
    float fore = aureole * max(lobe - 1.0, 0.0);
    float once = (uEnvShade.x + fore) / (1.0 + fore);
    float3 glare = uEnvSunColour * uEnvGlare.x * lerp(pow(max(dot(normalize(dir), sun), 0.0), uEnvGlare.y), 1.0, uEnvGlare.z);
    float3 sky = envAirCool(lerp(envSky(float3(dir.x, 0.0, dir.z)), envSky(dir), rise), dir);
    return sky * HacsUrpAirTone(dir, sun) * (1.0 + aureole * (lobe - 1.0)) * (1.0 - once * (1.0 - share)) + glare * share;
}

float3 envAirlightIn(float3 dir, float share) { return envAirlightRising(dir, share, float3(0, 0, 0)); }

// The clear air's share of a line's depth, from the line's length (m) and its depth.
float3 envAirRise(float distance_, float3 depth)
{
    return clamp(uEnvRayleigh.rgb * distance_ / max(depth, float3(1e-6, 1e-6, 1e-6)), 0.0, 1.0);
}

float3 envAirlight(float3 dir) { return envAirlightIn(dir, 1.0); }

// The haze's density falls off with height as exp(-y / H); along a straight sight line that integrates exactly.
float envHazeColumn(float fromY, float toY)
{
    float a = fromY * uEnvHaze.w;
    float b = toY * uEnvHaze.w;
    float d = b - a;
    return abs(d) < 1e-3 ? exp(-a) : (exp(-a) - exp(-b)) / d;
}

// ---- the cloud sheet --------------------------------------------------------------------------------------------------------------------
float envCloudBroad(float2 sheet)
{
    float lumps = HacsNoiseSheet(sheet, 0.125, float2(0, 0)).b;
    float2 turned = float2(0.8 * sheet.x - 0.6 * sheet.y, 0.6 * sheet.x + 0.8 * sheet.y);
    float fields = tex2Dlod(uEnvNoise, float4(turned * 0.0291 + float2(0.21, 0.63), 0, 0)).r;
    return lumps + (fields - 0.5) * HACS_CLOUD_FIELDS;
}

// How far inside a cloud a sheet point is: below 0 clear sky, 0 the cloud's edge, about 0.3 its thick middle.
float envCloudDepth(float2 sheet)
{
    float broad = envCloudBroad(sheet);
    float fine = HacsNoiseSheet(sheet, 0.53, float2(0.37, 0.11) + broad * 0.12).a;
    return broad * 0.68 + (0.16 + (fine - 0.5) * uEnvCloudForm.x) - lerp(0.74, 0.26, uEnvCloud.x);
}

float envCloud(float2 sheet)
{
    return HacsSmooth(-0.07 * uEnvCloudForm.z, 0.11 * uEnvCloudForm.z, envCloudDepth(sheet));
}

// The sheet point straight up the sun's ray from a point on the land (world: JS space).
float2 envCloudOver(float3 world)
{
    float2 slant = uEnvSunDir.xz / max(uEnvSunDir.y, 0.12);
    return (world.xz + slant * (uEnvCloud.w - world.y)) * uEnvCloud.z - uEnvCloudTravel;
}

float envSunShare(float3 world)
{
    if (uEnvCloud.y <= 0.0) return 1.0;
    float2 sheet = envCloudOver(world);
    float broad = envCloudBroad(sheet);
    float edge = lerp(0.74, 0.26, uEnvCloud.x);
    return 1.0 - uEnvCloud.y * HacsSmooth(edge - 0.12, edge + 0.16, broad * 0.68 + 0.16);
}

// ---- shade in the air (what stands sunward of a point) ----------------------------------------------------------------------------------------
float4 envCoverRead(float2 at, float level) { return tex2Dlod(uEnvCover, float4(at, 0, level)); }

float envPastCrowns(float deep)
{
    return 1.0 - min(deep * 2.5, 1.0) * HacsSmooth(0.3, 0.72, 0.5 + (deep - 0.5) * 0.62);
}

float envBoughs(float2 xz)
{
    return tex2Dlod(uEnvNoise, float4(xz / HACS_BOUGHS_A + float2(0.13, 0.57), 0, 0)).g * 0.65 + tex2Dlod(uEnvNoise, float4(xz / HACS_BOUGHS_B + float2(0.71, 0.29), 0, 0)).a * 0.35;
}

// point: JS space.
float3 envSunwardOver(float3 pt, float spread)
{
    float2 at = pt.xz / HACS_MAP_SPAN + 0.5;
    float2 out_ = abs(at - 0.5);
    if (max(out_.x, out_.y) > 0.49) return float3(1.0, 1.0, 1.0);
    float4 land = tex2Dlod(uEnvMap, float4(at, 0, 0));
    float above = max(pt.y - land.r, 0.0);
    float level = length(uEnvSunDir.xz);
    float2 lean = uEnvSunDir.xz / max(level, 1e-4) * min(HACS_SLANT_MOST, level / max(uEnvSunDir.y, 1e-3));
    float2 foot = pt.xz - lean * above + uEnvShadeSway;
    float4 over = envCoverRead(foot / HACS_MAP_SPAN + 0.5, spread);
    float open = HacsSmooth(uEnvShade.y, uEnvShade.z, above);
    float deep = over.g * (1.0 - open);
    float crowns = envPastCrowns(deep);
    if (deep > 0.004 && spread < HACS_BOUGH_SPREAD_HI)
    {
        float least = 0.5 + (deep - 0.5) * 0.62;
        float gaps = 1.0 - min(deep * 2.5, 1.0) * (1.0 - HacsSmooth(least - 0.06, least + 0.08, envBoughs(foot)));
        crowns = lerp(gaps, crowns, HacsSmooth(HACS_BOUGH_SPREAD_LO, HACS_BOUGH_SPREAD_HI, spread));
    }
    float clear = HacsSmooth(over.a * HACS_REACH_MOST, over.a * HACS_REACH_MOST + HACS_REACH_SOFT, above);
    return float3(crowns, lerp(over.b, 1.0, max(open, clear)), land.b);
}

float3 envSunward(float3 pt) { return envSunwardOver(pt, 0.0); }

// The share of the sun on a pt in the air seen from eye (JS space): the cloud over it and what stands sunward of it. (A place's own sun map is left out.)
float envAirSunOver(float3 pt, float3 eye, float spread)
{
    if (pt.y >= uEnvCloud.w) return 1.0;
    float3 past = envSunwardOver(pt, spread);
    return envSunShare(lerp(pt, eye, uEnvCloudForm.w)) * past.x * past.y * past.z;
}

float envAirSun(float3 pt) { return envAirSunOver(pt, pt, 0.0); }

// The mean share of the sun on the air along a sight line (JS space: from, ray), depth what the haze takes over it.
float envAirWalk(float3 from, float3 ray, float depth, float grain, int steps)
{
    float gone = 1.0 - exp(-depth);
    float low = max(from.y, 0.0) * uEnvHaze.w;
    float high = max(from.y + ray.y, 0.0) * uEnvHaze.w;
    float lowThin = exp(-low);
    float highThin = exp(-high);
    int count = gone < HACS_SHADE_FROM ? 1 : steps;
    float level = length(uEnvSunDir.xz);
    float2 lean = uEnvSunDir.xz / max(level, 1e-4) * min(HACS_SLANT_MOST, level / max(uEnvSunDir.y, 1e-3));
    float crossed = length(ray.xz - lean * ray.y) / float(count) * HACS_SHADE_CROSSED;
    float sum = 0.0;
    [loop] for (int i = 0; i < (int)HACS_WALK_MAX; i++)
    {
        if (i >= count) break;
        float u = (float(i) + grain) / float(count);
        float along = depth > 1e-3 ? -log(1.0 - u * gone) / depth : u;
        if (abs(high - low) > 1e-3) along = (-log(max(lerp(lowThin, highThin, along), 1e-6)) - low) / (high - low);
        float stretch = depth > 1e-3 ? gone / (depth * max(1.0 - u * gone, 1e-3)) : 1.0;
        sum += envAirSunOver(from + ray * along, from, log2(max(crossed * stretch, 1.0)));
    }
    return sum / float(count);
}

float envAirShare(float3 from, float3 ray, float depth, float grain, int steps)
{
    if (uEnvShade.w >= 0.0) return uEnvShade.w;
    return envAirWalk(from, ray, depth, grain, steps);
}

float envGrain(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

// ---- the haze every material takes ----------------------------------------------------------------------------------------------------------------
// from, to: UNITY world positions (the eye and the point).
float3 envHazeWalk(float3 colour, float3 fromU, float3 toU, float grain, int steps)
{
    float3 from = HacsJs(fromU);
    float3 to = HacsJs(toU);
    float3 ray = to - from;
    float distance_ = length(ray);
    float3 depth = (uEnvRayleigh.rgb + uEnvHaze.rgb * envHazeColumn(max(from.y, 0.0), max(to.y, 0.0))) * distance_;
    float3 through = exp(-depth);
    float share = envAirShare(from, ray, depth.g, grain, steps);
    return colour * through + envAirlightRising(ray / max(distance_, 1e-3), share, envAirRise(distance_, depth)) * (1.0 - through);
}

float3 envHazeGrain(float3 colour, float3 from, float3 to, float grain) { return envHazeWalk(colour, from, to, grain, (int)HACS_SHADE_STEPS); }
float3 envHaze(float3 colour, float3 from, float3 to) { return envHazeWalk(colour, from, to, 0.5, (int)HACS_SHADE_STEPS_HALF); }

// What an additive pass (a second light) keeps of its light through the haze: the share the haze does not take.
float3 envHazeThrough(float3 fromU, float3 toU)
{
    float3 from = HacsJs(fromU);
    float3 to = HacsJs(toU);
    float distance_ = length(to - from);
    float3 depth = (uEnvRayleigh.rgb + uEnvHaze.rgb * envHazeColumn(max(from.y, 0.0), max(to.y, 0.0))) * distance_;
    return exp(-depth);
}

// The wind's local speed at a point on the ground (xz in JS space).
float envGust(float2 xz)
{
    float2 way = uEnvWind.xy;
    float2 p = xz - uEnvWindTravel;
    float2 q = float2(dot(p, way), dot(p, float2(-way.y, way.x)) / HACS_WIND_ACROSS);
    float front = HacsNoise(q / (HACS_WIND_LONG * 16.0)).r;
    float paw = HacsNoise(q / (HACS_WIND_SHORT * 16.0) + float2(0.31, 0.67)).g;
    float pattern = front * 0.65 + paw * 0.35;
    return uEnvWind.z * max(0.0, 1.0 + HACS_WIND_DEPTH * uEnvWind.w * (pattern - 0.5) * 2.0);
}

// ---- the film (post.js ENV_GLSL_FILM) ---------------------------------------------------------------------------------------------------------------
// tone: y contrast, z sigma, w gain; grade: x saturation, y warmth.
float3 envFilm(float3 light, float4 tone, float2 grade)
{
    light *= float3(1.0 + grade.y, 1.0, 1.0 - grade.y);
    light = max(lerp(dot(light, float3(0.2126, 0.7152, 0.0722)).xxx, light, grade.x), 0.0);
    float3 p = pow(light, tone.y);
    return pow(tone.w * p / (p + tone.z), 0.4545);
}

// The grade's split: the lights toward the sun's amber, the darks toward the sky's blue.
float3 envSplit(float3 c, float split)
{
    return c * (1.0 + split * (dot(c, float3(0.2126, 0.7152, 0.0722)) - 0.5) * float3(1.0, 0.1, -1.0));
}

// ---- the light probe (three's LightProbe: shGetIrradianceAt, the normal in JS space) ------------------------------------------------------------------------------
// n: a UNITY world normal. The coefficients are the JS's (probeLiteProject: basis y, z, x), so the light is the page's, not Unity's SH convention.
float3 HacsProbeIrradiance(float3 nUnity)
{
    float3 n = HacsDirJs(nUnity);
    float x = n.x, y = n.y, z = n.z;
    float3 result = uHacsSH[0].rgb * 0.886227;
    result += uHacsSH[1].rgb * 2.0 * 0.511664 * y;
    result += uHacsSH[2].rgb * 2.0 * 0.511664 * z;
    result += uHacsSH[3].rgb * 2.0 * 0.511664 * x;
    result += uHacsSH[4].rgb * 2.0 * 0.429043 * x * y;
    result += uHacsSH[5].rgb * 2.0 * 0.429043 * y * z;
    result += uHacsSH[6].rgb * (0.743125 * z * z - 0.247708);
    result += uHacsSH[7].rgb * 2.0 * 0.429043 * x * z;
    result += uHacsSH[8].rgb * 0.429043 * (x * x - y * y);
    return result * uHacsProbe;
}

// ---- the showcase's side (written by showcase-shaders.mjs) -------------------------------------------------------------------------------------
// The light the parity text reads is the showcase's: its sun (URP's main light, the JS's axes) and its ambient's sky above and ground below.
void HacsUrpAirBegin()
{
    Light sun = GetMainLight();
    uEnvSunDir = HacsDirJs(sun.direction);
    uEnvSunColour = sun.color;
    uEnvSkyLight = max(SampleSH(float3(0, 1, 0)), 0);
    uEnvBounce = max(SampleSH(float3(0, -1, 0)), 0);
}

// The sun's shadow is URP's (its cascades and soft filter), read where the fragment is: SHADOW_COORDS keeps the vertex's world position (Unity's axes), from its clip.
float3 HacsUrpWorldFromClip(float4 clip) { float4 w = mul(UNITY_MATRIX_I_VP, clip); return w.xyz / w.w; }
half HacsUrpShadow(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return MainLightShadow(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1), _MainLightOcclusionProbes);
#else
    return 1;
#endif
}
#define SHADOW_COORDS(n) float3 hacsShadowWS : TEXCOORD##n;
#define TRANSFER_SHADOW(o) o.hacsShadowWS = HacsUrpWorldFromClip(o.pos);
#define SHADOW_ATTENUATION(i) HacsUrpShadow(i.hacsShadowWS)
#define UNITY_LIGHT_ATTENUATION(name, i, world) float name = HacsUrpShadow(i.hacsShadowWS)

#endif
