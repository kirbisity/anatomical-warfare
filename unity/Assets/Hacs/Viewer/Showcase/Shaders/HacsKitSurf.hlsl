// Hacs/Showcase/Kit's surface: a zone's colour, metal and roughness come with the vertex (KitZones.cs), and its finish (uv1.w) says how it is made. No textures: weave,
// hide and hair are laid by the metres of uv0, and fade out before a pixel is as wide as they are.
float HacsNoise(float3 x);   // (HacsUrpForward.hlsl)
#include "HacsBadge.hlsl"

// ---- what the coarse levels have drawn on them. A piece's edge is where the vertex colour's alpha is 0, ten times the metres from it (KitShelf.cs KitMeshes, KitEdges.cs); 1 on the near level, which has its
// edges modelled. Each is drawn no finer than a pixel, fainter by as much, and gone before it would crowd.
// Within `wide` m of the edge.
float KitRim(float edge, float wide, float pixel) { return (1.0 - smoothstep(0.0, max(wide, pixel * 0.9), edge * 0.1)) * saturate(2.5 - pixel / 0.012); }

// A garment's bound edge: a darker band 9 mm wide and a stitched line inside it.
float KitBound(float edge, float pixel)
{
    float m = edge * 0.1;
    float band = (1.0 - smoothstep(0.009 - 0.5 * pixel, 0.009 + 0.5 * pixel, m)) * saturate(2.0 - pixel / 0.012), stitch = (1.0 - smoothstep(0.0, pixel * 0.6 + 0.0015, abs(m - 0.016))) * saturate(2.0 - pixel / 0.004);
    return (1.0 - 0.62 * band) * (1.0 - 0.25 * stitch);
}

// Heads of radius r in rows `gap` apart (along, down), every other row half a step on; past telling apart, their mean, so a man is as bright near and far.
float KitDots(float2 uv, float2 gap, float r, float pixel)
{
    float row = floor(uv.y / gap.y), along = uv.x / gap.x + 0.5 * (row - 2.0 * floor(row * 0.5));
    float2 off = float2((along - floor(along) - 0.5) * gap.x, uv.y - (row + 0.5) * gap.y);
    float wide = max(r, 0.5 * pixel), share = min(1.0, r * r / (wide * wide + 0.05 * pixel * pixel) * (wide > r ? 1.0 : 1.2)), away = smoothstep(gap.y * 0.45, gap.y * 0.85, pixel);
    return (1.0 - smoothstep(wide - 0.5 * pixel, wide + 0.5 * pixel, length(off))) * share * (1.0 - away) + 3.1416 * r * r / (gap.x * gap.y) * away;
}

// A brigandine's heads as the plates behind them have it: a full row, a head at every step (32 mm of uv); 36 mm under it a half row, a head at every second step, straight under. One plate, one box,
// two steps wide and two rows high. uv counts the steps from the piece's own first column and row, so what is drawn here stands where the near level's modelled heads do. Drawn no finer than a pixel
// and as faint as it is small, and their mean before they would crowd.
float KitBoxes(float2 uv, float r, float pixel)
{
    float2 cell = float2(0.032, 0.036), at = uv / cell, node = floor(at + 0.5), odd = step(0.25, frac(node * 0.5));
    float here = 1.0 - odd.x * odd.y, wide = max(r, 0.5 * pixel), share = min(1.0, r * r / (wide * wide + 0.05 * pixel * pixel) * (wide > r ? 1.0 : 1.2)), away = smoothstep(cell.x * 0.42, cell.x * 0.80, pixel);
    return here * (1.0 - smoothstep(wide - 0.5 * pixel, wide + 0.5 * pixel, length((at - node) * cell))) * share * (1.0 - away) + 0.75 * 3.1416 * r * r / (cell.x * cell.y) * away;
}

// From 0 to 1 over the edge at `at`, no sharper than `soft`.
float KitStep(float at, float soft, float x) { return smoothstep(at - 0.5 * soft, at + 0.5 * soft, x); }

