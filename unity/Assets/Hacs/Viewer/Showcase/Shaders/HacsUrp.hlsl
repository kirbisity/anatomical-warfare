// The showcase look's shared shader code (Universal Render Pipeline, slice S1): the vertex inputs of the viewer's own meshes, the GPU skinning of
// Hacs/Skinned (a vertex carries its four bones in uv2 and their weights in uv3; _Bones holds three float4 rows a bone, Unity axes, a man's first bone
// at his instance's _BoneBase), and the passes URP wants of an opaque shader: ForwardLit (UniversalFragmentPBR), ShadowCaster, DepthOnly, DepthNormals.
// A shader file defines, before including this:
//   HACS_SKINNED     the vertex is skinned by _Bones
//   HACS_INST_COLOR  the colour is per instance (_Color, instanced)
//   HACS_KIT         (with HACS_SKINNED) a modelled armour kit: his colours, his lost parts and the kit's own bones in his block (HacsKitVert.hlsl)
//   HACS_SKIN_DETAIL (with HACS_SKINNED) a bare body's skin made in the shader: uv carries the rest point and the joint share (HacsSkinDetail)
// and these local keywords, where the shader declares them:
//   _HEAD_BANK       (w4s) a crowd's painted head: its vertex read from _HeadBank at its instance's _HeadSlot + SV_VertexID (HeadRenderer's banks: one
//                    mesh of a lattice's triangles draws every template's head of that lattice). (w4x) Packed: the point 16 bits an axis over its
//                    template's bounds (_HeadBounds, two rows a template: _HeadVertices vertices each), the normal octahedral, the paint sRGB 10 bits a
//                    channel; the tangent is made at right angles to the normal (a painted head's shading normal is the vertex normal)
//   _SHOE_PAINT      (w4s) a crowd shoe: its colour its shape's per-vertex paint (_ShoeWeights) in its man's palette (_ShoePalettes at _ShoeMan)
//   HACS_PASS_FORWARD / _SHADOW / _DEPTH / _NORMALS  the pass it is included for
// and, for the forward pass, a function  void HacsSurface(Varyings i, inout HacsSurf s)  between this file's types and HacsUrpForward.hlsl.
#ifndef HACS_URP_INCLUDED
#define HACS_URP_INCLUDED
// (round 20) the showcase look's URP shaders: a parity shader's text read into one (showcase-shaders.mjs) may tell the two looks apart by it
#define HACS_SHOWCASE 1

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#ifdef HACS_PASS_FORWARD
#if defined(HACS_SKINNED) || defined(HACS_FINISH) || defined(HACS_FIGURE) || defined(HACS_HANDS)
// (the screen's occlusion on a man is taken a share of, HacsUrpForward: whole, its grain lay as brown blotches on his arms and neck and blacked his shaded side. URP leaves it
// off a transparent surface's lighting)
#define _SURFACE_TYPE_TRANSPARENT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"
#undef _SURFACE_TYPE_TRANSPARENT
#endif
#include "FlameLights.hlsl"
#endif
#ifdef HACS_PASS_SHADOW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#endif

