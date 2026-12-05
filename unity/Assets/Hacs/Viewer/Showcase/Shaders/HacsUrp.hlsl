// The showcase look's shared shader code (Universal Render Pipeline, slice S1): the vertex inputs of the viewer's own meshes, the GPU skinning of
// Hacs/Skinned (a vertex carries its four bones in uv2 and their weights in uv3; _Bones holds three float4 rows a bone, Unity axes, a man's first bone
// at his instance's _BoneBase), and the passes URP wants of an opaque shader: ForwardLit (UniversalFragmentPBR), ShadowCaster, DepthOnly, DepthNormals.
// A shader file defines, before including this:
//   HACS_SKINNED     the vertex is skinned by _Bones
//   HACS_INST_COLOR  the colour is per instance (_Color, instanced)
//   HACS_PASS_FORWARD / _SHADOW / _DEPTH / _NORMALS  the pass it is included for
// and, for the forward pass, a function  void HacsSurface(Varyings i, inout HacsSurf s)  between this file's types and HacsUrpForward.hlsl.
#ifndef HACS_URP_INCLUDED
#define HACS_URP_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#ifdef HACS_PASS_FORWARD
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif
#ifdef HACS_PASS_SHADOW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#endif

#ifdef HACS_SKINNED
StructuredBuffer<float4> _Bones;
#endif

UNITY_INSTANCING_BUFFER_START(HacsInst)
#ifdef HACS_INST_COLOR
    UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
#endif
#ifdef HACS_SKINNED
    UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
#endif
UNITY_INSTANCING_BUFFER_END(HacsInst)

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 uv         : TEXCOORD0;
    float4 color      : COLOR;
#ifdef HACS_SKINNED
    float4 bones      : TEXCOORD2;
    float4 weights    : TEXCOORD3;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float4 uv         : TEXCOORD2;
    float4 color      : TEXCOORD3;
    float  fogFactor  : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// What a shader says of its surface.
struct HacsSurf
{
    half3 albedo;
    half  metallic;
    half  smoothness;
    half3 normalWS;     // the shading normal (starts as the interpolated one)
    half3 emission;
    half  occlusion;
    half3 wrapTint;     // soft wrap (skin): the share of light turned round the terminator, times this colour; 0 for none
    half  wrap;
    half  sheen;        // a grazing sky sheen (a horse's coat)
    half  alpha;        // 1, but for the track laid over the field
};

void HacsSkin(Attributes a, inout float3 p, inout float3 n)
{
#ifdef HACS_SKINNED
    int bs = (int)UNITY_ACCESS_INSTANCED_PROP(HacsInst, _BoneBase);
    int4 bone = (int4)(a.bones + 0.5);
    float4 w = a.weights;
    int4 at = (bs + bone) * 3;
    float4 r0 = _Bones[at.x] * w.x + _Bones[at.y] * w.y + _Bones[at.z] * w.z + _Bones[at.w] * w.w;
    float4 r1 = _Bones[at.x + 1] * w.x + _Bones[at.y + 1] * w.y + _Bones[at.z + 1] * w.z + _Bones[at.w + 1] * w.w;
    float4 r2 = _Bones[at.x + 2] * w.x + _Bones[at.y + 2] * w.y + _Bones[at.z + 2] * w.z + _Bones[at.w + 2] * w.w;
    float4 q = float4(p, 1);
    p = float3(dot(r0, q), dot(r1, q), dot(r2, q));
    n = float3(dot(r0.xyz, n), dot(r1.xyz, n), dot(r2.xyz, n));
#endif
}

// ---------------------------------------------------------------- forward

#ifdef HACS_PASS_FORWARD
Varyings ForwardVertex(Attributes a)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(a);
    UNITY_TRANSFER_INSTANCE_ID(a, o);
    float3 p = a.positionOS.xyz, n = a.normalOS;
    HacsSkin(a, p, n);
    o.positionWS = TransformObjectToWorld(p);
    o.normalWS = normalize(TransformObjectToWorldNormal(n, false));
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = a.uv;
    o.color = a.color;
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
}

// A surface shader's function: void HacsSurface(Varyings i, inout HacsSurf s), defined by the .shader before HacsUrpForward.hlsl.
#endif

// ---------------------------------------------------------------- shadow caster

#ifdef HACS_PASS_SHADOW
float3 _LightDirection;
float3 _LightPosition;

Varyings ShadowVertex(Attributes a)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(a);
    UNITY_TRANSFER_INSTANCE_ID(a, o);
    float3 p = a.positionOS.xyz, n = a.normalOS;
    HacsSkin(a, p, n);
    float3 positionWS = TransformObjectToWorld(p);
    float3 normalWS = TransformObjectToWorldNormal(n);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    o.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
    o.positionCS = ApplyShadowClamping(o.positionCS);
    return o;
}

half4 ShadowFragment(Varyings i) : SV_TARGET
{
    return 0;
}
#endif

// ---------------------------------------------------------------- depth, depth + normals

#if defined(HACS_PASS_DEPTH) || defined(HACS_PASS_NORMALS)
Varyings DepthVertex(Attributes a)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(a);
    UNITY_TRANSFER_INSTANCE_ID(a, o);
    float3 p = a.positionOS.xyz, n = a.normalOS;
    HacsSkin(a, p, n);
    float3 positionWS = TransformObjectToWorld(p);
    o.positionCS = TransformWorldToHClip(positionWS);
    o.normalWS = normalize(TransformObjectToWorldNormal(n, false));
    return o;
}

half4 DepthFragment(Varyings i) : SV_TARGET
{
    return 0;
}

half4 NormalsFragment(Varyings i) : SV_TARGET
{
    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
}
#endif

#endif
