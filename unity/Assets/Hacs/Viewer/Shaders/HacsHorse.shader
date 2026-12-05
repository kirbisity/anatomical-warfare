// The horses (slice G7): the user's horse model as one skinned mesh, on the GPU as three.js skins it (skinning_vertex, skinnormal_vertex) like Hacs/Skinned
// (a vertex carries its four bones in uv2 and their weights in uv3; every horse's 15 bone matrices are in one buffer, _Bones, three float4 rows a bone, the
// affine part, Unity axes; a horse's first row at his instance's _BoneBase), lit as Lambert with shadows in and out. The colour is the horse's coat painted
// per vertex (horseview.js baseHorseColours: the coat's own colours, its markings) times the coat image (a grey picture, the model's own light and dark
// of muscle and hair) times its gain (horsebase-data.js coatGain): the JS material's `color` (the gain) x `map` x vertexColors.
// Built-in render pipeline; structured buffers need shader model 4.5.
Shader "Hacs/SkinnedHorse"
{
    Properties
    {
        _MainTex ("Coat image", 2D) = "white" {}
        _Gain ("Coat gain", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf HacsLambert vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 4.5
        #include "HacsEnvLit.cginc"

        sampler2D _MainTex;
        float _Gain;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutput o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
        UNITY_INSTANCING_BUFFER_END(Props)

        // (The surface shader's analysis pass, SHADER_TARGET_SURFACE_ANALYSIS, parses no structured buffers: it sees the bind pose.)
        #ifndef SHADER_TARGET_SURFACE_ANALYSIS
        StructuredBuffer<float4> _Bones;
        #endif

        void vert(inout appdata_full v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            #ifndef SHADER_TARGET_SURFACE_ANALYSIS
            int base = (int)UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase);
            int4 bone = (int4)(v.texcoord2 + 0.5);
            float4 w = v.texcoord3;
            int4 at = (base + bone) * 3;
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
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * IN.color.rgb * _Gain;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback Off
}