#ifdef HACS_SKINNED
StructuredBuffer<float4> _Bones;
#endif
#if defined(_HEAD_BANK) || defined(_SHOE_PAINT)
// sRGB to linear, exactly (Unity's Mathf.GammaToLinearSpace, which made the meshes' colours): here, as the core library's comes in later in some passes
float3 HacsSrgbToLinear(float3 c)
{
    float3 lo = c / 12.92, hi = pow(max((c + 0.055) / 1.055, 0.0), 2.4);
    return float3(c.r <= 0.04045 ? lo.r : hi.r, c.g <= 0.04045 ? lo.g : hi.g, c.b <= 0.04045 ? lo.b : hi.b);
}
#endif
#ifdef _HEAD_BANK
StructuredBuffer<uint4> _HeadBank;
StructuredBuffer<float4> _HeadBounds;
float _HeadVertices;
// a banked vertex unpacked: its point (object space), its normal and its paint (linear)
void HacsBankVertex(uint slot, uint vertexID, out float3 p, out float3 n, out float4 c)
{
    uint4 q = _HeadBank[slot + vertexID];
    uint t = slot / (uint)(_HeadVertices + 0.5);
    float3 low = _HeadBounds[t * 2u].xyz, size = _HeadBounds[t * 2u + 1u].xyz;
    p = low + size * (float3(q.x & 0xffffu, q.x >> 16, q.y & 0xffffu) / 65535.0);
    float2 f = float2(q.z & 0xffffu, q.z >> 16) / 65535.0 * 2.0 - 1.0;
    n = float3(f.x, f.y, 1.0 - abs(f.x) - abs(f.y));
    float k = saturate(-n.z);
    n.xy += float2(n.x >= 0.0 ? -k : k, n.y >= 0.0 ? -k : k);
    n = normalize(n);
    float3 srgb = float3(q.w & 1023u, (q.w >> 10) & 1023u, (q.w >> 20) & 1023u) / 1023.0;
    c = float4(HacsSrgbToLinear(srgb), 1.0);
}
#endif
#ifdef _SHOE_PAINT
// (a vertex's paint, seven rows: the black palette's colour, then what white in each of the upper, accent, skin, gold, trim and steel adds; a man's
// palette, six rows: those colours, sRGB)
StructuredBuffer<float4> _ShoeWeights;
StructuredBuffer<float4> _ShoePalettes;
#endif

UNITY_INSTANCING_BUFFER_START(Props)
#ifdef HACS_INST_COLOR
    UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
#endif
#ifdef HACS_SKINNED
    UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
#endif
#ifdef _HEAD_BANK
    UNITY_DEFINE_INSTANCED_PROP(float, _HeadSlot)
#endif
#ifdef _SHOE_PAINT
    UNITY_DEFINE_INSTANCED_PROP(float, _ShoeMan)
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
#if defined(_HEAD_BANK) || defined(_SHOE_PAINT) || defined(HACS_ARMOUR) || defined(HACS_KIT)
    uint vertexID     : SV_VertexID;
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
#if defined(HACS_FINISH) || defined(HACS_HANDS)
    float3 restOS     : TEXCOORD7;   // (F5) the point as the mesh was made (before the bones move it): the steel's polish and scratches are laid by it and stay on the plate
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

#if defined(_HACS_FADE) && !defined(HACS_PASS_SHADOW)
// One body fading into another on the same bones (BodyRendererClose.cs, a kit's levels in BodyRendererKits.cs): the pixels of a screen's dither shared between the two, `share` of them the one's, and the
// rest, named by -share, the other's.
void HacsFade(Varyings i)
{
#ifdef HACS_KIT
    float share = _Bones[(int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3 + 5].x;
#else
    float share = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).a;
#endif
    float dither = frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715))));
    clip(share > 0.0 ? share - dither - 1e-4 : dither + share);
}
#endif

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
    half  oily;         // (round 18) the photo face's second, sharper lobe (forehead, nose, cheekbones), its weight: LightingHacsSkin's
    half  thin;         // (round 18) how thin the skin is (the ears' rim), lit through from behind in thinTint: LightingHacsSkin's
    half3 thinTint;
    half  eye;          // 1 on an open eye: its paint as dark as it is, a wet mirror's few per cent and no more
    half  wet;          // (skin) where the look's sweat lies: 1 everywhere unless the surface says less (a bare body's oil comes in patches)
    half  drink;        // (wet) 1: woven cloth or bare wood, whatever its baked gloss says (a banner's 0.6 read as hide and hardly darkened in rain); 0: HacsWet judges by the gloss
    half  satin;        // (skin) a bare body's own shine, 0 to 1: more on what stands out, none in a hollow
    half  hollow;       // (skin) how deep between the muscles or bones a point lies
    half3 glossWS;      // (skin) the normal its shine goes by: the surface's, sharper than the light scattered under it shows
    half3 broadWS;      // (skin) the body's normal without the anatomy
};

