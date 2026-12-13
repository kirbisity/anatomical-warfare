// The hair cards' strands and light (lane hair), shared by Hacs/Hair's two passes: the built-in pipeline's surface shader and the URP pass. Plain HLSL:
// no pipeline's library is named here, so a Shader Graph custom function node can call these too.
// Kinds (uv1.y): 0 a shell layer (straight), 1 a shell layer (curls), 2 a card, 3 a wavy card, 4 a plait's tube, 5 solid colour (a tie, a ribbon),
// 6 a knot or a tail (dense wound hair), 7 a beard's shell layer.
#ifndef HACS_HAIR_STRANDS_INCLUDED
#define HACS_HAIR_STRANDS_INCLUDED

float hhHash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

float hhNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hhHash(i), hhHash(i + float2(1, 0)), f.x), lerp(hhHash(i + float2(0, 1)), hhHash(i + float2(1, 1)), f.x), f.y);
}

float hhStep(float a, float b, float x)
{
    float t = saturate((x - a) / (b - a));
    return t * t * (3.0 - 2.0 * t);
}

// The painted scalp's cover (Hacs/Face faceScalp, without its hair-by-hair dither), so the cap's edge is the painted hairline's.
float HairScalpCover(float2 uv, float hairline, float temple, float sideburn, float nape, float crownBare, float seed)
{
    float du = abs(uv.x - 0.5);
    float row = 1.0 - uv.y;
    float front = hairline + temple * hhStep(0.03, 0.1, du) * (1.0 - hhStep(0.12, 0.16, du));
    float side = lerp(front, sideburn, pow(hhStep(0.115, 0.235, du), 1.7));
    float hairEdge = lerp(side, nape, hhStep(0.24, 0.32, du));
    hairEdge += (hhNoise(float2(uv.x * 140.0, seed)) - 0.5) * 0.022 + (hhNoise(float2(uv.x * 600.0, seed + 7.0)) - 0.5) * 0.008 + (hhNoise(float2(uv.x * 34.0, seed + 3.0)) - 0.5) * 0.026;
    hairEdge += (hhNoise(float2(uv.x * 420.0, row * 210.0 + seed)) - 0.5) * 0.02;
    float fade = 0.085 * hhStep(0.26, 0.34, du);
    float edge = hhStep(hairEdge + 0.02, hairEdge - 0.034 - fade, row);
    float ear = hhStep(1.0, 0.6, length(float2((du - 0.258) / 0.035, (row - 0.48) / 0.09)));
    float crown = 1.0 - crownBare * hhStep(0.16, 0.0, row);
    return edge * (1.0 - ear) * crown;
}

// Antialiased: 1 inside a strand of half-width `w` (of its cell), 0 outside, over the pixel's footprint.
float hhStrand(float x, float w)
{
    float d = abs(x - 0.5) * 2.0;
    float fw = max(fwidth(x) * 2.0, 1e-4);
    return saturate((w - d) / fw + 0.5);
}

