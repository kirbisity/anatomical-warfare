// The viewer's one shader: a lit flat colour (Lambert, shadows in and out), the colour per instance so that a thousand limbs of different
// men are one draw call (Graphics.DrawMeshInstanced with a MaterialPropertyBlock vector array "_Color"). Built-in render pipeline.
Shader "Hacs/Instanced"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow fullforwardshadows
        #pragma multi_compile_instancing

        struct Input
        {
            float3 worldPos;
        };

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
