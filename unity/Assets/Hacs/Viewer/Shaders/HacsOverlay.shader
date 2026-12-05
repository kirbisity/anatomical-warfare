// A translucent flat colour laid on the ground (slice G8: the field's hoof-churned track, render.js buildField :1010, 0.35 opaque): Lambert, blended,
// in front of the ground by an offset (the JS lifts it 4 mm). Built-in render pipeline.
Shader "Hacs/Overlay"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 0.35)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Offset -2, -2
        CGPROGRAM
        #pragma surface surf Lambert alpha:fade fullforwardshadows

        fixed4 _Color;

        struct Input
        {
            float4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            o.Alpha = _Color.a;
        }
        ENDCG
    }
    Fallback "Transparent/VertexLit"
}
