// The Ming rattan shield's face (Fable review 1, B #8; reference-images armour/shields chinese-rattan-shields-tiger-face-front-and-back-01; weaponview.js
// tengpaiShield: rattan coiled round and round from the middle and sewn, made up as a shallow cone, the coils bound across by six spokes of cane stitched
// over them). The bake kept only the canvas' ground colour; here the coils are drawn procedurally from the face's own object-space points (the shield faces
// its local z, its centre on the axis): each coil's round crown and dark seam in the normal and the colour, the spokes and their cross-stitches over them.
// Instanced as Hacs/Props is. Built-in render pipeline.
Shader "Hacs/PropsCoil"
{
    Properties
    {
        _Color ("Side colour (unused)", Color) = (1, 1, 1, 1)
        _Radius ("Face radius (m)", Float) = 0.3
        _Coils ("Coils from the middle to the rim", Float) = 34
        _Spokes ("Cane spokes", Float) = 6
        _Relief ("Coil relief", Range(0, 2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf HacsStandard vertex:vert addshadow fullforwardshadows finalcolor:hacsFinal exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "HacsEnvLit.cginc"

        struct Input
        {
            float3 local;
            float3 worldPos;
            float facing : VFACE;
        };

        float _Radius, _Coils, _Spokes, _Relief;

        void hacsFinal(Input IN, SurfaceOutputStandard o, inout fixed4 color) { HACS_FINAL(color, IN.worldPos); }

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.local = v.vertex.xyz;
            // (the tangent frame: x across, y up the face, as the coil's gradient is worked out in them)
            v.tangent = float4(1, 0, 0, 1);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.local.xy;
            float r = length(p) + 1e-5;
            float2 radial = p / r;
            // the coil: its crown (h 1) and the seam to the next (h 0), a rounded profile
            float at = r / _Radius * _Coils;
            float coil = frac(at);
            float h = sin(3.14159 * coil);
            float dh = 3.14159 * cos(3.14159 * coil) * _Coils / _Radius;
            // the spokes: six bands of cane laid over the coils, stitched across every few coils
            float angle = atan2(p.y, p.x);
            float sector = 6.28318 / _Spokes;
            float off = (frac((angle - 1.5708) / sector + 0.5) - 0.5) * sector * r;
            float spoke = 1 - smoothstep(0.004, 0.0065, abs(off));
            float stitch = spoke * step(0.5, frac(at / 2.0));
            spoke *= step(0.03, r);
            // the normal: the coil's slope along the radius (in the face's tangent plane), the cane's round over the spoke
            float2 slope = -radial * dh * 0.0025 * _Relief * (1 - spoke);
            float2 across = float2(-radial.y, radial.x);
            slope += -across * sign(off) * spoke * 0.6 * smoothstep(0.0, 0.0065, abs(off));
            float3 n = normalize(float3(slope, 1));
            // the colour: the coil light on its crown, dark in its seam (the canvas' #b08a56, #4a3420), the cane darker, a stitch darker still
            float3 seam = float3(0.29, 0.204, 0.125), crown = float3(0.69, 0.54, 0.337), cane = float3(0.353, 0.243, 0.133);
            float3 rattan = lerp(seam, crown, smoothstep(0.05, 0.75, h));
            float3 albedo = lerp(rattan, cane * (1 - 0.35 * stitch), spoke);
            o.Albedo = albedo;
            o.Normal = float3(n.xy, n.z * (IN.facing > 0 ? 1.0 : -1.0));
            o.Metallic = 0;
            o.Smoothness = lerp(0.2, 0.32, h) * (1 - spoke * 0.3);
            o.Occlusion = lerp(0.55, 1.0, smoothstep(0.0, 0.5, h));
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
