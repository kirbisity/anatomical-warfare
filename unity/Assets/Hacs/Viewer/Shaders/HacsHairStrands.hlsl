// The hair cards' strands and light (lane hair), shared by Hacs/Hair's two passes: the built-in pipeline's surface shader and the URP pass. Plain HLSL:
// no pipeline's library is named here, so a Shader Graph custom function node can call these too.
// Kinds (uv1.y): 0 a shell layer (straight), 1 a shell layer (curls), 2 a card, 3 a wavy card, 4 a plait's tube, 5 solid colour (a tie, a ribbon),
// 6 a knot or a tail (dense wound hair), 7 a beard's shell layer.
#ifndef HACS_HAIR_STRANDS_INCLUDED
#define HACS_HAIR_STRANDS_INCLUDED

// (lane hair 3) How wet the hair is (0 dry, 1 soaked): a pass sets it from the place's rain (uEnvWet.x) before it calls HairStrands. Wet hair lies
// flatter, its strands stick together in clumps and it darkens and shines (HairWet).
static float hhWet = 0.0;
// (round 20, the Fable review's beards and hair volume) 1 in the showcase look's URP pass only: a beard's shell is drawn as strands with skin between
// them at its edges and in its outer layers, not one solid slab; the built-in pass (the parity looks) leaves it 0, so they are as they were.
static float hhShowcase = 0.0;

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

// The clip under which a hair fragment is dropped: where a pixel holds several strands (blur) the coverage is the strands' mean and goes to alpha to
// coverage as it is, so a thinning mass at a distance is an even blend, not islands cut at the clip.
// (2027) The clumps of hair combed from a whorl at ca (the way round it in the atlas's cells, at the round hhKnotFrom) and run: as its strands do, each parts in two
// as the way from the whorl doubles (t its doublings), from the one count into the next over the way between.
float hhLocks(float ca, float t, float run, float fine, float far, float seed)
{
    float j = floor(t), f = frac(t);
    return lerp(hhNoise(float2(ca * exp2(j) * fine, run * far) + seed + j), hhNoise(float2(ca * exp2(j + 1.0) * fine, run * far) + seed + j + 1.0), f * f * (3.0 - 2.0 * f));
}

float HairCut(float cutoff, float blur) { return lerp(cutoff, 0.08, blur); }

