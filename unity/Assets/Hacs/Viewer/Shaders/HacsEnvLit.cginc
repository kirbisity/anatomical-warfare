// The official look's lighting for the viewer's surface shaders (slice L1; built-in pipeline only: this is the one place the look touches the pipeline's lighting).
// A surface shader opts in with its lighting model and a final-colour function, and nothing else:
//
//     #pragma surface surf HacsLambert vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
//     #include "HacsEnvLit.cginc"
//     struct Input { float3 worldPos; ... };
//     void hacsFinal(Input IN, SurfaceOutput o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }
//
// (HacsStandard and SurfaceOutputStandard likewise.) With uHacsLook at 0 (the classic look) the models are Unity's own Lambert and Standard to the last bit; at 1 or 2 (the realistic
// look, probe-lite.js) the ambient is the light probe of the page (three r128's LightProbe: the irradiance E of shGetIrradianceAt is not scaled by pi as lights are when physicallyCorrectLights
// is off, and BRDF_Diffuse_Lambert is albedo / pi: so albedo * E / pi, which is albedo * L under a uniform sky of radiance L; direct light has no pi), the sun is the scene's directional light
// (its colour times its intensity is the page's sun colour times its share past the hills and the cloud), shadows are Unity's; and in the open air (uEnvOn) the colour is hazed as
// air.js envDress hazes a material (the haze before the tone curve: the frame's last pass bends it). A second light's pass (the ring's key spot) keeps only what the haze lets through.
#ifndef HACS_ENV_LIT_INCLUDED
#define HACS_ENV_LIT_INCLUDED

#include "HacsEnv.cginc"
#include "UnityPBSLighting.cginc"

// ---- Lambert: skin and cloth (MeshLambertMaterial) -------------------------------------------------------------------------------------------------
inline half4 LightingHacsLambert(SurfaceOutput s, UnityGI gi)
{
    half4 c = UnityLambertLight(s, gi.light);
    #ifdef UNITY_LIGHT_FUNCTION_APPLY_INDIRECT
        c.rgb += s.Albedo * gi.indirect.diffuse;
    #endif
    return c;
}

inline void LightingHacsLambert_GI(SurfaceOutput s, UnityGIInput data, inout UnityGI gi)
{
    gi = UnityGlobalIllumination(data, 1.0, s.Normal);
    if (uHacsLook > 0.5) gi.indirect.diffuse = HacsProbeIrradiance(s.Normal) / UNITY_PI;
}

// ---- Standard: steel (MeshStandardMaterial, metalness 0.9, roughness 0.24 over the baked sky cube) -------------------------------------------------------
inline half4 LightingHacsStandard(SurfaceOutputStandard s, float3 viewDir, UnityGI gi)
{
    return LightingStandard(s, viewDir, gi);
}

// The steel's own cube (EnvSteel: the open air's sky and land, a hall's mirror), linear, mip-mapped; on while uHacsSteelCubeOn. Only these surfaces
// take it: the scene's reflection (skin, eyes) is the place's ambient (Env/AmbientReflection.cs), so a hall's bright mirror is no veil on a face.
UNITY_DECLARE_TEXCUBE(uHacsSteelCube);
float uHacsSteelCubeOn;

inline void LightingHacsStandard_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
{
    LightingStandard_GI(s, data, gi);
    if (uHacsLook > 0.5)
    {
        gi.indirect.diffuse = HacsProbeIrradiance(s.Normal) / UNITY_PI * s.Occlusion;
        if (uHacsSteelCubeOn > 0.5)
        {
            half perceptual = SmoothnessToPerceptualRoughness(s.Smoothness);
            perceptual = perceptual * (1.7 - 0.7 * perceptual);
            float3 r = reflect(-data.worldViewDir, s.Normal);
            gi.indirect.specular = UNITY_SAMPLE_TEXCUBE_LOD(uHacsSteelCube, r, perceptual * UNITY_SPECCUBE_LOD_STEPS).rgb * s.Occlusion;
        }
        gi.indirect.specular *= HACS_STEEL_ENV;
    }
}

// ---- the haze ----------------------------------------------------------------------------------------------------------------------------------
float3 HacsHazeApply(float3 colour, float3 worldPos)
{
    if (uEnvOn < 0.5) return colour;
    #ifdef UNITY_PASS_FORWARDADD
        return colour * envHazeThrough(_WorldSpaceCameraPos, worldPos);
    #else
        return envHazeGrain(colour, _WorldSpaceCameraPos, worldPos, 0.5);
    #endif
}

#define HACS_FINAL(color, worldPos) color.rgb = HacsHazeApply(color.rgb, worldPos)

#endif
