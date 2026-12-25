// A horse's plate bard close by (HorseTackRenderer sets _Bard on its field plates; 0 on everything else). The baked breast and crupper are each one smooth sheet with a fine pattern on it: a low
// sun's sky lay on them in one flat pale patch, like cloth. Real ones are several plates riveted over each other, each beaten out a little, its lower edge turned (the full bards in the Met, about
// 1500 to 1520). So here, by the point on the horse (withers' own metres: y up, x to his head, z across), and no triangle more: borders all round at a few heights, a bulge to each plate, the turned
// edge and the shadow under it, a row of rivets along it, and long flutes spreading from the croup and from the breast. The neck's and the head's plates are made in their own frames, lower, and are
// lames already: left as they are.
#ifndef HACS_BARD_INCLUDED
#define HACS_BARD_INCLUDED
float _Bard;

static const float HacsBardAt[6] = { 0.875, 0.970, 1.065, 1.185, 1.315, 1.62 };

// The relief at a place (m), and how deep in a seam's shadow it is; `pixel` the width of one there (m).
float HacsBardRelief(float3 p, float pixel, out float seam)
{
    float low = HacsBardAt[0], high = HacsBardAt[1];
    for (int k = 1; k < 5; k++) if (p.y > HacsBardAt[k]) { low = HacsBardAt[k]; high = HacsBardAt[k + 1]; }
    float wide = high - low, up = clamp(p.y - low, 0.0, wide), f = up / wide;
    float fine = saturate(2.0 - pixel / 0.0045), broad = saturate(2.0 - pixel / 0.025);
    float middle = p.x < 0.1 ? -0.34 : 0.62;                                       // (what the flutes spread from: the croup, the breast)
    float round_ = atan2(p.z, p.x < 0.1 ? middle - p.x : p.x - middle);
    float h = (0.0062 * 4.0 * f * (1.0 - f) + 0.0030 * (1.0 - f)) * broad;            // (beaten out, and lying over the plate below)
    float turned = (up - 0.0065) / 0.0040;
    h += 0.0024 * exp(-turned * turned) * fine;                    // (its lower edge turned)
    float flute = 0.5 + 0.5 * cos(round_ * 18.0);
    h += 0.0022 * flute * flute * broad * smoothstep(1.065, 1.10, p.y) * (1.0 - smoothstep(1.36, 1.44, p.y));
    float along = round_ * 0.36 / 0.085, row = frac(along) - 0.5;
    float2 off = float2(row * 0.085, up - 0.024);
    h += 0.0024 * saturate(1.0 - dot(off, off) / (0.0058 * 0.0058)) * fine;
    seam = exp(-(wide - up) / 0.010) * broad * step(p.y, HacsBardAt[4]);
    return h;
}

void HacsBard(Varyings i, inout HacsSurf s)
{
    if (_Bard <= 0.0 || i.restOS.y < 0.7) return;
    float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
    float pixel = max(length(dpdx), length(dpdy)), seam;
    float h = HacsBardRelief(i.restOS, pixel, seam);
    // (the relief's slope from the screen, Mikkelsen's surface gradient: no tangents asked)
    float3 n = normalize(s.normalWS), r1 = cross(dpdy, n), r2 = cross(n, dpdx);
    float det = dot(dpdx, r1);
    float3 grad = (det < 0 ? -1.0 : 1.0) * (ddx(h) * r1 + ddy(h) * r2);
    float3 tilt = grad / max(abs(det), 1e-9);
    tilt *= min(1.0, 0.7 / max(length(tilt), 1e-4));
    s.normalWS = half3(normalize(n - tilt));
    // (a horse's armour, not a parade harness: less of a mirror, clouded, and dark in its seams)
    float cloud = HacsNoise(i.restOS * 11.0 + 5.0) * 0.6 + HacsNoise(i.restOS * 37.0) * 0.4;
    s.albedo *= half((0.80 + 0.14 * cloud) * (1.0 - 0.62 * seam));
    s.smoothness = half(min((float)s.smoothness, 0.70 + 0.10 * cloud));
    s.occlusion *= half(1.0 - 0.6 * seam);
    s.coat *= 0.4h;
}
#endif