// What of a hair fragment shows (alpha), how far along its strand it is (0 root, 1 tip), its strand's own number (0..1), its shade (cavities), and how
// many strands a pixel holds (blur: 0 one strand or less, 1 several; at a distance the strands are averaged, not sampled, so nothing speckles).
// (hair 2) Where a pixel holds a strand or more, `strand` is not 0.5 but the clump's number (a few millimetres of hair lying together), so the light
// that follows it (the strand's normal, its highlight's shift and HairSheen) breaks into clumps at a distance instead of one even band.
// uv4: xy the atlas place (the hairline's, and the strands' for a shell combed one way); zw, where over 5, a cap's place about the knot it is combed to
// (HairCards KnotPlace: 10 + d (cos a, sin a), d its way to the knot in head radii, a the angle about the knot).
// A strand cell of the atlas: across 1/1400 u, some 0.34 mm, 0.00335 head radii; along 1/700 row, some 0.51 mm, 0.00511 head radii.
static const float hhKnotFrom = 0.25;       // (head radii: the knot's own round, under which every strand is under the knot)
static const float hhKnotCells = 100.0;     // (cells to the radian from there: at d0 a cell 0.75 of the atlas's, by twice d one of 1.5, then halved)
void HairStrands(float4 uv4, float2 uv2, float4 col, float scalpCover, float seed, out float alpha, out float along, out float strand, out float shade, out float blur)
{
    float2 uv = uv4.xy;
    float kind = uv2.y;
    alpha = 1.0; along = 0.5; strand = 0.5; shade = 1.0; blur = 0.0;
    if (kind < 1.5 || kind > 6.5)
    {
        // a shell layer: strands in cells laid along the comb, each standing out its own height
        float layer = uv2.x;
        float beard = step(6.5, kind);
        float cover = beard > 0.5 ? col.a : col.a * scalpCover;
        float2 comb = col.gb * 2.0 - 1.0;
        comb = dot(comb, comb) > 1e-4 ? normalize(comb) : float2(0, -1);
        float2 p = uv * float2(1400.0, 700.0) * lerp(0.55, 1.0, beard);
        // (hair 2) A cap combed to its knot: the atlas place across a comb that turns everywhere put the strands' cells across the strands at the crown
        // and the nape (glitter) and many to a pixel elsewhere (an even enamel). On its own place the strands run straight to the knot, a ring of them
        // every hhKnotCells to the radian, twice as many in each doubling of the way (each strand of a ring split in two at its own way along, as hair
        // joins a bundle), so they stay 0.75 to 1.5 of the atlas's cells wide; the angle cut per pixel, so its seam is a parting, never a smear.
        // (2027) A cap combed from its whorl has its place about that (30 + d (cos a, sin a)), laid the same way: a short cut's crown was one even glossy sheet.
        float placed = step(5.0, uv4.z) * step(kind, 0.5);
        float whorl = placed * step(20.0, uv4.z);
        float bound = placed - whorl;
        float2 kq = uv4.zw - lerp(10.0, 30.0, whorl);
        float kd = max(length(kq), 1e-4);
        float2 kdir = kq / kd;
        float kRate = length(fwidth(kdir));
        float acrossRate = -1.0;
        float clumpAcross = 0.0;
        float fineness = lerp(1.0, 0.6, whorl);   // (a short cut's hairs are drawn in the coarser cells they always had)
        float parting = 1.0;
        float doublings = 0.0;
        if (placed > 0.5)
        {
            float a = atan2(kdir.y, kdir.x);
            float t = log2(max(kd, hhKnotFrom) / hhKnotFrom);
            doublings = t;
            float j = floor(t);
            float split = hhHash(float2(floor(a * hhKnotCells * exp2(j + 1.0) * 0.9), j + seed * 3.1));
            j += step(split, frac(t));
            float cells = hhKnotCells * fineness * exp2(j);
            p = float2(a * cells, -kd / 0.00511);
            comb = float2(0, -1);
            acrossRate = 0.9 * cells * kRate;
            clumpAcross = a * (whorl > 0.5 ? hhKnotFrom * 1.4 : kd) / 0.00335;
            // (the parting: where the two sides' strands turn from each other, from the whorl to the brow, the scalp's shade between them, its line not ruled)
            float apart = (3.14159 - abs(a)) * kd + (hhNoise(float2(kd * 14.0, seed)) - 0.5) * 0.02;
            parting = 1.0 - whorl * 0.45 * exp(-apart * apart / 0.0009) * hhStep(0.1, 0.3, kd);
        }
        // (round 20, showcase: a beard's hairs coarser, a third of the cap's cells: at a close view its 0.55 put several hairs in a pixel, so the shell
        // was drawn as their mean, solid, one slab; a beard's hairs are thicker and wirier than the scalp's)
        if (hhShowcase > 0.5 && beard > 0.5) p *= 0.32 / 0.55;
        float across = dot(p, float2(-comb.y, comb.x));
        float run = dot(p, comb);
        along = layer;
        if (kind > 0.5 && kind < 1.5)
        {
            // curls and coils: a dense rounded mass whose clumps stand out a little by a noise; the noise averaged away where it is under two pixels
            float2 q = p * 0.11 + seed;
            blur = hhStep(0.35, 1.2, max(fwidth(q.x), fwidth(q.y)));
            float n = hhNoise(q) * 0.65 + hhNoise(p * 0.37 + seed * 2.0) * 0.35;
            n = lerp(n, 0.5, blur);
            float reach = (0.62 + 0.45 * n) * cover;
            alpha = saturate((reach - layer) * lerp(7.0, 4.0, blur));
            strand = lerp(hhHash(floor(q)), 0.5, blur);
            shade = lerp(0.72, 1.0, n);
        }
        else
        {
            float column = floor(across * 0.9);
            float x = frac(across * 0.9);
            float rate = acrossRate >= 0.0 ? acrossRate : fwidth(across * 0.9);
            // (hair 2: hair drawn to a knot averaged by the time a strand is a pixel wide: past one, each strand's own shade glittered; a short cut's as it was)
            blur = hhStep(lerp(0.6, 0.3, bound), lerp(2.5, 1.1, bound), rate);
            float h0 = hhHash(float2(column, seed));
            float segment = floor(run * fineness / 9.0 + h0 * 7.0);
            float h = hhHash(float2(column * 1.37 + segment, segment * 0.71 + seed));
            // (lane hair 2: near the hairline the strands thin out and shorten, wisps over the painted scalp, not a hard edge)
            float edgeK = saturate(cover * 1.25);
            // (hair 2) Clumps, lying along the strands three times as long as wide: some 3 mm across and, combed, ridges of some 9 mm; each evened out
            // where it is under two pixels, so the shine is broken at every distance at which it can be without speckle
            // (2027: loose hair lies in them too, and in locks of some 25 mm besides, which stand a little higher or lower than one another)
            float ca = placed > 0.5 ? clumpAcross : across;
            float cellRate = rate / fineness;
            float clumpN = 0.5;
            if (whorl > 0.5) clumpN = saturate(0.5 + (hhLocks(ca, doublings, run, 0.12, 0.03, seed * 1.3) - 0.5) * (1.0 - hhStep(0.45, 0.9, cellRate * 0.15))
                + (hhLocks(ca, doublings, run, 0.04, 0.012, seed * 2.9) - 0.5) * 1.2 * (1.0 - hhStep(0.45, 0.9, cellRate * 0.05))
                + (hhLocks(ca, doublings, run, 0.014, 0.006, seed * 4.1) - 0.5) * 0.8 * (1.0 - hhStep(0.45, 0.9, cellRate * 0.018)));
            else if (placed > 0.5) clumpN = saturate(0.5 + (hhNoise(float2(ca * 0.12, run * 0.04) + seed * 1.3) - 0.5) * (1.0 - hhStep(0.45, 0.9, cellRate * 0.15))
                + (hhNoise(float2(ca * 0.04, run * 0.013) + seed * 2.9) - 0.5) * 1.2 * (1.0 - hhStep(0.45, 0.9, cellRate * 0.05)));
            float stand = lerp(1.0, lerp(0.68, 1.12, clumpN), whorl);
            float reach = lerp(0.3, 1.05, h) * edgeK * stand * (1.0 - 0.15 * hhWet);
            float width = lerp(0.95, 0.35, layer) * lerp(0.55, 1.0, hhStep(0.0, 0.45, cover));
            float sparse = step(hhHash(float2(column * 0.37, seed + 4.1)), hhStep(0.0, 0.4, cover) * 1.1);
            alpha = saturate((reach - layer) * 8.0) * hhStrand(x, width) * sparse;
            // far: the strands' mean coverage, a little fuller (the eye sums the strands into a mass)
            float mean = saturate((0.95 * edgeK * stand - layer) * 3.5) * hhStep(0.0, 0.5, cover);
            if (hhShowcase > 0.5 && beard > 0.5)
            {
                // finer strands with gaps (the painted beard's skin shows between them), fewer in the outer layers, shorter and sparser toward the
                // beard's edge, so its outline is a fringe of hairs and not a cut-out; the far mean likewise thinner outside
                float fine = hhStrand(x, lerp(0.7, 0.28, layer) * lerp(0.6, 1.0, hhStep(0.0, 0.6, cover)));
                float few = step(hhHash(float2(column * 0.53, segment + seed + 2.7)), lerp(1.0, 0.5, layer) * hhStep(0.0, 0.8, cover));
                alpha = saturate((reach * lerp(0.75, 1.0, hhStep(0.2, 0.9, cover)) - layer) * 8.0) * fine * few;
                mean *= lerp(1.0, 0.6, layer) * hhStep(0.05, 0.8, cover);
                // (round 21: a moustache over the lip is seen edge-on, so its layers are averaged even with the coarser cells: the mean broken into
                // clumps a few millimetres across, so a dense moustache is tufts with gaps at its edge, not one even plate)
                float clump = hhNoise(p * 0.15 + seed * 1.7) * 0.7 + hhNoise(p * 0.45 + seed * 2.3) * 0.3;
                mean *= hhStep(0.3, 0.55, clump + (cover - 1.0) * 0.6 + (0.5 - layer) * 0.3);
            }
            alpha = lerp(alpha, mean, blur);
            strand = hhShowcase > 0.5 && beard > 0.5 ? lerp(h, hhNoise(p * 0.15 + seed * 1.7), blur) : lerp(h, lerp(0.5, clumpN, placed), blur);
            shade = lerp(lerp(0.8, 1.0, h), 0.9, blur) * lerp(1.0, lerp(0.55, 1.08, clumpN), whorl) * parting;
            // (showcase) a beard's inner layers lie in the shadow of the outer ones: the depth, not one flat tone
            if (hhShowcase > 0.5 && beard > 0.5) shade *= lerp(0.55, 1.0, layer) * lerp(0.7, 1.15, strand);
        }
        // the innermost layer closes over the scalp only where the hair stands thick (lane hair 2: well inside the hairline, so the line is feathered)
        // (hair 2: hair drawn up to a knot (its own strand place) closes later, at 0.65 to 0.95: its inner layer is the bound mass, not a short cut's scalp)
        if (layer < 0.2) alpha = max(alpha, hhStep(lerp(0.3, 0.65, bound), lerp(0.65, 0.95, bound), cover));
    }
    else if (kind < 3.5)
    {
        // a card: clumps of strands that come together toward the tips (lane hair 2), each strand ending at its own length (a blunt cut's within a
        // few hundredths), the root faded into the cap (col.b: the root's share of the card), a solid core where the card is a mass (col.g over 0.5)
        float ragged = uv2.x;
        // (hair 7) A hanging card (HairCards.Hang: vertex alpha under 0.99) has its own number (uv0.z), so its clumps are its own and not the same three on
        // every card (under a hat they lined up round the nape, a comb of even teeth); each clump ends at its own length, a tenth or so either way, every
        // strand within a fifth of it even in a blunt cut, and the ends thin out over a longer way. Other cards (a long beard's: number 0) as before.
        float hang = step(col.a, 0.99);
        seed += uv4.z * 61.7;
        float u = uv.x;
        along = uv.y;
        if (kind > 2.5) u += sin(uv.y * 17.0 + hhHash(float2(floor(uv.x * 4.0), seed)) * 6.28) * 0.035;
        float clumps = 3.0;
        float cu = u * clumps;
        float ci = floor(cu);
        float ch = hhHash(float2(ci, seed + 5.3));
        float cut = hang * 0.14 * hhHash(float2(ci, seed + 7.7));
        ragged = lerp(ragged, max(ragged, 0.22), hang);
        float gather = lerp(1.0, lerp(0.4, 0.62, ch), pow(saturate(along), 1.4));
        // (wet, pass 4: the clumps only a little tighter, so the gaps between them stay narrow and never show the light behind; wet reads darker)
        gather = lerp(gather, gather * 0.85, hhWet * hhStep(0.05, 0.3, along));
        float f = 0.5 + (frac(cu) - 0.5) / gather;
        float inClump = step(abs(f - 0.5), 0.5);
        float strandsIn = 7.0;
        float sx = saturate(f) * strandsIn;
        float column = floor(sx) + ci * 11.0;
        float x = frac(sx);
        blur = hhStep(0.6, 2.5, fwidth(sx));
        float h = hhHash(float2(column, seed + 3.1));
        float tip = 1.0 - ragged * lerp(h, sqrt(h), 0.5) * lerp(0.7, 1.0, ch) - 0.02 - cut;
        float edge = abs(uv.x - 0.5) * 2.0;
        float keep = step(hhHash(float2(column, seed + 9.7)) * 0.9, 1.0 - edge * edge);
        float fade = lerp(14.0, 7.0, hang);
        float soft = saturate((tip - uv.y) * fade);
        float one = keep * hhStrand(x, lerp(0.95, 0.4, uv.y)) * soft;
        // (hair 7: where a pixel holds many strands, a hanging card's clump thins as its strands end one by one, not at the one pixel's strand's end)
        float longest = 1.0 - 0.02 - cut, shortest = longest - ragged * lerp(0.7, 1.0, ch);
        float thinning = saturate((longest - uv.y) / (longest - shortest + 1.0 / fade));
        float mean = saturate(lerp(1.3, 0.8, uv.y) * (1.0 - edge * edge * 0.7)) * lerp(soft, thinning, hang);
        float a = lerp(one, mean, blur) * inClump;
        // the core: a mass, solid inside, strands only at its edges
        float core = saturate(col.g * 2.0 - 1.0);
        a = max(a, step(edge, core) * soft * hhStep(0.0, 0.15, core));
        // the root: faded in over its first part, strand by strand, so no line shows where the card leaves the cap
        float root = max(col.b, 1e-3);
        a *= hhStep(0.0, root * lerp(0.6, 1.4, h) * (1.0 - 0.6 * blur), uv.y);
        alpha = a;
        strand = lerp(h, 0.5, blur);
        shade = col.r * lerp(lerp(0.82, 1.0, hhHash(float2(column, seed + 1.3))), 0.92, blur) * lerp(0.85, 1.0, inClump * (1.0 - abs(f - 0.5)))
            * lerp(1.0, lerp(0.6, 1.0, inClump * (1.0 - 2.0 * abs(f - 0.5))), hhWet);
    }
    else if (kind < 4.5)
    {
        // a plait: three strands crossing, each a lobe, the grooves between them dark
        float lobe = frac(uv.y * 8.0);
        float twist = frac(uv.x * 3.0 + (frac(uv.y * 4.0) < 0.5 ? lobe : -lobe) * 0.5);
        float groove = abs(twist - 0.5) * 2.0;
        blur = hhStep(0.3, 1.0, fwidth(uv.y * 8.0));
        // (hair 2: its strands' own numbers and their fine noise even out once a strand is under a pixel: at a girl's 100 px they were speckle)
        float fineBlur = hhStep(0.3, 1.1, fwidth(uv.x * 30.0) + fwidth(uv.y * 300.0) * 0.2);
        shade = lerp(lerp(1.0, 0.45, pow(groove, 3.0)), 0.8, blur) * lerp(lerp(0.88, 1.0, hhNoise(uv * float2(60.0, 300.0))), 0.94, fineBlur);
        along = uv2.x;
        strand = lerp(hhHash(floor(uv * float2(30.0, 1.0))), 0.5 + 0.2 * sin(uv.y * 50.27 + uv.x * 6.28), fineBlur);   // (averaged: lobe by lobe)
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
        blur = hhStep(0.3, 1.1, fwidth(x));
        // (hair 2) Averaged, a knot is its turns, some nine across it (a tail's tube, nine bundles round it): each a band of its own number and a groove
        // between them, the groove evened out where a turn is under two pixels; not 70 strands' glitter. The fine noise along each strand evens out with
        // the strands: under a pixel it was the knot's speckle, raised to the 4th by its sheen mask.
        float coil = uv.x * 9.0;
        float turns = hhNoise(float2(coil, uv.y * 4.0 + seed));
        float groove = lerp(1.0 - 0.35 * pow(abs(frac(coil) - 0.5) * 2.0, 2.0), 0.88, hhStep(0.25, 0.5, fwidth(coil)));
        strand = lerp(hhHash(float2(floor(x), seed)), turns, blur);
        shade = col.r * lerp(0.75, 1.05, strand) * lerp(lerp(0.9, 1.0, hhNoise(float2(x, uv.y * 8.0))), 0.95, blur) * groove;
        along = 0.5;
    }
}

