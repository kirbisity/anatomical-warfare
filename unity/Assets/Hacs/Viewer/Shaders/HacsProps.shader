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

        // ---- steel's albedo in the official look (Fable review 1, B #5) ---------------------------------------------------------------------------------
        // The kits' steel paints run near white (0.8-0.9), and a metal's albedo is its reflectance: under the open sky plate and helmets went chalk white and blew
        // out against the light. Polished iron and steel reflect about 0.55-0.6 (sRGB; linear ~0.3): a metal's albedo is held to that at its brightest channel, its
        // hue kept (a gilt or bronze piece keeps its colour, only less of it); a darker paint (Asian blackened iron) is left as it is. Metal from 0.35 (a lacquered
        // lamellar tile is 0.45 x its ORM). The classic look: unchanged.
        #define HACS_STEEL_ALBEDO 0.30
        inline float3 HacsSteelAlbedo(float3 albedo, float metal)
        {
            if (uHacsLook < 0.5 || metal < 0.35) return albedo;
            float top = max(albedo.r, max(albedo.g, albedo.b));
            // (a gilt or brass metal, strongly coloured, keeps its brightness: gold reflects far more than iron; the cap is for the greys of steel)
            float saturation = top > 0.0 ? (top - min(albedo.r, min(albedo.g, albedo.b))) / top : 0.0;
            float cap = lerp(HACS_STEEL_ALBEDO, 0.75, smoothstep(0.55, 0.8, saturation));
            return top > cap ? albedo * (cap / top) : albedo;
        }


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
            o.Albedo = HacsSteelAlbedo(IN.vcolor.rgb * lerp(fixed3(1, 1, 1), side, IN.vcolor.a), IN.pbr.y);
            // (a metal takes its colour in its reflection, and the scene has no sky to reflect: it is held part way to a plain, glossy dielectric)
            o.Metallic = IN.pbr.y * _Sheen;
            o.Smoothness = IN.pbr.x * 0.85;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
