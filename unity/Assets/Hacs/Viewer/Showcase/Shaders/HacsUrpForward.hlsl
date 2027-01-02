// The forward pass's fragment of the showcase shaders: the shader's HacsSurface fills HacsSurf, then URP's physically based lighting (the sun with its
// cascaded soft shadows, the ambient SH of the sky, the reflection probe, screen space ambient occlusion), plus the two things URP's lit shader has not:
// a soft wrap of the sun round the terminator (skin: light scattered under it, by channel; its two specular lobes; a bare body's mottle, oil and grain,
// HacsSkinDetail) and a grazing sheen of the sky (a horse's coat). Fog last.
#ifndef HACS_URP_FORWARD_INCLUDED
#define HACS_URP_FORWARD_INCLUDED

#ifdef HACS_FINISH
// (F5) The armour's finish, after the user's references (bright polished harness with gilt brass borders; deep lacquer, gilt crest, silk lacing). The parity
// shader's surface says what a part is made of (its paint, how much metal); this says how the armourer left it. Geometry and placement are untouched.
float4 _HacsSteel;    // x the polish's streaks (the brushing's fine grooves tilt the light), y scratches, z edges rubbed bright, w the least smoothness of polished plate
float4 _HacsGilt;     // rgb gilt brass's colour, a how strongly it catches the sun (0: the finish off)
float4 _HacsLacquer;  // x the lacquer's clear coat, y its smoothness, z how much its colour deepens, w the silk lacing's sheen
#endif

// (live9) What a metal mirrors below its horizon: the probe stands over the fight and sees the open meadow lit by the sun, olive and as bright as the
// storm's deck, so plate and helmets took a strong green sheen from it. A man's plate looking down sees the ground at his feet instead: trodden, shaded
// by the men and their legs, duller and less green. x the ground's colour kept (0 grey, 1 the probe's), y its light kept, z the share (0: the probe's ground as it is)
float4 _HacsSteelGround;
// (final) the sky's fill on the figures over the land's, less one (0: the land's own): PlaceWeatherLook.FigureFill. Under a storm's low fill the men in cloud
// shade and their shaded sides drew near black, where the eye still reads a man by the sky's light on him
float _HacsFigureFillMore;
// (skin's knee and the most of it, in the scene's light before the exposure: ShowcaseDirector.Meter; zero: none)
float4 _HacsSkinRoll;
// (final, all scenes) What makes a man in shade a black cut-out, measured: the casts' blacks are the page's paint, #120d0a lacquer and #1c1c20 cloth, 0.005 and
// 0.012 of the light in linear, where no real black is under 0.03 (black cloth 0.03 to 0.04, lacquer 0.03 to 0.05, soot 0.03): three to eight times too dark,
// so in shade they fall under the tone curve's toe together while the ground beside them (0.15 to 0.3) keeps its tone. x: the darkest a figure's surface is
// (the paint's light joined to it in quadrature: at 0.018, 0.005 becomes 0.019, 0.05 becomes 0.053, 0.3 stays 0.3; its hue kept); 0: the paint as it is.
// Seen in the player at Sekigahara: at 0.035 the ashigaru's black-indigo lacquer read lavender beside grass the frame holds bright; 0.018 keeps it a black with form.
// z: how many times its own light a paint's hue is scaled in that lift. w: the most gloss of a hat's or helmet's lacquer (0: the harness's).
// y: how far a hat's or helmet's dark iron is kept from the harness's white polish (see HacsFinish). The screen's occlusion was tried given back to the men
// and measured at Sekigahara: it takes nothing to speak of from them (the same share of dark pixels), so there is no such term.
// Figures: the skinned shaders, the finished ones (helm, armour, kit) and those that say HACS_FIGURE (the face; weapons and shields: a matchlock's barrel, a cannon).
float4 _HacsFigureLight;
// x: the least grazing sheen of a figure's cloth (what is not skin and not metal). A modelled kit's cloth has 0.5; a crowd man's whole dress had the bare body's
// 0.15, so black cloth in shade had nothing to show an arm against a chest by. The sheen is the sky's and the sun's own light on the nap, no light added.
float4 _HacsFigureLight2;
// (final, Edo pass 3) a cool rim where a figure faces the sky, a night finish's (PlaceWeatherLook.Rim); zero: none
float4 _HacsNightRim;
half3 HacsSteelGroundFix(half3 env, half3 r)
{
    half below = half(smoothstep(0.08, -0.45, r.y)) * half(_HacsSteelGround.z);
    half lum = dot(env, half3(0.2126, 0.7152, 0.0722));
    return lerp(env, lerp(lum.xxx, env, half(_HacsSteelGround.x)) * half(_HacsSteelGround.y), below);
}

// (live11) And what it mirrors above: the probe's open sky, a clear blue overhead, made the steppe's conical helmets mirror chrome. Worn plate under an
// open sky shows a dull, paler band of it: the sky looked up at flattened toward its horizon (w: the height kept, 1 as it is), x its colour kept (0 grey),
// y its light kept, z the share (0: the probe's sky as it is)
float4 _HacsSteelSky;
half3 HacsSteelSkyFix(half3 env, half3 envHorizon, half3 r)
{
    half above = half(smoothstep(0.08, 0.3, r.y)) * half(_HacsSteelSky.z);
    half lum = dot(envHorizon, half3(0.2126, 0.7152, 0.0722));
    return lerp(env, lerp(lum.xxx, envHorizon, half(_HacsSteelSky.x)) * half(_HacsSteelSky.y), above);
}

#if defined(HACS_FINISH) || defined(HACS_SKIN_DETAIL) || defined(HACS_HANDS)
// (the value noise the armour's finish and a bare body's skin are made of)
float HacsFinishHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float HacsFinishNoise(float3 x)
{
    float3 c = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(HacsFinishHash(c), HacsFinishHash(c + float3(1, 0, 0)), f.x), lerp(HacsFinishHash(c + float3(0, 1, 0)), HacsFinishHash(c + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(HacsFinishHash(c + float3(0, 0, 1)), HacsFinishHash(c + float3(1, 0, 1)), f.x), lerp(HacsFinishHash(c + float3(0, 1, 1)), HacsFinishHash(c + float3(1, 1, 1)), f.x), f.y), f.z);
}
// (lane 6) The phone tier's value noise: one bilinear fetch of a 256x256 RG noise texture (HacsPhoneShading: G the noise, R the same noise 37, 17
// texels on, so one fetch gives two z slices) in place of eight hashes; the same look at the scale it is seen on a phone. _HacsPhone is a global
// (1 at the iPhone tier): a uniform branch, no extra variants, and no change to the generated .shader files.
TEXTURE2D(_HacsNoise); SAMPLER(sampler_HacsNoise);
float _HacsPhone;
float HacsFinishNoiseTex(float3 x)
{
    float3 p = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    float2 uv = (p.xy + float2(37.0, 17.0) * p.z) + f.xy;
    float2 rg = SAMPLE_TEXTURE2D_LOD(_HacsNoise, sampler_HacsNoise, (uv + 0.5) / 256.0, 0).yx;
    return lerp(rg.x, rg.y, f.z);
}
float HacsNoise(float3 x)
{
    UNITY_BRANCH if (_HacsPhone > 0.5) return HacsFinishNoiseTex(x);
    return HacsFinishNoise(x);
}
#endif

float4 _HacsSkinShine;   // (skin) x the sun's satin, y the sky's mirror, z the glint, w how dark the hollows (SkinMaps.Shine)

