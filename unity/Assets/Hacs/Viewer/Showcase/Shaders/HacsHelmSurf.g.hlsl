// Hacs/Showcase/Helm: the parity helmet shader's uniforms and surface function (slice G4-W2).
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.
#ifndef HACS_LOOK_GLOBAL
#define HACS_LOOK_GLOBAL
float uHacsLook;
#endif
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
                    fixed3 tint = GammaToLinearSpace(_MaskTint.rgb);
                    albedo = lerp(sheet.rgb, sheet.rgb * tint + max(sheet.rgb - 0.86, 0) * fixed3(1.7, 0.6, 0.35), sheet.a);
                    if (back) albedo = GammaToLinearSpace(_MaskInside.rgb) * (0.8 + 0.25 * sheet.a);
                }
                else
                {
                    albedo = albedo * sheet.rgb;
                    if (back) albedo *= 0.45;
                }
            }
            o.Albedo = albedo;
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
