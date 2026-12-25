// URP's lights with a flame of real size: a torch's or a lantern's light falls with the square of the way from it, but a flame is a hand's length of fire and not a point: nearer than
// half a metre its light grows no more, and what it lights is inside the glow, lit from every side. URP's own limit there is a hundredth of a metre, so a sleeve held to a torch
// was thousands of times as bright as the snow under it. Included in place of URP's Lighting.hlsl by every shader that lights what may stand beside a flame.
#ifndef HACS_FLAME_LIGHTS_INCLUDED
#define HACS_FLAME_LIGHTS_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
// (what RealtimeLights.hlsl itself includes, read first: the least way below is its GetAdditionalPerObjectLight's alone)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Input.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LightCookie/LightCookie.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Clustering.hlsl"
#undef HALF_MIN
#define HALF_MIN 0.25   // (the least squared way from a light: half a metre)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
#undef HALF_MIN
#define HALF_MIN 6.103515625e-5   // (the core library's Macros.hlsl)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif
