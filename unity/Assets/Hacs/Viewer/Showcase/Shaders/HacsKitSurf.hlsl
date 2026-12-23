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
        // hair: locks of 7 mm, strands and hairs down them, each until a pixel is half as wide; dark between them, each lit along its own round. A plume's barbs have no
        // metres across them (every point of one the same uv): theirs run out sideways from the quill
        float wide = max(length(ddx(i.positionWS)), length(ddy(i.positionWS)));
        float3 at = pixel < 3e-6 ? float3(i.restOS.xy, i.restOS.z * 0.03) : float3(uv.x, uv.y * 0.012, 0.0);
        float strands = saturate(2.0 - wide * 960.0), hairs = saturate(2.0 - wide * 2600.0);
        float lock = HacsNoise(at * 150.0 + 2.0) - 0.5, strand = (HacsNoise(at * 480.0 + 5.0) - 0.5) * strands, hair = (HacsNoise(at * 1300.0 + 9.0) - 0.5) * hairs;
        float over = lock * 1.1 + strand + hair * 0.7;
        s.albedo *= half(clamp(0.86 + 0.62 * over, 0.42, 1.15));
        s.smoothness = half(saturate(0.36 + 0.3 * over));
        s.sheen = 0.5;
        normal.x = lock * 0.6 + strand * 0.75 + hair * 0.35;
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
        // (dulled in patches, bright where it rubs)
        float dull = smoothstep(0.35, 0.65, HacsNoise(i.restOS * 16.0 + 4.0));
        s.metallic *= half(lerp(1.0, 0.72, dull));
        s.albedo *= half(lerp(1.12, 0.78, dull));
    }
    else if (finish == 4)
    {
        // lacquer: rubbed thin and paler where a plate turns fast (its edges and rims), and scuffed in patches that break up its mirror
        float turn = length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-5);
        float worn = HacsNoise(i.restOS * 21.0 + 13.0);
        float rubbed = smoothstep(45.0, 160.0, turn) * (0.35 + 0.65 * worn);
        float scuff = smoothstep(0.5, 0.8, worn) * saturate(2.0 - pixel / 0.0012);
        s.albedo = half3(s.albedo * (1.0 + 0.7 * rubbed) + float3(0.030, 0.026, 0.022) * rubbed + 0.006 * scuff);
        normal.xy = (float2(HacsNoise(i.restOS * float3(420.0, 60.0, 420.0)), HacsNoise(i.restOS * float3(60.0, 420.0, 60.0) + 7.0)) - 0.5) * 0.10 * scuff;
    }
    // (metal: its polish is HacsFinish's; a clear coat over it and over lacquer, as the lofted armour's and the helmets')
    s.coat = finish == 4 ? 1 : finish == 0 ? 0.6 : 0;
    normal.z *= s.facing;
    s.normalTS = half3(normalize(normal));
    s.useTS = 1;
}
