// Hacs/Showcase/Helm: the parity helmet shader's uniforms and surface function (slice G4-W2).
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.
#ifndef HACS_LOOK_GLOBAL
#define HACS_LOOK_GLOBAL
float uHacsLook;
#endif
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

        TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo);

        TEXTURE2D(_Normal); SAMPLER(sampler_Normal);

        TEXTURE2D(_Orm); SAMPLER(sampler_Orm);
        float _Mode, _Cut, _Relief;
        fixed4 _MaskTint, _MaskInside;
        half _Sheen;

        
        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)

        
        void surf(HacsInput IN, inout SurfaceOutputStandard o)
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

void HacsSurface(Varyings i, inout HacsSurf s)
{
    HacsInput IN = (HacsInput)0;
    IN.uv_MainTex = i.uv.xy;
    IN.uv_Albedo = i.uv.xy;
    IN.color = i.color;
    IN.vcolor = i.color;
    IN.pbr = i.uv1.xy;
    IN.worldPos = i.positionWS;
    IN.facing = s.facing;
    SurfaceOutputStandard o = (SurfaceOutputStandard)0;
    o.Occlusion = 1;
    o.Normal = float3(0, 0, 1);
    surf(IN, o);
    s.albedo = o.Albedo;
    s.metallic = o.Metallic;
    s.smoothness = o.Smoothness;
    s.occlusion = o.Occlusion;
    s.emission = o.Emission;
    s.normalTS = o.Normal;
    s.useTS = 1;
    // (the lacquer of a war mask, the polished steel: a clear coat over them where the look has one)
    s.coat = (_Mode > 1.5 && _Mode < 2.5) ? 1 : (o.Metallic > 0.2 ? 0.5 : 0);
}
