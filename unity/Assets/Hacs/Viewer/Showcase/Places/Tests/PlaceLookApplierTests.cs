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

        [TearDown]
        public void Restore()
        {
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
            Assert.That(ShowcaseLooks.ForPlace("carrhae"), Is.EqualTo(ShowcaseLooks.Dust));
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
                Assert.That(family.Post, Is.Not.Null, id + ": the root look's Volume profile");
                Assert.That(family.Post.TryGet(out ColorAdjustments _), Is.True, id + ": the profile is a look's (ShowcaseLooks.Fill)");
                Assert.That(File.Exists(Path.Combine(Application.dataPath, "Hacs/Viewer/Showcase/Looks", family.KeptLook)), Is.True, id + ": its kept look file");
                Assert.That(family.Sky.Kind, Is.EqualTo(PlaceFamily.SkyKindOf(id)));
                Assert.That(family.HazeFollow, Is.EqualTo(1f));
            }
            // the table is the plan's (PlaceTableData.Default): every key once, to the same family
            PlaceTableData data = _table.ToData(), plan = PlaceTableData.Default();
            Assert.That(data.Rows.Keys, Is.EquivalentTo(plan.Rows.Keys));
            foreach (PlaceTableRow row in plan.Rows.Values)
            {
                Assert.That(data.Row(row.Key).Family, Is.EqualTo(row.Family), row.Key);
                Assert.That(data.Row(row.Key).Planned, Is.EqualTo(row.Planned), row.Key);
                Assert.That(data.Row(row.Key).Override.IsIdentity, Is.True, row.Key);
            }
        }

        [Test]
        public void ThePhoneTiersPipelineIsThePlans()
        {
            Assert.That(_table, Is.Not.Null, "run PlaceLookBuilder.Build");
            var phone = _table.PhonePipeline as UniversalRenderPipelineAsset;
            Assert.That(phone, Is.Not.Null, "the table names the iPhone tier's URP asset");
            Assert.That(phone.mainLightShadowmapResolution, Is.EqualTo(2048));
            Assert.That(phone.shadowCascadeCount, Is.EqualTo(2));
            Assert.That(phone.msaaSampleCount, Is.EqualTo(1), "STP, not MSAA");
            Assert.That(phone.upscalingFilter, Is.EqualTo(UpscalingFilterSelection.STP));
            Assert.That(phone.renderScale, Is.LessThan(1f));
            var renderer = phone.rendererDataList[0] as UniversalRendererData;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.renderingMode, Is.EqualTo(RenderingMode.ForwardPlus));
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures) Assert.That(feature is ScreenSpaceAmbientOcclusion, Is.False, "no SSAO at the iPhone tier");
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
        public void APlaceThatIsNotItsRootMovesByItsDataAlone()
        {
            ShowcaseLooks.Tune = null;
            ResolvedLook gate = PlaceLookApplier.Resolve("lastgate");
            Assert.That(gate.DeltasFromData, Is.True);
            ShowcaseLook mist = ShowcaseLooks.Spec(ShowcaseLooks.Mist), moved = PlaceLookApplier.Spec(ShowcaseLooks.Mist, "lastgate");
            Assert.That(moved.FogDensity, Is.EqualTo(mist.FogDensity * (float)gate.Deltas.FogGain).Within(1e-6f));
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
            string colosseum = PlaceLookApplier.TuningFileFor("colosseum"), wood = PlaceLookApplier.TuningFileFor("sengoku");
            Assert.That(File.Exists(colosseum) && File.Exists(wood), Is.True);
            Assert.That(PlaceLookApplier.TuningFileFor("carrhae"), Is.EqualTo(colosseum), "the dust's places read the Colosseum's");
            Assert.That(PlaceLookApplier.TuningFileFor("field"), Is.EqualTo(wood), "every other place the wood's, as before");
            Assert.That(PlaceLookApplier.TuningFileFor("lastgate"), Is.EqualTo(wood));
            Assert.That(ShowcaseDirector.TuningFileFor("colosseum"), Is.EqualTo(colosseum));
        }
    }
}
