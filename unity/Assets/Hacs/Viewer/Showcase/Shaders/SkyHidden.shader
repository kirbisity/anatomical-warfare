// The painted sky ball of the page's open places (Hacs/Sky) draws nothing in the showcase look: the sky there is the procedural one (the scene's skybox, with the
// sun in it). Every vertex goes to one point, so nothing is rasterised. Universal Render Pipeline.
Shader "Hacs/Showcase/SkyHidden"
{
    Properties
    {
        _MainTex ("Painted sky (unused)", 2D) = "white" {}
        _Color ("Opacity (unused)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }
        Pass
        {
            Name "Hidden"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 position : POSITION) : SV_POSITION { return float4(0, 0, 2, 1); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
