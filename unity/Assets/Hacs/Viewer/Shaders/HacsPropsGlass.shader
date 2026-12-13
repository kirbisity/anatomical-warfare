// The clear parts of the props (Fable review 1, B #4): a riot shield's polycarbonate board (Hacs.Viewer.RiotShield), drawn see-through: the vertex's colour
// as a faint tint, _Alpha of it covering what is behind, glossy (_Smoothness) so the sky's sheen lies on it. Both faces, no depth written, after the opaque
// scene. Instanced as Hacs/Props is (one call a kind). Built-in render pipeline.
Shader "Hacs/PropsGlass"
{
    Properties
    {
        _Color ("Side colour (unused: the board is clear)", Color) = (1, 1, 1, 1)
        _Alpha ("Cover", Range(0, 1)) = 0.25
        _Smoothness ("Smoothness", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        CGPROGRAM
        #pragma surface surf HacsStandard vertex:vert alpha:fade finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "HacsEnvLit.cginc"

        struct Input
        {
            float4 vcolor;
            float3 worldPos;
        };

        half _Alpha, _Smoothness;

        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcolor = v.color;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = IN.vcolor.rgb;
            o.Metallic = 0;
            o.Smoothness = _Smoothness;
            o.Alpha = _Alpha;
        }
        ENDCG
    }
    Fallback Off
}