#if defined(HACS_SKIN_DETAIL) || defined(HACS_ARMOUR) || defined(HACS_HANDS)
// (skin) A bare body's skin, made here, laid by its rest point, so it stays on him as he moves; `joint` is how much of a joint a point is. Real skin is not one colour: blood shows through in slow patches and more over the joints (elbows, knees, the shoulders; not the neck),
// melanin and carotene make the rest a little more sallow; its oil lies in patches; its grain (the creases and pores' few millimetres) breaks the light.
// The grain is a height, turned into the shading normal by its rise from pixel to pixel (Mikkelsen's surface gradient: no tangents needed), and left out
// where a pixel is wider than it (a man a few metres off, the crowd), so it never shimmers. Three noise calls, six more close to (on the phone one fetch each).
static const float HacsSkinMottleScale = 14.0;            // the slow patches: about 7 cm, and a third of that
static const float3 HacsSkinFlush = float3(1.0, 0.80, 0.78); // the colour blood adds (a multiple of the linear albedo)
static const float HacsSkinMottle = 0.35;                  // how far the patches go toward flushed or sallow
static const float HacsSkinJoint = 0.5;                    // how much a joint is flushed
static const float HacsSkinGrainScale = 380.0;             // the grain: about 2.6 mm
static const float HacsSkinGrainHeight = 0.00012;          // m
static const float HacsSkinRippleScale = 70.0;             // a softer relief under it: about 1.4 cm
static const float HacsSkinRippleHeight = 0.0005;          // m

// One pixel's steps over the skin, taken before any branch (a gradient may not be taken inside one): in the world, at rest and in the skin's map.
struct HacsSkinStep { float3 worldX, worldY, rest, restX, restY; float2 mapX, mapY; float joint; };
HacsSkinStep HacsSkinSteps(Varyings i)
{
    HacsSkinStep a = (HacsSkinStep)0;
    a.worldX = ddx(i.positionWS); a.worldY = ddy(i.positionWS);
#ifdef HACS_ARMOUR
    // (moved by his place in the bones' buffer, so no two men of one body wear the same mottle: HacsUrp.hlsl does the same for a body drawn alone)
    a.rest = i.restOS + frac(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) * float3(0.0618, 0.0377, 0.0291)) * 7.0;
    a.mapX = ddx(i.uv.xy); a.mapY = ddy(i.uv.xy);
#elif defined(HACS_HANDS)
    // (a hand is made anew in each posture: its skin's detail lies on its sheet, HandSkin.cs, in metres; a foot's the same)
    float2 wide = i.uv1.x > 1.5 ? float2(0.13, 0.58) : float2(0.236, 0.236);
    a.rest = float3(i.uv1.yz * wide, i.uv1.x);
    a.mapX = ddx(i.uv1.yz); a.mapY = ddy(i.uv1.yz);
    a.restX = float3(a.mapX * wide, 0); a.restY = float3(a.mapY * wide, 0);
    return a;
#else
    a.rest = i.uv.xyz;
    a.joint = i.uv.w;
#endif
    a.restX = ddx(a.rest); a.restY = ddy(a.rest);
    return a;
}
// The normal n of a surface that rises by dx and dy (m) over the pixel's two steps.
half3 HacsRisen(float3 n, HacsSkinStep a, float dx, float dy)
{
    float3 r1 = cross(a.worldY, n), r2 = cross(n, a.worldX);
    float det = dot(a.worldX, r1);
    float3 rise = (det < 0 ? -1.0 : 1.0) * (dx * r1 + dy * r2);
    return half3(normalize(abs(det) * n - rise));
}

#ifdef HACS_ARMOUR
// (skin) The anatomy under a man's skin (SkinRelief.cs): the muscles' and the bones' rise over the body's broad form, one pair of maps for every body, and how much of
// each his own body shows, by region (_SkinBuild: x the muscle, y the bone; trunk and neck, upper arm, forearm, thigh, shin). It turns the one shading normal, by
// which the sun, the sky, the skin's scattering and both its lobes are all worked; hollows are shut from the sky, and dull, and taut skin over bone and muscle shines.
TEXTURE2D(_SkinSlopes);   // (both read by the pipeline's own sampler: the armour is near the sixteen a phone allows)
TEXTURE2D(_SkinForm);
float4 _SkinBuild[5];
void HacsSkinRelief(float2 map, float4 lies, inout HacsSkinStep a, inout HacsSurf s, out float own)
{
    // which part, and how far along it, by the map's own layout (skindetail.js): the skin's paint is its own but for the neck's top and the wrists, which meet a face and hands
    float2 at = map * float2(1024.0, 512.0);
    int region = 0;
    own = 1;
    if (at.x > 512.0)
    {
        region = 1 + (int)clamp((at.x - 512.0) / 128.0, 0.0, 3.0);
        float along = frac(at.y / 192.0);
        if (region == 2) own = 1.0 - smoothstep(0.78, 0.97, along);
    }
    else if (at.y > 384.0) own = 1.0 - smoothstep(0.1, 0.5, (at.y - 384.0) / 128.0);
    float2 shows = _SkinBuild[region].xy;
    s.broadWS = s.glossWS = s.normalWS;
    s.satin = 0.6h;
    float pixel = max(length(a.worldX), length(a.worldY));
    float fade = saturate((0.016 - pixel) / 0.010);
    if (fade <= 0) return;
    float4 slopes = SAMPLE_TEXTURE2D_GRAD(_SkinSlopes, sampler_LinearClamp, map, a.mapX, a.mapY);
    float4 form = SAMPLE_TEXTURE2D_GRAD(_SkinForm, sampler_LinearClamp, map, a.mapX, a.mapY);
    float2 rise = (slopes.xy * shows.x + slopes.zw * shows.y) * 0.001 * fade * float2(1024.0, 512.0);
    // (how the map lies on the skin is the vertices' own, SkinCoords.cs, smooth over the triangles: taken from pixel to pixel each triangle was a facet. No steeper than about 37 degrees)
    float3 n = s.normalWS;
    float3 slope = rise.x * lies.xyz + rise.y * lies.w * cross(n, lies.xyz);
    slope -= n * dot(n, slope);
    s.normalWS = half3(normalize(n - slope / sqrt(1.0 + dot(slope, slope) / 0.5625)));
    // (a muscle's shine is sharper than its shade; a bone's is not, its skin lies dry and thin over it: a collar bone was a polished bar)
    float2 lean = abs(slopes.xy) * shows.x, bony = abs(slopes.zw) * shows.y;
    float sharper = lerp(1.6, 0.9, saturate((bony.x + bony.y) / max(lean.x + lean.y + bony.x + bony.y, 1e-4)));
    s.glossWS = half3(normalize(n - sharper * slope / sqrt(1.0 + dot(slope, slope) / 0.5625)));
    float stands = clamp(dot(form.xy * 2.0 - 1.004, shows) * fade, -1.0, 1.0);
    float hollow = saturate(-stands), proud = saturate(stands);
    s.occlusion *= half(1.0 - 0.55 * hollow);
    s.albedo *= half3(lerp(float3(1, 1, 1), float3(0.74, 0.62, 0.58), hollow * 0.6));
    s.smoothness = half(s.smoothness + 0.10 * proud - 0.14 * hollow);
    // (at the neck's top and the wrists the plain skin's, which the face's skirt and the hands begin with)
    // (how dry he is, one for the whole man, the trunk's: by each part's own, trunk and arm met in a hard edge over the shoulder)
    s.satin = half(lerp(0.6, saturate(0.6 + 0.55 * proud) * (1.0 - 0.9 * hollow) * (1.0 - 0.45 * saturate(_SkinBuild[0].y)), own));
    s.hollow = half(hollow);
    a.joint = form.z * own;
}
#endif

