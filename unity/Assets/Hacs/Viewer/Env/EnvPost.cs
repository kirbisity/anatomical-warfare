using System;
using UnityEngine;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The camera's last steps for the open air (slice L1; post.js envPostDraw), on the camera that draws the scene's light into a half-float buffer: the air's shade walked at half size and taken
    /// off the scene, the bloom's levels, the shafts, then the frame (exposure, glare, shafts, vignette, the film curve, the split tone, a grain). The passes are Hacs/EnvPost's.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class EnvPost : MonoBehaviour
    {
        private const int Air = 0, Unshade = 1, Blur = 2, BlurAdd = 3, Shafts = 4, Frame = 5;
        private static readonly int StepId = Shader.PropertyToID("_Step");
        private static readonly int HowId = Shader.PropertyToID("_How");
        private static readonly int SunId = Shader.PropertyToID("_Sun");
        private static readonly int RangeId = Shader.PropertyToID("_Range");
        private static readonly int ToneId = Shader.PropertyToID("_Tone");
        private static readonly int GradeId = Shader.PropertyToID("_Grade");
        private static readonly int LensId = Shader.PropertyToID("_Lens");
        private static readonly int SplitId = Shader.PropertyToID("_Split");
        private static readonly int RayFwd = Shader.PropertyToID("_RayFwd");
        private static readonly int RayRight = Shader.PropertyToID("_RayRight");
        private static readonly int RayUp = Shader.PropertyToID("_RayUp");
        private static readonly int Texel2 = Shader.PropertyToID("_Texel2");
        private static readonly int AirTex = Shader.PropertyToID("_Air");
        private static readonly int BloomTex = Shader.PropertyToID("_Bloom");
        private static readonly int ShaftsTex = Shader.PropertyToID("_Shafts");

        /// <summary>The rig whose air and tone this draws (null: the frame passes through).</summary>
        public EnvRig Rig;

        private Material _material;
        private Camera _camera;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            if (_material == null) _material = new Material(Shader.Find("Hacs/EnvPost")) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDisable()
        {
            if (_material != null) DestroyImmediate(_material);
            _material = null;
        }

        private static RenderTexture Get(int w, int h) => RenderTexture.GetTemporary(Math.Max(1, w), Math.Max(1, h), 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);

        private void Run(RenderTexture from, RenderTexture to, int pass, float halve, float expose, float cut, float times)
        {
            float x = halve; // 0 halves, 1 doubles
            _material.SetVector(StepId, new Vector4((x > 0.5f ? 0.5f : 1f) / from.width, (x > 0.5f ? 0.5f : 1f) / from.height, 0, 0));
            _material.SetVector(HowId, new Vector4(x, expose, cut, times));
            Graphics.Blit(from, to, _material, pass);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            EnvAirState air = Rig?.Air;
            EnvTone tone = Rig?.Tone;
            if (air == null || tone == null || _material == null) { Graphics.Blit(source, destination); return; }
            Camera cam = _camera;
            int w = source.width, h = source.height;
            float tangent = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f);
            Transform t = cam.transform;
            _material.SetVector(RayFwd, t.forward);
            _material.SetVector(RayRight, t.right * (tangent * cam.aspect));
            _material.SetVector(RayUp, t.up * tangent);

            // the air's shade at half size, then the scene less it
            RenderTexture airAt = Get(w >> 1, h >> 1);
            airAt.filterMode = FilterMode.Point;
            Graphics.Blit(source, airAt, _material, Air);
            RenderTexture lit = Get(w, h);
            _material.SetTexture(AirTex, airAt);
            _material.SetVector(Texel2, new Vector4(1f / airAt.width, 1f / airAt.height, 0, 0));
            Graphics.Blit(source, lit, _material, Unshade);
            RenderTexture.ReleaseTemporary(airAt);

            // the bloom: half, then the levels down, then added back up
            int levelCount = (int)EnvConfig.Post.BloomLevels;
            RenderTexture half = Get(w >> 1, h >> 1);
            Run(lit, half, Blur, 0, (float)tone.Exposure, 0, 1);
            var levels = new RenderTexture[levelCount];
            for (int i = 0; i < levelCount; i++) levels[i] = Get(w >> (i + 2), h >> (i + 2));
            Run(half, levels[0], Blur, 0, 0, (float)(tone.BloomFrom ?? EnvConfig.Post.BloomFrom), 1);
            for (int i = 1; i < levelCount; i++) Run(levels[i - 1], levels[i], Blur, 0, 0, 0, 1);
            for (int i = levelCount - 1; i > 0; i--) Run(levels[i], levels[i - 1], BlurAdd, 1, 0, 0, (float)EnvConfig.Post.BloomSpread);

            // the sun's place on the picture: behind the camera or far off its edge there are no shafts
            float rays = 0;
            RenderTexture rayA = null, rayB = null;
            double shafts = Rig.Shafts;
            if (shafts > 0)
            {
                Vector3 toSun = new Vector3((float)air.Sun[0], (float)air.Sun[1], -(float)air.Sun[2]);
                Vector3 at = t.InverseTransformDirection(toSun);
                if (at.z > 0.05f)
                {
                    float x = at.x / at.z / (tangent * cam.aspect), y = at.y / at.z / tangent;
                    rays = (float)(shafts * Math.Min(1, Math.Max(0, (EnvConfig.Post.ShaftOff - Math.Max(Math.Abs(x), Math.Abs(y))) / (EnvConfig.Post.ShaftOff - 1))));
                    if (rays > 0)
                    {
                        _material.SetVector(SunId, new Vector4(x * 0.5f + 0.5f, y * 0.5f + 0.5f, 1, cam.aspect));
                        _material.SetVector(RangeId, new Vector4((float)EnvConfig.Post.ShaftSource, (float)EnvConfig.Post.ShaftAir, 0, 0));
                        rayA = Get(w >> 2, h >> 2);
                        rayB = Get(w >> 2, h >> 2);
                        Run(half, rayA, Shafts, 0, 0, 0, 0);
                        Run(rayA, rayB, Blur, 1, 0, 0, 1);
                    }
                }
            }

            _material.SetTexture(BloomTex, levels[0]);
            _material.SetTexture(ShaftsTex, rayB != null ? rayB : Texture2D.blackTexture);
            _material.SetVector(RangeId, new Vector4((float)EnvConfig.Post.ShaftSource, (float)EnvConfig.Post.ShaftAir, 0, 0));
            _material.SetFloat(SplitId, (float)tone.Split);
            _material.SetVector(ToneId, new Vector4((float)tone.Exposure, (float)tone.Contrast, (float)tone.Sigma, (float)tone.Gain));
            _material.SetVector(GradeId, new Vector4((float)tone.Saturation, (float)tone.Warmth, (float)(EnvConfig.Post.Bloom * tone.Bloom), (float)EnvConfig.Post.Vignette));
            _material.SetVector(LensId, new Vector4(tangent * cam.aspect, tangent, rays, 0));
            Graphics.Blit(lit, destination, _material, Frame);

            foreach (RenderTexture l in levels) RenderTexture.ReleaseTemporary(l);
            if (rayA != null) RenderTexture.ReleaseTemporary(rayA);
            if (rayB != null) RenderTexture.ReleaseTemporary(rayB);
            RenderTexture.ReleaseTemporary(half);
            RenderTexture.ReleaseTemporary(lit);
        }
    }
}
