// The indirect blades' vertex and fragment (terrain design S1, section 2.5; PlaceBlades.cs draws them, PlaceBlades.compute grows them). The page's blade
// (src/env/grass.js ENV_GRASS_VERTEX, as Hacs/Showcase/Grass carries it): an arc of its own length, bent by the gust where it stands, its colour green to straw
// in broad patches and blade by blade, its root darker in its neighbours' shade (uRoot), lit by the sun through and the sky, and the haze worked once a
// vertex. What differs: a blade is not a ring tile's but one the compute grew where the density map lets one stand, on the Terrain's own height, as tall as
// its threshold lets it emerge, and as wide as its distance thinned its neighbours (grass.js envGrassQuality). Included by each pass of
// Places/Resources/PlaceBlades.shader after HacsUrpEnv.hlsl, HacsUrpAir.g.hlsl and HacsUrpPlants.g.hlsl (JS axes; HacsPlantsClip mirrors z for Unity).
#ifndef HACS_PLACE_BLADES_INCLUDED
#define HACS_PLACE_BLADES_INCLUDED

// One blade, as PlaceBlades.compute writes it: where it stands (Unity's world), its own numbers, how much wider than the page's finest and how far it has emerged.
struct PlaceBlade
{
    float3 at;
    float r1;
    float r2;
    float widen;
    float emerge;
    float pad;
};
StructuredBuffer<PlaceBlade> _Blades;

// x, y: the least and most a blade stands (m); z: the share of blades in flower; w: how much a blade turns to face the camera.
float4 uBlades;
// The root's share of the tip's brightness (the page's finest sward's: 0.3).
float uRoot;
// A blade's width at the root where all of them grow (m: the page's finest, 0.018).
float uWidth;
float4 uGrass, uDry, uFlowerA, uFlowerB;
// (final) a dry ground's woody scrub: rgb its grey-brown, a the share of the clumps that are it (0: none); the rest vary pale to straw clump by clump
float4 uScrub;
// (2027, Dunnottar) 1: lit by the frame's own ambient and key light, as the ground, the rock and the walls are, and not by the page's sky (a story's night has none: the moor stood in
// black lumps on lit sand, or glared once its colours were raised against it). A flash of lightning lights it with the rest.
float uSky;
// (live6) a petal's albedo against its colour's; a fully trodden blade darkened by this share
#define PL_PETAL 0.6
#define PL_TROD_DARK 0.45

// (next18) 2 while the sun wears a weather's broken cloud as its cookie (ShowcaseGobo.ApplyClouds): the blades take their cloud shadow from it, the land's, the trees'
// and the men's one shadow, not the page's own cloud field (envSunShare).
float _HacsGobo;
// (live3) the blades' light toward the sun and their gloss to the sky taken down by this share (PlaceWeatherLook.BladeCalm; unset 0: as the page's)
float _HacsBladeCalm;
// (live3) x the blades darkened at their roots by this share (their own and their neighbours' shade), y the clumps' hearts darkened by this share
float4 _HacsBladeShade;
// (final) the flowers' drifts over the near Terrain (PlaceFlowerDrifts: one field for the blades' petals and the Terrain's flower heads): the picture, and
// xy its corner (Unity x, z), zw one over its size (0: no picture, the blades' own noise)
TEXTURE2D(_HacsFlowerDrift); SAMPLER(sampler_HacsFlowerDrift);
float4 _HacsFlowerDriftSpan;
float BladeCloud(float3 world)
{
    float2 uv = mul(_MainLightWorldToLight, float4(world.x, world.y, -world.z, 1.0)).xy * 0.5 + 0.5;
    return SAMPLE_TEXTURE2D_LOD(_MainLightCookieTexture, sampler_MainLightCookieTexture, uv, 0.0).r;
}

struct appdata { float4 vertex : POSITION; uint id : SV_InstanceID; };
struct v2f
{
    float4 pos : SV_POSITION;
    float3 lit : TEXCOORD0;
    float3 base : TEXCOORD1;
    SHADOW_COORDS(2)
};

