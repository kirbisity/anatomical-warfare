// The forward pass's fragment of the showcase shaders: the shader's HacsSurface fills HacsSurf, then URP's physically based lighting (the sun with its
// cascaded soft shadows, the ambient SH of the sky, the reflection probe, screen space ambient occlusion), plus the two things URP's lit shader has not:
// a soft wrap of the sun round the terminator (skin) and a grazing sheen of the sky (a horse's coat). Fog last.
#ifndef HACS_URP_FORWARD_INCLUDED
#define HACS_URP_FORWARD_INCLUDED

#ifdef HACS_FINISH
// (F5) The armour's finish, after the user's references (bright polished harness with gilt brass borders; deep lacquer, gilt crest, silk lacing). The parity
// shader's surface says what a part is made of (its paint, how much metal); this says how the armourer left it. Geometry and placement are untouched.
float4 _HacsSteel;    // x the polish's streaks (the brushing's fine grooves tilt the light), y scratches, z edges rubbed bright, w the least smoothness of polished plate
float4 _HacsGilt;     // rgb gilt brass's colour, a how strongly it catches the sun (0: the finish off)
float4 _HacsLacquer;  // x the lacquer's clear coat, y its smoothness, z how much its colour deepens, w the silk lacing's sheen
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
    float3 at = i.restOS;
    if (steel > 0)
    {
        // the polish: fine grooves along the plate, a few longer scratches across them; they tilt the shading normal, so the reflections streak
        float groove = HacsNoise(at * float3(900.0, 14.0, 900.0)) - 0.5;
        float scratch = pow(saturate(HacsNoise(at * float3(60.0, 700.0, 60.0) + 7.0) * HacsNoise(at * 23.0 + 3.0) * 1.9 - 0.25), 3.0);
        s.normalTS = normalize(half3(s.normalTS.x + groove * _HacsSteel.x * steel, s.normalTS.y + scratch * _HacsSteel.y * steel, s.normalTS.z));
        // slow clouds of duller and brighter polish, and the edges of a plate rubbed bright (where the surface turns fast)
        float cloud = HacsNoise(at * 9.0 + 11.0) * 0.6 + HacsNoise(at * 31.0) * 0.4;
        float turn = length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-5);
        float rubbed = smoothstep(25.0, 90.0, turn) * _HacsSteel.z;
        // (bright white harness, not chrome: the mirror a little blurred, _HacsSteel.w its smoothness; the steel's own neutral, slightly warm colour; a broad soft lobe of the sun)
        s.smoothness = lerp(s.smoothness, saturate(_HacsSteel.w * (0.9 + 0.1 * cloud) - scratch * 0.2 + rubbed * 0.12), steel);
        float3 white = half3(0.76, 0.79, 0.83) * (0.84 + 0.2 * cloud + rubbed * 0.3);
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
    lacquer *= (_Mode > 1.5 && _Mode < 2.5) ? 1.0 : 0.0;
    #else
    lacquer *= (float)s.coat > 0.9 ? 1.0 : 0.0;
    #endif
    if (lacquer > 0)
    {
        // urushi: the colour deep under a clear glossy coat
        s.albedo = lerp(s.albedo, pow(max(s.albedo, 1e-4), 1.0 + _HacsLacquer.z) , lacquer);
        s.smoothness = lerp(s.smoothness, _HacsLacquer.y, lacquer * 0.8);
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

half4 ForwardFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(i);
    HacsSurf s = (HacsSurf)0;
    s.normalWS = half3(normalize(i.normalWS));
    s.occlusion = 1;
    s.smoothness = 0.2;
    s.alpha = 1;
    s.normalTS = half3(0, 0, 1);
    s.facing = IS_FRONT_VFACE(face, 1, -1);
    HacsSurface(i, s);
    if (_SkinInUv1 > 0.5 && i.uv1.x > 0.5)
    {
        // (the lofted armour's bare skin lit as the photo face it meets at the neck is (HacsFaceSurf: the face's wrap, _Scatter 0.5, untinted, no
        // sheen), with a bare body's gloss; and the look profile's subsurface, sweat and tan through s.skin, as on the face)
        s.metallic = 0;
        s.smoothness = 0.38;
        s.wrap = 0.5;
        s.wrapTint = half3(1, 1, 1);
        s.skin = 1;
    }
#ifdef HACS_FINISH
    float lace = 0;
    #ifdef HACS_ARMOUR
    if (_Mode > 1.5 && _Mode < 2.5 && _Plates.x > 0.0) lace = saturate(max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).a, SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy).a));
    #endif
    HacsFinish(i, s, lace);