// (hair 2) Whether a fragment is hair bound up (a cap combed to its knot, a plait, a knot or a tail): the hair whose averaged strands carry their clumps'
// numbers and whose sheen and strand normal follow them; short cuts, loose hair and beards are drawn as before. uv4: HairStrands's.
// (2027: a cap combed from its whorl too)
float HairBound(float4 uv4, float kind) { return kind < 0.5 ? step(5.0, uv4.z) : (kind > 3.5 && kind < 4.5) || (kind > 5.5 && kind < 6.5) ? 1.0 : 0.0; }

// (hair 2) The highlight of bound hair where a pixel holds many strands: broken by the clumps (`strand` is the clump's number there) and dimmer, since
// the strands of a clump never all lie at the one angle; near (blur 0) each strand's highlight, as before. Other hair: 1.
float HairSheen(float strand, float blur, float bound) { return lerp(1.0, lerp(1.0, lerp(0.25, 1.05, strand * strand), blur), bound); }

// Where the strand highlights fall: a plait's and a knot's strands cross the mass's axis, so only the lobes' crests catch them; elsewhere everywhere.
float HairSpecMask(float kind, float shade)
{
    // (lane hair 2: coils scatter the light every way, so a curly shell has a broad sheen, not glints)
    if (kind > 0.5 && kind < 1.5) return 0.3;
    return kind > 3.5 && kind < 6.5 && (kind < 4.5 || kind > 5.5) ? pow(saturate(shade), 4.0) * 0.6 : (kind > 4.5 && kind < 5.5 ? 0.3 : 1.0);
}

