// (12-21, next16) The landscape's water: rivers, ponds and paddies (PlaceLandscapeStage). A flat sheet made to read as water from the battle's camera and from high up:
//   - ripples: procedural normals, a few scrolled wave trains and a fine noise, no texture; their strength fades with distance so the far water does not shimmer;
//   - depth: the scene's depth under the sheet gives the water's thickness along the view; the colour runs from the shallow tint to the deep one, the opacity rises with it;
//   - the shore: the sheet fades out where the water is thin, so it meets its bank softly (no hard line where the mesh cuts the land);
//   - the sky: Fresnel reflection of the reflection probe (unity_SpecCube0), or the sky's ambient (SH) where no probe has been drawn, and the sun's glint;
//   - the place's fog over it all (MixFog), as everything else;
//   - (final, the canal town) the mirror: where _Mirror is over 0 and the camera keeps its opaque colour (_HacsMirror, the director's), what stands over the water is
//     in it: the reflected ray marched against the depth texture and read from the frame itself, so houses, bridges, boats, men and lamps lie in the water, broken
//     by the ripples; past the frame's edge it gives way to the probe's sky. Off (0) for every water that does not ask: nothing is sampled;
//   - the scum: where _Scum is over 0, drifts of duckweed along the banks (uv2.x: metres from the nearest bank), matt, the water's mirror gone under them.
//   - (final, the coastal fort) the sea (_SEA, PlaceSea's alone: every other water compiles none of it): one sheet that is calm or a storm by _SeaWind (0..1, the
//     weather's): a long swell under the chop, both steeper with the wind and running with it (_SeaWay); the far water rough in the mean, so it mirrors the sky above
//     the horizon's haze and less of it (a level mirror to the horizon read white); the sky's hue in the body; whitecaps in streaks along the wind; lace where the
//     water is thin over rock, sand or a hull (the depth under it), surging; the sun's road in sparkles toward it.
//   - (the meadow's variants: Agincourt) a puddle: standing water a few centimetres deep over mud. Its shore wanders (_ShoreNoise: the bed taken a little higher and
//     lower by a fine noise, so the sheet's straight cuts through the mud's mesh do not show); a sheet laid over level ground gives its own depth (_BankDepth: uv2.x,
//     m); and under rain (_HacsRain, the weather's fall) rings spread from the drops (_Rings: any water's, 0 for every water that does not ask).
//   - (2027, the storm) standing rain (_Pool: a puddle, a pool, the flags'): laid in layers over its bed, a dark wet rim of mud, the thin muddy water that lets the
//     ground through, and the sky at a low angle only. The sky it mirrors is the one the picture shows: the raw dome and the probe are far brighter low down than
//     what ShowcaseAerial makes of them after this is drawn (the storm's pools were sheets of pale paper under a dark sky), so the same wash is laid on it here
//     (_HacsAirSky, _HacsAirSkyTint: ShowcaseAerial's own numbers) and nothing in it is brighter than that air. Its shore is read per pixel from a smoothed map of
//     its depth (_PoolMap), bent by noise: no mesh's corner shows.
//   _HacsWind (the place's wind, Hacs/Showcase/Forest's): xz its way, y the clock (s), w its strength.
Shader "Hacs/Showcase/Water"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.16, 0.2, 0.16, 1)
        _Deep ("Deep colour", Color) = (0.02, 0.05, 0.06, 1)
        _DeepAt ("Depth of the deep colour (m)", Float) = 1.6
        _Clear ("Depth of full opacity (m)", Float) = 1.2
        _Shore ("Shore softening (m of water)", Float) = 0.12
        _MinAlpha ("Opacity of the thinnest water", Float) = 0.35
        _Ripple ("Ripple strength", Float) = 0.35
        _RippleScale ("Ripple wavelength (m)", Float) = 2.5
        _Flow ("Drift (xy: m/s in world x, z)", Vector) = (0, 0, 0, 0)
        _Rough ("Roughness of the reflection", Float) = 0.08
        _Reflect ("Reflection strength", Float) = 1
        _SkyGain ("The sky's ambient as reflection where there is no probe", Float) = 1.4
        _Glint ("Sun glint", Float) = 1
        _Mirror ("Mirror of the frame (0: none)", Float) = 0
        _MirrorFloor ("The least of the mirror at any angle", Float) = 0
        _MirrorEven ("The mirror ray's even first steps (0: growing from the first)", Float) = 0
        _MirrorJitter ("The mirror ray's first step moved by a pixel's own share", Float) = 0.4
        _MirrorMost ("The mirrored frame no brighter than this times the sky's own light (0: any)", Float) = 0
        _Scum ("Scum along the banks (0: none)", Float) = 0
        _ScumWidth ("Scum's reach from a bank (m)", Float) = 1.6
        _ScumColour ("Scum colour", Color) = (0.2, 0.27, 0.08, 1)
        _ShoreNoise ("Puddle: the shore's wander (m of water; 0: none)", Float) = 0
        _BankDepth ("Puddle: uv2.x is the water's depth (m) (0: not)", Float) = 0
        _Pool ("Standing rain (0: not)", Float) = 0
        _PoolMap ("Pool: its depth by the ground (_PoolDeep m a unit, under 0 dry)", 2D) = "black" {}
        _PoolBox ("Pool map: xy its corner (m), z 1 / its width, w its texels (0: no map)", Vector) = (0, 0, 0, 0)
        _PoolDeep ("Pool: metres of water a unit of the map", Float) = 0.5
        _PoolRim ("Pool: the wet mud's rim (m of depth under the shore)", Float) = 0
        _PoolBias ("Pool: the sheet's depth offset", Float) = 0
        _Rings ("Rain rings (times the weather's rain; 0: none)", Float) = 0
        _SeaWind ("Sea: the wind (0 calm .. 1 storm)", Float) = 0.2
        _SeaWay ("Sea: the wind's way (xy: world x, z)", Vector) = (0.8, 0.6, 0, 0)
        _SeaFoam ("Sea: foam colour", Color) = (0.86, 0.9, 0.9, 1)
        _SeaCaps ("Sea: whitecaps", Float) = 1
        _SeaSurf ("Sea: depth the shore's lace lies over (m)", Float) = 0.5
        _SeaFine ("Sea: how far from its middle the sheet's corners stand close (m)", Float) = 0
        _SeaBed ("Sea: 1 its colour goes by the map's floor, not by what the frame holds under it", Float) = 0
        _SeaGlitter ("Sea: the sun's road", Float) = 1
        _SeaRough ("Sea: the far water's mean slope", Float) = 1
        _SeaSky ("Sea: the sky's hue in the body (0 grey .. 1 the sky's)", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset [_PoolBias], [_PoolBias]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _SEA
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpEnv.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #if !defined(_SEA)
            #include "Assets/Hacs/Viewer/Showcase/Shaders/HacsUrpAir.g.hlsl"
            #endif

            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow;
            half4 _Deep;
            float4 _Flow;
            float _DeepAt;
            float _Clear;
            float _Shore;
            half _MinAlpha;
            half _Ripple;
            float _RippleScale;
            half _Rough;
            half _Reflect;
            half _SkyGain;
            half _Glint;
            half _Mirror;
            half _MirrorFloor;
            half _MirrorEven;
            half _MirrorJitter;
            half _MirrorMost;
            half _Scum;
            float _ScumWidth;
            half4 _ScumColour;
            float4 _SeaWay;
            half4 _SeaFoam;
            half _SeaWind;
            half _SeaCaps;
            float _SeaSurf;
            float _SeaFine;
            float _SeaBed;
            half _SeaGlitter;
            half _SeaRough;
            half _SeaSky;
            half _ShoreNoise;
            half _BankDepth;
            half _Rings;
            half _Pool;
            float4 _PoolBox;
            float _PoolDeep;
            float _PoolRim;
            float _PoolBias;
            CBUFFER_END
            TEXTURE2D(_PoolMap); SAMPLER(sampler_PoolMap);
            float4 _HacsAirSky;      // ShowcaseAerial's own: x the share of sun on the air, y how fast the wash falls off upward, z the air's light, w 1 while its pass is drawn
            float4 _HacsAirSkyTint;  // rgb its tint, w the wash at the horizon
            float _HacsMirror;
            float _HacsRain;
            float4 _HacsWind;

            #if defined(_SEA)
            #include "HacsFoam.hlsl"
            #endif

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 bank : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screen : TEXCOORD2;
                half fog : TEXCOORD3;
                half bank : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                #if defined(_SEA)
                // (the sheet itself rises with the crests: looked along from the shore a wave is first a dark ridge before the lighter sea behind it. Only where
                // the sheet's corners stand close (PlaceSea: 2 m apart within SeaFine of its middle); the still level is the sea's for men, boats and the tide)
                if (_SeaMapAt.w > 0.5)
                {
                    float fine = 1.0 - smoothstep(_SeaFine * 0.75, _SeaFine, max(abs(input.positionOS.x), abs(input.positionOS.z)));
                    if (fine > 0.0) o.positionWS.y += SeaWaveAt(o.positionWS.xz).lift * fine;
                }
                #endif
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.bank = input.bank.x;
                return o;
            }

            // a smooth value noise and its gradient (the fine ripple)
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float3 NoiseD(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                float v = a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y;
                float2 g = du * float2(b - a + (a - b - c + d) * u.y, c - a + (a - b - c + d) * u.x);
                return float3(v, g);
            }

            // the surface's slope (d height / dx, dz) at p (m) and time t: wave trains across the wind, and noise carried by the flow
            float2 Slope(float2 p, float t, float2 way, float2 flow)
            {
                float2 s = 0;
                float k0 = 6.2831853 / max(_RippleScale, 0.05);
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7 + 0.4;
                    float2 dir = normalize(way * 1.5 + float2(cos(a), sin(a)));
                    float k = k0 * (1.0 + i * 0.83), amp = 1.0 / (1.0 + i * 0.9);
                    float phase = dot(dir, p - flow * t) * k - t * sqrt(9.8 * k) * 0.6;
                    s += dir * (amp * cos(phase));
                }
                float2 q = (p - flow * t) / max(_RippleScale * 0.35, 0.02);
                float3 n1 = NoiseD(q + t * 0.31 * way);
                float3 n2 = NoiseD(q * 2.3 - t * 0.27 * way.yx + 17.0);
                s += (n1.yz + n2.yz * 0.5) * 0.35;
                return s * 0.25;
            }

            // rain on the water: the slope of the rings spreading from drops (one a cell of two sizes, each a second or so old), at p (m) and time t
            float2 Rings(float2 p, float t)
            {
                float2 s = 0;
                [unroll] for (int l = 0; l < 2; l++)
                {
                    float cell = 0.45 + 0.3 * l;
                    float2 q = p / cell + l * 13.7;
                    float2 i = floor(q);
                    [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 c = i + float2(x, y);
                        float h = Hash(c + l * 5.3);
                        float2 at = c + 0.5 + (float2(Hash(c + 3.1), Hash(c + 7.7)) - 0.5) * 0.7;
                        float age = frac(t * (0.8 + 0.5 * h) + h * 7.0);
                        float2 d = (q - at) * cell;
                        float dist = length(d);
                        float x1 = (dist - age * 0.4) / 0.025;
                        float ring = exp(-x1 * x1) * (1.0 - age) * (1.0 - age);
                        s += (d / max(dist, 1e-4)) * (-x1 * ring);
                    }
                }
                return s;
            }

            // the pool's map at p (m), smoothed (a cubic B-spline over its texels in four taps: its corners and creases gone), in metres of water
            float PoolAt(float2 p)
            {
                float2 at = (p - _PoolBox.xy) * _PoolBox.z * _PoolBox.w - 0.5;
                float2 i = floor(at), f = at - i, g = 1.0 - f;
                float2 w0 = g * g * g / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, w3 = f * f * f / 6.0, w2 = 1.0 - w0 - w1 - w3;
                float2 s0 = w0 + w1, s1 = w2 + w3;
                float2 a = (i - 0.5 + w1 / s0) / _PoolBox.w, b = (i + 1.5 + w3 / s1) / _PoolBox.w;
                float v = (SAMPLE_TEXTURE2D_LOD(_PoolMap, sampler_PoolMap, a, 0).r * s0.x + SAMPLE_TEXTURE2D_LOD(_PoolMap, sampler_PoolMap, float2(b.x, a.y), 0).r * s1.x) * s0.y
                        + (SAMPLE_TEXTURE2D_LOD(_PoolMap, sampler_PoolMap, float2(a.x, b.y), 0).r * s0.x + SAMPLE_TEXTURE2D_LOD(_PoolMap, sampler_PoolMap, b, 0).r * s1.x) * s1.y;
                return v * _PoolDeep;
            }

            #if !defined(_SEA)
            // the sky along r as the finished picture shows it: the raw one washed toward the air's light as ShowcaseAerial does, and no brighter than that air
            half3 SkyShown(float3 r, half3 raw)
            {
                if (_HacsAirSky.w < 0.5) return raw;
                HacsUrpAirBegin();
                float3 dir = HacsDirJs(r);
                dir.y = max(dir.y, 0.0);
                float share = uEnvShade.w >= 0.0 ? uEnvShade.w : _HacsAirSky.x;
                float3 air = envAirlightIn(dir, share) * _HacsAirSkyTint.rgb * _HacsAirSky.z;
                float most = dot(air, float3(0.2126, 0.7152, 0.0722)), has = dot(raw, half3(0.2126, 0.7152, 0.0722));
                raw *= has > most ? most / has : 1.0;
                return half3(lerp(raw, air, saturate(_HacsAirSkyTint.w * exp(-dir.y * (_HacsAirSky.y > 0.0 ? _HacsAirSky.y : 12.0)))));
            }
            #endif

            // the frame's own colour where the ray from p along r (unit) first meets what the depth texture holds; a: how far it is to be believed (0: no hit, or off the frame); bare: 1 where it met nothing but the sky
            half4 MirrorOf(float3 p, half3 r, float2 pixel, out half bare)
            {
                bare = 1.0h;
                // (steps growing by 1.4 from 0.3 m to about 130 m, each begun at a pixel's own offset so the steps do not band)
                float jitter = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
                float t0 = 0.0, t1 = 0.3 * (1.0 + _MirrorJitter * jitter);
                float2 uv = 0; float found = 0.0;
                [loop] for (int i = 0; i < 18; i++)
                {
                    float3 q = p + r * t1;
                    float4 clip = TransformWorldToHClip(q);
                    if (clip.w < 0.05) break;
                    float2 at = clip.xy / clip.w * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                    at.y = 1.0 - at.y;
                    #endif
                    if (at.x < 0.0 || at.x > 1.0 || at.y < 0.0 || at.y > 1.0) break;
                    float raw = SampleSceneDepth(at);
                    float scene = LinearEyeDepth(raw, _ZBufferParams);
                    if (raw == UNITY_RAW_FAR_CLIP_VALUE) { uv = at; found = 0.6; }   // (the sky so far: kept, should nothing nearer be met)
                    else if (scene < clip.w)
                    {
                        // (crossed: halve between the last step and this one)
                        float lo = t0, hi = t1;
                        [unroll] for (int k = 0; k < 5; k++)
                        {
                            float mid = 0.5 * (lo + hi);
                            float4 c = TransformWorldToHClip(p + r * mid);
                            float2 a2 = c.xy / c.w * 0.5 + 0.5;
                            #if UNITY_UV_STARTS_AT_TOP
                            a2.y = 1.0 - a2.y;
                            #endif
                            float s2 = LinearEyeDepth(SampleSceneDepth(a2), _ZBufferParams);
                            if (s2 < c.w) hi = mid; else lo = mid;
                        }
                        float4 c2 = TransformWorldToHClip(p + r * hi);
                        float2 a3 = c2.xy / c2.w * 0.5 + 0.5;
                        #if UNITY_UV_STARTS_AT_TOP
                        a3.y = 1.0 - a3.y;
                        #endif
                        float s3 = LinearEyeDepth(SampleSceneDepth(a3), _ZBufferParams);
                        // (a thing nearer the eye than the ray, a man on the quay before the far bank's water, is not what the ray met: go on)
                        if (c2.w - s3 < 0.6 + 0.08 * c2.w) { uv = a3; found = 1.0; bare = 0.0h; break; }
                    }
                    // (a pool before the camera drew a grid of dots where a man stood over it: steps that grow from the first pass clean over him, and each
                    // pixel's own first step met him or not. _MirrorEven: so many even steps first, where a man's width is a step or less, growing only after)
                    t0 = t1; t1 = i < _MirrorEven ? t1 + 0.3 : t1 * 1.4;
                }
                if (found <= 0.0) return 0;
                float2 edge = min(uv, 1.0 - uv);
                float fade = saturate(edge.x * 12.0) * saturate(edge.y * 10.0);
                return half4(SampleSceneColor(uv), found * fade);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 positionWS = input.positionWS;
                float3 toEye = _WorldSpaceCameraPos - positionWS;
                float dist = length(toEye);
                float3 v = toEye / max(dist, 1e-4);

                // the water's thickness along the view: the scene behind the sheet less the sheet, in eye depth
                float2 screen = input.screen.xy / input.screen.w;
                float sceneRaw = SampleSceneDepth(screen);
                float sceneEye = LinearEyeDepth(sceneRaw, _ZBufferParams);
                float sheetEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float along = max(0.0, sceneEye - sheetEye);
                // (straight down: the view's depth over the eye's depth along the view, so a grazing look does not read deep where the water is shallow)
                float down = along * saturate(v.y * 1.2 + 0.08);
                // (a puddle: a sheet over level ground carries its own depth; its shore wanders by a fine noise)
                float deepAt = down;
                if (_Pool > 0.0)
                {
                    // (the bed's fine relief: clods and heel marks stand out of the thin water or hold it, at a pace's, a boot's and a clod's size)
                    float far = saturate(1.0 - length(fwidth(positionWS.xz)) * 3.0);
                    float3 n0 = NoiseD(positionWS.xz * 1.3 + 2.9), n1 = NoiseD(positionWS.xz * 4.1 + 7.0), n2 = NoiseD(positionWS.xz * 13.0);
                    if (_PoolBox.w > 0.5)
                    {
                        float2 bend = float2(NoiseD(positionWS.xz * 0.9 + 21.0).x, NoiseD(positionWS.xz * 0.9 + 53.0).x) - 0.5;
                        deepAt = PoolAt(positionWS.xz + bend * 0.7 + (n1.yz + 0.5 * n2.yz) * (0.05 * far));
                    }
                    else deepAt = sceneRaw == UNITY_RAW_FAR_CLIP_VALUE ? _Clear : down;
                    deepAt += ((n0.x - 0.5) * 0.9 + (n1.x - 0.5) * 0.7 + (n2.x - 0.5) * (0.45 * far)) * _ShoreNoise;
                    down = max(0.0, deepAt);
                }
                else if (_BankDepth > 0.0) down = min(down, max(input.bank, 0.0));
                if (_Pool <= 0.0 && _ShoreNoise > 0.0)
                    down = max(0.0, down + (NoiseD(positionWS.xz * 3.1 + 7.0).x * 0.65 + NoiseD(positionWS.xz * 9.7).x * 0.35 - 0.5) * _ShoreNoise);

                // ripples, calmer far away (their wavelength well under a pixel there: they would only shimmer)
                float t = _HacsWind.y > 0 ? _HacsWind.y : _Time.y;
                float2 way = dot(_HacsWind.xz, _HacsWind.xz) > 1e-4 ? normalize(_HacsWind.xz) : float2(0.8, 0.6);
                float wind = 0.6 + 0.8 * saturate(_HacsWind.w);
                // (a pixel's footprint on the water against the ripples' wavelength: where a pixel spans a good part of a wave the ripples would alias into stripes, so they calm)
                float footprint = length(fwidth(positionWS.xz));
                float calm = saturate(1.0 - footprint / (_RippleScale * 0.2));
                calm *= calm;
                float2 slope = Slope(positionWS.xz, t, way, _Flow.xy) * (_Ripple * wind * (0.1 + 0.9 * calm));
                #if defined(_SEA)
                half seaWind = saturate(_SeaWind);
                float2 seaWay = dot(_SeaWay.xy, _SeaWay.xy) > 1e-4 ? normalize(_SeaWay.xy) : way;
                // (the chop with the wind and steeper with it; under it a swell five wavelengths long that no distance calms)
                // (pass 3: the wide view still showed the chop in faint parallel stripes: one train of ripples all one way. A second train across it, each
                // strong in its own patches of a broad noise, so no line runs far)
                float3 swellPatch = NoiseD(positionWS.xz * 0.023 + 9.1);
                float2 seaWayB = normalize(seaWay + float2(-seaWay.y, seaWay.x) * 0.7);
                half chopMix = saturate(swellPatch.x * 1.6 - 0.3);
                // (from above the trains' crossings showed as a weave, the same everywhere: each train's ground bent by a broad noise of its own, the second at another scale)
                float2 bendA = float2(FoamNoise(positionWS.xz * 0.043 + 2.3), FoamNoise(positionWS.xz * 0.043 + 13.7)) * 7.0;
                float2 bendB = float2(FoamNoise(positionWS.xz * 0.071 + 31.1), FoamNoise(positionWS.xz * 0.071 + 5.9)) * 5.0;
                slope = lerp(Slope(positionWS.xz + bendA, t, seaWay, _Flow.xy), Slope(positionWS.xz * 1.37 + 31.0 + bendB, t, seaWayB, _Flow.xy), chopMix) * (_Ripple * (0.75 + 1.3 * seaWind) * (0.12 + 0.88 * calm));
                float swellK = 6.2831853 / max(_RippleScale * 5.0, 0.5);
                float2 swellWay = normalize(seaWay + float2(0.3, -0.2));
                // (pass 2: two pure waves drew the wide view in even stripes. Their crests bent and broken by a broad noise, each train strong in patches, and
                // gone where a wavelength is under a few pixels)
                float3 swellBend = NoiseD(positionWS.xz * 0.011 + 1.7);
                half swellSeen = saturate(1.0 - footprint * swellK * 0.8);
                float swellAt = dot(swellWay, positionWS.xz) * swellK - t * sqrt(9.8 * swellK) + swellBend.x * 9.0;
                slope += swellWay * (cos(swellAt + NoiseD(positionWS.xz * 0.06 + 4.3).x * 2.5) * (0.028 + 0.16 * seaWind) * (0.35 + 1.3 * swellPatch.x) * swellSeen);
                float2 swellWay2 = normalize(seaWay + float2(-0.45, 0.35));
                float swellAt2 = dot(swellWay2, positionWS.xz) * swellK * 1.7 - t * sqrt(9.8 * swellK * 1.7) + 2.1 - swellBend.x * 7.0;
                slope += swellWay2 * (cos(swellAt2) * (0.02 + 0.11 * seaWind) * (1.65 - 1.3 * swellPatch.x) * swellSeen);
                // (the far water's slopes, under a pixel there, in the mean)
                half seaSigma = (0.07 + 0.2 * seaWind) * _SeaRough;
                // the breakers: the crest's own slope (a face that stands toward the eye mirrors little and shows its dark body: the ridge)
                SeaWave sea = SeaWaveAt(positionWS.xz);
                slope += sea.slope;
                half gloom = SeaGloom();
                #endif
                half rain = _Rings * _HacsRain;
                if (rain > 0.001) slope += Rings(positionWS.xz, t) * (rain * 0.5 * calm);
                half3 n = normalize(half3(-slope.x, 1.0, -slope.y));

                // the sky in the water: the reflection probe, or the sky's own ambient where none was drawn; Fresnel (water's f0 0.02)
                half3 r = reflect(-v, n);
                r.y = abs(r.y);
                #if defined(_SEA)
                // (a rough sea's facets look up: the far water mirrors the sky over the horizon's bright haze, not the haze)
                r = normalize(half3(r.x, max(r.y, seaSigma * (0.5 + 1.5 * (1.0 - calm))), r.z));
                #endif
                half3 probe = GlossyEnvironmentReflection(r, positionWS, _Rough, 1.0h);
                half3 sky = max(SampleSH(r), 0) * _SkyGain;
                half pl = dot(probe, half3(0.2126, 0.7152, 0.0722)), sl = dot(sky, half3(0.2126, 0.7152, 0.0722));
                half3 reflection = pl > 0.02 ? lerp(sky, probe, saturate(pl / max(sl, 1e-3))) : sky;
                // (the sky's blue a little greyed: the water also mirrors the land and haze round it, which no probe of the sky holds)
                reflection = lerp(reflection, dot(reflection, half3(0.2126, 0.7152, 0.0722)).xxx, 0.35);
                // (no brighter than the sky's own light: a probe drawn of a bright sky (or the sun in it) made the river a bright blue ribbon even looked at from above)
                half rl = dot(reflection, half3(0.2126, 0.7152, 0.0722)), most = sl * 1.2 + 0.02;
                reflection *= rl > most ? most / rl : 1.0h;
                #if defined(_SEA)
                // (under a storm's deck the water mirrors the deck's own grey, whatever the probe holds)
                reflection = lerp(reflection, SeaDeck(), gloom * 0.85);
                #endif
                half nv = saturate(dot(n, v));
                #if defined(_SEA)
                nv = max(nv, seaSigma);
                #endif
                half fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                fresnel *= _Reflect;
                half mirror = _Mirror * _HacsMirror;
                #if !defined(_SEA)
                if (_Pool > 0.0) reflection = SkyShown(r, reflection);
                #endif
                #if defined(_SEA)
                mirror *= saturate(1.0 - 1.6 * seaWind);
                #endif
                if (mirror > 0.0)
                {
                    // (the mirror's ray off ripples a third as steep: the frame's picture smears where the probe's sky only shimmers)
                    half3 nm = normalize(half3(-slope.x * 0.35, 1.0, -slope.y * 0.35));
                    half3 rm = reflect(-v, nm);
                    rm.y = max(rm.y, 0.02);
                    half bare;
                    half4 seen = MirrorOf(positionWS + half3(0, 0.02, 0), normalize(rm), input.positionCS.xy, bare);
                    #if !defined(_SEA)
                    if (_Pool > 0.0 && bare > 0.5h) seen.rgb = SkyShown(normalize(rm), seen.rgb);
                    #endif
                    // (rain on flags mirrored the frame's bare sky at its full light: a white sheet looked along, pale paper from above. _MirrorMost: held as the probe's is)
                    half ml = dot(seen.rgb, half3(0.2126, 0.7152, 0.0722)), mm = most * _MirrorMost;
                    if (_MirrorMost > 0.0 && ml > mm) seen.rgb *= mm / ml;
                    reflection = lerp(reflection, seen.rgb, seen.a * saturate(mirror));
                    fresnel = saturate(max(fresnel, _MirrorFloor));
                }

                // the water's body: its colour by depth, lit by the sun (in its shadow) and the sky
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light sun = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
                half shade = sun.shadowAttenuation * sun.distanceAttenuation;
                float downTint = down;
                #if defined(_SEA)
                // (a story's ground ends in the water in straight steps eleven metres down: a lit box stood in its bay. Past the shallows the floor's own fall)
                downTint = lerp(down, max(sea.depth, 0.3), _SeaBed * sea.seen * saturate(down - 0.5));
                #endif
                half deep = 1.0 - exp(-downTint / max(_DeepAt, 0.01));
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, deep);
                #if defined(_SEA)
                // (a sea under a wind is steel: its green and blue greyed as the wind rises, the pictures' storm water against their calm harbour's)
                body = lerp(body, dot(body, half3(0.333, 0.333, 0.333)) * half3(0.8, 0.98, 1.05), 0.55 * saturate(_SeaWind));
                // (and under a deck slate with a little green, matt: no blue is left in it, whichever coast)
                body = lerp(body, dot(body, half3(0.333, 0.333, 0.333)) * half3(0.63, 0.72, 0.67), 0.8 * gloom);
                #endif
                // (the sky's light on the body taken grey: the blue of an evening sky's ambient, times a dark body, read as a bright blue ribbon from high up; the
                // water's own colour is the body's, the sky's colour comes in by the reflection alone)
                half3 ambient = SampleSH(half3(0, 1, 0));
                #if defined(_SEA)
                ambient = lerp(dot(ambient, half3(0.2126, 0.7152, 0.0722)).xxx, ambient, saturate(_SeaSky) * (1.0 - gloom));
                #else
                ambient = lerp(ambient, dot(ambient, half3(0.2126, 0.7152, 0.0722)).xxx, 0.8);
                #endif
                half3 lit = body * (ambient + sun.color * (saturate(sun.direction.y) * 0.6 * shade));
                #if defined(_SEA)
                // (the light that comes back up through a wave's face: the shallow colour on the steep water, more in a wind)
                lit += _Shallow.rgb * (ambient + sun.color * (0.5 * shade)) * (saturate(length(slope) * 1.6) * (0.12 + 0.06 * seaWind));
                // (and through the thin top of a crest that has not broken: green)
                lit += half3(0.10, 0.34, 0.25) * (ambient + sun.color * (0.5 * shade)) * (saturate(length(sea.slope) * 2.2) * sea.face * (1.0 - sea.coming) * 0.9);
                #endif
                if (_Scum > 0.0)
                {
                    // (duckweed and litter drifted against the banks: patches, thick at the stone and thinning out)
                    float near = saturate(1.0 - input.bank / max(_ScumWidth, 0.01));
                    float patch = NoiseD(positionWS.xz * 0.9 + 3.1).x * 0.65 + NoiseD(positionWS.xz * 3.7).x * 0.35;
                    half scum = smoothstep(0.46, 0.6, patch * (0.3 + 0.7 * near)) * saturate(near * 3.0) * saturate(_Scum);
                    half3 weed = _ScumColour.rgb * (0.75 + 0.5 * NoiseD(positionWS.xz * 23.0).x);
                    lit = lerp(lit, weed * (ambient + sun.color * (saturate(sun.direction.y) * shade)), scum);
                    fresnel *= 1.0 - 0.9 * scum;
                }

                // the sun's glint off the ripples
                half3 h = normalize(sun.direction + v);
                half spec = pow(saturate(dot(n, h)), 400.0 * (1.0 - _Rough) + 30.0) * (3.0 * _Glint) * shade * calm;
                #if defined(_SEA)
                // the sun's road: sparkles off small facets near the eye, a broad soft lobe far off
                float3 facet = NoiseD(positionWS.xz * 5.3 + t * float2(0.9, 0.6));
                half3 ng = normalize(n + half3(facet.y - 0.0, 0.0, facet.z) * (0.3 + 0.2 * seaWind));
                // (pass 2: the sparkles held to 12 cm a pixel, a few metres off; to half a metre, the harbour across)
                half near = saturate(1.0 - footprint / 0.2);
                half sparkle = pow(saturate(dot(ng, h)), 140.0) * 6.0;
                half road = pow(saturate(dot(normalize(half3(n.x * 0.3, 1.0, n.z * 0.3)), h)), 12.0 + 40.0 * (1.0 - seaWind)) * 0.5;
                spec += lerp(road, sparkle, near) * _SeaGlitter * shade * saturate(sun.direction.y * 6.0 + 0.3);

                // the foam (HacsFoam.hlsl): a net, never a sheet of white. Behind the breakers by its age (the roll, the lace that opens, the lanes); whitecaps
                // far along the wind on open water; a thin lace where the water is thin (a shore, a rock, a hull: a line there, no skirt)
                float2 along2 = float2(dot(positionWS.xz, seaWay), dot(positionWS.xz, float2(-seaWay.y, seaWay.x)));
                along2.x -= t * (1.0 + 2.0 * seaWind);
                float broad = FoamNoise(along2 * float2(0.045, 0.19)) * 0.9 + FoamNoise(along2 * float2(0.12, 0.31) + float2(7.3, 2.0)) * 0.5;
                float capAt = lerp(0.75, 0.25, seaWind);
                half capsFull = smoothstep(capAt, capAt + 0.45, broad) * saturate(seaWind * 3.0 - 0.3) * 0.45 * _SeaCaps;
                float3 aged = SeaFoamAge(sea);
                half edge = 0.0;
                if (sceneRaw != UNITY_RAW_FAR_CLIP_VALUE)
                {
                    float over = max(_SeaSurf * (0.5 + 1.6 * seaWind), 0.01);
                    float thin = 1.0 - saturate(down / over);
                    edge = thin * sqrt(thin) * (0.3 + 0.15 * seaWind);
                    // (the breakers' foam thins toward the sand)
                    aged.x *= lerp(0.6, 1.0, saturate(down / 0.4));
                }
                half fullness = max(max(aged.x, capsFull), edge);
                half foam = 0.0;
                // (far off the net is under a pixel: its mean)
                half netSeen = saturate(1.0 - footprint / 1.5);
                if (fullness > 0.01)
                {
                    float2 lies = positionWS.xz - seaWay * (t * 0.3);
                    float net = FoamLace(lies, seaWay, 1.0 + 0.5 * seaWind, t * 0.25, fullness, 2.2);
                    // (near the eye and near the shore a finer net, a hand's width)
                    half fineSeen = saturate(1.0 - footprint / 0.12) * saturate(1.5 - sea.depth);
                    if (fineSeen > 0.01) net = lerp(net, max(net * 0.6, FoamLace(lies, seaWay, 1.0 + 0.5 * seaWind, t * 0.25, fullness, 0.45)), fineSeen);
                    foam = lerp(fullness * 0.6, net, netSeen);
                    // (the roll itself: closed white)
                    foam = saturate(max(foam, saturate(aged.y * 1.6 - 0.45))) * 0.94;
                }
                // (air in the water beside and behind the breaking: milky green in the net's holes)
                half3 daylight = ambient + sun.color * (saturate(sun.direction.y * 0.8 + 0.2) * shade);
                lit = lerp(lit, half3(0.40, 0.52, 0.47) * daylight, 0.6 * aged.z);
                half3 foamLit = FoamLight(_SeaFoam.rgb, SampleSH(half3(0, 1, 0)) + sun.color * (saturate(sun.direction.y * 0.8 + 0.2) * shade));
                lit = lerp(lit, foamLit, foam);
                fresnel *= (1.0 - foam) * (1.0 - 0.5 * aged.z);
                spec *= (1.0 - foam) * (1.0 - 0.6 * gloom);
                #endif
                half3 colour = lerp(lit, reflection, fresnel) + sun.color * spec;
                #if !defined(_SEA)
                if (_Pool > 0.0)
                {
                    // (standing rain in its layers over the bed the frame holds: the mud dark with wet round and under it, then the water's own thin colour, then the sky)
                    float soft = max(_Shore, fwidth(deepAt));
                    half cover = half(smoothstep(0.0, soft, deepAt));
                    half damp = _PoolRim > 0.0 ? half(0.75 * smoothstep(-_PoolRim, 0.0, deepAt)) : 0.45h * cover;
                    half murk = cover * (_MinAlpha + (1.0 - _MinAlpha) * (1.0 - exp(-down / max(_Clear, 0.001))));
                    half sheen = saturate(fresnel) * cover;
                    half3 c = _Shallow.rgb * (0.3 * (ambient + sun.color * (saturate(sun.direction.y) * 0.6 * shade))) * damp;
                    half a = damp;
                    c = lerp(c, lit, murk); a = lerp(a, 1.0h, murk);
                    c = lerp(c, reflection, sheen); a = lerp(a, 1.0h, sheen);
                    c += sun.color * (spec * cover);
                    clip(a - 0.004);
                    return half4(MixFog(c / a, input.fog), a);
                }
                #endif

                // the opacity: thin water lets the bed through, then the shore fades the edge out
                half alpha = lerp(_MinAlpha, 1.0, saturate(down / max(_Clear, 0.01)));
                alpha = max(alpha, fresnel);
                #if defined(_SEA)
                alpha = max(alpha, foam);
                // (a sea under a storm, and water full of air, hide their bed)
                alpha = max(alpha, max(0.9 * gloom, 0.8 * aged.z) * saturate(down / 0.3));
                // (the lace lies up to the water's very edge: the shore's fade over a quarter of its depth)
                alpha *= saturate(down / max(_Shore * 0.25, 0.001));
                #else
                alpha *= saturate(down / max(_Shore, 0.001));
                #endif
                // (no depth behind it, the sky: as opaque water)
                if (sceneRaw == UNITY_RAW_FAR_CLIP_VALUE) alpha = 1;
                colour = MixFog(colour, input.fog);
                return half4(colour, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