#ifdef HACS_HANDS
// (skin) A bare hand's and foot's own anatomy (HandSkin.cs), lit as the body's: the tendons, veins and knuckles as much as he is lean (_SkinHand, over an ordinary man's), and what every hand
// has, the joints' folds, the palm's creases and its paler skin, the nails. Where the hand leaves the wrist it is the plain skin the forearm ends in.
TEXTURE2D(_HandSlopes);
TEXTURE2D(_HandForm);
float4 _SkinHand;
void HacsHandRelief(float4 sheet, inout HacsSkinStep a, inout HacsSurf s, out float own)
{
    bool foot = sheet.x > 1.5;
    own = foot || sheet.y > 0.75 ? 1.0 : smoothstep(0.03, 0.12, sheet.z);
    s.broadWS = s.glossWS = s.normalWS;
    s.satin = 0.6h;
    float pixel = max(length(a.worldX), length(a.worldY));
    float fade = saturate((0.008 - pixel) / 0.005) * sheet.w, fine = saturate((0.0024 - pixel) / 0.0016) * sheet.w;
    float4 form = SAMPLE_TEXTURE2D_GRAD(_HandForm, sampler_LinearClamp, sheet.yz, a.mapX, a.mapY);
    float nail = saturate(form.a / 0.7) * sheet.w, edge = saturate(form.a * 4.0 - 3.0) * sheet.w, pale = form.b * (foot ? 0.0 : 1.0);
    float2 shows = float2(saturate((0.35 + _SkinHand.x) / 1.3) * 1.3, _SkinHand.y);
    if (fade > 0)
    {
        float4 slopes = SAMPLE_TEXTURE2D_GRAD(_HandSlopes, sampler_LinearClamp, sheet.yz, a.mapX, a.mapY);
        float2 rise = (slopes.xy * shows.x * fade + slopes.zw * fine) * 0.001 * 512.0;
        float dx = dot(rise, a.mapX), dy = dot(rise, a.mapY);
        s.normalWS = HacsRisen(s.broadWS, a, dx, dy);
        s.glossWS = HacsRisen(s.broadWS, a, 1.3 * dx, 1.3 * dy);
    }
    float stands = clamp((form.r * 2.0 - 1.004) * shows.x * fade, -1.0, 1.0);
    float hollow = saturate(-stands), proud = saturate(stands);
    s.occlusion *= half(1.0 - 0.4 * hollow);
    s.albedo *= half3(lerp(float3(1, 1, 1), float3(0.74, 0.62, 0.58), hollow * 0.6));
    s.albedo *= half3(lerp(float3(1, 1, 1), float3(1.157, 1.05, 1.01), pale));
    s.albedo *= half3(lerp(float3(1, 1, 1), float3(0.88, 0.68, 0.65), form.g * 0.6 * sheet.w));
    s.albedo = half3(lerp(s.albedo * lerp(float3(1, 1, 1), float3(1.13, 0.98, 0.95), nail), dot(s.albedo, float3(0.3, 0.6, 0.1)) * float3(1.45, 1.38, 1.25), edge * 0.7));
    s.smoothness = half(lerp(s.smoothness + 0.10 * proud - 0.14 * hollow, 0.62, nail));
    s.satin = half(lerp(0.6, saturate(0.6 + 0.55 * proud) * (1.0 - 0.9 * hollow) * (1.0 - 0.45 * saturate(shows.y)) * (1.0 - 0.35 * pale), own));
    s.hollow = half(hollow * own);
}
#endif

void HacsSkinDetail(HacsSkinStep a, float own, inout HacsSurf s)
{
    float3 p = a.rest;
    float m = HacsNoise(p * HacsSkinMottleScale) * 0.65 + HacsNoise(p * (HacsSkinMottleScale * 3.1) + 5.3) * 0.35;
    // flushed where m is high or at a joint, sallow (a little yellower, a little darker) where it is low
    float flush = saturate((m - 0.45) * 2.5) * HacsSkinMottle + saturate((a.joint - 0.25) * 4.0) * HacsSkinJoint;
    float sallow = saturate((0.45 - m) * 2.5) * HacsSkinMottle;
    s.albedo *= lerp(float3(1, 1, 1), lerp(float3(1, 1, 1), HacsSkinFlush, saturate(flush)) * lerp(float3(1, 1, 1), float3(0.93, 0.92, 0.84), sallow), own);
    // the grain and the ripple: a height (m), faded by the pixel's width on the skin
    float pixel = max(length(a.worldX), length(a.worldY));
    float grainFade = saturate(2.0 - pixel / 0.0009), rippleFade = saturate(2.0 - pixel / 0.004);
    float dx = 0, dy = 0, grain = 0.5;
    UNITY_BRANCH if (rippleFade > 0)
    {
        float3 q = p * HacsSkinRippleScale + 3.0;
        float here = HacsNoise(q);
        dx = (HacsNoise(q + a.restX * HacsSkinRippleScale) - here) * HacsSkinRippleHeight * rippleFade;
        dy = (HacsNoise(q + a.restY * HacsSkinRippleScale) - here) * HacsSkinRippleHeight * rippleFade;
    }
    UNITY_BRANCH if (grainFade > 0)
    {
        float3 q = p * HacsSkinGrainScale + 11.0;
        grain = HacsNoise(q);
        dx += (HacsNoise(q + a.restX * HacsSkinGrainScale) - grain) * HacsSkinGrainHeight * grainFade;
        dy += (HacsNoise(q + a.restY * HacsSkinGrainScale) - grain) * HacsSkinGrainHeight * grainFade;
    }
    s.normalWS = HacsRisen(s.normalWS, a, dx, dy);
    // the oil: smoother and sharper in patches, a little duller in the creases of the grain
    float oil = HacsNoise(p * 9.0 + 17.0);
    s.smoothness = s.smoothness + ((oil - 0.5) * 0.16 - (0.5 - grain) * 0.06 * grainFade) * own;
    s.oily = max(s.oily, saturate(oil * 1.6 - 0.6) * 0.35 * own);
    s.wet = lerp(1.0, saturate(oil * 1.4 - 0.2), own);
}
#endif

