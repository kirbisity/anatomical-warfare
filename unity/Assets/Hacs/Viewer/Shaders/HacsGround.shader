// The ground of the open places (slice G8): the page's painted ground texture (render.js paintedTexture, tiled by the mesh's uv) under Lambert light,
// shadows in. Built-in render pipeline. The track laid over the field is the overlay: the same with a colour and an alpha, blended.
Shader "Hacs/Ground"
{
    Properties
    {
        _MainTex ("Painted ground", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows

        sampler2D _MainTex;
        fixed4 _Color;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
