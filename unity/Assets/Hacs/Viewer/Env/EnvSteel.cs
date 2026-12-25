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
        // (round 32) the sky's ball and its camera, kept from bake to bake; the face a sliced bake shoots next (-1: none under way)
        private GameObject _ballObject;
        private Camera _ballCamera;
        private int _sliceFace = -1, _sliceSize;

        /// <summary>
        /// (round 32, the rare long frame under BattleViewer.ArenaAir: the open air's steel baked again mid-fight, its six faces in one frame, 38 and
        /// 95 ms once each.) A bake asked for in play is shot a face a frame (<see cref="Step"/>) into the cube, and the steel's map takes the cube when the
        /// sixth is done: the same picture, five frames later. <c>-steelWhole</c> on the command line shoots it whole, as before, for before-and-after runs.
        /// </summary>
        public static readonly bool Whole = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-steelWhole") >= 0;

        public EnvSteel(Shader shader) => _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        /// <summary>The open air: the sky over the horizon with the cloud's mean laid in by the share it covers, the land under it lit by what the cloud leaves of the sun (share).</summary>
        public void BakeOpen(EnvAirState air, double open, double share, int size = 64, bool sliced = false)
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
            Bake(size, sliced);
        }

        /// <summary>A hall (probeLiteHall): its base, its warm panels and the bounce off the floor.</summary>
        public void BakeHall(ProbeHall hall, int size = 64)
        {
            _material.SetFloat("_SteelKind", 1);
            _material.SetVector("_HallBase", V(hall.HallBase));
            _material.SetVector("_HallPanel", V(hall.Panel));
            _material.SetVector("_HallBounce", V(hall.Bounce));
            Bake(size, false);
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
            _sliceFace = -1;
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
            Shoot(cam, 63);
            Object.DestroyImmediate(camGo);
            Publish(size);
        }

        private void Shoot(Camera cam, int faces)
        {
            long since = AppliedCost.Now;
            Baking?.Invoke(false);
            try { cam.RenderToCubemap(_cube, faces); }
            finally { Baking?.Invoke(true); }
            int n = 0;
            for (int f = faces; f != 0; f &= f - 1) n++;
            AppliedCost.Steel(since, n);
        }

        /// <summary>
        /// (round 34, the player's long frames under ArenaAir: a sliced face shot by Camera.RenderToCubemap was 13-29 ms in the Mac player, the main thread
        /// waiting on the render thread inside it) The sky's ball drawn into the cube's faces by a command buffer: no camera, no render pipeline, nothing waited
        /// on; the same ball, material and faces. <c>-steelCamera</c> shoots it with the camera as round 33 did, for before-and-after runs.
        /// </summary>
        public static readonly bool CameraShots = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-steelCamera") >= 0;
        private CommandBuffer _draw;

        private void ShootBall(int faces)
        {
            if (CameraShots)
            {
                _ballObject.SetActive(true);
                Shoot(_ballCamera, faces);
                _ballObject.SetActive(false);
                return;
            }
            long since = AppliedCost.Now;
            Draw(faces, Variant);
            int n = 0;
            for (int f = faces; f != 0; f &= f - 1) n++;
            AppliedCost.Steel(since, n);
        }

        /// <summary>The faces' looks and ups, Unity's cube faces in order (+x, -x, +y, -y, +z, -z).</summary>
        private static readonly Vector3[] Looks = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] Ups = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
        // (the ups turned over and x mirrored: what matched Camera.RenderToCubemap's faces, read back, to a half float's step)
        private const int Variant = 3;

        private void Draw(int faces, int variant)
        {
            _draw ??= new CommandBuffer { name = "Hacs steel cube" };
            _draw.Clear();
            Matrix4x4 projection = Matrix4x4.Perspective(90f, 1f, 0.05f, 50f);
            for (int f = 0; f < 6; f++)
            {
                if ((faces & (1 << f)) == 0) continue;
                Vector3 up = (variant & 1) != 0 ? -Ups[f] : Ups[f];
                Matrix4x4 view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.LookAt(Vector3.zero, Looks[f], up).inverse;
                if ((variant & 2) != 0) view = Matrix4x4.Scale(new Vector3(-1, 1, 1)) * view;
                _draw.SetRenderTarget(_cube, 0, (CubemapFace)f);
                _draw.ClearRenderTarget(true, true, Color.black);
                _draw.SetViewProjectionMatrices(view, projection);
                _draw.DrawMesh(_ball, Matrix4x4.identity, _material, 0, 0);
            }
            Graphics.ExecuteCommandBuffer(_draw);
        }

        /// <summary>(round 32) Once a frame, before drawing: the next face of a bake asked for in play, and the map published after the sixth.</summary>
        public void Step()
        {
            if (_sliceFace < 0) return;
            ShootBall(1 << _sliceFace);
            if (++_sliceFace < 6) return;
            _sliceFace = -1;
            Publish(_sliceSize);
        }

        /// <summary>Whether a bake is being shot a face a frame.</summary>
        public bool Slicing => _sliceFace >= 0;

        private void Bake(int size, bool sliced)
        {
            EnsureCube(size);
            if (_ball == null) _ball = PlaceMeshes.Sphere(10, 24, 12, System.Math.PI, "HacsSteelBall");
            if (Whole)
            {
                // (round 31's: a ball and a camera made for the bake, the six faces at once)
                _sliceFace = -1;
                GameObject ball = NewBall(), camGo = NewCamera(ball.transform.position, out Camera cam);
                Shoot(cam, 63);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(ball);
                Publish(size);
                return;
            }
            if (_ballObject == null)
            {
                _ballObject = NewBall();
                NewCamera(_ballObject.transform.position, out _ballCamera);
                _ballObject.SetActive(false);
            }
            if (sliced)
            {
                // (a bake asked for while one is under way starts again from the first face: the cube's faces all of the last asked)
                _sliceFace = 0;
                _sliceSize = size;
                return;
            }
            _sliceFace = -1;
            ShootBall(63);
            Publish(size);
        }

        private GameObject NewBall()
        {
            var go = new GameObject("SteelBake") { hideFlags = HideFlags.HideAndDontSave, layer = Layer };
            go.transform.position = new Vector3(0, -2000, 0);
            go.AddComponent<MeshFilter>().sharedMesh = _ball;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static GameObject NewCamera(Vector3 at, out Camera cam)
        {
            var camGo = new GameObject("SteelCam") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.position = at;
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.enabled = false;
            return camGo;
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

        /// <summary>What the bakes made, gone: the cube, the steel's map, the ball, its object and camera, the material.</summary>
        public void Dispose()
        {
            _sliceFace = -1;
            if (_map != null && Shader.GetGlobalTexture(SteelCube) == _map) Shader.SetGlobalFloat(SteelCubeOn, 0f);
            if (_cube != null) _cube.Release();
            Leftovers.Lose(_ballCamera != null ? _ballCamera.gameObject : null);
            Leftovers.Lose(_ballObject);
            Leftovers.Lose(_ball);
            Leftovers.Lose(_cube);
            Leftovers.Lose(_map);
            Leftovers.Lose(_material);
            _ballCamera = null; _ballObject = null; _ball = null; _cube = null; _map = null;
        }

        /// <summary>Hand the scene's reflections back to the place's ambient (<see cref="AmbientReflection"/>; no longer Unity's default skybox, a sky no place draws).</summary>
        public void Release()
        {
            Shader.SetGlobalFloat(SteelCubeOn, 0f);
            RenderSettings.customReflectionTexture = null;
            AmbientReflection.Publish();
        }
    }
}