#ifdef HACS_FINISH
// (lane 6, iPhone) Its locals are float, not half: on Metal half is real min precision, and FXC turned the step()s and comparisons of min16 values
// into integer masks it then rejected ("Incompatible min precision type ... Expected int or uint": every Armour and Helm forward variant with the
// additional lights' shadows failed to build for iOS). On the PC half was float already: nothing drawn changes.
void HacsFinish(Varyings i, inout HacsSurf s, float lace)
{
    if (_HacsGilt.a <= 0) return;
    float3 c = s.albedo;
    float coat = s.coat, metallic = s.metallic;
    float top = max(c.r, max(c.g, c.b)), low = min(c.r, min(c.g, c.b));
    float vivid = (top - low) / max(top, 1e-3);
    float metal = saturate((metallic - 0.3) * 5.0);
    // yellow metal is gilt brass; grey metal is steel; what is not metal and is dark or deep-coloured, and is not the lacing, is lacquer
    float gilt = metal * saturate(vivid * 3.0 - 0.75) * step(c.b * 1.3, c.r) * step(c.g, c.r * 1.05) * step(c.r * 0.45, c.g);
    float steel = metal * (1.0 - saturate(vivid * 4.0 - 0.4));
#ifdef HACS_ARMOUR
    // (not the plates inside cloth over plates, _Fabric's back faces: dull iron, not the polished harness)
    if (_Fabric > 0.5 && s.facing < 0) steel = 0;
#endif
    float3 at = i.restOS;
#ifdef HACS_KIT
    // (a kit's mail is its own surface's)
    if (i.uv1.w > 4.5 && i.uv1.w < 5.5) steel = 0;
    // (and the plates inside a brigandine: dull munition iron, not the polished harness)
    if (i.uv1.w > 9.5 || (i.uv1.w > 5.5 && i.uv1.w < 6.5 && s.facing < 0)) steel = 0;
#endif
    // (final, all scenes: blackened iron is not white harness. The polish below makes any grey metal a bright mirror, whatever its paint: an ashigaru's iron
    // jingasa, painted near black, drew as a white disc, its flat brim one mirror of the sky. On a hat or a helmet a dark paint (under 0.06 linear, none of it
    // from 0.18) keeps its colour, takes a dim broad gloss and is mostly lacquer, not bare metal)
    float black = 0;
#if !defined(HACS_ARMOUR) && !defined(HACS_KIT)
    black = steel * (1.0 - smoothstep(0.06, 0.18, top)) * saturate(_HacsFigureLight.y);
    // (a hat of lacquer or blackened iron says so itself, uv1.z: HelmetMeshes.Hat, whatever its paint)
    bool hat = i.uv1.z > 0.5;
    if (hat) black = steel;
    steel -= black;
    if (black > 0)
    {
        s.metallic = lerp(s.metallic, 0.3, black);
        s.smoothness = lerp(s.smoothness, min(s.smoothness, _HacsFigureLight.w > 0 ? _HacsFigureLight.w : 0.6), black);
        s.coat *= 1.0 - 0.7 * black;
        if (hat)
        {
            // worn urushi in the field: no metal in it, a broad dim light, no clear coat's mirror
            s.metallic *= 1.0 - black;
            s.smoothness = min(s.smoothness, 0.42);
            s.coat *= 1.0 - black;
        }
    }
#endif
#ifdef HACS_KIT
    // (a harness's steel in its wearer's finish, slot 6 of HacsKitVert.hlsl, blackened: the polish below made it as white as a bright one. Black from the forge and oil, a satin gloss, and
    // where a plate turns, on its ridges and rolled rims, worn through to the steel)
    float slot = i.uv1.x > 14.5 ? i.uv1.x - 16.0 : i.uv1.x;
    if (steel > 0 && abs(slot - 6.0) < 0.5)
    {
        black = steel * (1.0 - smoothstep(0.06, 0.18, top));
        steel -= black;
        float bend = length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-5);
        float bare = smoothstep(60.0, 220.0, bend) * (0.35 + 0.65 * HacsNoise(at * 37.0));
        s.albedo = lerp(s.albedo, lerp(half3(0.026, 0.027, 0.030) * (0.8 + 0.4 * HacsNoise(at * 9.0 + 11.0)), half3(0.36, 0.37, 0.39), bare), black);
        s.metallic = lerp(s.metallic, lerp(0.30, 0.9, bare), black);
        s.smoothness = lerp(s.smoothness, 0.62, black);
        s.coat *= 1.0 - 0.8 * black;
    }
#endif
    if (steel > 0)
    {
        // the polish: fine grooves along the plate, a few longer scratches across them; they tilt the shading normal, so the reflections streak
        float groove = HacsNoise(at * float3(900.0, 14.0, 900.0)) - 0.5;
#ifdef HACS_KIT
        // (a modelled kit's plates have metres of their own, uv: hairlines a third of a mm wide, each piece polished its own way, gone before a pixel is as wide as a few)
        float turned = i.uv1.y * 2.4;
        float2 along = float2(i.uv.x * cos(turned) - i.uv.y * sin(turned), i.uv.x * sin(turned) + i.uv.y * cos(turned));
        float seen = saturate(2.0 - max(fwidth(i.uv.x), fwidth(i.uv.y)) * 1500.0);
        float scratch = 0.45 * seen * pow(saturate(HacsNoise(float3(along.x * 34.0, along.y * 1500.0, i.uv1.y)) * HacsNoise(at * 23.0 + 3.0) * 1.9 - 0.25), 3.0);
#else
        float scratch = pow(saturate(HacsNoise(at * float3(60.0, 700.0, 60.0) + 7.0) * HacsNoise(at * 23.0 + 3.0) * 1.9 - 0.25), 3.0);
#endif
        s.normalTS = normalize(half3(s.normalTS.x + groove * _HacsSteel.x * steel, s.normalTS.y + scratch * _HacsSteel.y * steel, s.normalTS.z));
        // slow clouds of duller and brighter polish, and the edges of a plate rubbed bright (where the surface turns fast)
        float cloud = HacsNoise(at * 9.0 + 11.0) * 0.6 + HacsNoise(at * 31.0) * 0.4;
        float turn = length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-5);
        float rubbed = smoothstep(25.0, 90.0, turn) * _HacsSteel.z;
        // (bright white harness, not chrome: the mirror a little blurred, _HacsSteel.w its smoothness; the steel's own neutral, slightly warm colour; a broad soft lobe of the sun)
        s.smoothness = lerp(s.smoothness, saturate(_HacsSteel.w * (0.935 + 0.033 * cloud) - scratch * 0.2 + rubbed * 0.12), steel);
        float3 white = half3(0.76, 0.79, 0.83) * (0.905 + 0.07 * cloud + rubbed * 0.3);
        s.albedo = lerp(s.albedo, white, steel * 0.85);
        s.metallic = lerp(s.metallic, 0.94, steel);
        s.coat *= 1.0 - 0.7 * steel;
        s.gilt = max(s.gilt, steel * 0.12 * _HacsGilt.a);
    }
    if (gilt > 0)
    {
        s.albedo = lerp(s.albedo, _HacsGilt.rgb * (0.9 + 0.2 * HacsNoise(at * 40.0)), gilt * 0.9);
        s.smoothness = lerp(s.smoothness, 0.8, gilt);
        s.coat = lerp(s.coat, 0.25, gilt);
        s.gilt = gilt * _HacsGilt.a;
    }
    float lacquer = (1.0 - metal) * (1.0 - lace) * saturate(1.6 - top * 2.0 + vivid) * step(0.5, _HacsLacquer.x + 0.5 * step(coat, 0.01) * 0 + 0.0);
    #ifdef HACS_ARMOUR
    // (not cloth over plates, _Fabric: a brigandine's wool is matte, its deep red is a dye, not urushi)
    lacquer *= (_Mode > 1.5 && _Mode < 2.5 && _Fabric < 0.5) ? 1.0 : 0.0;
    #else
    lacquer *= (float)s.coat > 0.9 ? 1.0 : 0.0;
    #endif
    if (lacquer > 0)
    {
        // urushi: the colour deep under a clear glossy coat
        s.albedo = lerp(s.albedo, pow(max(s.albedo, 1e-4), 1.0 + _HacsLacquer.z) , lacquer);
        float gloss = _HacsLacquer.y;
    #if !defined(HACS_ARMOUR) && !defined(HACS_KIT)
        // (final, all scenes: a hat's or a helmet's lacquer, hide or iron under it, carried in the field: a broad, dim highlight. At the harness's 0.88 a jingasa's
        // flat brim, all of one normal, was one mirror of the sun: a white disc on a black man)
        if (_HacsFigureLight.w > 0) gloss = min(gloss, _HacsFigureLight.w);
    #endif
        s.smoothness = lerp(s.smoothness, gloss, lacquer * 0.8);
        s.coat = max(s.coat, lacquer * _HacsLacquer.x);
    }
    if (lace > 0)
    {
        // silk braid: its dye richer, a soft sheen at grazing angles, no mirror
        float grey = dot(s.albedo, half3(0.3, 0.6, 0.1));
        s.albedo = lerp(s.albedo, saturate(grey + (s.albedo - grey) * 1.35), lace);
        s.sheen = max(s.sheen, lace * _HacsLacquer.w);
        s.coat *= 1.0 - lace;
    }
}
#endif

#ifdef HACS_ARMOUR
#include "HacsBadge.hlsl"
float4 _HacsBadge;   // (BodyRenderer: SignsKit.Sewn)
#include "HacsBard.hlsl"
#endif