// (hair 4) Hanging cards (HairCards.Hang marks them: vertex alpha under 0.99, their ring's depth in the mass; a long beard's cards keep 1, as before).
// Under a hat they are the outermost hair, straight down from the brim, and with the sun and the eye both low every strand of a card stood square to
// the half-vector: the strand highlight lay over the whole card at its peak, the sun's colour over dark hair, a pale woven sheet (the ashigaru's
// jingasa). So a card's strands lean in and out of it by their own numbers and drift along their length (the highlight breaks into strands), the
// highlight where strands are averaged is their mean (half), the white lobe on dark hair is a glint (a tenth of it on black, half on fair) and the
// coloured one a little less on dark hair, and the inner rings lie in the outer ones' shade, as a shell's inner layers do.
float HairHangCard(float kind, float colA) { return step(1.5, kind) * step(kind, 3.5) * step(colA, 0.99); }

// The highlights' shift along the strand (the cuticle's tilt and, on a hanging card, the strand's own lean in and out of the card).
float HairShift(float hang, float strand, float along, float blur)
{
    float lean = (strand - 0.5) * 0.7 + 0.22 * sin(along * 9.0 + strand * 37.0);
    return lerp((strand - 0.5) * 0.2, lean * (1.0 - blur), hang);
}

// The white and the coloured highlight's share on a hanging card (1, 1 elsewhere), by the hair's fairness (its albedo without the strand's shade).
float2 HairCardSpec(float hang, float3 albedo, float shade, float blur)
{
    float fair = saturate(dot(albedo / max(shade, 1e-3), float3(0.2126, 0.7152, 0.0722)) * 6.0);
    return lerp(float2(1.0, 1.0), float2(lerp(0.1, 0.5, fair), lerp(0.3, 1.0, fair)) * lerp(1.0, 0.5, blur), hang);
}

