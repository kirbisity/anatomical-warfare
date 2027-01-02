// How wet a figure's surface is and what that does to it (the wet-and-water lane; the numbers from the reference set materials/wet-clothing, its NOTES.md).
// WetBook.cs keeps every man's wetness and lays it in a square of the ground round the camera: a pixel reads the field where it stands, so no renderer is told
// which man it draws, and his kit, weapon, shield and horse are wet with him. A texel: x the rain's soak (0..1), y the wet line's height in the world (m; what
// is under it stood in water), z how wet he is under that line, w 1 + how smeared he is from lying on wet ground (0: nobody's texel, which has the soak of a
// man in the open, as everything past the square has).
// The surface says what it is by what HacsSurf already holds: metal, a clear coat (lacquer, polished plate), skin and the eye shed water, which lies on them as a
// film, beads and runs (no darker, glossier); everything else drinks it (cloth: darker by half, deeper in colour, its fuzz laid flat; hide a little less, and shinier).
#ifndef HACS_WET_INCLUDED
#define HACS_WET_INCLUDED

TEXTURE2D(_HacsWetField);
float4 _HacsWetBox;   // x, z of the field's corner (m), 1 / its width, 1: on
float4 _HacsWetAll;   // x the soak of a man in the open, y the rain falling now, z the fight's clock (s), w 1 when anything is wet (0: every figure dry, nothing below runs)
float4 _HacsWetMud;   // rgb the place's wet ground on a man who has lain in it (linear), a how much of it stays on him (0: clean water, snow)
float4 _HacsWetLook;  // x how dark soaked cloth is (of dry; 0: the default), y soaked hide, z the gloss of a film of water, w the beads' and runs' share (0: the defaults)

#define HACS_WET_SIZE 256.0
#define HACS_WET_CLOTH 0.43
#define HACS_WET_HIDE 0.80
#define HACS_WET_FILM 0.88

float4 HacsWetAt(float3 positionWS)
{
    float4 f = float4(_HacsWetAll.x, -1000.0, 0.0, 0.0);
    float2 uv = (positionWS.xz - _HacsWetBox.xy) * _HacsWetBox.z;
    if (_HacsWetBox.w > 0.5 && uv.x > 0.0 && uv.y > 0.0 && uv.x < 1.0 && uv.y < 1.0)
    {
        float4 t = LOAD_TEXTURE2D(_HacsWetField, int2(uv * HACS_WET_SIZE));
        if (t.a > 0.5) f = float4(t.rgb, t.a - 1.0);
    }
    return f;
}

// The rain's soak on hair, a hat or a flag at a point (0..1): what faces the sky first.
float HacsWetTop(float3 positionWS, float up)
{
    if (_HacsWetAll.w < 0.5) return 0.0;
    return saturate(HacsWetAt(positionWS).x * 2.2 - (0.5 - 0.5 * up) * 1.2);
}

