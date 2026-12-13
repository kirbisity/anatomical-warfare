using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// What steel mirrors in the official look (slice L1; index.js envSteelSky, probe-lite.js probeLiteBakeCube): the place's own sky and land, or the hall's lamps, drawn as light into a
    /// small cube render texture that the steel's reflections then use (uHacsSteelCube; the scene's own is AmbientReflection). Drawn by a sphere round a camera (Hacs/SteelCube), so the cube's faces are Unity's
    /// whatever its convention; the radiance is the same function of the JS-axes direction as the page's. (The cube's mips are the box filter's, not the page's PMREM prefilter.)
    /// </summary>
    public sealed class EnvSteel
    {
        /// <summary>Called with false before the surroundings' cubemap is shot and true after: a renderer feature that cannot draw into a cubemap face (the screen-space decals) steps out for it.</summary>
        public static System.Action<bool> Baking;

        private const int Layer = 31;
        private readonly Material _material;
        private RenderTexture _cube;
        private Cubemap _map;
        private Mesh _ball;

        public EnvSteel(Shader shader) => _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        /// <summary>The open air: the sky over the horizon with the cloud's mean laid in by the share it covers, the land under it lit by what the cloud leaves of the sun (share).</summary>
        public void BakeOpen(EnvAirState air, double open, double share, int size = 64)
        {
            double lit = EnvConfig.Steel.CloudLit;
            var cloud = new Vector3();
            for (int c = 0; c < 3; c++) cloud[c] = (float)(air.CloudDark[c] * (1 - lit) + air.CloudLit[c] * lit);
            var land = new Vector3();
            for (int c = 0; c < 3; c++)
            {
                double whole = air.SkyLight[c] + air.SunColour[c] * air.Sun[1];
                land[c] = whole > 1e-6 ? (float)((air.SkyLight[c] + air.SunColour[c] * air.Sun[1] * share) / whole) : 1f;
            }
            _material.SetFloat("_SteelKind", 0);
            _material.SetVector("_SteelCloud", cloud);
            _material.SetFloat("_SteelCovered", (float)(air.Cover * (1 - air.Lid)));
            _material.SetFloat("_SteelEdge", (float)System.Math.Sqrt(System.Math.Max(0, 1 - open)));
            _material.SetVector("_SteelLandLit", land);
            Bake(size);
        }

        /// <summary>A hall (probeLiteHall): its base, its warm panels and the bounce off the floor.</summary>
        public void BakeHall(ProbeHall hall, int size = 64)
        {
            _material.SetFloat("_SteelKind", 1);
            _material.SetVector("_HallBase", V(hall.HallBase));
            _material.SetVector("_HallPanel", V(hall.Panel));
            _material.SetVector("_HallBounce", V(hall.Bounce));
            Bake(size);
        }

        private static Vector3 V(double[] a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);

        private void EnsureCube(int size)
        {
            if (_cube != null && _cube.width == size) return;
            if (_cube != null) Object.DestroyImmediate(_cube);
            _cube = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp, name = "HacsSteelCube", hideFlags = HideFlags.HideAndDontSave
            };
            _cube.Create();
        }

        /// <summary>
        /// What probe-lite.js beforeFrame does in a hall (kit.js shootSurroundings): the place itself as it stands under its own lamps, pictured from
        /// <paramref name="at"/> (Unity axes), is what steel mirrors. Only the places and the lamps are in it: the men, their arms and what lies loose are
        /// not (they are drawn with Graphics.Draw calls after this, each frame, so none is queued yet when this runs). The page holds the picture's light
        /// in half floats where it can, as this does (a lit canvas reads past 1).
        /// </summary>
        public void BakeSurroundings(Vector3 at, Color background, int size = 96)
        {
            EnsureCube(size);
            var camGo = new GameObject("SteelShot") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.position = at;
            var cam = camGo.AddComponent<Camera>();
            cam.cullingMask = ~(1 << Layer);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 60f;
            cam.enabled = false;
            // (slice LS3, the URP Render Graph error every batch run logged: the screen-space decal feature (FX-B's blood) records a pass that reads the camera's colour target,
            // which a cubemap face has none of: its SetScaleBiasRt threw a NullReferenceException on each face. The surroundings have no blood in them: the feature is off for the shot.)
            Shoot(cam);
            Object.DestroyImmediate(camGo);
            Publish(size);
        }

        private void Shoot(Camera cam)
        {
            Baking?.Invoke(false);
            try { cam.RenderToCubemap(_cube); }
            finally { Baking?.Invoke(true); }
        }

        private void Bake(int size)
        {
            EnsureCube(size);
            if (_ball == null) _ball = PlaceMeshes.Sphere(10, 24, 12, System.Math.PI, "HacsSteelBall");
            var go = new GameObject("SteelBake") { hideFlags = HideFlags.HideAndDontSave, layer = Layer };
            go.transform.position = new Vector3(0, -2000, 0);
            go.AddComponent<MeshFilter>().sharedMesh = _ball;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var camGo = new GameObject("SteelCam") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.position = go.transform.position;
            var cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.enabled = false;
            Shoot(cam);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(go);
            Publish(size);
        }

        private void Publish(int size)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            if (_map == null || _map.width != size)
            {
                if (_map != null) Object.DestroyImmediate(_map);
                _map = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "HacsSteelMap", hideFlags = HideFlags.HideAndDontSave };
            }
            Graphics.CopyTexture(_cube, _map);
            // only steel takes the cube (HacsEnvLit.cginc); the scene, skin and eyes included, reflects the place's ambient
            Shader.SetGlobalTexture(SteelCube, _map);
            Shader.SetGlobalFloat(SteelCubeOn, 1f);
            if (RenderSettings.customReflectionTexture == _map) RenderSettings.customReflectionTexture = null;
            AmbientReflection.Publish();
        }

        public static readonly int SteelCube = Shader.PropertyToID("uHacsSteelCube"), SteelCubeOn = Shader.PropertyToID("uHacsSteelCubeOn");

        /// <summary>Hand the scene's reflections back to the place's ambient (<see cref="AmbientReflection"/>; no longer Unity's default skybox, a sky no place draws).</summary>
        public void Release()
        {
            Shader.SetGlobalFloat(SteelCubeOn, 0f);
            RenderSettings.customReflectionTexture = null;
            AmbientReflection.Publish();
        }
    }
}
