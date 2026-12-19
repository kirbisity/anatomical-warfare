// Hacs/Showcase/Armour: the parity armour shader's uniforms, cloth atlas and surface function (slice G4-W1c).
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

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        TEXTURE2D(_OrmTex); SAMPLER(sampler_OrmTex);

        TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
        float _Mode, _Metallic, _Roughness, _OfficialRoughness, _Fabric;
        fixed4 _CordA, _CordB;
        float4 _Plates, _AtlasInfo;

        
        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)

        // (The surface shader's analysis pass parses no structured buffers: it sees the bind pose, as Hacs/Skinned does.)

        // The loose cloth's and the giving armour's sway (slice G4-W1 wire; Kit/SWAY-HOOK.md): src/clothsway.js SWAY_MOVE run after the skinning, by the
        // man's ClothSwing (per bone, its swing and its hem, z mirrored by the upload), its clock, soft swing and wet, and the shared wind (way z mirrored).
        // The mesh's uv4 is (clothSway, clothAir), uv5 clothFallOff and uv6 clothFallWay (z mirrored). Written in Unity's mirrored space, where a turn
        // about an axis goes the other way round: the angle packed in clothFallWay.w is negated, the wind's cross-way is (way.y, 0, -way.x), and
        // atan(z, x) of the rest point is read of its JS z. CLOTH_SWAY's and CLOTH_WIND's figures as the JS writes them in (toFixed(4)); the test
        // ArmourDrawTests holds each to ClothSwing.Spec and ClothWind.


        
        
        // a bone's turn from the bind pose (mat3 of bindMatrixInverse * getBoneMatrix(i) * bindMatrix: the loft's bind matrix is the identity)

        
        // detailtex.js clothDetailMaterial: the cell a vertex's uv names (detailmaps.js clothCellOf: u below zero, the column in negative thousands, the row in
        // thousands) and the place in its tile, read with the unwrapped coordinates' gradients so the wrap at a tile's edge is seamless.
        void clothAtlas(float2 uv, out float3 normal, out float shade, out float roughness)
        {
            float grid = _AtlasInfo.x, cell = _AtlasInfo.y, pad = _AtlasInfo.z, size = _AtlasInfo.w;
            float col = -floor(uv.x / 1000.0) - 1.0;
            float row = floor(uv.y / 1000.0);
            float2 tile = float2(uv.x - 1000.0 * floor(uv.x / 1000.0), uv.y - 1000.0 * row);
            float2 px = (float2(col, row) * cell + pad + frac(tile) * (cell - 2.0 * pad)) / size;
            float2 scale = (cell - 2.0 * pad) / size;
            float4 t = tex2Dgrad(_Atlas, px, ddx(tile) * scale, ddy(tile) * scale);
            float2 xy = t.xy * 2.0 - 1.0;
            normal = normalize(float3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy)))));
            shade = t.z;
            roughness = t.w;
        }

        void surf(HacsInput IN, inout SurfaceOutputStandard o)
        {
            float3 paint = IN.color.rgb * UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
            float3 normal = float3(0, 0, 1);
            float metal = _Metallic, rough = _Roughness, occlusion = 1;
            float3 albedo = paint;
            // steel: the official look's roughness (the material carries the classic look's)
            if (_Mode > 0.5 && _Mode < 1.5 && uHacsLook > 0.5 && _OfficialRoughness >= 0.0) rough = _OfficialRoughness;
            if (_Mode > 1.5 && _Mode < 2.5)
            {
                float2 tileUv = IN.uv_MainTex;
                float2 tileDx = ddx(IN.uv_MainTex), tileDy = ddy(IN.uv_MainTex);
                if (_Fabric > 0.5)
                {
                    // (Round rivet heads on a coat that swells and flares. The loft's tile runs a whole number of tiles round a run of rings by its mean
                    // girth, and the coat's own shaping (the chest's swell, the skirt's flare, the leg panels) is not in that girth: measured on the
                    // Ming coat, a tile round it spans 1.2-1.3 tiles' height on the chest and 2-4 on the skirt, so the heads drew as white dashes. The
                    // stretch is the surface's own (metres per tile round over metres per tile up, from the screen derivatives); each rivet column of the
                    // tile (four across) is squeezed back about its centre by it, so a head is round at its true size, the columns still spread with
                    // the flare, and the cloth between them is clamped at the column's edge.)
                    float3 pdx = ddx(IN.worldPos), pdy = ddy(IN.worldPos);
                    float det = tileDx.x * tileDy.y - tileDx.y * tileDy.x;
                    float stretch = 1.0;
                    if (abs(det) > 1e-14)
                    {
                        float3 dPdu = (pdx * tileDy.y - pdy * tileDx.y) / det, dPdv = (pdy * tileDx.x - pdx * tileDy.x) / det;
                        stretch = clamp(length(dPdu) / max(length(dPdv), 1e-6), 0.5, 6.0);
                    }
                    float column = (floor(tileUv.x * 4.0) + 0.5) / 4.0;
                    tileUv.x = column + clamp((tileUv.x - column) * stretch, -0.124, 0.124);
                    tileDx.x *= stretch; tileDy.x *= stretch;
                }
                float4 a = tex2Dgrad(_MainTex, tileUv, tileDx, tileDy);
                float4 n = tex2Dgrad(_BumpMap, tileUv, tileDx, tileDy);
                float4 orm = tex2Dgrad(_OrmTex, tileUv, tileDx, tileDy);
                normal = normalize(n.xyz * 2.0 - 1.0);
                float3 tile = a.rgb;
                if (_Plates.x > 0.0)
                {
                    // a laced tile's plates each a little lighter or darker than the next, and their lacing likewise (detailtex.js ARMOUR_PLATE_TONES)
                    float2 plate = floor(IN.uv_MainTex * _Plates.xy);
                    float tone = frac(sin(dot(plate, float2(12.9898, 78.233))) * 43758.5453) * 2.0 - 1.0;
                    float laceTone = frac(sin(dot(plate, float2(39.3468, 11.135))) * 24634.6345) * 2.0 - 1.0;
                    albedo = tile * paint * (1.0 + tone * 0.12);
                    float3 cordA = _CordA.rgb * (1.0 + laceTone * 0.16), cordB = _CordB.rgb * (1.0 + laceTone * 0.16);
                    albedo = lerp(albedo, cordA * tile, a.a);
                    albedo = lerp(albedo, cordB * tile, n.a);
                }
                else albedo = tile * paint;
                occlusion = orm.r;
                rough = _Roughness * orm.g;
                metal = _Metallic * orm.b;
                if (_Fabric > 0.5)
                {
                    // cloth over riveted plates (the Ming dingjia, a European brigandine's velvet): the tile's metal is its rivet heads alone, domed steel
                    // or brass in _CordA (the kit's stud colour), polished; the rest is matte wool or cotton, no shine but a soft sheen at grazing angles
                    // (the forward pass's), quilted in vertical channels two rivet columns wide (the tile's rivets four across: a channel each half tile,
                    // its stitched seam midway between two columns), a plain weave over it fading out before it would shimmer.
                    float stud = saturate(orm.b * 1.5);
                    float2 uv = IN.uv_MainTex;
                    float q = frac(uv.x * 2.0);
                    float seam = min(q, 1.0 - q);
                    float weaveFade = saturate(1.5 - max(fwidth(uv.x), fwidth(uv.y)) * 128.0 * 2.0);
                    float2 thread = sin(frac(uv) * 6.2831853 * 128.0);
                    float over = sign(thread.x * thread.y);
                    float2 tilt = float2(-sin(q * 6.2831853) * 0.28, 0.0)
                        + float2(thread.x * over, thread.y * -over) * 0.06 * weaveFade;
                    normal = normalize(float3(lerp(normal.xy * 0.6 + tilt, normal.xy, stud), normal.z));
                    float stitched = lerp(0.8, 1.0, smoothstep(0.004, 0.03, seam));
                    albedo = lerp(tile * paint * stitched * (0.96 + 0.04 * weaveFade * over), tile * _CordA.rgb, stud);
                    rough = lerp(0.93, _Roughness * orm.g, stud);
                    metal = _Metallic * stud;
                }
            }
            else if (_Mode > 2.5)
            {
                float shade, r;
                clothAtlas(IN.uv_MainTex, normal, shade, r);
                albedo = paint * shade;
                rough = _Roughness * r;
            }
            o.Albedo = HacsSteelAlbedo(albedo, metal);
            o.Normal = float3(normal.xy, normal.z * (IN.facing > 0 ? 1.0 : -1.0));
            o.Metallic = metal;
            o.Smoothness = 1.0 - saturate(rough);
            // (the official look: the vertex colour's alpha is the occlusion where another layer lies over this one, ArmourFinish.Overlap, 1 where none
            // was worked out; Unity's occlusion shades only the ambient and the reflection, so under the sun the overlap darkens the surface a little too)
            float overlap = uHacsLook > 0.5 ? IN.color.a : 1.0;
            o.Albedo *= lerp(1.0, overlap, 0.8);
            o.Occlusion = occlusion * overlap;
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
    // (polished plate and the tiles' metal: a clear coat over them where the look has one)
    s.coat = (_Mode > 0.5 && _Mode < 2.5 && o.Metallic > 0.4) ? 0.6 : 0;
    // (cloth over plates, _Fabric: no clear coat on its cloth, but the soft grazing sheen of wool or cotton; its rivet heads keep the metal's)
    s.sheen = (_Mode > 1.5 && _Mode < 2.5 && _Fabric > 0.5) ? 0.55 * (1.0 - saturate(o.Metallic * 2.0)) : 0;
}
