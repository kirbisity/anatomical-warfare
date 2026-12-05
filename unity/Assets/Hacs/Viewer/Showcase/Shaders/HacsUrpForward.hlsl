// The forward pass's fragment of the showcase shaders: the shader's HacsSurface fills HacsSurf, then URP's physically based lighting (the sun with its
// cascaded soft shadows, the ambient SH of the sky, the reflection probe, screen space ambient occlusion), plus the two things URP's lit shader has not:
// a soft wrap of the sun round the terminator (skin) and a grazing sheen of the sky (a horse's coat). Fog last.
#ifndef HACS_URP_FORWARD_INCLUDED
#define HACS_URP_FORWARD_INCLUDED

half4 ForwardFragment(Varyings i) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(i);
    HacsSurf s = (HacsSurf)0;
    s.normalWS = half3(normalize(i.normalWS));
    s.occlusion = 1;
    s.smoothness = 0.2;
    s.alpha = 1;
    HacsSurface(i, s);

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
    if (s.wrap > 0)
    {
        // light turned past the terminator, tinted (skin scatters red): what a wrap of s.wrap adds over the plain N.L
        half wrapped = saturate((nl + s.wrap) / (1 + s.wrap));
        color.rgb += s.albedo * s.wrapTint * sun.color * lit * max(0, wrapped - saturate(nl)) * s.occlusion;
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
