using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The look preset system's Unity half (slice L0): the three roots are today's flagship looks value for value (the forest's is approved by the owner), the
    // families' assets are made from today's values, the table is the plan's, the phone tier's asset is the plan's, and a place that is not its root moves by
    // its data alone. (The pure half's tests are Tests/Pure, which dotnet runs too.)
    public class PlaceLookApplierTests
    {
        private Action<int, ShowcaseLook> _tune;
        private PlaceLookTable _table;

        [SetUp]
        public void Keep()
        {
            _tune = ShowcaseLooks.Tune;
            PlaceLookApplier.Reload();
            _table = PlaceLookApplier.Table;
            PlaceLookApplier.Bypass = false;
            PlaceLookApplier.Level = null;
            PlaceLookApplier.Tier = PlaceTier.Pc;
        }

        // (next19: the tests that read Carrhae as the dust family's place turn PlaceFamilies.DustSteppeByField off; its default draws the open steppe by the Field)
        private static void CarrhaeUnderTheDust()
        {
            PlaceFamilies.DustSteppeByField = false;
            PlaceLookApplier.Forget();
        }

        [TearDown]
        public void Restore()
        {
            if (!PlaceFamilies.DustSteppeByField) { PlaceFamilies.DustSteppeByField = true; PlaceLookApplier.Forget(); }
            ShowcaseLooks.Tune = _tune;
            PlaceLookApplier.Bypass = false;
            PlaceLookApplier.Level = null;
            PlaceLookApplier.Tier = PlaceTier.Pc;
            PlaceLookApplier.Reload();
        }

        private static readonly (string place, int look)[] Roots = { ("sengoku", ShowcaseLooks.Mist), ("colosseum", ShowcaseLooks.Dust), ("field", ShowcaseLooks.GoldenHour) };

        // every field of a look, bit for bit (a colour by its four floats, the air by its own fields)
        private static void AssertSame(ShowcaseLook want, ShowcaseLook got, string what)
        {
            foreach (FieldInfo f in typeof(ShowcaseLook).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object a = f.GetValue(want), b = f.GetValue(got);
                string at = what + ": " + f.Name;
                if (a is Color ca)
                {
                    var cb = (Color)b;
                    for (int i = 0; i < 4; i++) Assert.That(BitConverter.SingleToInt32Bits(cb[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(ca[i])), at + "[" + i + "]");
                }
                else if (a is ShowcaseAir aa)
                {
                    foreach (FieldInfo g in typeof(ShowcaseAir).GetFields(BindingFlags.Instance | BindingFlags.Public))
                        Assert.That(BitConverter.SingleToInt32Bits((float)g.GetValue(b)), Is.EqualTo(BitConverter.SingleToInt32Bits((float)g.GetValue(aa))), at + "." + g.Name);
                }
                else if (a is float fa) Assert.That(BitConverter.SingleToInt32Bits((float)b), Is.EqualTo(BitConverter.SingleToInt32Bits(fa)), at);
                else Assert.That(b, Is.EqualTo(a), at);
            }
        }

        [Test]
        public void ThePlacesFamiliesGiveTheFlagshipsLooks()
        {
            Assert.That(PlaceFamilies.LookGoldenHour, Is.EqualTo(ShowcaseLooks.GoldenHour));
            Assert.That(PlaceFamilies.LookMist, Is.EqualTo(ShowcaseLooks.Mist));
            Assert.That(PlaceFamilies.LookDust, Is.EqualTo(ShowcaseLooks.Dust));
            Assert.That(ShowcaseLooks.ForPlace("sengoku"), Is.EqualTo(ShowcaseLooks.Mist));
            Assert.That(ShowcaseLooks.ForPlace("colosseum"), Is.EqualTo(ShowcaseLooks.Dust));
            Assert.That(ShowcaseLooks.ForPlace("field"), Is.EqualTo(ShowcaseLooks.GoldenHour));
            Assert.That(ShowcaseLooks.ForPlace(null), Is.EqualTo(ShowcaseLooks.GoldenHour));
            Assert.That(ShowcaseLooks.ForPlace(""), Is.EqualTo(ShowcaseLooks.GoldenHour));
            // the families' other places (PLAN-PLACES section 3)
            Assert.That(ShowcaseLooks.ForPlace("lastgate"), Is.EqualTo(ShowcaseLooks.Mist));
            Assert.That(ShowcaseLooks.ForPlace("carrhae"), Is.EqualTo(ShowcaseLooks.GoldenHour), "(next19) the open steppe under its dust: the Field, the steppe's finish over it");
            Assert.That(ShowcaseLooks.ForPlace("meadow"), Is.EqualTo(ShowcaseLooks.GoldenHour));
            Assert.That(ShowcaseLooks.ForPlace("ring"), Is.EqualTo(ShowcaseLooks.GoldenHour), "an interim place: the field's family stands in");
            // the A/B's before: the old rule
            PlaceLookApplier.Bypass = true;
            foreach (string key in PlaceLevels.Keys) Assert.That(ShowcaseLooks.ForPlace(key), Is.EqualTo(ShowcaseLooks.ForPlaceBefore(key)), key);
        }

        [Test]
        public void TheRootsLooksAreTodaysValueForValue()
        {
            // with the families as code has them and as the built table has them, without the kept files' values and with them (the director's Tune)
            foreach (bool built in new[] { false, true })
            {
                PlaceLookApplier.Table = built ? _table : null;
                foreach (bool tuned in new[] { false, true })
                {
                    ShowcaseLooks.Tune = tuned
                        ? (look, spec) => { if (look == ShowcaseLooks.Mist || look == ShowcaseLooks.Dust) { spec.SunElevation = 67f; spec.SunIntensity = 3.4f; spec.FogDensity = 0.0008f; spec.SunLift = 16f; } }
                        : (Action<int, ShowcaseLook>)null;
                    foreach ((string place, int look) in Roots)
                    {
                        string what = place + (built ? " (table)" : " (code)") + (tuned ? " tuned" : "");
                        AssertSame(ShowcaseLooks.Spec(look), PlaceLookApplier.Spec(look, place), what);
                        Assert.That(PlaceLookApplier.Resolve(place).IsRoot, Is.True, what);
                        // a look chosen by hand at a place is that look as it is
                        AssertSame(ShowcaseLooks.Spec(0), PlaceLookApplier.Spec(0, place), what + " under look 0");
                    }
                }
            }
        }

        [Test]
        public void TheFamiliesAssetsAreMadeFromTodaysValues()
        {
            Assert.That(_table, Is.Not.Null, "Places/Resources/PlaceLookTable.asset: run PlaceLookBuilder.Build (UNITY-RUN.md)");
            foreach (string id in PlaceFamilies.Built)
            {
                PlaceFamily family = _table.Family(id);
                Assert.That(family, Is.Not.Null, id);
                Assert.That(family.Root, Is.EqualTo(PlaceFamilies.RootOf(id)));
                Assert.That(family.RootLook, Is.EqualTo(PlaceFamilies.RootLookOf(id)));
                AssertSame(ShowcaseLooks.Untuned(family.RootLook), family.Look, id + "'s look");
                Assert.That(family.Post, Is.EqualTo(ShowcaseLooks.PostOf(family.RootLook)), id + ": the root look's post numbers");
                Assert.That(File.Exists(Path.Combine(Application.dataPath, "Hacs/Viewer/Showcase/Looks", family.KeptLook)), Is.True, id + ": its kept look file");
                Assert.That(family.Sky, Is.EqualTo(PlaceFamily.SkyOf(id)), id + ": its sky's numbers");
                Assert.That(family.Gobo, Is.EqualTo(PlaceFamily.GoboOf(id)), id + ": its cookie");
                Assert.That(family.HazeFollow, Is.EqualTo(1f));
            }
            // the table is the plan's (PlaceTableData.Default): every key once, to the same family
            PlaceTableData data = _table.ToData(), plan = PlaceTableData.Default();
            Assert.That(data.Rows.Keys, Is.EquivalentTo(plan.Rows.Keys));
            foreach (PlaceTableRow row in plan.Rows.Values)
            {
                Assert.That(data.Row(row.Key).Family, Is.EqualTo(row.Family), row.Key);
                Assert.That(data.Row(row.Key).Planned, Is.EqualTo(row.Planned), row.Key);
                // (a family's root has no override; a place the plan draws as another family's stand-in may: the ring, a Night place drawn as the Field,
                // lifts the field's 7-degree sun so its men cast a shadow under the field's ambient (FX6))
                if (row.Key == PlaceFamilies.RootOf(row.Family) || row.Key != "ring") Assert.That(data.Row(row.Key).Override.IsIdentity, Is.True, row.Key);
                else Assert.That(data.Row(row.Key).Override.SunLift, Is.InRange(20f, 45f), row.Key + ": the ring's sun lifted for its shadows");
            }
        }

        /// <summary>The one stack (ShowcaseLooks.Fill over a look's post numbers) is each look's profile as the scene holds it, value for value: the families' looks drawn
        /// on it are drawn as before.</summary>
        [Test]
        public void TheOneStackIsEachLooksProfile()
        {
            for (int look = 0; look < 6; look++)
            {
                string[] found = UnityEditor.AssetDatabase.FindAssets("t:VolumeProfile Look" + look + "-", new[] { "Assets/Hacs/Viewer/Showcase/Looks" });
                Assert.That(found.Length, Is.EqualTo(1), "Look" + look + "'s profile");
                var kept = UnityEditor.AssetDatabase.LoadAssetAtPath<VolumeProfile>(UnityEditor.AssetDatabase.GUIDToAssetPath(found[0]));
                var stack = ScriptableObject.CreateInstance<VolumeProfile>();
                try
                {
                    ShowcaseLooks.Fill(stack, ShowcaseLooks.PostOf(look));
                    Assert.That(stack.components.Count, Is.EqualTo(kept.components.Count), "look " + look);
                    for (int c = 0; c < kept.components.Count; c++)
                    {
                        VolumeComponent a = kept.components[c], b = stack.components[c];
                        Assert.That(b.GetType(), Is.EqualTo(a.GetType()), "look " + look);
                        Assert.That(b.active, Is.EqualTo(a.active));
                        for (int p = 0; p < a.parameters.Count; p++)
                        {
                            string what = "look " + look + " " + a.GetType().Name + " parameter " + p;
                            Assert.That(b.parameters[p].overrideState, Is.EqualTo(a.parameters[p].overrideState), what);
                            object va = a.parameters[p].GetType().GetProperty("value").GetValue(a.parameters[p]), vb = b.parameters[p].GetType().GetProperty("value").GetValue(b.parameters[p]);
                            Assert.That(vb, Is.EqualTo(va), what);
                        }
                    }
                }
                finally
                {
                    foreach (VolumeComponent c in stack.components) UnityEngine.Object.DestroyImmediate(c);
                    UnityEngine.Object.DestroyImmediate(stack);
                }
            }
        }

        /// <summary>One world rig: a family's sky and cookie are numbers; at the roots they are what the stands put up before (the wood's HDRI and canopy, the Colosseum's
        /// HDRI and awning, the field's procedural sky and none), and a place of a family without its root's stand has the family's sky and no cookie.</summary>
        [Test]
        public void TheSkyAndTheCookieAreTheFamilysNumbers()
        {
            CarrhaeUnderTheDust();
            var wood = new ForestLook();
            var colosseum = new Colosseum.ColosseumLook();
            PlaceSky woodSky = PlaceLookApplier.SkyNumbers("sengoku", wood, colosseum);
            Assert.That(woodSky.Kind, Is.EqualTo(PlaceSkyKind.Hdri));
            Assert.That(woodSky.Hdri, Is.EqualTo(ShowcaseForest.SkyMap));
            Assert.That(woodSky.Turn, Is.EqualTo(wood.SkyTurn));
            Assert.That(woodSky.Exposure, Is.EqualTo(wood.SkyExposure));
            Assert.That(PlaceLookApplier.SkyNumbers("lastgate", wood, colosseum).Hdri, Is.EqualTo(ShowcaseForest.SkyMap), "the gate has the wood's sky");
            PlaceSky dust = PlaceLookApplier.SkyNumbers("carrhae", wood, colosseum);
            Assert.That(dust.Kind, Is.EqualTo(PlaceSkyKind.Hdri));
            Assert.That(dust.Hdri, Is.EqualTo(colosseum.SkyMap));
            Assert.That(PlaceLookApplier.SkyNumbers("field", wood, colosseum).Kind, Is.EqualTo(PlaceSkyKind.Procedural));
            wood.HdriSky = false;
            Assert.That(PlaceLookApplier.SkyNumbers("sengoku", wood, colosseum).Kind, Is.EqualTo(PlaceSkyKind.Mist), "the kept file's HDRI off: the mist's own sky, as before");

            Assert.That(PlaceLookApplier.GoboFor(ShowcaseLooks.Mist, "sengoku", true, false), Is.EqualTo(PlaceGoboKind.Canopy));
            Assert.That(PlaceLookApplier.GoboFor(ShowcaseLooks.Dust, "colosseum", false, true), Is.EqualTo(PlaceGoboKind.Awning));
            Assert.That(PlaceLookApplier.GoboFor(ShowcaseLooks.GoldenHour, "field", false, false), Is.EqualTo(PlaceGoboKind.None));
            Assert.That(PlaceLookApplier.GoboFor(ShowcaseLooks.Mist, "lastgate", false, false), Is.EqualTo(PlaceGoboKind.None), "no wood, no canopy");
            Assert.That(PlaceLookApplier.GoboFor(ShowcaseLooks.Dust, "carrhae", false, false), Is.EqualTo(PlaceGoboKind.None), "no amphitheatre, no awning");
            // a look chosen by hand keeps the rule it had
            Assert.That(PlaceLookApplier.GoboFor(0, "sengoku", true, false), Is.EqualTo(PlaceGoboKind.Canopy));
            Assert.That(PlaceLookApplier.GoboFor(0, "field", false, true), Is.EqualTo(PlaceGoboKind.Awning));

            // the post: the family's numbers for its look, none for a look chosen by hand
            Assert.That(PlaceLookApplier.PostFor(ShowcaseLooks.Dust, "colosseum"), Is.EqualTo((ShowcasePost?)ShowcaseLooks.PostOf(ShowcaseLooks.Dust)));
            Assert.That(PlaceLookApplier.PostFor(0, "colosseum"), Is.Null);
        }

        [Test]
        public void ThePhoneTiersPipelineIsThePlans()
        {
            Assert.That(_table, Is.Not.Null, "run PlaceLookBuilder.Build");
            var phone = _table.PhonePipeline as UniversalRenderPipelineAsset;
            Assert.That(phone, Is.Not.Null, "the table names the iPhone tier's URP asset");
            Assert.That(phone.mainLightShadowmapResolution, Is.EqualTo(4096));
            Assert.That(phone.shadowCascadeCount, Is.EqualTo(2));
            Assert.That(phone.msaaSampleCount, Is.EqualTo(1), "STP, not MSAA");
            Assert.That(phone.upscalingFilter, Is.EqualTo(UpscalingFilterSelection.STP));
            Assert.That(phone.renderScale, Is.LessThan(1f));
            var renderer = phone.rendererDataList[0] as UniversalRendererData;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.renderingMode, Is.EqualTo(RenderingMode.Forward), "as the PC's: the showcase's shaders have no clustered variant, and under Forward+ their sun is 0");
            // (URP's feature is there and on so that the iPhone build keeps its resources, which the PC's renderer in the scene asks for; the director turns it off and draws ShowcaseOcclusion)
            Assert.That(Shader.Find("Hacs/Showcase/Occlusion"), Is.Not.Null, "the phone's own occlusion");
            Assert.That(renderer.TryGetRendererFeature(out ScreenSpaceAmbientOcclusion ao), Is.True, "SSAO at the iPhone tier");
            var settings = new UnityEditor.SerializedObject(ao).FindProperty("m_Settings");
            Assert.That(ao.isActive, Is.True, "kept on in the asset: the build strips the resources of a feature that is off");
            Assert.That(settings.FindPropertyRelative("Downsample").boolValue, Is.True);
            Assert.That(settings.FindPropertyRelative("AfterOpaque").boolValue, Is.True);
            Assert.That(settings.FindPropertyRelative("Source").intValue, Is.EqualTo(0));
            Assert.That(renderer.postProcessData, Is.Not.Null, "post effects on");
            // the tier picks it; the PC tier keeps the director's own
            var pc = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            try
            {
                Assert.That(PlaceLookApplier.PipelineFor(pc), Is.SameAs(pc));
                PlaceLookApplier.Tier = PlaceTier.Phone;
                Assert.That(PlaceLookApplier.PipelineFor(pc), Is.SameAs(phone));
                Assert.That(PlaceLookApplier.CapsFor("sengoku").MarchSteps, Is.EqualTo(24));
            }
            finally { UnityEngine.Object.DestroyImmediate(pc); }
        }

        [Test]
        public void APlaceIsExposedForItsLightAgainstItsRootsAndARootNot()
        {
            CarrhaeUnderTheDust();
            PlaceFamily dust = PlaceLookApplier.Family(PlaceFamilies.Dust);
            float kept = dust.RootLight;
            try
            {
                dust.RootLight = 1.5f;
                Assert.That(PlaceLookApplier.KeyFor(ShowcaseLooks.Dust, "colosseum", 6f), Is.EqualTo(0f), "the root as it is, whatever its light");
                ResolvedLook carrhae = PlaceLookApplier.Resolve("carrhae");
                float haze = (float)PlaceLookResolver.HazeKeyEv(carrhae.RootData, carrhae.Data);
                Assert.That(PlaceLookApplier.KeyFor(ShowcaseLooks.Dust, "carrhae", 3f), Is.EqualTo(-1f + haze).Within(1e-6f), "twice the root's light: a stop down (and its haze's own, as the page's meter)");
                Assert.That(PlaceLookApplier.KeyFor(ShowcaseLooks.GoldenHour, "carrhae", 3f), Is.EqualTo(0f), "a look chosen by hand is as it was");
                dust.RootLight = 0f;
                Assert.That(PlaceLookApplier.KeyFor(ShowcaseLooks.Dust, "carrhae", 3f), Is.EqualTo(0f), "the root not measured: no move");
                PlaceLookApplier.Bypass = true;
                dust.RootLight = 1.5f;
                Assert.That(PlaceLookApplier.KeyFor(ShowcaseLooks.Dust, "carrhae", 3f), Is.EqualTo(0f), "the bypass");
            }
            finally { dust.RootLight = kept; PlaceLookApplier.Bypass = false; }
        }

        [Test]
        public void APlaceThatIsNotItsRootMovesByItsDataAlone()
        {
            ShowcaseLooks.Tune = null;
            ResolvedLook gate = PlaceLookApplier.Resolve("lastgate");
            Assert.That(gate.DeltasFromData, Is.True);
            ShowcaseLook mist = ShowcaseLooks.Spec(ShowcaseLooks.Mist), moved = PlaceLookApplier.Spec(ShowcaseLooks.Mist, "lastgate");
            Assert.That(moved.FogDensity, Is.EqualTo((float)PlaceLookResolver.FogFor(mist.FogDensity, gate.Deltas.FogGain, 1, gate.Data.Visibility)).Within(1e-6f));
            // (session 3: the sun keeps its strength off the wood, as the data moves it; the camera is exposed for the place's own light instead, KeyFor)
            Assert.That(moved.SunIntensity, Is.EqualTo(mist.SunIntensity * (float)gate.Deltas.SunGain).Within(1e-5f));
            PlaceLookResolver.SunFor(mist.SunFromAir, mist.SunLift, mist.SunElevation, mist.SunAzimuth, gate.RootData, gate.Data, out double elevation, out double yaw);
            Assert.That(moved.SunElevation, Is.EqualTo((float)elevation));
            Assert.That(moved.SunAzimuth, Is.EqualTo((float)yaw));
            // what the family gives is the family's: the ambient, the sky, the air, the gobo
            Assert.That(moved.AmbientSky, Is.EqualTo(mist.AmbientSky));
            Assert.That(moved.MistSky, Is.EqualTo(mist.MistSky));
            Assert.That(moved.Air.Forward, Is.EqualTo(mist.Air.Forward));
            Assert.That(moved.SunFromAir, Is.EqualTo(mist.SunFromAir), "in the open air the place's own sun, as the root's");
            // the grade: the weathers' contrast and saturation as ratios, their stops added; nothing at the root
            float exposure = 0f, contrast = 16f, saturation = -4f;
            Color filter = Color.white;
            PlaceLookApplier.Grade(ShowcaseLooks.Mist, "sengoku", ref exposure, ref contrast, ref saturation, ref filter);
            Assert.That(exposure, Is.EqualTo(0f));
            Assert.That(contrast, Is.EqualTo(16f));
            Assert.That(filter, Is.EqualTo(Color.white));
            PlaceLookApplier.Grade(ShowcaseLooks.Mist, "lastgate", ref exposure, ref contrast, ref saturation, ref filter);
            Assert.That(contrast, Is.EqualTo(Mathf.Clamp(116f * (float)gate.Deltas.ContrastGain - 100f, -100f, 100f)).Within(1e-4f));
            Assert.That(exposure, Is.EqualTo((float)gate.Deltas.Ev));
            // the Colosseum's sun stands where the page's does (the C1 look's yaw was read off the page's: the open air's azimuth turned as the rig turns it)
            Assert.That(PlaceLookResolver.YawOf(PlaceLookResolver.Resolve("colosseum").Data.SunAzimuth), Is.EqualTo(ShowcaseLooks.Untuned(ShowcaseLooks.Dust).SunAzimuth).Within(0.05));
        }

        [Test]
        public void APlaceReadsItsFamilysKeptLook()
        {
            CarrhaeUnderTheDust();
            string colosseum = PlaceLookApplier.TuningFileFor("colosseum"), wood = PlaceLookApplier.TuningFileFor("sengoku");
            Assert.That(File.Exists(colosseum) && File.Exists(wood), Is.True);
            Assert.That(PlaceLookApplier.TuningFileFor("carrhae"), Is.EqualTo(colosseum), "the dust's places read the Colosseum's");
            Assert.That(PlaceLookApplier.TuningFileFor("field"), Is.EqualTo(wood), "every other place the wood's, as before");
            Assert.That(PlaceLookApplier.TuningFileFor("lastgate"), Is.EqualTo(wood));
            Assert.That(ShowcaseDirector.TuningFileFor("colosseum"), Is.EqualTo(colosseum));
        }

        [Test]
        public void ABattleCardsOpenAirIsItsLevelsWeatherAndVariant()
        {
            // (12-20: the viewer's own places (the wood, the field) took the place's own day: Nanjing's 6-degree dawn was the field's 7-degree golden hour)
            Assert.That(PlaceView.WeatherOf, Is.Not.Null, "the showcase hands the viewer its weather");
            PlaceLookApplier.Level = "nanjing";
            var (weather, variant) = PlaceView.WeatherOf("field");
            Assert.That(weather?.Name, Is.EqualTo("mist"));
            Assert.That(variant, Is.EqualTo("dawn"));
            PlaceLookApplier.Level = null;
            (weather, variant) = PlaceView.WeatherOf("field");
            Assert.That(weather?.Name, Is.EqualTo("clear"), "a place's own day where nothing is picked");
            Assert.That(variant, Is.Null);
            PlaceLookApplier.Bypass = true;
            Assert.That(PlaceView.WeatherOf("field").Weather, Is.Null, "the bypass is the place's own");
        }
    }
}
