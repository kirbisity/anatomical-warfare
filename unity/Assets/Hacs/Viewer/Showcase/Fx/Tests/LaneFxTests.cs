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

        /// <summary>(round 24) The effects' reseeded generator draws System.Random's numbers, seed for seed (negative, zero, the extremes, an overflowed product), reseeded or new.</summary>
        [Test]
        public void ASeedRandomDrawsSystemRandomsNumbers()
        {
            var again = new SeedRandom();
            int[] seeds = { 0, 1, 7, 13, -1, -7919, 1593, 20261206, int.MaxValue, int.MinValue, int.MinValue + 1, unchecked(46341 * 104729 + 7), unchecked(-99999 * 7919) };
            foreach (int seed in seeds)
            {
                var want = new System.Random(seed);
                SeedRandom got = again.Reset(seed);
                for (int k = 0; k < 300; k++) Assert.AreEqual(want.NextDouble(), got.NextDouble(), "seed " + seed + " draw " + k);
            }
            var fresh = new SeedRandom(42);
            var gold = new System.Random(42);
            for (int k = 0; k < 100; k++) Assert.AreEqual((float)gold.NextDouble(), fresh.F());
        }

        /// <summary>(round 24) What a weapon's name smokes, read without a lowered copy or a joined text: upper case, a quiet weapon's own and its "bow:" kinds.</summary>
        [Test]
        public void AGunKindIsReadAsBeforeInAnyCase()
        {
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("Matchlock"));
            Assert.AreEqual(GunKind.Cannon, SmokeRules.KindOf("HONGYIPAO"));
            Assert.AreEqual(GunKind.None, SmokeRules.KindOf("bow"));
            Assert.AreEqual(GunKind.None, SmokeRules.KindOf("Bow:gun"));
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("bowgun"));
            Assert.AreEqual(GunKind.None, SmokeRules.KindOf("crossbow:musket"));
            Assert.AreEqual(GunKind.Hand, SmokeRules.KindOf("crossbowman's musket"));
            Assert.AreEqual(GunKind.None, SmokeRules.KindOf("spear"));
            Assert.AreEqual(GunKind.None, SmokeRules.KindOf(""));
        }

        /// <summary>12-20: a puff is drawn in the scene's own light as the page lights it (albedo times the ambient and the sun's wrap): white-grey under a grey light,
        /// brighter under a bright one, and a blue sky's fill keeps only part of its colour.</summary>
        [Test]
        public void GunSmokeIsLitAsThePageLightsAPuff()
        {
            Color grey = new Color(0.5f, 0.5f, 0.5f), sun = new Color(1f, 0.95f, 0.9f);
            Color c = SmokeRules.Light(grey, sun, 1f);
            Assert.AreEqual(SmokeRules.Albedo.r * (0.5f * SmokeRules.AmbientShare + 1f * SmokeRules.SunWrap), c.r, 1e-5f);
            Assert.AreEqual(SmokeRules.Albedo.b * (0.5f * SmokeRules.AmbientShare + 0.9f * SmokeRules.SunWrap), c.b, 1e-5f);
            // as light as the light on it: twice the light, twice the colour (HDR, past 1 where the light is)
            Color twice = SmokeRules.Light(grey * 2f, sun, 2f);
            Assert.AreEqual(c.g * 2f, twice.g, 1e-5f);
            // a blue fill alone (Sarhu's probe): its light kept, its blue over red cut to under half of what it was
            Color blue = new Color(0.28f, 0.38f, 0.83f);
            Color shade = SmokeRules.Light(blue, Color.black, 0f);
            float y = 0.2126f * blue.r + 0.7152f * blue.g + 0.0722f * blue.b, ys = 0.2126f * shade.r / SmokeRules.Albedo.r + 0.7152f * shade.g / SmokeRules.Albedo.g + 0.0722f * shade.b / SmokeRules.Albedo.b;
            Assert.AreEqual(y * SmokeRules.AmbientShare, ys, 1e-4f);
            Assert.Less((shade.b / SmokeRules.Albedo.b) / (shade.r / SmokeRules.Albedo.r), 0.5f * blue.b / blue.r + 0.5f);
        }

        /// <summary>12-20: the battle's wide shot held inside a floor ringed by its natural edges: how far a level ray from inside runs to the box's side.</summary>
        [Test]
        public void TheWideShotsRayEndsAtTheFloorsBox()
        {
            Assert.AreEqual(22f, ShowcaseDirector.BoxInside(Vector3.zero, Vector3.forward, 32f, 22f), 1e-4f);
            Assert.AreEqual(22f, ShowcaseDirector.BoxInside(Vector3.zero, Vector3.back, 32f, 22f), 1e-4f);
            Assert.AreEqual(27f, ShowcaseDirector.BoxInside(new Vector3(5f, 0f, 0f), Vector3.right, 32f, 22f), 1e-4f);
            Vector3 way = new Vector3(1f, 0f, 1f).normalized;
            Assert.AreEqual(22f * Mathf.Sqrt(2f), ShowcaseDirector.BoxInside(Vector3.zero, way, 32f, 22f), 1e-3f);
            Assert.AreEqual(0f, ShowcaseDirector.BoxInside(new Vector3(0f, 0f, 40f), Vector3.forward, 32f, 22f));
        }

        /// <summary>12-20: the chase's hand-off (battlegeneral.js handOffTarget): the nearest man of the fallen's side still up, not one who commands; nobody: -1.</summary>
        [Test]
        public void TheChaseWakesAsTheNearestManOfHisSideStillUp()
        {
            var frame = new Hacs.Viewer.FrameBuffer(6, new int[6]);
            void At(int man, float x, float z, int state, int corner)
            {
                frame.Particles[man * Hacs.Viewer.FrameBuffer.ParticleFloats + Hacs.Sim.P.Pelvis * 3] = x;
                frame.Particles[man * Hacs.Viewer.FrameBuffer.ParticleFloats + Hacs.Sim.P.Pelvis * 3 + 2] = z;
                frame.Flags[man] = (byte)state;
                corners[man] = corner;
            }
            At(0, 0f, 0f, Hacs.Viewer.FrameFlags.Out, 0);   // the general, fallen
            At(1, 1f, 0f, Hacs.Viewer.FrameFlags.Up, 1);    // the enemy, nearest
            At(2, 2f, 0f, Hacs.Viewer.FrameFlags.Down, 0);  // down: passed over
            At(3, 3f, 0f, Hacs.Viewer.FrameFlags.Up, 0);    // the successor who commands: passed over
            At(4, 0f, 5f, Hacs.Viewer.FrameFlags.Up, 0);    // the nearest who may be woken as
            At(5, 9f, 0f, Hacs.Viewer.FrameFlags.Up, 0);
            Assert.AreEqual(4, ShowcaseDirector.HandOffTarget(frame, 0, i => corners[i], i => i == 3));
            frame.Flags[4] = Hacs.Viewer.FrameFlags.Out;
            Assert.AreEqual(5, ShowcaseDirector.HandOffTarget(frame, 0, i => corners[i], i => i == 3));
            frame.Flags[5] = Hacs.Viewer.FrameFlags.Out;
            Assert.AreEqual(-1, ShowcaseDirector.HandOffTarget(frame, 0, i => corners[i], i => i == 3), "nobody left to wake as");
            Assert.AreEqual(5.0, ShowcaseDirector.HandOffFaint, "main.js HAND_OFF.faint");
        }

        private readonly int[] corners = new int[6];

        /// <summary>12-21 (camerarig.js CUT): the follow camera put on another man (the chase's hand-off) starts its arm where it should be: the trunk that held it short
        /// behind the last man leaves no deficit on the next, in the open; a man walking on (no jump) keeps the arm's slow let-out.</summary>
        [Test]
        public void TheArmStartsAgainWhenTheLookPointIsCut()
        {
            var grid = new Hacs.Viewer.OccluderGrid();
            grid.AddPost(-2.2, 0.0, 0.5, 0.0, 6.0);   // a trunk behind the first man (facing +x: the camera stands at -x)
            var pad = new Hacs.Viewer.LivePad { World = grid };
            Hacs.Viewer.FollowCam.Input At(double x) => new Hacs.Viewer.FollowCam.Input { Me = new[] { x, 0.95, 0.0 }, Facing = 0 };
            for (int k = 0; k < 30; k++) pad.StepOn(At(0), k / 60.0, 1 / 60.0);
            Assert.Greater(pad.Pulled, 1.0, "the trunk holds the arm short behind the first man");
            pad.Begin(-1);
            pad.StepOn(At(30), 0.5, 1 / 60.0);
            Assert.AreEqual(0.0, pad.Pulled, 1e-6, "the next man, in the open, has the whole arm at once");
            Assert.AreEqual(2.0, Hacs.Viewer.LivePad.CutJump, "camerarig.js CUT");
        }

        /// <summary>12-21: a man under a tree's crown (inside its post) has the arm's ways out but through the trunk; a post he is not inside keeps its whole radius.</summary>
        [Test]
        public void UnderATreesCrownOnlyItsTrunkIsInTheArmsWay()
        {
            var grid = new Hacs.Viewer.OccluderGrid();
            grid.AddPost(0.0, 0.0, 1.6, 0.0, 12.0);
            double[] chest = { 1.0, 1.4, 0.0 };
            Assert.AreEqual(4.2, grid.Reach(chest, new[] { 1.0, 0.0, 0.0 }, 4.2, 0.42), 1e-9, "away from the trunk: the whole arm");
            Assert.Less(grid.Reach(chest, new[] { -1.0, 0.0, 0.0 }, 4.2, 0.42), 0.6, "through the trunk: stopped at it");
            Assert.AreEqual(0.6, Hacs.Viewer.OccluderGrid.PostRadius(new[] { 0.0, 0.0, 1.6, 0.0, 12.0 }, 1.0, 0.0), 1e-9, "the trunk: half the post, at most 0.6 m");
            Assert.AreEqual(0.0, Hacs.Viewer.OccluderGrid.PostRadius(new[] { 0.0, 0.0, 1.6, 0.0, 12.0 }, 0.3, 0.0), "against the trunk itself: nothing");
            double[] outside = { 3.0, 1.4, 0.0 };
            Assert.Less(grid.Reach(outside, new[] { -1.0, 0.0, 0.0 }, 4.2, 0.42), 1.5, "from outside the crown the post is whole");
        }

        /// <summary>12-21: the page's blades over a worn patch hide the ground as its finest layer's sward does from the follow camera's pitch: none for no blade, most for a hand's height.</summary>
        [Test]
        public void ThePagesBladesHideTheWornGroundByTheirHeight()
        {
            Assert.AreEqual(0.0, Places.PlaceGround.BladeCover(0), 1e-9);
            double side = 110000.0 / (16 * 16) * 0.018 * 0.5 / System.Math.Tan(0.26);
            Assert.AreEqual(1 - System.Math.Exp(-side * 0.1), Places.PlaceGround.BladeCover(0.1), 1e-9);
            Assert.Greater(Places.PlaceGround.BladeCover(0.1), 0.7, "a worn patch's tenth of a metre of blades");
            Assert.Less(Places.PlaceGround.BladeCover(0.01), 0.2, "a lane trodden to a centimetre stays bare");
        }

        /// <summary>12-21: under a closed sky a family's post loses its sun's colour (no filter, white balance or tones) and takes no other look's: the page grades a lid by its weather alone.</summary>
        [Test]
        public void UnderALidThePostLosesTheSunsColourOnly()
        {
            ShowcasePost golden = ShowcaseLooks.PostOf(ShowcaseLooks.GoldenHour);
            ShowcasePost lid = Places.PlaceLookApplier.UnderLid(golden, 1f);
            Assert.AreEqual(0f, lid.Temperature);
            Assert.AreEqual(0f, lid.Tint);
            Assert.AreEqual(Color.white, lid.Filter);
            Assert.AreEqual(Places.PlaceLookApplier.Untoned, lid.Shadows);
            Assert.AreEqual(Places.PlaceLookApplier.Untoned, lid.Highlights);
            Assert.AreEqual(golden.Contrast, lid.Contrast);
            Assert.AreEqual(golden.Saturation, lid.Saturation);
            Assert.AreEqual(golden.Exposure, lid.Exposure);
            ShowcasePost half = Places.PlaceLookApplier.UnderLid(golden, 0.5f);
            Assert.AreEqual(golden.Temperature * 0.5f, half.Temperature, 1e-5f);
            Assert.AreEqual(golden.Temperature, Places.PlaceLookApplier.UnderLid(golden, 0f).Temperature, "an open sky: as it was");
        }

        /// <summary>12-20: the open air's fill keeps its colour by the ground's grass against its family's root's: the root, the meadow, the field's battles and the wood
        /// as they were; Tumu's dry steppe half of it, Sarhu's straw the walled towns' share; a family whose root has no land not moved.</summary>
        [Test]
        public void TheFillKeepsItsColourByTheGroundsGrassAgainstItsRoots()
        {
            const float walled = 0.45f;
            Assert.AreEqual(1f, Places.PlaceGround.FillColourKept("field", Places.PlaceFamilies.Field, walled));
            Assert.AreEqual(1f, Places.PlaceGround.FillColourKept("meadow", Places.PlaceFamilies.Field, walled));
            Assert.AreEqual(1f, Places.PlaceGround.FillColourKept("sengoku", Places.PlaceFamilies.Mist, walled));
            // (12-21: mobei's ground the land's own (PlaceDress), its blades and straw share the default: 0.45 kept)
            Assert.AreEqual(0.45f, Places.PlaceGround.FillColourKept("mobei", Places.PlaceFamilies.Field, walled), 1e-4f, "Tumu: its thin grass against the field's");
            Assert.AreEqual(walled, Places.PlaceGround.FillColourKept("sarhu", Places.PlaceFamilies.Field, walled), 1e-4f);
            Assert.AreEqual(1f, Places.PlaceGround.FillColourKept("carrhae", Places.PlaceFamilies.Dust, walled), "the Colosseum has no land");
            Assert.AreEqual(1f, Places.PlaceGround.FillColourKept("ring", Places.PlaceFamilies.Field, walled), "no land of its own");
        }

        /// <summary>12-20: wet ground darkens as the open air's land does (terrain.js): the bare soil and the rock to 0.58 at a soaking, the grass and straw to 0.85.</summary>
        [Test]
        public void WetGroundDarkensAsTheOpenAirsLandDoes()
        {
            Assert.AreEqual(0.58f, Places.PlaceGround.WetShare(Places.PlaceGround.Soil, 1), 1e-4f);
            Assert.AreEqual(0.58f, Places.PlaceGround.WetShare(Places.PlaceGround.Rock, 1), 1e-4f);
            Assert.AreEqual(1f - 0.42f * 0.35f, Places.PlaceGround.WetShare(Places.PlaceGround.Grass, 1), 1e-4f);
            Assert.AreEqual(1f - 0.42f * 0.35f * 0.35f, Places.PlaceGround.WetShare(Places.PlaceGround.Dry, 0.35), 1e-4f, "a mist's 0.35");
            Assert.AreEqual(1f, Places.PlaceGround.WetShare(Places.PlaceGround.Soil, 0), 1e-6f, "dry: as it was");
        }

        [Test]
        public void EachStepSpendsMoreThanTheOneBelow()
        {
            for (int i = 1; i < Steps.Length; i++)
            {
                QualitySpec lo = QualityRules.For(Steps[i - 1]), hi = QualityRules.For(Steps[i]);
                Assert.AreEqual(Steps[i], hi.Quality);
                Assert.GreaterOrEqual(hi.Msaa, lo.Msaa, "msaa " + hi.Quality);
                Assert.Greater(hi.Cascades, lo.Cascades, "cascades " + hi.Quality);
                Assert.GreaterOrEqual(QualityRules.For(LookQuality.High).ShadowResolution, lo.ShadowResolution, "no step's shadow map over the high one's");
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
            Assert.IsTrue(low.Ssao, "the phone renderer's, at half size: what gives the men their form");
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
            Assert.IsTrue(none.DynamicResolution, "the Settings screen's default: on");
            QualityChoice phone = QualityRules.Choose(null, true);
            Assert.AreEqual(LookQuality.Low, phone.Quality);
            Assert.IsTrue(phone.DynamicResolution);

            Assert.AreEqual(Hacs.Prefs.PrefKeys.Quality, QualityRules.QualityKey);
            var words = new Dictionary<string, string> { [QualityRules.QualityKey] = "auto", [QualityRules.MotionBlurKey] = "off", [QualityRules.DynamicResolutionKey] = "off" };
            QualityChoice menu = QualityRules.Choose(k => words.TryGetValue(k, out string v) ? v : null, false);
            Assert.AreEqual(LookQuality.High, menu.Quality, "auto: the tier's");
            Assert.IsFalse(menu.FromPrefs);
            Assert.IsFalse(menu.MotionBlur, "off");
            Assert.IsFalse(menu.DynamicResolution, "off");
            words[QualityRules.MotionBlurKey] = "cinematic";
            Assert.IsTrue(QualityRules.Choose(k => words.TryGetValue(k, out string v) ? v : null, false).MotionBlur);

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
        public void TheFallGustsAsTheClothsAirDoes()
        {
            // (12-24: one wind. A steady plan keeps its mean; a gusty one swells and turns by ClothWind.WindNow over the same base and clock)
            WeatherPlan steady = WeatherRules.Plan("snow", 1.0, 0.8, 0.6, 4, 1000);
            Assert.AreEqual(steady.Wind, WeatherRules.WindAt(steady, 12.3));
            WeatherPlan gusty = WeatherRules.Plan("snow", 1.0, 0.8, 0.6, 4, 1000, 0.5);
            Assert.AreEqual(steady.Wind, gusty.Wind, "the mean is the plan's own");
            var air = new global::Hacs.Viewer.PlaceWindBase { X = 0.8, Z = 0.6, Speed = 4, Gust = 0.5 };
            float least = float.MaxValue, most = 0f;
            for (int k = 0; k < 400; k++)
            {
                double t = k * 0.25;
                Vector3 now = WeatherRules.WindAt(gusty, t);
                global::Hacs.Viewer.ClothWind.WindNow(air, t, out double x, out double z, out double speed);
                Assert.AreEqual((float)(speed / 4), now.magnitude / gusty.Wind.magnitude, 1e-4f, "the fall's swell is the air's at " + t);
                Assert.AreEqual(0f, Vector3.Angle(now, new Vector3((float)x, 0f, -(float)z)), 0.05f, "and its way the air's, z mirrored");
                least = Mathf.Min(least, now.magnitude); most = Mathf.Max(most, now.magnitude);
            }
            Assert.Less(least, gusty.Wind.magnitude * 0.8f, "it lulls");
            Assert.Greater(most, gusty.Wind.magnitude * 1.25f, "and it gusts");
        }

        [Test]
        public void BreathShowsWhereTheWeatherIsCold()
        {
            string forced = WeatherFx.Forced;
            WeatherFx.Forced = null;
            try
            {
                Assert.That(WeatherFx.PlanFor("pyongyang").Cold, "snow falling at Pyongyang");
                Assert.That(WeatherFx.PlanFor("pyongyangtown").Cold);
                Assert.That(WeatherFx.PlanFor("edoMansion").Cold, "Edo's snow night");
                Assert.That(WeatherFx.PlanFor("pyongyang").Gust, Is.GreaterThan(0f), "the place's gusts reach the fall");
                foreach (string warm in new[] { "colosseum", "meadow", "mobei", "canaltown", "coastFort" }) Assert.That(WeatherFx.PlanFor(warm).Cold, Is.False, warm);
            }
            finally { WeatherFx.Forced = forced; }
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

        // ---- round 2: fire, water, the landed blow's puff, ash

        [Test]
        public void FireCostsLessAtEachLowerStepAndTheLowStepCastsNoTorchShadow()
        {
            for (int i = 1; i < Steps.Length; i++)
            {
                FireSpec lo = FireRules.For(Steps[i - 1]), hi = FireRules.For(Steps[i]);
                Assert.Less(lo.Flames, hi.Flames, Steps[i].ToString());
                Assert.LessOrEqual(lo.Embers, hi.Embers);
                Assert.LessOrEqual(lo.Smoke, hi.Smoke);
                Assert.LessOrEqual(lo.ShadowedLights, hi.ShadowedLights);
            }
            FireSpec low = FireRules.For(LookQuality.Low);
            Assert.AreEqual(0, low.ShadowedLights);
            Assert.AreEqual(LightShadows.None, low.Shadows);
            Assert.AreEqual(0f, low.Smoke);
            Assert.IsFalse(FireRules.Shadowed(low, 0));
            // (final: one shadowed torch at most, the nearest: FireRules.MaxShadowed)
            Assert.IsTrue(FireRules.Shadowed(FireRules.For(LookQuality.Medium), 0));
            Assert.IsFalse(FireRules.Shadowed(FireRules.For(LookQuality.Medium), 1));
            Assert.IsFalse(FireRules.Shadowed(FireRules.For(LookQuality.Medium), 2));
            // (a torch nobody stands by, or far from the eye, casts none)
            Assert.IsTrue(FireRules.ShadowSeen(10f, 3f));
            Assert.IsFalse(FireRules.ShadowSeen(10f, FireRules.ShadowMan + 1f));
            Assert.IsFalse(FireRules.ShadowSeen(FireRules.ShadowEye + 1f, 3f));
        }

        [Test]
        public void TheTorchFlickersAboutItsLightTheSameEachRun()
        {
            float least = 9f, most = 0f, sum = 0f;
            int n = 0;
            for (double t = 0; t < 30; t += 0.013, n++)
            {
                float f = FireRules.Flicker(t, 2);
                least = Mathf.Min(least, f); most = Mathf.Max(most, f); sum += f;
                Assert.AreEqual(f, FireRules.Flicker(t, 2), "the same time, the same light");
            }
            Assert.GreaterOrEqual(least, 0.72f);
            Assert.LessOrEqual(most, 1.12f);
            Assert.Greater(most - least, 0.12f, "it moves");
            Assert.AreEqual(1f, sum / n, 0.05f, "about its light");
            Assert.AreNotEqual(FireRules.Flicker(3.0, 0), FireRules.Flicker(3.0, 1), "each torch its own");
        }

        [Test]
        public void ANightPlaceStandsTorchesThoughItsLookNamesNone()
        {
            Assert.AreEqual(4, FireRules.TorchesFor(4, false));
            Assert.AreEqual(6, FireRules.TorchesFor(6, true));
            Assert.AreEqual(FireRules.NightTorches, FireRules.TorchesFor(0, true));
            Assert.AreEqual(0, FireRules.TorchesFor(0, false));
        }

        [Test]
        public void TheTorchesBurnUnderTheirLightsAndFlicker()
        {
            var parent = new GameObject("fire test");
            var lights = new List<Light>();
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var o = new GameObject("t" + i);
                    o.transform.SetParent(parent.transform);
                    o.transform.position = new Vector3(i * 4f, 2.3f, 0f);
                    var l = o.AddComponent<Light>();
                    l.type = LightType.Point;
                    lights.Add(l);
                }
                lights[2].enabled = false;
                var fire = new FireFx(parent.transform);
                fire.SetQuality(LookQuality.Medium);
                fire.Update(lights, 1.0, Vector3.zero);
                Assert.AreEqual(2, fire.Torches, "one fire a lit torch");
                // (round 4: a stand-in torch burns as the place's fires do: a hot core in its flame, a pitch head on its pole)
                int cores = 0, heads = 0;
                foreach (Transform t in parent.GetComponentsInChildren<Transform>(true)) { if (t.name == "Core") cores++; if (t.name == "Head") heads++; }
                Assert.AreEqual(2, cores, "a core a torch");
                Assert.AreEqual(2, heads, "a head a torch");
                Assert.Greater(fire.Alive, 10, "a seek fills the fire as if it had been burning");
                Assert.AreEqual(FireRules.TorchIntensity * FireRules.Flicker(1.0, 0), lights[0].intensity, 1e-4f);
                Assert.AreEqual(LightShadows.Hard, lights[0].shadows, "the nearest casts at Medium");
                fire.Update(lights, 1.05, Vector3.zero);
                fire.SetQuality(LookQuality.Low);
                fire.Update(lights, 1.1, Vector3.zero);
                Assert.AreEqual(LightShadows.None, lights[0].shadows, "none at Low");
                fire.AddBlaze(new Vector3(10, 0, 10), 7f);
                fire.Update(lights, 5.0, Vector3.zero);
                Assert.AreEqual(1, fire.Blazes);
                fire.ClearBlazes();
                Assert.AreEqual(0, fire.Blazes);
                fire.Destroy();
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void TorchesStandWhereTheyArePlanted_TheMenMarchPastThem()
        {
            var posts = new TorchPosts();
            var men = new List<Vector3>();
            Vector3[] before = null;
            int moved = 0;
            for (int frame = 0; frame < 1800; frame++)
            {
                float walked = frame / 60f * 1.3f;
                men.Clear();
                Vector3 middle = Vector3.zero;
                for (int i = 0; i < 24; i++) { var m = new Vector3(walked - i / 2 * 1.6f, 0f, i % 2 * 1.2f); men.Add(m); middle += m / 24f; }
                // (the camera walks beside them, looking at them)
                Vector3 eye = middle + new Vector3(4f, 1.6f, -9f), look = middle - eye;
                posts.Update(middle, 9f, 4, men, eye, look);
                Assert.AreEqual(4, posts.At.Count);
                for (int i = 0; before != null && i < 4; i++)
                {
                    if (posts.At[i] == before[i]) continue;
                    moved++;
                    Assert.IsTrue(!TorchPosts.Seen(before[i], eye, look) || Vector3.Distance(before[i], middle) > 9f + TorchPosts.FarBehind, "none goes while it is looked at, but far behind them");
                }
                before = posts.At.ToArray();
                foreach (Vector3 at in before) foreach (Vector3 m in men) Assert.Greater(Vector3.Distance(at, m), 0.5f, "no man walks through a pole");
            }
            Assert.Greater(moved, 0, "one left behind is planted again ahead");
            Assert.Less(moved, 24, "and stands there");
        }

        [Test]
        public void AFlameNeverBurnsTheSnowUnderItWhite()
        {
            float snow = FireRules.GroundWhite(1f), stone = FireRules.GroundWhite(0f);
            foreach (float exposure in new[] { -1f, 0f, 2f, 4f })
                foreach (float height in new[] { 0.1f, 0.5f, 1.2f, 2.3f, 6f })
                {
                    float most = FireRules.FlameMost(exposure, height, 1f, snow), way = Mathf.Max(height, 0.5f);
                    Assert.AreEqual(FireRules.GroundMost, most * snow * Mathf.Pow(2f, exposure) / (way * way), 1e-3f, "the snow straight under it");
                }
            Assert.Less(FireRules.FlameMost(2f, 2.3f, 1f, snow), FireRules.FlameMost(0f, 2.3f, 1f, snow), "an eye opened to the dark takes less of it");
            Assert.Greater(FireRules.FlameMost(2f, 2.3f, 1f, stone), FireRules.FlameMost(2f, 2.3f, 1f, snow), "a darker ground bears more");
        }

        [Test]
        public void AFordSplashesMoreForAHarderBlowAndAHorse()
        {
            var fords = new List<Ford> { new Ford(new Vector3(-2, 0.1f, -10), new Vector3(2, 0.1f, 10), 0.3f) };
            Assert.AreEqual(0.3f, SplashRules.DepthAt(fords, new Vector3(1, 0, 5)));
            Assert.AreEqual(0f, SplashRules.DepthAt(fords, new Vector3(3, 0, 5)));
            Assert.AreEqual(0f, SplashRules.DepthAt(null, Vector3.zero));
            Assert.AreEqual(0.1f, SplashRules.SurfaceAt(fords, Vector3.zero));
            SplashSpec soft = SplashRules.Of(0.1f, 0.3f, 1f), hard = SplashRules.Of(0.9f, 0.3f, 1f), horse = SplashRules.Of(0.5f, 0.3f, 1f, true), low = SplashRules.Of(0.9f, 0.3f, 0.4f);
            Assert.Less(soft.Drops, hard.Drops);
            Assert.Less(soft.Up, hard.Up);
            Assert.Greater(horse.Ring, SplashRules.Of(0.5f, 0.3f, 1f).Ring);
            Assert.Less(low.Drops, hard.Drops, "the quality's share");
            Assert.Less(SplashRules.Of(0.5f, 0.05f, 1f).Drops, SplashRules.Of(0.5f, 0.4f, 1f).Drops, "deeper water, more thrown");
        }

        [Test]
        public void TheSplashSystemThrowsAtTheStrikesTime()
        {
            var parent = new GameObject("splash test");
            try
            {
                var splash = new SplashFx(parent.transform);
                splash.Fords.Add(new Ford(new Vector3(-5, 0, -5), new Vector3(5, 0, 5), 0.3f));
                Assert.AreEqual(0.3f, splash.DepthAt(Vector3.zero));
                splash.Update(1f, null, null);
                splash.Strike(1.02f, Vector3.zero, 0.8f, 0.3f);
                Assert.AreEqual(0, splash.Alive, "not before the step");
                splash.Update(1.04f, null, null);
                Assert.AreEqual(1, splash.Splashes);
                Assert.Greater(splash.Alive, 5);
                splash.Update(4f, null, null);   // (a seek: what was in the air is gone)
                Assert.AreEqual(0, splash.Alive);
                splash.Destroy();
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void TheLandedBlowPuffsByItsKindAndTheAir()
        {
            var blunt = new FightEvent { Kind = "landed", Impulse = 40f, Edge = 0f };
            var cut = new FightEvent { Kind = "landed", Impulse = 8f, Edge = 90f };
            Assert.IsFalse(HitRules.Cut(blunt));
            Assert.IsTrue(HitRules.Cut(cut));
            HitSpec b = HitRules.Of(blunt, 0f, 0f, 1f), c = HitRules.Of(cut, 0f, 0f, 1f);
            Assert.Greater(b.Dust, 0, "a blunt blow knocks dust out of the clothes");
            Assert.AreEqual(0, c.Dust, "a cut leaves the blood to FX-B");
            Assert.AreEqual(0, b.Spray + b.Snow, "dry air");
            Assert.Greater(HitRules.Of(cut, 1f, 0f, 1f).Spray, 0, "soaked cloth sprays");
            Assert.Greater(HitRules.Of(blunt, 0f, 1f, 1f).Snow, 0);
            Assert.AreEqual(0, HitRules.Of(new FightEvent { Kind = "blocked", Impulse = 40f }, 1f, 1f, 1f).Dust, "only a landed blow");
            Assert.Less(HitRules.Of(blunt, 0f, 0f, 0.4f).Dust, b.Dust, "the quality's share");
        }

        [Test]
        public void AShotsLandingKicksTheGroundOnlyWhenItStruckNoOne()
        {
            Assert.IsTrue(HitRules.KicksGround("missed"));
            Assert.IsTrue(HitRules.KicksGround("works"));
            Assert.IsFalse(HitRules.KicksGround("torso"));
            Assert.IsFalse(HitRules.KicksGround("horse"));
            Assert.IsTrue(SmokeRules.IsQuiet("bow"));
            Assert.IsTrue(SmokeRules.IsQuiet("crossbow"));
            Assert.IsFalse(SmokeRules.IsQuiet("matchlock"));
            Assert.AreEqual(FightShots.ShotKind, "shot");
        }

        // ---- round 3: the blood pools' painting, cheaper and the same

        private static void PoolMapsAsBefore(Hacs.Viewer.Showcase.Blood.BloodSim.Pool pool, double clock, double half, double slopeX, double slopeZ, Color32[] colour, Color32[] mask, int size)
        {
            // (BloodLook.PoolMaps as it was before round 3, line for line: the reference the cached painting must equal)
            double soak = pool.Soak, wetFed = 1 - Hacs.Viewer.Showcase.Blood.BloodLook.Smooth(5, 30, clock - pool.FedAt), seed = pool.Seed;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    int at = j * size + i;
                    double dx = ((i + 0.5) / size - 0.5) * 2 * half, dz = -((j + 0.5) / size - 0.5) * 2 * half;
                    double dist = System.Math.Sqrt(dx * dx + dz * dz);
                    double angle = System.Math.Atan2(dz, dx);
                    if (angle < 0) angle += System.Math.PI * 2;
                    double s = angle / (System.Math.PI * 2) * Hacs.Viewer.Showcase.Blood.BloodSim.Spokes;
                    int s0 = (int)System.Math.Floor(s) % Hacs.Viewer.Showcase.Blood.BloodSim.Spokes, s1 = (s0 + 1) % Hacs.Viewer.Showcase.Blood.BloodSim.Spokes;
                    // (12-23: a small pool, a drip, is drawn rounder: PoolMaps' `lobes`)
                    double weight = 1 + (M(pool.Weights[s0], pool.Weights[s1], s - System.Math.Floor(s)) - 1) * (0.2 + 0.8 * Sm(0.07, 0.4, pool.Radius));
                    double reach = pool.Radius * weight * (1 + 2.5 * (System.Math.Cos(angle) * slopeX + System.Math.Sin(angle) * slopeZ));
                    double r = reach > 1e-6 ? dist / reach : 2;
                    if (r > 1.0) { colour[at] = default; mask[at] = default; continue; }
                    double px = pool.X + dx, pz = pool.Z + dz;
                    double broad = Hacs.Viewer.Showcase.Blood.BloodLook.Value(px * 7 + seed, pz * 7 + seed), fine = Hacs.Viewer.Showcase.Blood.BloodLook.Value(px * 46 + seed * 3, pz * 46 + seed * 3);
                    double edge = 0.86 + 0.13 * broad - 0.07 * fine * soak;
                    double inside = 1 - Sm(edge - M(0.015, 0.09, soak), edge, r);
                    double core = 1 - Sm(0.35 + 0.25 * broad, 0.72 + 0.2 * broad, r);
                    double wet = M(1, wetFed * core, soak);
                    double rim = (1 - soak) * Sm(edge - 0.08, edge - 0.02, r);
                    Color tone = Hacs.Viewer.Showcase.Blood.BloodLook.Tone(soak, wet, System.Math.Max(core * 0.8, rim * 0.5)).gamma;
                    double alpha = inside * M(0.97, M(0.86, 0.97, core) - 0.3 * (fine >= 0.8 ? 1 : 0) * (1 - core) * Sm(edge - 0.3, edge, r), soak);
                    alpha = System.Math.Clamp(alpha, 0, 1);
                    colour[at] = new Color(tone.r, tone.g, tone.b, (float)alpha);
                    byte smooth = (byte)System.Math.Round(255 * System.Math.Clamp(1 - Hacs.Viewer.Showcase.Blood.BloodLook.Rough(soak, wet, core), 0, 1));
                    mask[at] = new Color32(0, 255, smooth, (byte)System.Math.Round(255 * alpha));
                }
        }

        private static bool Near(Color32 a, Color32 b) => System.Math.Abs(a.r - b.r) <= 1 && System.Math.Abs(a.g - b.g) <= 1 && System.Math.Abs(a.b - b.b) <= 1 && System.Math.Abs(a.a - b.a) <= 1;

        private static double M(double a, double b, double t) => Hacs.Viewer.Showcase.Blood.BloodLook.Mix(a, b, t);
        private static double Sm(double a, double b, double x) => Hacs.Viewer.Showcase.Blood.BloodLook.Smooth(a, b, x);

        [Test]
        public void ThePoolIsPaintedAsBeforeWithItsGridAndLatticeCached([Values(64, 96, 128)] int size)
        {
            var rng = new System.Random(size);
            for (int n = 0; n < 6; n++)
            {
                var pool = new Hacs.Viewer.Showcase.Blood.BloodSim.Pool { X = rng.NextDouble() * 20 - 10, Z = rng.NextDouble() * 20 - 10, Radius = 0.1 + rng.NextDouble() * 0.8, FedAt = rng.NextDouble() * 10, Seed = rng.NextDouble() * 50, Soak = n % 2 };
                for (int k = 0; k < pool.Weights.Length; k++) pool.Weights[k] = (float)(0.7 + 0.5 * rng.NextDouble());
                double half = pool.Radius * 1.2 * (1 + (n % 3) * 0.3) + 0.01, sx = n == 2 ? 0.2 : 0, sz = n == 4 ? -0.15 : 0;
                Color32[] c0 = new Color32[size * size], m0 = new Color32[size * size], c1 = new Color32[size * size], m1 = new Color32[size * size];
                PoolMapsAsBefore(pool, 12.0, half, sx, sz, c0, m0, size);
                Hacs.Viewer.Showcase.Blood.BloodLook.PoolMaps(pool, 12.0, half, sx, sz, c1, m1, size);
                // (the angle and distance now come from the unit grid times the half: the same numbers to the last bit or so; a byte may round the other way)
                for (int i = 0; i < c0.Length; i++)
                {
                    if (!Near(c0[i], c1[i]) || !Near(m0[i], m1[i])) Assert.Fail($"pool {n} size {size} texel {i}: {c0[i]} {m0[i]} before, {c1[i]} {m1[i]} now");
                }
            }
        }

        // ---- round 3: the place's fords and fires (U-PLACEFX)

        [Test]
        public void ThePlacesWaterPatchesAreItsFordsAndTheMudIsNot()
        {
            var soft = new System.Collections.Generic.List<Hacs.Sim.Engine.SoftGroundView>
            {
                new Hacs.Sim.Engine.SoftGroundView { Preset = "ford", Surface = "water", MinX = -2, MaxX = 4, MinZ = 1, MaxZ = 3, Water = 0.4f, Depth = 0.2f },
                new Hacs.Sim.Engine.SoftGroundView { Preset = "mud", Surface = "mud", MinX = 5, MaxX = 6, MinZ = 5, MaxZ = 6, Depth = 0.1f },
            };
            var fx = new Hacs.Sim.Engine.PlaceFxView(soft, new System.Collections.Generic.List<Hacs.Sim.Engine.FirePointView>());
            var fords = SplashRules.FordsOf(fx, p => 1.5f);
            Assert.That(fords.Count, Is.EqualTo(1));
            Assert.That(fords[0].Min.y, Is.EqualTo(1.9f).Within(1e-4f), "the surface: the ground plus the standing water");
            Assert.That(fords[0].Depth, Is.EqualTo(0.4f).Within(1e-4f));
            Assert.That(fords[0].Holds(new Vector3(0, 0, 2)), Is.True);
            Assert.That(fords[0].Holds(new Vector3(5.5f, 0, 5.5f)), Is.False);
            Assert.That(SplashRules.FordsOf(Hacs.Sim.Engine.PlaceFxView.None, null).Count, Is.EqualTo(0));
            // (w3l 6542dbe1: None is a new object each call; a change is told by the contents)
            Assert.That(SplashRules.Signature(Hacs.Sim.Engine.PlaceFxView.None), Is.EqualTo(0));
            Assert.That(SplashRules.Signature(Hacs.Sim.Engine.PlaceFxView.None), Is.EqualTo(SplashRules.Signature(null)));
            int sign = SplashRules.Signature(fx);
            Assert.That(sign, Is.Not.EqualTo(0));
            Assert.That(SplashRules.Signature(new Hacs.Sim.Engine.PlaceFxView(soft, new System.Collections.Generic.List<Hacs.Sim.Engine.FirePointView>())), Is.EqualTo(sign), "the same contents, another object");
            soft[0].Water = 0.5;
            Assert.That(SplashRules.Signature(fx), Is.Not.EqualTo(sign), "a deeper ford is a change");
        }

        [Test]
        public void AFirePointBurnsOverItsPropByKind()
        {
            var rest = FireRules.BlazeOf(new Hacs.Sim.Engine.FirePointView { Kind = "brazier", Rest = true, X = 1, Y = 2, Z = 3 });
            var brazier = FireRules.BlazeOf(new Hacs.Sim.Engine.FirePointView { Kind = "brazier", X = 1, Y = 2, Z = 3 });
            var torch = FireRules.BlazeOf(new Hacs.Sim.Engine.FirePointView { Kind = "torch", X = 1, Y = 2, Z = 3 });
            var dim = FireRules.BlazeOf(new Hacs.Sim.Engine.FirePointView { Kind = "torch", Dim = true });
            Assert.That(rest.Size, Is.GreaterThan(brazier.Size));
            Assert.That(brazier.Size, Is.GreaterThan(torch.Size));
            Assert.That(torch.Size, Is.GreaterThan(dim.Size));
            Assert.That(brazier.At.y, Is.EqualTo(2.9f).Within(1e-4f));
            Assert.That(Vector3.Distance(torch.At, new Vector3(1, 2.3f, 3)), Is.LessThan(1e-4f));
        }

        [Test]
        public void AshFallsSlowAndThin()
        {
            Assert.AreEqual(FallKind.Ash, WeatherRules.KindOf("ash"));
            WeatherPlan ash = WeatherRules.Plan("ash", 1.0, 1, 0, 1, 1000), snow = WeatherRules.Plan("snow", 1.0, 1, 0, 1, 1000);
            Assert.Less(ash.Count, snow.Count);
            Assert.Less(WeatherRules.Body(FallKind.Ash).speed, WeatherRules.Body(FallKind.Snow).speed);
        }

        [Test]
        public void The_warm_up_states_file_is_named_for_the_api_and_the_kind_of_device()
        {
            // (round 6: a Mac and an iPhone are both Metal; each warms only its own GPU's pipeline states)
            Assert.AreEqual("fx-states-Metal-mac", FxWarm.StatesName(UnityEngine.Rendering.GraphicsDeviceType.Metal, RuntimePlatform.OSXEditor));
            Assert.AreEqual("fx-states-Metal-ios", FxWarm.StatesName(UnityEngine.Rendering.GraphicsDeviceType.Metal, RuntimePlatform.IPhonePlayer));
            Assert.AreNotEqual(FxWarm.StatesName(UnityEngine.Rendering.GraphicsDeviceType.Metal, RuntimePlatform.OSXPlayer), FxWarm.StatesName(UnityEngine.Rendering.GraphicsDeviceType.Metal, RuntimePlatform.IPhonePlayer));
            if (Application.platform == RuntimePlatform.OSXEditor && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Metal)
                Assert.NotNull(Resources.Load<UnityEngine.Rendering.GraphicsStateCollection>(FxWarm.Folder + "/" + FxWarm.StatesName()), "the Mac's recorded states");
        }
    }
}
