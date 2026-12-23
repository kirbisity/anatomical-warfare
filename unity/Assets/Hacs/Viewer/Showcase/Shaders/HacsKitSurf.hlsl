// Hacs/Showcase/Kit's surface: a zone's colour, metal and roughness come with the vertex (KitZones.cs), and its finish (uv1.w) says how it is made. No textures: weave,
// hide and hair are laid by the metres of uv0, and fade out before a pixel is as wide as they are.
float HacsNoise(float3 x);   // (HacsUrpForward.hlsl)

void HacsSurface(Varyings i, inout HacsSurf s)
{
    int finish = (int)(i.uv1.w + 0.5);
    float2 uv = i.uv.xy;
    float pixel = max(max(fwidth(uv.x), fwidth(uv.y)), 1e-6);
    s.albedo = half3(i.color.rgb);
    s.metallic = half(i.uv.z);
    s.smoothness = half(1.0 - i.uv.w);
    float3 normal = float3(0, 0, 1);
    if (finish == 1)
    {
        // wool: a plain weave of 1.5 mm threads, a slow unevenness of the dye, a soft grazing sheen
        float fade = saturate(2.0 - pixel / 0.0004);
        float2 thread = sin(uv * (6.2831853 / 0.0015));
        float over = sign(thread.x * thread.y);
        normal.xy = float2(thread.x * over, -thread.y * over) * 0.12 * fade;
        s.albedo *= half(0.92 + 0.16 * HacsNoise(float3(uv * 45.0, 3.0)));
        s.sheen = 0.5;
    }
    else if (finish == 2)
    {
        // hide: a fine grain, rubbed smoother in patches
        float fade = saturate(2.0 - pixel / 0.0008);
        float grain = HacsNoise(float3(uv * 700.0, 1.0)) - 0.5;
        normal.xy = float2(grain, HacsNoise(float3(uv * 700.0, 9.0)) - 0.5) * 0.35 * fade;
        float worn = HacsNoise(float3(uv * 18.0, 5.0));
        s.albedo *= half(0.8 + 0.4 * worn);
        s.smoothness += half((worn - 0.5) * 0.2);
    }
    else if (finish == 3)
    {
        // dyed hair: strands down the tuft
        float strand = HacsNoise(float3(uv.x * 900.0, uv.y * 12.0, 2.0));
        s.albedo *= half(0.55 + 0.75 * strand);
        s.sheen = 0.8;
    }
    else if (finish == 5)
    {
        // mail: rows of rings 8 mm wide, each over the next, dark between them
        float fade = saturate(2.0 - pixel / 0.0025);
        float2 cell = uv / float2(0.008, 0.006);
        cell.x += 0.5 * fmod(floor(cell.y), 2.0);
        float2 at = frac(cell) - 0.5;
        float ring = abs(length(at) - 0.36);
        float wire = saturate(1.0 - ring / 0.16);
        s.albedo *= half(lerp(0.62, 0.18 + 0.95 * wire, fade));
        s.metallic *= half(lerp(1.0, 0.4 + 0.6 * wire, fade));
        normal.xy = normalize(at + 1e-4) * sign(length(at) - 0.36) * saturate(ring / 0.16) * 0.7 * wire * fade;
    }
    // (metal: its polish is HacsFinish's; a clear coat over it and over lacquer, as the lofted armour's and the helmets')
    s.coat = finish == 4 ? 1 : finish == 0 ? 0.6 : 0;
    normal.z *= s.facing;
    s.normalTS = half3(normalize(normal));
    s.useTS = 1;
}