#endif
    if (s.useTS > 0.5)
    {
        // the mesh's tangents (Unity's surface shaders: the binormal is the normal x the tangent, by the tangent's sign)
        half3 n = half3(normalize(i.normalWS));
        half3 t = half3(normalize(i.tangentWS.xyz));
        half3 b = half3(cross(n, t) * i.tangentWS.w);
        s.normalWS = half3(normalize(TransformTangentToWorld(s.normalTS, half3x3(t, b, n))));
    }
#ifdef HACS_ARMOUR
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
        // down the skirt (0 at the jaw line, 1 where it ends in the neck, negative above). The crease was the fold at the jaw line, where the
        // lattice's normals turn from the chin's underside down into the skirt: the normal turns to the neck's (the jaw line's course, uv1.yzw)
        // from a skirt's length above the jaw line, done a third of the way down; the paint (part way to the cast's skin: the photo's
        // shadow under the jaw softened, its grain kept) and the bare body's gloss from 0.8 above, done a fifth down.
        half share = half(i.uv1.x - 2.0);
        half fp = half(smoothstep(-0.8, 0.2, share));
        half fn = half(smoothstep(-1.0, 0.3, share));
        half3 neck = half3(TransformObjectToWorldNormal(i.uv1.yzw));
        s.normalWS = normalize(lerp(s.normalWS, neck, fn));
        s.smoothness = lerp(s.smoothness, 0.38h, fp);
        s.albedo = lerp(s.albedo, half3(_HeadSkin.rgb), fp * 0.6);
    }

    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.normalWS = NormalizeNormalPerPixel(s.normalWS);
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
#else
    d.shadowCoord = float4(0, 0, 0, 0);
