// The painted sky dome of the open places (slice G8; render.js daySky :1950): a ball round the camera, its texture drawn flat (no light, no fog), behind
// everything, written to no depth, blended by _Color.a (the field's weather lets the mist through it: render.js applyWeather :494, opacity 1 - 0.8 * sky).
// Built-in render pipeline.
Shader "Hacs/Sky"
{
    Properties
    {
        _MainTex ("Painted sky", 2D) = "white" {}
        _Color ("Opacity", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(tex2D(_MainTex, i.uv).rgb, _Color.a);
            }
            ENDCG
        }
    }
}
