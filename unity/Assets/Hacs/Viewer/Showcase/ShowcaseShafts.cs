using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (next20) The sun's shafts in the screen: under a weather whose finish asks for them (PlaceWeatherLook.ScreenShafts: the storm breaking over the meadow), the bright
    /// sky of the frame (the break in the cloud round the sun, its lit edges) smeared out from the sun's place on the screen, so each gap throws rays down over the land,
    /// as the owner's meadow reference has them. The volumetric march lights the air through the sun's shadow map and cookie, but its air thickened drew a brighter veil,
    /// not rays: these are the eye's rays, the break's light streaked toward it. A pass of URP's own render graph put in the view camera's frame from code
    /// (RenderPipelineManager.beginCameraRendering, as <see cref="ShowcaseVolumetric"/>), not a renderer feature on the pipeline's asset: nothing in the project's settings
    /// carries it. At a quarter of the frame's size: a mask, two smears of 24 samples, and the frame laid over (Places/Resources/ShowcaseShafts.shader).
    /// </summary>
    public sealed class ShowcaseShafts
    {
        private static readonly int SunId = Shader.PropertyToID("_HacsShaftSun"), TintId = Shader.PropertyToID("_HacsShaftTint"), StepId = Shader.PropertyToID("_HacsShaftStep"),
            MaskId = Shader.PropertyToID("_HacsShaftMask"), ReachId = Shader.PropertyToID("_HacsShaftReach");

        /// <summary>The sky's light a pixel must pass to throw a ray, as a share over the haze's light at the horizon; the run's length as a share of the way to the sun; the decay along it; the strength's scale.</summary>
        public static float Bright = 1.6f, Length = 0.85f, Decay = 0.965f, Gain = 0.22f;
        /// <summary>(round 2) How far from the sun's place on the screen the sky throws rays (screen heights; 0 anywhere): only the break.</summary>
        public static float Reach = 0.9f;
        /// <summary>Off everywhere (-hacsKnob ShowcaseShafts.Off=1).</summary>
        public static bool Off;

        private readonly Material _material;
        private readonly ShaftPass _pass;

        public bool Ready => _material != null;

        public ShowcaseShafts()
        {
            Shader shader = Shader.Find("Hacs/Showcase/Shafts");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _pass = new ShaftPass(_material);
        }

        /// <summary>
        /// Put the shafts in <paramref name="camera"/>'s frame at <paramref name="strength"/> (the finish's; 0 or less: none), from <paramref name="sun"/>, the sky's bright
        /// measured against <paramref name="horizon"/> (the haze's light, linear). None when the sun is behind the camera or far off the screen.
        /// </summary>
        public void Enqueue(Camera camera, Light sun, float strength, Color horizon)
        {
            if (_pass == null || Off || strength <= 0f || sun == null || !sun.enabled) return;
            Vector3 toSun = -sun.transform.forward;
            if (Vector3.Dot(toSun, camera.transform.forward) <= 0.05f) return;
            Vector3 at = camera.WorldToViewportPoint(camera.transform.position + toSun * 1000f);
            if (at.z <= 0f) return;
            // (fading as the sun's place goes more than a screen beyond the frame's edge)
            float off = Mathf.Max(Mathf.Max(-at.x, at.x - 1f), Mathf.Max(-at.y, at.y - 1f));
            float fade = 1f - Mathf.Clamp01((off - 0.5f) / 1.0f);
            if (fade <= 0f) return;
            Color s = sun.color * sun.intensity;
            float threshold = Bright * Mathf.Max(1e-3f, horizon.r * 0.2126f + horizon.g * 0.7152f + horizon.b * 0.0722f);
            _material.SetVector(SunId, new Vector4(at.x, at.y, strength * Gain * fade, threshold));
            _material.SetVector(TintId, new Vector4(s.r, s.g, s.b, Length));
            _material.SetFloat(ReachId, Reach);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer?.EnqueuePass(_pass);
        }

        public void Destroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Object.Destroy(_material); else Object.DestroyImmediate(_material);
        }

        private sealed class ShaftPass : ScriptableRenderPass
        {
            private readonly Material _material;

            private sealed class Data
            {
                public TextureHandle Source;
                public Material Material;
                public int Pass;
                public Vector4 Step;
                public TextureHandle Rays;
            }

            public ShaftPass(Material material)
            {
                _material = material;
                // (after the volumetric march: the rays over the lit air)
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || _material == null) return;
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = graph.GetTextureDesc(source);
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.depthBufferBits = DepthBits.None;
                TextureDesc small = desc;
                small.width = Mathf.Max(1, desc.width / 4);
                small.height = Mathf.Max(1, desc.height / 4);
                small.format = UnityEngine.Experimental.Rendering.GraphicsFormat.B10G11R11_UFloatPack32;
                small.name = "_HacsShaftsMask";
                TextureHandle mask = graph.CreateTexture(small);
                small.name = "_HacsShaftsSmear";
                TextureHandle smear = graph.CreateTexture(small);
                small.name = "_HacsShaftsRays";
                TextureHandle rays = graph.CreateTexture(small);
                desc.name = "_HacsShaftsColour";
                TextureHandle target = graph.CreateTexture(desc);

                void Blit(string name, TextureHandle from, TextureHandle to, int pass, Vector4 step, bool depth)
                {
                    using (var builder = graph.AddRasterRenderPass<Data>(name, out Data data))
                    {
                        data.Source = from; data.Material = _material; data.Pass = pass; data.Step = step;
                        builder.UseTexture(from, AccessFlags.Read);
                        if (depth && resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                        builder.UseAllGlobalTextures(true);
                        builder.SetRenderAttachment(to, 0, AccessFlags.Write);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                        {
                            context.cmd.SetGlobalVector(StepId, d.Step);
                            Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, d.Pass);
                        });
                    }
                }

                Blit("Hacs shafts mask", source, mask, 0, Vector4.zero, true);
                Blit("Hacs shafts smear", mask, smear, 1, new Vector4(1f, Decay, 0, 0), false);
                Blit("Hacs shafts smear finer", smear, rays, 1, new Vector4(1f / 24f, Decay, 0, 0), false);
                using (var builder = graph.AddRasterRenderPass<Data>("Hacs shafts over", out Data data))
                {
                    data.Source = source; data.Material = _material; data.Pass = 2;
                    builder.UseTexture(source, AccessFlags.Read);
                    builder.UseTexture(rays, AccessFlags.Read);
                    builder.SetRenderAttachment(target, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    data.Step = Vector4.zero;
                    data.Rays = rays;
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalTexture(MaskId, d.Rays);
                        Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, d.Pass);
                    });
                }
                resources.cameraColor = target;
            }
        }
    }
}
