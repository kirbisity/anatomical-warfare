// (12-21, next16) The landscape's water: rivers, ponds and paddies (PlaceLandscapeStage). A flat sheet made to read as water from the battle's camera and from high up:
//   - ripples: procedural normals, a few scrolled wave trains and a fine noise, no texture; their strength fades with distance so the far water does not shimmer;
//   - depth: the scene's depth under the sheet gives the water's thickness along the view; the colour runs from the shallow tint to the deep one, the opacity rises with it;
//   - the shore: the sheet fades out where the water is thin, so it meets its bank softly (no hard line where the mesh cuts the land);
//   - the sky: Fresnel reflection of the reflection probe (unity_SpecCube0), or the sky's ambient (SH) where no probe has been drawn, and the sun's glint;
//   - the place's fog over it all (MixFog), as everything else.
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

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
            CBUFFER_END
            float4 _HacsWind;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screen : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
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

                // ripples, calmer far away (their wavelength well under a pixel there: they would only shimmer)
                float t = _HacsWind.y > 0 ? _HacsWind.y : _Time.y;
                float2 way = dot(_HacsWind.xz, _HacsWind.xz) > 1e-4 ? normalize(_HacsWind.xz) : float2(0.8, 0.6);
                float wind = 0.6 + 0.8 * saturate(_HacsWind.w);
                // (a pixel's footprint on the water against the ripples' wavelength: where a pixel spans a good part of a wave the ripples would alias into stripes, so they calm)
                float footprint = length(fwidth(positionWS.xz));
                float calm = saturate(1.0 - footprint / (_RippleScale * 0.2));
                calm *= calm;
                float2 slope = Slope(positionWS.xz, t, way, _Flow.xy) * (_Ripple * wind * (0.1 + 0.9 * calm));
                half3 n = normalize(half3(-slope.x, 1.0, -slope.y));

                // the sky in the water: the reflection probe, or the sky's own ambient where none was drawn; Fresnel (water's f0 0.02)
                half3 r = reflect(-v, n);
                r.y = abs(r.y);
                half3 probe = GlossyEnvironmentReflection(r, positionWS, _Rough, 1.0h);
                half3 sky = max(SampleSH(r), 0) * _SkyGain;
                half pl = dot(probe, half3(0.2126, 0.7152, 0.0722)), sl = dot(sky, half3(0.2126, 0.7152, 0.0722));
                half3 reflection = pl > 0.02 ? lerp(sky, probe, saturate(pl / max(sl, 1e-3))) : sky;
                // (the sky's blue a little greyed: the water also mirrors the land and haze round it, which no probe of the sky holds)
                reflection = lerp(reflection, dot(reflection, half3(0.2126, 0.7152, 0.0722)).xxx, 0.35);
                // (no brighter than the sky's own light: a probe drawn of a bright sky (or the sun in it) made the river a bright blue ribbon even looked at from above)
                half rl = dot(reflection, half3(0.2126, 0.7152, 0.0722)), most = sl * 1.2 + 0.02;
                reflection *= rl > most ? most / rl : 1.0h;
                half nv = saturate(dot(n, v));
                half fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                fresnel *= _Reflect;

                // the water's body: its colour by depth, lit by the sun (in its shadow) and the sky
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light sun = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
                half shade = sun.shadowAttenuation * sun.distanceAttenuation;
                half deep = 1.0 - exp(-down / max(_DeepAt, 0.01));
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, deep);
                // (the sky's light on the body taken grey: the blue of an evening sky's ambient, times a dark body, read as a bright blue ribbon from high up; the
                // water's own colour is the body's, the sky's colour comes in by the reflection alone)
                half3 ambient = SampleSH(half3(0, 1, 0));
                ambient = lerp(ambient, dot(ambient, half3(0.2126, 0.7152, 0.0722)).xxx, 0.8);
                half3 lit = body * (ambient + sun.color * (saturate(sun.direction.y) * 0.6 * shade));

                // the sun's glint off the ripples
                half3 h = normalize(sun.direction + v);
                half spec = pow(saturate(dot(n, h)), 400.0 * (1.0 - _Rough) + 30.0) * (3.0 * _Glint) * shade * calm;
                half3 colour = lerp(lit, reflection, fresnel) + sun.color * spec;

                // the opacity: thin water lets the bed through, then the shore fades the edge out
                half alpha = lerp(_MinAlpha, 1.0, saturate(down / max(_Clear, 0.01)));
                alpha = max(alpha, fresnel);
                alpha *= saturate(down / max(_Shore, 0.001));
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
