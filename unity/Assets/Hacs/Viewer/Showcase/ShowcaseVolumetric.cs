using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The showcase's volumetric light (slice F2, the profile's <c>volumetric</c> switch): a pass of URP's own render graph, put in the view camera's frame before
    /// the post effects, that ray-marches the air of each pixel (<c>Shaders/Volumetric.shader</c>) and lights it by the sun through the sun's cascaded shadow map:
    /// real shafts in three dimensions where the crowns, trunks and men stand in the sun's way, the mist bright toward the sun (Henyey-Greenstein). The page
    /// draws its shafts in the screen's two dimensions from a cover map; the pass is the showcase's own, not a port.
    /// The air is the look's (<see cref="ShowcaseLook.Air"/>: its extinction at the ground, its height, its forward scatter) and the profile's strength.
    /// </summary>
    public sealed class ShowcaseVolumetric
    {
        private static readonly int AirId = Shader.PropertyToID("_HacsVolAir"), LightId = Shader.PropertyToID("_HacsVolLight"), SkyId = Shader.PropertyToID("_HacsVolSky"), MarchId = Shader.PropertyToID("_HacsVolMarch"), WispId = Shader.PropertyToID("_HacsVolWisp");

        private readonly Material _material;
        private readonly LightPass _pass;
        private uint _frame;

        /// <summary>A still's march (L0's stills): the noise's frame held at this (0 to 63), so two stills of one moment are the same; null: it moves on each frame.</summary>
        public static int? Held;

        public bool Ready => _material != null;

        /// <summary>(Slice V1, 60 fps) March at half the picture's size and lay it over the picture by depth (a quarter of the march's cost: 56 steps a pixel at
        /// 1080p took 4.4 ms of the frame). False: every pixel its own march.</summary>
        public bool Half { get => _pass != null && _pass.Half; set { if (_pass != null) _pass.Half = value; } }

        public ShowcaseVolumetric(Shader shader)
        {
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _pass = new LightPass(_material);
        }

        /// <summary>Set the air for this frame: the look's, lit by <paramref name="sun"/> (its colour and strength), the sky's light <paramref name="sky"/>, at <paramref name="strength"/> (the profile's).</summary>
        public void Set(ShowcaseAir air, Light sun, Color sky, float ground, float strength)
        {
            if (_material == null) return;
            Color s = sun != null && sun.enabled ? sun.color * sun.intensity : Color.black;
            _material.SetVector(AirId, new Vector4(air.Extinction, air.Height, ground, air.Forward));
            _material.SetVector(LightId, new Vector4(s.r * air.Sun * strength, s.g * air.Sun * strength, s.b * air.Sun * strength, air.Dims));
            _material.SetVector(SkyId, new Vector4(sky.r * air.Sky * strength, sky.g * air.Sky * strength, sky.b * air.Sky * strength, air.Steps));
            _material.SetVector(WispId, new Vector4(air.Even, air.Wisp, Mathf.Max(0.001f, air.WispScale), Shader.GetGlobalVector("_HacsWind").y));
            _material.SetVector(MarchId, new Vector4(air.Reach, Held ?? (int)(_frame++ % 64), air.SkyShare, air.Shade));
        }

        /// <summary>Put the pass in this camera's frame (from RenderPipelineManager.beginCameraRendering).</summary>
        public void Enqueue(Camera camera)
        {
            if (_pass == null) return;
            var data = camera.GetUniversalAdditionalCameraData();
            data.scriptableRenderer?.EnqueuePass(_pass);
        }

        public void Destroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Object.Destroy(_material); else Object.DestroyImmediate(_material);
        }

        private sealed class LightPass : ScriptableRenderPass
        {
            private static readonly int HalfId = Shader.PropertyToID("_HacsVolHalf"), HalfSizeId = Shader.PropertyToID("_HacsVolHalfSize");
            private readonly Material _material;
            public bool Half = true;

            private sealed class Data
            {
                public TextureHandle Source;
                public Material Material;
                public int Pass;
            }

            public LightPass(Material material)
            {
                _material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || _material == null) return;
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = graph.GetTextureDesc(source);
                desc.name = "_HacsVolumetricColour";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.depthBufferBits = DepthBits.None;
                TextureHandle target = graph.CreateTexture(desc);
                bool half = Half && desc.width > 1 && desc.height > 1;
                if (half)
                {
                    TextureDesc small = desc;
                    small.name = "_HacsVolumetricHalf";
                    small.width = desc.width / 2;
                    small.height = desc.height / 2;
                    small.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
                    TextureHandle march = graph.CreateTexture(small);
                    _material.SetVector(HalfSizeId, new Vector4(small.width, small.height, 1f / small.width, 1f / small.height));
                    using (var builder = graph.AddRasterRenderPass<Data>("Hacs volumetric march", out Data data))
                    {
                        data.Source = source;
                        data.Material = _material;
                        data.Pass = 1;
                        if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                        builder.UseAllGlobalTextures(true);
                        builder.SetRenderAttachment(march, 0, AccessFlags.Write);
                        builder.SetGlobalTextureAfterPass(march, HalfId);
                        builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, new Vector4(1, 1, 0, 0), d.Material, d.Pass));
                    }
                }
                using (var builder = graph.AddRasterRenderPass<Data>("Hacs volumetric light", out Data data))
                {
                    data.Source = source;
                    data.Material = _material;
                    data.Pass = half ? 2 : 0;
                    builder.UseTexture(source, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    // (the sun's shadow map is a global the shadow pass leaves: read here; so is the half-size march)
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(target, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, d.Pass));
                }
                resources.cameraColor = target;
            }
        }
    }

    /// <summary>A look's air for the volumetric light (<see cref="ShowcaseVolumetric"/>). Serializable: a place family's asset keeps its look (L0, Places/PlaceFamily).</summary>
    [System.Serializable]
    public struct ShowcaseAir
    {
        /// <summary>Extinction at the ground (1/m: 3.9 over the visibility in m; in the open air the share of the place's own haze) and the scale height it thins over (m).</summary>
        public float Extinction, Height;
        /// <summary>Henyey-Greenstein anisotropy: 0 even, toward 1 the light scattered on ahead (the mist white toward the sun).</summary>
        public float Forward;
        /// <summary>The sun's and the sky's light scattered, as shares of the sun's colour x strength and of the sky ambient.</summary>
        public float Sun, Sky;
        /// <summary>The share of the air's extinction applied to the scene behind it (the look's fog already dims it).</summary>
        public float Dims;
        /// <summary>The farthest the march goes (m), its steps, the sky's share of it, and the share of the sun the scene's own haze already lights the air with (the march adds the difference).</summary>
        public float Reach, Steps, SkyShare, Shade;
        /// <summary>F4: the share of the sun's light scattered evenly to every side (a shaft seen from its side still shows; the rest goes on ahead, <see cref="Forward"/>), and the mist's own unevenness: how much its thickness varies (0 none, 1 from nothing to double) and over what scale (1/m), drifting on the wind.</summary>
        public float Even, Wisp, WispScale;
    }
}
