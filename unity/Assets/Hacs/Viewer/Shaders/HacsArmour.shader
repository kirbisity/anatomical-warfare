// The lofted armour's parts (slice G4-W1c): the split meshes of src/render.js skinParts drawn each in its role's material, skinned on the GPU exactly
// as Hacs/Skinned skins the body (the same _Bones buffer, _BoneBase and uv2/uv3 bones and weights), the vertex's paint in its colour (render.js paintBody:
// each role's colour, the garment worn), and, by _Mode:
//   0 the body's toon: the paint, matte (the skin, the worn leather and lacing, cloth with no tile)
//   1 steel: the paint, metal, polished (steelMaterial: metalness 0.9, roughness 0.26)
//   2 an armour tile (detailtex.js armourDetailMaterial): the tile's albedo times the paint, its normal map, roughness, metalness and occlusion from the
//     ORM map; a laced tile's two masks (albedo A, normal A) in the kit's cords (_CordA, _CordB)
//   3 cloth, 4 aluminized cloth: the cloth atlas (detailtex.js clothDetailMaterial): the cell named by the vertex's uv (detailmaps.js clothCellOf), the
//     normal (R, G), the fibre's shade (B) and roughness (A); the drape's folds (clothFoldAt) are not drawn
// Tile, cloth, steel and worn parts are double-sided (the page's doubleSided). The tangents are the mesh's (SplitMeshes: from the uvs). Built-in pipeline.
Shader "Hacs/Armour"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0 body, 1 steel, 2 tile, 3 cloth, 4 foil)", Float) = 0
        _Metallic ("Metalness", Range(0, 1)) = 0
        _Roughness ("Roughness", Range(0, 1)) = 1
        _MainTex ("Tile albedo (A: lace mask)", 2D) = "white" {}
        _BumpMap ("Tile normal (A: second mask)", 2D) = "bump" {}
        _OrmTex ("Tile ORM", 2D) = "white" {}
        _CordA ("Lace colour A", Color) = (1, 1, 1, 1)
        _CordB ("Lace colour B", Color) = (1, 1, 1, 1)
        _Plates ("Laced plates across, rows (0: no tones)", Vector) = (0, 0, 0, 0)
        _Atlas ("Cloth atlas", 2D) = "white" {}
        _AtlasInfo ("Cloth atlas: grid, cell px, pad px, size px", Vector) = (8, 256, 16, 2048)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf HacsStandard vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 4.5
        #include "HacsEnvLit.cginc"

        sampler2D _MainTex, _BumpMap, _OrmTex, _Atlas;
        float _Mode, _Metallic, _Roughness;
        fixed4 _CordA, _CordB;
        float4 _Plates, _AtlasInfo;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            fixed facing : VFACE;
            float3 worldPos;
        };

        // the official look's haze (HacsEnvLit.cginc; the classic look: unchanged)
        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
            UNITY_DEFINE_INSTANCED_PROP(float, _BoneBase)
        UNITY_INSTANCING_BUFFER_END(Props)

        // (The surface shader's analysis pass parses no structured buffers: it sees the bind pose, as Hacs/Skinned does.)
        #ifndef SHADER_TARGET_SURFACE_ANALYSIS
        StructuredBuffer<float4> _Bones;
        #endif

        void vert(inout appdata_full v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            #ifndef SHADER_TARGET_SURFACE_ANALYSIS
            int base = (int)UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase);
            int4 bone = (int4)(v.texcoord2 + 0.5);
            float4 w = v.texcoord3;
            int4 at = (base + bone) * 3;
            float4 r0 = _Bones[at.x] * w.x + _Bones[at.y] * w.y + _Bones[at.z] * w.z + _Bones[at.w] * w.w;
            float4 r1 = _Bones[at.x + 1] * w.x + _Bones[at.y + 1] * w.y + _Bones[at.z + 1] * w.z + _Bones[at.w + 1] * w.w;
            float4 r2 = _Bones[at.x + 2] * w.x + _Bones[at.y + 2] * w.y + _Bones[at.z + 2] * w.z + _Bones[at.w + 2] * w.w;
            float4 p = float4(v.vertex.xyz, 1);
            v.vertex = float4(dot(r0, p), dot(r1, p), dot(r2, p), 1);
            v.normal = float3(dot(r0.xyz, v.normal), dot(r1.xyz, v.normal), dot(r2.xyz, v.normal));
            v.tangent.xyz = float3(dot(r0.xyz, v.tangent.xyz), dot(r1.xyz, v.tangent.xyz), dot(r2.xyz, v.tangent.xyz));
            #endif
        }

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

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 paint = IN.color.rgb * UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
            float3 normal = float3(0, 0, 1);
            float metal = _Metallic, rough = _Roughness, occlusion = 1;
            float3 albedo = paint;
            if (_Mode > 1.5 && _Mode < 2.5)
            {
                float4 a = tex2D(_MainTex, IN.uv_MainTex);
                float4 n = tex2D(_BumpMap, IN.uv_MainTex);
                float4 orm = tex2D(_OrmTex, IN.uv_MainTex);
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
            }
            else if (_Mode > 2.5)
            {
                float shade, r;
                clothAtlas(IN.uv_MainTex, normal, shade, r);
                albedo = paint * shade;
                rough = _Roughness * r;
            }
            o.Albedo = albedo;
            o.Normal = float3(normal.xy, normal.z * (IN.facing > 0 ? 1.0 : -1.0));
            o.Metallic = metal;
            o.Smoothness = 1.0 - saturate(rough);
            o.Occlusion = occlusion;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback Off
}