// The inside of a brigandine: its iron plates, 50 mm wide and 55 mm of each seen, row over row like tiles (uv.y runs down), a thin raised frame round each, the rivets' ends round it.
// Munition iron, dull, each plate of its own tone and lie, a little rust where the edges sweat.
void KitPlates(float2 uv, float pixel, inout HacsSurf s, inout float3 normal)
{
    float2 size = float2(0.050, 0.055), at = uv / size, id = floor(at), f = at - id;
    float near = saturate(2.0 - pixel / 0.0045), tone = HacsNoise(float3(id * 7.3, 2.0)), lie = HacsNoise(float3(id * 5.1, 8.0)) - 0.5, lean = HacsNoise(float3(id * 3.7, 5.0)) - 0.5;
    float2 in2 = min(f, 1.0 - f) * size;
    float edge = min(in2.x, in2.y), soft = max(0.0012, 0.8 * pixel);
    float frame = (1.0 - smoothstep(0.0, soft + 0.0010, abs(edge - 0.0036))) * near;
    // (beside each other they lie edge over edge, a hair's shade; each row lies on the one under it: a light lower edge, and its shadow on the next one's top)
    float gap = 0.45 * (1.0 - smoothstep(0.0, soft + 0.0004, in2.x)) * near, lower = (1.0 - f.y) * size.y;
    float lip = (1.0 - smoothstep(0.0, soft + 0.0014, lower)) * near;
    float under = exp(-f.y * size.y / 0.0055) * near;
    // (the rivets' ends, hammered flat: at the plate's corners and the middles of its sides, where the heads stand outside)
    float2 node = floor(at * 2.0 + 0.5), odd = step(0.25, frac(node * 0.5)), mid = (at - node * 0.5) * size;
    float head = (1.0 - smoothstep(0.0040 - soft, 0.0040 + soft, length(mid))) * near * (1.0 - odd.x * odd.y);
    gap *= 1.0 - head;
    under *= 1.0 - head;
    normal.xy = float2(lie * 0.22, 0.10 + lean * 0.20) * near;
    float2 way = in2.x < in2.y ? float2(f.x < 0.5 ? -1.0 : 1.0, 0.0) : float2(0.0, f.y < 0.5 ? -1.0 : 1.0);
    normal.xy += way * frame * sign(edge - 0.0036) * 0.30 + mid * head * 110.0;
    float cloud = HacsNoise(float3(uv * 60.0, 4.0)), rust = smoothstep(0.58, 0.95, 0.55 * HacsNoise(float3(uv * 47.0, 11.0)) + 0.45 * HacsNoise(float3(uv * 260.0, 6.0)) + 0.22 * saturate(1.0 - edge / 0.008)) * 0.7;
    float3 iron = float3(0.262, 0.278, 0.292) * (0.72 + 0.50 * tone + 0.18 * cloud) * (1.0 + 0.18 * frame + 0.55 * lip + 0.2 * head);
    s.albedo = half3(lerp(iron, float3(0.150, 0.066, 0.030), rust) * (1.0 - gap) * (1.0 - 0.72 * under));
    // (rough iron out of the open sky: as whole a metal as the harness it mirrored the shaded ground alone, and was black)
    s.metallic = half(0.25 * (1.0 - rust) * (1.0 - 0.6 * gap));
    s.smoothness = half(lerp(0.52 + 0.10 * cloud, 0.22, rust));
    s.occlusion = half((1.0 - 0.6 * gap) * (1.0 - 0.5 * under));
}