// (2027) The highlights' share on a loose cap (1, 1 elsewhere), as on a hanging card by the hair's fairness: on dark hair a dim glint along the strands, not a glaze.
float2 HairCapSpec(float4 uv4, float kind, float3 albedo, float shade)
{
    float fair = saturate(dot(albedo / max(shade, 1e-3), float3(0.2126, 0.7152, 0.0722)) * 6.0);
    return lerp(float2(1.0, 1.0), float2(lerp(0.2, 0.6, fair), lerp(0.45, 0.9, fair)), step(20.0, uv4.z) * step(kind, 0.5));
}

// (2027) And its strands' lean in and out of it, near and, clump by clump, far: the highlight falls in broken pieces and not in one ring round the crown.
float HairCapShift(float4 uv4, float kind, float strand) { return step(20.0, uv4.z) * step(kind, 0.5) * (strand - 0.5) * 0.45; }

// A hanging card's light by its ring's depth (0.6 the innermost, 1 the outermost) and its strand's own (1 elsewhere).
float HairCardOcclusion(float hang, float colA, float strand, float blur) { return lerp(1.0, colA / 0.98 * lerp(lerp(0.9, 1.0, strand), 0.95, blur), hang); }

// The hair's colour: the man's, a strand's own tone, grey hair by hair (salt and pepper) with age, darker at the root and lighter toward the tips (sun
// and wear). Where a pixel holds several strands (blur) the greys and tones are their mean: an even salt and pepper at a distance, not speckle.
float3 HairAlbedo(float3 hair, float3 grey, float greyShare, float strand, float along, float shade, float kind, float3 vertexColour, float blur)
{
    if (kind > 4.5 && kind < 5.5) return vertexColour;
    float isGrey = lerp(step(hhHash(float2(strand * 91.7, 3.3)), greyShare - 1e-4), greyShare, blur);
    float3 c = lerp(hair, grey, isGrey) * lerp(lerp(0.85, 1.15, frac(strand * 7.31)), 1.0, blur);
    float card = step(1.5, kind) * step(kind, 3.5);
    float t = saturate(along);
    c *= lerp(lerp(0.8, 1.06, t), lerp(0.72, 1.22, t), card);
    // (a near-black's tips go a little warm brown, which a product alone cannot give; pass 4: in linear colour, an eighth of the gamma-era add, which
    // otherwise drew a black fringe's tips grey, the Colosseum retiarius's pageboy)
    c += card * t * t * float3(0.0045, 0.0028, 0.0015) * (1.0 - isGrey);
    return c * shade;
}

