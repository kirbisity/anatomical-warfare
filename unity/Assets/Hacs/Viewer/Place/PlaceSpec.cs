using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The light a place has once the JS has set it: render.js PLACE_LIGHT's row (lightPlace, :404-429) and, for a place with weather of its own
    /// (PLACE_WEATHER: the field's driven overcast), what applyWeather (:461-) makes of it: the fog, the fog's colour (the background), the sun and the
    /// painted sky's opacity. Colours are 0xRRGGBB. The golden checks every number against the source's own table.
    /// </summary>
    public sealed class PlaceLight
    {
        public int Background, Key, Rim;
        public double FogNear, FogFar, KeyIntensity, Sun, Hemi, SkyOpacity, Far;
        /// <summary>The key spot casts shadows only where there is no sun (lightPlace: <c>key.castShadow = !light.sun</c>).</summary>
        public bool KeyCasts;
    }

    /// <summary>The light rig createScene builds (render.js :129-148), the places' own colours and strengths laid over it by lightPlace. JS axes.</summary>
    public static class PlaceRig
    {
        public const int HemiSky = 0xb8c6e0, HemiGround = 0x3a2e24;
        public const double HemiIntensity = 0.62;
        public static readonly double[] KeyPosition = { 0.8, 7.5, 1.2 };
        public const double KeyDistance = 20, KeyAngle = 0.62, KeyPenumbra = 0.45, KeyDecay = 1.2;
        public const int RimColour = 0x6f8cff;
        public const double RimIntensity = 0.35;
        public static readonly double[] RimPosition = { -4, 3, -5 };
        public const int SunColour = 0xfff0d6;
        public static readonly double[] SunPosition = { 6, 11, 4 };
    }

    /// <summary>The ring's pieces (render.js buildRing): kind 0 box, 1 cylinder, 2 flat disc, 3 flat plane; in the JS world's axes.</summary>
    public struct RingPart
    {
        public int Kind;
        public double Px, Py, Pz, Sx, Sy, Sz, Radius, Ax, Ay, Az;
        public int Colour;
        public double Metal;
    }

    /// <summary>One post of the field's rail (props/rural.js ruralFieldRail) and one stick (a rail's half).</summary>
    public struct RailPost { public double X, Z, Yaw, TiltX, TiltZ, Grey; }

    public struct RailStick { public double Ax, Ay, Az, Bx, By, Bz, Roll, Grey; }

    /// <summary>
    /// What the JS page draws in a place of the pilot fights, from the numbers of render.js (the classic look's own builders: buildRing, buildField,
    /// buildOpenPlain; scenery.js's `current`). Pure data and arithmetic, no Unity types: Tests/PlaceTests checks it against golden/arena.mjs, which
    /// reads the same tables out of the source's text. The JS world's axes throughout (the viewer mirrors z).
    /// </summary>
    public sealed class PlaceSpec
    {
        public const string Ring = "ring", Field = "field", Sarhu = "sarhu", Sengoku = "sengoku", Colosseum = "colosseum";
        /// <summary>WORLD.ringHalf (physics/config.js): the ring's floor; the page's ring is built 0.2 m wider.</summary>
        public const double RingHalf = 2.85;
        /// <summary>The seed the far hills' radii and heights are drawn from (the JS draws them with Math.random: unseeded).</summary>
        public const uint HillSeed = 1;

        public string Place;
        public double HalfX, HalfZ;
        public PlaceLight Light;

        // the painted ground (render.js buildField :989-1002, buildOpenPlain :1156-1171): base colour, the speckle's low and high per channel, strokes, repeat
        public int GroundBase;
        public int[] Speckle;
        public int Strokes, Repeat;
        public double PlaneX, PlaneZ;
        // the field's hoof-churned track: a translucent plane (0 when none)
        public double TrackX, TrackZ;
        public const int TrackColour = 0x7a6a48;
        public const double TrackOpacity = 0.35;

        // the far hills (flattened half spheres): colour, how many and where
        public int HillColour;
        public double[] Hills = Array.Empty<double>();

        // grass tufts and stones about the field (render.js fieldLitter, :971-982)
        public uint LitterSeed;
        public int Tufts, Stones, TuftColour, StoneColour;
        public double LitterHalfX, LitterHalfZ;

        // props/plains.js plainsRidge (Sarhu), and the field's rail
        // the Colosseum (slice C1; render.js buildColosseum, props/arenasize.js COLOSSEUM): the sand is an oval inside the podium wall, the half-axes below (0: no oval), painted on
        // a sheet repeated RepeatZ times the short way (0: Repeat both ways); the podium's height, the rows of the cavea, each `OvalStep` of the oval deep and `OvalRise` m high
        public double OvalX, OvalZ, PodiumHeight, OvalStep, OvalRise;
        public int RepeatZ, OvalTiers;
        public bool HasRidge, HasRail, HasCamps;        public double RidgeSx, RidgeSy, RidgeSz, RidgePx, RidgePy, RidgePz;
        public int RidgeColour;

        /// <summary>The place's spec for the floor <paramref name="halfX"/> by <paramref name="halfZ"/> (null for a place this does not draw).</summary>
        public static PlaceSpec Of(string place, double halfX, double halfZ)
        {
            switch (place)
            {
                case Ring:
                    return new PlaceSpec { Place = place, HalfX = halfX, HalfZ = halfZ, Light = LightOf(Ring) };
                case Field:
                {
                    var s = new PlaceSpec
                    {
                        Place = place, HalfX = halfX, HalfZ = halfZ, Light = LightOf(Field),
                        GroundBase = 0x6a8a40, Speckle = new[] { 70, 140, 100, 170, 35, 65 }, Strokes = 22000, Repeat = 8,
                        PlaneX = 140 + 2 * halfX, PlaneZ = 140 + 2 * halfZ,
                        TrackX = halfX * 1.7, TrackZ = halfZ * 0.9,
                        HillColour = 0x6d8a45,
                        LitterSeed = 59, Tufts = 1400, Stones = 90, TuftColour = 0x5e7a3a, StoneColour = 0x6e6a62,
                        LitterHalfX = halfX + 12, LitterHalfZ = halfZ + 10,
                        // (the owner, 2026-12-18: no fence round a battlefield; the field's floor is marked by natural edges, Env/Plants/NaturalEdges, planted with its trees)
                        HasRail = false,
                    };
                    s.Hills = FieldHills(halfX, halfZ, new ScatterRandom(HillSeed));
                    return s;
                }
                case Sarhu:
                {
                    // OPEN_PLAINS.sarhu, built for the floor it is fought on: everything stands that much further out past the place's own 30 by 20
                    double outX = Math.Max(0, halfX - 30), outZ = Math.Max(0, halfZ - 20);
                    var s = new PlaceSpec
                    {
                        Place = place, HalfX = halfX, HalfZ = halfZ, Light = LightOf(Sarhu),
                        GroundBase = 0x8a7e52, Speckle = new[] { 100, 150, 95, 140, 60, 95 }, Strokes = 20000, Repeat = 8,
                        PlaneX = 150 + 2 * outX, PlaneZ = 150 + 2 * outZ,
                        HillColour = 0x5e6a44,
                        LitterSeed = (uint)("sarhu".Length * 7 + 3), Tufts = 800, Stones = 120, TuftColour = 0x9a8a5a, StoneColour = 0x6e6a60,
                        LitterHalfX = 55 + outX, LitterHalfZ = 45 + outZ,
                        HasRidge = true, RidgeColour = 0x7a8a48,
                        RidgeSx = halfX * 1.6 + 40, RidgeSy = 9, RidgeSz = 30, RidgePx = 0, RidgePy = -0.3, RidgePz = -(halfZ + 26 + 30 * 0.3),
                    };
                    s.Hills = PlainHills(10, 16, 26, 0.18, 0.36, 62, 58, outX, outZ, new ScatterRandom(HillSeed));
                    return s;
                }
                case Sengoku:
                {
                    // render.js buildSengoku: on a floor wider than its own 11 by 7 m everything stands that much further out. In the official look the land and its wood
                    // stand for the painted ground, the cone mountains and the pines (the page's scenery tags stand down for the open air); the camps (props/rural.js) stay.
                    double outX = Math.Max(0, halfX - 11), outZ = Math.Max(0, halfZ - 7);
                    return new PlaceSpec
                    {
                        Place = place, HalfX = halfX, HalfZ = halfZ, Light = LightOf(Sengoku),
                        GroundBase = 0x7d8a4a, Speckle = new[] { 110, 180, 120, 180, 50, 80 }, Strokes = 20000, Repeat = 5,
                        PlaneX = 110 + 2 * outX, PlaneZ = 110 + 2 * outZ,
                        HasCamps = true,
                    };
                }
                case Colosseum:
                    // render.js buildColosseum (:822): the sand '#c9a675' speckled 9000 times (150 + 80 r, 120 + 70 g, 80 + 50 b), raked lines over it, repeated 6 by 4 on an oval of
                    // COLOSSEUM.rx by rz (22 by 13 m, whatever the fought floor); the ground beyond, under the stands, 120 m square of 0xb9a07a; the stone is props/arena.js
                    // arenaColosseum (podium 3.2 m, 22 rows of 0.04 of the oval by 0.62 m). Not drawn by the parity look yet (Drawn): the showcase stands its own (Showcase/Colosseum).
                    return new PlaceSpec
                    {
                        Place = place, HalfX = halfX, HalfZ = halfZ, Light = LightOf(Colosseum),
                        GroundBase = 0xc9a675, Speckle = new[] { 150, 230, 120, 190, 80, 130 }, Strokes = 9000, Repeat = 6, RepeatZ = 4,
                        PlaneX = 120, PlaneZ = 120,
                        HillColour = 0xb9a07a,
                        OvalX = 22, OvalZ = 13, PodiumHeight = 3.2, OvalTiers = 22, OvalStep = 0.04, OvalRise = 0.62,
                    };
                default:
                    return null;
            }
        }

        /// <summary>Whether this port draws the place as the page does (the others are drawn from the replay's features).</summary>
        public static bool Drawn(string place) => place == Ring || place == Field || place == Sarhu || place == Sengoku;

        // ---- the light (render.js PLACE_LIGHT :546-601, PLACE_WEATHER :448)

        public static PlaceLight LightOf(string place)
        {
            switch (place)
            {
                case Ring:
                    return new PlaceLight { Background = 0x0b0d14, FogNear = 9, FogFar = 22, Key = 0xfff2e0, KeyIntensity = 1.2, Rim = 0x6f8cff, Sun = 0, Hemi = 0.62, KeyCasts = true, Far = 60, SkyOpacity = 1 };
                case Field:
                {
                    // PLACE_LIGHT.field, then its weather { fog: [34, 130], colour: 0x8c969d, sky: 0.7, sun: 0.6 } (applyWeather)
                    const double mist = 0.7;
                    return new PlaceLight { Background = 0x8c969d, FogNear = 34, FogFar = 130, Key = 0xdce4ea, KeyIntensity = 0.2, Rim = 0xb4c0cc, Sun = 0.55 * 0.6, Hemi = 0.74, KeyCasts = false, Far = 130 + 2, SkyOpacity = 1 - 0.8 * mist };
                }
                case Sarhu:
                    return new PlaceLight { Background = 0xa8b0b4, FogNear = 30, FogFar = 120, Key = 0xe4ecf2, KeyIntensity = 0.18, Rim = 0xbcc8d4, Sun = 0.65, Hemi = 0.72, KeyCasts = false, Far = 60, SkyOpacity = 1 };
                case Sengoku:
                    // PLACE_LIGHT.sengoku (render.js :555): the autumn morning's own, the hemisphere at the rig's default 0.62
                    return new PlaceLight { Background = 0xc8dcee, FogNear = 35, FogFar = 120, Key = 0xfff4e0, KeyIntensity = 0.1, Rim = 0xd6e6ff, Sun = 1.1, Hemi = 0.62, KeyCasts = false, Far = 60, SkyOpacity = 1 };
                case Colosseum:
                    // PLACE_LIGHT.colosseum (render.js :550): the sun 0.85, no weather of the classic look's own (the dust is the open air's: env/config.js PLACE_ENV.colosseum)
                    return new PlaceLight { Background = 0x9cc4e8, FogNear = 30, FogFar = 90, Key = 0xfff4e0, KeyIntensity = 0.2, Rim = 0xbcd4ff, Sun = 0.85, Hemi = 0.62, KeyCasts = false, Far = 60, SkyOpacity = 1 };
                default:
                    return null;
            }
        }

        // ---- the hills

        /// <summary>buildOpenPlain's hills (:1172-1181): [x, y, z, radius, scaleY] each. The radius and height are random in the JS (Math.random), here from one seeded generator.</summary>
        public static double[] PlainHills(int count, double r0, double r1, double h0, double h1, double d0, double d1, double outX, double outZ, ScatterRandom random)
        {
            var spots = new double[count * 5];
            for (int index = 0; index < count; index++)
            {
                double angle = (index + 0.5) / count * Math.PI * 2;
                double radius = r0 + random.Next() * (r1 - r0);
                double scaleY = h0 + random.Next() * (h1 - h0);
                Set(spots, index, JsMath.Cos(angle) * (d0 + outX), -0.5, JsMath.Sin(angle) * (d1 + outZ), radius, scaleY);
            }
            return spots;
        }

        /// <summary>buildField's twelve hills (:1018-1025).</summary>
        public static double[] FieldHills(double halfX, double halfZ, ScatterRandom random)
        {
            var spots = new double[12 * 5];
            for (int index = 0; index < 12; index++)
            {
                double angle = index / 12.0 * Math.PI * 2;
                double radius = 12 + random.Next() * 8;
                double scaleY = 0.22 + random.Next() * 0.18;
                Set(spots, index, JsMath.Cos(angle) * (halfX + 22), -0.5, JsMath.Sin(angle) * (halfZ + 30), radius, scaleY);
            }
            return spots;
        }

        private static void Set(double[] spots, int index, double x, double y, double z, double radius, double scaleY)
        {
            int k = index * 5;
            spots[k] = x; spots[k + 1] = y; spots[k + 2] = z; spots[k + 3] = radius; spots[k + 4] = scaleY;
        }
    }
}