// What of a hair fragment shows (alpha), how far along its strand it is (0 root, 1 tip), its strand's own number (0..1), and its shade (cavities).
void HairStrands(float2 uv, float2 uv2, float4 col, float scalpCover, float seed, out float alpha, out float along, out float strand, out float shade)
{
    float kind = uv2.y;
    alpha = 1.0; along = 0.5; strand = 0.5; shade = 1.0;
    if (kind < 1.5 || kind > 6.5)
    {
        // a shell layer: strands in cells laid along the comb, each standing out its own height
        float layer = uv2.x;
        float beard = step(6.5, kind);
        float cover = beard > 0.5 ? col.a : col.a * scalpCover;
        float2 comb = col.gb * 2.0 - 1.0;
        comb = dot(comb, comb) > 1e-4 ? normalize(comb) : float2(0, -1);
        float2 p = uv * float2(1400.0, 700.0) * lerp(0.55, 1.0, beard);
        float across = dot(p, float2(-comb.y, comb.x));
        float run = dot(p, comb);
        along = layer;
        if (kind > 0.5 && kind < 1.5)
        {
            // curls and coils: clumps that stand out by a noise, not strands in rows
            float n = hhNoise(p * 0.11 + seed) * 0.65 + hhNoise(p * 0.37 + seed * 2.0) * 0.35;
            float reach = (0.25 + 1.0 * n) * cover;
            alpha = saturate((reach - layer) * 6.0);
            strand = hhHash(floor(p * 0.11));
            shade = lerp(0.65, 1.0, n);
        }
        else
        {
            float column = floor(across * 0.9);
            float x = frac(across * 0.9);
            float h0 = hhHash(float2(column, seed));
            float segment = floor(run / 9.0 + h0 * 7.0);
            float h = hhHash(float2(column * 1.37 + segment, segment * 0.71 + seed));
            float reach = lerp(0.3, 1.05, h) * saturate(cover * 1.2);
            float width = lerp(0.95, 0.35, layer);
            alpha = saturate((reach - layer) * 8.0) * hhStrand(x, width);
            strand = h;
            shade = lerp(0.8, 1.0, h);
        }
        // the innermost layer closes over the scalp where hair stands thick
        if (layer < 0.2) alpha = max(alpha, hhStep(0.25, 0.6, cover));
    }
    else if (kind < 3.5)
    {
        // a card: strands across it, each ending at its own length (a blunt cut's within a few hundredths)
        float ragged = uv2.x;
        float strands = 16.0;
        float u = uv.x;
        if (kind > 2.5) u += sin(uv.y * 17.0 + hhHash(float2(floor(uv.x * 4.0), seed)) * 6.28) * 0.035;
        float column = floor(u * strands);
        float x = frac(u * strands);
        float h = hhHash(float2(column, seed + 3.1));
        float tip = 1.0 - ragged * h - 0.02;
        float edge = abs(uv.x - 0.5) * 2.0;
        float keep = step(hhHash(float2(column, seed + 9.7)) * 0.9, 1.0 - edge * edge);
        alpha = keep * hhStrand(x, lerp(0.98, 0.55, uv.y)) * saturate((tip - uv.y) * 40.0);
        along = uv.y;
        strand = h;
        shade = col.r * lerp(0.82, 1.0, hhHash(float2(column, seed + 1.3)));
    }
    else if (kind < 4.5)
    {
        // a plait: three strands crossing, each a lobe, the grooves between them dark
        float lobe = frac(uv.y * 8.0);
        float twist = frac(uv.x * 3.0 + (frac(uv.y * 4.0) < 0.5 ? lobe : -lobe) * 0.5);
        float groove = abs(twist - 0.5) * 2.0;
        shade = lerp(1.0, 0.45, pow(groove, 3.0)) * lerp(0.88, 1.0, hhNoise(uv * float2(60.0, 300.0)));
        along = uv2.x;
        strand = hhHash(floor(uv * float2(30.0, 1.0)));
    }
    else if (kind < 5.5)
    {
        alpha = 1.0;
        shade = col.r;
        strand = 0.5;
    }
    else
    {
        // wound hair: fine strands along the turns
        float x = uv.x * 70.0;
        strand = hhHash(float2(floor(x), seed));
        shade = col.r * lerp(0.75, 1.05, strand) * lerp(0.9, 1.0, hhNoise(float2(x, uv.y * 8.0)));
        along = 0.5;
    }
}

// Where the strand highlights fall: a plait's and a knot's strands cross the mass's axis, so only the lobes' crests catch them; elsewhere everywhere.
float HairSpecMask(float kind, float shade)
{
    return kind > 3.5 && kind < 6.5 && (kind < 4.5 || kind > 5.5) ? pow(saturate(shade), 4.0) * 0.6 : (kind > 4.5 && kind < 5.5 ? 0.3 : 1.0);
}

// The hair's colour: the man's, a strand's own tone, grey hair by hair (salt and pepper) with age, darker at the root.
float3 HairAlbedo(float3 hair, float3 grey, float greyShare, float strand, float along, float shade, float kind, float3 vertexColour)
{
    if (kind > 4.5 && kind < 5.5) return vertexColour;
    float isGrey = step(hhHash(float2(strand * 91.7, 3.3)), greyShare - 1e-4);
    float3 c = lerp(hair, grey, isGrey) * lerp(0.85, 1.15, frac(strand * 7.31));
    c *= lerp(0.8, 1.06, saturate(along));
    return c * shade;
}

// Light on hair: a wrapped diffuse (light passes into a mass of hair) and two strand highlights along the hair's direction (Kajiya-Kay, as Scheuermann
// split it): a white one shifted toward the tip and a broader one in the hair's own colour toward the root. N the mass's outward normal, T the strand.
float3 HairShade(float3 albedo, float3 N, float3 T, float3 L, float3 V, float3 lightColour, float3 ambient, float occlusion, float shift, float spec1, float spec2, float specMask)
{
    float nl = dot(N, L);
    float wrap = saturate((nl + 0.45) / 1.45);
    float3 H = normalize(L + V);
    float3 t1 = normalize(T + N * (0.1 + shift));
    float3 t2 = normalize(T + N * (-0.12 + shift));
    float th1 = dot(t1, H), th2 = dot(t2, H);
    float s1 = pow(sqrt(saturate(1.0 - th1 * th1)), 110.0) * hhStep(-1.0, 0.0, th1);
    float s2 = pow(sqrt(saturate(1.0 - th2 * th2)), 36.0) * hhStep(-1.0, 0.0, th2);
    float3 spec = (s1 * spec1 + s2 * spec2 * saturate(albedo * 3.0 + 0.1)) * lightColour * saturate(nl * 0.6 + 0.5) * specMask;
    return (albedo * (lightColour * wrap + ambient) + spec) * occlusion;
}

#endif