// (12-26, The Last Night) Soot in the hair of whoever is in a burnt place (Showcase/Fx/FireSoot.cs sets _HacsHairSoot, 0 everywhere else: nothing): his cloth, skin and
// face wore it and his hair none, and a man of 49, a quarter of whose hairs are grey, read from behind as white-haired under that night's exposure. What is lighter
// than soot is dulled toward it, strand by strand unevenly, so near him single grey hairs still show and from three metres the mass is dark; black hair stays as it is.
float _HacsHairSoot;
float HairSootShare(float strand, float blur) { return saturate(_HacsHairSoot * lerp(lerp(0.55, 1.0, frac(strand * 13.7)), 0.95, blur)); }
float3 HairSoot(float3 albedo, float strand, float blur)
{
    float3 soot = float3(0.022, 0.020, 0.019) + albedo * 0.12;
    return lerp(albedo, min(albedo, soot), HairSootShare(strand, blur));
}

// (lane hair 3) Wet hair: darker (water fills the gaps between the strands) and glossier.
float3 HairWet(float3 albedo) { return albedo * lerp(1.0, 0.45, hhWet); }
// (pass 4: wet, the highlights narrow (HairShade) rather than brighten: on dark hair the light is mostly highlight, and a brighter one read lighter, not wet)
float HairWetShine() { return 1.0 + 0.25 * hhWet; }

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
    float s1 = pow(sqrt(saturate(1.0 - th1 * th1)), lerp(110.0, 260.0, hhWet)) * hhStep(-1.0, 0.0, th1);
    float s2 = pow(sqrt(saturate(1.0 - th2 * th2)), lerp(36.0, 110.0, hhWet)) * hhStep(-1.0, 0.0, th2);
    float3 spec = (s1 * spec1 + s2 * spec2 * saturate(albedo * 3.0 + 0.1)) * lightColour * saturate(nl * 0.6 + 0.5) * specMask;
    return (albedo * (lightColour * wrap + ambient) + spec) * occlusion;
}

