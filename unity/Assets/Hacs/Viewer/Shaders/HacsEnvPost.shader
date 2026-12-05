// The camera's last steps for the open air (slice L1; src/env/post.js): the frame's light sums (display values that may pass 1, in a half-float buffer) are decoded to light, exposed
// for the light on the ground, spread a little by the lens where they are very bright, drawn out into shafts where lit haze stands before the sun, bent by one filmic curve and
// graded. Six passes, each the page's own fragment shader written as HLSL (EnvPost.cs drives them):
//   0 Air      the air's shade walked once a point of a half-size picture, from the scene's depth (ENV_POST_AIR): rgb the light that is not there, a the point's depth
//   1 Unshade  the scene less that light, each point taking the four of the half-size picture round it by nearness and likeness of depth (ENV_POST_UNSHADE)
//   2 Blur     the dual filter, halve or double (ENV_POST_BLUR); 3 the same added onto what the target holds (the page's `add` material)
//   4 Shafts   a walk toward the sun's place on the picture (ENV_POST_SHAFTS)
//   5 Frame    exposure, glare, shafts, vignette, the film curve, the split tone, a grain of half a display step (ENV_POST_FRAME)
// The depth is Unity's (_CameraDepthTexture, read through LinearEyeDepth, so reversed-Z is Unity's business); the page's `uRange` near and far are the eye depth the camera's planes give.
Shader "Hacs/EnvPost"
{
    Properties { _MainTex ("Frame", 2D) = "white" {} }
    CGINCLUDE
    #include "HacsEnv.cginc"

    sampler2D _MainTex;
    sampler2D_float _CameraDepthTexture;
    sampler2D _Bloom, _Shafts, _Air;
    float4 _Step;      // xy: one texel of the source (as the page sets: halving 1, doubling 0.5 of it)
    float4 _How;       // x: 0 halve, 1 double; y: decode and expose by this (0: the source is light already); z: keep only light over this; w: times this
    float4 _Sun;       // xy the sun's place (uv), z strength, w the picture's width over its height
    float4 _Range;     // x: the shafts' source distance (m), y: the shafts' air (m)
    float4 _Tone, _Grade, _Lens;   // as the page's uTone, uGrade, uLens
    float _Split;
    float4 _RayFwd, _RayRight, _RayUp;   // the camera's unit forward, and its right and up scaled by the tangents of half the view (Unity axes)
    float4 _Texel2;    // the half-size picture's texel (xy)

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        return o;
    }

    float RawDepth(float2 uv) { return tex2Dlod(_CameraDepthTexture, float4(uv, 0, 0)).x; }
    float EyeDepth(float2 uv) { return LinearEyeDepth(RawDepth(uv)); }
    bool IsSky(float2 uv) { return Linear01Depth(RawDepth(uv)) >= 0.99999; }

    // ---- 0: the air's shade --------------------------------------------------------------------------------------------------------------------------
    float4 fragAir(v2f i) : SV_Target
    {
        float eyeDepth = EyeDepth(i.uv);
        float3 rayU = (_RayFwd.xyz + (i.uv.x * 2.0 - 1.0) * _RayRight.xyz + (i.uv.y * 2.0 - 1.0) * _RayUp.xyz) * eyeDepth;
        float3 eye = HacsJs(_WorldSpaceCameraPos);
        float3 ray = HacsDirJs(rayU);
        float distance_ = length(ray);
        float3 dir = ray / max(distance_, 1e-3);
        float3 depth = (uEnvRayleigh.rgb + uEnvHaze.rgb * envHazeColumn(max(eye.y, 0.0), max(eye.y + ray.y, 0.0))) * distance_;
        bool sky = IsSky(i.uv);
        if (sky)
        {
            float column = uEnvRayleigh.a / uEnvHaze.w * exp(-max(eye.y, 0.0) * uEnvHaze.w) / max(dir.y, 0.004);
            depth = float3(1, 1, 1) * (dir.y > 0.0 ? column : 40.0);
        }
        float3 rise = sky ? float3(0, 0, 0) : envAirRise(distance_, depth);
        float share = envAirWalk(eye, ray, depth.g, envGrain(i.pos.xy), (int)HACS_FRAME_STEPS);
        return float4((envAirlightRising(dir, 1.0, rise) - envAirlightRising(dir, share, rise)) * (1.0 - exp(-depth)), eyeDepth);
    }

    // ---- 1: the scene less that light ------------------------------------------------------------------------------------------------------------------
    float4 fragUnshade(v2f i) : SV_Target
    {
        float4 colour = tex2D(_MainTex, i.uv);
        float here = EyeDepth(i.uv);
        float2 at = i.uv / _Texel2.xy - 0.5;
        float2 corner = (floor(at) + 0.5) * _Texel2.xy;
        float2 part = frac(at);
        float3 sum = float3(0, 0, 0);
        float total = 0.0;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float2 which = float2(fmod(float(k), 2.0), floor(float(k) / 2.0));
            float4 tap = tex2Dlod(_Air, float4(corner + which * _Texel2.xy, 0, 0));
            float2 near_ = lerp(1.0 - part, part, which);
            float weight = (near_.x * near_.y + 0.02) / (0.03 + abs(tap.a - here) / max(here, 1.0));
            sum += tap.rgb * weight;
            total += weight;
        }
        return float4(max(colour.rgb - sum / total, 0.0), colour.a);
    }

    // ---- 2, 3: the bloom's blur ------------------------------------------------------------------------------------------------------------------------------
    float3 blurAt(float2 uv, float2 off)
    {
        float3 c = tex2Dlod(_MainTex, float4(uv + off * _Step.xy, 0, 0)).rgb;
        if (_How.y > 0.0) c = min(pow(max(c, 0.0), 2.2) * _How.y, HACS_BLOOM_MOST);
        return c;
    }

    float4 fragBlur(v2f i) : SV_Target
    {
        float3 c;
        if (_How.x < 0.5)
            c = (blurAt(i.uv, float2(0, 0)) * 4.0 + blurAt(i.uv, float2(1, 1)) + blurAt(i.uv, float2(-1, -1)) + blurAt(i.uv, float2(1, -1)) + blurAt(i.uv, float2(-1, 1))) / 8.0;
        else
            c = (blurAt(i.uv, float2(2, 0)) + blurAt(i.uv, float2(-2, 0)) + blurAt(i.uv, float2(0, 2)) + blurAt(i.uv, float2(0, -2))
                + (blurAt(i.uv, float2(1, 1)) + blurAt(i.uv, float2(-1, -1)) + blurAt(i.uv, float2(1, -1)) + blurAt(i.uv, float2(-1, 1))) * 2.0) / 12.0;
        float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
        return float4(c * max(luma - _How.z, 0.0) / max(luma, 1e-4) * _How.w, 1.0);
    }

    // ---- 4: the shafts -----------------------------------------------------------------------------------------------------------------------------------------------------
    float4 fragShafts(v2f i) : SV_Target
    {
        float2 pace = (_Sun.xy - i.uv) * HACS_SHAFT_PACE;
        float span = length(pace * float2(_Sun.w, 1.0));
        float2 p = i.uv + pace * frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453);
        float3 sum = float3(0, 0, 0);
        [loop] for (int k = 0; k < (int)HACS_SHAFT_STEPS; k++)
        {
            float3 c = tex2Dlod(_MainTex, float4(p, 0, 0)).rgb;
            float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
            float air = 1.0 - exp(-LinearEyeDepth(RawDepth(p)) / _Range.x);
            sum += c * air * air * max(luma - HACS_SHAFT_FROM, 0.0) / max(luma, 1e-4) * exp(-span * float(k) * HACS_SHAFT_FADE);
            p += pace;
        }
        return float4(sum * _Sun.z / HACS_SHAFT_STEPS, 1.0);
    }

    // ---- 5: the frame -----------------------------------------------------------------------------------------------------------------------------------------------------------
    float4 fragFrame(v2f i) : SV_Target
    {
        float3 light = pow(max(tex2D(_MainTex, i.uv).rgb, 0.0), 2.2) * _Tone.x;
        light += tex2D(_Bloom, i.uv).rgb * _Grade.z;
        if (_Lens.z > 0.0) light += tex2D(_Shafts, i.uv).rgb * _Lens.z * (1.0 - exp(-EyeDepth(i.uv) / _Range.y));
        float2 off = (i.uv - 0.5) * 2.0 * _Lens.xy;
        float cosine = 1.0 / (1.0 + dot(off, off));
        light *= lerp(1.0, cosine * cosine, _Grade.w);
        float3 c = envSplit(envFilm(light, _Tone, _Grade.xy), _Split);
        c += (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
        return float4(c, 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragAir
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUnshade
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            #pragma target 3.5
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragShafts
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFrame
            #pragma target 3.5
            ENDCG }
    }
}
