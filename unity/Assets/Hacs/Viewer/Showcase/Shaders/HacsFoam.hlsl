// Foam and breakers, shared by the sea's sheet (Water.shader _SEA) and the shore's slab (Shore.shader), so both draw one wave and one foam.
//   The sea's map (PlaceSea bakes it once from Fx.SeaMap): r the seconds a wave takes from the open sea to this point, g the floor's depth under the
//   still water (m; under 0: land), ba the travel time's rise across the ground (s/m: its way is the wave's, its length one over the wave's speed).
//   A crest is a line of one time, so crests bend round a headland and crowd on a shelf by themselves; how long ago the last one passed a point is
//   the age of the foam it left there. Nothing is simulated and nothing remembered.
//   _SeaMapAt: xy the map's centre (world x, z), z one over its size (m), w 1 when there is a map
//   _SeaClock: x the swell's clock (periods gone by: PlaceShore's), y its period now (s), z the biggest wave's height now (m), w the seconds of travel between two crests
// Every number is by eye against the owner's films of a grey sea on rock and the reference set (materials/water-interaction), unchecked.
#ifndef HACS_FOAM_INCLUDED
#define HACS_FOAM_INCLUDED

TEXTURE2D(_SeaMap);
SAMPLER(sampler_SeaMap);
float4 _SeaMapAt;
float4 _SeaClock;
// (the storm's cloud deck, HacsSkyEnv.shader: x its cover (0: none), y its shade; its mean colour is uEnvCloudDark times y. Unset, they read 0)
float4 uHacsSkyDeck;
float4 uEnvCloudDark;
float4 uHacsSkyFlash;

// a gradient noise, about -0.7..0.7: cut by a threshold it shows no cells (a value noise on a grid did: the foam lay in squares)
float2 FoamHash(float2 p)
{
    return -1.0 + 2.0 * frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453123);
}
float FoamNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = dot(FoamHash(i), f), b = dot(FoamHash(i + float2(1, 0)), f - float2(1, 0));
    float c = dot(FoamHash(i + float2(0, 1)), f - float2(0, 1)), d = dot(FoamHash(i + float2(1, 1)), f - float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}
