// Hacs/Showcase/Kit's vertex (Viewer/Render/KitShelf.cs KitMeshes writes the mesh, BodyRendererKits.cs the bones). _BoneBase is a man's kit's block in _Bones: six
// rows of his own (four colours, then the bits of the parts he has lost his side's badge, and how far a level of his kit has faded into another, HacsFade), then three a bone: the rig's 17 fitted to him and the kit's own.
// uv1: the colour a vertex takes (or -1), its part, how free it hangs (0 at a seam, 1 at a free edge), its finish.
#ifndef HACS_KIT_VERT_INCLUDED
#define HACS_KIT_VERT_INCLUDED

#define KIT_HEADER 6
#define KIT_BADGE_SLOTS 16   // (KitMeshes.BadgeSlots: added to the colour a vertex takes where the badge is worn)
#define KIT_GILT_G 0.39     // (KitZone "gilt", its green: the vertex colour against it is the shade it stands in)
#define KIT_FLUTTER 0.008   // m, a free edge's most

// the wind every cloth takes (BodyRenderer sets it a frame, as HacsArmourSway.g.hlsl reads it)
float _ClothWindTime, _ClothWindStrength;
float4 _ClothWindWay;

void HacsKitSkin(Attributes a, inout float3 p, inout float3 n, inout float4 tan)
{
    int man = (int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3;
    // (a part he has lost: every point of it in one place, so nothing of it is drawn)
    uint part = (uint)(a.uv1.y + 0.5);
    if (part < 24u && (((uint)(_Bones[man + 4].x + 0.5)) >> part) & 1u)
    {
        p = float3(_Bones[man + KIT_HEADER].w, _Bones[man + KIT_HEADER + 1].w, _Bones[man + KIT_HEADER + 2].w);
        return;
    }
    int4 at = man + KIT_HEADER + (int4)(a.bones + 0.5) * 3;
    float4 w = a.weights;
    float4 r0 = _Bones[at.x] * w.x + _Bones[at.y] * w.y + _Bones[at.z] * w.z + _Bones[at.w] * w.w;
    float4 r1 = _Bones[at.x + 1] * w.x + _Bones[at.y + 1] * w.y + _Bones[at.z + 1] * w.z + _Bones[at.w + 1] * w.w;
    float4 r2 = _Bones[at.x + 2] * w.x + _Bones[at.y + 2] * w.y + _Bones[at.z + 2] * w.z + _Bones[at.w + 2] * w.w;
    float3 rest = p;
    float4 q = float4(p, 1);
    p = float3(dot(r0, q), dot(r1, q), dot(r2, q));
    n = float3(dot(r0.xyz, n), dot(r1.xyz, n), dot(r2.xyz, n));
    tan.xyz = float3(dot(r0.xyz, tan.xyz), dot(r1.xyz, tan.xyz), dot(r2.xyz, tan.xyz));
    float sway = a.uv1.z * _ClothWindStrength;
    if (sway > 0.0)
    {
        // a free edge stirs in the wind (the piece's own swing is its bones'): out from the body, and next to nothing into it
        float3 way = float3(_ClothWindWay.x, 0.0, _ClothWindWay.y);
        float phase = 6.2832 * ((2.7 * _ClothWindStrength + 0.2) * _ClothWindTime - (dot(rest.xz, _ClothWindWay.xy) - rest.y * 0.6) / 0.4);
        float gust = 0.75 + 0.25 * sin(6.2832 * (0.31 * _ClothWindTime - dot(p.xz, _ClothWindWay.xy) / 9.0));
        float3 outward = normalize(n);
        float3 move = way * (0.5 * gust + 0.25 * sin(phase)) + outward * (0.25 * sin(phase * 1.7 + rest.y * 11.0));
        float inward = dot(move, outward);
        if (inward < 0.0) move -= outward * inward * 0.88;
        p += move * sway * KIT_FLUTTER;
    }
}

float4 HacsKitColour(Attributes a)
{
    int slot = (int)floor(a.uv1.x + 0.5);
    if (slot >= KIT_BADGE_SLOTS - 1) slot -= KIT_BADGE_SLOTS;
    if (slot < 0) return a.color;
    int man = (int)(UNITY_ACCESS_INSTANCED_PROP(Props, _BoneBase) + 0.5) * 3;
    // (4: a stud's, gilt or white metal by the man, his first row's w)
    if (slot == 4) return float4(lerp(float3(0.52, 0.53, 0.55), a.color.rgb, _Bones[man].w), a.color.a);
    // (5: red lacquer, vermilion to a deep red by the man, his second row's w)
    if (slot == 5) return float4(a.color.rgb * lerp(float3(1.0, 1.0, 1.0), float3(0.24, 0.42, 0.62), _Bones[man + 1].w), a.color.a);
    // (6: a harness's steel, bright, blued, blackened or russet by the man: his fourth colour against bright steel's; 7: its borders and rivets, gilt or filed bright: his sixth row's y, 0xRRGGBB)
    if (slot == 6) return float4(a.color.rgb * _Bones[man + 3].rgb / float3(0.474, 0.503, 0.552), a.color.a);
    if (slot == 7)
    {
        float hex = _Bones[man + 5].y;
        float3 edge = pow(float3(floor(hex / 65536.0), floor(fmod(hex, 65536.0) / 256.0), fmod(hex, 256.0)) / 255.0, 2.2);
        // (the zone's own gilt says only how much in shade it is)
        return float4(edge * 1.12 * (a.color.g / KIT_GILT_G), a.color.a);
    }
    return float4(a.color.rgb * _Bones[man + slot].rgb, a.color.a);
}

#endif
