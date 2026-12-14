// The helmets, plumes, crests and scabbards (slice G4-W2): the JS page's meshes (Hacs.Viewer.HelmetMeshes) with the helmets' sheets (albedo, normal, orm: helmmaps.js).
// A vertex carries its albedo in its colour (alpha 255: a back face of a double-sided material), in uv0 its sheet coordinates and in uv1 its roughness (x, the JS's
// times 100 over 100) and metalness (y). _Mode, as helmetbake.mjs writes it per piece:
//   0 plain      the vertex albedo, its own roughness and metalness (no sheet: the shared 1x1 default maps change nothing);
//   1 sheet      helmMaterial: albedo = colour x sheet, the sheet's normal (strength _Relief), roughness x orm.g, metalness x orm.b; the normal's alpha < 0.5 is cut away
//                where _Cut is 1 (the sights and breaths of a sallet);
//   2 lacquer    maskMaterial (a war mask in lacquer): the tint over the sheet where the albedo's alpha says lacquer, the red inside on a back face, the normal's alpha cuts;
//   3 steel mask maskSteelMaterial: the helmet's steel with the sheet's relief, a back face darkened to 0.45.
// Not ported: the toon bands of the page's cloth (Unity lights it as a plain material), the steel's reflection of the page's painted sky (a part of it as _Sheen), the
// armour decoration over the steel. Built-in render pipeline.
Shader "Hacs/Helm"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Albedo ("Sheet albedo", 2D) = "white" {}
        _Normal ("Sheet normal (alpha: the cut-out)", 2D) = "white" {}
        _Orm ("Sheet orm", 2D) = "white" {}
        _Mode ("Mode", Float) = 0
        _Cut ("Cut the normal's alpha out", Float) = 0
        _Relief ("Normal strength", Float) = 1
        _MaskTint ("Mask lacquer", Color) = (0, 0, 0, 1)
        _MaskInside ("Mask inside", Color) = (0.541, 0.133, 0.078, 1)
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


        sampler2D _Albedo, _Normal, _Orm;
        float _Mode, _Cut, _Relief;
        fixed4 _MaskTint, _MaskInside;
        half _Sheen;

        struct Input
        {
            float2 uv_Albedo;
            float4 vcolor;
            float2 pbr;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcolor = v.color;
            o.pbr = v.texcoord1.xy;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 side = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
            fixed3 albedo = IN.vcolor.rgb * side;
            half rough = IN.pbr.x;
            half metal = IN.pbr.y;
            bool back = IN.vcolor.a > 0.5;
            float3 normal = float3(0, 0, 1);
            if (_Mode > 0.5)
            {
                fixed4 sheet = tex2D(_Albedo, IN.uv_Albedo);
                fixed4 relief = tex2D(_Normal, IN.uv_Albedo);
                fixed3 orm = tex2D(_Orm, IN.uv_Albedo).rgb;
                if ((_Cut > 0.5 || _Mode > 1.5) && relief.a < 0.5) clip(-1);
                normal = relief.rgb * 2 - 1;
                normal.xy *= _Relief;
                normal = normalize(normal);
                rough = saturate(rough * orm.g);
                metal = metal * orm.b;
                if (_Mode < 1.5) albedo = albedo * sheet.rgb;
                else if (_Mode < 2.5)
                {
                    // (D61: a Color property is made linear by Unity, SetColor and the default alike: converting it here as well drew the lacquer too dark)
                    fixed3 tint = _MaskTint.rgb;
                    albedo = lerp(sheet.rgb, sheet.rgb * tint + max(sheet.rgb - 0.86, 0) * fixed3(1.7, 0.6, 0.35), sheet.a);
                    if (back) albedo = _MaskInside.rgb * (0.8 + 0.25 * sheet.a);
                }
                else
                {
                    albedo = albedo * sheet.rgb;
                    if (back) albedo *= 0.45;
                }
            }
            o.Albedo = HacsSteelAlbedo(albedo, metal);
            o.Normal = normal;
            // (a metal takes its colour in its reflection, and the scene has no sky to reflect: held part way to a plain, glossy dielectric, as Hacs/Props does)
            // The official look (probe-lite.js) has the page's reflection of the lit surroundings (EnvRig.Mirror), the steel's own metalness and roughness (helmMaterial:
            // metalness the base's times the sheet's orm.b, roughness the sheet's orm.g; the steel env HACS_STEEL_ENV is the cginc's), so none of the classic look's holding back.
            if (uHacsLook > 0.5)
            {
                o.Metallic = saturate(metal);
                o.Smoothness = 1.0 - saturate(rough);
            }
            else
            {
                o.Metallic = metal * _Sheen;
                o.Smoothness = saturate(1 - rough) * 0.85;
            }
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