#endif
    d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
    d.bakedGI = max(half3(0, 0, 0), SampleSH(d.normalWS));
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.shadowMask = half4(1, 1, 1, 1);

    if (s.skin > 0) s.albedo *= lerp(half3(1, 1, 1), half3(_HacsTan.rgb), half(_HacsTan.a));

    SurfaceData sd = (SurfaceData)0;
    sd.albedo = s.albedo;
    sd.metallic = s.metallic;
    sd.specular = half3(0, 0, 0);
    sd.smoothness = s.smoothness;
    sd.normalTS = half3(0, 0, 1);
    sd.emission = s.emission;
    sd.occlusion = s.occlusion;
    sd.alpha = 1;
    sd.clearCoatMask = 0;
    sd.clearCoatSmoothness = 1;

    half4 color = UniversalFragmentPBR(d, sd);

    Light sun = GetMainLight(d.shadowCoord, i.positionWS, d.shadowMask);
    half nl = dot(d.normalWS, sun.direction);
    half lit = sun.shadowAttenuation * sun.distanceAttenuation;
    // the look profile's switches over the surface (each a global the director sets; zero is the plain surface)
    half wrapAmount = s.wrap;
    half3 wrapTint = s.wrapTint;
    if (s.skin > 0 && _HacsSss > 0)
    {
        wrapAmount = max(wrapAmount, 0.5) + 0.35 * _HacsSss;
        wrapTint = lerp(wrapTint, half3(1.0, 0.48, 0.34), _HacsSss);
    }
    if (wrapAmount > 0)
    {
        // light turned past the terminator, tinted (skin scatters red): what a wrap of wrapAmount adds over the plain N.L
        half wrapped = saturate((nl + wrapAmount) / (1 + wrapAmount));
        color.rgb += s.albedo * wrapTint * sun.color * lit * max(0, wrapped - saturate(nl)) * s.occlusion;
    }
    if (s.oily > 0)
    {
        // (round 18: LightingHacsSkin's, the faces lane's Fable review 1 #5) a second, sharper lobe where the skin is oily (forehead, nose,
        // cheekbones): smoothness about 0.6, its weight in s.oily
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        half nh = saturate(dot(d.normalWS, h));
        half fresnel = 0.028 + 0.972 * pow(1.0 - saturate(dot(h, d.viewDirectionWS)), 5.0);
        color.rgb += sun.color * lit * (s.oily * (120.0 + 8.0) / 25.13 * pow(nh, 120.0) * saturate(nl) * fresnel);
    }
    if (s.thinTint.r > 0)
    {
        // (round 18: LightingHacsSkin's) the ear's rim lit through from behind, red, a little of it always; and under a weak key (a moon) a faint
        // warm fill from the key's other side, so a moonlit face is not one flat grey brown
        half behind = pow(saturate(dot(d.viewDirectionWS, -normalize(sun.direction + d.normalWS * 0.4))), 3.0);
        color.rgb += s.thin * s.albedo * sun.color * s.thinTint * (behind * 1.2 * lit + 0.2 * saturate(1.0 - nl));
        half key = dot(sun.color, half3(0.3, 0.59, 0.11));
        half weak = 1.0 - saturate((key - 0.22) / 0.13);
        half3 fillDir = normalize(half3(-sun.direction.x, 0.25, -sun.direction.z) + half3(0, 1e-3, 0));
        color.rgb += s.albedo * half3(1.0, 0.72, 0.5) * 0.07 * weak * saturate(dot(d.normalWS, fillDir) * 0.7 + 0.3) * s.occlusion;
    }
    if (s.skin > 0 && _HacsSweat > 0)
    {
        // a sharp lobe of the sun on the oily skin, broken a little by the skin's own relief (the shading normal)
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        color.rgb += sun.color * lit * pow(saturate(dot(d.normalWS, h)), 90.0) * 0.22 * _HacsSweat * saturate(nl * 3.0);
    }
    if (s.coat > 0 && _HacsClearCoat > 0)
    {
        // a clear coat over the paint: the sky in a fresnel layer (a sharp mirror, 4% at a right angle) and the sun's tight lobe on top
        half nvc = saturate(dot(d.normalWS, d.viewDirectionWS));
        half fres = 0.04 + 0.96 * pow(1 - nvc, 5.0);
        half3 refl = reflect(-d.viewDirectionWS, d.normalWS);
        half3 sky = GlossyEnvironmentReflection(refl, i.positionWS, 0.06, s.occlusion, d.normalizedScreenSpaceUV);
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        color.rgb += (sky * fres + sun.color * lit * pow(saturate(dot(d.normalWS, h)), 500.0) * 1.6) * s.coat * _HacsClearCoat;
    }
    if (s.gilt > 0)
    {
        // gilt brass in a low sun: a broad warm lobe over the mirror's, and a little of the sun's colour held in the shade (burnished gold is never black)
        half3 h = normalize(sun.direction + d.viewDirectionWS);
        half3 gold = s.albedo * sun.color;
        color.rgb += gold * (lit * pow(saturate(dot(d.normalWS, h)), 24.0) * 1.2 * saturate(nl * 4.0 + 0.2) + 0.07 * d.bakedGI) * s.gilt;
    }
    if (s.sheen > 0)
    {
        half nv = saturate(dot(d.normalWS, d.viewDirectionWS));
        half rim = pow(1 - nv, 3);
        color.rgb += s.sheen * rim * (d.bakedGI + sun.color * lit * saturate(nl * 0.5 + 0.5)) * 0.35;
    }

    color.rgb = MixFog(color.rgb, d.fogCoord);
    color.a = s.alpha;
    return color;
}

#endif