// The shaders written out of a parity shader's own surface function (Face, Helm, Armour) keep its text: these give it the names it had under Unity's surface shaders.
half3 GammaToLinearSpace(half3 sRGB) { return sRGB * (sRGB * (sRGB * 0.305306011 + 0.682171111) + 0.012522878); }  // UnityCG.cginc's
#define fixed half
#define fixed2 half2
#define fixed3 half3
#define fixed4 half4
#define tex2D(tex, uv) SAMPLE_TEXTURE2D(tex, sampler##tex, uv)
// (round 18) the built-in names the faces lane's Hacs/Face surface reads (the catchlight: the key light and the sky above): URP's main light and SH
#ifndef UNITY_PI
#define UNITY_PI PI
#endif
#ifdef HACS_PASS_FORWARD
#define _LightColor0 _MainLightColor
half3 ShadeSH9(float4 n) { return max(half3(0, 0, 0), SampleSH(n.xyz)); }
// (the official look's probe irradiance, which the open-air shaders' library computes from uHacsSH: in this look URP's own ambient SH is the place's)
float3 HacsProbeIrradiance(float3 n) { return ShadeSH9(float4(n, 1.0)) * PI; }
#endif
#ifndef HACS_LOOK_GLOBAL
#define HACS_LOOK_GLOBAL
float uHacsLook;
#endif
#define tex2Dgrad(tex, uv, dx, dy) SAMPLE_TEXTURE2D_GRAD(tex, sampler##tex, uv, dx, dy)
#define tex2Dlod(tex, uv) SAMPLE_TEXTURE2D_LOD(tex, sampler##tex, (uv).xy, (uv).w)
struct HacsInput { float2 uv_MainTex; float2 uv_Albedo; float4 color; float4 vcolor; float4 pbr; float3 worldPos; half facing; };
struct SurfaceOutputStandard { half3 Albedo; half3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; half Alpha; };

// Globals the look profile sets (ShowcaseDirector): what URP adds over the parity look's surfaces, each a switch.
float _HacsSss;         // skin: light scattered under it (HacsSkinDiffuse: red reaching past the terminator and the shadow's edge, the front as Lambert's)
float4 _HacsTan;        // skin: the place's sun on it (rgb the albedo is multiplied by, a how much; unset, nothing: every place but the arena). A tan is a
                        // step down the skin ladder (GladiatorKit.Tan), never a colour over the skin: a skin colour times a skin colour is red
float _HacsSweat;       // skin: the oil's sharp lobe stronger (sweat), where the surface's wet says
float _HacsClearCoat;   // lacquer and plate: a clear coat over the paint

// (round 15, review B#9) The lofted armour's bare skin (neck, arms, legs: the vertices whose uv1.x is 1, SplitMeshes) lit as Hacs/Showcase/Skinned
// lights a bare body and the face is lit (HacsUrpForward: skin's wrap and sheen, and the look's subsurface, sweat and tan), so the neck meets the face
// in one light. A material float (ArmourSkins.Make sets it on the body's part), 0 unless set.
float _SkinInUv1;
// (round 16) A photo head's skirt feathered into the neck it ends in: uv1.x how far down the skirt (0 at the jaw line), uv1.yzw the neck's normal
// there (object space; HeadRenderer.Make). Set in the photo head's property block, 0 unless set.
float _HeadFeather;
float4 _HeadSkin;       // the cast's skin (linear), the body's neck's paint

#ifdef HACS_ARMOUR
#include "HacsArmourSway.g.hlsl"
#endif
#ifdef HACS_KIT
#include "HacsKitVert.hlsl"
#endif

#if defined(HACS_ARMOUR) || defined(HACS_KIT)
// The simulated cloth of the one or two men who have it (Viewer/Cloth, BodyRendererCloth.cs): for each of the mesh's vertices a point (w 1: simulated) and a normal,
// world space. _ClothShare is how much of it is drawn over the body's own cloth, which every vertex still has under it: 0 for everybody else, and the body's own
// again in the frame a point of the cloth breaks (_ClothStat[0]: points that are no number or have flown off).
StructuredBuffer<float4> _ClothOut;
StructuredBuffer<uint> _ClothStat;
float _ClothShare;

