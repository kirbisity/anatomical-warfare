// Writes the showcase look's URP shaders (Assets/Hacs/Viewer/Showcase/Shaders/*.shader and *.g.hlsl): the four passes URP wants of an opaque shader (ForwardLit,
// ShadowCaster, DepthOnly, DepthNormals) are the same in each, and ShaderLab has no way to share a pass, so they are written from here. Each shader's own
// part is its HacsSurface function (what the surface is: albedo, metal, smoothness, wrap, sheen); the lighting is HacsUrpForward.hlsl's.
//
// Two kinds of shader. The round-1 ones (Skinned, Horse, Instanced, Props, Ground, Overlay) are written by hand below. The ones of the faces, helmets and armour
// (Face, Helm, Armour) are READ OUT OF THE PARITY SHADERS: their Properties block, their uniforms, helper functions, surface function and (the armour's) sway
// vertex function are cut from Viewer/Shaders/Hacs{Face,Helm,Armour}.shader as they stand, and only the lighting (a Unity surface shader's lighting function, hacsFinal,
// the Input struct, the instancing block) is left to URP. A parity shader that changes its surface changes its showcase twin by running this; a parity shader that
// gains a property, or a vertex stream, the showcase twin does not take makes --check fail (see checkInputs).
// Round 3 (slice F1) adds the open air's (Land, Grass, Crowns, Trunks, Rocks): their whole vertex and fragment text is kept, over the parity air library's own text with
// URP's light, fog and shadows put in (see "the open air" below).
//   node unity/Tools~/showcase-shaders.mjs          write
//   node unity/Tools~/showcase-shaders.mjs --check  fail unless the files on disk are what this writes (line endings ignored), and every parity shader's inputs are taken
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const viewer = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'Assets', 'Hacs', 'Viewer');
const dir = path.join(viewer, 'Showcase', 'Shaders');
const I = '            ';

function gen(name, defs, props, surf, o = {}) {
  // (o.cull: true, Cull Off; a string, that cull, e.g. '[_Cull]': the armour's, so its single-sided skin part stays single-sided as in the parity look)
  const cull = o.cull ? `            Cull ${o.cull === true ? 'Off' : o.cull}\n` : '';
  const body = o.include
    ? `            #include "${o.include}"`
    : `            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Gain;
${props}
            void HacsSurface(Varyings i, inout HacsSurf s)
            {
${surf}
            }`;
  const forward = `        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
${cull}${o.blend ? `            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
` : ''}            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ForwardVertex
            #pragma fragment ForwardFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
${o.pragmas ?? ''}${o.fade ?? ''}            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
${defs}
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
${body}
            #include "HacsUrpForward.hlsl"
            ENDHLSL
        }
`;
  const others = `        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
${cull}            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
${defs}
            #define HACS_PASS_SHADOW
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
${cull}            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
${o.fade ?? ''}${defs}
            #define HACS_PASS_DEPTH
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
${cull}            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
${o.fade ?? ''}${defs}
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
`;
  const properties = o.properties ?? `        _MainTex ("Image", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Gain ("Gain", Float) = 1`;
  return `// ${name}: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "${name}"
{
    Properties
    {
${properties}
    }
    SubShader
    {
        Tags { "RenderType" = "${o.blend ? 'Transparent' : 'Opaque'}" "RenderPipeline" = "UniversalPipeline" "Queue" = "${o.blend ? 'Geometry+1' : 'Geometry'}" }
${forward}${o.blend ? '' : others}    }
    Fallback Off
}
`;
}

// ---------------------------------------------------------------- reading the parity shaders