// Iron lamellar (KitZone.Lamellar; Tools~ mingline/lamellar.py): plates 16.5 mm wide in rows of 62 mm, a leaf's point at each one's top; a pull of cord over every top and two lines of small
// stitches under it, in the lacing's colour. No finer than a pixel; far off the pulls run into a band along each row, and at last into their mean.
void KitLamellar(float2 uv, float pixel, float3 rest, float3 lace, inout HacsSurf s, inout float3 normal)
{
    float2 cell = float2(0.0165, 0.062), at = uv / cell, id = floor(at);
    float x = (at.x - id.x - 0.5) * cell.x, f = (at.y - id.y) * cell.y, soft = 0.5 * pixel + 0.0003;
    if (s.facing < 0)
    {
        s.albedo = half3(0.075, 0.035, 0.018); s.metallic = 0; s.smoothness = 0.4;     // (its leather backing)
        return;
    }
    float tone = HacsNoise(float3(id * 5.3, 2.0)), lean = HacsNoise(float3(id * 3.1, 7.0)) - 0.5;
    float near = saturate(2.0 - pixel / 0.0050), rows = saturate(2.0 - pixel / 0.0190);
    // the cord: how far from the middle line of a pull, and from the middle of a stitch
    float2 pull = float2(x, f - clamp(f, 0.0, 0.0135)), stitch = float2(x, 0.95 * (f < 0.029 ? f - 0.0245 : f - 0.0335));
    float a = length(pull), b = length(stitch);
    float wide = 1.0 - KitStep(0.0050, 2.0 * soft, a), small = 1.0 - KitStep(0.0032, 2.0 * soft, b);
    float cord = lerp(lerp(0.19, (1.0 - KitStep(0.0185, max(0.002, pixel), f)) * 0.60 + (1.0 - KitStep(0.0082, max(0.002, pixel), abs(f - 0.029))) * 0.30, rows), max(wide, small), near);
    // the plates: their joints, their pointed tops with the dark between them, the shade where a row goes in under the next one's top
    float gap = (1.0 - KitStep(0.0008, 0.0009 + pixel, 0.5 * cell.x - abs(x))) * near;
    float leaf = (1.0 - KitStep(0.0075 * pow(abs(x) / (0.5 * cell.x), 1.6), 0.0012 + pixel, f)) * near;
    float under = exp(-(cell.y - f) / 0.0045) * rows;
    float cast = max(1.0 - smoothstep(0.0050, 0.0080, a), 1.0 - smoothstep(0.0032, 0.0052, b)) * near;
    float broad = HacsNoise(rest * 9.0 + 11.0), rust = smoothstep(0.60, 0.92, 0.62 * broad + 0.38 * HacsNoise(rest * 60.0)) * 0.5;
    float3 iron = lerp(s.albedo * (0.70 + 0.55 * lerp(0.5, tone, near)), float3(0.062, 0.030, 0.016), rust);
    float dark = (1.0 - 0.55 * gap) * (1.0 - 0.75 * leaf) * (1.0 - 0.60 * under) * (1.0 - 0.45 * cast);
    float3 fibre = lace * (0.80 + 0.35 * HacsNoise(float3(id * 2.7, 4.0 + floor(f / 0.006)))) * lerp(1.0, 1.0 - 0.40 * saturate(wide > 0.5 ? a / 0.0050 : b / 0.0032), near) * (1.0 - 0.35 * under);
    s.albedo = half3(lerp(iron * dark, fibre, cord));
    s.metallic = half(s.metallic * (1.0 - 0.8 * rust) * (1.0 - cord));
    s.smoothness = half(lerp(lerp(s.smoothness, 0.2, rust), 0.10, cord));
    s.occlusion = half(1.0 - 0.6 * (1.0 - dark) * (1.0 - cord));
    s.sheen = half(0.4 * cord);
    float2 plate = float2(x / (0.5 * cell.x) * 0.10 + lean * 0.10, lean * 0.06), over = wide > 0.5 ? pull / 0.0050 : stitch / 0.0032;
    normal.xy = lerp(plate, over * 0.75, max(wide, small)) * near;
}

