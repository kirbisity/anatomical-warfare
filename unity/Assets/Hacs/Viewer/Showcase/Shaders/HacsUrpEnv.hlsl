// The first include of the showcase look's open-air twins (slice F1: Hacs/Showcase/Land, Grass, Crowns, Trunks, Rocks; Universal Render Pipeline): URP's library, and the
// built-in pipeline's names the parity text is written with (tex2D, tex2Dlod, fixed4, UnityObjectToWorldNormal), so that the text runs as it stands. Then
// HacsUrpAir.g.hlsl (and the plants' HacsUrpPlants.g.hlsl), written by Tools~/showcase-shaders.mjs out of the parity air library.
#ifndef HACS_URP_ENV_INCLUDED
#define HACS_URP_ENV_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#define fixed half
#define fixed2 half2
#define fixed3 half3
#define fixed4 half4
#define tex2D(tex, uv) SAMPLE_TEXTURE2D(tex, sampler##tex, uv)
#define tex2Dlod(tex, c) SAMPLE_TEXTURE2D_LOD(tex, sampler##tex, (c).xy, (c).w)
#define tex2Dgrad(tex, uv, dx, dy) SAMPLE_TEXTURE2D_GRAD(tex, sampler##tex, uv, dx, dy)
#define UnityObjectToWorldNormal(n) TransformObjectToWorldNormal(n)

#endif