const lines = (s) => s.replace(/\r\n/g, '\n');
const parityText = (name) => lines(fs.readFileSync(path.join(viewer, 'Shaders', `Hacs${name}.shader`), 'utf8'));
const cgOf = (text) => {
  const a = text.indexOf('CGPROGRAM'), b = text.indexOf('ENDCG');
  if (a < 0 || b < a) throw new Error('no CGPROGRAM block');
  return text.slice(a + 'CGPROGRAM'.length, b);
};
const propertiesOf = (text) => {
  const a = text.indexOf('Properties'), b = text.indexOf('SubShader');
  const open = text.indexOf('{', a), close = text.lastIndexOf('}', b);
  return text.slice(open + 1, close).replace(/^\n/, '').replace(/\n\s*$/, '');
};
const hasProperties = (text) => text.includes('Properties') && text.indexOf('Properties') < text.indexOf('SubShader');
const propertyNames = (text) => hasProperties(text) ? [...propertiesOf(text).matchAll(/^\s*(\w+)\s*\(/gm)].map((m) => m[1]) : [];

function blockAt(text, start) {
  // the text of a block from `start` to its closing brace (and a `;` after a struct), by brace matching
  let at = text.indexOf(start);
  if (at < 0) throw new Error('the parity shader no longer has: ' + start);
  let open = text.indexOf('{', at), depth = 0, i = open;
  for (; i < text.length; i++) {
    if (text[i] === '{') depth++;
    else if (text[i] === '}' && --depth === 0) break;
  }
  let end = i + 1;
  if (text[end] === ';') end++;
  return { from: at, to: end, text: text.slice(at, end) };
}
function cut(text, start) {
  const b = blockAt(text, start);
  return text.slice(0, b.from) + text.slice(b.to).replace(/^\n/, '');
}
const dropLines = (text, re) => text.split('\n').filter((l) => !re.test(l)).join('\n');
function samplers(text) {
  // sampler2D a, b, c;  ->  TEXTURE2D(a); SAMPLER(sampler_a); ...
  return text.replace(/^(\s*)sampler2D\s+([^;]+);/gm, (m, ind, names) =>
    names.split(',').map((n) => n.trim()).map((n) => `${ind}TEXTURE2D(${n}); SAMPLER(sampler${n});`).join('\n'));
}

// The surface part of a parity surface shader: its helpers and its surf, ready for the HLSL of URP.
function surfaceOf(text, remove) {
  let cg = cgOf(text);
  cg = dropLines(cg, /^\s*#(pragma|include)/);
  for (const start of ['struct Input', ...remove]) cg = cut(cg, start);
  cg = cg.replace(/\bInput\b/g, 'HacsInput');
  // the instancing block of a surface shader: the URP shader has its own (Props, in HacsUrp.hlsl)
  cg = cg.replace(/^\s*UNITY_INSTANCING_BUFFER_START\(Props\)[\s\S]*?UNITY_INSTANCING_BUFFER_END\(Props\)\n/m, '');
  cg = samplers(cg);
  return cg.replace(/\n{3,}/g, '\n\n').trim();
}

// The parity look's global uHacsLook (HacsEnv.cginc: 0 the classic look, 1 the official look in the open air, 2 in a hall), which the helmet and armour
// surfaces read (W1d: the official steel's roughness): declared once, whichever of the air library and a surface comes first (F2).
const LOOK_GLOBAL = `#ifndef HACS_LOOK_GLOBAL
#define HACS_LOOK_GLOBAL
float uHacsLook;
#endif
`;

const SHIM = `
void HacsSurface(Varyings i, inout HacsSurf s)
{
    HacsInput IN = (HacsInput)0;
    IN.uv_MainTex = i.uv.xy;
    IN.uv_Albedo = i.uv.xy;
    IN.color = i.color;
    IN.vcolor = i.color;
    IN.pbr = i.uv1;
    IN.worldPos = i.positionWS;
    IN.facing = s.facing;
    SurfaceOutputStandard o = (SurfaceOutputStandard)0;
    o.Occlusion = 1;
    o.Normal = float3(0, 0, 1);
    surf(IN, o);
    s.albedo = o.Albedo;
    s.metallic = o.Metallic;
    s.smoothness = o.Smoothness;
    s.occlusion = o.Occlusion;
    s.emission = o.Emission;
    s.normalTS = o.Normal;
    s.useTS = 1;
`;

const header = (what) => `// ${what}\n// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.\n`;

const generated = {}; // the files this writes: name -> text

// ---- Hacs/Face (HacsFace.shader): the photo head's skin
{
  const p = parityText('Face');
  let surf = surfaceOf(p, ['void hacsFinal', 'void vert(inout appdata_full v)', 'half4 LightingHacsSkin(', 'void LightingHacsSkin_GI(']);
  // (the parity face's surf writes a SurfaceOutputSkin, with the oily lobe and the thin ears' rim)
  const skinShim = SHIM.replace('SurfaceOutputStandard o = (SurfaceOutputStandard)0;', 'SurfaceOutputSkin o = (SurfaceOutputSkin)0;');
  generated['HacsFaceSurf.g.hlsl'] = header('Hacs/Showcase/Face: the parity face shader\'s uniforms, helpers and surface function (slice G5a, G5c).') + surf + '\n' + skinShim + `    s.skin = 1;
    // (the skin's second, sharper lobe and the ears' rim lit through: LightingHacsSkin's, in HacsUrpForward.hlsl)
    s.oily = o.Oily * _Sheen;
    s.eye = o.Eye;
    s.thin = o.Thin;
    s.thinTint = _ScatterTint.rgb * _ScatterTint.rgb;
#ifndef _PAINTED
    // (the sun let a way through the skin: LightingHacsSkin's wrap, the look's own wrap in HacsUrpForward.hlsl)
    s.wrap = _Scatter;
    s.wrapTint = half3(1, 1, 1);
#endif
}
`;
  // (w4s: _HEAD_BANK, a crowd's painted heads drawn from HeadRenderer's banks, every pass: see HacsUrp.hlsl)
  // (HacsFaceHard.hlsl: soot, hollows and dry lips laid over the generated surface; it names the generated function HacsFaceSurface and defines HacsSurface)
  generated['Face.shader'] = gen('Hacs/Showcase/Face', `${I}#define HACS_FIGURE\n${I}#pragma multi_compile_local_vertex _ _HEAD_BANK`, '', '', { include: 'HacsFaceHard.hlsl', properties: propertiesOf(p), pragmas: `${I}#pragma multi_compile _ _PAINTED\n` });
}

// ---- Hacs/Helm (HacsHelm.shader): the helmets, plumes, crests and scabbards
{
  const p = parityText('Helm');
  const surf = surfaceOf(p, ['void hacsFinal', 'void vert(inout appdata_full v, out Input o)']);
  generated['HacsHelmSurf.g.hlsl'] = header('Hacs/Showcase/Helm: the parity helmet shader\'s uniforms and surface function (slice G4-W2).') + LOOK_GLOBAL + surf + '\n' + SHIM +
    `    // (the lacquer of a war mask, the polished steel: a clear coat over them where the look has one)
    s.coat = (_Mode > 1.5 && _Mode < 2.5) ? 1 : (o.Metallic > 0.2 ? 0.5 : 0);
}
`;
  generated['Helm.shader'] = gen('Hacs/Showcase/Helm', `${I}#define HACS_INST_COLOR\n${I}#define HACS_FINISH`, '', '', { include: 'HacsHelmSurf.g.hlsl', properties: propertiesOf(p) });
}

// ---- Hacs/Armour (HacsArmour.shader): the lofted armour's parts, with the cloth's sway
{
  const p = parityText('Armour');
  const cg = cgOf(p);
  const defines = cg.split('\n').filter((l) => /^\s*#define (SWAY_|WIND_|BONE_CHEST)/.test(l)).map((l) => l.trim());
  const uniforms = cg.split('\n').filter((l) => /^\s*float4? _Cloth/.test(l)).map((l) => l.trim());
  if (defines.length < 10 || uniforms.length < 4) throw new Error('the armour shader no longer has its sway constants or uniforms');
  const struct = blockAt(cg, 'struct appdata_armour').text.replace(/^\s*UNITY_VERTEX_INPUT_INSTANCE_ID\n/m, '');
  const turned = blockAt(cg, 'float3 clothTurned(').text;
  const boneTurn = blockAt(cg, 'float3x3 boneTurn(').text;
  let vert = blockAt(cg, 'void vert(inout appdata_armour v)').text;
  vert = vert.replace('void vert(', 'void HacsArmourVert(').replace(/^\s*UNITY_SETUP_INSTANCE_ID\(v\);\n/m, '').replace(/^\s*#(ifndef SHADER_TARGET_SURFACE_ANALYSIS|endif)\n/gm, '');
  generated['HacsArmourSway.g.hlsl'] = header('Hacs/Showcase/Armour: the parity armour shader\'s sway of loose cloth and giving armour (src/clothsway.js SWAY_MOVE), run after the GPU skinning.') + `
${defines.join('\n')}

${uniforms.join('\n')}

${struct}

${turned}

${boneTurn}

${vert}

void HacsArmourSkin(Attributes a, inout float3 p, inout float3 n, inout float4 tan)
{
    appdata_armour v;
    v.vertex = float4(p, 1);
    v.tangent = tan;
    v.normal = n;
    v.texcoord = a.uv;
    v.texcoord1 = a.uv1;
    v.texcoord2 = a.bones;
    v.texcoord3 = a.weights;
    v.texcoord4 = a.uv4;
    v.texcoord5 = a.uv5;
    v.texcoord6 = a.uv6;
    v.color = a.color;
    HacsArmourVert(v);
    p = v.vertex.xyz;
    n = v.normal;
    tan = v.tangent;
}
`;
  // what the parity vertex function reads must be what the URP Attributes carry (uv0 to uv6, the tangent, the bones in uv2 and uv3)
  const reads = new Set([...vert.matchAll(/\bv\.(\w+)/g)].map((m) => m[1]));
  for (const r of reads) if (!['vertex', 'tangent', 'normal', 'texcoord2', 'texcoord3', 'texcoord4', 'texcoord5', 'texcoord6'].includes(r))
    throw new Error('the armour shader\'s vertex function reads v.' + r + ', which the showcase twin does not carry');
  const surf = surfaceOf(p, ['struct appdata_armour', 'void hacsFinal', 'float3 clothTurned(', 'float3x3 boneTurn(', 'void vert(inout appdata_armour v)', 'void vertIn('])
    .split('\n').filter((l) => !/^\s*#define (SWAY_|WIND_|BONE_CHEST)/.test(l) && !/^\s*float4? _Cloth/.test(l) && !/^\s*#(ifndef|endif)/.test(l) && !/StructuredBuffer<float4> _Bones/.test(l)).join('\n');
  generated['HacsArmourSurf.g.hlsl'] = header('Hacs/Showcase/Armour: the parity armour shader\'s uniforms, cloth atlas and surface function (slice G4-W1c).') + LOOK_GLOBAL + surf + '\n' + SHIM +
    `    // (polished plate and the tiles' metal: a clear coat over them where the look has one; not the dull iron plates inside cloth over plates)
    s.coat = (_Mode > 0.5 && _Mode < 2.5 && o.Metallic > 0.4 && !(_Fabric > 0.5 && s.facing < 0)) ? 0.6 : 0;
    // (cloth over plates, _Fabric: no clear coat on its cloth, but the soft grazing sheen of wool or cotton; its rivet heads keep the metal's)
    s.sheen = (_Mode > 1.5 && _Mode < 2.5 && _Fabric > 0.5) ? 0.55 * (1.0 - saturate(o.Metallic * 2.0)) : 0;
}
`;
  generated['Armour.shader'] = gen('Hacs/Showcase/Armour', `${I}#define HACS_SKINNED\n${I}#define HACS_INST_COLOR\n${I}#define HACS_ARMOUR\n${I}#define HACS_FINISH`, '', '', { fade: `${I}#pragma multi_compile_local_fragment _ _HACS_FADE\n`, include: 'HacsArmourSurf.g.hlsl', properties: propertiesOf(p), cull: '[_Cull]' });
}

// ---------------------------------------------------------------- the open air: the land and the plants (slice F1)
//
// Hacs/Land (L2) and Hacs/Grass, Crowns, Trunks, Rocks (L3) are not surface shaders: each is a vertex and a fragment function over L1's air library (HacsEnv.cginc,
// HacsPlantsEnv.cginc), which reads the near map (uEnvMap, uEnvCover), the noise picture, the wind and the clouds by the JS's names. Their twins keep ALL of that text as it
// stands (the placing of the blades, the cards and the tubes, the sway, the colour, the near map's reads, the instanced buffers) and give it URP's air instead of the
// page's, in two generated libraries made of the parity ones' own text:
//   HacsUrpAir.g.hlsl     HacsEnv.cginc with the four lights the shaders read (uEnvSunDir, uEnvSunColour, uEnvSkyLight, uEnvBounce) made the showcase's (its main light,
//                         its ambient's sky and ground) and the sun's shadow (UNITY_LIGHT_ATTENUATION, SHADOW_ATTENUATION) URP's cascades. The haze is the parity
//                         air's own (its Rayleigh and haze column, the airlight lit by the showcase's sun): URP's exponential fog, the men's, takes far land whole
//                         (the hills went flat), the air's keeps their colour under it; within the fight's few tens of metres the two agree.
//   HacsUrpPlants.g.hlsl  HacsPlantsEnv.cginc with its clip and camera made URP's (in the shadow caster pass the clip is the light's, biased, and the cards face the sun).
// Each twin has URP's four passes: ForwardLit (the parity fragment), ShadowCaster (the plants: the director lets the trees and rocks cast), DepthOnly, DepthNormals.

const cgincText = (name) => lines(fs.readFileSync(path.join(viewer, 'Shaders', name), 'utf8'));
function mustReplace(text, from, to, what) {
  if (typeof from === 'string' ? !text.includes(from) : !from.test(text)) throw new Error('the parity air library no longer has ' + what);
  return text.replace(from, to);
}
const LIGHTS = ['uEnvSunDir', 'uEnvSunColour', 'uEnvSkyLight', 'uEnvBounce'];

{
  let t = cgincText('HacsEnv.cginc');
  t = mustReplace(t, /^#include "UnityCG.cginc"\n/m, '', 'its UnityCG include');
  t = mustReplace(t, '#include "HacsEnvConfig.g.cginc"', '#include "Assets/Hacs/Viewer/Shaders/HacsEnvConfig.g.cginc"', 'its config include');
  for (const u of LIGHTS) t = mustReplace(t, new RegExp(`^float3 ${u};`, 'm'), `static float3 ${u};  // (the showcase's: HacsUrpAirBegin)`, u);
  t = mustReplace(t, /^float uHacsLook;[^\n]*\n/m, LOOK_GLOBAL, 'uHacsLook');
  t = samplers(t);
  // (F3: the air's own light, the page's sky in every direction, is the showcase's away from the sun: _HacsAirTone, the director's from the look. The page's
  // mist is one pale colour all round; the video's is dark green-grey in the wood's shade and white only where the sun reaches it (the volumetric light adds that, through the shadows). rgb the air's light away from the
  // sun as a share of the page's, a how much of it is on (0: the page's air, as the other looks keep it). The sun's own glare in the air is untouched.)
  t = mustReplace(t, '// ---- the sky ---', `float4 _HacsAirTone;
float3 HacsUrpAirTone(float3 dir, float3 sun)
{
    // (all round, toward the sun too: there the air is white where the sun reaches it, which is the volumetric light's to add, so the crowns' shadows cut it)
    return lerp(float3(1.0, 1.0, 1.0), _HacsAirTone.rgb, _HacsAirTone.a);
}

// ---- the sky ---`, 'the sky\'s heading');
  t = mustReplace(t, 'return sky * (1.0 + aureole * (lobe - 1.0)) * (1.0 - once * (1.0 - share)) + glare * share;',
    'return sky * HacsUrpAirTone(dir, sun) * (1.0 + aureole * (lobe - 1.0)) * (1.0 - once * (1.0 - share)) + glare * share;', 'the airlight\'s return');
  t = mustReplace(t, /\n#endif\s*$/, `
// ---- the showcase's side (written by showcase-shaders.mjs) -------------------------------------------------------------------------------------
// The light the parity text reads is the showcase's: its sun (URP's main light, the JS's axes) and its ambient's sky above and ground below.
void HacsUrpAirBegin()
{
    Light sun = GetMainLight();
    uEnvSunDir = HacsDirJs(sun.direction);
    uEnvSunColour = sun.color;
    uEnvSkyLight = max(SampleSH(float3(0, 1, 0)), 0);
    uEnvBounce = max(SampleSH(float3(0, -1, 0)), 0);
}

// The sun's shadow is URP's (its cascades and soft filter), read where the fragment is: SHADOW_COORDS keeps the vertex's world position (Unity's axes), from its clip.
float3 HacsUrpWorldFromClip(float4 clip) { float4 w = mul(UNITY_MATRIX_I_VP, clip); return w.xyz / w.w; }
half HacsUrpShadow(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return MainLightShadow(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1), _MainLightOcclusionProbes);
#else
    return 1;
#endif
}
#define SHADOW_COORDS(n) float3 hacsShadowWS : TEXCOORD##n;
#define TRANSFER_SHADOW(o) o.hacsShadowWS = HacsUrpWorldFromClip(o.pos);
#define SHADOW_ATTENUATION(i) HacsUrpShadow(i.hacsShadowWS)
#define UNITY_LIGHT_ATTENUATION(name, i, world) float name = HacsUrpShadow(i.hacsShadowWS)

#endif
`, 'its closing #endif');
  generated['HacsUrpAir.g.hlsl'] = header('Hacs/Showcase open air: the parity air library (HacsEnv.cginc, slice L1) with the showcase\'s light and shadows (slice F1).') + t;
}

{
  let t = cgincText('HacsPlantsEnv.cginc');
  t = mustReplace(t, /^#include "HacsEnv.cginc"\n/m, '', 'its HacsEnv include');
  t = mustReplace(t, '#include "HacsPlantsConst.cginc"', `#include "Assets/Hacs/Viewer/Shaders/HacsPlantsConst.cginc"

// ---- the showcase's side (written by showcase-shaders.mjs): the camera and the clip are URP's; in the shadow caster pass the clip is the light's, biased as URP's
// own, and the "camera" is far up the sun's way, so that the leaf cards face the sun in its map ----
#ifdef HACS_PASS_SHADOW
float3 _LightDirection;
#endif
float3 HacsPlantsCamera()
{
#ifdef HACS_PASS_SHADOW
    float3 eye = _LightDirection * 1e5;
#else
    float3 eye = _WorldSpaceCameraPos;
#endif
    return float3(eye.x, eye.y, -eye.z);
}

float4 HacsPlantsClip(float3 world)
{
    float3 positionWS = float3(world.x, world.y, -world.z);
#ifdef HACS_PASS_SHADOW
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, _LightDirection, _LightDirection)));
#else
    return TransformWorldToHClip(positionWS);
#endif
}`, 'its config include');
  for (const f of ['float3 HacsPlantsCamera()', 'float4 HacsPlantsClip(']) t = cut(t, f);
  generated['HacsUrpPlants.g.hlsl'] = header('Hacs/Showcase open air: the parity plants\' library (HacsPlantsEnv.cginc, slice L3) on URP\'s camera and clip (slice F1).') + t;
}

// Text taken out of a shader, its common indent taken off (a block cut from its first line: the lines after it)
function dedent(text, cutFirst = false) {
  const ls = text.split('\n');
  const rest = cutFirst ? ls.slice(1) : ls;
  const least = Math.min(...rest.filter((l) => l.trim()).map((l) => l.match(/^ */)[0].length));
  return ls.map((l, k) => (cutFirst && k === 0) || !l.trim() ? l.trimEnd() : l.slice(least)).join('\n');
}

// One twin: the parity shader's CG text (the land's pass, or the plants' CGINCLUDE) kept whole, its forward and depth fragments, and URP's passes round them.
function openAirTwin(parity, o) {
  const p = parityText(parity);
  const shared = o.include
    ? (() => { const a = p.indexOf('CGINCLUDE'), b = p.indexOf('ENDCG', a); if (a < 0 || b < a) throw new Error(parity + ': no CGINCLUDE'); return p.slice(a + 'CGINCLUDE'.length, b); })()
    : cgOf(p);
  // the parity's own fragments: the forward one (the first pass's `frag`) and, the plants', the shadow pass's `fragDepth` (the crowns' clips by the leaf)
  let body = dedent(samplers(dropLines(shared, /^\s*#(pragma|include)/)).replace(/\n{3,}/g, '\n\n').replace(/^\n+|\s+$/g, ''));
  let frag = '', depth = '';
  if (o.include) {
    const passes = p.slice(p.indexOf('ENDCG', p.indexOf('CGINCLUDE')));
    frag = dedent(blockAt(passes, 'float4 frag(v2f i)').text, true);
    depth = dedent(blockAt(passes, 'float4 fragDepth(v2f i)').text, true);
  } else {
    // (the land: its frag is in the shared text; it casts nothing, so its depth fragment clips nothing)
    depth = 'float4 fragDepth(v2f i) : SV_Target { return 0; }';
  }
  const props = hasProperties(p) ? propertiesOf(p) : '';
  const lib = `#include "HacsUrpEnv.hlsl"
#include "HacsUrpAir.g.hlsl"
${o.include ? '#include "HacsUrpPlants.g.hlsl"\n' : ''}`;
  const code = `${body}
${frag ? '\n' + frag + '\n' : ''}
${depth}

// (the showcase's light is set before the parity's functions run, in each stage)
v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(${o.normal}), 0.0); }`;
  const indent = (s) => s.split('\n').map((l) => (l.trim() ? '            ' + l : '')).join('\n');
  const pass = (name, mode, vertex, fragment, define, state, pragmas = '') => `        Pass
        {
            Name "${name}"
            Tags { "LightMode" = "${mode}" }
${state}            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ${vertex}
            #pragma fragment ${fragment}
${pragmas}            #define ${define}
${indent(lib + code)}
            ENDHLSL
        }
`;
  const forwardPragmas = `            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
`;
  const cull = `            Cull ${o.cull}\n`;
  return `// Hacs/Showcase/${parity}: the showcase look's twin of Hacs/${parity} (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/${parity}"
{
    Properties
    {
${props}
    }
    SubShader
    {
        Tags { ${o.tags} "RenderPipeline" = "UniversalPipeline" }
${pass('ForwardLit', 'UniversalForward', 'vertUrp', 'fragUrp', 'HACS_PASS_FORWARD', cull + (o.forwardState ?? ''), forwardPragmas)}${o.casts ? pass('ShadowCaster', 'ShadowCaster', 'vertUrp', 'fragDepth', 'HACS_PASS_SHADOW', cull + '            ZWrite On\n            ZTest LEqual\n            ColorMask 0\n') : ''}${pass('DepthOnly', 'DepthOnly', 'vertUrp', 'fragDepthUrp', 'HACS_PASS_DEPTH', cull + '            ZWrite On\n            ColorMask R\n')}${pass('DepthNormals', 'DepthNormals', 'vertUrp', 'fragNormalsUrp', 'HACS_PASS_NORMALS', cull + '            ZWrite On\n')}    }
    Fallback Off
}
`;
}

generated['Land.shader'] = openAirTwin('Land', { tags: '"RenderType" = "Opaque" "Queue" = "Geometry"', cull: 'Back', normal: 'i.normal' });
generated['Grass.shader'] = openAirTwin('Grass', { include: true, tags: '"RenderType" = "Opaque" "Queue" = "Geometry"', cull: 'Off', casts: true, normal: 'float3(0, 1, 0)' });
generated['Crowns.shader'] = openAirTwin('Crowns', { include: true, tags: '"RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "IgnoreProjector" = "True"', cull: 'Off', casts: true,
  normal: 'float3(0, 1, 0)', forwardState: '            AlphaToMask On\n' });
generated['Trunks.shader'] = openAirTwin('Trunks', { include: true, tags: '"RenderType" = "Opaque" "Queue" = "Geometry"', cull: 'Off', casts: true, normal: 'float3(0, 1, 0)' });
generated['Rocks.shader'] = openAirTwin('Rocks', { include: true, tags: '"RenderType" = "Opaque" "Queue" = "Geometry"', cull: 'Off', casts: true, normal: 'HacsDirUnity(i.face)' });

// ---------------------------------------------------------------- the round-1 shaders, by hand

const files = {
  // bodies: skin with a soft wrap that scatters red, a faint sheen of the skin's oil; its mottle, flushed joints, oil and grain made in the shader (HACS_SKIN_DETAIL)
  'Skinned.shader': gen('Hacs/Showcase/Skinned', `${I}#define HACS_SKINNED\n${I}#define HACS_INST_COLOR\n${I}#define HACS_SKIN_DETAIL`, '',
`${I}    s.albedo = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.38;
${I}    s.wrap = 0.5;
${I}    s.wrapTint = half3(1.0, 0.62, 0.5);
${I}    s.sheen = 0.15;
${I}    s.skin = 1;`),
  // horses: the coat image x the painted colour x the gain, a satin coat with a grazing sheen
  'Horse.shader': gen('Hacs/Showcase/Horse', `${I}#define HACS_SKINNED`, '',
`${I}    float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).rgb * i.color.rgb * _Gain;
${I}    s.albedo = saturate(c);
${I}    s.metallic = 0;
${I}    s.smoothness = 0.45;
${I}    s.wrap = 0.3;
${I}    s.wrapTint = half3(0.9, 0.55, 0.4);
${I}    s.sheen = 0.9;`),
  // flat pieces (arena features, the figures' rods, hills): a satin paint
  'Instanced.shader': gen('Hacs/Showcase/Instanced', `${I}#define HACS_INST_COLOR`, '',
`${I}    s.albedo = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.3;`, { fade: `${I}#pragma multi_compile_local_fragment _ _HACS_FADE\n` }),  // (a crowd man's fists giving way to his hands: HacsUrp.hlsl HacsFade)
  // weapons and shields: albedo in the vertex colour (alpha: how much of it the side's colour takes), smoothness in uv.x, metalness in uv.y
  'Props.shader': gen('Hacs/Showcase/Props', `${I}#define HACS_INST_COLOR\n${I}#define HACS_FIGURE`, '',
`${I}    float3 side = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
${I}    s.albedo = i.color.rgb * lerp(float3(1, 1, 1), side, i.color.a);
${I}    s.metallic = saturate(i.uv.y);
${I}    s.smoothness = saturate(i.uv.x) * 0.93;
${I}    s.coat = s.metallic > 0.5 ? 0.5 : 0;`, { pragmas: `${I}#pragma multi_compile_local_vertex _ _SHOE_PAINT\n`, fade: `${I}#pragma multi_compile_local_fragment _ _HACS_FADE\n` }),  // (w4s: _SHOE_PAINT, the crowd's shoes by shape: see HacsUrp.hlsl)
  // (HACS_WET_OFF: the ground and the track on it are no figure's: a man's wetness, HacsWet.hlsl, is not drawn on them)
  // the ground: the painted speckle with a broad patchiness, and a detail normal made of the speckle's own light and dark (a height), so that it catches the sun
  'Ground.shader': gen('Hacs/Showcase/Ground', `${I}#define HACS_INST_COLOR\n${I}#define HACS_WET_OFF`, '',
`${I}    float2 uv = i.uv.xy;
${I}    float3 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
${I}    float2 e = _MainTex_TexelSize.xy * 1.5;
${I}    float h = dot(t, 0.3333);
${I}    float hx = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(e.x, 0)).rgb, 0.3333);
${I}    float hz = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, e.y)).rgb, 0.3333);
${I}    float patch = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * 0.043 + 0.37).g;
${I}    float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
${I}    s.albedo = t * tint.rgb * lerp(0.8, 1.14, patch);
${I}    s.normalWS = normalize(s.normalWS + half3(h - hx, 0, h - hz) * 7.0);
${I}    s.metallic = 0;
${I}    s.smoothness = 0.08 + 0.12 * h;`),
  // the track laid over the field: the same, blended
  'Overlay.shader': gen('Hacs/Showcase/Overlay', `${I}#define HACS_INST_COLOR\n${I}#define HACS_WET_OFF`, '',
`${I}    float4 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
${I}    s.albedo = c.rgb;
${I}    s.alpha = c.a;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.1;`, { blend: true }),
};
Object.assign(generated, files);