#ifdef HACS_URP_INCLUDED
// (the noise of the grain belongs to the finished figures; a shader without it has even wetness, no drops)
#if defined(HACS_FINISH) || defined(HACS_SKIN_DETAIL)
#define HACS_WET_NOISE(x) HacsNoise(x)
#else
#define HACS_WET_NOISE(x) 0.5
#endif
// grain: a point that stays on the surface as it moves (the mesh's rest point), in metres; detail 0 where the shader has none (its wetness is then even, no drops).
// flat: the surface's own normal (not the shading normal). pixel: a pixel's width on it (m).
void HacsWet(float3 positionWS, float3 flat, float3 grain, float detail, float pixel, inout HacsSurf s)
{
    if (_HacsWetAll.w < 0.5) return;
    float4 f = HacsWetAt(positionWS);
    if (f.x + f.z + f.w < 0.004) return;
    float up = flat.y;
    float blot = detail > 0.5 ? HACS_WET_NOISE(grain * 38.0 + 3.0) : 0.5;
    // rain: what faces the sky first (head, shoulders, the tops of the arms), then down the sides, the undersides last; its edge ragged while he is half wet
    // (2027: what faces the sky first, then down the sides from the shoulders, and up from the hems; under the arms and below the belt last, so a wet man has something drier on
    // him to be seen wet against. Water creeps through cloth: no edge, a shade that runs out over a hand's breadth and more, a little further down where it runs)
    float side = saturate(1.4 - 1.4 * abs(up)), need = (0.5 - 0.5 * up) * 1.3;
    if (detail > 0.5)
        need += side * (0.22 * smoothstep(0.55, 0.75, grain.y) * (1.0 - smoothstep(0.85, 1.25, grain.y)) - 0.2 * (1.0 - smoothstep(0.25, 0.55, grain.y)))
            + (HACS_WET_NOISE(float3(grain.x * 12.0, grain.y * 1.5, grain.z * 12.0) + 5.0) - 0.5) * 0.18 * side + (HACS_WET_NOISE(grain * 5.0 + 1.0) - 0.5) * 0.10;
    float top = smoothstep(-0.35, 0.35, f.x * 1.3 - need) * saturate(f.x * 4.0);
    // (the first drops: dark spots of a few millimetres on what faces up, closing as it goes on)
    if (detail > 0.5 && f.x < 0.4 && pixel < 0.004)
    {
        float reach = 3.0 * f.x * saturate(up + 0.3);
        top = max(top, smoothstep(1.05 - reach, 1.2 - reach, HACS_WET_NOISE(grain * 190.0 + 11.0)) * saturate(2.0 - pixel / 0.002));
    }
    // water he stood in: wet to the line, the line ragged by a few centimetres where the cloth drew it up
    float low = f.z * (1.0 - smoothstep(-0.02, 0.03, positionWS.y - f.y + (blot - 0.5) * 0.06));
    // lying on wet ground: in patches
    float lain = f.w * (0.4 + 0.6 * smoothstep(0.3, 0.6, blot));
    float w = saturate(max(max(top, low), lain));
    if (w < 0.002) return;

    float hard = saturate(max(max(s.metallic * 1.5, s.coat), max(s.skin, s.eye)));
    float soak = w * (1.0 - hard);
    if (soak > 0.001)
    {
        // hide and waxed things by their own gloss; cloth and hair by their fuzz
        float hide = saturate((s.smoothness - 0.28) * 4.0) * (1.0 - saturate(s.sheen * 3.0)) * (1.0 - s.drink);
        float dark = lerp(_HacsWetLook.x > 0.0 ? _HacsWetLook.x : HACS_WET_CLOTH, _HacsWetLook.y > 0.0 ? _HacsWetLook.y : HACS_WET_HIDE, hide);
        half lum = dot(s.albedo, half3(0.2126, 0.7152, 0.0722));
        // (what is near black already has little left to lose: under 0.05 linear the darkening eases off to a third of itself, so sooted dark cloth by night is not nothing)
        // (by its brightest channel, not its luminance: a saturated blue or red is not near black, and darkens in full; the deeper colour never brightens a channel)
        half most = max(s.albedo.r, max(s.albedo.g, s.albedo.b));
        // (dark dyes go darkest, to under half; pale cloth a little less, and it greys: wet white linen lets the skin or the coat under it show)
        dark = lerp(dark, dark + 0.09 * (1.0 - hide), saturate(lum * 4.0));
        dark = lerp(1.0, dark, 0.35 + 0.65 * saturate(most * 20.0));
        half pale = half(saturate((lum - 0.35) * 3.0) * (1.0 - (most - min(s.albedo.r, min(s.albedo.g, s.albedo.b))) / max(most, 1e-3)) * (1.0 - hide));
        s.albedo = half3(lerp(s.albedo, lum * half3(0.74, 0.66, 0.61), 0.5 * pale * soak));
        s.albedo = half3(min(max(lerp(lum.xxx, s.albedo, 1.0 + 0.25 * soak), 0.0), s.albedo) * lerp(1.0, dark, soak));
        s.albedo = half3(lerp(s.albedo, _HacsWetMud.rgb, _HacsWetMud.a * lain * (1.0 - hard)));
        // (it clings and hangs heavy: the weave's and the small folds' relief laid flat on the form under it, the deep folds darker, and no gloss to speak of: under a grey sky a gloss on it reads pale, not wet)
        float cling = 0.6 * soak * (1.0 - hide);
        s.normalWS = half3(normalize(lerp(s.normalWS, dot(flat, s.normalWS) < 0.0 ? -flat : flat, cling)));
        s.occlusion = half(pow(max(s.occlusion, 1e-3), 1.0 + 1.2 * soak * (1.0 - hide)));
        s.smoothness = half(lerp(s.smoothness, max(s.smoothness, lerp(0.30, 0.80, hide)), soak));
        s.sheen *= half(1.0 - 0.7 * soak);
    }
    float film = w * hard;
    if (film > 0.001)
    {
        // (no even gloss, and nothing drawn round a drop: sheets of sharper shine with nearly dry plate or skin between them, wet-clothing 19, streaked along gravity
        // where the water runs; the mesh's rest y is up)
        float water = 0.35;
        if (detail > 0.5)
        {
            float streak = HACS_WET_NOISE(float3(grain.x * 90.0, grain.y * 4.0 + _HacsWetAll.z * (0.05 + 0.4 * _HacsWetAll.y), grain.z * 90.0));
            water = lerp(0.15, 0.75, smoothstep(0.38, 0.62, blot));
            water = lerp(water, 1.0, smoothstep(0.55, 0.80, streak) * saturate(0.4 + _HacsWetAll.y * 2.0 + f.z));
            // beads within some 2 m, none past 3 m (a pixel's width at the game's lens): round, 3 to 5 mm, one cell in four; each a small dome, so it shows as a
            // point of light, with a dark foot under it. Past that only the streaked shine is left
            float near = saturate((0.0026 - pixel) / 0.0009) * (_HacsWetLook.w > 0.0 ? _HacsWetLook.w : 1.0);
            if (near > 0.01)
            {
                float3 at = grain * 80.0;
                float3 cell = floor(at);
                float3 rnd = frac(sin(float3(dot(cell, float3(127.1, 311.7, 74.7)), dot(cell, float3(269.5, 183.3, 246.1)), dot(cell, float3(113.5, 271.9, 124.6)))) * 43758.5453);
                float3 off = at - cell - (0.3 + 0.4 * rnd);
                float size = 0.16 + 0.10 * rnd.x;
                float dome = saturate(1.0 - dot(off, off) / (size * size)) * step(0.75, rnd.z);
                if (dome > 0.0)
                {
                    // (its slope greatest half way out and none at the rim, so no ring is drawn; the rest pose stands for the world's here, near enough for a point of light)
                    float3 side = off - s.normalWS * dot(off, s.normalWS);
                    s.normalWS = half3(normalize(s.normalWS + side / size * 1.6 * dome * near * film));
                    s.occlusion *= half(1.0 - 0.6 * dome * near * film * saturate(0.5 - off.y / size));
                    water = lerp(water, 1.0, saturate(dome * 3.0) * near);
                }
            }
        }
        s.smoothness = half(lerp(s.smoothness, max(s.smoothness, _HacsWetLook.z > 0.0 ? _HacsWetLook.z : HACS_WET_FILM), film * water));
        // (skin, paint and steel a touch darker under water. Mud dries on plate as a thin dull skin)
        s.albedo *= half(1.0 - film * lerp(0.10, 0.12, s.metallic));
        s.albedo = half3(lerp(s.albedo, _HacsWetMud.rgb, 0.5 * _HacsWetMud.a * lain * hard));
        s.smoothness *= half(1.0 - 0.5 * _HacsWetMud.a * lain * hard);
    }
}
#endif

#endif