// (hair 5) The sky's sheen on the strands. In shade the hair's highlights came from the sun and the fires alone, so the back of a topknot turned from
// the sun was one black patch, its comb unseen. A strand reflects what lies on its cone (the directions at the eye's angle to the strand, on its
// other side); the sky lights that cone where it looks up. So the sky's light from the cone's most upward direction (HairSkyDir: its colour the
// ambient's there) through the coloured lobe and a little of the white one, by the same masks and caps as the sun's (a hanging card's included),
// each strand's own share (so the comb and the clumps read) and the mass's facing: broad and dim, a few hundredths of the sky, so in sun it adds
// next to nothing and black hair stays black.
float3 HairSkyDir(float3 N, float3 T, float3 V, float shift)
{
    float3 t = normalize(T + N * (-0.12 + shift));
    float c = -dot(V, t);
    float3 up = float3(0.0, 1.0, 0.0);
    float3 p = up - t * dot(up, t);
    if (dot(p, p) < 1e-4) p = N - t * dot(N, t);
    p = normalize(p);
    return normalize(t * c + p * sqrt(saturate(1.0 - c * c)));
}

// A strand's own share of the sky's sheen: its number near, their mean where a pixel holds several.
float HairSkyOwn(float strand, float blur) { return lerp(lerp(0.35, 1.45, strand), 1.0, blur * 0.6); }

float3 HairSkySheen(float3 albedo, float3 N, float3 D, float3 sky, float occlusion, float own, float spec1, float spec2, float specMask)
{
    float facing = saturate(dot(N, D) * 0.6 + 0.5);
    return (spec1 * 0.15 + spec2 * saturate(albedo * 3.0 + 0.1)) * max(sky, 0.0) * (facing * own * specMask * occlusion * 0.35);
}

#endif
