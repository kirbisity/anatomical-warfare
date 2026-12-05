// The weapons and shields (slice G6): the JS page's meshes (Hacs.Viewer.WeaponMeshes), lit as steel, wood, leather and paint. A vertex carries its albedo
// in its colour, whose alpha says how much of it the side's colour takes (255: a standard's cloth, a painted shield's field: the instance's _Color
// multiplies it; 0: its own), and in uv0 its smoothness (x) and metalness (y) (the JS material's 1 - roughness and metalness). The instances of one
// kind are one Graphics.DrawMeshInstanced call. Built-in render pipeline.
Shader "Hacs/Props"
{
    Properties
    {
        _Color ("Side colour", Color) = (1, 1, 1, 1)
        // How much of the JS steel's reflection of the painted sky the scene's flat ambient stands in for (the page's envMap is not ported)
        _Sheen ("Metal sheen", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf HacsStandard vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "HacsEnvLit.cginc"

        struct Input
        {
            float4 vcolor;
            float2 pbr;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        half _Sheen;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcolor = v.color;
            o.pbr = v.texcoord.xy;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 side = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
            o.Albedo = IN.vcolor.rgb * lerp(fixed3(1, 1, 1), side, IN.vcolor.a);
            // (a metal takes its colour in its reflection, and the scene has no sky to reflect: it is held part way to a plain, glossy dielectric)
            o.Metallic = IN.pbr.y * _Sheen;
            o.Smoothness = IN.pbr.x * 0.85;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