float2 FoamTurn(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

// Foam as it lies on water or on sand: how much of the point it covers (0..1) for a fullness (0 none, 1 a closed sheet; it falls as the foam ages).
// Fresh it is dense with holes of very unlike size; as the fullness falls the holes grow and join, and what is left between them are threads that
// thin out and are torn (they stand only in parts, never a closed net), drawn out along `way`; `size` is its scale (1: holes of half a metre).
// (12-25, seen in the storm: the net of even veins read as a pattern.) By eye, unseen.
float FoamLace(float2 p, float2 way, float stretch, float t, float fullness, float size)
{
    float2 q = float2(dot(p, way) / (stretch * size), dot(p, float2(-way.y, way.x)) / size);
    float2 bend = float2(FoamNoise(q * 0.31 + float2(3.1, t * 0.05)), FoamNoise(q * 0.31 + float2(9.7, 4.4 - t * 0.04)));
    q += bend * 1.6;
    float a = FoamNoise(FoamTurn(q, 0.55) * 1.3 + float2(t * 0.06, 0.0));
    float c = FoamNoise(FoamTurn(q, -1.05) * 3.1 + float2(5.2, -t * 0.05));
    float e = FoamNoise(FoamTurn(q, 2.2) * 7.9 + float2(1.7, 0.0));
    // (the dense foam and its holes: three sizes of noise in one field, covered where it lies under a level that rises with the fullness)
    float field = FoamNoise(q * 0.7 + float2(7.3, 2.9)) * 0.75 + c * 0.35 + e * 0.18;
    float level = lerp(-0.6, 0.8, saturate(fullness));
    float dense = 1.0 - smoothstep(level - 0.07, level + 0.03, field);
    // (the threads: lines where a noise crosses nought, thinner as the foam ages and of unlike width from place to place, their edges frayed)
    float wide = 0.5 + FoamNoise(q * 0.45 + float2(2.2, 8.1));
    float thin = lerp(6.5, 2.4, saturate(fullness * 1.6)) * lerp(0.7, 1.7, saturate(wide));
    float thread = max(1.0 - abs(a) * thin, 0.8 * (1.0 - abs(c) * thin * 1.3)) + e * 0.25;
    // (torn: they stand only where a broad noise lets them, in more of the water the fuller it is)
    float torn = smoothstep(-0.1, 0.3, FoamNoise(q * 0.8 + float2(4.4, 1.9)) + (fullness - 0.45));
    float threads = smoothstep(0.4, 0.8, thread) * torn;
    return max(dense, threads) * saturate(fullness * 6.0);
}

// Each wave's share of the biggest wave's height (Fx.SeaMap.Share: the same numbers): unequal, every fourth or fifth a big one.
float SeaShare(float wave)
{
    float big = 0.5 + 0.5 * sin(wave * 1.37 + 0.4);
    big *= big;
    big *= big;
    return 0.5 + 0.22 * sin(wave * 2.4 + 1.3) + 0.45 * big;
}
// (and along its crest: where it stands tall, where it has sunk)
float SeaTall(float wave, float2 xz)
{
    return SeaShare(wave) * (0.75 + 0.9 * FoamNoise(xz * 0.021 + float2(wave * 5.3, -wave * 3.1)));
}

struct SeaWave
{
    float seen;      // 1 inside the map, 0 where there is none
    float depth;     // the floor's depth under the still water (m)
    float wave;      // the last crest that passed here (its number)
    float through;   // how long ago, as a share of a period
    float age;       // and in seconds
    float lift;      // the water's height over the still level now (m)
    float2 slope;    // its rise across the ground (m a metre: world x, z)
    float face;      // 1 at the coming crest, falling off before it
    float broken;    // the last crest had broken by here; the one before it; the coming one
    float before;
    float coming;
};

float SeaBroken(float tall, float depth)
{
    float deep = max(depth, 0.02);
    float shoal = clamp(pow(2.5 * max(tall, 0.05) / deep, 0.25), 1.0, 1.5);
    return smoothstep(0.8 * deep - 0.08, 0.8 * deep + 0.08, tall * shoal);
}
// (a crest's height here: grown as the floor rises under it; once broken a bore no higher than its water is deep)
float SeaStand(float tall, float depth, float broken)
{
    float deep = max(depth, 0.02);
    float shoal = clamp(pow(2.5 * max(tall, 0.05) / deep, 0.25), 1.0, 1.5);
    return min(tall * shoal * lerp(1.0, 0.45, broken), lerp(100.0, 0.9 * deep + 0.05, broken)) * saturate(depth / 0.3);
}

// The wave at a point of the sea (world x, z). Its long back lies behind the crest that passed, its steep face before the crest that comes.
SeaWave SeaWaveAt(float2 xz)
{
    SeaWave w;
    float2 uv = (xz - _SeaMapAt.xy) * _SeaMapAt.z + 0.5;
    float4 m = SAMPLE_TEXTURE2D_LOD(_SeaMap, sampler_SeaMap, uv, 0);
    float2 margin = min(uv, 1.0 - uv);
    w.seen = _SeaMapAt.w * smoothstep(0.0, 0.08, min(margin.x, margin.y));
    w.depth = m.g;
    float phase = _SeaClock.x - m.r / max(_SeaClock.w, 0.1);
    w.wave = floor(phase);
    w.through = phase - w.wave;
    w.age = w.through * _SeaClock.y;
    float last = _SeaClock.z * SeaTall(w.wave, xz), next = _SeaClock.z * SeaTall(w.wave + 1.0, xz), prev = _SeaClock.z * SeaTall(w.wave - 1.0, xz);
    w.broken = SeaBroken(last, w.depth) * w.seen;
    w.coming = SeaBroken(next, w.depth) * w.seen;
    w.before = SeaBroken(prev, w.depth) * w.seen;
    // (the face no narrower than some metres of water, whatever the wave's speed here: the sheet's corners stand 2 m apart)
    float slow = max(length(m.ba), 1e-3);
    float span = _SeaClock.w / slow;
    float fw = clamp(3.5 / span, 0.12, 0.3), bw = 0.25;
    float f = (1.0 - w.through) / fw, b = w.through / bw;
    float face = exp(-f * f), back = exp(-b * b);
    float standLast = SeaStand(last, w.depth, w.broken) * w.seen, standNext = SeaStand(next, w.depth, w.coming) * w.seen;
    w.face = face;
    w.lift = standLast * back + standNext * face;
    // (through falls as the travel time grows: up the face toward the sea, down the back behind the crest)
    float rise = standNext * face * 2.0 * f / fw - standLast * back * 2.0 * b / bw;
    w.slope = -m.ba * (rise / max(_SeaClock.w, 0.1));
    return w;
}

// How full of foam the water is behind a breaker, by its age: the roll closed and white at the crest and for a second or two behind it, then a
// lace whose holes open, darker lanes before the next crest; what the wave before left, thinner still. x the fullness, y the roll alone, z the
// air still in the water (milky green in the lace's holes, some seconds).
float3 SeaFoamAge(SeaWave w)
{
    float period = max(_SeaClock.y, 0.5);
    float roll = max(w.broken * exp(-w.age / 1.6), w.coming * w.face);
    float left = w.broken * (0.75 * exp(-w.age / (0.4 * period)) + 0.12);
    float older = w.before * (0.75 * exp(-(w.age + period) / (0.4 * period)) + 0.12);
    float milk = max(w.broken * exp(-w.age / (0.45 * period)), w.before * exp(-(w.age + period) / (0.45 * period)));
    return float3(max(roll, max(left, older)), roll, milk);
}

// Foam's light: the light that falls on it, as on chalk: no brighter than a pale wet stone in the same place, a little blue, never brown from a
// warm ambient. (12-25, seen in the storm: held up to the cloud deck's own brightness it glowed white in a scene as dark as night; that floor is gone.)
// Only a breaker's freshest roll comes near white: its caller gives it the last fifth.
half3 FoamLight(half3 colour, half3 light)
{
    half l = dot(light, half3(0.2126, 0.7152, 0.0722));
    half3 hue = lerp(light / max(l, 1e-3), half3(0.93, 0.98, 1.06), 0.5);
    return colour * hue * (l * 0.8);
}

// How much the sky is a storm's deck (0..1), and the deck's mean colour with its lightning.
half SeaGloom() { return saturate(uHacsSkyDeck.x); }
half3 SeaDeck() { return uEnvCloudDark.rgb * uHacsSkyDeck.y + half3(0.82, 0.88, 1.0) * (uHacsSkyFlash.w * 0.3); }
#endif