v2f BladeVert(appdata v)
{
    v2f o = (v2f)0;
    float2 aBlade = v.vertex.xy;
    PlaceBlade blade = _Blades[v.id];
    float3 cam = cameraPosition;
    float2 xz = float2(blade.at.x, -blade.at.z);
    float4 map = envMap(xz);
    float r1 = blade.r1;
    float r2 = blade.r2;
    float r3 = frac(r1 * 37.7 + r2 * 11.3);
    float snow = uEnvWet.y;
    // Rank tussocks: where the noise says so the grass stands taller and darker, a few metres of it together.
    float rank = smoothstep(PL_RANK_EDGE0, PL_RANK_EDGE1, envNoise(xz / PL_RANK_SCALE_A + 0.21).b * 0.7 + envNoise(xz / PL_RANK_SCALE_B).g * 0.3);
    // (live6: a lawn's blade (blade.pad, its height share) stands where the near map has no grass: the ground there stood bare to the camera's feet)
    float tall = lerp(uBlades.x, uBlades.y, r1) * max(map.g, blade.pad) * envInMap(xz) * blade.emerge * (1.0 - 0.45 * snow) * (1.0 + PL_RANK_TALLER * rank);
    float t = aBlade.y;

    // The wind where this blade stands: the drag on a stem goes as the square of the air's speed.
    float speed = envGust(xz);
    float push = speed * speed / PL_GRASS_FLAT_SQ;
    float bend = push / sqrt(1.0 + push * push);
    float shiver = sin(uEnvTime * (3.1 + 2.7 * r3) + r2 * 40.0) * 0.07 * min(speed * 0.35, 1.6);
    float turn = r2 * 6.2831853;
    float2 rest = float2(cos(turn), sin(turn)) * PL_GRASS_LEAN * (0.4 + r3);
    float3 bodies = envBodies(float3(xz.x, blade.at.y, xz.y));
    float2 lean = rest + uEnvWind.xy * (bend * (0.75 + 0.5 * r3) + shiver) + bodies.xy * 1.2 * (1.0 - envPressClock());
    float over = min(length(lean), 0.96);
    float4 pressed = envPress(xz + lean * tall * 0.5 + (float2(r2, r3) - 0.5) * PL_PRESS_TEXEL15);
    float laid = pressed.x < tall ? sqrt(max(1.0 - (pressed.x * pressed.x) / max(tall * tall, 1e-6), 0.0)) : 0.0;
    float trod = max(laid - over, 0.0);
    if (laid > over)
    {
        lean = length(pressed.zw) > 0.05 ? normalize(pressed.zw) + 0.35 * normalize(lean + float2(1e-4, 0.0)) : lean;
        over = min(laid, 0.995);
    }
    lean = lean / max(length(lean), 1e-4) * over;

    // The blade is an arc of its own length: its tip comes down as it goes over. Its root a little under the Terrain, as the page's is under its land.
    float3 world = float3(xz.x, blade.at.y - 0.03, xz.y);
    world.xz += lean * tall * t * t;
    world.y += tall * t * lerp(1.0, sqrt(1.0 - over * over), t);
    // Its width: across the lean, turned part way to the camera so a tuft does not vanish edge-on (more so the wider, as the page's coarser rings turn more).
    float2 toEye = normalize(cam.xz - xz + float2(1e-4, 0.0));
    float2 side = float2(-sin(turn * 1.7), cos(turn * 1.7));
    float2 facing2 = float2(-toEye.y, toEye.x);
    float face = min(0.85, uBlades.w + 0.1 * (blade.widen - 1.0));
    side = normalize(lerp(side, facing2 * sign(dot(side, facing2) + 1e-4), face));
    float width = uWidth * blade.widen * (1.0 - t * t) * (0.6 + 0.8 * r3);
    world.xz += side * aBlade.x * width * 0.5 * step(0.012, tall);

    // Colour: green to straw in broad patches and blade by blade, the root in its neighbours' shade.
    float dry = clamp(envDryAt(xz) + (r1 - 0.5) * 0.5, 0.0, 1.0);
    float3 colour = lerp(uGrass.rgb, uDry.rgb, dry * (1.0 - 0.5 * rank)) * (0.82 + 0.36 * r2) * (1.0 - PL_RANK_DARKER * rank);
    if (uScrub.a > 0.0)
    {
        // (final: clump by clump (a noise a clump or two across): some a woody grey-brown scrub, the rest bleached pale to straw, lighter and darker)
        float kind = HacsNoise(xz * 0.083 + float2(0.13, 0.77)).r, tone = HacsNoise(xz * 0.061 + float2(0.61, 0.29)).g;
        colour *= lerp(0.74, 1.06, smoothstep(0.25, 0.75, tone));
        colour = lerp(colour, dot(colour, float3(0.3, 0.6, 0.1)) * float3(1.1, 1.0, 0.8), 0.4 + 0.25 * smoothstep(0.35, 0.8, tone));
        colour = lerp(colour, uScrub.rgb * (0.8 + 0.4 * r2), smoothstep(1.0 - uScrub.a - 0.06, 1.0 - uScrub.a + 0.06, kind));
    }
    colour *= lerp(lerp(uRoot, 1.0, trod), 1.08, t);
    // (live3: the sward shaded in itself: dark low down, darker in the dense hearts of its clumps, lighter at the tips that reach the light)
    float clump = HacsNoise(xz * 0.17 + float2(0.31, 0.57)).g * 0.6 + HacsNoise(xz * 0.53 + float2(0.71, 0.13)).b * 0.4;
    colour *= lerp(1.0 - saturate(_HacsBladeShade.x), 1.0, smoothstep(0.0, 0.85, t)) * (1.0 - saturate(_HacsBladeShade.y) * smoothstep(0.4, 0.75, clump) * (1.0 - 0.6 * t));
    // (live5: the sward varied over a few metres to tens, darker and cooler in some patches, lighter and warmer in others (_HacsBladeShade.w), and its colour
    // taken toward its own grey (_HacsBladeShade.z): the near lawn stood one even, saturated green)
    if (_HacsBladeShade.w > 0.0 || _HacsBladeShade.z > 0.0)
    {
        float patch = HacsNoise(xz * 0.021 + float2(0.83, 0.29)).r * 0.55 + HacsNoise(xz * 0.075 + float2(0.19, 0.47)).g * 0.45;
        float vary = saturate(_HacsBladeShade.w);
        colour *= lerp(1.0, lerp(0.72, 1.2, smoothstep(0.25, 0.75, patch)), vary);
        colour *= lerp(float3(1.0, 1.0, 1.0), lerp(float3(0.94, 1.0, 1.1), float3(1.08, 1.02, 0.84), smoothstep(0.3, 0.7, patch)), vary);
        float grey = dot(colour, float3(0.2126, 0.7152, 0.0722));
        colour = lerp(colour, grey * float3(1.04, 1.0, 0.88), saturate(_HacsBladeShade.z));   // (toward an olive grey: a neutral one read blue under the cool shade)
    }
    float flower = step(1.0 - uBlades.z, r3) * smoothstep(0.7, 0.9, t);
    // (live4: under a calmed sward (PlaceWeatherLook.BladeCalm) the flowers stand in drifts, as a meadow's do, and a little dimmer: one on every few tips over
    // the whole field read as a white glitter)
    float drift = smoothstep(0.55, 0.72, HacsNoise(xz * 0.045 + float2(0.37, 0.11)).r);
    if (_HacsFlowerDriftSpan.z > 0.0)
    {
        // (the shared drifts: more of the tips in flower inside one, none between them)
        float2 duv = (blade.at.xz - _HacsFlowerDriftSpan.xy) * _HacsFlowerDriftSpan.zw;
        drift = SAMPLE_TEXTURE2D_LOD(_HacsFlowerDrift, sampler_HacsFlowerDrift, duv, 0.0).r * step(0.0, min(duv.x, duv.y)) * step(max(duv.x, duv.y), 1.0);
        flower = step(1.0 - min(1.0, uBlades.z * 2.5), r3) * smoothstep(0.7, 0.9, t) * drift;
    }
    else
    flower *= lerp(1.0, drift * 1.6, saturate(_HacsBladeCalm));
    // (live6: a petal's light a little under the leaf's (white and yellow at the sun's full strength went over the bloom's threshold: glowing tufts round the
    // men in the close views), and a trodden blade, laid in the trampled sward, darker in its neighbours' shade and the earth: flat-laid blades lit full by the sun
    // read as bright tufts)
    colour = lerp(colour, lerp(uFlowerA.rgb, uFlowerB.rgb, step(0.5, r1)) * (1.0 - 0.3 * saturate(_HacsBladeCalm)) * PL_PETAL, saturate(flower));
    colour *= 1.0 - PL_TROD_DARK * saturate(trod * 2.0);
    colour = lerp(colour, float3(0.92, 0.94, 0.97), snow * smoothstep(0.25, 0.8, t) * 0.85);
    colour *= 1.0 - 0.18 * uEnvWet.x;

    // Light: the field's surface leans with the blades; against the sun the leaf glows; a bent blade shows its gloss to the sky.
    float3 normal = normalize(float3(-lean.x * 0.8 * (1.0 - trod), 1.0, -lean.y * 0.8 * (1.0 - trod)));
    float3 view = normalize(world - cam);
    float facing = 0.35 + 0.65 * max(dot(normal, uEnvSunDir), 0.0);
    float calm = 1.0 - saturate(_HacsBladeCalm);
    float through = pow(max(dot(view, uEnvSunDir), 0.0), 3.0) * PL_GRASS_THROUGH * t * calm * (1.0 - saturate(flower));
    float2 cover = envCover(xz);
    float sunShare = map.b * cover.y * (_HacsGobo > 1.5 ? BladeCloud(world) : envSunShare(world));
    float3 sunLight = uEnvSunColour * (facing + through) * sunShare;
    float3 skyLight = (lerp(uEnvBounce, uEnvSkyLight, 0.55 + 0.45 * t) + uEnvSkyLight * PL_GRASS_SHEEN * over * t * calm) * cover.x * bodies.z;
    if (uSky > 0.5)
    {
        float3 upU = float3(normal.x, normal.y, -normal.z), sunU = _MainLightPosition.xyz;
        float throughU = pow(max(dot(float3(view.x, view.y, -view.z), sunU), 0.0), 3.0) * PL_GRASS_THROUGH * t;
        sunLight = _MainLightColor.rgb * (0.25 + 0.75 * max(dot(upU, sunU), 0.0) + throughU);
        skyLight = SampleSH(upU) * (0.5 + 0.55 * t) * bodies.z;
    }

    // The haze once a vertex: the lit part and the rest, so the fragment only applies the shadow.
    float distance_ = length(world - cam);
    float grain = lerp(frac(sin(dot(xz, float2(12.9898, 78.233))) * 43758.5453), 0.5, smoothstep(PL_SHADE_OWN_0, PL_SHADE_OWN_1, distance_));
    float3 through_, air_;
    envHazeSplitSteps(world, grain, (int)PL_SHADE_STEPS_GRASS, through_, air_);
    o.lit = colour * sunLight * through_;
    o.base = colour * skyLight * through_ + air_;
    o.pos = HacsPlantsClip(world);
    // A blade with no height is not drawn.
    if (tall < 0.012) o.pos = float4(2.0, 2.0, 2.0, 1.0);
    TRANSFER_SHADOW(o)
    return o;
}

v2f BladeVertUrp(appdata v) { HacsUrpAirBegin(); return BladeVert(v); }
// The sun's shadow on the lit part only (the sky's light is not shadowed): grass.js gl_FragColor = vLit * getShadowMask() + vBase.
float4 BladeFragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return float4(i.lit * SHADOW_ATTENUATION(i) + i.base, 1.0); }
float4 BladeFragDepth(v2f i) : SV_Target { return i.pos.z; }
float4 BladeFragNormals(v2f i) : SV_Target { return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }

#endif
