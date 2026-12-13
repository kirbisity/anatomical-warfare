// The lofted bodies (slice G2): a lit flat colour (Lambert, shadows in and out, as Hacs/Instanced), skinned on the GPU as three.js skins
// (skinning_vertex, skinnormal_vertex): each vertex the weighted sum of its four bones' matrices applied to it. Every man's 17 bone matrices
// are in one buffer (_Bones: three float4 rows a bone, the affine part, Unity axes), a man's first row at his instance's _BoneBase; the
// colour is his skin's, per instance. Drawn with Graphics.DrawMeshInstanced: the men of one body (a crowd's template) are one call.
// A vertex carries its four bones in uv2 and their weights in uv3. Built-in render pipeline; structured buffers need shader model 4.5.
Shader "Hacs/Skinned"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf HacsLambert vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 4.5
        #include "HacsEnvLit.cginc"

        struct Input
        {
            float3 worldPos;
            float4 vcolor;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutput o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
            UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
        UNITY_INSTANCING_BUFFER_END(Props)

        // (The surface shader's analysis pass, SHADER_TARGET_SURFACE_ANALYSIS, parses no structured buffers: it sees the bind pose.)
        #ifndef SHADER_TARGET_SURFACE_ANALYSIS
        StructuredBuffer<float4> _Bones;
        #endif

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            UNITY_SETUP_INSTANCE_ID(v);
            // (a colour a vertex over the man's: white on a man's skin, an ape's coat and saddle, ApeBody)
            o.vcolor = v.color;
            #ifndef SHADER_TARGET_SURFACE_ANALYSIS
            int base = (int)UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase);
            int4 bone = (int4)(v.texcoord2 + 0.5);
            float4 w = v.texcoord3;
            int4 at = (base + bone) * 3;
            // the blended matrix's three rows (sum of w M)
            float4 r0 = _Bones[at.x] * w.x + _Bones[at.y] * w.y + _Bones[at.z] * w.z + _Bones[at.w] * w.w;
            float4 r1 = _Bones[at.x + 1] * w.x + _Bones[at.y + 1] * w.y + _Bones[at.z + 1] * w.z + _Bones[at.w + 1] * w.w;
            float4 r2 = _Bones[at.x + 2] * w.x + _Bones[at.y + 2] * w.y + _Bones[at.z + 2] * w.z + _Bones[at.w + 2] * w.w;
            float4 p = float4(v.vertex.xyz, 1);
            v.vertex = float4(dot(r0, p), dot(r1, p), dot(r2, p), 1);
            v.normal = float3(dot(r0.xyz, v.normal), dot(r1.xyz, v.normal), dot(r2.xyz, v.normal));
            #endif
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb * IN.vcolor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback Off
}