void HacsCloth(uint vertex, inout float3 p, inout float3 n)
{
    if (_ClothShare <= 0.0) return;
    if (_ClothStat[0] != 0u) return;
    float4 at = _ClothOut[vertex * 2u];
    if (at.w < 0.5) return;
    p = lerp(p, at.xyz, _ClothShare);
    n = normalize(lerp(n, _ClothOut[vertex * 2u + 1u].xyz, _ClothShare));
}
#endif

void HacsSkin(Attributes a, inout float3 p, inout float3 n, inout float4 tan)
{
#ifdef HACS_ARMOUR
    HacsArmourSkin(a, p, n, tan);
    HacsCloth(a.vertexID, p, n);
#elif defined(HACS_KIT)
    HacsKitSkin(a, p, n, tan);
    HacsCloth(a.vertexID, p, n);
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
#elif defined(_HEAD_BANK)
    float4 c;
    HacsBankVertex((uint)UNITY_ACCESS_INSTANCED_PROP(Props, _HeadSlot), a.vertexID, p, n, c);
    tan = float4(normalize(cross(n, abs(n.y) < 0.999 ? float3(0, 1, 0) : float3(1, 0, 0))), 1.0);
#endif
}

// (w4s) the vertex's colour: the mesh's, or a banked head's paint, or a crowd shoe's in its man's palette (as HandsFeetRenderer paints and makes
// one: the sRGB sum to 8 bits a channel, then linear)
float4 HacsColour(Attributes a)
{
#if defined(_HEAD_BANK)
    float3 p, n;
    float4 c;
    HacsBankVertex((uint)UNITY_ACCESS_INSTANCED_PROP(Props, _HeadSlot), a.vertexID, p, n, c);
    return c;
#elif defined(_SHOE_PAINT)
    uint w = a.vertexID * 7u, m = (uint)UNITY_ACCESS_INSTANCED_PROP(Props, _ShoeMan) * 6u;
    float3 c = _ShoeWeights[w].rgb;
    [unroll] for (uint k = 0; k < 6; k++) c += _ShoeWeights[w + 1u + k].rgb * _ShoePalettes[m + k].rgb;
    c = round(saturate(c) * 255.0) / 255.0;
    return float4(HacsSrgbToLinear(c), _ShoeWeights[w].a);
#elif defined(HACS_KIT)
    return HacsKitColour(a);
#else
    return a.color;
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
#if defined(HACS_SKIN_DETAIL) && defined(HACS_SKINNED)
    // (skin) a bare body has no UVs: uv.xyz carries its rest point (the bind pose, m: the skin's detail stays on him as he moves), moved by his place in
    // the bones' buffer so no two men of one template wear the same mottle; uv.w how much of a joint the vertex is (its weight shared between bones)
    float own = UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase);
    float4 bw = a.weights;
    // (the neck is no joint that reddens as a knee or a knuckle does: what a point has of the neck's and the head's bones, rig.js 3 and 4, takes it out of the
    // joints, so the neck is one tone up to the head's own skin)
    float4 ofNeck = step(2.5, a.bones) * step(a.bones, 4.5);
    o.uv = float4(a.positionOS.xyz + frac(own * float3(0.0618, 0.0377, 0.0291)) * 7.0, (1.0 - max(max(bw.x, bw.y), max(bw.z, bw.w))) * (1.0 - saturate(dot(bw, ofNeck) * 4.0)));
#endif
    o.uv1 = a.uv1;
    o.color = HacsColour(a);
    o.tangentWS = float4(TransformObjectToWorldDir(tan.xyz, false), tan.w * GetOddNegativeScale());
#if defined(HACS_FINISH) || defined(HACS_HANDS)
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
#ifdef _HACS_FADE
    UNITY_SETUP_INSTANCE_ID(i);
    HacsFade(i);
#endif
    return 0;
}

half4 NormalsFragment(Varyings i) : SV_TARGET
{
#ifdef _HACS_FADE
    UNITY_SETUP_INSTANCE_ID(i);
    HacsFade(i);
#endif
    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
}
#endif

#endif