#include "HacsSoot.hlsl"
#include "HacsWet.hlsl"
// A light held to what a half can hold, whatever it was (max first: it takes the number where the other is none).
#define HacsMost 60.0h
half3 HacsHeld(half3 light) { return min(max(light, half3(0, 0, 0)), half3(HacsMost, HacsMost, HacsMost)); }

half4 ForwardFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(i);
#ifdef _HACS_FADE
    HacsFade(i);
#endif
    HacsSurf s = (HacsSurf)0;
    s.normalWS = half3(normalize(i.normalWS));
    s.occlusion = 1;
    s.smoothness = 0.2;
    s.alpha = 1;
    s.normalTS = half3(0, 0, 1);
    s.facing = IS_FRONT_VFACE(face, 1, -1);
    s.wet = 1;
    HacsSurface(i, s);
#if defined(HACS_SKIN_DETAIL) || defined(HACS_ARMOUR) || defined(HACS_HANDS)
    HacsSkinStep skinStep = HacsSkinSteps(i);
#endif
#ifdef HACS_SKIN_DETAIL
    HacsSkinDetail(skinStep, 1.0, s);
#endif
#ifdef HACS_HANDS
    // (a hand's or a foot's bare skin, HandsFeetRenderer: as the body's below)
    UNITY_BRANCH if (i.uv1.x > 0.5)
    {
        s.smoothness = 0.38;
        s.wrap = 0.5;
        s.wrapTint = half3(1, 1, 1);
        s.skin = 1;
        float handOwn;
        HacsHandRelief(i.uv1, skinStep, s, handOwn);
        HacsSkinDetail(skinStep, handOwn, s);
    }
#endif
    if (_SkinInUv1 > 0.5 && i.uv1.x > 0.5)
    {
        // (the lofted armour's bare skin lit as the photo face it meets at the neck is (HacsFaceSurf: the face's wrap, _Scatter 0.5, untinted, no
        // sheen), with a bare body's gloss; and the look profile's subsurface, sweat and tan through s.skin, as on the face)
        s.metallic = 0;
        s.smoothness = 0.38;
        s.wrap = 0.5;
        s.wrapTint = half3(1, 1, 1);
        s.skin = 1;
#ifdef HACS_ARMOUR
        // (this is the path every dressed or half dressed man's skin is drawn by; its normal is the relief's, not the mesh's tangents')
        s.useTS = 0;
        float ownPaint;
        HacsSkinRelief(i.uv.xy, i.tangentWS, skinStep, s, ownPaint);
        HacsSkinDetail(skinStep, ownPaint, s);
#endif
    }
#ifdef HACS_FINISH
    float lace = 0;
    #ifdef HACS_ARMOUR
    if (_Mode > 1.5 && _Mode < 2.5 && _Plates.x > 0.0) lace = saturate(max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).a, SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy).a));
    #endif
    HacsFinish(i, s, lace);
#endif
#ifdef HACS_ARMOUR
    // (his side's badge, over the finish: its own cloth)
    if (_HacsBadge.x > 0.5 && !(_SkinInUv1 > 0.5 && i.uv1.x > 0.5)) s.normalTS.xy *= half(1.0 - HacsBadge(i.restOS * _HacsBadge.w, _HacsBadge.xyz, s.metallic < 0.4, s));
#endif
    HacsSoot(i, s);
    if (s.useTS > 0.5)
    {
        // the mesh's tangents (Unity's surface shaders: the binormal is the normal x the tangent, by the tangent's sign)
        half3 n = half3(normalize(i.normalWS));
        half3 t = half3(normalize(i.tangentWS.xyz));
        half3 b = half3(cross(n, t) * i.tangentWS.w);
        s.normalWS = half3(normalize(TransformTangentToWorld(s.normalTS, half3x3(t, b, n))));
    }
#ifdef HACS_ARMOUR
    HacsBard(i, s);
    if (s.facing < 0 && i.uv1.y > 0.001)
    {
        // (round 17) the inside of a narrow opening of the garment (a neck or arm hole: uv1.y, ClothOpenings), seen through it: a back face the
        // light hardly reaches, lit as the outside was (the Jaguar's pelt showed a flat bright rim). Darkened and dulled by how far in it is; a
        // cape's or a coat's wide hem is not marked, so its inside is as it was.
        half inside = half(saturate(i.uv1.y));
        s.albedo *= lerp(1.0h, 0.3h, inside);
        s.occlusion *= lerp(1.0h, 0.45h, inside);
        s.smoothness *= 1.0h - 0.7h * inside;
        s.sheen *= 1.0h - inside;
        s.coat *= 1.0h - inside;
    }
#endif
    if (_HeadFeather > 0.5 && i.uv1.x > 0.5)
    {
        // (round 16) down the head's skirt, its surface turns into the neck's it ends in, so no crease where the two meet. uv1.x is 2 + how far
        // down the skirt (0 at the jaw line, 1 where it ends in the neck, negative above): the normal turns to the neck's (the jaw line's course,
        // uv1.yzw), the paint part way to the cast's skin (the photo's grain kept) and the gloss to the bare body's.
        half share = half(i.uv1.x - 2.0);
        // (the under-jaw is a surface of its own: the chin's underside and the skirt's first part keep their own normals and paint, lit from below as
        // they face; only the skirt's lower part, where it turns down into the neck, takes the neck's normal and gloss)
        // (round the sides and the nape there is no chin to keep: the head's wall is the neck's own, and the neck stands out over the skirt's hem, BaseBody.OverHem, so the turn is done by the
        // jaw line: a centimetre over it, where it is seen, not under the neck. uv1.y is the way the neck faces there, forward 1)
        half nape = half(1.0 - smoothstep(-0.1, 0.5, i.uv1.y));
        share += nape * 0.9h;
        half fp = half(smoothstep(0.2, 1.0, share));
        half fn = half(smoothstep(0.4, 1.0, share));
        half3 neck = half3(TransformObjectToWorldNormal(i.uv1.yzw));
        s.normalWS = normalize(lerp(s.normalWS, neck, fn));
        s.smoothness = lerp(s.smoothness, 0.38h, fp);
        s.albedo = lerp(s.albedo, half3(_HeadSkin.rgb), fp * lerp(0.6h, 1.0h, nape));
        // (and the shine the neck begins with; none of it above the jaw)
        s.satin = 0.6h * half(smoothstep(0.1, 0.8, share));
        s.glossWS = s.normalWS;
    }

    // (wet and water: the rain's soak, the line of the water he stood in, the mud he lay in; HacsWet.hlsl. Not the ground's or a building's: HACS_WET_OFF)
#ifndef HACS_WET_OFF
    // (dry costs nothing: the one switch is asked before anything is worked out for it)
    if (_HacsWetAll.w >= 0.5)
    {
    #ifdef HACS_FINISH
    HacsWet(i.positionWS, normalize(i.normalWS), i.restOS, 1.0, length(fwidth(i.positionWS)), s);
    #else
    HacsWet(i.positionWS, normalize(i.normalWS), i.positionWS, 0.0, 1.0, s);
    #endif
    }
#endif

    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.normalWS = NormalizeNormalPerPixel(s.normalWS);
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
#if defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS)
    // (where a limb turns from the sun its own shadow falls on it in the map's grains, brown blotches down an arm and over a coat: there the shadow is looked up up to 3 cm
    // off the skin, clear of the limb's own; one thrown by another man or by his hat still finds him)
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS + normalize(i.normalWS) * (0.03 * saturate(1.0 - 2.2 * dot(normalize(i.normalWS), _MainLightPosition.xyz))));
#else
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
#endif
#else
    d.shadowCoord = float4(0, 0, 0, 0);
#endif
    d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
    d.bakedGI = max(half3(0, 0, 0), SampleSH(d.normalWS)) * half(1.0 + _HacsFigureFillMore);
