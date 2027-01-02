using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (live3) The land's aerial perspective in the open air (Places/Resources/ShowcaseAerial.shader): what the camera sees through the place's haze as the page
    /// sees it, thick low down and thin high up, blue taken first, filled with the sky's own light at the horizon that way (brighter toward the sun), in the dome's
    /// units, so the far land melts into the sky ridge behind ridge. Under a weather whose finish asks for it (PlaceWeatherLook.Aerial), in place of Unity's fog on
    /// the land, which knows one colour and no height (the meadow's far hills stood as a flat blue-grey wall under a brighter horizon). One full-screen pass of
    /// URP's render graph, put in the view camera's frame from code (as <see cref="ShowcaseShafts"/>), before the volumetric march.
    /// </summary>
    public sealed class ShowcaseAerial
    {
        private static readonly int AerialId = Shader.PropertyToID("_HacsAerial"), TintId = Shader.PropertyToID("_HacsAerialTint"), MistId = Shader.PropertyToID("_HacsAerialMist");

        /// <summary>Live knobs over the finish's: the haze's, the clear air's and the light's gains; off everywhere (-hacsKnob ShowcaseAerial.Off=1).</summary>
        public static float Gain = 1f, Rayleigh = 1f, Light = 1f;
        public static bool Off;
        /// <summary>The weather's own air (WeatherPresets.AirTaken) times this: 0, the places' tuned haze alone, as before 12-26 (-hacsKnob ShowcaseAerial.Air=0).</summary>
        public static float Air = 1f;
        /// <summary>The fair weathers' white-blue (WeatherPresets.AirCool) times this (-hacsKnob ShowcaseAerial.Cool=0: the page's own horizon colour).</summary>
        public static float Cool = 1f;

        private static readonly int AirSkyId = Shader.PropertyToID("_HacsAirSky"), AirSkyTintId = Shader.PropertyToID("_HacsAirSkyTint");

        private readonly Material _material;
        private readonly AerialPass _pass;

        /// <summary>No pass in this frame: what mirrors the sky (Water.shader's standing rain) takes it as it is drawn.</summary>
        public static void NoSky() => Shader.SetGlobalVector(AirSkyId, Vector4.zero);

        public bool Ready => _material != null;

        public ShowcaseAerial()
        {
            Shader shader = Shader.Find("Hacs/Showcase/Aerial");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _pass = new AerialPass(_material);
        }

        /// <summary>
        /// Put the haze in <paramref name="camera"/>'s frame: <paramref name="air"/> x the haze's gain over the page's, y the clear air's, z the light's, w the share of the
        /// sun on the air; <paramref name="tint"/> rgb the air's light scaled, w the sky's horizon washed toward it; <paramref name="mist"/> the hollows' mist (x its
        /// extinction, y its height, z its floor).
        /// </summary>
        public void Enqueue(Camera camera, Vector4 air, Vector4 tint, Vector4 mist)
        {
            if (_pass == null || Off || air.x <= 0f) { NoSky(); return; }
            // (the sky as this pass will leave it, told to the water that mirrors it before the pass is drawn)
            Shader.SetGlobalVector(AirSkyId, new Vector4(air.w, mist.w, air.z * Light, 1f));
            Shader.SetGlobalVector(AirSkyTintId, tint);
            _material.SetVector(AerialId, new Vector4(air.x * Gain, air.y * Rayleigh, air.z * Light, air.w));
            _material.SetVector(TintId, tint);
            _material.SetVector(MistId, mist);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer?.EnqueuePass(_pass);
        }

        public void Destroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Object.Destroy(_material); else Object.DestroyImmediate(_material);
        }

        private sealed class AerialPass : ScriptableRenderPass
        {
            private readonly Material _material;

            private sealed class Data
            {
                public TextureHandle Source;
                public Material Material;
            }

            public AerialPass(Material material)
            {
                _material = material;
                // (before the volumetric march: its shafts stand in the near air over the haze)
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || _material == null) return;
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = graph.GetTextureDesc(source);
                desc.name = "_HacsAerialColour";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.depthBufferBits = DepthBits.None;
                TextureHandle target = graph.CreateTexture(desc);
                using (var builder = graph.AddRasterRenderPass<Data>("Hacs aerial perspective", out Data data))
                {
                    data.Source = source;
                    data.Material = _material;
                    builder.UseTexture(source, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(target, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, 0));
                }
                resources.cameraColor = target;
            }
        }
    }
}
