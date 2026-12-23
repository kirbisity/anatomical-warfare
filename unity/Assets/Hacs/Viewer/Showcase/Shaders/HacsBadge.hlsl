// A side's badge sewn on what a man wears, before and behind, by the place on him at rest (m, on a man of 1.7424 m): the mark alone, in its colour (in its field's, on cloth of the mark's own).
// Broad on a coat, smaller on a breastplate, clear of the mail that hangs over it; a third larger far off. badge: its mark (1 a cross, 2 a saltire, 3 a disc, 4 a plumb bob; 0 none), the
// mark's colour and the field's (0xRRGGBB): SignsKit.Sewn.
#ifndef HACS_BADGE_INCLUDED
#define HACS_BADGE_INCLUDED

float3 BadgeHex(float hex) { return pow(float3(floor(hex / 65536.0), floor(fmod(hex, 65536.0) / 256.0), fmod(hex, 256.0)) / 255.0, 2.2); }
float BadgeBox(float2 at, float2 half_, float soft) { float2 d = abs(at) - half_; return saturate(0.5 - max(d.x, d.y) / soft); }

float BadgeShape(float2 at, float2 size, int mark, float soft)
{
    float arm = size.x * 0.24;
    if (mark == 2)
    {
        float2 way = normalize(size);
        float2 off = float2(at.x * way.y - at.y * way.x, at.x * way.y + at.y * way.x);
        return saturate(0.5 - (min(abs(off.x), abs(off.y)) - arm) / soft) * BadgeBox(at, size, soft);
    }
    if (mark == 3) return saturate(0.5 - (length(at) - size.x * 0.7) / soft);
    if (mark == 4) return max(BadgeBox(at - float2(0.0, size.y * 0.45), float2(arm * 0.3, size.y * 0.5), soft), saturate(0.5 - (abs(at.x) + abs(at.y + size.y * 0.3) - size.x * 0.55) / soft));
    return max(BadgeBox(at, float2(arm, size.y), soft), BadgeBox(at - float2(0.0, size.y * 0.16), float2(size.x, arm), soft));
}

// The badge laid on the surface; how much of the pixel it is.
float HacsBadge(float3 rest, float3 badge, bool coat, inout HacsSurf s)
{
    float soft = max(max(fwidth(rest.y), fwidth(rest.z)), 1e-5);
    int mark = (int)(badge.x + 0.5);
    float2 at = float2(rest.z, rest.y - (coat ? 1.145 : 1.140)), size = (coat ? float2(0.088, 0.096) : float2(0.052, 0.066)) * (1.0 + 0.33 * smoothstep(0.004, 0.016, soft));
    if (mark == 0 || s.facing < 0 || abs(at.x) > 0.15 || abs(at.y) > 0.15) return 0.0;
    float3 dye = BadgeHex(badge.y);
    if (coat && distance(dye, s.albedo) < 0.12) dye = BadgeHex(badge.z);
    float worn = BadgeShape(at, size, mark, soft);
    s.albedo = half3(lerp(s.albedo, dye * (0.9 + 0.2 * HacsNoise(rest * 45.0)), worn));
    s.metallic *= half(1.0 - worn);
    s.smoothness = half(lerp(s.smoothness, 0.12, worn));
    s.coat *= half(1.0 - worn);
    s.sheen = half(max(s.sheen, 0.5 * worn));
    return coat ? 0.0 : worn;
}

#endif
