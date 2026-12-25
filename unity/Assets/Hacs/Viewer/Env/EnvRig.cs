using System;
using UnityEngine;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The official look's light rig (slice L1): what index.js envApply and envUpdate do for a place, and what probe-lite.js does for a hall, set on Unity's scene and the shared globals
    /// (<see cref="EnvGlobals"/>). The open air (the field, Sarhu): the day's air from the place and its weather, the sun light, the sky dome, the haze, the cloud and the wind, the SH probe
    /// of the sky, the frame's tone and its meter, the steel's cube. A hall (the ring): the hall's SH probe, its key times its gain, no sun, no rim, the place's own fog.
    /// Axes: the JS's throughout the maths (z mirrored from Unity's at the camera and the sun light).
    /// </summary>
    public sealed class EnvRig
    {
        private readonly Material _dome;
        private readonly EnvSteel _steel;
        private GameObject _domeObject;
        private Mesh _domeMesh;
        private Texture2D _noise, _skyTable;
        private Camera _camera;
        private Light _sun;
        private EnvPost _post;

        private bool _open;
        private string _place;
        private EnvPlace _day;
        private EnvWeather _weather;
        private EnvAirState _air;
        private EnvTone _tone;
        private EnvWind _base;
        private double _sunPower, _steelShare = 1, _wet;
        private double _extinction;

        /// <summary>The open air's state (null in a hall or when the look is off).</summary>
        public EnvAirState Air => _open ? _air : null;
        public EnvTone Tone => _open ? _tone : null;
        public bool OpenAir => _open;
        /// <summary>The shafts' strength (index.js envUpdate state.shafts), set each frame.</summary>
        public double Shafts { get; private set; }
        /// <summary>The meter's last exposure (for the captures' log).</summary>
        public static float LastExposure;

        /// <summary>(round 2) Degrees the day's sun is turned round the up axis before the air is made (0: the page's).</summary>
        public float SunTurn;
        /// <summary>(live10) The day's sun's height (degrees over the horizon; 0: the page's), and its cloud's cover times <see cref="CloudGain"/> (1: the page's).</summary>
        public float SunHeight, CloudGain = 1f;

        public EnvRig(Shader skyShader, Shader steelShader)
        {
            _dome = new Material(skyShader) { hideFlags = HideFlags.HideAndDontSave };
            _steel = steelShader != null ? new EnvSteel(steelShader) : null;
        }

        /// <summary>
        /// Put the official look on for <paramref name="place"/> ("ring", "field", "sarhu") on this camera, its sun light (may be null) and its post pass, under
        /// <paramref name="weather"/> (the one weather's parameters the place is drawn under: a level's or a preset's, Showcase/Places/WeatherPresets; null: its own),
        /// the place as <paramref name="variant"/> has it where it has one (a level's: Nanjing's dawn on the field, env/index.js envPlaceIn; null: its own day).
        /// </summary>
        public void Apply(string place, Camera camera, Light sun, EnvWeather weather = null, string variant = null, EnvPlace air = null)
        {
            _given = weather;
            _variant = variant;
            EnvGlobals.Initialise();
            _camera = camera;
            _sun = sun;
            _place = place;
            // (12-22: `air`: the place's open air where the showcase gives one, an asked hour's or a town's the tables do not hold; null: the page's)
            EnvPlace own = air ?? EnvPlaces.Place(place);
            if (own == null) { ApplyHall(camera, sun); return; }
            ApplyOpen(own, camera, sun);
        }

        /// <summary>The classic look: everything this changed handed back.</summary>
        public void Off(Camera camera)
        {
            EnvGlobals.Initialise();
            EnvGlobals.SetLook(EnvGlobals.LookClassic);
            _open = false;
            _hall = false;
            if (_domeObject != null) _domeObject.SetActive(false);
            _steel?.Release();
            if (camera != null)
            {
                camera.allowHDR = false;
                camera.farClipPlane = 4000f;
                if (camera.TryGetComponent(out EnvPost post)) post.enabled = false;
            }
        }

        /// <summary>The rig is done with: what it made is marked to outlive a scene (the dome's object too), so it goes here or never.</summary>
        public void Dispose()
        {
            _open = _hall = false;
            _steel?.Dispose();
            EnvGlobals.SkyGone(_skyTable);
            Leftovers.Lose(_domeObject);
            Leftovers.Lose(_domeMesh);
            Leftovers.Lose(_dome);
            Leftovers.Lose(_skyTable);
            _domeObject = null;
            _domeMesh = null;
            _skyTable = null;
        }

        // ---- the open air (envApply)

        private EnvWeather _given;
        private string _variant;

        private void ApplyOpen(EnvPlace own, Camera camera, Light sun)
        {
            _weather = _given ?? own.OwnWeather;
            // (12-20: the level's variant too, as envPlaceIn takes it: Nanjing's 6-degree dawn on the field was drawn as the field's own day)
            _day = EnvPlaces.Day(own, _weather, _variant);
            // (round 2: the showcase's turn of the day's sun, PlaceWeatherLook.SunTurn: the sky, the land's baked shade and the cascades all from the one turned sun)
            if (SunTurn != 0f && _day.Night == null) _day = _day.SunTurned(SunTurn);
            if (SunHeight > 0f && _day.Night == null) _day = _day.SunAt(SunHeight);
            if (CloudGain != 1f && _day.Night == null) _weather = _weather.Clouded(CloudGain, _day.CloudCover);
            _air = EnvAir.State(_day, _weather);
            _tone = EnvToneMath.Of(_air, _weather, _day);
            _base = EnvPlaces.WindOf(_place);
            _open = true;
            _wet = _weather.Wet;

            _noise ??= AirNoise.Texture();
            SetSkyTable();
            EnvGlobals.SetTextures(_noise, _skyTable);
            EnvGlobals.SetLook(EnvGlobals.LookOpenAir);

            // the air as envAirToUniforms sets it
            double[] sunWay = _air.Sun;
            EnvGlobals.SetSun(new Vector3((float)sunWay[0], (float)sunWay[1], (float)sunWay[2]), V(_air.SunColour));
            EnvGlobals.SetSkyLight(V(_air.SkyLight), V(_air.Bounce));
            EnvGlobals.SetHaze(new Vector4((float)(_air.Extinction * _air.HazeHue[0]), (float)(_air.Extinction * _air.HazeHue[1]), (float)(_air.Extinction * _air.HazeHue[2]), (float)(1 / _air.HazeHeight)),
                new Vector4((float)_air.Rayleigh[0], (float)_air.Rayleigh[1], (float)_air.Rayleigh[2], (float)_air.Extinction));
            _extinction = _air.Extinction;
            EnvGlobals.SetCloud(new Vector4((float)_air.Cover, (float)(EnvConfig.Clouds.Shadow * (1 - _air.Lid)), (float)(1 / EnvConfig.Clouds.Scale), (float)EnvConfig.Clouds.Height),
                Vector2.zero, new Vector4((float)_air.Form[0], (float)_air.Form[1], (float)_air.Form[2], (float)_air.Strewn), V(_air.CloudLit), V(_air.CloudDark));
            EnvGlobals.SetLid((float)_air.Lid);
            double[] glare = _weather.Glare ?? new[] { 0.0, 90.0 };
            double half = glare[1], side = glare.Length > 2 ? glare[2] : 0;
            EnvGlobals.SetWeather(new Vector2((float)_weather.Wet, (float)_weather.Snow),
                new Vector3((float)glare[0], half < 90 ? (float)(Math.Log(0.5) / Math.Log(Math.Cos(half * Math.PI / 180))) : 1f, (float)side), 0f, 0f);
            EnvNightState night = _air.Night;
            EnvGlobals.SetNight(new Vector4(night != null ? (float)night.Sky[0] : 1, night != null ? (float)night.Sky[1] : 1, night != null ? (float)night.Sky[2] : 1, night != null ? 1 : 0),
                night != null ? new Vector4((float)night.MoonPhase, (float)night.MoonSize, (float)night.MoonBright, (float)night.Stars) : new Vector4(0.5f, 0.01f, 1, 0));
            EnvGlobals.SetShade(new Vector4((float)EnvConfig.Air.ShadeBeam, 0, 1, 1), Vector2.zero);

            // the light probe: this sky, projected (index.js envApply), its intensity the place's meter share
            double[] sh = ProbeLite.Project((double x, double y, double z, double[] o) => EnvAir.SkyAt(_air, x, y, z, o));
            float meter = (float)(_day.MeterSky ?? 1);
            EnvGlobals.SetProbe(sh, meter);

            // the sun on the fighters: its colour by its peak, the power the peak (the cloud over the fight scales it each frame)
            double peak = Math.Max(Math.Max(_air.SunColour[0], _air.SunColour[1]), Math.Max(_air.SunColour[2], 1e-3));
            _sunPower = peak;
            if (sun != null)
            {
                sun.enabled = true;
                sun.color = new Color((float)(_air.SunColour[0] / peak), (float)(_air.SunColour[1] / peak), (float)(_air.SunColour[2] / peak));
                sun.intensity = (float)peak;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.LookRotation(-new Vector3((float)sunWay[0], (float)sunWay[1], -(float)sunWay[2]));
            }
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            // the camera: light in a half-float buffer, depth read, the far plane the land's reach, the frame's pass
            camera.allowHDR = true;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = (float)(EnvConfig.Terrain.Reach * 1.25);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color((float)_air.Horizon[0], (float)_air.Horizon[1], (float)_air.Horizon[2]);
            if (!camera.TryGetComponent(out _post)) _post = camera.gameObject.AddComponent<EnvPost>();
            _post.Rig = this;
            _post.enabled = true;

            EnsureDome();
            _domeObject.SetActive(true);
            _steelShare = 1;
            _steel?.BakeOpen(_air, _day.MeterSky ?? 1, _steelShare);
        }

        private void SetSkyTable()
        {
            int across = (int)EnvConfig.Sky.Across, up = (int)EnvConfig.Sky.Up;
            if (_skyTable == null)
                _skyTable = new Texture2D(across, up, TextureFormat.RGBA32, false, true) { name = "uEnvSky", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _skyTable.SetPixelData(_air.Table, 0);
            _skyTable.Apply(false, false);
        }

        private void EnsureDome()
        {
            if (_domeObject != null) return;
            _domeMesh = PlaceMeshes.Sphere(1, 32, 16, Math.PI, "HacsSkyDome");
            _domeObject = new GameObject("EnvSky") { hideFlags = HideFlags.HideAndDontSave };
            _domeObject.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var r = _domeObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _dome;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _domeObject.transform.localScale = Vector3.one * 1000f;
        }

        // ---- a hall (probe-lite.js)

        private void ApplyHall(Camera camera, Light sun)
        {
            _open = false;
            ProbeHall hall = EnvLookup.Hall(_place) ?? EnvLookup.Hall("ring");
            EnvGlobals.SetLook(EnvGlobals.LookHall);
            double[] sh = ProbeLite.Project((double x, double y, double z, double[] o) => ProbeLite.Hall(hall, x, y, z, o));
            EnvGlobals.SetProbe(sh, (float)hall.Probe);
            if (sun != null) sun.enabled = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.customReflection = null;
            if (_domeObject != null) _domeObject.SetActive(false);
            if (camera.TryGetComponent(out EnvPost post)) post.enabled = false;
            camera.allowHDR = false;
            _steel?.BakeHall(hall);
            HallKeyGain = (float)hall.KeyGain;
            // the place is lit again: the pictures of the last one are done with (probe-lite.js apply), the next is taken in a few frames
            _mirrorFrames = 0;
            _mirrorAt = null;
            _hall = true;
        }

        private bool _hall;
        private int _mirrorFrames, _mirrorShotAt;
        private Vector2? _mirrorAt;

        /// <summary>probe-lite.js PROBE_LITE_TUNE.mirror: a face's side in texels, the least height it is taken from (m), the frames after a place is lit at which it is taken (the page's 3 and 90; Unity has no programs to compile first, so its first is the first), how far the fight must have moved for another (m), the frames between two at the least.</summary>
        public const int MirrorSide = 96, MirrorFirstA = 1, MirrorFirstB = 90, MirrorRest = 90;
        public const float MirrorEye = 1.3f, MirrorMoved = 8f;
        /// <summary>render.js PLACE_LIGHT.ring.background (0x0b0d14): the colour of what the hall shows past its ring.</summary>
        private static readonly Color HallBackground = new Color32(0x0b, 0x0d, 0x14, 255);

        /// <summary>
        /// Whether the <paramref name="frames"/>th frame after the place was lit takes a picture: the first and the ninetieth, and a later one when the fight (x, z) has moved over
        /// <see cref="MirrorMoved"/> m from where the last was taken (<paramref name="at"/>, null before any) and more than <see cref="MirrorRest"/> frames have passed since it (<paramref name="shotAt"/>).
        /// </summary>
        public static bool MirrorDue(int frames, int shotAt, Vector2? at, Vector2 fight)
        {
            if (frames == MirrorFirstA || frames == MirrorFirstB) return true;
            return at.HasValue && frames > MirrorFirstB && frames - shotAt > MirrorRest && Mathf.Sqrt((fight.x - at.Value.x) * (fight.x - at.Value.x) + (fight.y - at.Value.y) * (fight.y - at.Value.y)) > MirrorMoved;
        }

        /// <summary>
        /// A hall's steel mirrors the place as it stands under its lamps, pictured from where the fight is (probe-lite.js beforeFrame, kit.js shootSurroundings): at the
        /// 1st and 90th frames after it is lit (the page's 3rd and 90th) and again when the fight has moved 8 m on and 90 frames have passed. Call once a frame, before anything is
        /// drawn (the men are not in the picture). <paramref name="target"/> the camera's target in JS axes (the orbit's). Returns whether a picture was taken.
        /// </summary>
        public bool Mirror(Vector3 target)
        {
            if (!_hall || _open || _steel == null) return false;
            _mirrorFrames++;
            if (!MirrorDue(_mirrorFrames, _mirrorShotAt, _mirrorAt, new Vector2(target.x, target.z))) return false;
            // (the shot is taken from the target's height or 1.3 m, whichever is higher; Unity's z is the JS's mirrored)
            _steel.BakeSurroundings(new Vector3(target.x, Mathf.Max(target.y, MirrorEye), -target.z), HallBackground, MirrorSide);
            _mirrorAt = new Vector2(target.x, target.z);
            _mirrorShotAt = _mirrorFrames;
            return true;
        }

        /// <summary>A hall's gain on the overhead key (probe-lite.js keyGain): the caller multiplies its key by it.</summary>
        public float HallKeyGain { get; private set; } = 1f;

        // ---- a frame (envUpdate)

        /// <summary>Once a frame before drawing: the fight's clock (s), how far the air and the clouds have travelled, the cloud over the fight, the haze's share of shade, the meter.</summary>
        public void Update(Camera camera, double time)
        {
            _steel?.Step();
            if (!_open || camera == null) return;
            double wx = _base.X, wz = _base.Z, speed = _base.Speed * _weather.Wind, gust = Math.Min(1, _base.Gust + _weather.Gust);
            EnvGlobals.SetTime(time);
            Shader.SetGlobalVector(EnvGlobals.Wind, new Vector4((float)wx, (float)wz, (float)speed, (float)gust));
            Shader.SetGlobalVector(EnvGlobals.WindTravel, new Vector2((float)(wx * speed * time), (float)(wz * speed * time)));
            double aloft = speed * EnvConfig.Clouds.Aloft * time / EnvConfig.Clouds.Scale;
            Shader.SetGlobalVector(EnvGlobals.CloudTravel, new Vector2((float)(wx * aloft), (float)(wz * aloft)));
            double sway = speed * EnvClouds.GustAt(wx, wz, speed, gust, time, 0, 0) * EnvConfig.Shadow.DappleSway;
            Shader.SetGlobalVector(EnvGlobals.ShadeSway, new Vector2((float)(wx * sway), (float)(wz * sway)));

            Vector3 f = camera.transform.forward, p = camera.transform.position;
            double lx = f.x, ly = f.y, lz = -f.z;
            Shader.SetGlobalVector(EnvGlobals.Look, new Vector2((float)lx, (float)lz));

            double strength = EnvConfig.Clouds.Shadow * (1 - _air.Lid);
            double onFight = EnvClouds.ShareAt(_air, wx * aloft, wz * aloft, strength);
            if (_sun != null) _sun.intensity = (float)(_sunPower * onFight);
            Shader.SetGlobalVector(EnvGlobals.Wet,new Vector2((float)_wet, (float)_weather.Snow));
            double airShare = EnvClouds.AirShareAt(_air, p.x, p.y, -p.z, lx, ly, lz, wx * aloft, wz * aloft, strength, _extinction);
            _tone.AirShare = airShare;
            Shader.SetGlobalVector(EnvGlobals.Shade, new Vector4((float)EnvConfig.Air.ShadeBeam, 0, 1, 1));
            LastExposure = (float)EnvToneMath.Meter(_tone, _air, lx, lz);
            EnvGlobals.SetExposure(LastExposure);
            Shafts = EnvConfig.Post.Shafts * (_weather.Shafts ?? 1) * _weather.Sun * (1 - Math.Exp(-_extinction * EnvConfig.Post.ShaftPath));

            if (_domeObject != null) _domeObject.transform.position = p;
            if (_steel != null && Math.Abs(onFight - _steelShare) > EnvConfig.Steel.Again)
            {
                _steelShare = onFight;
                _steel.BakeOpen(_air, _day.MeterSky ?? 1, onFight, sliced: true);
            }
        }

        private static Vector3 V(double[] a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
    }
}
