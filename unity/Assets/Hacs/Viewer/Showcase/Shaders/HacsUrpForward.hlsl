// The forward pass's fragment of the showcase shaders: the shader's HacsSurface fills HacsSurf, then URP's physically based lighting (the sun with its
// cascaded soft shadows, the ambient SH of the sky, the reflection probe, screen space ambient occlusion), plus the two things URP's lit shader has not:
// a soft wrap of the sun round the terminator (skin) and a grazing sheen of the sky (a horse's coat). Fog last.
#ifndef HACS_URP_FORWARD_INCLUDED
#define HACS_URP_FORWARD_INCLUDED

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
    if (s.useTS > 0.5)
    {
        // the mesh's tangents (Unity's surface shaders: the binormal is the normal x the tangent, by the tangent's sign)
        half3 n = half3(normalize(i.normalWS));
        half3 t = half3(normalize(i.tangentWS.xyz));
        half3 b = half3(cross(n, t) * i.tangentWS.w);
        s.normalWS = half3(normalize(TransformTangentToWorld(s.normalTS, half3x3(t, b, n))));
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
