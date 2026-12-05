// Writes the showcase look's URP shaders (Assets/Hacs/Viewer/Showcase/Shaders/*.shader): the four passes URP wants of an opaque shader (ForwardLit,
// ShadowCaster, DepthOnly, DepthNormals) are the same in each, and ShaderLab has no way to share a pass, so they are written from here. Each shader's own
// part is its HacsSurface function (what the surface is: albedo, metal, smoothness, wrap, sheen); the lighting is HacsUrpForward.hlsl's.
//   node unity/Tools~/showcase-shaders.mjs          write
//   node unity/Tools~/showcase-shaders.mjs --check  fail unless the files on disk are what this writes (line endings ignored)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Shaders');
const I = '            ';

function gen(name, defs, props, surf, o = {}) {
  const forward = `        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
${o.blend ? `            Blend SrcAlpha OneMinusSrcAlpha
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
${defs}
            #define HACS_PASS_FORWARD
            #include "HacsUrp.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Gain;
${props}
            void HacsSurface(Varyings i, inout HacsSurf s)
            {
${surf}
            }
            #include "HacsUrpForward.hlsl"
            ENDHLSL
        }
`;
  const others = `        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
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
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
${defs}
            #define HACS_PASS_DEPTH
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
${defs}
            #define HACS_PASS_NORMALS
            #include "HacsUrp.hlsl"
            ENDHLSL
        }
`;
  return `// ${name}: the showcase look's shader (slice S1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs; see HacsUrp.hlsl. Not part of the parity look.
Shader "${name}"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Gain ("Gain", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "${o.blend ? 'Transparent' : 'Opaque'}" "RenderPipeline" = "UniversalPipeline" "Queue" = "${o.blend ? 'Geometry+1' : 'Geometry'}" }
${forward}${o.blend ? '' : others}    }
    Fallback Off
}
`;
}

const files = {
  // bodies: skin with a soft wrap that scatters red, a faint sheen of the skin's oil
  'Skinned.shader': gen('Hacs/Showcase/Skinned', `${I}#define HACS_SKINNED\n${I}#define HACS_INST_COLOR`, '',
`${I}    s.albedo = UNITY_ACCESS_INSTANCED_PROP(HacsInst, _Color).rgb;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.38;
${I}    s.wrap = 0.5;
${I}    s.wrapTint = half3(1.0, 0.62, 0.5);
${I}    s.sheen = 0.15;`),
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
`${I}    s.albedo = UNITY_ACCESS_INSTANCED_PROP(HacsInst, _Color).rgb;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.3;`),
  // weapons and shields: albedo in the vertex colour (alpha: how much of it the side's colour takes), smoothness in uv.x, metalness in uv.y
  'Props.shader': gen('Hacs/Showcase/Props', `${I}#define HACS_INST_COLOR`, '',
`${I}    float3 side = UNITY_ACCESS_INSTANCED_PROP(HacsInst, _Color).rgb;
${I}    s.albedo = i.color.rgb * lerp(float3(1, 1, 1), side, i.color.a);
${I}    s.metallic = saturate(i.uv.y);
${I}    s.smoothness = saturate(i.uv.x) * 0.93;`),
  // the ground: the painted speckle with a broad patchiness, and a detail normal made of the speckle's own light and dark (a height), so that it catches the sun
  'Ground.shader': gen('Hacs/Showcase/Ground', `${I}#define HACS_INST_COLOR`, '',
`${I}    float2 uv = i.uv.xy;
${I}    float3 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
${I}    float2 e = _MainTex_TexelSize.xy * 1.5;
${I}    float h = dot(t, 0.3333);
${I}    float hx = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(e.x, 0)).rgb, 0.3333);
${I}    float hz = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, e.y)).rgb, 0.3333);
${I}    float patch = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * 0.043 + 0.37).g;
${I}    float4 tint = UNITY_ACCESS_INSTANCED_PROP(HacsInst, _Color);
${I}    s.albedo = t * tint.rgb * lerp(0.8, 1.14, patch);
${I}    s.normalWS = normalize(s.normalWS + half3(h - hx, 0, h - hz) * 7.0);
${I}    s.metallic = 0;
${I}    s.smoothness = 0.08 + 0.12 * h;`),
  // the track laid over the field: the same, blended
  'Overlay.shader': gen('Hacs/Showcase/Overlay', `${I}#define HACS_INST_COLOR`, '',
`${I}    float4 c = UNITY_ACCESS_INSTANCED_PROP(HacsInst, _Color);
${I}    s.albedo = c.rgb;
${I}    s.alpha = c.a;
${I}    s.metallic = 0;
${I}    s.smoothness = 0.1;`, { blend: true }),
};

let bad = 0;
for (const [name, text] of Object.entries(files)) {
  const file = path.join(dir, name);
  if (process.argv.includes('--check')) {
    const disk = fs.existsSync(file) ? fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n') : null;
    if (disk !== text) { console.error('differs: ' + name); bad++; }
  } else fs.writeFileSync(file, text);
}
if (bad) process.exit(1);
