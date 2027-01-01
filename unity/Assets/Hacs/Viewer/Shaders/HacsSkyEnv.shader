// The sky of the open air (slice L1; src/env/sky.js): a dome round the camera that draws the sky table (air.js), the sun's disc and glare, one sheet of cloud drifting on the wind aloft
// and lit from the sun's side, and the ground haze looked up through; by night the moon and the stars. It writes display values that may pass 1 into the camera's light buffer; the frame's
// last pass (HacsEnvPost) bends them. Drawn first, to no depth (the page's dome sits on the far plane). Built-in render pipeline; all of the math is HacsEnv.cginc's.
Shader "Hacs/SkyEnv"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "HacsEnv.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                return o;
            }

            // The cloud sheet where the sight line meets it, lift (0..1) of the clouds' depth above their base: rgb its colour, a its cover.
            // (The 0.05 bends the sheet down a little at the horizon, as the earth does.) eye: JS space.
            float4 envSkyCloud(float3 dir, float3 eye, float lift)
            {
                float2 sheet = (eye.xz + dir.xz / (max(dir.y, 0.0) + 0.05) * (uEnvCloud.w + lift * HACS_CLOUD_DEEP)) * uEnvCloud.z - uEnvCloudTravel;
                // the sheet's own rate of change over the screen picks the noise's level, as texture2D did
                gHacsGradX = ddx(sheet);
                gHacsGradY = ddy(sheet);
                float away = (uEnvCloud.w + lift * HACS_CLOUD_DEEP) / (max(dir.y, 0.0) + 0.05);
                float near = 1.0 - HacsSmooth(HACS_CLOUD_NEAR_FROM * 0.5, HACS_CLOUD_NEAR_FROM, away);
                float finer = HacsNoiseSheet(sheet, HACS_CLOUD_NEAR_DETAIL_A, float2(0.53, 0.19)).a;
                float depth = envCloudDepth(sheet) + near * (finer - 0.5) * uEnvCloudForm.x * HACS_CLOUD_NEAR_DETAIL_B - lift * HACS_CLOUD_TAPER;
                float phase = HacsSmooth(0.0, 0.8, 0.5 - 0.5 * dot(dir, uEnvSunDir));
                float2 sunward = normalize(uEnvSunDir.xz + float2(1e-4, 0.0)) * HACS_CLOUD_SELF_SHADOW;
                float behind = envCloud(sheet + sunward);
                float beyond = envCloud(sheet + sunward * 2.6);
                float thick = HacsSmooth(0.02, uEnvCloudForm.y, depth) * (1.0 - lift * phase);
                float lit = (1.0 - thick) * (1.0 - 0.3 * behind) + 0.3 * (1.0 - behind) * (1.0 - 0.6 * beyond);
                lit = clamp(lit * (1.0 + 1.25 * uEnvCloudForm.x * (HacsNoiseSheet(sheet, 1.9, float2(0, 0)).a - 0.5 + near * (finer - 0.5))), 0.0, 1.0);
                return float4(lerp(uEnvCloudDark, uEnvCloudLit, lit), HacsSmooth(-0.07 * uEnvCloudForm.z, 0.11 * uEnvCloudForm.z, depth));
            }

            // By night: the stars, points of a hash over cells of direction, a few in each hundred cells bright and most faint.
            float3 envSkyStars(float3 dir)
            {
                float3 scaled = dir * 260.0;
                float3 cell = floor(scaled);
                float3 seed = frac(cell * float3(0.1031, 0.1030, 0.0973));
                seed += dot(seed, seed.yxz + 33.33);
                float3 jitter = frac((seed.xxy + seed.yzz) * seed.zyx);
                float pick = frac(jitter.x * 7.13 + jitter.y * 3.71);
                float3 centre = normalize((cell + 0.15 + 0.7 * jitter) / 260.0);
                float apart = length(dir - centre) * 260.0;
                float magnitude = pow((pick - 0.8) / 0.2, 5.0);
                float twinkle = 0.75 + 0.25 * sin(uEnvTime * (2.0 + 3.0 * jitter.z) + jitter.y * 40.0);
                float3 hue = lerp(float3(0.75, 0.85, 1.0), float3(1.0, 0.9, 0.75), jitter.z);
                return pick < 0.8 ? float3(0, 0, 0) : hue * (0.12 + 2.5 * magnitude) * twinkle * HacsSmooth(0.42, 0.12, apart);
            }

            // The moon by night, where the sun would be: its disc, lit on the side its phase says, its grey seas, and the earthshine on its dark part.
            float3 envSkyMoon(float3 dir)
            {
                float3 toward = normalize(uEnvSunDir);
                float3 right = normalize(cross(toward, float3(0.0, 1.0, 0.0)) + float3(1e-5, 0.0, 0.0));
                float3 up = cross(right, toward);
                float2 face = float2(dot(dir, right), dot(dir, up)) / uEnvMoon.y;
                float out2 = dot(face, face);
                float edge = HacsSmooth(1.0, 0.9, out2);
                float3 normal = float3(face, sqrt(max(1.0 - out2, 0.0)));
                float turn = 6.2831853 * uEnvMoon.x;
                float3 light = float3(sin(turn), 0.0, -cos(turn));
                float lit = HacsSmooth(-0.06, 0.08, dot(normal, light));
                float seas = 0.72 + 0.28 * HacsSmooth(0.35, 0.65, tex2Dlod(uEnvNoise, float4(face * 0.22 + float2(0.31, 0.77), 0, 0)).a);
                float3 moon = float3(1.0, 0.97, 0.9) * uEnvMoon.z * edge * (lit * seas + 0.015);
                return (dot(dir, toward) < 0.0 || out2 > 1.2) ? float3(0, 0, 0) : moon;
            }

            float uHacsDomeGain;
            // (next20, the showcase's weather finish: PlaceWeatherLook via ShowcaseDirector.SetSkyFinish; unset (0) in the page's own look: as it is)
            float4 uHacsSkyTint;    // rgb the dome's colour scaled; w 1 when set
            float4 uHacsNightHigh;  // rgb a night's zenith colour (linear); w the floor: the least light, a share of that colour's
            float uHacsNightDome;   // (12-25, the storm by night) by night the open sky's light and the haze's looked up through, times this (0, unset: as they are): no light stands behind a storm's cloud, its gaps are the darkest of the sky
            float4 uHacsNightLow;   // rgb its horizon colour; w 1: the night re-hued
            float4 uHacsSkyBreak;   // x the break round the sun (the cos of its edge off the sun; 0 none); z (live3) the deck's edges' softness (0: 1); w (live4) the deck's volume (0: flat)
            float4 uHacsDeckForm;   // (round 2) x the deck's lumps' scale; y their warp; z the relief's light; w the haze's share over it
            float4 uHacsSkyFlash;   // (12-25) xz the way to a lightning strike (unit), w its light in the cloud now (0: none)
            float4 uHacsSkyDeck;    // (round 2) x the storm deck's cover (0: the page's sheet); y its shade; z the break's light; w the torn edges' light
            float4 uHacsSkyHigh;    // (live10) rgb the dome's colour scaled overhead, toward the sun most (1: as it is), w the height (sine) it is reached by; w 0: unset
            float uHacsNightMost;   // (12-26, The Last Night) by night the most light the open sky and the haze may have (0, unset: no cap): seen, the sky behind a hole in the cloud toward the light stood white, the table's forward scatter kept by NightHue and clipped by the night's exposure
            float4 uHacsNightFall;  // (12-26, The Last Night: a burning town glows low, the sky overhead is near black) x the share of the night's cap kept overhead (0, unset: all); y the height (sine) it is reached by; z the share of the clouds' colour near the horizon taken from the night's low hue (smoke lit from below)
            float uHacsSkyGlareOff; // (12-25, The Last Night) the share of the night light's glare and of the clouds' lining toward it taken away (0, unset: all of it kept; 1: none): a closed, burnt night has no moon behind its cloud
            float4 uHacsSkySun;     // (live10) x the haze's share looked up through overhead (0: unset, the page's); y the height (sine) it is reached by; z the sun's disc and glare through the haze; w the glare's tightness
            float4 uHacsDeckCells;  // (live5) x the deck's billows (0: round 4's streaks); y their cells' size (times the deck's scale); z the sun's march through them; w their drift

            // (live6, PlaceWeatherLook.SkyMap: a photographed sky over the deck, an equirectangular HDR picture: the procedural deck read as marbled smoke, not cloud)
            sampler2D uHacsSkyMap;
            float4 uHacsSkyMap_TexelSize;
            float4 uHacsSkyMapA;    // x its share (0: none); y its turn (a share of a turn added to u: its sun put at ours); z its gain; w the elevation's warp (a power: its sun's height put at ours)
            float4 uHacsSkyMapB;    // x its contrast (a power on its light about y, the pivot); z its saturation; w its brightest (the sun is the Light's: the probe's ambient takes the sky)
            float4 uHacsSkyMapD;    // xy the clouds' drift over the ground (m/s, world x, z: the cookie's); z the layer's height (m); w the cross-fade's cycle (s)
            float4 uHacsSkyMapC;    // x its u's sign (1 or -1: the picture's east); y the break's glow added round the sun; z the haze's share over it high up; w the height (sine) by which that share is reached from the horizon's whole haze

            // (live6) The photographed sky the way w (world) looks, from above the horizon: its elevation warped so its sun's height is ours, its azimuth turned so its
            // sun is ours, graded (gain, contrast about the pivot, saturation). lod: the picture's level for the pixel's angle.
            float3 SkyMapTake(float3 w, float lod);
            // (live6) The picture drifting with the clouds' shadows: the way w met on a layer uHacsSkyMapD.z up, moved back along the drift, two takes half a cycle
            // apart cross-faded (each at most half a cycle's drift off its home) so the clouds go on drifting and the break stays round the sun.
            float3 SkyMapAt(float3 w, float lod)
            {
                float2 v = uHacsSkyMapD.xy;
                if (dot(v, v) < 1e-6 || uHacsSkyMapD.w <= 0.0) return SkyMapTake(w, lod);
                float cycle = uHacsSkyMapD.w, height = max(uHacsSkyMapD.z, 1.0);
                float a = frac(_Time.y / cycle), b = frac(a + 0.5);
                float h = max(w.y, 0.02);
                float2 p = w.xz / h * height;
                float2 pa = p - v * (a - 0.5) * cycle, pb = p - v * (b - 0.5) * cycle;
                // (each take alone for most of its time, the two crossed over a tenth of the cycle: a long even blend of two takes apart read as a double exposure)
                float wa = smoothstep(0.4, 0.6, 1.0 - abs(2.0 * a - 1.0));
                float3 ca = SkyMapTake(normalize(float3(pa.x, height, pa.y)), lod);
                float3 cb = SkyMapTake(normalize(float3(pb.x, height, pb.y)), lod);
                return lerp(cb, ca, wa);
            }

            float3 SkyMapTake(float3 w, float lod)
            {
                float az = atan2(w.x, w.z) * (1.0 / 6.2831853);
                float el = asin(saturate(w.y)) * (2.0 / 3.14159265);
                float src = pow(max(el, 1e-4), uHacsSkyMapA.w);
                float2 uv = float2(frac(az * uHacsSkyMapC.x + uHacsSkyMapA.y), 0.5 + 0.5 * src);
                float3 c = max(tex2Dlod(uHacsSkyMap, float4(uv, 0.0, lod)).rgb, 0.0) * uHacsSkyMapA.z;
                float l = max(dot(c, float3(0.2126, 0.7152, 0.0722)), 1e-5);
                float pivot = max(uHacsSkyMapB.y, 1e-4);
                float lc = pivot * pow(l / pivot, uHacsSkyMapB.x);
                lc = lc / (1.0 + lc / max(uHacsSkyMapB.w, 0.01));
                c *= lc / l;
                return lerp(lc.xxx, c, uHacsSkyMapB.z);
            }

            #define BREAK_CLOUD 1.0
            // (live5) A hash of a cell: two numbers in 0..1 (Dave Hoskins's, no sine: stable far from the origin).
            float2 DeckHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // (live5) Rounded puffs: the nearest of a cell's jittered points (Worley's F1), each a dome (1 at its heart, 0 where the next cell's begins), the
            // points drifting slowly round their cells so the billows boil.
            float DeckPuffs(float2 p, float t)
            {
                float2 i = floor(p), f = frac(p);
                float d = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 h = DeckHash(i + o);
                    h = 0.5 + 0.4 * sin(t * (0.6 + h.yx) + 6.2831 * h);
                    float2 r = o + h - f;
                    d = min(d, dot(r, r));
                }
                return sqrt(saturate(1.0 - d * 2.0));
            }

            // (live5) The deck's billows: two sizes of puffs, the smaller faded where it would be under two pixels (toward the horizon), over the deck's broad
            // masses (n): the masses say where the cloud is, the puffs give its edges and its underside round lumps in place of the noise's streaks.
            float DeckBillow(float2 q, float n, float sc, float cs, float px)
            {
                float t = uEnvTime * uHacsDeckCells.w;
                float2 drift = float2(t, t * 0.37) * 0.05;
                float fadeA = saturate(1.6 - px * cs * 2.0);
                float fadeB = saturate(1.6 - px * cs * 2.3 * 2.0);
                float a = lerp(0.6, DeckPuffs(q * cs + drift, t), fadeA);
                float b = lerp(0.6, DeckPuffs(q * cs * 2.3 + float2(3.7, 1.3) + drift * 1.6, t * 1.4), fadeB);
                float mass = HacsNoiseSheet(q, sc, float2(0.41, 0.27)).r;
                float billowed = saturate(0.5 + 2.4 * (mass * 0.5 + a * 0.32 + b * 0.18 - 0.55));
                return lerp(n, billowed, saturate(uHacsDeckCells.x));
            }

            // A night's dome re-hued: its light kept, its colour the blue hour's from the horizon up, never under the floor.
            float NightFall(float3 dir)
            {
                return uHacsNightFall.x > 0.0 ? lerp(1.0, uHacsNightFall.x, smoothstep(0.0, max(uHacsNightFall.y, 0.05), dir.y)) : 1.0;
            }

            float3 NightHue(float3 colour, float3 dir)
            {
                if (uHacsNightLow.w < 0.5) return colour;
                const float3 luma = float3(0.2126, 0.7152, 0.0722);
                float3 hue = lerp(uHacsNightLow.rgb, uHacsNightHigh.rgb, saturate(sqrt(saturate(dir.y)) * 1.4));
                float light = max(dot(hue, luma), 1e-5);
                float kept = dot(colour, luma);
                if (uHacsNightMost > 0.0) kept = min(kept, uHacsNightMost * NightFall(dir));
                return hue * max(kept / light, uHacsNightHigh.w);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(HacsDirJs(i.dir));
                float3 eye = HacsJs(_WorldSpaceCameraPos);
                float3 colour = NightHue(envSky(dir), dir);
                float toSun = dot(dir, uEnvSunDir);
                float up = max(dir.y, 0.0);
                float3 sunTint = uEnvSunColour / max(max(uEnvSunColour.r, uEnvSunColour.g), max(uEnvSunColour.b, 0.05));
                float sunPower = clamp(max(uEnvSunColour.r, uEnvSunColour.g), 0.0, 1.2);
                float above = step(0.0, dir.y) * step(1e-6, dir.y);
                // (live6: the photographed sky's level for this pixel's angle, out of any branch: one texel of the picture is a turn over its width)
                float3 wdir = normalize(i.dir);
                float mapLod = max(0.0, log2(max(length(ddx(wdir)), length(ddy(wdir))) * uHacsSkyMap_TexelSize.z / 6.2831853));

                // The clouds have depth: the sheet is met at its base and again at levels above it, where a cloud is narrower and in the sun.
                float density = 0.0;
                float3 cloud = float3(0, 0, 0);
                [unroll(3)] for (int level = (int)HACS_CLOUD_LEVELS - 1; level >= 0; level--)
                {
                    float4 layer = envSkyCloud(dir, eye, float(level) / (HACS_CLOUD_LEVELS - 1.0));
                    cloud = lerp(cloud, layer.rgb, layer.a);
                    density = lerp(density, 1.0, layer.a);
                }
                // (round 2, PlaceWeatherLook.Deck: the storm's own deck over the page's sheet: a near-solid layer of heavy cloud in four octaves, dark in its thick
                // cores and paler at its thin parts, torn open round the sun (the break, uHacsSkyBreak.x its edge) where only the thick cores stay, their thin
                // edges lit bright by the sun behind them (the silver linings bloom catches), the sky through the gap bright toward the sun)
                float deckVeil = 0.0;
                if (uHacsSkyDeck.x > 0.0 && dir.y > 0.0)
                {
                    float2 p = (eye.xz + dir.xz / (dir.y + 0.05) * uEnvCloud.w) * uEnvCloud.z - uEnvCloudTravel;
                    gHacsGradX = ddx(p);
                    gHacsGradY = ddy(p);
                    float2 warp = float2(HacsNoiseSheet(p, 0.11, float2(0.13, 0.71)).r, HacsNoiseSheet(p, 0.11, float2(0.57, 0.29)).g) - 0.5;
                    float2 q = p + warp * uHacsDeckForm.y;
                    float sc = uHacsDeckForm.x;
                    #define HACS_DECK(at) saturate(0.5 + 2.2 * (HacsNoiseSheet(at, sc, float2(0.41, 0.27)).r * 0.5 + HacsNoiseSheet(at, sc * 2.3, float2(0.77, 0.05)).a * 0.3 \
                        + HacsNoiseSheet(at, sc * 5.1, float2(0.29, 0.93)).b * 0.2 - 0.5))
                    float cs = sc * max(uHacsDeckCells.y, 0.01);
                    float px = max(length(gHacsGradX), length(gHacsGradY));
                    #define HACS_DECKN(at) (uHacsDeckCells.x > 0.0 ? DeckBillow(at, HACS_DECK(at), sc, cs, px) : HACS_DECK(at))
                    float n = HACS_DECKN(q);
                    // (the deck's relief: denser toward the sun is a shadowed side, thinner a lit one)
                    float2 sunward = normalize(uEnvSunDir.xz + float2(1e-4, 0.0)) * (0.25 / sc);
                    float n2 = HACS_DECKN(q + sunward);
                    float edge = uHacsSkyBreak.x > 0.0 ? uHacsSkyBreak.x : 2.0;
                    float torn = HacsSmooth(edge, lerp(edge, 1.0, 0.5), toSun + (n - 0.5) * 0.3 * (1.0 - edge));
                    float thresh = lerp(0.5 - uHacsSkyDeck.x * 0.3, 0.55, torn);
                    float soft = uHacsSkyBreak.z > 0.0 ? uHacsSkyBreak.z : 1.0;
                    float cover = HacsSmooth(thresh - 0.18 * soft, thresh + 0.2 * soft, n);
                    float thick = saturate((n - thresh) * 3.0);
                    float glow = pow(saturate(toSun * 0.5 + 0.5), 6.0);
                    float relief = saturate(0.5 + (n - n2) * uHacsDeckForm.z);
                    float billow = HacsNoiseSheet(q, sc * 9.0, float2(0.17, 0.59)).a;
                    float3 deck = uEnvCloudDark * uHacsSkyDeck.y * lerp(1.2, 0.5, thick) * lerp(0.6, 1.5, relief) * lerp(0.7, 1.25, billow);
                    deck = lerp(deck, uEnvCloudLit, glow * 0.3 * (1.0 - thick));
                    float thin = cover * (1.0 - saturate((n - thresh) * 4.0));
                    float3 silver = lerp(sunTint, float3(1.0, 1.0, 1.0), 0.6);
                    deck += silver * sunPower * uHacsSkyDeck.w * (thin * (glow * 0.3 + torn) + relief * relief * torn * 0.3);
                    // (the gaps away from the break a cooler, darker sky (uHacsSkyBreak.y its light), the break's the brighter)
                    // (a higher, thinner veil behind the deck, at its own scale: the gaps away from the break show grey layered cloud, not bright sky cut-outs)
                    float nv = HACS_DECK(p * 0.6 + float2(13.1, 7.7));
                    float veil = HacsSmooth(0.2, 0.6, nv) * (1.0 - torn * 0.8);
                    deckVeil = veil;
                    float3 veilColour = uEnvCloudDark * uHacsSkyDeck.y * 1.7 + silver * sunPower * uHacsSkyDeck.w * glow * 0.15;
                    colour *= lerp(uHacsSkyBreak.y * float3(0.9, 0.97, 1.08), uHacsSkyDeck.z, torn * (0.3 + 0.7 * glow));
                    colour = lerp(colour, veilColour, veil);
                    // (live4, uHacsSkyBreak.w the deck's volume (0: round 3's): the clouds were flat cut-outs. The deck as a lumpy base seen from under it: its
                    // fine billows eat the thin parts (soft, torn edges), each lump shaded by its slope against the sun (the side toward the sun lit, the far
                    // side and the thick hearts grey), the rims toward the sun bright; a lower, darker layer of scud at its own height drifting faster under it
                    // (the layers' parallax); the whole sky darker toward the top of the frame, away from the break)
                    float vol = uHacsSkyBreak.w;
                    if (vol > 0.0)
                    {
                        float fine = HacsNoiseSheet(q, sc * 13.0, float2(0.63, 0.31)).g;
                        float ne = n + (fine - 0.5) * 0.24 * vol * (1.0 - thick) * (1.0 - 0.7 * saturate(uHacsDeckCells.x));
                        cover = HacsSmooth(thresh - 0.2 * soft, thresh + 0.24 * soft, ne);
                        float e = 0.18 / sc;
                        float2 toSunXZ = normalize(uEnvSunDir.xz + float2(1e-4, 0.0));
                        float facing;
                        if (uHacsDeckCells.z > 0.0)
                        {
                            // (live5) the sun's light marched a few steps up through the billows toward it: a puff's sunward side and the thin rims round the
                            // break lit, its far side and the deck's hearts in its own shade (Beer's law over the depth met on the way)
                            float od = saturate(ne - thresh) * 0.5;
                            float stepLen = 0.35 / cs;
                            [unroll] for (int k = 1; k <= 3; k++) od += saturate(HACS_DECKN(q + toSunXZ * stepLen * k) - thresh) * (k == 3 ? 1.5 : 1.0);
                            facing = exp(-od * uHacsDeckCells.z * 4.0);
                        }
                        else
                        {
                            float2 slope = float2(HACS_DECK(q + float2(e, 0.0)) - n, HACS_DECK(q + float2(0.0, e)) - n);
                            facing = saturate(0.5 - dot(slope, toSunXZ) * 9.0);
                        }
                        float under = lerp(1.25, 0.42, pow(saturate((ne - thresh) * 2.6), 0.7));
                        float3 grey = uEnvCloudDark * uHacsSkyDeck.y * under * lerp(0.75, 1.35, facing) * lerp(0.8, 1.15, billow);
                        float rim = saturate(1.0 - (ne - thresh) * 7.0) * cover;
                        float3 lit = silver * sunPower * uHacsSkyDeck.w * (rim * (0.12 + 0.9 * glow + 0.5 * torn) * facing);
                        if (uHacsDeckCells.x > 0.0)
                        {
                            // (live5) the billows' own light: a lump's depth over a wider range (thin parts a pale grey, thick hearts slate), its sunward
                            // side lit by the march, a silver of the sun through the thin parts toward the break
                            float tk = HacsSmooth(thresh - 0.05, thresh + 0.6, ne);
                            float underB = lerp(1.7, 0.36, tk);
                            float3 greyB = uEnvCloudDark * uHacsSkyDeck.y * underB * lerp(0.6, 1.45, facing);
                            float3 litB = silver * sunPower * uHacsSkyDeck.w * facing * (1.0 - tk) * (0.06 + 1.1 * glow + 0.4 * torn) + lit * 0.5;
                            float kb = saturate(uHacsDeckCells.x);
                            grey = lerp(grey, greyB, kb); lit = lerp(lit, litB, kb);
                            // (in the break the billows stay, sunlit cumulus: white where they face the sun and thin, a soft grey under their hearts, the
                            // bright sky between them, where the break had stood as one flat cream blot)
                            float inBreak = saturate(torn * 1.6) * kb * BREAK_CLOUD;
                            cover = max(cover, inBreak * HacsSmooth(0.35, 0.6, ne));
                            float3 bright = silver * sunPower * uHacsSkyDeck.w * (0.3 + 0.8 * facing) * lerp(1.05, 0.5, tk) + uEnvCloudDark * uHacsSkyDeck.y * 0.6;
                            grey = lerp(grey, bright, inBreak * 0.9);
                            lit *= 1.0 - inBreak * 0.6;
                        }
                        deck = lerp(deck, grey + lit + uEnvCloudLit * glow * 0.25 * (1.0 - thick), vol);
                        // the scud: lower (its plane at 0.55 of the deck's), smaller, faster, darker; its tops lit toward the sun
                        float2 p2 = (eye.xz + dir.xz / (dir.y + 0.05) * uEnvCloud.w * 0.55) * uEnvCloud.z - uEnvCloudTravel * 1.7;
                        float s2 = HACS_DECK(p2 * 1.8 + float2(5.3, 2.1) + warp * 0.6);
                        float c2 = HacsSmooth(0.62, 0.8, s2 + (fine - 0.5) * 0.1) * (1.0 - torn * 0.6) * vol;
                        float3 scud = uEnvCloudDark * uHacsSkyDeck.y * lerp(0.95, 0.55, saturate((s2 - 0.62) * 4.0)) + silver * sunPower * uHacsSkyDeck.w * glow * 0.35 * (1.0 - saturate((s2 - 0.62) * 6.0));
                        deck = lerp(deck, scud, c2 * cover);
                        float3 below = lerp(colour, scud, c2);
                        colour = below;
                        cover = max(cover, c2);
                        // darker toward the top of the frame, away from the sun's break
                        float zenith = 1.0 - 0.45 * vol * HacsSmooth(0.12, 0.75, dir.y) * (1.0 - glow * 0.8);
                        deck *= zenith; colour *= zenith;
                    }
                    // (12-25, the storm: lightning in the cloud. uHacsSkyFlash.xz the way to the strike, w its light now: the deck lit from within, most toward the
                    // strike and where it is thin, its thick bellies staying dark against it; the sky in the rents a little)
                    if (uHacsSkyFlash.w > 0.0)
                    {
                        // (seen 12-25: with the thin parts taking nearly all of it the flash was a few white scraps on a dark deck. The whole deck takes it from within,
                        // brightest in one place low toward the strike and falling off across the sky, its thick bellies half as light: the relief dark against it)
                        float toward = pow(saturate(dot(normalize(dir.xz + float2(1e-4, 0.0)), uHacsSkyFlash.xz) * 0.5 + 0.5), 3.0);
                        float low = 1.0 - 0.55 * HacsSmooth(0.15, 0.9, dir.y);
                        float3 flash = float3(0.82, 0.88, 1.0) * uHacsSkyFlash.w * (0.1 + 0.9 * toward * low);
                        deck += flash * lerp(0.75, 0.38, thick);
                        colour += flash * 0.35;
                    }
                    cloud = deck;
                    density = cover;
                }
                else                 // (next20: the storm's break round the sun: the deck torn open there, its ragged edge by the sheet's own lumps, the torn edges lit bright)
                if (uHacsSkyBreak.x > 0.0 && dir.y > 0.0)
                {
                    float rag = HacsNoiseSheet((eye.xz + dir.xz / (dir.y + 0.05) * uEnvCloud.w) * uEnvCloud.z, 0.7, float2(0.21, 0.64)).a;
                    float open = HacsSmooth(uHacsSkyBreak.x, lerp(uHacsSkyBreak.x, 1.0, 0.45), toSun + (rag - 0.5) * (1.0 - uHacsSkyBreak.x) * 1.2);
                    float rim = open * (1.0 - open) * 4.0;
                    cloud += sunTint * sunPower * rim * density * 1.6;
                    density *= 1.0 - open;
                }
                // (live6: the photographed sky over the deck, where the finish gives one: its clouds the cloud, the haze and the horizon still ours)
                if (uHacsSkyMapA.x > 0.0 && dir.y > 0.0)
                {
                    float3 m = SkyMapAt(normalize(i.dir), mapLod);
                    float3 silverM = lerp(sunTint, float3(1.0, 1.0, 1.0), 0.6);
                    m += silverM * sunPower * uHacsSkyMapC.y * pow(saturate(toSun), 12.0);
                    cloud = lerp(cloud, m, uHacsSkyMapA.x);
                    density = lerp(density, 1.0, uHacsSkyMapA.x);
                    deckVeil = max(deckVeil, uHacsSkyMapA.x);
                }
                float lining = pow(max(toSun, 0.0), 24.0) * (1.0 - density * 0.7);
                cloud += sunTint * sunPower * lining * 0.9 * (1.0 - uHacsSkyGlareOff * step(0.5, uEnvNight.w));
                // (live6: the photographed sky reaches down to the horizon, its own haze there: the page's sheet's fade had left a band of bare dome over the land)
                density *= lerp(HacsSmooth(0.0, HACS_CLOUD_HORIZON_FADE, up), HacsSmooth(0.0, 0.01, up), saturate(uHacsSkyMapA.x)) * above;

                // The sun: its disc and the glare round it, behind the cloud.
                float disc = HacsSmooth(cos(HACS_DISC_RADIUS * 1.25), cos(HACS_DISC_RADIUS), toSun);
                float glare = HACS_GLOW_GAIN * pow(max(toSun, 0.0), 900.0) + 0.12 * pow(max(toSun, 0.0), 90.0) + uEnvGlare.x * pow(max(toSun, 0.0), uEnvGlare.y);
                glare *= 1.0 - uHacsSkyGlareOff * step(0.5, uEnvNight.w);
                float3 sun = sunTint * sunPower * (disc * HACS_DISC_GAIN * (1.0 - uEnvMirrorShot) * (1.0 - uEnvNight.w) + glare);
                // (12-25, seen: the stars shone through the storm's deck. Under a deck the moon and the stars only where it is open, and not through its veil)
                float open_ = uHacsSkyDeck.x > 0.0 ? pow(1.0 - saturate(max(density, deckVeil)), 4.0) : 1.0;
                if (uEnvNight.w > 0.5) sun += (envSkyMoon(dir) + envSkyStars(dir) * uEnvMoon.w) * (1.0 - uEnvMirrorShot) * open_;
                colour += sun * (1.0 - density) * step(0.0, dir.y + 0.01);
                // (and what the glare, the moon and the stars add to it under the same cap, its hue kept)
                if (uEnvNight.w > 0.5 && uHacsNightMost > 0.0) colour *= min(1.0, uHacsNightMost * NightFall(dir) / max(dot(colour, float3(0.2126, 0.7152, 0.0722)), 1e-5));
                if (uEnvNight.w > 0.5 && uHacsNightFall.x > 0.0)
                {
                    // (the cloud with it: darker overhead, though less than the open sky, and near the horizon in the night's low hue, its own light kept)
                    float low = 1.0 - smoothstep(0.0, max(uHacsNightFall.y, 0.05), dir.y);
                    float cloudLight = dot(cloud, float3(0.2126, 0.7152, 0.0722));
                    float3 lowHue = uHacsNightLow.rgb / max(dot(uHacsNightLow.rgb, float3(0.2126, 0.7152, 0.0722)), 1e-5);
                    cloud = lerp(cloud, lowHue * cloudLight, saturate(uHacsNightFall.z) * low);
                    cloud *= lerp(NightFall(dir), 1.0, 0.3);
                }
                if (uEnvNight.w > 0.5 && uHacsNightDome > 0.0) colour *= uHacsNightDome;
                colour = lerp(colour, cloud, density);

                // The ground haze looked up through: all of it along the horizon, little of it overhead.
                float column = uEnvRayleigh.a / uEnvHaze.w * exp(-max(eye.y, 0.0) * uEnvHaze.w) / max(dir.y, 0.004);
                float share = uEnvShade.w;
                if (share < 0.0 && dir.y > 0.0)
                {
                    float gone = 1.0 - exp(-column);
                    float rise = max(dir.y, 0.004) * uEnvHaze.w;
                    share = 0.0;
                    [unroll(4)] for (int k = 0; k < 4; k++)
                    {
                        float depth = -log(1.0 - (float(k) + 0.5) * 0.25 * gone);
                        float3 point_ = eye + dir * (-log(max(1.0 - depth / column, 1e-4)) / rise);
                        share += point_.y < uEnvCloud.w ? envAirSun(point_) * 0.25 : 0.25;
                    }
                }
                // (round 2: the storm's deck seen through less of the haze, uHacsDeckForm.w its share: the haze looked up through had washed the deck to a cream veil)
                float seen = uHacsSkyDeck.x > 0.0 ? lerp(1.0, uHacsDeckForm.w, max(density, deckVeil * 0.85)) : 1.0;
                // (live6: over the photographed sky the haze whole at the horizon, where it meets the land's, and thin above: the deck's quarter blurred the picture's clouds to a smear)
                if (uHacsSkyMapA.x > 0.0) seen = lerp(seen, lerp(1.0, uHacsSkyMapC.z, HacsSmooth(0.0, max(uHacsSkyMapC.w, 1e-3), dir.y)), uHacsSkyMapA.x);
                // (live10: the sky overhead toward the sun cooled: the dust's cream glare spread over the whole dome toward a low sun, where the reference's goes
                // pale blue a few tens of degrees off it)
                if (uHacsSkyHigh.w > 0.0 && dir.y > 0.0)
                    colour *= lerp(float3(1.0, 1.0, 1.0), uHacsSkyHigh.rgb, HacsSmooth(0.0, uHacsSkyHigh.w, dir.y) * (1.0 - pow(max(toSun, 0.0), 24.0)));
                // (live10: a clear day's haze thinner overhead, the sky blue above a milky horizon)
                // (toward the sun most: away from it the sky stood a deep blue where the reference's sun-behind sky is a pale washed one)
                if (uHacsSkySun.x > 0.0) seen *= lerp(1.0, uHacsSkySun.x, HacsSmooth(0.0, max(uHacsSkySun.y, 1e-3), dir.y) * saturate(0.5 + 0.5 * toSun));
                float clearSight = dir.y > 0.0 ? exp(-column * seen) : 0.0;
                float3 hazeLight = NightHue(envAirlightIn(dir, max(share, 0.0)), dir);
                if (uEnvNight.w > 0.5 && uHacsNightDome > 0.0) hazeLight *= uHacsNightDome;
                colour = lerp(hazeLight, colour, clearSight);
                // (live10: the sun's disc and its glare seen through the haze, which had swallowed them: the steppe facing its sun showed no sun)
                if (uHacsSkySun.z > 0.0 && uEnvNight.w < 0.5)
                {
                    float halo = pow(max(toSun, 0.0), max(uHacsSkySun.w, 1.0));
                    // (a blown core a few degrees across, as a lens sees a low sun through dust, over a soft glare round it)
                    float core = HacsSmooth(0.55, 0.9, halo);
                    float wide = pow(max(toSun, 0.0), max(uHacsSkySun.w * 0.04, 1.0));
                    colour += sunTint * sunPower * uHacsSkySun.z * (disc * HACS_DISC_GAIN + core * 4.0 + halo * 1.5 + wide * 0.2) * (1.0 - density) * (1.0 - clearSight) * step(0.0, dir.y + 0.01);
                }

                // A grain of half a display step: the table is 8 bits and a clear sky would band without it.
                float dither = frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                colour += dither * HACS_SKY_DITHER;
                // (the showcase's balanced open air: the page's sky in the director's light, ShowcaseDirector's dome gain; unset (0) in the page's own look: as it is)
                colour *= uHacsDomeGain > 0.0 ? uHacsDomeGain : 1.0;
                if (uHacsSkyTint.w > 0.5) colour *= uHacsSkyTint.rgb;
                return float4(colour, 1.0);
            }
            ENDCG
        }
    }
}