// ---------------------------------------------------------------- what each showcase twin must take of its parity shader

// Every property a parity shader declares must be taken by its showcase twin (named in its text), but those listed here, each with the reason it is not.
const parityOf = {
  'Skinned.shader': { parity: 'Skinned', ignore: {} },
  'Horse.shader': { parity: 'Horse', ignore: {} },
  'Instanced.shader': { parity: 'Instanced', ignore: {} },
  'Props.shader': { parity: 'Props', ignore: { _Sheen: 'URP has real reflections: the metals are metal, not held part way (the parity look holds them for want of a sky)' } },
  'Ground.shader': { parity: 'Ground', ignore: {} },
  'Overlay.shader': { parity: 'Overlay', ignore: {} },
  'Face.shader': { parity: 'Face', ignore: {} },
  'Helm.shader': { parity: 'Helm', ignore: { _Sheen: 'the same: the metals are metal' } },
  'Armour.shader': { parity: 'Armour', ignore: {} },
  'Land.shader': { parity: 'Land', ignore: {} },
  'Grass.shader': { parity: 'Grass', ignore: {} },
  'Crowns.shader': { parity: 'Crowns', ignore: {} },
  'Trunks.shader': { parity: 'Trunks', ignore: {} },
  'Rocks.shader': { parity: 'Rocks', ignore: {} },
};
function checkInputs() {
  let bad = 0;
  for (const [file, { parity, ignore }] of Object.entries(parityOf)) {
    const twin = (generated[file] + (file === 'Face.shader' ? generated['HacsFaceSurf.g.hlsl'] : '') + (file === 'Helm.shader' ? generated['HacsHelmSurf.g.hlsl'] : '') +
      (file === 'Armour.shader' ? generated['HacsArmourSurf.g.hlsl'] + generated['HacsArmourSway.g.hlsl'] : '')).replace(/^\s*\/\/.*$/gm, '');
    for (const name of propertyNames(parityText(parity))) {
      if (name in ignore) continue;
      // the twin takes a property if its HLSL names it (instanced or a uniform): a property of the Properties block alone is not taken
      const hlsl = twin.slice(twin.indexOf('HLSLPROGRAM'));
      if (!new RegExp(`\\b${name}\\b`).test(hlsl)) { console.error(`Hacs/Showcase/${path.basename(file, '.shader')} does not take ${parity}'s property ${name}`); bad++; }
    }
  }
  return bad;
}

let bad = checkInputs();
for (const [name, text] of Object.entries(generated)) {
  const file = path.join(dir, name);
  if (process.argv.includes('--check')) {
    const disk = fs.existsSync(file) ? fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n') : null;
    if (disk !== text) { console.error('differs: ' + name); bad++; }
  } else fs.writeFileSync(file, text);
}
if (bad) process.exit(1);
