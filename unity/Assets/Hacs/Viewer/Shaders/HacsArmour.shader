// The lofted armour's parts (slice G4-W1c): the split meshes of src/render.js skinParts drawn each in its role's material, skinned on the GPU exactly
// as Hacs/Skinned skins the body (the same _Bones buffer, _BoneBase and uv2/uv3 bones and weights), the vertex's paint in its colour (render.js paintBody:
// each role's colour, the garment worn), and, by _Mode:
//   0 the body's toon: the paint, matte (the skin, the worn leather and lacing, cloth with no tile)
//   1 steel: the paint, metal, polished (steelMaterial: metalness 0.9, roughness 0.26)
//   2 an armour tile (detailtex.js armourDetailMaterial): the tile's albedo times the paint, its normal map, roughness, metalness and occlusion from the
//     ORM map; a laced tile's two masks (albedo A, normal A) in the kit's cords (_CordA, _CordB)
//   3 cloth, 4 aluminized cloth: the cloth atlas (detailtex.js clothDetailMaterial): the cell named by the vertex's uv (detailmaps.js clothCellOf), the
//     normal (R, G), the fibre's shade (B) and roughness (A); the drape's folds (clothFoldAt) are not drawn
// Tile, cloth, steel and worn parts are double-sided (the page's doubleSided: _Cull 0); the body's skin part is not (the page's skinMesh keeps three's FrontSide:
// _Cull 2, set by ArmourSkins.Make), so a gap in a vambrace or a cuff shows what is behind the arm, not the skin tube's inside. The tangents are the mesh's (SplitMeshes: from the uvs). Built-in pipeline.
// After the skinning, the loose cloth and the armour that gives sway as the page's (clothsway.js SWAY_MOVE; the vert below, slice G4-W1 wire).
Shader "Hacs/Armour"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0 body, 1 steel, 2 tile, 3 cloth, 4 foil)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (0 off: the page's doubleSided; 2 back: its single-sided skin)", Float) = 0
        _Metallic ("Metalness", Range(0, 1)) = 0
        _Roughness ("Roughness", Range(0, 1)) = 1
        _OfficialRoughness ("Steel's roughness in the official look (probe-lite.js steel; negative: _Roughness)", Float) = -1
        _MainTex ("Tile albedo (A: lace mask)", 2D) = "white" {}
        _BumpMap ("Tile normal (A: second mask)", 2D) = "bump" {}
        _OrmTex ("Tile ORM", 2D) = "white" {}
        _CordA ("Lace colour A", Color) = (1, 1, 1, 1)
        _CordB ("Lace colour B", Color) = (1, 1, 1, 1)
        _Plates ("Laced plates across, rows (0: no tones)", Vector) = (0, 0, 0, 0)
        _Fabric ("Cloth over plates (a brigandine's shell: matte quilted cloth, the tile's metal its rivet heads alone in _CordA)", Float) = 0
        _Atlas ("Cloth atlas", 2D) = "white" {}
        _AtlasInfo ("Cloth atlas: grid, cell px, pad px, size px", Vector) = (8, 256, 16, 2048)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf HacsStandard vertex:vertIn addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 4.5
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


        sampler2D _MainTex, _BumpMap, _OrmTex, _Atlas;
        float _Mode, _Metallic, _Roughness, _OfficialRoughness, _Fabric;
        fixed4 _CordA, _CordB;
        float4 _Plates, _AtlasInfo;
        // (Unity: each cloth-atlas cell's least roughness, by its fabric (SplitMaterials.ClothFloors): wool, linen, cotton and felt matte, so the sun
        // behind a robe does not glaze its weave near white at a grazing angle; silk and its damasks 0, keeping their gloss; leather between)
        float _ClothFloor[64];

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            fixed facing : VFACE;
            float3 worldPos;
            float4 pbr;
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

        // The loose cloth's and the giving armour's sway (slice G4-W1 wire; Kit/SWAY-HOOK.md): src/clothsway.js SWAY_MOVE run after the skinning, by the
        // man's ClothSwing (per bone, its swing and its hem, as the upload lays them in the drawn world, SimSpace), its clock, soft swing and wet, and the shared wind (its way as drawn).
        // The mesh's uv4 is (clothSway, clothAir), uv5 clothFallOff and uv6 clothFallWay. SWAY_HAND is -1 with the old hands (every man his mirror image), where a turn
        // about an axis goes the other way round: the angle packed in clothFallWay.w, the wind's cross-way, and
        // atan(z, x) of the rest point of its z in the simulation's axes. CLOTH_SWAY's and CLOTH_WIND's figures as the JS writes them in (toFixed(4)); the test
        // ArmourDrawTests holds each to ClothSwing.Spec and ClothWind.
        #define SWAY_REACH 0.0800
        #define SWAY_BOW 0.2400
        #define SWAY_FLAP 0.0800
        #define SWAY_FLAP_HALF 0.0400
        #define SWAY_WAVELENGTH 0.4000
        #define SWAY_INWARD_KEPT 0.8800
        #define SWAY_ARMOUR_AIR 0.1500
        #define SWAY_ARMOUR_RIGID_AIR 0.0500
        #define SWAY_RIPPLE_AMP 0.0120
        #define SWAY_RIPPLE_ROUND 1.3500
        #define SWAY_RIPPLE_DOWN 6.0000
        #define SWAY_SOFT_FLOOR 0.3000
        #define SWAY_SOFT_WIND 1.6000
        #define SWAY_FLUTTER_AMP 0.0080
        #define SWAY_FLUTTER_DOWN 11.0000
        #define SWAY_FLUTTER_ROUND 1.2000
        #define SWAY_FLUTTER_REST 0.2500
        #define SWAY_WET_FREE 0.2000
        #define SWAY_FALL_NARROW 22.0000
        #define SWAY_FALL_NARROW_LESS 21.0000
        #define SWAY_FALL_TILT_FROM 0.1500
        #define SWAY_FALL_TILT_TO 0.6200
        #define SWAY_FALL_TURN 0.3500
        #define SWAY_FALL_TURN_REST 0.6500
        #define SWAY_FALL_PLUMB 0.4000
        #define WIND_FLUTTER_HZ 0.3000
        #define WIND_FULL_AT 9.0000
        #define WIND_GUST_LENGTH 9.0000
        #define BONE_CHEST 2
        // (which way round a turn worked out in the simulation's axes goes as drawn: SimSpace.Side)
        #define SWAY_HAND (1.0 - 2.0 * _HacsOldHands)

        float4 _ClothSwing[25];
        float4 _ClothHem[25];
        float _ClothClock, _ClothSoft, _ClothWet;
        float _ClothWindTime, _ClothWindStrength;
        float4 _ClothWindWay;
        float _HacsOldHands;

        struct appdata_armour
        {
            float4 vertex : POSITION;
            float4 tangent : TANGENT;
            float3 normal : NORMAL;
            float4 texcoord : TEXCOORD0;
            float4 texcoord1 : TEXCOORD1;
            float4 texcoord2 : TEXCOORD2;
            float4 texcoord3 : TEXCOORD3;
            float4 texcoord4 : TEXCOORD4;
            float4 texcoord5 : TEXCOORD5;
            float4 texcoord6 : TEXCOORD6;
            fixed4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 clothTurned(float3 v, float3 axis, float angle)
        {
            return v * cos(angle) + cross(axis, v) * sin(angle) + axis * dot(axis, v) * (1.0 - cos(angle));
        }

        #ifndef SHADER_TARGET_SURFACE_ANALYSIS
        // a bone's turn from the bind pose (mat3 of bindMatrixInverse * getBoneMatrix(i) * bindMatrix: the loft's bind matrix is the identity)
        float3x3 boneTurn(int at)
        {
            return float3x3(_Bones[at].xyz, _Bones[at + 1].xyz, _Bones[at + 2].xyz);
        }
        #endif

        void vert(inout appdata_armour v)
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
            float3 rest = v.vertex.xyz, restNormal = v.normal;
            float4 p = float4(rest, 1);
            float3 transformed = float3(dot(r0, p), dot(r1, p), dot(r2, p));
            float3x3 skin = float3x3(r0.xyz, r1.xyz, r2.xyz);
            float3 normal = mul(skin, restNormal);
            v.tangent.xyz = mul(skin, v.tangent.xyz);

            // A hung bag falls to the low side of its limb (CLOTH_SWAY.fall).
            float4 fallOff = v.texcoord5, fallWay = v.texcoord6;
            float fallHang = length(fallWay.xyz);
            float fallLong = length(fallOff.xyz);
            if (fallHang > 0.0005 && fallLong > 0.00001)
            {
                float packed = floor((fallWay.w + 3.5) / 7.0);
                float fallAt = SWAY_HAND * (fallWay.w - 7.0 * packed);
                float points = packed - 64.0 * floor(packed / 64.0);
                // (a bone past 32: a sleeve's or a trouser leg's round sag, LooseCloth, not a bag's narrow fold)
                float fallBone = floor(packed / 64.0);
                bool sags = fallBone > 31.5;
                float3x3 limb = boneTurn((base + (int)(sags ? fallBone - 32.0 : fallBone)) * 3);
                float3 restWay = normalize(fallWay.xyz);
                float3 axis = normalize(mul(limb, restWay));
                float3 cut = -fallOff.xyz + restWay * dot(fallOff.xyz, restWay);
                float3 outward = -mul(skin, fallOff.xyz);
                float3 own = normalize(mul(skin, restWay));
                outward -= own * dot(outward, own);
                if (sags)
                {
                    float3 low = float3(0.0, -1.0, 0.0) - axis * dot(float3(0.0, -1.0, 0.0), axis);
                    float level = length(low);
                    if (level > 0.001 && length(outward) > 0.00001)
                    {
                        float under = 0.5 + 0.5 * dot(normalize(outward), low / level);
                        transformed.y -= fallHang * smoothstep(SWAY_FALL_TILT_FROM, 1.0, level) * under * under;
                    }
                }
                else if (length(outward) > 0.00001 && length(cut) > 0.00001)
                {
                    float3 dir = normalize(outward);
                    float3 back = normalize(mul(limb, clothTurned(normalize(cut), restWay, -fallAt)));
                    float3 down = float3(0.0, -1.0, 0.0) - axis * dot(float3(0.0, -1.0, 0.0), axis);
                    float open = smoothstep(SWAY_FALL_TILT_FROM, SWAY_FALL_TILT_TO, length(down));
                    bool turns = open > SWAY_FALL_TURN;
                    float3 behind = -mul(boneTurn((base + BONE_CHEST) * 3), float3(1.0, 0.0, 0.0));
                    behind -= axis * dot(behind, axis);
                    float3 to = turns ? down : length(behind) > 0.0001 ? behind : back;
                    float turn = atan2(dot(cross(back, to), axis), dot(back, to));
                    float stepRound = 6.2832 / max(3.0, points);
                    float on = floor(turn / stepRound + 0.5) * stepRound;
                    float3 turned = clothTurned(dir, own, turn - on);
                    float fallRound = fallAt - on;
                    float depth = fallHang * (turns ? (open - SWAY_FALL_TURN) / SWAY_FALL_TURN_REST : SWAY_FALL_PLUMB * (1.0 - open / SWAY_FALL_TURN));
                    float lobe = depth * pow(max(0.0, cos(fallRound)), SWAY_FALL_NARROW);
                    float reach = length(outward);
                    transformed += turned * (reach - fallOff.w) - outward + float3(0.0, -lobe, 0.0);
                    float slope = -depth * SWAY_FALL_NARROW * pow(max(0.0, cos(fallRound)), SWAY_FALL_NARROW_LESS) * sin(fallRound);
                    normal = normalize(turned * max(0.01, reach - fallOff.w) + cross(float3(0.0, -1.0, 0.0), own) * slope);
                }
            }

            float clothSway = v.texcoord4.x, clothAir = v.texcoord4.y;
            if (clothSway != 0.0)
            {
                // (Armour, negative: its swing, its hem's lag, the ripple; a share of the wind. Cloth, positive.)
                float armour = clothSway < 0.0 ? 1.0 : 0.0;
                float softCloth = _ClothSoft * (1.0 - armour) * step(0.0, clothAir);
                float loose = lerp(abs(clothSway), max(abs(clothSway), SWAY_SOFT_FLOOR), softCloth);
                float bend = lerp(1.0, clamp(clothAir, 0.0, 1.0), armour);
                float3 move = _ClothSwing[bone.x].xyz * w.x + _ClothSwing[bone.y].xyz * w.y + _ClothSwing[bone.z].xyz * w.z + _ClothSwing[bone.w].xyz * w.w;
                float3 hemMove = _ClothHem[bone.x].xyz * w.x + _ClothHem[bone.y].xyz * w.y + _ClothHem[bone.z].xyz * w.z + _ClothHem[bone.w].xyz * w.w;
                move = lerp(move, lerp(move, hemMove, loose * bend), max(armour, softCloth));
                float3 swingOnly = move;
                float hz = WIND_FLUTTER_HZ * _ClothWindStrength * WIND_FULL_AT + 0.2;
                float phase = 6.2832 * (hz * _ClothWindTime - (dot(rest.xz, _ClothWindWay.xy) - rest.y * 0.6) / SWAY_WAVELENGTH);
                float gust = 0.75 + 0.25 * sin(6.2832 * (0.31 * _ClothWindTime - dot(transformed.xz, _ClothWindWay.xy) / WIND_GUST_LENGTH));
                float airShare = abs(clothAir) > 0.0 ? abs(clothAir) : 1.0;
                float airAll = lerp(airShare, lerp(SWAY_ARMOUR_RIGID_AIR, SWAY_ARMOUR_AIR, bend), armour) * lerp(1.0, SWAY_SOFT_WIND, softCloth);
                move += float3(_ClothWindWay.x, 0.0, _ClothWindWay.y) * ((SWAY_BOW * gust + SWAY_FLAP * sin(phase)) * _ClothWindStrength * airAll);
                move += float3(-_ClothWindWay.y, 0.0, _ClothWindWay.x) * SWAY_HAND * (SWAY_FLAP_HALF * sin(phase * 1.31 + 1.7) * _ClothWindStrength * airAll);
                move *= loose;
                float3 outN = normalize(mul(skin, restNormal));
                float inward = dot(move, outN);
                if (inward < 0.0) move -= outN * inward * SWAY_INWARD_KEPT;
                float stir = min(1.0, length(swingOnly) / SWAY_REACH);
                float aroundRest = atan2(SWAY_HAND * rest.z, rest.x);
                float wave = sin(_ClothClock - rest.y * SWAY_RIPPLE_DOWN + aroundRest * SWAY_RIPPLE_ROUND);
                move += outN * (max(wave, 0.0) * SWAY_RIPPLE_AMP * stir * loose * armour * bend);
                float flutter = sin(phase * 1.7 + rest.y * SWAY_FLUTTER_DOWN + aroundRest * SWAY_FLUTTER_ROUND);
                move += outN * ((0.5 + 0.5 * flutter) * SWAY_FLUTTER_AMP * loose * softCloth * clamp(_ClothWindStrength * airShare + stir + SWAY_FLUTTER_REST, 0.0, 1.5));
                transformed += move * lerp(1.0, SWAY_WET_FREE, _ClothWet);
            }
            v.vertex = float4(transformed, 1);
            v.normal = normal;
            #endif
        }

        // (the surface's own: vert, as the showcase twin runs it, and uv1 handed on (z: how near cloth over plates lies to its edges, ClothOpenings.EdgeNearness))
        void vertIn(inout appdata_armour v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            vert(v);
            o.pbr = v.texcoord1;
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

        // The inside of cloth over plates (a back face of a _Fabric tile: the split skirt's panels swung open, a hem from below, an arm or neck hole): the
        // iron plates the rivets hold (the Ming dingjia's inside: small rectangular plates in rows, each row lapping over the one below like roof tiles,
        // dished, forged iron with some rust, a rivet at each plate's top). On the studs' own uv (the 96 mm tile, its rivets four across and four up), a
        // plate two rivet columns wide and two rows tall (48 mm), each row half a plate along from the last and centred on a rivet column, so each plate's
        // rivet is one of the studs outside; where the coat's shaping stretches the tile round (the skirt's flare: stretch, as the studs'), a plate is cut
        // into as many as the stretch, so each stays near square, each with its own rivet. Drawn, not modelled (owner 12-19): each plate a shallow dish
        // (its normal tilted as a bowl's, steeper at the rim, so light takes one rim and the far side of the hollow), its exposed lower edge ~2 mm thick
        // (a rolled bevel catching the light, a bright worn line along it, the dark cast seam just past it on the plate below), a thinner lap at one side.
        // The plates stop a margin short of every edge of the cloth (`edgeNear`, uv1.z: 1 - metres to the tile's own open edge / 0.25), whole plates
        // dropped where any corner of one would come within EDGE_MARGIN of it, the lining (matte undyed linen) showing round them, as the plates of a
        // real one are riveted inside with a margin of cloth. All of the plates' detail fades to their mean, plain dark iron, once a plate is under about
        // ten pixels, so it never shimmers.
        #define EDGE_REACH 0.25
        #define EDGE_MARGIN 0.022
        #define PLATE_METRES 0.048
        float insideHash(float2 c) { return frac(sin(dot(c, float2(12.9898, 78.233))) * 43758.5453); }
        float insideNoise(float2 x)
        {
            float2 c = floor(x), f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(insideHash(c), insideHash(c + float2(1, 0)), f.x), lerp(insideHash(c + float2(0, 1)), insideHash(c + float2(1, 1)), f.x), f.y);
        }
        void brigandineInside(float2 uv, float stretch, float edgeNear, inout float3 albedo, inout float3 normal, inout float metal, inout float rough, inout float occlusion)
        {
            float2 p = uv * 2.0;
            float row = floor(p.y);
            p.x += row * 0.5 + 0.25;
            float cut = max(1.0, round(stretch));
            float2 cell = float2(floor(p.x), row);
            float2 f = p - cell;
            float detail = saturate(2.0 - max(fwidth(uv.x) * cut, fwidth(uv.y)) * 20.0);
            cell.x = cell.x * 4.0 + floor(f.x * cut);
            f.x = frac(f.x * cut);

            // the margin: the plates' field ends EDGE_MARGIN in from the cloth's edge, along a line as the edge runs (the distance is linear over
            // each face; a whole plate dropped by its corners' distance broke on the faces' changing slope), the field's last plates bevelled where
            // it cuts them and their shadow on the lining just past it; the way to the edge in the tile's own axes (the distance's gradient over uv)
            float edgeMetres = (1.0 - saturate(edgeNear)) * EDGE_REACH;
            float2 ux = ddx(uv), uy = ddy(uv);
            float dx = ddx(edgeMetres), dy = ddy(edgeMetres);
            float jac = ux.x * uy.y - ux.y * uy.x;
            float2 toEdge = abs(jac) > 1e-14 ? -float2(dx * uy.y - dy * ux.y, dy * ux.x - dx * uy.x) / jac : float2(0, -1);
            toEdge = dot(toEdge, toEdge) > 1e-12 ? normalize(toEdge) : float2(0, -1);
            float aa = max(fwidth(edgeMetres), 2e-4);
            bool margined = edgeNear > 0.0;
            float plate = margined ? smoothstep(EDGE_MARGIN - aa, EDGE_MARGIN + aa, edgeMetres) : 1.0;
            float rim = margined ? 1.0 - smoothstep(EDGE_MARGIN + 0.0004, EDGE_MARGIN + 0.0022, edgeMetres) : 0.0;
            float cast = margined ? smoothstep(EDGE_MARGIN - 0.004, EDGE_MARGIN, edgeMetres) * (1.0 - plate) : 0.0;

            float tone = insideHash(cell) * 2.0 - 1.0;
            float rust = saturate((insideNoise(p * 2.3 + cell * 0.37) * 0.7 + insideHash(cell + 17.0) * 0.5 - 0.62) * 2.5);
            float pitting = insideNoise(p * 9.0 + cell * 1.7);

            // the dish: a bowl over the plate, flat in the middle, steeper at the rim (height h = D (s^2 + s^4) / 2 in each axis, s = 2f - 1, so
            // its slope per metre is D (s + 2 s^3) * 2 / the plate's size); seen from inside the hollow faces the eye, the normal tilts out to the rim
            float2 s = f * 2.0 - 1.0;
            float2 size = float2(PLATE_METRES / cut, PLATE_METRES);
            float2 dish = -0.0035 * (s + 2.0 * s * s * s) * 2.0 / size;
            // the exposed lower edge: a rolled bevel ~2 mm (its band in plate units), the plate's surface turning down to the plate below; the dark
            // cast seam just past it, on the top of the plate below (f.y near 1); a thinner lap down the left side, its shadow on the right
            float band = 0.0019 / PLATE_METRES;
            float bevel = 1.0 - smoothstep(0.0, band, f.y);
            float bevelSide = 1.0 - smoothstep(0.0, band * 0.6 * cut, f.x);
            float seamBelow = smoothstep(1.0, 1.0 - band * 1.6, f.y);
            float seamSide = smoothstep(1.0, 1.0 - band * cut, f.x);
            float2 tilt = dish * (1.0 - bevel) + float2(0.0, -1.6) * bevel + float2(-1.0, 0.0) * bevelSide * (1.0 - bevel);
            tilt = lerp(tilt, toEdge * 1.6, rim);
            bevel = max(bevel, rim);
            float2 toRivet = (f - float2(0.5, 0.8)) / float2(0.075 * cut, 0.075);
            float rivet = 1.0 - smoothstep(0.75, 1.0, length(toRivet));
            tilt = lerp(tilt, toRivet * 0.9, rivet);

            float3 iron = float3(0.36, 0.36, 0.37), rusted = float3(0.24, 0.12, 0.06);
            float3 clean = iron * (1.0 + tone * 0.12) * lerp(0.92, 1.04, pitting);
            float3 near = lerp(clean, rusted, rust * 0.75);
            near *= lerp(1.0, 1.3, max(bevel, bevelSide) * (1.0 - rust));
            near *= lerp(1.0, 0.35, max(seamBelow, seamSide * 0.7));
            near = lerp(near, iron * 1.15, rivet);
            float3 plates = lerp(iron * 0.8, near, detail);
            float plateMetal = lerp(lerp(0.82, 0.45, rust), 0.9, rivet);
            float plateRough = lerp(lerp(0.58 + (pitting - 0.5) * 0.16, 0.85, rust), 0.42, rivet);
            float plateOcc = lerp(0.6, 0.6 * lerp(1.0, 0.45, max(seamBelow, seamSide * 0.7)), detail);
            float2 plateTilt = tilt * detail;

            // the lining round them: undyed linen, matte, its weave and quilting the cloth's own normal
            float3 linen = float3(0.30, 0.26, 0.19) * lerp(1.0, 0.45, cast * detail);
            albedo = lerp(linen, plates, plate);
            normal = normalize(lerp(normal, float3(plateTilt, 1.0), plate));
            metal = plate * lerp(0.7, plateMetal, detail);
            rough = lerp(0.92, lerp(0.62, plateRough, detail), plate);
            occlusion = lerp(0.7, plateOcc, plate);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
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
                float stretch = 1.0;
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
                    if (IN.facing < 0) brigandineInside(IN.uv_MainTex, stretch, IN.pbr.z, albedo, normal, metal, rough, occlusion);
                }
            }
            else if (_Mode > 2.5)
            {
                float shade, r;
                clothAtlas(IN.uv_MainTex, normal, shade, r);
                albedo = paint * shade;
                rough = _Roughness * r;
                float atlasCell = -floor(IN.uv_MainTex.x / 1000.0) - 1.0 + _AtlasInfo.x * floor(IN.uv_MainTex.y / 1000.0);
                rough = max(rough, _ClothFloor[(int)clamp(atlasCell, 0.0, 63.0)]);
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
        ENDCG
    }
    Fallback Off
}
