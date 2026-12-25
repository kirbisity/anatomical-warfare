// Hacs/Showcase/Armour: the parity armour shader's sway of loose cloth and giving armour (src/clothsway.js SWAY_MOVE), run after the GPU skinning.
// Written by Tools~/showcase-shaders.mjs out of the parity shader's own text: do not edit.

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
#define SWAY_HAND (1.0 - 2.0 * _HacsOldHands)

float _ClothFloor[64];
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
        };

float3 clothTurned(float3 v, float3 axis, float angle)
        {
            return v * cos(angle) + cross(axis, v) * sin(angle) + axis * dot(axis, v) * (1.0 - cos(angle));
        }

float3x3 boneTurn(int at)
        {
            return float3x3(_Bones[at].xyz, _Bones[at + 1].xyz, _Bones[at + 2].xyz);
        }

void HacsArmourVert(inout appdata_armour v)
        {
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
        }

void HacsArmourSkin(Attributes a, inout float3 p, inout float3 n, inout float4 tan)
{
    appdata_armour v;
    v.vertex = float4(p, 1);
    v.tangent = tan;
    v.normal = n;
    v.texcoord = a.uv;
    v.texcoord1 = a.uv1;
    v.texcoord2 = a.bones;
    v.texcoord3 = a.weights;
    v.texcoord4 = a.uv4;
    v.texcoord5 = a.uv5;
    v.texcoord6 = a.uv6;
    v.color = a.color;
    HacsArmourVert(v);
    p = v.vertex.xyz;
    n = v.normal;
    tan = v.tangent;
}
