using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice L1, the official look's air against Tests/Golden/envair.json (unity/Tools~/golden/envair.mjs): the shared noise picture, the air state of the field, Sarhu (clear dusk and the level's
    /// mist), the field under overcast, rain and dust, and a night; the sky table (bytes exact), the sky's radiance and the table as the light probe reads it, the tone curve's constants and the
    /// camera's meter, the light probe's nine coefficients and probe-lite's skies and halls, the gusts and the cloud's share of the sun over time. The JS's own code (or its text) made every number.
    /// </summary>
    public class EnvAirTests
    {
        private const double Scalar = 1e-12;

        [Serializable] private class Golden
        {
            public int skyAcross, skyUp;
            public string directions, looks;
            public Scenario[] scenarios;
            public ProbeG[] probes;
            public NoiseG noise;
            public WorldG[] world;
        }

        [Serializable] private class Scenario
        {
            public string name, place, weather, scalars, table, radiance, skyAt, tone, exposures, sh;
            public double sunAzimuth, sunElevation, probeIntensity;
            public int nightFlag;
        }

        [Serializable] private class ProbeG { public string kind, name, spot, sh; }
        [Serializable] private class NoiseG { public string floatSha256, byteSha256, texels, reads, lattice; public int[] picks; }
        [Serializable] private class WorldG { public string place, weather, wind, rows; public double strength; }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "envair.json")));

        private static double[] F64(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new double[bytes.Length / 8];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static float[] F32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static double MaxDiff(double[] want, double[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": count");
            double worst = 0;
            for (int i = 0; i < want.Length; i++)
            {
                // (a NaN the JS holds, an undefined it stored in a Float64Array, must be a NaN here too)
                if (double.IsNaN(want[i]) && double.IsNaN(got[i])) continue;
                double d = Math.Abs(want[i] - got[i]);
                worst = Math.Max(worst, double.IsNaN(d) ? double.PositiveInfinity : d);
            }
            return worst;
        }

        private static double[][] Directions()
        {
            double[] d = F64(G.directions);
            var list = new double[d.Length / 3][];
            for (int i = 0; i < list.Length; i++) list[i] = new[] { d[i * 3], d[i * 3 + 1], d[i * 3 + 2] };
            return list;
        }

        /// <summary>The weather and day a golden scenario names, as the page picks them.</summary>
        private static void Of(Scenario s, out EnvPlace place, out EnvWeather weather)
        {
            EnvPlace own = EnvPlaces.Place(s.place);
            switch (s.name)
            {
                case "sarhuMist": weather = EnvPlaces.Mist(8, 80, 0.7); break;
                case "fieldOvercast": weather = EnvLookup.Weather("overcast"); break;
                case "fieldRain": weather = EnvLookup.Weather("rain"); break;
                case "fieldDust": weather = EnvLookup.Weather("dust"); break;
                default: weather = own.OwnWeather; break;
            }
            place = EnvPlaces.Day(own, weather);
        }

        [Test]
        public void TheNoisePictureIsTheJsOwn()
        {
            float[] values = AirNoise.Values();
            var bytes = new byte[values.Length * 4];
            Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            Assert.AreEqual(G.noise.floatSha256, Hex(SHA256.Create().ComputeHash(bytes)), "the 262,144 float32 values, bit for bit");
            Assert.AreEqual(G.noise.byteSha256, Hex(SHA256.Create().ComputeHash(AirNoise.Bytes())), "the 8-bit picture the shaders read");
            float[] texels = F32(G.noise.texels);
            for (int i = 0; i < G.noise.picks.Length; i++)
                for (int c = 0; c < 4; c++) Assert.AreEqual(texels[i * 4 + c], values[G.noise.picks[i] * 4 + c], "texel " + G.noise.picks[i] + " channel " + c);
            double[] reads = F64(G.noise.reads);
            double worst = 0;
            for (int i = 0; i < reads.Length; i += 4) worst = Math.Max(worst, Math.Abs(reads[i + 3] - AirNoise.At(reads[i], reads[i + 1], (int)reads[i + 2])));
            double[] lattice = F64(G.noise.lattice);
            double worstLattice = 0;
            for (int i = 0; i < lattice.Length; i += 6)
            {
                double x = lattice[i], z = lattice[i + 1];
                int k = i / 6;
                worstLattice = Math.Max(worstLattice, Math.Abs(lattice[i + 2] - AirNoise.ValueNoise(x, z, 23 + k)));
                worstLattice = Math.Max(worstLattice, Math.Abs(lattice[i + 3] - AirNoise.ValueNoise(x, z, 5, 16)));
                worstLattice = Math.Max(worstLattice, Math.Abs(lattice[i + 4] - AirNoise.Fbm(x, z, 29 + k, 5, true)));
                worstLattice = Math.Max(worstLattice, Math.Abs(lattice[i + 5] - AirNoise.Fbm(x, z, 13, 4, false, 16)));
            }
            Debug.Log("[envair] noise: envNoiseAt max diff " + worst + ", lattice noise max diff " + worstLattice);
            Assert.LessOrEqual(worst, Scalar);
            Assert.LessOrEqual(worstLattice, Scalar);
        }

        private static string Hex(byte[] bytes)
        {
            var sb = new System.Text.StringBuilder();
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        [Test]
        public void TheAirStateTableAndScalarsAreTheJsOwn()
        {
            double worstAll = 0;
            int exactTables = 0;
            foreach (Scenario s in G.scenarios)
            {
                Of(s, out EnvPlace place, out EnvWeather weather);
                EnvAirState air = EnvAir.State(place, weather);
                byte[] want = Convert.FromBase64String(s.table);
                Assert.AreEqual(want.Length, air.Table.Length, s.name + " table size");
                int differing = 0;
                for (int i = 0; i < want.Length; i++) if (want[i] != air.Table[i]) differing++;
                Assert.AreEqual(0, differing, s.name + ": the sky table's bytes (64 x 32 x 4)");
                if (differing == 0) exactTables++;
                Assert.AreEqual(s.nightFlag, air.Night != null ? 1 : 0, s.name + " night");
                double[] got = Group(air);
                double worst = MaxDiff(F64(s.scalars), got, s.name + " scalars");
                worstAll = Math.Max(worstAll, worst);
                Assert.LessOrEqual(worst, Scalar, s.name + ": the air state's scalars");
            }
            Debug.Log("[envair] air state: " + G.scenarios.Length + " scenarios, " + exactTables + " sky tables byte-exact, scalars max diff " + worstAll);
        }

        private static double[] Group(EnvAirState a)
        {
            var list = new System.Collections.Generic.List<double>();
            list.AddRange(a.Sun); list.Add(a.SunMass); list.Add(a.SunShare); list.Add(a.HazeDepth); list.Add(a.Cover); list.AddRange(a.Form); list.Add(a.Gloom); list.Add(a.Lid);
            list.AddRange(a.Overcast); list.Add(a.HazeHeight); list.Add(a.Visibility); list.Add(a.Strewn); list.Add(a.Extinction);
            list.AddRange(a.HazeHue); list.AddRange(a.Rayleigh); list.AddRange(a.SunColour); list.AddRange(a.SkyLight); list.AddRange(a.Horizon); list.AddRange(a.Bounce);
            list.AddRange(a.CloudLit); list.AddRange(a.CloudDark);
            return list.ToArray();
        }

        [Test]
        public void TheSkyRadianceAndTheTableAsTheProbeReadsItAreTheJsOwn()
        {
            double[][] dirs = Directions();
            double worstRadiance = 0, worstAt = 0;
            foreach (Scenario s in G.scenarios)
            {
                Of(s, out EnvPlace place, out EnvWeather weather);
                EnvAirState air = EnvAir.State(place, weather);
                var rgb = new double[3];
                var radiance = new System.Collections.Generic.List<double>();
                foreach (double[] d in dirs)
                {
                    if (d[1] < 0) continue;
                    EnvAir.SkyRadiance(air, d[0], d[1], d[2], rgb);
                    radiance.AddRange(rgb);
                }
                worstRadiance = Math.Max(worstRadiance, MaxDiff(F64(s.radiance), radiance.ToArray(), s.name + " radiance"));
                var at = new System.Collections.Generic.List<double>();
                foreach (double[] d in dirs)
                {
                    EnvAir.SkyAt(air, d[0], d[1], d[2], rgb);
                    at.AddRange(rgb);
                }
                worstAt = Math.Max(worstAt, MaxDiff(F64(s.skyAt), at.ToArray(), s.name + " skyAt"));
            }
            Debug.Log("[envair] sky radiance max diff " + worstRadiance + ", envSkyAt max diff " + worstAt);
            Assert.LessOrEqual(worstRadiance, Scalar);
            Assert.LessOrEqual(worstAt, Scalar);
        }

        [Test]
        public void TheToneCurveAndTheMeterAreTheJsOwn()
        {
            double[] looks = F64(G.looks);
            double worst = 0;
            foreach (Scenario s in G.scenarios)
            {
                Of(s, out EnvPlace place, out EnvWeather weather);
                EnvAirState air = EnvAir.State(place, weather);
                EnvTone tone = EnvToneMath.Of(air, weather, place);
                double[] got = { tone.Ground, tone.Hazed, tone.Stops, tone.SkyShare, tone.Exposure, tone.Contrast, tone.Sigma, tone.Gain, tone.Saturation, tone.Warmth, tone.Split, tone.Bloom, tone.BloomFrom ?? double.NaN };
                worst = Math.Max(worst, MaxDiff(F64(s.tone), got, s.name + " tone"));
                var exposures = new System.Collections.Generic.List<double>();
                for (int i = 0; i < looks.Length; i += 2) exposures.Add(EnvToneMath.Meter(tone, air, looks[i], looks[i + 1]));
                tone.AirShare = 0.6;
                for (int i = 0; i < 8; i += 2) exposures.Add(EnvToneMath.Meter(tone, air, looks[i], looks[i + 1]));
                worst = Math.Max(worst, MaxDiff(F64(s.exposures), exposures.ToArray(), s.name + " exposures"));
            }
            Debug.Log("[envair] tone and meter max diff " + worst);
            Assert.LessOrEqual(worst, Scalar);
        }

        [Test]
        public void TheLightProbeIsTheJsOwn()
        {
            double worst = 0;
            foreach (Scenario s in G.scenarios)
            {
                Of(s, out EnvPlace place, out EnvWeather weather);
                EnvAirState air = EnvAir.State(place, weather);
                double[] sh = ProbeLite.Project((double x, double y, double z, double[] o) => EnvAir.SkyAt(air, x, y, z, o));
                worst = Math.Max(worst, MaxDiff(F64(s.sh), sh, s.name + " sh"));
                Assert.AreEqual(s.probeIntensity, place.MeterSky ?? 1, 0, s.name + " probe intensity");
            }
            double[][] dirs = Directions();
            double[] sunDir = Normalised(EnvTables.SunDirection);
            var rgb = new double[3];
            foreach (ProbeG p in G.probes)
            {
                var spot = new System.Collections.Generic.List<double>();
                double[] sh;
                if (p.kind == "sky")
                {
                    ProbeSky sky = EnvLookup.Sky(p.name);
                    foreach (double[] d in dirs) { ProbeLite.Sky(sky, d[0], d[1], d[2], sunDir, true, rgb); spot.AddRange(rgb); }
                    sh = ProbeLite.Project((double x, double y, double z, double[] o) => ProbeLite.Sky(sky, x, y, z, sunDir, false, o));
                }
                else
                {
                    ProbeHall hall = EnvLookup.Hall(p.name);
                    foreach (double[] d in dirs) { ProbeLite.Hall(hall, d[0], d[1], d[2], rgb); spot.AddRange(rgb); }
                    sh = ProbeLite.Project((double x, double y, double z, double[] o) => ProbeLite.Hall(hall, x, y, z, o));
                }
                worst = Math.Max(worst, MaxDiff(F64(p.spot), spot.ToArray(), p.name + " spot"));
                worst = Math.Max(worst, MaxDiff(F64(p.sh), sh, p.name + " sh"));
            }
            Debug.Log("[envair] light probe (" + G.scenarios.Length + " airs, " + G.probes.Length + " skies and halls) max diff " + worst);
            Assert.LessOrEqual(worst, Scalar);
        }

        private static double[] Normalised(double[] v)
        {
            double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            return new[] { v[0] / n, v[1] / n, v[2] / n };
        }

        [Test]
        public void TheGustsAndTheCloudsShareOfTheSunAreTheJsOwn()
        {
            double worst = 0;
            foreach (WorldG w in G.world)
            {
                EnvPlace own = EnvPlaces.Place(w.place);
                EnvWeather weather = w.weather == "clear" ? own.OwnWeather : EnvLookup.Weather(w.weather);
                EnvPlace place = EnvPlaces.Day(own, weather);
                EnvAirState air = EnvAir.State(place, weather);
                EnvWind base_ = EnvPlaces.WindOf(w.place);
                double[] wind = { base_.X, base_.Z, base_.Speed * weather.Wind, Math.Min(1, base_.Gust + weather.Gust) };
                worst = Math.Max(worst, MaxDiff(F64(w.wind), wind, w.place + " wind"));
                double strength = EnvConfig.Clouds.Shadow * (1 - air.Lid);
                Assert.AreEqual(w.strength, strength, Scalar);
                double[] rows = F64(w.rows);
                for (int i = 0; i < 20; i++)
                {
                    double[] r = new double[8];
                    Array.Copy(rows, i * 8, r, 0, 8);
                    double time = r[0];
                    double aloft = wind[2] * EnvConfig.Clouds.Aloft * time / EnvConfig.Clouds.Scale;
                    double tx = wind[0] * aloft, tz = wind[1] * aloft;
                    double px = Math.Sin(i) * 30, pz = Math.Cos(i * 2) * 30;
                    double[] got =
                    {
                        time, EnvClouds.GustAt(wind[0], wind[1], wind[2], wind[3], time, 0, 0), EnvClouds.GustAt(wind[0], wind[1], wind[2], wind[3], time, px, pz),
                        EnvClouds.ShareAt(air, tx, tz, strength), EnvClouds.ShareAt(air, tx, tz, strength, px, 1.2, pz),
                        EnvClouds.DepthAt(air, tx + 0.31, tz - 0.2), EnvClouds.DepthAt(air, tx + 0.31, tz - 0.2, true), EnvClouds.BroadAt(tx + 0.7, tz + 0.1),
                    };
                    worst = Math.Max(worst, MaxDiff(r, got, w.place + " row " + i));
                }
            }
            Debug.Log("[envair] gusts and cloud share max diff " + worst);
            Assert.LessOrEqual(worst, Scalar);
        }

        [TestCase("Hacs/SkyEnv")]
        [TestCase("Hacs/EnvPost")]
        [TestCase("Hacs/SteelCube")]
        [TestCase("Hacs/Skinned")]
        [TestCase("Hacs/Instanced")]
        [TestCase("Hacs/SkinnedHorse")]
        [TestCase("Hacs/Ground")]
        [TestCase("Hacs/Props")]
        [TestCase("Hacs/Face")]
        [TestCase("Hacs/Helm")]
        [TestCase("Hacs/Armour")]
        public void TheShadersCompile(string name)
        {
            Shader shader = Shader.Find(name);
            Assert.IsNotNull(shader, name);
            var messages = new System.Text.StringBuilder();
            foreach (var m in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) messages.AppendLine(m.file + "(" + m.line + "): " + m.message);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), name + ": " + messages);
        }

        [Test]
        public void TheShaderConstantsAreTheConfigs()
        {
            // the include's #defines are generated from the same ENV (unity/Tools~/gen-envconfig.mjs); here, that the file says what the C# constants say
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Shaders", "HacsEnvConfig.g.cginc"));
            Assert.That(text, Does.Contain("#define HACS_SKY_MOST " + EnvConfig.Sky.Most.ToString("0.0###############", System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(text, Does.Contain("#define HACS_HAZE_G " + EnvConfig.Air.HazeForward.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(text, Does.Contain("#define HACS_FRAME_STEPS 14.0"));
            Assert.AreEqual(14.0, EnvConfig.Air.FrameSteps);
        }
    }
}
