// What hunger and fire leave on a face (Viewer/Face/Hardship.cs), laid over the photo head's own surface (HacsFaceSurf.g.hlsl, which is generated and stays as it is): _Hard x the soot and dirt,
// y how far eyes, cheeks and temples have sunk, z how dry the lips are. All zero: the face as it was. By the atlas: u 0.5 the middle, a side's eye 0.067 from it, rows from the crown down
// (eyes 0.44, lips 0.70, chin 0.88).
#ifndef HACS_FACE_HARD_INCLUDED
#define HACS_FACE_HARD_INCLUDED
#define HacsSurface HacsFaceSurface
#include "HacsFaceSurf.g.hlsl"
#undef HacsSurface

#include "HacsSoot.hlsl"
float4 _Hard;

float HacsAt(float2 p, float2 middle, float2 size) { float2 d = (p - middle) / size; return exp(-dot(d, d)); }

void HacsSurface(Varyings i, inout HacsSurf s)
{
    HacsFaceSurface(i, s);
#ifndef _PAINTED
    // (a face without a hardship of its own takes the burnt place's soot, and no more)
    float4 hard = _Hard;
    if (hard.x <= 0.0) hard.x = _HacsSoot.z;
    if (hard.x + hard.y + hard.z <= 0.0) return;
    float2 uv = i.uv.xy;
    float side = uv.x - 0.5, du = abs(side), row = 1.0 - uv.y;
    float2 at = float2(du, row);
    float skin = 1.0 - saturate((float)s.eye);
    // sunk: the sockets, under the cheekbones, the temples, beside the mouth
    float sunk = 0.62 * HacsAt(at, float2(0.066, 0.476), float2(0.030, 0.026)) + 0.45 * HacsAt(at, float2(0.045, 0.425), float2(0.022, 0.022)) + 0.50 * HacsAt(at, float2(0.112, 0.640), float2(0.030, 0.070))
        + 0.30 * HacsAt(at, float2(0.165, 0.380), float2(0.030, 0.060)) + 0.30 * HacsAt(at, float2(0.058, 0.690), float2(0.012, 0.045));
    s.albedo *= half3(1.0 - hard.y * skin * sunk * float3(0.62, 0.72, 0.74));
    // soot: a film in the hollows and at the hair, broad smudges, and what a sleeve or a hand has wiped across brow and cheek; two paler runs from each eye, where it has wept
    float broad = faceNoise(uv * float2(26.0, 13.0) + 3.1) * 0.62 + faceNoise(uv * float2(74.0, 37.0) + 9.7) * 0.38;
    float2 wiped = float2(dot(uv, float2(0.94, 0.17)), dot(uv, float2(-0.34, 0.94) * float2(1.0, 0.5)));
    float smear = faceNoise(float2(wiped.x * 13.0, wiped.y * 150.0) + 5.0) * 0.7 + faceNoise(float2(wiped.x * 30.0, wiped.y * 420.0) + 2.0) * 0.3;
    float where_ = 0.75 * HacsAt(float2(side, row), float2(-0.085, 0.585), float2(0.060, 0.070)) + 0.70 * HacsAt(float2(side, row), float2(0.035, 0.335), float2(0.085, 0.045))
        + 0.55 * HacsAt(float2(side, row), float2(0.080, 0.790), float2(0.060, 0.060)) + 0.35 * smoothstep(0.31, 0.24, row) + 0.35 * smoothstep(0.80, 0.95, row) + 0.6 * HacsAt(at, float2(0.012, 0.628), float2(0.012, 0.012));
    float soot = saturate(smoothstep(0.42, 0.70, broad) * 0.66 + where_ * smoothstep(0.22, 0.58, smear) * 1.25);
    float run = max(HacsAt(at, float2(0.050 + 0.010 * faceNoise(float2(row * 22.0, 1.0)), row), float2(0.0035, 1.0)), 0.8 * HacsAt(at, float2(0.079 + 0.012 * faceNoise(float2(row * 19.0, 6.0)), row), float2(0.0028, 1.0)))
        * smoothstep(0.468, 0.492, row) * smoothstep(0.680, 0.600, row);
    soot = saturate(soot * hard.x * skin) * (1.0 - 0.75 * run);
    s.albedo = half3(lerp(s.albedo, s.albedo * 0.16 + float3(0.0050, 0.0046, 0.0042), soot * 0.78));
    s.smoothness = half(lerp(s.smoothness, 0.16, soot * 0.8));
    s.oily *= half(1.0 - soot);
    // dry lips: their blood gone, split across, no wet on them
    float lip = smoothstep(0.052, 0.040, du) * smoothstep(0.028, 0.017, abs(row - 0.705)) * hard.z;
    float grey = dot(s.albedo, half3(0.3, 0.6, 0.1));
    float split = smoothstep(0.62, 0.80, faceNoise(float2(uv.x * 420.0, uv.y * 46.0)));
    s.albedo = half3(lerp(s.albedo, float3(1.16, 1.02, 0.92) * grey * (1.0 - 0.45 * split) + 0.012, lip * 0.62));
    s.smoothness = half(lerp(s.smoothness, 0.22, lip));
    s.oily *= half(1.0 - lip);
#endif
}
#endif
