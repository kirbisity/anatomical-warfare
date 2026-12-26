// Soot on whoever is in a burnt place (Showcase/Fx/FireSoot.cs): _HacsSoot x on cloth, armour and helmets, y on bare skin and hands, z on the faces that have none of their own
// (HacsFaceHard.hlsl reads it); all zero: nothing. Laid by the point as the mesh was made, so it stays on a man as he moves. A modelled kit is left out: the poor bring their own soot
// (finish 15), and black lacquer keeps its shine.
#ifndef HACS_SOOT_INCLUDED
#define HACS_SOOT_INCLUDED
float4 _HacsSoot;

// (a noise of its own: the finish's is not in every shader that wears this)
float HacsSootHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float HacsSootNoise(float3 x)
{
    float3 c = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(HacsSootHash(c), HacsSootHash(c + float3(1, 0, 0)), f.x), lerp(HacsSootHash(c + float3(0, 1, 0)), HacsSootHash(c + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(HacsSootHash(c + float3(0, 0, 1)), HacsSootHash(c + float3(1, 0, 1)), f.x), lerp(HacsSootHash(c + float3(0, 1, 1)), HacsSootHash(c + float3(1, 1, 1)), f.x), f.y), f.z);
}

void HacsSoot(Varyings i, inout HacsSurf s)
{
#if !defined(HACS_KIT) && (defined(HACS_FINISH) || defined(HACS_HANDS) || defined(HACS_SKIN_DETAIL))
    #ifdef HACS_HANDS
    float share = _HacsSoot.y;   // (a hand's or a bare foot's skin: HandsFeetRenderer's first submesh)
    #else
    float share = s.skin > 0 ? _HacsSoot.y : _HacsSoot.x;
    #endif
    UNITY_BRANCH if (share > 0.0)
    {
    #if defined(HACS_FINISH) || defined(HACS_HANDS)
        float3 at = i.restOS;
    #else
        float3 at = i.uv.xyz;
    #endif
        // a film over all of it; smudges a hand wide and a finger wide; and drawn-out smears, where something was wiped
        float broad = HacsSootNoise(at * 17.0 + 3.0), spot = HacsSootNoise(at * 52.0 + 11.0), smear = HacsSootNoise(at * float3(150.0, 26.0, 150.0) + 5.0);
        float low = 0.0;
    #if defined(HACS_SKINNED)
        // (heavier from the knees down: what one walks through)
        low = 0.16 * (1.0 - smoothstep(0.15, 0.95, at.y));
    #endif
        float soot = share * smoothstep(0.40, 0.76, 0.50 * broad + 0.28 * spot + 0.22 * smear + low);
        s.albedo = half3(lerp(s.albedo * (1.0 - 0.20 * share), s.albedo * 0.18 + float3(0.0050, 0.0046, 0.0042), soot * 0.80));
        s.smoothness = half(lerp(s.smoothness, 0.18, saturate(soot * 0.85 + 0.25 * share)));
        s.metallic *= half(1.0 - 0.75 * soot);
        s.coat *= half(1.0 - saturate(0.9 * soot + 0.45 * share));
        s.gilt *= half(1.0 - 0.8 * soot);
        s.sheen *= half(1.0 - 0.7 * soot);
        s.oily *= half(1.0 - soot);
    }
#endif
}
#endif
