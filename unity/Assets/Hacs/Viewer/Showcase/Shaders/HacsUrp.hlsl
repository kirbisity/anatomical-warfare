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

UNITY_INSTANCING_BUFFER_START(Props)
#ifdef HACS_INST_COLOR
    UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
#endif
#ifdef HACS_SKINNED
    UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
#endif
UNITY_INSTANCING_BUFFER_END(Props)

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 uv         : TEXCOORD0;
    float4 color      : COLOR;
    float4 tangent    : TANGENT;
    float4 uv1        : TEXCOORD1;
#ifdef HACS_ARMOUR
    float4 uv4        : TEXCOORD4;
    float4 uv5        : TEXCOORD5;
    float4 uv6        : TEXCOORD6;
#endif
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
    float4 uv1        : TEXCOORD5;
    float4 tangentWS  : TEXCOORD6;
#ifdef HACS_FINISH
    float3 restOS     : TEXCOORD7;   // (F5) the point as the mesh was made (before the bones move it): the steel's polish and scratches are laid by it and stay on the plate
#endif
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
    half3 normalTS;     // a tangent space normal (the mesh's tangents), used where useTS is 1
    half  useTS;
    half  facing;       // 1 on a front face, -1 on a back face
    half  skin;         // 1 on skin: the look profile's subsurface wrap and sweat apply
    half  coat;         // 0 to 1: a clear coat over the paint (lacquer, polished plate): the look profile's switch applies
    half  gilt;         // (F5) 0 to 1: gilt brass: a broad warm lobe of the sun over it, so borders and rivets catch a low sun
};

// The shaders written out of a parity shader's own surface function (Face, Helm, Armour) keep its text: these give it the names it had under Unity's surface shaders.
half3 GammaToLinearSpace(half3 sRGB) { return sRGB * (sRGB * (sRGB * 0.305306011 + 0.682171111) + 0.012522878); }  // UnityCG.cginc's
#define fixed half
#define fixed2 half2
#define fixed3 half3
#define fixed4 half4
#define tex2D(tex, uv) SAMPLE_TEXTURE2D(tex, sampler##tex, uv)
#define tex2Dgrad(tex, uv, dx, dy) SAMPLE_TEXTURE2D_GRAD(tex, sampler##tex, uv, dx, dy)
struct HacsInput { float2 uv_MainTex; float2 uv_Albedo; float4 color; float4 vcolor; float2 pbr; float3 worldPos; half facing; };
struct SurfaceOutputStandard { half3 Albedo; half3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; half Alpha; };

// Globals the look profile sets (ShowcaseDirector): what URP adds over the parity look's surfaces, each a switch.
float _HacsSss;         // skin: the sun let through the terminator, tinted red
float4 _HacsTan;        // skin: the place's sun on it (rgb the albedo is multiplied by, a how much; unset, nothing: every place but the arena)
float _HacsSweat;       // skin: a sharp specular lobe (sweat)
float _HacsClearCoat;   // lacquer and plate: a clear coat over the paint
float4 _HacsRelief;     // skin (slice V3d): the muscles' relief drawn out: x the furrows' shade, y their occlusion, z the bellies' lift (unset, nothing: SkinRelief.cs writes the height to the vertex colour's alpha)
float4 _HacsSkinFeel;   // skin (slice V3f): x its smoothness scaled, y the sweat's lobe scaled, z the face's share of the tan, w the skin's grain (pores, blotches); unset (w 0), nothing
float4 _HacsDents[4];   // soft flesh (slice V3d, FleshDent.cs): a man's last blows, each its point in the mesh's rest space (xyz) and its offset along the normal now (w, m; inward negative)

#ifdef HACS_ARMOUR
#include "HacsArmourSway.g.hlsl"
#endif

void HacsSkin(Attributes a, inout float3 p, inout float3 n, inout float4 tan)
{
#ifdef HACS_ARMOUR
    // (slice V3d) the flesh's dent under a blow, before the bones move the point (soft.js: each vertex along its rest normal, by the blow's falloff exp(-d^2 / spread^2), spread 0.09 m)
    float dent = 0.0;
    for (int k = 0; k < 4; k++) { float3 off = p - _HacsDents[k].xyz; dent += _HacsDents[k].w * exp(-dot(off, off) / (0.09 * 0.09)); }
    p += n * dent;
    HacsArmourSkin(a, p, n, tan);
#elif defined(HACS_SKINNED)
    int bs = (int)UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase);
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
    float4 tan = a.tangent;
    HacsSkin(a, p, n, tan);
    o.positionWS = TransformObjectToWorld(p);
    o.normalWS = normalize(TransformObjectToWorldNormal(n, false));
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = a.uv;
    o.uv1 = a.uv1;
    o.color = a.color;
    o.tangentWS = float4(TransformObjectToWorldDir(tan.xyz, false), tan.w * GetOddNegativeScale());
#ifdef HACS_FINISH
    o.restOS = a.positionOS.xyz;
#endif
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
    float4 tan = a.tangent;
    HacsSkin(a, p, n, tan);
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
    float4 tan = a.tangent;
    HacsSkin(a, p, n, tan);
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
