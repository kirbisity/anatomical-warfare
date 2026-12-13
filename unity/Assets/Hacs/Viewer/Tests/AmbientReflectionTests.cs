using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Tests
{
    /// <summary>The scene's reflection is the place's ambient, not Unity's default skybox (the milky veil on skin in a dim place).</summary>
    public class AmbientReflectionTests
    {
        [Test]
        public void TrilightReflectsSkyUpGroundDownEquatorRound()
        {
            Color sky = new Color(0.1f, 0.12f, 0.2f), equator = new Color(0.05f, 0.05f, 0.06f), ground = new Color(0.02f, 0.02f, 0.01f);
            Assert.AreEqual(sky, AmbientReflection.ColourFor(Vector3.up, AmbientMode.Trilight, sky, equator, ground, Color.white));
            Assert.AreEqual(ground, AmbientReflection.ColourFor(Vector3.down, AmbientMode.Trilight, sky, equator, ground, Color.white));
            Assert.AreEqual(equator, AmbientReflection.ColourFor(Vector3.right, AmbientMode.Trilight, sky, equator, ground, Color.white));
            Assert.AreEqual(Color.gray, AmbientReflection.ColourFor(Vector3.up, AmbientMode.Flat, sky, equator, ground, Color.gray));
        }

        [Test]
        public void TheCubeFacesLookTheirWay()
        {
            Assert.Greater(AmbientReflection.Direction(CubemapFace.PositiveY, 0, 0).y, 0.99f);
            Assert.Less(AmbientReflection.Direction(CubemapFace.NegativeY, 0, 0).y, -0.99f);
            Assert.Greater(AmbientReflection.Direction(CubemapFace.PositiveX, 0, 0).x, 0.99f);
            Assert.Less(AmbientReflection.Direction(CubemapFace.NegativeZ, 0, 0).z, -0.99f);
        }

        [Test]
        public void TheOfficialLooksProbeIsRadianceUpBrighterThanDown()
        {
            var sh = new Vector4[9];
            sh[0] = new Vector4(1, 1, 1, 0);
            Color flat = AmbientReflection.ProbeRadiance(Vector3.up, sh);
            Assert.AreEqual(0.886227f / Mathf.PI, flat.r, 1e-5f, "a constant probe: its irradiance over pi");
            Assert.AreEqual(flat.r, AmbientReflection.ProbeRadiance(Vector3.forward, sh).r, 1e-5f);
            sh[1] = new Vector4(0.5f, 0.5f, 0.5f, 0);
            Assert.Greater(AmbientReflection.ProbeRadiance(Vector3.up, sh).g, AmbientReflection.ProbeRadiance(Vector3.down, sh).g);
            sh[2] = new Vector4(0.3f, 0, 0, 0);
            // (the coefficients are in the JS axes: +z there is -z here)
            Assert.Greater(AmbientReflection.ProbeRadiance(Vector3.back, sh).r, AmbientReflection.ProbeRadiance(Vector3.forward, sh).r);
        }

        [Test]
        public void PublishingReplacesTheDefaultSkybox_NotABakedSteelCube()
        {
            DefaultReflectionMode mode = RenderSettings.defaultReflectionMode;
            Texture custom = RenderSettings.customReflectionTexture;
            AmbientMode ambient = RenderSettings.ambientMode;
            Color light = RenderSettings.ambientLight;
            try
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.1f, 0.1f, 0.12f);
                AmbientReflection.Publish();
                Assert.AreEqual(DefaultReflectionMode.Custom, RenderSettings.defaultReflectionMode);
                Assert.NotNull(RenderSettings.customReflectionTexture, "the ambient's cube");
                var steel = new Cubemap(4, TextureFormat.RGBA32, false);
                RenderSettings.customReflectionTexture = steel;
                AmbientReflection.Publish();
                Assert.AreSame(steel, RenderSettings.customReflectionTexture, "a cube set by another (the showcase's probe) is kept");
                Object.DestroyImmediate(steel);
            }
            finally
            {
                RenderSettings.defaultReflectionMode = mode;
                RenderSettings.customReflectionTexture = custom;
                RenderSettings.ambientMode = ambient;
                RenderSettings.ambientLight = light;
            }
        }
    }
}
