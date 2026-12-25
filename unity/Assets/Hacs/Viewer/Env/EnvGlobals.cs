using UnityEngine;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The official look's shared shader globals (slice L1; the contract L2 and L3 wire into): every uniform of src/env/air.js ENV_UNIFORMS by the JS's own
    /// name, set once for every shader (Shader.SetGlobal*), and Shaders/HacsEnv.cginc reads them. A later URP port keeps this class and the include as they are.
    ///
    /// SPACES. Every vector here is in the JS world's axes (x right, y up, z toward the viewer: Unity's z mirrored), as the JS sets it; the include mirrors
    /// the Unity positions it is given. A slice that lays a texture out in world x and z (the near map) lays it out in the JS's.
    ///
    /// WHO SETS WHAT. The air (sun, sky, haze, cloud, wind, grade) is <see cref="EnvRig"/>'s, from the place's description and the weather; the frame's
    /// time, wind travel and shade are <see cref="EnvRig.Update"/>'s. The near map and its cover are L2's (<see cref="SetNearMap"/>); until it sets them a
    /// neutral 1 x 1 pair stands (no height, no crowns, all sun), so the air walks read open ground. The bodies (the shade at their feet) are L2/L4's
    /// (<see cref="SetBodies"/>); none until set. The noise picture and the sky table are made here (<see cref="AirNoise"/>, <see cref="EnvRig"/>).
    /// </summary>
    public static class EnvGlobals
    {
        /// <summary>How many spheres uEnvBodies holds (ENV.shadow.bodyCount).</summary>
        public const int BodyCount = 20;
        /// <summary>The look: 0 the classic look, 1 the official look in the open air (haze, probe, sun), 2 the official look in a hall (probe, key; the place's own fog).</summary>
        public const int LookClassic = 0, LookOpenAir = 1, LookHall = 2;

        public static readonly int Time = Shader.PropertyToID("uEnvTime");
        public static readonly int Noise = Shader.PropertyToID("uEnvNoise");
        public static readonly int Sky = Shader.PropertyToID("uEnvSky");
        public static readonly int SunDir = Shader.PropertyToID("uEnvSunDir");
        public static readonly int SunColour = Shader.PropertyToID("uEnvSunColour");
        public static readonly int SkyLight = Shader.PropertyToID("uEnvSkyLight");
        public static readonly int Bounce = Shader.PropertyToID("uEnvBounce");
        public static readonly int Haze = Shader.PropertyToID("uEnvHaze");
        public static readonly int Rayleigh = Shader.PropertyToID("uEnvRayleigh");
        public static readonly int Wind = Shader.PropertyToID("uEnvWind");
        public static readonly int WindTravel = Shader.PropertyToID("uEnvWindTravel");
        public static readonly int Cloud = Shader.PropertyToID("uEnvCloud");
        public static readonly int CloudTravel = Shader.PropertyToID("uEnvCloudTravel");
        public static readonly int CloudForm = Shader.PropertyToID("uEnvCloudForm");
        public static readonly int CloudLit = Shader.PropertyToID("uEnvCloudLit");
        public static readonly int CloudDark = Shader.PropertyToID("uEnvCloudDark");
        /// <summary>The closed sky's share (EnvAir.LidOf, 0..1): the sun's beam is behind the cloud there, and the haze has no forward glow round it (HacsEnv.cginc envAirlightRising).</summary>
        public static readonly int Lid = Shader.PropertyToID("uEnvLid");
        public static readonly int Wet = Shader.PropertyToID("uEnvWet");
        public static readonly int Glare = Shader.PropertyToID("uEnvGlare");
        public static readonly int Dry = Shader.PropertyToID("uEnvDry");
        public static readonly int Look = Shader.PropertyToID("uEnvLook");
        public static readonly int Bodies = Shader.PropertyToID("uEnvBodies");
        public static readonly int BodiesAt = Shader.PropertyToID("uEnvBodiesAt");
        public static readonly int On = Shader.PropertyToID("uEnvOn");
        public static readonly int Fall = Shader.PropertyToID("uEnvFall");
        public static readonly int Map = Shader.PropertyToID("uEnvMap");
        public static readonly int Cover = Shader.PropertyToID("uEnvCover");
        public static readonly int Shade = Shader.PropertyToID("uEnvShade");
        public static readonly int ShadeSway = Shader.PropertyToID("uEnvShadeSway");
        public static readonly int Exposure = Shader.PropertyToID("uEnvExposure");
        public static readonly int MirrorShot = Shader.PropertyToID("uEnvMirrorShot");
        public static readonly int Night = Shader.PropertyToID("uEnvNight");
        public static readonly int Moon = Shader.PropertyToID("uEnvMoon");
        // the look's own (probe-lite's light probe and which look draws)
        public static readonly int HacsLook = Shader.PropertyToID("uHacsLook");
        public static readonly int HacsSH = Shader.PropertyToID("uHacsSH");
        public static readonly int HacsProbe = Shader.PropertyToID("uHacsProbe");

        private static readonly Vector4[] Sh = new Vector4[9];
        private static readonly Vector4[] BodyList = new Vector4[BodyCount];
        private static Texture2D _neutralMap, _neutralCover, _neutralNoise, _neutralSky;
        private static bool _ready;

        /// <summary>Set every global to a neutral value (once; the first call of any setter does it): no haze, no cloud, the classic look, a clear 1 x 1 near map.</summary>
        public static void Initialise()
        {
            if (_ready) return;
            _ready = true;
            _neutralMap = Make(TextureFormat.RGBAHalf, new Color(0, 0, 1, 0), "uEnvMap neutral", TextureWrapMode.Clamp);
            _neutralCover = Make(TextureFormat.RGBA32, new Color(0, 0, 1, 0), "uEnvCover neutral", TextureWrapMode.Clamp);
            _neutralNoise = Make(TextureFormat.RGBA32, new Color(0.5f, 0.5f, 0.5f, 0.5f), "uEnvNoise neutral", TextureWrapMode.Repeat);
            _neutralSky = Make(TextureFormat.RGBA32, new Color(0.3f, 0.4f, 0.5f, 1f), "uEnvSky neutral", TextureWrapMode.Clamp);
            Shader.SetGlobalTexture(Noise, _neutralNoise);
            Shader.SetGlobalTexture(Sky, _neutralSky);
            SetNearMap(null, null);
            Shader.SetGlobalFloat(Time, 0f);
            Shader.SetGlobalVector(SunDir, new Vector4(0, 1, 0, 0));
            Shader.SetGlobalFloat(Lid, 0f);
            Shader.SetGlobalVector(SunColour, Vector4.one);
            Shader.SetGlobalVector(SkyLight, new Vector4(0.5f, 0.6f, 0.7f, 0));
            Shader.SetGlobalVector(Bounce, new Vector4(0.1f, 0.1f, 0.1f, 0));
            Shader.SetGlobalVector(Haze, new Vector4(0, 0, 0, 1));
            Shader.SetGlobalVector(Rayleigh, Vector4.zero);
            Shader.SetGlobalVector(Wind, new Vector4(1, 0, 0, 0));
            Shader.SetGlobalVector(WindTravel, Vector4.zero);
            Shader.SetGlobalVector(Cloud, new Vector4(0, 0, 1f / (float)EnvConfig.Clouds.Scale, (float)EnvConfig.Clouds.Height));
            Shader.SetGlobalVector(CloudTravel, Vector4.zero);
            Shader.SetGlobalVector(CloudForm, new Vector4((float)EnvConfig.Clouds.Ragged, (float)EnvConfig.Clouds.BaseAt, 1, 0));
            Shader.SetGlobalVector(CloudLit, Vector4.one);
            Shader.SetGlobalVector(CloudDark, new Vector4(0.5f, 0.5f, 0.5f, 0));
            Shader.SetGlobalVector(Wet, Vector4.zero);
            Shader.SetGlobalVector(Glare, new Vector4(0, 1, 0, 0));
            Shader.SetGlobalFloat(Dry, 0f);
            Shader.SetGlobalVector(Look, Vector4.zero);
            SetBodies(null, Vector4.zero);
            Shader.SetGlobalFloat(On, 0f);
            Shader.SetGlobalFloat(Fall, 0f);
            Shader.SetGlobalVector(Shade, new Vector4(0, 0, 1, 1));
            Shader.SetGlobalVector(ShadeSway, Vector4.zero);
            Shader.SetGlobalFloat(Exposure, 1f);
            Shader.SetGlobalFloat(MirrorShot, 0f);
            Shader.SetGlobalVector(Night, new Vector4(1, 1, 1, 0));
            Shader.SetGlobalVector(Moon, new Vector4(0.5f, 0.01f, 1, 0));
            SetLook(LookClassic);
            SetProbe(null, 1f);
        }

        private static Texture2D Make(TextureFormat format, Color colour, string name, TextureWrapMode wrap)
        {
            var t = new Texture2D(1, 1, format, false, true) { name = name, wrapMode = wrap, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, colour);
            t.Apply(false, false);
            return t;
        }

        /// <summary>Which look the shaders draw (<see cref="LookClassic"/>, <see cref="LookOpenAir"/>, <see cref="LookHall"/>) and whether the open air's haze is on (uEnvOn: 1 only in the open air).</summary>
        public static void SetLook(int look)
        {
            Initialise();
            Shader.SetGlobalFloat(HacsLook, look);
            Shader.SetGlobalFloat(On, look == LookOpenAir ? 1f : 0f);
        }

        public static void SetTime(double seconds) => Shader.SetGlobalFloat(Time, (float)seconds);

        /// <summary>The noise picture (AirNoise.Texture) and the sky table (a 64 x 32 RGBA texture, clamped and bilinear).</summary>
        public static void SetTextures(Texture noise, Texture sky)
        {
            Initialise();
            if (noise != null) Shader.SetGlobalTexture(Noise, noise);
            if (sky != null) Shader.SetGlobalTexture(Sky, sky);
        }

        /// <summary>A sky table about to be destroyed: the neutral one in its place, if it is the one in force.</summary>
        public static void SkyGone(Texture sky)
        {
            if (sky != null && _ready && Shader.GetGlobalTexture(Sky) == sky) Shader.SetGlobalTexture(Sky, _neutralSky);
        }

        /// <summary>The near map (RGBAHalf 512 x 512 over ENV.terrain.mapSpan: r height m, g grass share, b sun share past the hills, a bareness) and its cover (RG8: r, g crowns' depth, b share past the trunks, a their reach); null: the neutral pair.</summary>
        public static void SetNearMap(Texture map, Texture cover)
        {
            Initialise();
            Shader.SetGlobalTexture(Map, map != null ? map : _neutralMap);
            Shader.SetGlobalTexture(Cover, cover != null ? cover : _neutralCover);
        }

        /// <summary>The sun's way (unit, JS axes) and its light on the ground, display values (before the cloud's share; <see cref="EnvRig.Update"/> sets the share in).</summary>
        public static void SetSun(Vector3 direction, Vector3 colour)
        {
            Shader.SetGlobalVector(SunDir, direction);
            Shader.SetGlobalVector(SunColour, colour);
        }

        public static void SetSunColour(Vector3 colour) => Shader.SetGlobalVector(SunColour, colour);
        public static void SetSkyLight(Vector3 skyLight, Vector3 bounce)
        {
            Shader.SetGlobalVector(SkyLight, skyLight);
            Shader.SetGlobalVector(Bounce, bounce);
        }

        /// <summary>The haze: xyz its extinction per metre by colour at the ground, w 1 / its height; and the clear air's (xyz per metre, w the haze's for green).</summary>
        public static void SetHaze(Vector4 haze, Vector4 rayleigh)
        {
            Shader.SetGlobalVector(Haze, haze);
            Shader.SetGlobalVector(Rayleigh, rayleigh);
        }

        public static void SetHazeExtinction(Vector3 byColour, float rayleighW)
        {
            Vector4 h = Shader.GetGlobalVector(Haze);
            Shader.SetGlobalVector(Haze, new Vector4(byColour.x, byColour.y, byColour.z, h.w));
            Vector4 r = Shader.GetGlobalVector(Rayleigh);
            Shader.SetGlobalVector(Rayleigh, new Vector4(r.x, r.y, r.z, rayleighW));
        }

        /// <summary>The wind: (x, z unit way, speed m/s, gustiness) and how far the air has travelled (m, x and z).</summary>
        public static void SetWind(Vector4 wind, Vector2 travel)
        {
            Shader.SetGlobalVector(Wind, wind);
            Shader.SetGlobalVector(WindTravel, travel);
        }

        public static void SetCloud(Vector4 cloud, Vector2 travel, Vector4 form, Vector3 lit, Vector3 dark)
        {
            Shader.SetGlobalVector(Cloud, cloud);
            Shader.SetGlobalVector(CloudTravel, travel);
            Shader.SetGlobalVector(CloudForm, form);
            Shader.SetGlobalVector(CloudLit, lit);
            Shader.SetGlobalVector(CloudDark, dark);
        }

        /// <summary>The closed sky's share (<see cref="Lid"/>).</summary>
        public static void SetLid(float lid) => Shader.SetGlobalFloat(Lid, lid);

        public static void SetWeather(Vector2 wet, Vector3 glare, float dry, float fall)
        {
            Shader.SetGlobalVector(Wet, wet);
            Shader.SetGlobalVector(Glare, glare);
            Shader.SetGlobalFloat(Dry, dry);
            Shader.SetGlobalFloat(Fall, fall);
        }

        /// <summary>The way the camera looks, level (x, z; unit, or zero looking straight down).</summary>
        public static void SetLookWay(Vector2 way) => Shader.SetGlobalVector(Look, way);

        /// <summary>Shade in the air: x the share of the air's light shade takes away, y and z the heights where the crowns begin and where a point is over most of them, w under 0 each sight line is walked in the material, else the share itself (1: the frame's own pass walks the lines).</summary>
        public static void SetShade(Vector4 shade, Vector2 sway)
        {
            Shader.SetGlobalVector(Shade, shade);
            Shader.SetGlobalVector(ShadeSway, sway);
        }

        public static void SetExposure(float exposure) => Shader.SetGlobalFloat(Exposure, exposure);

        public static void SetNight(Vector4 sky, Vector4 moon)
        {
            Shader.SetGlobalVector(Night, sky);
            Shader.SetGlobalVector(Moon, moon);
        }

        /// <summary>What stands on the ground nearest the camera, as spheres (xyz centre in JS axes, w radius; none: w 0) and their middle with the reach (w): <paramref name="bodies"/> may be shorter than <see cref="BodyCount"/> or null.</summary>
        public static void SetBodies(Vector4[] bodies, Vector4 at)
        {
            Initialise();
            for (int i = 0; i < BodyCount; i++) BodyList[i] = bodies != null && i < bodies.Length ? bodies[i] : Vector4.zero;
            Shader.SetGlobalVectorArray(Bodies, BodyList);
            Shader.SetGlobalVector(BodiesAt, at);
        }

        /// <summary>The light probe: nine coefficients in the JS's own basis (<see cref="ProbeLite.Project"/>), and its intensity. null: black.</summary>
        public static void SetProbe(double[] coefficients27, float intensity)
        {
            for (int k = 0; k < 9; k++)
                Sh[k] = coefficients27 == null ? Vector4.zero : new Vector4((float)coefficients27[k * 3], (float)coefficients27[k * 3 + 1], (float)coefficients27[k * 3 + 2], 0);
            Shader.SetGlobalVectorArray(HacsSH, Sh);
            Shader.SetGlobalFloat(HacsProbe, intensity);
        }
    }
}
