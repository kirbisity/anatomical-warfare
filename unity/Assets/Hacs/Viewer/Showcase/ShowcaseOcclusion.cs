using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The phone tier's ambient occlusion (Places/Resources/ShowcaseOcclusion.shader): from the depth alone, at half size, laid over the opaque picture before the
    /// transparents and the haze. Its radius is held in metres and in the screen, its blur keeps to one depth, it is gentler on what is close to the lens, and it takes
    /// the sky's light only, not the sun's. In place of URP's feature there, which has none of these and needs the men drawn once more to have the last. The PC keeps URP's.
    /// </summary>
    public sealed class ShowcaseOcclusion
    {
        /// <summary>The widest reach in metres, whatever the finish asks (its 0.8 is the PC's, read under the light), and as a share of the picture's height.</summary>
        public static float RadiusMost = 0.28f, ScreenMost = 0.06f;
        /// <summary>How much of the sun's light is kept; the share of the strength at <see cref="NearFrom"/> m, whole by <see cref="NearTo"/>; gone at <see cref="Far"/>.</summary>
        public static float SunKept = 0.9f, Close = 0.5f, NearFrom = 1.5f, NearTo = 6f, Far = 60f;

        private static readonly int AoId = Shader.PropertyToID("_HacsAo"), SizeId = Shader.PropertyToID("_HacsAoSize"), RangeId = Shader.PropertyToID("_HacsAoRange");

        private readonly Material _material;
        private readonly OcclusionPass _pass;

        public bool Ready => _material != null;

        public ShowcaseOcclusion()
        {
            Shader shader = Shader.Find("Hacs/Showcase/Occlusion");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _pass = new OcclusionPass(_material);
        }

        public void Enqueue(Camera camera, float strength, float radius)
        {
            if (_pass == null || strength <= 0f || radius <= 0f) return;
            _material.SetVector(AoId, new Vector4(Mathf.Min(radius, RadiusMost), ScreenMost, strength, SunKept));
            _material.SetVector(RangeId, new Vector4(NearFrom, NearTo, Close, Far));
            camera.GetUniversalAdditionalCameraData().scriptableRenderer?.EnqueuePass(_pass);
        }

        public void Destroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Object.Destroy(_material); else Object.DestroyImmediate(_material);
        }

        private sealed class OcclusionPass : ScriptableRenderPass
        {
            private readonly Material _material;

            private sealed class Data
            {
                public TextureHandle Source;
                public Material Material;
                public int Pass;
            }

            public OcclusionPass(Material material)
            {
                _material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || _material == null || !resources.cameraDepthTexture.IsValid()) return;
                TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
                desc.width = Mathf.Max(1, desc.width / 2);
                desc.height = Mathf.Max(1, desc.height / 2);
                desc.format = GraphicsFormat.R16G16_SFloat;
                desc.msaaSamples = MSAASamples.None;
                desc.clearBuffer = false;
                desc.name = "_HacsOcclusion";
                TextureHandle open = graph.CreateTexture(desc);
                desc.name = "_HacsOcclusionBlur";
                TextureHandle blurred = graph.CreateTexture(desc);
                _material.SetVector(SizeId, new Vector4(desc.width, desc.height, 1f / desc.width, 1f / desc.height));
                Draw(graph, resources, "Hacs occlusion", resources.cameraDepthTexture, open, 0);
                Draw(graph, resources, "Hacs occlusion blur", open, blurred, 1);
                Draw(graph, resources, "Hacs occlusion over the picture", blurred, resources.activeColorTexture, 2);
            }

            private void Draw(RenderGraph graph, UniversalResourceData resources, string name, TextureHandle source, TextureHandle target, int pass)
            {
                using (var builder = graph.AddRasterRenderPass<Data>(name, out Data data))
                {
                    data.Source = source;
                    data.Material = _material;
                    data.Pass = pass;
                    builder.UseTexture(source, AccessFlags.Read);
                    if (pass == 2) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.UseAllGlobalTextures(true);
                    // (the last is blended over the picture: what is there is read)
                    builder.SetRenderAttachment(target, 0, pass == 2 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, d.Pass));
                }
            }
        }
    }
}