#if defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS)
    // (a man in the sun stands on sunlit ground, which throws some of it back up his shaded side: by the sky's light alone that side was black in a hard low sun)
    d.bakedGI += half3(1.0, 0.95, 0.88) * max(0.0h, 0.065h * dot(half3(_MainLightColor.rgb), half3(0.2126, 0.7152, 0.0722)) - dot(d.bakedGI, half3(0.2126, 0.7152, 0.0722)));
#endif
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.shadowMask = half4(1, 1, 1, 1);

#ifndef HACS_HANDS
    // (a hand's colour comes tanned: HandsFeetRenderer.SkinTint)
    if (s.skin > 0) s.albedo *= lerp(half3(1, 1, 1), half3(_HacsTan.rgb), half(_HacsTan.a));
#endif

#if defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE)
    if (_HacsFigureLight.x > 0)
    {
        half lum = dot(s.albedo, half3(0.2126, 0.7152, 0.0722));
        half want = sqrt(lum * lum + half(_HacsFigureLight.x * _HacsFigureLight.x));
        // (its hue kept up to z times the paint's own light, the rest of the lift neutral: an indigo-black of 0.005 brought to 0.03 by scale alone is six times
        // as blue, a lavender; worn black cloth and lacquer are near neutral with a cast)
        half k = min(want / max(lum, 0.002h), half(max(_HacsFigureLight.z, 1.0)));
        s.albedo = lerp(s.albedo * k + max(0.0h, want - lum * k) * half3(1.0, 0.98, 0.95), s.albedo, s.eye);
    }
#endif
    // (dark cloth, worn: its nap scatters the sky's light where a smooth dark thing takes it in, so a faded indigo or a black robe keeps its folds against snow. Lacquer, leather's polish,
    // steel and skin are not it; full at the paint of a black robe, gone where its strongest colour is a seventh of the light: by its luminance a bright blue tabard was dark too)
    half darkCloth = 0.0h;
#if defined(HACS_ARMOUR) || defined(HACS_KIT)
    darkCloth = saturate(1.15h - max(s.albedo.r, max(s.albedo.g, s.albedo.b)) * 8.0h) * saturate(1.0h - s.metallic * 4.0h) * saturate(1.0h - s.skin) * saturate((0.5h - half(s.smoothness)) * 5.0h);
    d.bakedGI *= 1.0h + 0.9h * darkCloth;
#endif
#if defined(HACS_ARMOUR)
    // (the folds of loose clothes: uv1.w, how much light each leaves, LooseCloth. After the floor above, which had lifted a dark coat's folds back to its own colour)
    // (none of it nothing: a mesh without the channel, a horse's tack)
    half fold = i.uv1.w > 0.01 ? half(min(i.uv1.w, 2.4)) : 1.0h;
    s.albedo *= fold;
    s.occlusion *= min(fold, 1.0h);
#endif

#if defined(HACS_ARMOUR) || defined(HACS_KIT) || defined(HACS_FINISH)
    // (a fold's or a strap's own shade takes no more than two thirds of the sky from it: whole, a man with the low sun behind him was a black shape with bright rivets)
    // (steel keeps its own: what it is, is the dark it mirrors beside the light)
    s.occlusion = lerp(lerp(0.34h, 0.0h, saturate(s.metallic * 2.0h - 0.4h)), 1.0h, s.occlusion);
#endif

    SurfaceData sd = (SurfaceData)0;
    sd.albedo = s.albedo;
    sd.metallic = s.metallic;
    sd.specular = half3(0, 0, 0);
    // (an eye: at a polish's smoothness URP lets a grazing view mirror the whole sky; at a middling one it stays near the cornea's 0.025 to 0.04)
    sd.smoothness = lerp(s.smoothness, 0.4h, s.eye);
    sd.normalTS = half3(0, 0, 1);
    sd.emission = s.emission;
    sd.occlusion = s.occlusion;
    sd.alpha = 1;
    sd.clearCoatMask = 0;
    sd.clearCoatSmoothness = 1;

#if defined(_SCREEN_SPACE_OCCLUSION) && (defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS))
    half hollow = half(saturate(SampleAmbientOcclusion(d.normalizedScreenSpaceUV) + (1.0 - _AmbientOcclusionParam.x)));
    half steel = saturate(s.metallic * 2.0h - 0.4h);
    sd.occlusion *= lerp(lerp(0.45h, 0.1h, steel), 1.0h, hollow);
#endif
    half4 color = UniversalFragmentPBR(d, sd);
    // (a low sun stands in the sky's mirror past what a half holds: a few of its texels are infinite, and infinite less infinite is no number. Such a pixel was a black dot in a white halo of bloom, on
    // steel, cloth and horses alike. No light of a man's is past HacsMost, forty times a white sheet's: what the roll below then holds under white is a plain glint)
    color.rgb = HacsHeld(color.rgb);
#if defined(_SCREEN_SPACE_OCCLUSION) && (defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS))
    color.rgb *= lerp(lerp(0.75h, 0.5h, steel), 1.0h, hollow);