// The field on a man's legs: caked to the calf, splashed above it, the foot of his coat dark with wet. `mud`: how much of it (0 none), KitRecipes.Mud; by his place at rest (m).
void KitMud(float3 rest, float mud, int finish, inout HacsSurf s, inout float3 normal)
{
    if (mud <= 0.0) return;
    float broad = HacsNoise(rest * 13.0), fine = HacsNoise(rest * 57.0 + 3.0);
    // (cloth that has been slept and marched in: grey-brown in wide clouds, more of it low down and where the arms rub; a pale dye shows it most)
    bool cloth = finish == 1 || finish == 6 || finish == 11 || finish == 13 || finish == 14;
    if (cloth)
    {
        float worn = 0.55 * HacsNoise(rest * 4.3 + 1.7) + 0.30 * broad + 0.15 * fine;
        float soil = (1.0 - s.metallic) * saturate(0.26 + 0.34 * mud) * smoothstep(0.30, 0.72, worn + 0.16 * saturate(1.25 - rest.y) + 0.20 * smoothstep(1.27, 1.40, rest.y) + 0.14 * smoothstep(0.84, 0.70, rest.y));
        s.albedo = half3(lerp(s.albedo, s.albedo * float3(0.52, 0.46, 0.37), soil));
    }
    if (rest.y > 1.35) return;
    float caked = smoothstep(-0.05, 0.08, 0.50 * mud + 0.26 * (broad - 0.5) + 0.10 * (fine - 0.5) - rest.y);
    float drops = smoothstep(0.70, 0.78, 0.55 * HacsNoise(rest * 41.0 + 9.0) + 0.45 * HacsNoise(rest * 95.0)) * saturate(1.10 - rest.y / (1.25 * mud + 0.05));
    float hem = cloth ? 0.45 * mud * smoothstep(0.83, 0.70, rest.y + 0.05 * (broad - 0.5)) * smoothstep(0.55, 0.66, rest.y) : 0.0;
    float on = max(caked, 0.85 * drops);
    float3 earth = float3(0.092, 0.066, 0.043) * (0.75 + 0.5 * fine);
    s.albedo = half3(lerp(s.albedo * (1.0 - hem), earth, 0.92 * on));
    s.metallic *= half(1.0 - on);
    s.smoothness = half(lerp(s.smoothness, 0.16 + 0.20 * caked * mud, on));
    s.sheen *= half(1.0 - on);
    s.coat *= half(1.0 - on);
    normal.xy *= 1.0 - 0.55 * on;
}

