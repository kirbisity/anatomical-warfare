using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>
    /// Lane 5 (light, shaders, effects): the quality steps, the battle camera's shadow reach and cascades, the player's choice from the prefs, dynamic resolution,
    /// the gun smoke's rules and its system, and the weather hooks.
    /// </summary>
    public sealed class LaneFxTests
    {
        private static readonly LookQuality[] Steps = { LookQuality.Low, LookQuality.Medium, LookQuality.High };

        [Test]
        public void EachStepSpendsMoreThanTheOneBelow()
        {
            for (int i = 1; i < Steps.Length; i++)
            {
                QualitySpec lo = QualityRules.For(Steps[i - 1]), hi = QualityRules.For(Steps[i]);
                Assert.AreEqual(Steps[i], hi.Quality);
                Assert.GreaterOrEqual(hi.Msaa, lo.Msaa, "msaa " + hi.Quality);
                Assert.Greater(hi.Cascades, lo.Cascades, "cascades " + hi.Quality);
                Assert.GreaterOrEqual(hi.ShadowResolution, lo.ShadowResolution, "shadow map " + hi.Quality);
                Assert.Greater(hi.ShadowReach, lo.ShadowReach, "reach " + hi.Quality);
                Assert.Greater(hi.Particles, lo.Particles, "particles " + hi.Quality);
                Assert.Greater(hi.SmokeMost, lo.SmokeMost, "smoke " + hi.Quality);
                Assert.Greater(hi.WeatherMost, lo.WeatherMost, "weather " + hi.Quality);
                Assert.GreaterOrEqual(hi.RenderScale, lo.RenderScale, "scale " + hi.Quality);
            }
        }

        [Test]
        public void ThePhoneStepDropsTheDearEffectsAndThePostStaysSubtle()
        {
            QualitySpec low = QualityRules.For(LookQuality.Low);
            Assert.IsFalse(low.Ssao);
            Assert.IsFalse(low.MotionBlur);
            Assert.IsFalse(low.Volumetric);
            Assert.AreEqual(1, low.Msaa);
            Assert.AreEqual(0f, low.GrainGain);
            Assert.LessOrEqual(low.RenderScale, 0.8f);
            foreach (LookQuality q in Steps)
            {
                QualitySpec s = QualityRules.For(q);
                Assert.LessOrEqual(s.VignetteMost, 0.2f, "vignette light at " + q);
                Assert.Less(s.BloomGain, 1f, "bloom kept under the look's at " + q);
                Assert.Greater(s.BloomGain, 0f, "bloom still there at " + q);
                Assert.LessOrEqual(s.ShadowReach, s.ShadowReachMost, q.ToString());
                Assert.Less(s.RenderScaleLeast, s.RenderScale + 1e-6f, q.ToString());
            }
        }

        [Test]
        public void TheCascadesHoldTheDuelInTheFirstAndRiseInOrder()
        {
            foreach (LookQuality q in Steps)
            {
                QualitySpec s = QualityRules.For(q);
                foreach (float reach in new[] { s.ShadowReach, (s.ShadowReach + s.ShadowReachMost) * 0.5f, s.ShadowReachMost })
                {
                    float[] split = QualityRules.Splits(s.Cascades, reach);
                    Assert.AreEqual(s.Cascades - 1, split.Length, q + " at " + reach);
                    for (int i = 0; i < split.Length; i++)
                    {
                        Assert.Greater(split[i], 0f);
                        Assert.Less(split[i], 1f);
                        if (i > 0) Assert.Greater(split[i], split[i - 1], q + " split " + i + " at " + reach);
                    }
                    Assert.GreaterOrEqual(split[0] * reach, 3.5f, "the first cascade covers the duel at " + q + ", " + reach + " m");
                }
            }
            Assert.AreEqual(0, QualityRules.Splits(1, 50f).Length);
        }

        [Test]
        public void TheShadowReachFollowsTheBattleCamera()
        {
            QualitySpec s = QualityRules.For(LookQuality.Medium);
            Assert.AreEqual(s.ShadowReach, QualityRules.ShadowReach(s, 5f, 1f), 1e-4f, "a duel close: the step's own reach");
            float mid = QualityRules.ShadowReach(s, 40f, 20f);
            Assert.AreEqual(66f, mid, 1e-4f, "camera + the fight's radius + 6 m");
            Assert.AreEqual(s.ShadowReachMost, QualityRules.ShadowReach(s, 400f, 60f), 1e-4f, "capped");
            Assert.LessOrEqual(QualityRules.ShadowReach(s, 10f, 1f), QualityRules.ShadowReach(s, 30f, 1f));
        }

        [Test]
        public void TheChoiceIsThePrefsOrTheTiersDefault()
        {
            QualityChoice none = QualityRules.Choose(k => null, false);
            Assert.AreEqual(LookQuality.High, none.Quality);
            Assert.IsFalse(none.FromPrefs);
            Assert.IsTrue(none.MotionBlur);
            Assert.IsFalse(none.DynamicResolution);
            QualityChoice phone = QualityRules.Choose(null, true);
            Assert.AreEqual(LookQuality.Low, phone.Quality);
            Assert.IsTrue(phone.DynamicResolution);

            var prefs = new Dictionary<string, string> { [QualityRules.QualityKey] = "1", [QualityRules.MotionBlurKey] = "0", [QualityRules.DynamicResolutionKey] = "1" };
            QualityChoice set = QualityRules.Choose(k => prefs.TryGetValue(k, out string v) ? v : null, false);
            Assert.AreEqual(LookQuality.Medium, set.Quality);
            Assert.IsTrue(set.FromPrefs);
            Assert.IsFalse(set.MotionBlur);
            Assert.IsTrue(set.DynamicResolution);

            prefs[QualityRules.QualityKey] = "Low";
            Assert.AreEqual(LookQuality.Low, QualityRules.Choose(k => prefs.TryGetValue(k, out string v) ? v : null, false).Quality);
            prefs[QualityRules.QualityKey] = "ultra";
            QualityChoice bad = QualityRules.Choose(k => prefs.TryGetValue(k, out string v) ? v : null, true);
            Assert.AreEqual(LookQuality.Low, bad.Quality, "an unknown word keeps the tier's default");
            Assert.IsFalse(bad.FromPrefs);
        }

        [Test]
        public void DynamicResolutionStepsDownUnderLoadAndBackWhenThereIsRoom()
        {
            var d = new DynamicScale(0.6f, 1f, 16.6f);
            for (int i = 0; i < 400; i++) d.Frame(30f);
            Assert.AreEqual(0.6f, d.Scale, 1e-4f, "down to the least, no further");
            float before = d.Scale;
            for (int i = 0; i < 5; i++) d.Frame(5f);
            Assert.AreEqual(before, d.Scale, 1e-4f, "one quick frame does not move it");
            for (int i = 0; i < 2000; i++) d.Frame(5f);
            Assert.AreEqual(1f, d.Scale, 1e-4f, "back up to the most");
            var steady = new DynamicScale(0.6f, 1f, 16.6f);
            for (int i = 0; i < 1000; i++) steady.Frame(15f);
            Assert.AreEqual(1f, steady.Scale, 1e-4f, "inside the budget it holds");
        }

        [Test]
        public void GunsSmokeAndBowsDoNot()
        {
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("matchlock"));
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("Musket"));
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("arquebus"));
            Assert.AreEqual(GunKind.Cannon, SmokeRules.KindOf("cannon"));
            Assert.AreEqual(GunKind.Cannon, SmokeRules.KindOf("culverin"));
            foreach (string quiet in new[] { "bow", "crossbow", "sling", "frag", "javelin", null, "", "longsword", "spear" }) Assert.AreEqual(GunKind.None, SmokeRules.KindOf(quiet), quiet ?? "null");
            var e = new FightEvent { Kind = "shot", A = 3, Text = "" };
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf(e, a => a == 3 ? "matchlock" : "bow"), "no text: the shooter's weapon");
            e.Text = "cannon";
            Assert.AreEqual(GunKind.Cannon, SmokeRules.KindOf(e, a => "bow"), "the event's own text first");
            var c = SmokeRules.Cloud(GunKind.Cannon, 10f);
            var h = SmokeRules.Cloud(GunKind.Hand, 10f);
            Assert.Greater(c.puffs, h.puffs);
            Assert.Greater(c.end, h.end);
            Assert.Greater(h.end, 1.5f, "a hand gun's cloud swells past a man's height");
            Assert.GreaterOrEqual(h.life, 10f, "and lingers");
            Assert.AreEqual(0, SmokeRules.Cloud(GunKind.None, 10f).puffs);
        }

        [Test]
        public void TheScanTakesTheGunShotsInOrderAndResumes()
        {
            const float dt = 1f / 60f;
            var events = new List<FightEvent>
            {
                new FightEvent { Frame = 10, Kind = "landed", A = 0 },
                new FightEvent { Frame = 20, Kind = "shot", A = 1, Text = "matchlock" },
                new FightEvent { Frame = 30, Kind = "shot", A = 2, Text = "bow" },
                new FightEvent { Frame = 40, Kind = "shot", A = 1, Text = "" },
                new FightEvent { Frame = 90, Kind = "shot", A = 4, Text = "cannon" },
            };
            var found = new List<(FightEvent e, GunKind kind)>();
            int next = SmokeRules.Scan(events, 0, 45 * dt, dt, a => a == 1 ? "matchlock" : null, found);
            Assert.AreEqual(4, next, "stopped at the event still to come");
            Assert.AreEqual(2, found.Count, "the matchlock's two shots; the bow is quiet, the landed blow no shot");
            Assert.AreEqual(20, found[0].e.Frame);
            Assert.AreEqual(40, found[1].e.Frame);
            found.Clear();
            next = SmokeRules.Scan(events, next, 100 * dt, dt, a => null, found);
            Assert.AreEqual(events.Count, next);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual(GunKind.Cannon, found[0].kind);
        }

        [Test]
        public void TheSmokeDriftsDownwindAndRises()
        {
            Vector3 d = SmokeRules.Drift(1, 0.5, 1);
            Assert.Greater(d.x, 0f);
            Assert.Less(d.z, 0f, "the JS's z mirrored");
            Assert.Greater(d.y, 0f);
            Vector3 still = SmokeRules.Drift(0, 0, 0);
            Assert.Greater(still.magnitude, 0f, "still air: a slow creep, not a frozen cloud");
            Assert.Less(still.magnitude, 0.5f);
        }

        [Test]
        public void TheSmokeSystemFiresHangsAndClears()
        {
            var parent = new GameObject("smoke test");
            var smoke = new GunSmoke(parent.transform);
            try
            {
                smoke.Advance(0f);
                smoke.Add(new SmokeShot { Seconds = 0.5f, Muzzle = new Vector3(0, 1.5f, 0), Way = Vector3.forward, Kind = GunKind.Hand });
                for (float t = 0.1f; t <= 3.01f; t += 0.1f) smoke.Advance(t);
                Assert.AreEqual(1, smoke.Fired);
                Assert.Greater(smoke.CloudsNow, 0, "the cloud still hangs three seconds on");
                for (float t = 3.1f; t <= 40f; t += 0.25f) smoke.Advance(t);
                Assert.AreEqual(0, smoke.CloudsNow, "and is gone at last");
            }
            finally
            {
                smoke.Destroy();
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void TheWeatherIsWhatThePlaceDrops()
        {
            Assert.AreEqual(FallKind.Rain, WeatherRules.KindOf("rain"));
            Assert.AreEqual(FallKind.Snow, WeatherRules.KindOf("Snow"));
            Assert.AreEqual(FallKind.Snow, WeatherRules.KindOf("flurries"));
            Assert.AreEqual(FallKind.None, WeatherRules.KindOf("dust"));
            Assert.AreEqual(FallKind.None, WeatherRules.KindOf(null));
            WeatherPlan rain = WeatherRules.Plan("rain", 1.0, 1, 0, 1, 1000);
            Assert.AreEqual(1000, rain.Count);
            Assert.Greater(rain.FogGain, 1f);
            WeatherPlan light = WeatherRules.Plan("snow", 0.35, 0, 1, 1, 1000);
            Assert.AreEqual(FallKind.Snow, light.Fall);
            Assert.AreEqual(Mathf.RoundToInt(1000 * 0.35f * 0.6f), light.Count);
            Assert.Less(light.Wind.z, 0f, "the JS's z mirrored");
            WeatherPlan dry = WeatherRules.Plan("dust", 1.0, 1, 0, 1, 1000);
            Assert.AreEqual(0, dry.Count);
            Assert.AreEqual(1f, dry.FogGain);
            Assert.Greater(WeatherRules.Body(FallKind.Rain).speed, WeatherRules.Body(FallKind.Snow).speed * 4f);
        }

        [Test]
        public void ThePlacesOwnWeatherReachesTheHook()
        {
            string forced = WeatherFx.Forced;
            WeatherFx.Forced = null;
            try
            {
                WeatherPlan edo = WeatherFx.PlanFor("edoMansion");
                Assert.AreEqual(FallKind.Snow, edo.Fall, "Edo's snow");
                Assert.Greater(edo.Count, 0);
                Assert.AreEqual(FallKind.None, WeatherFx.PlanFor("colosseum").Fall, "the Colosseum's dust is not a fall");
                Assert.AreEqual(FallKind.None, WeatherFx.PlanFor(null).Fall);
                WeatherFx.Forced = "rain";
                Assert.AreEqual(FallKind.Rain, WeatherFx.PlanFor("colosseum").Fall, "a forced weather on any place");
            }
            finally { WeatherFx.Forced = forced; }
        }
    }
}