#endif
    if (_HacsNightRim.r + _HacsNightRim.g + _HacsNightRim.b > 0)
    {
        half rim = pow(1.0h - saturate(dot(d.normalWS, d.viewDirectionWS)), 3.0h) * saturate(d.normalWS.y * 0.5h + 0.6h);
        color.rgb += half3(_HacsNightRim.rgb) * rim * (1.0h - sd.metallic * (1.0h - half(_HacsNightRim.w))) * (s.skin > 0 ? 0.3h : 1.0h);
    }
    if (sd.metallic > 0.4 && (_HacsSteelGround.z > 0 || _HacsSteelSky.z > 0))
    {
        // (live9) the mirror's ground made the trodden, shaded ground at a man's feet (HacsSteelGroundFix): URP's reflection taken again and the difference added;
        // (live11) and its sky the dull pale band toward the horizon (HacsSteelSkyFix), not the clear blue overhead
        half3 rg = reflect(-d.viewDirectionWS, d.normalWS);
        bool below = rg.y < 0.08 && _HacsSteelGround.z > 0, above = rg.y >= 0.08 && _HacsSteelSky.z > 0;
        if (below || above)
        {
            SurfaceData sb = sd;
            BRDFData brdf;
            InitializeBRDFData(sb, brdf);
            half3 env = HacsHeld(GlossyEnvironmentReflection(rg, d.positionWS, brdf.perceptualRoughness, 1.0h, d.normalizedScreenSpaceUV));
            half3 fixedEnv;
            if (below) fixedEnv = HacsSteelGroundFix(env, rg);
            else
            {
                half3 rh = normalize(half3(rg.x, rg.y * half(_HacsSteelSky.w), rg.z));
                half3 envHorizon = HacsHeld(GlossyEnvironmentReflection(rh, d.positionWS, brdf.perceptualRoughness, 1.0h, d.normalizedScreenSpaceUV));
                fixedEnv = HacsSteelSkyFix(env, envHorizon, rg);
            }
            half fresnel = Pow4(1.0h - saturate(dot(d.normalWS, d.viewDirectionWS)));
            color.rgb += EnvironmentBRDFSpecular(brdf, fresnel) * (fixedEnv - env) * sd.occlusion;
            // (no plate mirrors nothing: turned from the sky it sees the ground and the trees, the ambient's own lower half where its mirror points, a thirtieth of the sky at the
            // most and next to none in a hollow. Shaded by its paint's crevices alone a breastplate went black beside bright arms; with a floor of the sky's own light
            // whichever way it faced, a harness under a white sky was a plaster cast)
            const half3 lum = half3(0.2126, 0.7152, 0.0722);
            half3 seen = max(half3(0, 0, 0), SampleSH(rg));
            half skyward = dot(max(half3(0, 0, 0), SampleSH(half3(0, 1, 0))), lum), sees = dot(seen, lum), has = dot(fixedEnv, lum) * sd.occlusion;
            seen *= min(1.0h, 0.035h * skyward / max(sees, 1e-4h));
            color.rgb += EnvironmentBRDFSpecular(brdf, fresnel) * seen * saturate(1.0h - has / max(min(sees, 0.035h * skyward), 1e-4h)) * lerp(0.35h, 1.0h, s.occlusion);
        }
    }

    Light sun = GetMainLight(d.shadowCoord, i.positionWS, d.shadowMask);
    half nl = dot(d.normalWS, sun.direction);
    half lit = sun.shadowAttenuation * sun.distanceAttenuation;
    // the look profile's switches over the surface (each a global the director sets; zero is the plain surface)
    if (s.skin > 0 && _HacsSss > 0)
    {
        // (skin) Light scattered under the skin, as the pre-integrated skin diffuse (Penner) has it, made without its table: red travels furthest
        // under skin, green and blue less, so each channel's N.L is wrapped by its own reach w and raised to 1 + w (the lit front stays Lambert's,
        // the light past the terminator a soft warm band, not a red rim); a soft shadow's edge is reddened the same way. What it adds over the
        // Lambert URP lit the sun with above. One skin path: the bare body, the armour's bare skin and the faces (a painted head as the body).
        float3 reach = (float)max(s.wrap, 0.5h) * float3(1.0, 0.42, 0.25);
        float nlf = nl;
        float3 diffuse = pow(saturate((nlf + reach) / (1.0 + reach)), 1.0 + reach);
        // (faces near: the widened penumbra only where there is a penumbra. A root of a light near nothing is many times it (0.04 gives 0.2 in red), so the grain of a
        // soft shadow deep in a man's own shade, or under his hat, came up as red sand over his shaded side)
        float3 shade = lit + (pow(max((float)lit, 1e-5), 1.0 / (1.0 + 2.0 * reach)) - lit) * smoothstep(0.0, 0.3, (float)lit);
        color.rgb += half3(s.albedo * 0.96 * sun.color * (diffuse * shade - saturate(nlf) * lit) * s.occlusion);
    }
    else if (s.wrap > 0)
    {
        // light turned past the terminator, tinted: what a wrap of s.wrap adds over the plain N.L
        half wrapped = saturate((nl + s.wrap) / (1 + s.wrap));
        color.rgb += s.albedo * s.wrapTint * sun.color * lit * max(0, wrapped - saturate(nl)) * s.occlusion;
    }
    // (skin: the sweat of the look profile is this lobe made stronger where the surface is wet; a horse's coat or a plate has none)
    half oily = s.oily + (s.skin > 0 ? 0.3h * half(_HacsSweat) * s.wet : 0.0h);
    if (oily > 0)
    {
        // (round 18: LightingHacsSkin's, the faces lane's Fable review 1 #5) a second, sharper lobe where the skin is oily (forehead, nose,
        // cheekbones; a bare body's patches; sweat): smoothness about 0.6, its weight in oily, over URP's broad one (skin's two lobes)
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        half nh = saturate(dot(d.normalWS, h));
        half fresnel = 0.028 + 0.972 * pow(1.0 - saturate(dot(h, d.viewDirectionWS)), 5.0);
        color.rgb += sun.color * lit * (oily * (120.0 + 8.0) / 25.13 * pow(nh, 120.0) * saturate(nl) * fresnel);
    }
    // (a point of light on an eye a few pixels wide hits or misses whole pixels as the head moves: the lobe goes as the ball's normal turns faster
    // than a pixel can follow: whole to about 3 m, gone by about 6 m on a 1080-line screen, where the far head's painted catchlight has come in)
    half eyeSteady = half(smoothstep(0.22, 0.09, length(fwidth(d.normalWS))));
    if (s.eye > 0)
    {
        // (faces near 2) the cornea's catchlight: the main light's own small mirror image on the wet, round eye (the face's surface gives the ball's
        // normal), in the light's colour, gone in a shadow: one, where the light is. (round 3: a point, not a patch: the sun is half a degree wide and a
        // flame at arm's length a few; at 420 the lobe was a milky disc over iris and pupil, a cataract in soft light)
        half3 hEye = normalize(sun.direction + d.viewDirectionWS);
        // (a mirror image is as bright as its source, not as the light that source sheds: under a weak, veiled sun it is still a bright point)
        half glint = 0.45h + 0.5h / max(dot(sun.color, half3(0.2126, 0.7152, 0.0722)), 0.25h);
        color.rgb += sun.color * lit * s.eye * eyeSteady * (glint * pow(saturate(dot(d.normalWS, hEye)), 2600.0) * saturate(nl * 4.0));
    }
    float3 fires = 0;   // (what torches and fires add to a bare skin's shine, below)
#if defined(_ADDITIONAL_LIGHTS)
    if (s.skin > 0 && _HacsSss > 0)
    {
        // (faces near 2) Torches and fires on skin: the two first of the lights that reach him (URP sorts a man's lights by what they give him) scatter
        // under the skin as the sun does, shine in its oil and stand in the eye. URP's own loop lit them Lambert's way above: this adds the difference.
        uint torches = min(GetAdditionalLightsCount(), 2u);
        for (uint torch = 0u; torch < torches; torch++)
        {
            Light fire = GetAdditionalLight(torch, i.positionWS, d.shadowMask);
            float reachT = (float)fire.distanceAttenuation * (float)fire.shadowAttenuation;
            float nlT = dot(d.normalWS, fire.direction);
            float3 reachOf = (float)max(s.wrap, 0.5h) * float3(1.0, 0.42, 0.25);
            float3 through = pow(saturate((nlT + reachOf) / (1.0 + reachOf)), 1.0 + reachOf);
            color.rgb += half3(s.albedo * 0.96 * fire.color * reachT * (through - saturate(nlT)) * s.occlusion);
            half3 hT = normalize(fire.direction + d.viewDirectionWS);
            half nhT = saturate(dot(d.normalWS, hT));
            half fresT = 0.028 + 0.972 * pow(1.0 - saturate(dot(hT, d.viewDirectionWS)), 5.0);
            color.rgb += fire.color * reachT * (oily * (120.0 + 8.0) / 25.13 * pow(nhT, 120.0) * saturate(nlT) * fresT);
            float nhF = saturate(dot(s.glossWS, hT));
            if (s.satin > 0) fires += fire.color * reachT * saturate(dot(s.glossWS, fire.direction)) * fresT * (_HacsSkinShine.x * 1.19 * pow(nhF, 22.0) + _HacsSkinShine.z * 5.9 * pow(nhF, 140.0) * (0.25 + 0.75 * s.wet));
            color.rgb += fire.color * min(1.0, reachT * 8.0) * s.eye * eyeSteady * ((0.45h + 0.5h / max(dot(fire.color, half3(0.2126, 0.7152, 0.0722)), 0.25h)) * pow(nhT, 1400.0) * saturate(nlT * 4.0));
        }
    }