void HacsSurface(Varyings i, inout HacsSurf s)
{
    int finish = (int)(i.uv1.w + 0.5);
    float2 uv = i.uv.xy;
    float pixel = max(max(fwidth(uv.x), fwidth(uv.y)), 1e-6);
    s.albedo = half3(i.color.rgb);
    s.metallic = half(i.uv.z);
    s.smoothness = half(1.0 - i.uv.w);
    float3 normal = float3(0, 0, 1);
    float chipped = 0.0;
    // (10: the plates inside, on faces of their own; on the coarse levels, a single skin, the riveted cloth's own back)
    if (finish == 10 || (finish == 6 || finish == 13 || finish == 14) && s.facing < 0)
    {
        // (the boxes' uv in steps, a plate two of them)
        KitPlates(finish >= 13 ? uv * float2(0.050 / 0.064, 0.055 / 0.072) : uv, pixel, s, normal);
        // (the coat's cloth turned in over their edge, 14 mm of it)
        float hem = 1.0 - KitStep(0.014, max(0.0012, pixel), i.color.a * (finish == 10 ? 0.2 : 0.1));
        s.albedo = half3(lerp(s.albedo, _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3].rgb * 0.45, hem));
        s.metallic *= half(1.0 - hem);
        s.smoothness = half(lerp(s.smoothness, 0.08, hem));
        normal.xy *= 1.0 - hem;
    }
    else if (finish == 1)
    {
        // wool: a plain weave of 1.5 mm threads, a slow unevenness of the dye, a soft grazing sheen
        float fade = saturate(2.0 - pixel / 0.0004);
        float2 thread = sin(uv * (6.2831853 / 0.0015));
        float over = sign(thread.x * thread.y);
        normal.xy = float2(thread.x * over, -thread.y * over) * 0.12 * fade;
        s.albedo *= half(0.92 + 0.16 * HacsNoise(float3(uv * 45.0, 3.0)));
        s.albedo *= half(KitBound(i.color.a, pixel));
        s.sheen = 0.5;
    }
    else if (finish == 11 || finish == 19)
    {
        // hemp: a soldier's coarse cloth, threads of 3 mm over and under, each thick and thin along its length, the dye worn off their backs and stained in broad patches
        // (the fugitives' coat, 19, is seen with the lens half a metre off: a cloth beaten and worn, its threads of a millimetre closed up. Coarse ones with black between them read as netting there)
        float worn = finish == 19 ? 1.0 : 0.0;
        float fade = saturate(2.0 - pixel / (worn > 0.5 ? 0.0004 : 0.0011));
        float2 at = uv / (worn > 0.5 ? 0.0011 : 0.0030), id = floor(at), f = at - id - 0.5;
        bool over = frac((id.x + id.y) * 0.5) > 0.25;
        float slub = over ? HacsNoise(float3(id.x * 3.7, uv.y * 110.0, 2.0)) : HacsNoise(float3(uv.x * 110.0, id.y * 3.7, 7.0));
        float back = cos(3.14159 * (over ? f.x : f.y)), high = back * (0.55 + 0.6 * slub);
        normal.xy = (over ? float2(f.x, 0.25 * (slub - 0.5)) : float2(0.25 * (slub - 0.5), f.y)) * 1.5 * (0.6 + 0.6 * slub) * fade * (1.0 - 0.75 * worn);
        s.albedo *= half(lerp(0.93, lerp(0.58 + 0.62 * high, 0.88 + 0.10 * high, worn), fade));
        s.albedo *= half(0.84 + 0.30 * HacsNoise(float3(uv * 17.0, 3.0)));
        s.albedo *= half(KitBound(i.color.a, pixel));
        s.occlusion = half(lerp(1.0, lerp(0.72, 0.94, worn) + lerp(0.28, 0.06, worn) * back, fade));
        s.sheen = 0.3;
        if (finish == 19)
        {
            // worn through a fire and weeks of flight: soot ground into it in patches (a hand's breadth, a finger's), its thread backs rubbed pale where it is clean, ash caught here and
            // there; and limp: creases a few cm apart, running down the cloth, softer than the folds the mesh has
            float3 at_ = i.restOS;
            float smear = HacsNoise(at_ * float3(23.0, 15.0, 23.0) + 2.0), spot = HacsNoise(at_ * 61.0 + 9.0), run = HacsNoise(at_ * float3(118.0, 40.0, 118.0) + 4.0);
            float soot = smoothstep(0.38, 0.86, 0.62 * smear + 0.38 * spot);
            s.albedo *= half((1.0 - 0.52 * soot) * (0.80 + 0.40 * run));
            s.albedo += half3(0.020, 0.019, 0.017) * half(smoothstep(0.80, 0.95, spot) * (1.0 - soot));
            s.sheen = half(0.35 * (1.0 - soot));
            float limp = saturate(2.0 - pixel / 0.006);
            float3 c = at_ * float3(38.0, 9.0, 38.0);
            float2 crease = float2(HacsNoise(c + 1.0) - 0.5, HacsNoise(c * float3(0.6, 2.6, 0.6) + 5.0) - 0.5);
            normal.xy += (crease * float2(0.75, 0.42)) * limp;
            s.occlusion *= half(1.0 - 0.22 * limp * saturate(HacsNoise(c + 1.0) * 2.0 - 1.0));
        }
    }
    else if (finish == 12)
    {
        // a soldier's iron: clouded, a hair's dent here and there, rust in patches and freckles, more of it low on a piece
        float cloud = HacsNoise(i.restOS * 23.0 + 3.0), fine = HacsNoise(i.restOS * 190.0 + 7.0), broad = HacsNoise(i.restOS * 9.0 + 11.0);
        float rust = smoothstep(0.56, 0.90, 0.66 * broad + 0.34 * cloud + 0.10 * (fine - 0.5)) * 0.55;
        s.albedo = half3(lerp(s.albedo * (0.72 + 0.50 * cloud), float3(0.062, 0.028, 0.014), rust));
        s.metallic *= half(1.0 - 0.85 * rust);
        s.smoothness = half(lerp(s.smoothness * (0.80 + 0.34 * cloud), 0.18, rust));
        normal.xy = float2(HacsNoise(i.restOS * 41.0) - 0.5, HacsNoise(i.restOS * 41.0 + 19.0) - 0.5) * 0.10 + (fine - 0.5) * 0.12 * rust;
        s.occlusion = half(1.0 - 0.5 * KitRim(i.color.a, 0.004, pixel));
    }
    else if (finish == 2)
    {
        // hide: a fine grain, rubbed smoother in patches
        float fade = saturate(2.0 - pixel / 0.0008);
        float grain = HacsNoise(float3(uv * 700.0, 1.0)) - 0.5;
        normal.xy = float2(grain, HacsNoise(float3(uv * 700.0, 9.0)) - 0.5) * 0.35 * fade;
        float worn = HacsNoise(float3(uv * 18.0, 5.0));
        s.albedo *= half(0.8 + 0.4 * worn);
        s.smoothness += half((worn - 0.5) * 0.2);
    }
    else if (finish == 3)
    {
        // hair: locks of 7 mm, strands and hairs down them, each until a pixel is half as wide; dark between them, each lit along its own round. A plume's barbs have no
        // metres across them (every point of one the same uv): theirs run out sideways from the quill
        float wide = max(length(ddx(i.positionWS)), length(ddy(i.positionWS)));
        float3 at = pixel < 3e-6 ? float3(i.restOS.xy, i.restOS.z * 0.03) : float3(uv.x, uv.y * 0.012, 0.0);
        float strands = saturate(2.0 - wide * 960.0), hairs = saturate(2.0 - wide * 2600.0);
        float lock = HacsNoise(at * 150.0 + 2.0) - 0.5, strand = (HacsNoise(at * 480.0 + 5.0) - 0.5) * strands, hair = (HacsNoise(at * 1300.0 + 9.0) - 0.5) * hairs;
        float over = lock * 1.1 + strand + hair * 0.7;
        s.albedo *= half(clamp(0.86 + 0.62 * over, 0.42, 1.15));
        s.smoothness = half(saturate(0.36 + 0.3 * over));
        s.sheen = 0.5;
        normal.x = lock * 0.6 + strand * 0.75 + hair * 0.35;
    }
    else if (finish == 5)
    {
        // mail: rings of 10 mm, two sets through each other, dark iron, bright on each ring's upper edge alone, so its rows read; further off a grain of them a few pixels wide, in
        // rows, which stays on the mail and never shimmers, as bright on the whole. Its own dull iron, not the plates' polish (HacsFinish leaves it)
        float ringing = saturate(2.0 - pixel / 0.0030);
        float2 lean = 0.0;
        float close = 0.0, mid = 0.0;
        if (ringing > 0.0)
        {
            float best = 0.0, high = 0.0, lift = 0.0;
            for (int o = 0; o < 2; o++)
            {
                float2 q = uv / float2(0.0100, 0.0116) + 0.5 * o, f = q - floor(q) - 0.5;
                float at = length(f * float2(1.0, 0.86)), ring = saturate(1.0 - abs(at - 0.40) / 0.125);
                float top = ring * (1.0 + 0.35 * sign(f.y) * min(1.0, abs(f.y) * 4.0));
                if (top > high) { high = top; best = ring; lift = saturate(-f.y / 0.4); lean = f * (at - 0.40) * 9.0; }
            }
            close = 0.03 + pow(max(best, 1e-4), 1.3) * (0.24 + 0.95 * lift * lift);
        }
        if (ringing < 1.0)
        {
            float octave = max(0.0, log2(max(pixel * 2.2, 0.0100) / 0.0100)), low = floor(octave);
            float2 a = uv / (0.0100 * exp2(low) * float2(1.0, 0.58));
            float grain = lerp(HacsNoise(float3(a, 3.0 + low)), HacsNoise(float3(a * 0.5, 4.0 + low)), octave - low);
            mid = 0.27 * (0.35 + 1.3 * saturate(grain - 0.12));
            lean += (grain - 0.5) * float2(0.4, -0.6) * (1.0 - ringing);
        }
        float shine = lerp(mid, close, ringing);
        // (dulled in patches, bright where it rubs, and dark along its edge)
        float dull = smoothstep(0.35, 0.65, HacsNoise(i.restOS * 16.0 + 4.0));
        shine *= (1.15 - 0.30 * dull) * (1.0 - 0.45 * KitRim(i.color.a, 0.005, pixel));
        normal.xy = lean;
        s.albedo = half3(i.color.rgb * 1.9 * shine);
        s.metallic = 0.7;
        s.smoothness = half(0.6 - 0.12 * dull);
        s.occlusion = half(saturate(0.45 + 1.2 * shine));
    }
    else if (finish == 15) KitLamellar(uv, pixel, i.restOS, _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3 + 3].rgb, s, normal);
    else if (finish == 18)
    {
        // printed leather (the face of a great armour): the wearer's own leather, smoked darker in clouds, a small flower in a lozenge of dots stencilled on it, every other row half a step on
        float2 at = uv / float2(0.034, 0.028);
        at.x += 0.5 * fmod(abs(floor(at.y)), 2.0);
        float2 in_ = frac(at) - 0.5;
        float r = length(in_ * float2(0.034, 0.028)), round_ = atan2(in_.y, in_.x), soft = max(0.0006, 0.7 * pixel), away = smoothstep(0.006, 0.016, pixel);
        float flower = 1.0 - smoothstep(-soft, soft, r - 0.0058 * (0.72 + 0.28 * cos(5.0 * round_)));
        float eye = 1.0 - smoothstep(-soft, soft, r - 0.0016);
        float edge_ = abs(abs(in_.x) + abs(in_.y) - 0.5), dots = (1.0 - smoothstep(0.025, 0.055, edge_)) * step(0.0, sin((in_.x - in_.y) * 38.0));
        float print = lerp(max(flower * (1.0 - eye), 0.7 * dots), 0.30, away);
        float cloud = HacsNoise(i.restOS * 9.0), grain = HacsNoise(i.restOS * 260.0);
        s.albedo = half3(lerp(s.albedo * (0.75 + 0.5 * cloud), float3(0.50, 0.41, 0.25) * (0.8 + 0.3 * cloud), print) * (0.92 + 0.16 * grain));
        s.smoothness = half(0.34 + 0.10 * print);
        s.coat = 0;
    }
    else if (finish >= 16)
    {
        // 16: a lacquered lame's edge, handled and rubbed: the black thin on it, paler and brighter than the lame's face. 17: the lames of a munition do at a distance, an edge every 41.5 mm up it
        float edge = 1.0;
        if (finish == 17)
        {
            float lame = (i.restOS.y - 1.100) / 0.0415, wide = max(0.0022, 0.5 * pixel);
            edge = (1.0 - KitStep(wide, pixel, abs(lame - round(lame)) * 0.0415)) * (0.0022 / wide);
        }
        edge *= 0.55 + 0.45 * HacsNoise(i.restOS * 21.0 + 13.0);
        // (more of it on black, which a wood's shade swallows; on a red lacquer the same would turn it pink)
        float dark = 1.0 - saturate(6.0 * dot(s.albedo, float3(0.2126, 0.7152, 0.0722)));
        s.albedo = half3(s.albedo * (1.0 + 0.5 * edge) + float3(0.062, 0.056, 0.050) * (1.0 + 1.1 * dark) * edge);
        s.smoothness = half(lerp(s.smoothness, 0.80, edge));
        s.coat = 1;
    }
    else if (finish == 6 || finish >= 13)
    {
        // a brigandine: the plates' rivet heads in rows on its cloth, every other row half a step on; its edges bound, a line of stitches inside the binding
        float head = finish == 13 ? KitBoxes(uv, 0.0050, pixel) : finish == 14 ? KitDots(uv, float2(0.042, 0.0425), 0.0060, pixel) : KitDots(uv, float2(0.066, 0.0385), 0.0052, pixel);
        s.albedo = half3(lerp(s.albedo * KitBound(i.color.a, pixel) * (0.92 + 0.16 * HacsNoise(float3(uv * 45.0, 3.0))), lerp(float3(0.52, 0.53, 0.55), float3(0.67, 0.39, 0.06), _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3].w), head));
        s.metallic = half(0.9 * head);
        s.smoothness = half(lerp(s.smoothness, 0.7, head));
        s.sheen = half(0.5 * (1.0 - head));
    }
    else if (finish >= 7 && finish < 10)
    {
        // lames of lacquer joined by pairs of cords in the lacing's colour, a long run on each lame and a short one over its edge (9: a shoulder guard's, set wider); 8: small plates, a
        // stitch of it on each and bound in it
        float3 lace = _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3].rgb;
        float over, under = 0.0;
        if (finish == 8) over = max(KitDots(uv, float2(0.027, 0.030), 0.0037, pixel), 0.8 * (1.0 - KitStep(0.007, pixel, i.color.a * 0.1)));
        else
        {
            float3 cord = finish == 9 ? float3(0.048, 0.006, 0.0025) : float3(0.026, 0.0035, 0.0019);   // (from pair to pair, a cord from the pair's middle, its half width: m)
            float x = uv.x / cord.x, off = abs(abs((x - floor(x) - 0.5) * cord.x) - cord.y), wide = max(cord.z, 0.4 * pixel), away = smoothstep(cord.x * 0.38, cord.x * 0.75, pixel);
            float y = uv.y / 0.055, down = y - floor(y), soft = max(0.03, 0.5 * pixel / 0.055);
            float runs = saturate(KitStep(0.04, soft, down) * (1.0 - KitStep(0.68, soft, down)) + KitStep(0.76, soft, down) * (1.0 - KitStep(0.98, soft, down)));
            over = ((1.0 - KitStep(wide, pixel, off)) * min(1.0, cord.z / wide) * (1.0 - away) + 4.0 * cord.z / cord.x * away) * runs;
            under = (1.0 - smoothstep(0.0, 0.10, abs(down - 0.72))) * saturate(2.2 - pixel / 0.0165);
        }
        s.albedo = half3(lerp(s.albedo, lace, over) * (1.0 - 0.35 * under));
        s.smoothness = half(lerp(s.smoothness, 0.15, over));
        s.occlusion = half(1.0 - 0.4 * under);
        s.coat = half(0.8 * (1.0 - over));
    }
    else if (finish == 4)
    {
        // lacquer: rubbed thin and paler where a plate turns fast (its edges and rims), and scuffed in patches that break up its mirror
        float turn = length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-5);
        float worn = HacsNoise(i.restOS * 21.0 + 13.0);
        float rubbed = smoothstep(45.0, 160.0, turn) * (0.35 + 0.65 * worn);
        float scuff = smoothstep(0.5, 0.8, worn) * saturate(2.0 - pixel / 0.0012);
        s.albedo = half3(s.albedo * (1.0 + 0.7 * rubbed) + float3(0.030, 0.026, 0.022) * rubbed + 0.006 * scuff);
        normal.xy = (float2(HacsNoise(i.restOS * float3(420.0, 60.0, 420.0)), HacsNoise(i.restOS * float3(60.0, 420.0, 60.0) + 7.0)) - 0.5) * 0.10 * scuff;
        // (a soldier's red hat, slot 5: chipped to the dark iron along its brim's edge and in a few spots over it, uv.y metres from the edge)
        if (i.uv1.x > 4.5 && i.uv1.x < 5.5)
        {
            float chip = 0.6 * HacsNoise(i.restOS * 95.0) + 0.4 * HacsNoise(i.restOS * 310.0 + 5.0);
            float bare = smoothstep(-0.05, 0.05, chip - lerp(0.40, 0.80, saturate(uv.y / 0.012))) * saturate(2.0 - pixel / 0.006);
            s.albedo = half3(lerp(s.albedo, float3(0.075, 0.062, 0.052), bare));
            s.smoothness = half(lerp(s.smoothness, 0.35, bare));
            chipped = bare;
        }
    }
    // (metal: its polish is HacsFinish's; a clear coat over it and over lacquer, as the lofted armour's and the helmets')
    if (finish < 7) s.coat = finish == 4 ? half(1.0 - chipped) : finish == 0 ? 0.6 : 0;
    // (a plate's turned rim, dark under it)
    if (finish == 0 || finish == 4) s.occlusion = half(1.0 - 0.5 * KitRim(i.color.a, 0.004, pixel));
    // (not on its laces and straps, which lie over it)
    if (i.uv1.x > KIT_BADGE_SLOTS - 1.5 && finish != 2 && finish != 3) normal.xy *= 1.0 - HacsBadge(i.restOS, _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3 + 4].yzw, finish == 1 || finish == 6, s);
    KitMud(i.restOS, _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3 + 2].w, finish, s, normal);
    normal.z *= s.facing;
    s.normalTS = half3(normalize(normal));
    s.useTS = 1;
}
