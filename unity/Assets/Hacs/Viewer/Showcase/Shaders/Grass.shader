// Hacs/Showcase/Grass: the showcase look's twin of Hacs/Grass (slice F1, Universal Render Pipeline), written by Tools~/showcase-shaders.mjs out of the parity shader's own
// text (its placing, sway, colour and near map reads, kept whole) over HacsUrpAir.g.hlsl (the showcase's light, fog and shadows): do not edit. Not part of the parity look.
Shader "Hacs/Showcase/Grass"
{
    Properties
    {
        uLayer ("tile, width, tall, inner", Vector) = (1, 0.1, 1, 0)
        uBlades ("low, high, flowers, face", Vector) = (0.1, 0.4, 0, 0.35)
        uRoot ("Root brightness", Float) = 0.5
        uGrass ("Grass", Color) = (0.3, 0.5, 0.2, 1)
        uDry ("Dry", Color) = (0.7, 0.6, 0.3, 1)
        uFlowerA ("Flower A", Color) = (1, 1, 1, 1)
        uFlowerB ("Flower B", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragUrp
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define HACS_PASS_FORWARD
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
            float4 uLayer;
            float4 uBlades;
            float uRoot;
            float4 uGrass, uDry, uFlowerA, uFlowerB;
            StructuredBuffer<float4> bRoot;

            struct appdata { float4 vertex : POSITION; float4 texcoord1 : TEXCOORD1; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 lit : TEXCOORD0;
                float3 base : TEXCOORD1;
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                float2 aBlade = v.vertex.xy;
                float4 aRoot = bRoot[v.id];
                float3 cam = cameraPosition;
                float tile = uLayer.x;
                // The tile is laid out ahead of the camera, and wraps round that point.
                float2 centre = cam.xz + uEnvLook * tile * 0.3;
                float2 xz = aRoot.xy + tile * floor((centre - aRoot.xy) / tile + 0.5);
                float out_ = length(xz - centre);
                float fade = (1.0 - smoothstep(0.36 * tile, 0.5 * tile, out_)) * smoothstep(uLayer.w * 0.7, uLayer.w, length(xz - cam.xz));
                float4 map = envMap(xz);
                fade *= envInMap(xz);
                o.lit = 0; o.base = 0;
                // Only what the camera sees is worked (the perception rule): a blade whose round lies wholly outside the view, or that has faded, is put off the picture.
                {
                    float reach = uBlades.y * uLayer.z * (1.0 + PL_RANK_TALLER) + uLayer.y;
                    float4 clip = HacsPlantsClip(float3(xz.x, map.r + reach * 0.5, xz.y));
                    float sideX = reach * (abs(UNITY_MATRIX_P[0][0]) + 1.0);
                    float sideY = reach * (abs(UNITY_MATRIX_P[1][1]) + 1.0);
                    if (fade <= 0.0 || clip.x - clip.w > sideX || -clip.x - clip.w > sideX || clip.y - clip.w > sideY || -clip.y - clip.w > sideY || clip.w < -reach)
                    {
                        o.pos = float4(2.0, 2.0, 2.0, 1.0);
                        return o;
                    }
                }

                float r1 = aRoot.z;
                float r2 = aRoot.w;
                float r3 = frac(r1 * 37.7 + r2 * 11.3);
                float snow = uEnvWet.y;
                // Rank tussocks: where the noise says so the grass stands taller and darker, a few metres of it together.
                float rank = smoothstep(PL_RANK_EDGE0, PL_RANK_EDGE1, envNoise(xz / PL_RANK_SCALE_A + 0.21).b * 0.7 + envNoise(xz / PL_RANK_SCALE_B).g * 0.3);
                float tall = lerp(uBlades.x, uBlades.y, r1) * map.g * uLayer.z * fade * (1.0 - 0.45 * snow) * (1.0 + PL_RANK_TALLER * rank);
                float t = aBlade.y;

                // The wind where this blade stands: the drag on a stem goes as the square of the air's speed.
                float speed = envGust(xz);
                float push = speed * speed / PL_GRASS_FLAT_SQ;
                float bend = push / sqrt(1.0 + push * push);
                float shiver = sin(uEnvTime * (3.1 + 2.7 * r3) + r2 * 40.0) * 0.07 * min(speed * 0.35, 1.6);
                float turn = r2 * 6.2831853;
                float2 rest = float2(cos(turn), sin(turn)) * PL_GRASS_LEAN * (0.4 + r3);
                float3 bodies = envBodies(float3(xz.x, map.r, xz.y));
                float2 lean = rest + uEnvWind.xy * (bend * (0.75 + 0.5 * r3) + shiver) + bodies.xy * 1.2 * (1.0 - envPressClock());
                float over = min(length(lean), 0.96);
                float4 pressed = envPress(xz + lean * tall * 0.5 + (float2(r2, r3) - 0.5) * PL_PRESS_TEXEL15);
                float laid = pressed.x < tall ? sqrt(max(1.0 - (pressed.x * pressed.x) / max(tall * tall, 1e-6), 0.0)) : 0.0;
                float trod = max(laid - over, 0.0);
                if (laid > over)
                {
                    lean = length(pressed.zw) > 0.05 ? normalize(pressed.zw) + 0.35 * normalize(lean + float2(1e-4, 0.0)) : lean;
                    over = min(laid, 0.995);
                }
                lean = lean / max(length(lean), 1e-4) * over;

                // The blade is an arc of its own length: its tip comes down as it goes over.
                float3 world = float3(xz.x, map.r - 0.03, xz.y);
                world.xz += lean * tall * t * t;
                world.y += tall * t * lerp(1.0, sqrt(1.0 - over * over), t);
                // Its width: across the lean, turned part way to the camera so a tuft does not vanish edge-on.
                float2 toEye = normalize(cam.xz - xz + float2(1e-4, 0.0));
                float2 side = float2(-sin(turn * 1.7), cos(turn * 1.7));
                float2 facing2 = float2(-toEye.y, toEye.x);
                side = normalize(lerp(side, facing2 * sign(dot(side, facing2) + 1e-4), uBlades.w));
                float width = uLayer.y * (1.0 - t * t) * (0.6 + 0.8 * r3);
                world.xz += side * aBlade.x * width * 0.5 * step(0.012, tall);

                // Colour: green to straw in broad patches and blade by blade, the root in its neighbours' shade.
                float dry = clamp(envDryAt(xz) + (r1 - 0.5) * 0.5, 0.0, 1.0);
                float3 colour = lerp(uGrass.rgb, uDry.rgb, dry * (1.0 - 0.5 * rank)) * (0.82 + 0.36 * r2) * (1.0 - PL_RANK_DARKER * rank);
                colour *= lerp(lerp(uRoot, 1.0, trod), 1.08, t);
                float flower = step(1.0 - uBlades.z, r3) * smoothstep(0.7, 0.9, t);
                colour = lerp(colour, lerp(uFlowerA.rgb, uFlowerB.rgb, step(0.5, r1)), flower);
                colour = lerp(colour, float3(0.92, 0.94, 0.97), snow * smoothstep(0.25, 0.8, t) * 0.85);
                colour *= 1.0 - 0.18 * uEnvWet.x;

                // Light: the field's surface leans with the blades; against the sun the leaf glows; a bent blade shows its gloss to the sky.
                float3 normal = normalize(float3(-lean.x * 0.8 * (1.0 - trod), 1.0, -lean.y * 0.8 * (1.0 - trod)));
                float3 view = normalize(world - cam);
                float facing = 0.35 + 0.65 * max(dot(normal, uEnvSunDir), 0.0);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 3.0) * PL_GRASS_THROUGH * t;
                float2 cover = envCover(xz);
                float sunShare = map.b * cover.y * envSunShare(world);
                float3 sunLight = uEnvSunColour * (facing + through) * sunShare;
                float3 skyLight = (lerp(uEnvBounce, uEnvSkyLight, 0.55 + 0.45 * t) + uEnvSkyLight * PL_GRASS_SHEEN * over * t) * cover.x * bodies.z;

                // The haze, worked here once a vertex: the lit part and the rest, so the fragment only applies the shadow. The shade on the air before a blade is
                // read at one point of its sight line, a different one for each blade (the grain is the blade's own); far off, all read the middle of the line.
                float distance_ = length(world - cam);
                float grain = lerp(frac(sin(dot(xz, float2(12.9898, 78.233))) * 43758.5453), 0.5, smoothstep(PL_SHADE_OWN_0, PL_SHADE_OWN_1, distance_));
                float3 through_, air_;
                envHazeSplitSteps(world, grain, (int)PL_SHADE_STEPS_GRASS, through_, air_);
                o.lit = colour * sunLight * through_;
                o.base = colour * skyLight * through_ + air_;
                o.pos = HacsPlantsClip(world);
                // A blade with no height is not drawn.
                if (tall < 0.012) o.pos = float4(2.0, 2.0, 2.0, 1.0);
                TRANSFER_SHADOW(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // The sun's shadow on the lit part only (the sky's light is not shadowed): grass.js gl_FragColor = vLit * getShadowMask() + vBase.
                return float4(i.lit * SHADOW_ATTENUATION(i) + i.base, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragDepth
            #define HACS_PASS_SHADOW
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
            float4 uLayer;
            float4 uBlades;
            float uRoot;
            float4 uGrass, uDry, uFlowerA, uFlowerB;
            StructuredBuffer<float4> bRoot;

            struct appdata { float4 vertex : POSITION; float4 texcoord1 : TEXCOORD1; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 lit : TEXCOORD0;
                float3 base : TEXCOORD1;
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                float2 aBlade = v.vertex.xy;
                float4 aRoot = bRoot[v.id];
                float3 cam = cameraPosition;
                float tile = uLayer.x;
                // The tile is laid out ahead of the camera, and wraps round that point.
                float2 centre = cam.xz + uEnvLook * tile * 0.3;
                float2 xz = aRoot.xy + tile * floor((centre - aRoot.xy) / tile + 0.5);
                float out_ = length(xz - centre);
                float fade = (1.0 - smoothstep(0.36 * tile, 0.5 * tile, out_)) * smoothstep(uLayer.w * 0.7, uLayer.w, length(xz - cam.xz));
                float4 map = envMap(xz);
                fade *= envInMap(xz);
                o.lit = 0; o.base = 0;
                // Only what the camera sees is worked (the perception rule): a blade whose round lies wholly outside the view, or that has faded, is put off the picture.
                {
                    float reach = uBlades.y * uLayer.z * (1.0 + PL_RANK_TALLER) + uLayer.y;
                    float4 clip = HacsPlantsClip(float3(xz.x, map.r + reach * 0.5, xz.y));
                    float sideX = reach * (abs(UNITY_MATRIX_P[0][0]) + 1.0);
                    float sideY = reach * (abs(UNITY_MATRIX_P[1][1]) + 1.0);
                    if (fade <= 0.0 || clip.x - clip.w > sideX || -clip.x - clip.w > sideX || clip.y - clip.w > sideY || -clip.y - clip.w > sideY || clip.w < -reach)
                    {
                        o.pos = float4(2.0, 2.0, 2.0, 1.0);
                        return o;
                    }
                }

                float r1 = aRoot.z;
                float r2 = aRoot.w;
                float r3 = frac(r1 * 37.7 + r2 * 11.3);
                float snow = uEnvWet.y;
                // Rank tussocks: where the noise says so the grass stands taller and darker, a few metres of it together.
                float rank = smoothstep(PL_RANK_EDGE0, PL_RANK_EDGE1, envNoise(xz / PL_RANK_SCALE_A + 0.21).b * 0.7 + envNoise(xz / PL_RANK_SCALE_B).g * 0.3);
                float tall = lerp(uBlades.x, uBlades.y, r1) * map.g * uLayer.z * fade * (1.0 - 0.45 * snow) * (1.0 + PL_RANK_TALLER * rank);
                float t = aBlade.y;

                // The wind where this blade stands: the drag on a stem goes as the square of the air's speed.
                float speed = envGust(xz);
                float push = speed * speed / PL_GRASS_FLAT_SQ;
                float bend = push / sqrt(1.0 + push * push);
                float shiver = sin(uEnvTime * (3.1 + 2.7 * r3) + r2 * 40.0) * 0.07 * min(speed * 0.35, 1.6);
                float turn = r2 * 6.2831853;
                float2 rest = float2(cos(turn), sin(turn)) * PL_GRASS_LEAN * (0.4 + r3);
                float3 bodies = envBodies(float3(xz.x, map.r, xz.y));
                float2 lean = rest + uEnvWind.xy * (bend * (0.75 + 0.5 * r3) + shiver) + bodies.xy * 1.2 * (1.0 - envPressClock());
                float over = min(length(lean), 0.96);
                float4 pressed = envPress(xz + lean * tall * 0.5 + (float2(r2, r3) - 0.5) * PL_PRESS_TEXEL15);
                float laid = pressed.x < tall ? sqrt(max(1.0 - (pressed.x * pressed.x) / max(tall * tall, 1e-6), 0.0)) : 0.0;
                float trod = max(laid - over, 0.0);
                if (laid > over)
                {
                    lean = length(pressed.zw) > 0.05 ? normalize(pressed.zw) + 0.35 * normalize(lean + float2(1e-4, 0.0)) : lean;
                    over = min(laid, 0.995);
                }
                lean = lean / max(length(lean), 1e-4) * over;

                // The blade is an arc of its own length: its tip comes down as it goes over.
                float3 world = float3(xz.x, map.r - 0.03, xz.y);
                world.xz += lean * tall * t * t;
                world.y += tall * t * lerp(1.0, sqrt(1.0 - over * over), t);
                // Its width: across the lean, turned part way to the camera so a tuft does not vanish edge-on.
                float2 toEye = normalize(cam.xz - xz + float2(1e-4, 0.0));
                float2 side = float2(-sin(turn * 1.7), cos(turn * 1.7));
                float2 facing2 = float2(-toEye.y, toEye.x);
                side = normalize(lerp(side, facing2 * sign(dot(side, facing2) + 1e-4), uBlades.w));
                float width = uLayer.y * (1.0 - t * t) * (0.6 + 0.8 * r3);
                world.xz += side * aBlade.x * width * 0.5 * step(0.012, tall);

                // Colour: green to straw in broad patches and blade by blade, the root in its neighbours' shade.
                float dry = clamp(envDryAt(xz) + (r1 - 0.5) * 0.5, 0.0, 1.0);
                float3 colour = lerp(uGrass.rgb, uDry.rgb, dry * (1.0 - 0.5 * rank)) * (0.82 + 0.36 * r2) * (1.0 - PL_RANK_DARKER * rank);
                colour *= lerp(lerp(uRoot, 1.0, trod), 1.08, t);
                float flower = step(1.0 - uBlades.z, r3) * smoothstep(0.7, 0.9, t);
                colour = lerp(colour, lerp(uFlowerA.rgb, uFlowerB.rgb, step(0.5, r1)), flower);
                colour = lerp(colour, float3(0.92, 0.94, 0.97), snow * smoothstep(0.25, 0.8, t) * 0.85);
                colour *= 1.0 - 0.18 * uEnvWet.x;

                // Light: the field's surface leans with the blades; against the sun the leaf glows; a bent blade shows its gloss to the sky.
                float3 normal = normalize(float3(-lean.x * 0.8 * (1.0 - trod), 1.0, -lean.y * 0.8 * (1.0 - trod)));
                float3 view = normalize(world - cam);
                float facing = 0.35 + 0.65 * max(dot(normal, uEnvSunDir), 0.0);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 3.0) * PL_GRASS_THROUGH * t;
                float2 cover = envCover(xz);
                float sunShare = map.b * cover.y * envSunShare(world);
                float3 sunLight = uEnvSunColour * (facing + through) * sunShare;
                float3 skyLight = (lerp(uEnvBounce, uEnvSkyLight, 0.55 + 0.45 * t) + uEnvSkyLight * PL_GRASS_SHEEN * over * t) * cover.x * bodies.z;

                // The haze, worked here once a vertex: the lit part and the rest, so the fragment only applies the shadow. The shade on the air before a blade is
                // read at one point of its sight line, a different one for each blade (the grain is the blade's own); far off, all read the middle of the line.
                float distance_ = length(world - cam);
                float grain = lerp(frac(sin(dot(xz, float2(12.9898, 78.233))) * 43758.5453), 0.5, smoothstep(PL_SHADE_OWN_0, PL_SHADE_OWN_1, distance_));
                float3 through_, air_;
                envHazeSplitSteps(world, grain, (int)PL_SHADE_STEPS_GRASS, through_, air_);
                o.lit = colour * sunLight * through_;
                o.base = colour * skyLight * through_ + air_;
                o.pos = HacsPlantsClip(world);
                // A blade with no height is not drawn.
                if (tall < 0.012) o.pos = float4(2.0, 2.0, 2.0, 1.0);
                TRANSFER_SHADOW(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // The sun's shadow on the lit part only (the sky's light is not shadowed): grass.js gl_FragColor = vLit * getShadowMask() + vBase.
                return float4(i.lit * SHADOW_ATTENUATION(i) + i.base, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragDepthUrp
            #define HACS_PASS_DEPTH
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
            float4 uLayer;
            float4 uBlades;
            float uRoot;
            float4 uGrass, uDry, uFlowerA, uFlowerB;
            StructuredBuffer<float4> bRoot;

            struct appdata { float4 vertex : POSITION; float4 texcoord1 : TEXCOORD1; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 lit : TEXCOORD0;
                float3 base : TEXCOORD1;
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                float2 aBlade = v.vertex.xy;
                float4 aRoot = bRoot[v.id];
                float3 cam = cameraPosition;
                float tile = uLayer.x;
                // The tile is laid out ahead of the camera, and wraps round that point.
                float2 centre = cam.xz + uEnvLook * tile * 0.3;
                float2 xz = aRoot.xy + tile * floor((centre - aRoot.xy) / tile + 0.5);
                float out_ = length(xz - centre);
                float fade = (1.0 - smoothstep(0.36 * tile, 0.5 * tile, out_)) * smoothstep(uLayer.w * 0.7, uLayer.w, length(xz - cam.xz));
                float4 map = envMap(xz);
                fade *= envInMap(xz);
                o.lit = 0; o.base = 0;
                // Only what the camera sees is worked (the perception rule): a blade whose round lies wholly outside the view, or that has faded, is put off the picture.
                {
                    float reach = uBlades.y * uLayer.z * (1.0 + PL_RANK_TALLER) + uLayer.y;
                    float4 clip = HacsPlantsClip(float3(xz.x, map.r + reach * 0.5, xz.y));
                    float sideX = reach * (abs(UNITY_MATRIX_P[0][0]) + 1.0);
                    float sideY = reach * (abs(UNITY_MATRIX_P[1][1]) + 1.0);
                    if (fade <= 0.0 || clip.x - clip.w > sideX || -clip.x - clip.w > sideX || clip.y - clip.w > sideY || -clip.y - clip.w > sideY || clip.w < -reach)
                    {
                        o.pos = float4(2.0, 2.0, 2.0, 1.0);
                        return o;
                    }
                }

                float r1 = aRoot.z;
                float r2 = aRoot.w;
                float r3 = frac(r1 * 37.7 + r2 * 11.3);
                float snow = uEnvWet.y;
                // Rank tussocks: where the noise says so the grass stands taller and darker, a few metres of it together.
                float rank = smoothstep(PL_RANK_EDGE0, PL_RANK_EDGE1, envNoise(xz / PL_RANK_SCALE_A + 0.21).b * 0.7 + envNoise(xz / PL_RANK_SCALE_B).g * 0.3);
                float tall = lerp(uBlades.x, uBlades.y, r1) * map.g * uLayer.z * fade * (1.0 - 0.45 * snow) * (1.0 + PL_RANK_TALLER * rank);
                float t = aBlade.y;

                // The wind where this blade stands: the drag on a stem goes as the square of the air's speed.
                float speed = envGust(xz);
                float push = speed * speed / PL_GRASS_FLAT_SQ;
                float bend = push / sqrt(1.0 + push * push);
                float shiver = sin(uEnvTime * (3.1 + 2.7 * r3) + r2 * 40.0) * 0.07 * min(speed * 0.35, 1.6);
                float turn = r2 * 6.2831853;
                float2 rest = float2(cos(turn), sin(turn)) * PL_GRASS_LEAN * (0.4 + r3);
                float3 bodies = envBodies(float3(xz.x, map.r, xz.y));
                float2 lean = rest + uEnvWind.xy * (bend * (0.75 + 0.5 * r3) + shiver) + bodies.xy * 1.2 * (1.0 - envPressClock());
                float over = min(length(lean), 0.96);
                float4 pressed = envPress(xz + lean * tall * 0.5 + (float2(r2, r3) - 0.5) * PL_PRESS_TEXEL15);
                float laid = pressed.x < tall ? sqrt(max(1.0 - (pressed.x * pressed.x) / max(tall * tall, 1e-6), 0.0)) : 0.0;
                float trod = max(laid - over, 0.0);
                if (laid > over)
                {
                    lean = length(pressed.zw) > 0.05 ? normalize(pressed.zw) + 0.35 * normalize(lean + float2(1e-4, 0.0)) : lean;
                    over = min(laid, 0.995);
                }
                lean = lean / max(length(lean), 1e-4) * over;

                // The blade is an arc of its own length: its tip comes down as it goes over.
                float3 world = float3(xz.x, map.r - 0.03, xz.y);
                world.xz += lean * tall * t * t;
                world.y += tall * t * lerp(1.0, sqrt(1.0 - over * over), t);
                // Its width: across the lean, turned part way to the camera so a tuft does not vanish edge-on.
                float2 toEye = normalize(cam.xz - xz + float2(1e-4, 0.0));
                float2 side = float2(-sin(turn * 1.7), cos(turn * 1.7));
                float2 facing2 = float2(-toEye.y, toEye.x);
                side = normalize(lerp(side, facing2 * sign(dot(side, facing2) + 1e-4), uBlades.w));
                float width = uLayer.y * (1.0 - t * t) * (0.6 + 0.8 * r3);
                world.xz += side * aBlade.x * width * 0.5 * step(0.012, tall);

                // Colour: green to straw in broad patches and blade by blade, the root in its neighbours' shade.
                float dry = clamp(envDryAt(xz) + (r1 - 0.5) * 0.5, 0.0, 1.0);
                float3 colour = lerp(uGrass.rgb, uDry.rgb, dry * (1.0 - 0.5 * rank)) * (0.82 + 0.36 * r2) * (1.0 - PL_RANK_DARKER * rank);
                colour *= lerp(lerp(uRoot, 1.0, trod), 1.08, t);
                float flower = step(1.0 - uBlades.z, r3) * smoothstep(0.7, 0.9, t);
                colour = lerp(colour, lerp(uFlowerA.rgb, uFlowerB.rgb, step(0.5, r1)), flower);
                colour = lerp(colour, float3(0.92, 0.94, 0.97), snow * smoothstep(0.25, 0.8, t) * 0.85);
                colour *= 1.0 - 0.18 * uEnvWet.x;

                // Light: the field's surface leans with the blades; against the sun the leaf glows; a bent blade shows its gloss to the sky.
                float3 normal = normalize(float3(-lean.x * 0.8 * (1.0 - trod), 1.0, -lean.y * 0.8 * (1.0 - trod)));
                float3 view = normalize(world - cam);
                float facing = 0.35 + 0.65 * max(dot(normal, uEnvSunDir), 0.0);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 3.0) * PL_GRASS_THROUGH * t;
                float2 cover = envCover(xz);
                float sunShare = map.b * cover.y * envSunShare(world);
                float3 sunLight = uEnvSunColour * (facing + through) * sunShare;
                float3 skyLight = (lerp(uEnvBounce, uEnvSkyLight, 0.55 + 0.45 * t) + uEnvSkyLight * PL_GRASS_SHEEN * over * t) * cover.x * bodies.z;

                // The haze, worked here once a vertex: the lit part and the rest, so the fragment only applies the shadow. The shade on the air before a blade is
                // read at one point of its sight line, a different one for each blade (the grain is the blade's own); far off, all read the middle of the line.
                float distance_ = length(world - cam);
                float grain = lerp(frac(sin(dot(xz, float2(12.9898, 78.233))) * 43758.5453), 0.5, smoothstep(PL_SHADE_OWN_0, PL_SHADE_OWN_1, distance_));
                float3 through_, air_;
                envHazeSplitSteps(world, grain, (int)PL_SHADE_STEPS_GRASS, through_, air_);
                o.lit = colour * sunLight * through_;
                o.base = colour * skyLight * through_ + air_;
                o.pos = HacsPlantsClip(world);
                // A blade with no height is not drawn.
                if (tall < 0.012) o.pos = float4(2.0, 2.0, 2.0, 1.0);
                TRANSFER_SHADOW(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // The sun's shadow on the lit part only (the sky's light is not shadowed): grass.js gl_FragColor = vLit * getShadowMask() + vBase.
                return float4(i.lit * SHADOW_ATTENUATION(i) + i.base, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertUrp
            #pragma fragment fragNormalsUrp
            #define HACS_PASS_NORMALS
            #include "HacsUrpEnv.hlsl"
            #include "HacsUrpAir.g.hlsl"
            #include "HacsUrpPlants.g.hlsl"
            float4 uLayer;
            float4 uBlades;
            float uRoot;
            float4 uGrass, uDry, uFlowerA, uFlowerB;
            StructuredBuffer<float4> bRoot;

            struct appdata { float4 vertex : POSITION; float4 texcoord1 : TEXCOORD1; uint id : SV_InstanceID; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 lit : TEXCOORD0;
                float3 base : TEXCOORD1;
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                float2 aBlade = v.vertex.xy;
                float4 aRoot = bRoot[v.id];
                float3 cam = cameraPosition;
                float tile = uLayer.x;
                // The tile is laid out ahead of the camera, and wraps round that point.
                float2 centre = cam.xz + uEnvLook * tile * 0.3;
                float2 xz = aRoot.xy + tile * floor((centre - aRoot.xy) / tile + 0.5);
                float out_ = length(xz - centre);
                float fade = (1.0 - smoothstep(0.36 * tile, 0.5 * tile, out_)) * smoothstep(uLayer.w * 0.7, uLayer.w, length(xz - cam.xz));
                float4 map = envMap(xz);
                fade *= envInMap(xz);
                o.lit = 0; o.base = 0;
                // Only what the camera sees is worked (the perception rule): a blade whose round lies wholly outside the view, or that has faded, is put off the picture.
                {
                    float reach = uBlades.y * uLayer.z * (1.0 + PL_RANK_TALLER) + uLayer.y;
                    float4 clip = HacsPlantsClip(float3(xz.x, map.r + reach * 0.5, xz.y));
                    float sideX = reach * (abs(UNITY_MATRIX_P[0][0]) + 1.0);
                    float sideY = reach * (abs(UNITY_MATRIX_P[1][1]) + 1.0);
                    if (fade <= 0.0 || clip.x - clip.w > sideX || -clip.x - clip.w > sideX || clip.y - clip.w > sideY || -clip.y - clip.w > sideY || clip.w < -reach)
                    {
                        o.pos = float4(2.0, 2.0, 2.0, 1.0);
                        return o;
                    }
                }

                float r1 = aRoot.z;
                float r2 = aRoot.w;
                float r3 = frac(r1 * 37.7 + r2 * 11.3);
                float snow = uEnvWet.y;
                // Rank tussocks: where the noise says so the grass stands taller and darker, a few metres of it together.
                float rank = smoothstep(PL_RANK_EDGE0, PL_RANK_EDGE1, envNoise(xz / PL_RANK_SCALE_A + 0.21).b * 0.7 + envNoise(xz / PL_RANK_SCALE_B).g * 0.3);
                float tall = lerp(uBlades.x, uBlades.y, r1) * map.g * uLayer.z * fade * (1.0 - 0.45 * snow) * (1.0 + PL_RANK_TALLER * rank);
                float t = aBlade.y;

                // The wind where this blade stands: the drag on a stem goes as the square of the air's speed.
                float speed = envGust(xz);
                float push = speed * speed / PL_GRASS_FLAT_SQ;
                float bend = push / sqrt(1.0 + push * push);
                float shiver = sin(uEnvTime * (3.1 + 2.7 * r3) + r2 * 40.0) * 0.07 * min(speed * 0.35, 1.6);
                float turn = r2 * 6.2831853;
                float2 rest = float2(cos(turn), sin(turn)) * PL_GRASS_LEAN * (0.4 + r3);
                float3 bodies = envBodies(float3(xz.x, map.r, xz.y));
                float2 lean = rest + uEnvWind.xy * (bend * (0.75 + 0.5 * r3) + shiver) + bodies.xy * 1.2 * (1.0 - envPressClock());
                float over = min(length(lean), 0.96);
                float4 pressed = envPress(xz + lean * tall * 0.5 + (float2(r2, r3) - 0.5) * PL_PRESS_TEXEL15);
                float laid = pressed.x < tall ? sqrt(max(1.0 - (pressed.x * pressed.x) / max(tall * tall, 1e-6), 0.0)) : 0.0;
                float trod = max(laid - over, 0.0);
                if (laid > over)
                {
                    lean = length(pressed.zw) > 0.05 ? normalize(pressed.zw) + 0.35 * normalize(lean + float2(1e-4, 0.0)) : lean;
                    over = min(laid, 0.995);
                }
                lean = lean / max(length(lean), 1e-4) * over;

                // The blade is an arc of its own length: its tip comes down as it goes over.
                float3 world = float3(xz.x, map.r - 0.03, xz.y);
                world.xz += lean * tall * t * t;
                world.y += tall * t * lerp(1.0, sqrt(1.0 - over * over), t);
                // Its width: across the lean, turned part way to the camera so a tuft does not vanish edge-on.
                float2 toEye = normalize(cam.xz - xz + float2(1e-4, 0.0));
                float2 side = float2(-sin(turn * 1.7), cos(turn * 1.7));
                float2 facing2 = float2(-toEye.y, toEye.x);
                side = normalize(lerp(side, facing2 * sign(dot(side, facing2) + 1e-4), uBlades.w));
                float width = uLayer.y * (1.0 - t * t) * (0.6 + 0.8 * r3);
                world.xz += side * aBlade.x * width * 0.5 * step(0.012, tall);

                // Colour: green to straw in broad patches and blade by blade, the root in its neighbours' shade.
                float dry = clamp(envDryAt(xz) + (r1 - 0.5) * 0.5, 0.0, 1.0);
                float3 colour = lerp(uGrass.rgb, uDry.rgb, dry * (1.0 - 0.5 * rank)) * (0.82 + 0.36 * r2) * (1.0 - PL_RANK_DARKER * rank);
                colour *= lerp(lerp(uRoot, 1.0, trod), 1.08, t);
                float flower = step(1.0 - uBlades.z, r3) * smoothstep(0.7, 0.9, t);
                colour = lerp(colour, lerp(uFlowerA.rgb, uFlowerB.rgb, step(0.5, r1)), flower);
                colour = lerp(colour, float3(0.92, 0.94, 0.97), snow * smoothstep(0.25, 0.8, t) * 0.85);
                colour *= 1.0 - 0.18 * uEnvWet.x;

                // Light: the field's surface leans with the blades; against the sun the leaf glows; a bent blade shows its gloss to the sky.
                float3 normal = normalize(float3(-lean.x * 0.8 * (1.0 - trod), 1.0, -lean.y * 0.8 * (1.0 - trod)));
                float3 view = normalize(world - cam);
                float facing = 0.35 + 0.65 * max(dot(normal, uEnvSunDir), 0.0);
                float through = pow(max(dot(view, uEnvSunDir), 0.0), 3.0) * PL_GRASS_THROUGH * t;
                float2 cover = envCover(xz);
                float sunShare = map.b * cover.y * envSunShare(world);
                float3 sunLight = uEnvSunColour * (facing + through) * sunShare;
                float3 skyLight = (lerp(uEnvBounce, uEnvSkyLight, 0.55 + 0.45 * t) + uEnvSkyLight * PL_GRASS_SHEEN * over * t) * cover.x * bodies.z;

                // The haze, worked here once a vertex: the lit part and the rest, so the fragment only applies the shadow. The shade on the air before a blade is
                // read at one point of its sight line, a different one for each blade (the grain is the blade's own); far off, all read the middle of the line.
                float distance_ = length(world - cam);
                float grain = lerp(frac(sin(dot(xz, float2(12.9898, 78.233))) * 43758.5453), 0.5, smoothstep(PL_SHADE_OWN_0, PL_SHADE_OWN_1, distance_));
                float3 through_, air_;
                envHazeSplitSteps(world, grain, (int)PL_SHADE_STEPS_GRASS, through_, air_);
                o.lit = colour * sunLight * through_;
                o.base = colour * skyLight * through_ + air_;
                o.pos = HacsPlantsClip(world);
                // A blade with no height is not drawn.
                if (tall < 0.012) o.pos = float4(2.0, 2.0, 2.0, 1.0);
                TRANSFER_SHADOW(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // The sun's shadow on the lit part only (the sky's light is not shadowed): grass.js gl_FragColor = vLit * getShadowMask() + vBase.
                return float4(i.lit * SHADOW_ATTENUATION(i) + i.base, 1.0);
            }

            float4 fragDepth(v2f i) : SV_Target { return 0; }

            // (the showcase's light is set before the parity's functions run, in each stage)
            v2f vertUrp(appdata v) { HacsUrpAirBegin(); return vert(v); }
            float4 fragUrp(v2f i) : SV_Target { HacsUrpAirBegin(); return frag(i); }
            float4 fragDepthUrp(v2f i) : SV_Target { fragDepth(i); return i.pos.z; }
            float4 fragNormalsUrp(v2f i) : SV_Target { fragDepth(i); return float4(NormalizeNormalPerPixel(float3(0, 1, 0)), 0.0); }
            ENDHLSL
        }
    }
    Fallback Off
}