#endif
    if (s.thinTint.r > 0)
    {
        // (round 18: LightingHacsSkin's) the ear's rim lit through from behind, red, a little of it always; and under a weak key (a moon) a faint
        // warm fill from the key's other side, so a moonlit face is not one flat grey brown
        half behind = pow(saturate(dot(d.viewDirectionWS, -normalize(sun.direction + d.normalWS * 0.4))), 3.0);
        // (faces near, the lead's eye on the game: an ear against the sun glowed like a lamp; half the light through it)
        color.rgb += s.thin * s.albedo * sun.color * s.thinTint * (behind * 0.6 * lit + 0.1 * saturate(1.0 - nl));
        half key = dot(sun.color, half3(0.3, 0.59, 0.11));
        half weak = 1.0 - saturate((key - 0.22) / 0.13);
        half3 fillDir = normalize(half3(-sun.direction.x, 0.25, -sun.direction.z) + half3(0, 1e-3, 0));
        color.rgb += s.albedo * half3(1.0, 0.72, 0.5) * 0.07 * weak * saturate(dot(d.normalWS, fillDir) * 0.7 + 0.3) * s.occlusion;
    }
    if (s.coat > 0 && _HacsClearCoat > 0)
    {
        // a clear coat over the paint: the sky in a fresnel layer (a sharp mirror, 4% at a right angle) and the sun's tight lobe on top
        half nvc = saturate(dot(d.normalWS, d.viewDirectionWS));
        // (final, all scenes: the coat as rough as the surface under it past a polish: at a grazing view a rough coat does not go to a full mirror of the sky)
        // (a harness's lacquer, 0.7 and over, is as it was: a sharp mirror, whole at a grazing view)
        half coatRough = s.smoothness > 0.7h ? 0.06h : max(0.06h, 0.9h - half(s.smoothness));
        half fres = 0.04 + ((coatRough > 0.07h ? max(1.0h - coatRough * 1.6h, 0.04h) : 1.0h) - 0.04h) * pow(1 - nvc, 5.0);
        half3 refl = reflect(-d.viewDirectionWS, d.normalWS);
        half3 sky = HacsHeld(GlossyEnvironmentReflection(refl, i.positionWS, coatRough, s.occlusion, d.normalizedScreenSpaceUV));
        if (_HacsSteelGround.z > 0) sky = HacsSteelGroundFix(sky, refl);
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        half tight = coatRough > 0.07h ? 0.0h : 1.6h;   // (the sun's tight lobe is a polished coat's only)
        color.rgb += (sky * fres + sun.color * lit * pow(saturate(dot(d.normalWS, h)), 500.0) * tight) * s.coat * _HacsClearCoat;
    }
    if (s.gilt > 0)
    {
        // gilt brass in a low sun: a broad warm lobe over the mirror's, and a little of the sun's colour held in the shade (burnished gold is never black)
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        half3 gold = s.albedo * sun.color;
        color.rgb += gold * (lit * pow(saturate(dot(d.normalWS, h)), 24.0) * 1.2 * saturate(nl * 4.0 + 0.2) + 0.07 * d.bakedGI) * s.gilt;
    }
#if defined(HACS_SKINNED) && !defined(HACS_KIT) && !defined(HACS_ARMOUR)
    s.sheen = max(s.sheen, half(_HacsFigureLight2.x) * (1.0h - saturate(s.metallic * 2.0h)) * (1.0h - saturate(s.skin)));
#endif
    if (s.sheen > 0)
    {
        half nv = saturate(dot(d.normalWS, d.viewDirectionWS));
        half rim = pow(1 - nv, 3);
        color.rgb += s.sheen * rim * (d.bakedGI + sun.color * lit * saturate(nl * 0.5 + 0.5)) * 0.35;
    }

#if defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS)
    if (_HacsSkinRoll.y > 0)
    {
        // skin in full sun kept under white, its hue whole: past the knee its light is let in ever less, to the most. The film's shoulder and the grade's contrast
        // took a sunlit face to paper white, forehead, cheek and chin of one tone
        // (cloth, wood and steel a little later: at three times the light a knight by a low sun was still white from crest to heel; a shaft or a blade held up in the sun was a white bar with no edge to it)
    #ifdef HACS_HANDS
        half2 roll = half2(_HacsSkinRoll.xy);
    #else
        // (cloth and wood by their own paint: no lighter in the sun than a third over what they are, and a strong dye rather darker, or an indigo vest is sky blue and a blue tabard neon. Steel's is far up, only its glare held)
        half paint = dot(s.albedo, half3(0.2126, 0.7152, 0.0722)), strong = max(s.albedo.r, max(s.albedo.g, s.albedo.b)) - min(s.albedo.r, min(s.albedo.g, s.albedo.b)), one = half(_HacsSkinRoll.y) / 0.27h;
        half2 roll = s.skin > 0 ? half2(_HacsSkinRoll.xy) : one * lerp(clamp(clamp(0.5h / max(strong, 0.01h), 0.7h, 1.35h) * paint + 0.004h + 0.022h * darkCloth, 0.012h, 0.57h) * half2(0.35, 1.0), half2(0.3, 0.72), saturate(s.metallic * 2.0h - 0.4h));
    #endif
        half y = dot(color.rgb, half3(0.2126, 0.7152, 0.0722)), room = roll.y - roll.x;
        if (y > roll.x) color.rgb *= (roll.x + room * (1.0h - exp(-(y - roll.x) / room))) / y;
    #if defined(HACS_ARMOUR) || defined(HACS_HANDS)
        // (skin) What the roll above took from a sunlit body besides the glare was his anatomy: every muscle's lit and shaded side pressed into one tone. Given back by how much was pressed:
        // the sun on the skin as it lies over the light on the same place without its muscles and bones
        if (s.broadWS.x != 0 || s.broadWS.y != 0)
        {
            float turned = (0.35 + saturate(nl)) / (0.35 + saturate(dot(s.broadWS, sun.direction)));
            color.rgb *= half(clamp(lerp(1.0, turned, saturate((y - roll.x) / max(room, 1e-3h)) * lit), 0.55, 1.35));
        }
    #endif
    }
#endif
#if defined(HACS_ARMOUR) || defined(HACS_HANDS) || defined(HACS_FIGURE)
    if (s.satin > 0 && dot(_HacsSkinShine, 1) > 0)
    {
        // (skin) As photographs of bare men have it: between the muscles the skin is deep and red, light come through flesh, with no shine; over each muscle and bone lies a broad satin
        // band of the sun with a small sharper one in it where he is oily, and in the shade the sky's dim mirror, strongest where the body turns away. After the roll, which would flatten it.
        color.rgb *= half3(lerp(float3(1, 1, 1), float3(0.62, 0.44, 0.38), saturate(s.hollow * _HacsSkinShine.w)));
        float nv = saturate(dot(s.glossWS, d.viewDirectionWS)), nlg = saturate(dot(s.glossWS, sun.direction));
        float3 hs = normalize(sun.direction + d.viewDirectionWS);
        float nhs = saturate(dot(s.glossWS, hs)), fs = 0.028 + 0.972 * pow(1.0 - saturate(dot(hs, d.viewDirectionWS)), 5.0);
        float3 shine = sun.color * lit * nlg * fs * (_HacsSkinShine.x * 1.19 * pow(nhs, 22.0) + _HacsSkinShine.z * 5.9 * pow(nhs, 140.0) * (0.25 + 0.75 * s.wet));
        // (the sky's, not the ground's: sunlit grass mirrored in an armpit was a green rim)
        float skyward = smoothstep(-0.35, 0.15, reflect(-d.viewDirectionWS, s.glossWS).y);
        shine += skyward * HacsHeld(GlossyEnvironmentReflection(half3(reflect(-d.viewDirectionWS, s.glossWS)), d.positionWS, 0.45h, 1.0h, d.normalizedScreenSpaceUV)) * _HacsSkinShine.y * (0.035 + 0.25 * pow(1.0 - nv, 4.0)) * s.occlusion;
        shine = (shine + fires) * s.satin;
        // (never past a light of its own: a wet back in a low sun shines, it is not a lamp)
        float most = max(shine.r, max(shine.g, shine.b));
        color.rgb += half3(shine / (1.0 + most * 1.2));
    }
#endif

    color.rgb = MixFog(color.rgb, d.fogCoord);
    color.a = s.alpha;
    return color;
}

#endif
