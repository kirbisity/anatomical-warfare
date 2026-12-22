using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The canopy's gaps (slice F5): the sun's cookie, a tiling picture across the sun's way of where the crowns overhead let it through. The wood's real trees stand
    /// round the floor and cut the low sun into a few broad lanes; the closed canopy of a cedar wood, high above the frame, is what makes the video's light: narrow
    /// shafts, each lighting the mist it crosses and falling as a patch on the grass. Being the sun's own cookie (URP's main light cookie), every lit surface and the
    /// volumetric march (Shaders/Volumetric: it reads the same picture through the same matrix) agree where a shaft is.
    /// </summary>
    public sealed class ShowcaseGobo
    {
        private Texture2D _texture;
        private string _made = "";

        /// <summary>Put the cookie on the sun (or take it off: <paramref name="lit"/> 0 or 1). <paramref name="size"/> m a tile, <paramref name="lit"/> the share of the
        /// canopy open, <paramref name="shade"/> the light left under the closed part, <paramref name="soft"/> the gaps' edge, <paramref name="drift"/> m the crowns' sway now.</summary>
        public void Apply(Light sun, float size, float lit, float shade, float soft, int seed, Vector2 drift, float hero = 0f)
        {
            if (sun == null) return;
            bool on = lit > 0f && lit < 1f && size > 0f;
            _cloudSize = 0f; Opened = false;
            Shader.SetGlobalFloat("_HacsGobo", on ? 1f : 0f);
            if (!on) { sun.cookie = null; return; }
            string made = lit + "|" + shade + "|" + soft + "|" + seed + "|" + hero / size;
            if (_texture == null || made != _made) { Make(lit, shade, soft, seed, hero / (2f * size)); _made = made; }
            sun.cookie = _texture;
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(size, size);
            // (the tile's middle, where the floor's own opening is, over the floor's middle: URP lays a tile over twice the size, its middle at the offset in the sun's own axes)
            Vector3 middle = sun.transform.InverseTransformPoint(new Vector3(0f, 1f, 0f));
            data.lightCookieOffset = new Vector2(middle.x, middle.y) + drift;
        }

        private Vector2 _cloudMiddle;
        private float _cloudSize, _cloudDrift;

        /// <summary>
        /// (next18) The clouds' shadows (PlaceWeatherLook: a storm breaking): the same cookie, a tile <paramref name="size"/> m of broad cloud masses, <paramref name="lit"/>
        /// of it in the gaps, <paramref name="shade"/> of the sun left under the cloud, edges <paramref name="soft"/> wide; <see cref="Drift"/> moves it on with the wind.
        /// _HacsGobo is 2 so the shaders that light by the page's own cloud field (the blades) read this one instead, one shadow on all.
        /// </summary>
        /// <summary>(live5) The cloud shadows' grain: 0 the four octaves as they were (many small patches), 1 the broad ones (fewer, larger sunlit pools).</summary>
        public static float Broad;

        /// <summary>
        /// (final) The fight opens at a pool's near edge: with <paramref name="open"/> m over 0 the cloud tile is laid so that the sun falls on the floor's middle and
        /// the land ahead of it (ahead: <paramref name="openTurn"/> degrees from Unity +z toward +x) and cloud shade lies on the land behind, by the best such place in
        /// the tile; <see cref="Opened"/> then says to drift it by the fight's clock (ShowcaseDirector), so every fight opens the same and the pool moves on with it.
        /// </summary>
        public bool Opened { get; private set; }
        private float[] _open;
        private Vector2 _openAt;
        private string _openMade;

        public void ApplyClouds(Light sun, float size, float lit, float shade, float soft, float drift, int seed, float broad = -1f, float open = 0f, float openTurn = 0f)
        {
            if (sun == null) return;
            if (!(size > 0f && lit > 0f && lit < 1f)) { Apply(sun, 0f, 0f, 1f, 0f, 0, Vector2.zero); return; }
            if (broad < 0f) broad = Broad;
            string made = "clouds|" + lit + "|" + shade + "|" + soft + "|" + seed + "|" + broad;
            if (_texture == null || made != _made) { MakeClouds(lit, shade, soft, seed, broad); _made = made; }
            Shader.SetGlobalFloat("_HacsGobo", 2f);
            sun.cookie = _texture;
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(size, size);
            Vector3 middle = sun.transform.InverseTransformPoint(new Vector3(0f, 1f, 0f));
            _cloudMiddle = new Vector2(middle.x, middle.y);
            Opened = open > 0f && _open != null;
            if (Opened)
            {
                // (URP: a tile's uv is (light-space xy - offset) / size / 2 + 1/2, so a tile is 2 size across)
                Vector3 ahead = Quaternion.Euler(0f, openTurn, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, ahead);
                Vector3 rays = sun.transform.forward;
                // (a step over level ground, as the cookie sees it: carried up the sun's rays into the light's plane)
                Vector2 Step(float a, float s)
                {
                    Vector3 w = ahead * a * open + side * s * open;
                    Vector3 l = sun.transform.InverseTransformVector(w);
                    return new Vector2(l.x, l.y) / (2f * size);
                }
                string want = made + "|" + open + "|" + openTurn + "|" + size + "|" + drift + "|" + sun.transform.rotation;
                if (want != _openMade)
                {
                    _openMade = want;
                    var sunlit = new[] { Step(-0.4f, 0f), Step(-0.3f, 0.5f), Step(-0.3f, -0.5f), Step(0f, 0f), Step(0.5f, 0f), Step(1f, 0f), Step(1f, 0.8f), Step(1f, -0.8f), Step(2f, 0f), Step(2f, 1.2f), Step(2f, -1.2f), Step(3f, 0f) };
                    var shaded = new[] { Step(-1.1f, 0f), Step(-1.3f, 0.8f), Step(-1.3f, -0.8f), Step(-2f, 0f), Step(-2f, 1.5f), Step(-2f, -1.5f), Step(-3f, 0f) };
                    float best = float.NegativeInfinity;
                    const int grid = 96;
                    for (int j = 0; j < grid; j++)
                        for (int i = 0; i < grid; i++)
                        {
                            var h = new Vector2((i + 0.5f) / grid, (j + 0.5f) / grid);
                            float score = 0f, least = 1f;
                            foreach (Vector2 s in sunlit) { float o = OpenAt(h + s); score += o / sunlit.Length; least = Mathf.Min(least, o); }
                            foreach (Vector2 s in shaded) score -= OpenAt(h + s) / shaded.Length;
                            // (and the sun stays on the floor while the clouds move on: the tile that comes over it in the fight's first 40 s is open too)
                            for (int k = 1; k <= 4; k++) least = Mathf.Min(least, OpenAt(h - DriftWay * (drift * 10f * k / (2f * size))));
                            score += 2f * least;
                            if (score > best) { best = score; _openAt = h; }
                        }
                }
                _cloudMiddle -= (2f * _openAt - Vector2.one) * size;
            }
            _cloudSize = size;
            _cloudDrift = drift;
            Drift(sun, Time.time);
        }

        /// <summary>The cloud cookie's drift in its plane, light space (m/s a unit of CloudDrift).</summary>
        public static readonly Vector2 DriftWay = new Vector2(0.8f, 0.6f);

        /// <summary>
        /// (live6) The clouds' shadows' velocity over level ground (Unity's world x, z; m/s): the cookie moves along <see cref="DriftWay"/> in the light's plane (URP's
        /// uv = (light-space position - offset) / size, so a growing offset carries the pattern with it), carried down the sun's rays onto the ground. Zero with no cloud
        /// cookie. The photographed sky drifts at the same (HacsSkyEnv), so the shadows and the clouds overhead go one way together.
        /// </summary>
        public Vector2 CloudGround(Light sun)
        {
            if (sun == null || _cloudSize <= 0f || _made == null || !_made.StartsWith("clouds|")) return Vector2.zero;
            Vector3 d = sun.transform.TransformDirection(new Vector3(DriftWay.x, DriftWay.y, 0f)) * _cloudDrift;
            Vector3 rays = sun.transform.forward;
            if (Mathf.Abs(rays.y) < 0.05f) return Vector2.zero;
            Vector3 g = d - d.y / rays.y * rays;
            return new Vector2(g.x, g.z);
        }

        /// <summary>(next18) The clouds moved on with the wind to <paramref name="time"/> s (a cloud cookie only).</summary>
        public void Drift(Light sun, float time)
        {
            if (sun == null || _cloudSize <= 0f || !_made.StartsWith("clouds|")) return;
            float along = Mathf.Repeat(time * _cloudDrift, 2f * _cloudSize);
            sun.GetUniversalAdditionalLightData().lightCookieOffset = _cloudMiddle + along * DriftWay;
        }

        private void MakeClouds(float lit, float shade, float soft, int seed, float broad)
        {
            const int n = 512;
            if (_texture == null)
                _texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Cloud shadows", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var values = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    // (cumulus masses a few hundred metres across, their edges torn)
                    // (live5, broad: the weight moved to the largest masses, the sunlit pools fewer and larger, their edges still torn by the fine octaves)
                    values[y * n + x] = Noise(u, v, 3, seed) * Mathf.Lerp(0.42f, 0.6f, broad) + Noise(u, v, 7, seed + 1) * Mathf.Lerp(0.3f, 0.24f, broad)
                        + Noise(u, v, 16, seed + 2) * Mathf.Lerp(0.18f, 0.1f, broad) + Noise(u, v, 37, seed + 3) * Mathf.Lerp(0.1f, 0.06f, broad);
                }
            var sorted = (float[])values.Clone();
            System.Array.Sort(sorted);
            float edge = sorted[Mathf.Clamp(Mathf.RoundToInt((1f - lit) * (sorted.Length - 1)), 0, sorted.Length - 1)];
            var pixels = new Color32[n * n];
            _open = new float[n * n];
            _openMade = null;
            for (int i = 0; i < pixels.Length; i++)
            {
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft, edge + soft, values[i]));
                _open[i] = open;
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Lerp(shade, 1f, open)) * 255f);
                pixels[i] = new Color32(b, b, b, b);
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(true);
        }

        // how open the cloud tile is at a uv (0 under cloud, 1 in a gap), the tile repeating
        private float OpenAt(Vector2 uv)
        {
            const int n = 512;
            int x = (int)(Mathf.Repeat(uv.x, 1f) * n) % n, y = (int)(Mathf.Repeat(uv.y, 1f) * n) % n;
            return _open[y * n + x];
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        // value noise that tiles: period cells across the picture
        private static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % period) + period) % period, y0 = ((iy % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        private void Make(float lit, float shade, float soft, int seed, float hero)
        {
            const int n = 512;
            if (_texture == null)
                _texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Canopy gaps", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var values = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    // (crowns: broad masses, their gaps between; boughs breaking the gaps' edges; needles' pinholes)
                    values[y * n + x] = Noise(u, v, 5, seed) * 0.5f + Noise(u, v, 11, seed + 1) * 0.3f + Noise(u, v, 23, seed + 2) * 0.14f + Noise(u, v, 61, seed + 3) * 0.06f;
                }
            var sorted = (float[])values.Clone();
            System.Array.Sort(sorted);
            float edge = sorted[Mathf.Clamp(Mathf.RoundToInt((1f - lit) * (sorted.Length - 1)), 0, sorted.Length - 1)];
            var pixels = new Color32[n * n];
            for (int i = 0; i < pixels.Length; i++)
            {
                // (the floor's own opening in the canopy: the wood was cleared for the camp; its edge broken by the same boughs)
                float value = values[i];
                if (hero > 0f)
                {
                    float u = (i % n + 0.5f) / n - 0.5f, v = (i / n + 0.5f) / n - 0.5f;
                    float inside = 1f - Mathf.Sqrt(u * u + v * v) / hero;
                    value = Mathf.Max(value, edge + soft * 2f * Mathf.Clamp(inside * 3f + (value - edge) * 12f, -1f, 1f) * (inside > -0.5f ? 1f : 0f));
                }
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft, edge + soft, value));
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Lerp(shade, 1f, open)) * 255f);
                // (alpha: the air's share, read by the march: the canopy's gaps and only a part of the floor's opening, or its whole column of lit mist hides the shafts)
                float air = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft, edge + soft, values[i]));
                air = Mathf.Lerp(air, open, 0.3f);
                pixels[i] = new Color32(b, b, b, (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Lerp(shade, 1f, air)) * 255f));
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(true);
        }

        public void Destroy()
        {
            Shader.SetGlobalFloat("_HacsGobo", 0f);
            if (_texture == null) return;
            if (Application.isPlaying) Object.Destroy(_texture); else Object.DestroyImmediate(_texture);
            _texture = null;
        }
    }
}
