using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The face customiser's data and solver (FaceSculpt, FaceMakeup, FaceSolver, FaceEditor) against values read off the web's own code (src/facecustom, src/faceui): a few
    /// hand-picked ones, taken by running the JS once, not a recording. Plus how a made face rides in the record a fight is handed.
    /// </summary>
    public class FaceSculptTests
    {
        private const double Tol = 1e-9;

        private const string WebDefaultEastAsianFemale =
            "{\"version\":1,\"preset\":\"eastAsian\",\"photo\":null,\"sex\":\"female\",\"sliders\":{\"ethnicity\":128,\"age\":128,\"gender\":128,\"emphasis\":128,\"browHeight\":128,\"browInner\":128,\"browOuter\":128,\"eyePosition\":128,\"eyeSize\":128,\"eyeSlant\":128,\"eyeSpacing\":128,\"bridgeDepth\":128,\"bridgeLength\":128,\"nosePosition\":128,\"noseHeight\":128,\"noseProtrusion\":128,\"noseSlant\":128,\"nostrilWidth\":128,\"nostrilSize\":128,\"nostrilSlant\":128,\"cheekHeight\":128,\"cheekDepth\":128,\"cheekWidth\":128,\"mouthPosition\":128,\"mouthWidth\":128,\"mouthProtrusion\":128,\"mouthSlant\":128,\"lipThickness\":128,\"lipFullness\":128,\"lipSize\":128,\"jawWidth\":128,\"jawProtrusion\":128,\"jawContour\":128,\"chinLength\":128,\"chinHeight\":128,\"chinWidth\":128,\"chinProtrusion\":128,\"chinDepth\":128},\"surface\":{\"normalStrength\":128,\"normalBlend\":128,\"skinTone\":128,\"roughness\":128,\"luster\":128},\"makeup\":{\"version\":1,\"look\":\"none\",\"strength\":1,\"parts\":{}}}";

        /// <summary>The web's face with a few sliders moved (northEuropean man: browHeight 255, age 200, emphasis 160, jawWidth 40, noseProtrusion 220), as faceToJSON wrote it.</summary>
        private const string WebMovedFace =
            "{\"version\":1,\"preset\":\"northEuropean\",\"photo\":null,\"sex\":\"male\",\"sliders\":{\"ethnicity\":10,\"age\":200,\"gender\":128,\"emphasis\":160,\"browHeight\":255,\"browInner\":128,\"browOuter\":128,\"eyePosition\":128,\"eyeSize\":128,\"eyeSlant\":128,\"eyeSpacing\":128,\"bridgeDepth\":128,\"bridgeLength\":128,\"nosePosition\":128,\"noseHeight\":128,\"noseProtrusion\":220,\"noseSlant\":128,\"nostrilWidth\":128,\"nostrilSize\":128,\"nostrilSlant\":128,\"cheekHeight\":128,\"cheekDepth\":128,\"cheekWidth\":128,\"mouthPosition\":128,\"mouthWidth\":128,\"mouthProtrusion\":128,\"mouthSlant\":128,\"lipThickness\":128,\"lipFullness\":128,\"lipSize\":128,\"jawWidth\":40,\"jawProtrusion\":128,\"jawContour\":128,\"chinLength\":128,\"chinHeight\":128,\"chinWidth\":128,\"chinProtrusion\":128,\"chinDepth\":128},\"surface\":{\"normalStrength\":128,\"normalBlend\":128,\"skinTone\":128,\"roughness\":128,\"luster\":128},\"makeup\":{\"version\":1,\"look\":\"none\",\"strength\":1,\"parts\":{}}}";

        private static Func<double> Lcg(ulong seed) => () => { seed = (seed * 1664525UL + 1013904223UL) % 4294967296UL; return seed / 4294967296.0; };

        // ---- the schema -------------------------------------------------------------------------------------------------

        [Test]
        public void TheSliderList_IsTheWebs_FortyThreeSliders_FiveOfThemSurface()
        {
            Assert.That(FaceSculpt.AllSliders.Count, Is.EqualTo(43));
            Assert.That(FaceSculpt.ShapeIds.Count, Is.EqualTo(38));
            Assert.That(FaceSculpt.SurfaceIds, Is.EqualTo(new[] { "normalStrength", "normalBlend", "skinTone", "roughness", "luster" }));
            Assert.That(FaceSculpt.Presets.Count, Is.EqualTo(13));
            Assert.That(FaceSculpt.SliderOf("lipFullness").Title.Zh, Is.EqualTo("唇丰满度"));
            Assert.That(FaceSculpt.SliderOf("lipFullness").Group, Is.EqualTo("cheeksMouth"));
        }

        [Test]
        public void ThePresetBands_AndTheirMiddles_AreTheWebs()
        {
            Assert.That(FaceSculpt.PresetForSlider(0), Is.EqualTo("northEuropean"));
            Assert.That(FaceSculpt.PresetForSlider(19), Is.EqualTo("northEuropean"));
            Assert.That(FaceSculpt.PresetForSlider(20), Is.EqualTo("centralEuropean"));
            Assert.That(FaceSculpt.PresetForSlider(128), Is.EqualTo("eastAsian"));
            Assert.That(FaceSculpt.PresetForSlider(255), Is.EqualTo("latinAmerican"));
            var middles = new List<int>();
            foreach (SculptPreset p in FaceSculpt.Presets) middles.Add(FaceSculpt.SliderForPreset(p.Id));
            Assert.That(middles, Is.EqualTo(new[] { 10, 30, 49, 69, 89, 108, 128, 148, 167, 187, 207, 226, 246 }));
        }

        [Test]
        public void ADefaultFace_WritesTheWebsJsonByteForByte()
        {
            Assert.That(FaceSculpt.Default("eastAsian", "female").ToJson(), Is.EqualTo(WebDefaultEastAsianFemale));
        }

        [Test]
        public void AFaceCopiedFromTheWeb_PastesAndWritesBackTheSame()
        {
            FaceSculpt face = FaceSculpt.FromJson(WebMovedFace);
            Assert.That(face.Sliders["browHeight"], Is.EqualTo(255));
            Assert.That(face.Sliders["jawWidth"], Is.EqualTo(40));
            Assert.That(face.Preset, Is.EqualTo("northEuropean"));
            Assert.That(face.ToJson(), Is.EqualTo(WebMovedFace));
        }

        [Test]
        public void Normalizing_ClampsFillsAndDropsLikeTheWeb()
        {
            FaceSculpt face = FaceSculpt.FromJson("{\"sliders\":{\"browHeight\":300,\"eyeSize\":\"12.5\",\"noise\":1},\"sex\":\"female\",\"preset\":\"pacific\",\"photo\":\"thai-w2\",\"surface\":{\"skinTone\":-4},\"extra\":1}");
            Assert.That(face.Preset, Is.EqualTo("pacific"));
            Assert.That(face.Photo, Is.EqualTo("thai-w2"));
            Assert.That(face.Sex, Is.EqualTo("female"));
            Assert.That(face.Sliders["browHeight"], Is.EqualTo(255));
            Assert.That(face.Sliders["eyeSize"], Is.EqualTo(13));
            Assert.That(face.Sliders["ethnicity"], Is.EqualTo(167));
            Assert.That(face.Surface["skinTone"], Is.EqualTo(0));
            Assert.That(face.Sliders.ContainsKey("noise"), Is.False);
            // a face that names no preset takes the one its ethnicity slider says; text that is not JSON is the default face
            Assert.That(FaceSculpt.FromJson("{\"sliders\":{\"ethnicity\":200}}").Preset, Is.EqualTo("westAfrican"));
            Assert.That(FaceSculpt.FromJson("nonsense").ToJson(), Is.EqualTo(FaceSculpt.Default().ToJson()));
            // a photo that is none of the 232 is dropped
            Assert.That(FaceSculpt.FromJson("{\"photo\":\"nobody-m9\",\"sliders\":{}}").Photo, Is.Null);
        }

        [Test]
        public void TheEthnicitySlider_LoadsAPreset_KeepingSexAndMakeup()
        {
            FaceSculpt face = FaceSculpt.Default("northEuropean", "female");
            face.Makeup = face.Makeup.WithLook("goth");
            face.Sliders["noseHeight"] = 30;
            FaceSculpt next = face.With("ethnicity", 250);
            Assert.That(next.Preset, Is.EqualTo("latinAmerican"));
            Assert.That(next.Sex, Is.EqualTo("female"));
            Assert.That(next.Makeup.Look, Is.EqualTo("goth"));
            Assert.That(next.Sliders["noseHeight"], Is.EqualTo(128));
            Assert.That(face.Preset, Is.EqualTo("northEuropean"), "the face given is left as it was");
            Assert.That(FaceSculpt.Default().With("ethnicity", 250).ToJson(), Does.Contain("\"preset\":\"latinAmerican\"").And.Contain("\"ethnicity\":246"));
        }

        [Test]
        public void WearingAPhotoFace_MovesThePresetToItsSet_AndKeepsTheSliders()
        {
            FaceSculpt face = FaceSculpt.Default("northEuropean");
            face.Sliders["noseHeight"] = 90;
            FaceSculpt next = face.WithPhoto("chinese-m1");
            Assert.That(next.Preset, Is.EqualTo("eastAsian"));
            Assert.That(next.Photo, Is.EqualTo("chinese-m1"));
            Assert.That(next.Sliders["noseHeight"], Is.EqualTo(90));
            Assert.That(next.Sliders["ethnicity"], Is.EqualTo(128));
            Assert.That(face.WithPhoto("dutch-m2").Preset, Is.EqualTo("northEuropean"), "a set its preset already names leaves the preset");
        }

        [Test]
        public void TheHeadsMixOfTheBases_FollowsThePresetThePhotoAndTheHand()
        {
            AssertWeights(FaceSculpt.PresetBaseWeights("mediterranean", "male"), 0.5891, 0.0805, 0, 0, 0.3304);
            AssertWeights(FaceSculpt.PresetBaseWeights("westAfrican", "female"), 0, 0, 1, 0, 0);
            FaceSculpt dutch = FaceSculpt.Default("northEuropean");
            dutch.Photo = "dutch-m2";
            AssertWeights(dutch.BaseWeights(), 0.856, 0, 0, 0, 0.144);
            dutch.Bases = new[] { 2.0, 0, 0, 2.0, 0 };
            AssertWeights(dutch.BaseWeights(), 0.5, 0, 0, 0.5, 0);
            Assert.That(dutch.ToJson(), Does.EndWith(",\"bases\":{\"westEurasian\":2,\"southeastAsian\":2}}"));
            Assert.That(FaceSculpt.FromJson(dutch.ToJson()).Bases, Is.EqualTo(new[] { 2.0, 0, 0, 2.0, 0 }));
        }

        private static void AssertWeights(double[] got, params double[] want)
        {
            Assert.That(got.Length, Is.EqualTo(want.Length));
            for (int i = 0; i < want.Length; i++) Assert.That(got[i], Is.EqualTo(want[i]).Within(1e-12), "base " + FaceBaseTable.Bases[i]);
        }

        [Test]
        public void TheSurfaceSliders_BecomeShaderNumbers()
        {
            FaceSculpt face = FaceSculpt.Default();
            face.Surface["normalStrength"] = 255; face.Surface["normalBlend"] = 0; face.Surface["skinTone"] = 255; face.Surface["roughness"] = 64; face.Surface["luster"] = 200;
            face.SurfaceValues(out double strength, out double blend, out double tone, out double roughness, out double luster);
            Assert.That(strength, Is.EqualTo(3.96881103515625).Within(Tol));
            Assert.That(blend, Is.EqualTo(-1).Within(Tol));
            Assert.That(tone, Is.EqualTo(0.3564369360263736).Within(Tol));
            Assert.That(roughness, Is.EqualTo(0.5).Within(Tol));
            Assert.That(luster, Is.EqualTo(2.44140625).Within(Tol));
        }

        [Test]
        public void ARandomFace_IsTheWebsForTheSameDraws_AndSimilarFacesStayNear()
        {
            FaceSculpt random = FaceSculpt.Random(Lcg(7));
            Assert.That(random.Preset, Is.EqualTo("westAsian"));
            Assert.That(random.Sex, Is.EqualTo("male"));
            Assert.That(random.Sliders["browHeight"], Is.EqualTo(91));
            Assert.That(random.Sliders["nostrilWidth"], Is.EqualTo(156));
            Assert.That(random.Sliders["age"], Is.EqualTo(122));
            Assert.That(random.Sliders["ethnicity"], Is.EqualTo(69));
            Assert.That(random.Surface["luster"], Is.EqualTo(136));
            FaceSculpt given = FaceSculpt.Random(Lcg(11), "pacific", "female");
            Assert.That(given.Preset, Is.EqualTo("pacific"));
            Assert.That(given.Sliders["browHeight"], Is.EqualTo(103));
            Assert.That(given.Sliders["lipFullness"], Is.EqualTo(153));
            List<FaceSculpt> near = FaceSculpt.Default().Similar(Lcg(3), 2, 12);
            Assert.That(near.Count, Is.EqualTo(2));
            Assert.That(near[0].Sliders["browHeight"], Is.EqualTo(131));
            Assert.That(near[0].Sliders["age"], Is.EqualTo(124));
            Assert.That(near[0].Surface["luster"], Is.EqualTo(134));
            foreach (FaceSculpt n in near)
                foreach (string id in FaceSculpt.ShapeIds)
                    Assert.That(Math.Abs(n.Sliders[id] - FaceSculpt.Default().Sliders[id]), Is.LessThanOrEqualTo(12));
            Assert.That(FaceSculpt.Default("pacific", "female").ShapeKey(), Does.StartWith("pacific||female|167,128,128,128"));
        }

        // ---- makeup -----------------------------------------------------------------------------------------------------

        private static FaceMakeup Mk(string json) => FaceMakeup.Normalize(Data.ParseJson(json, "makeup"));

        [Test]
        public void MakeupLooks_AreTheCharts_ThirteenWithNoneFirst()
        {
            Assert.That(FaceMakeup.Looks.Count, Is.EqualTo(13));
            Assert.That(FaceMakeup.Looks[0].Id, Is.EqualTo("none"));
            Assert.That(FaceMakeup.Looks[12].Id, Is.EqualTo("goth"));
            Assert.That(FaceMakeup.LookOf("korean").Title.Zh, Is.EqualTo("韩系妆"));
            Assert.That(FaceMakeup.PartIds.Count, Is.EqualTo(30));
        }

        [Test]
        public void MakeupNormalizing_HoldsPartsToTheirRanges_AndReadsTheOlderForms()
        {
            Assert.That(Mk("{\"look\":\"softGlam\",\"strength\":0.5,\"parts\":{\"lip.colour\":\"#ABCDEF\",\"blush.amount\":3,\"bogus.x\":1,\"liner.wing\":\"0.12345\"}}").ToJson(),
                Is.EqualTo("{\"version\":1,\"look\":\"softGlam\",\"strength\":0.5,\"parts\":{\"lip.colour\":\"#abcdef\",\"blush.amount\":1,\"liner.wing\":0.123}}"));
            Assert.That(Mk("{\"eyes\":\"smoky\",\"liner\":\"winged\",\"lowerLash\":\"heavy\",\"lips\":11542576}").ToJson(),
                Is.EqualTo("{\"version\":1,\"look\":\"smokeyEye\",\"strength\":1,\"parts\":{\"liner.wing\":0.6,\"liner.lower\":0.9,\"lip.colour\":\"#b02030\",\"lip.amount\":1}}"));
            Assert.That(Mk("\"korean\"").ToJson(), Is.EqualTo("{\"version\":1,\"look\":\"korean\",\"strength\":1,\"parts\":{}}"));
            Assert.That(Mk("{\"look\":\"nope\",\"strength\":null}").ToJson(), Is.EqualTo("{\"version\":1,\"look\":\"none\",\"strength\":1,\"parts\":{}}"));
            Assert.That(FaceMakeup.Normalize("goth").Look, Is.EqualTo("goth"));
        }

        [Test]
        public void MakeupResolving_ScalesAmountsByStrength_AndKeepsPlacesAndColours()
        {
            FaceMakeup mk = Mk("{\"look\":\"softGlam\",\"strength\":0.5,\"parts\":{\"lip.colour\":\"abcdef\"}}");
            mk.Resolve(out Dictionary<string, double> n, out Dictionary<string, string> c);
            Assert.That(n["base.cover"], Is.EqualTo(0.275).Within(Tol));
            Assert.That(n["base.finish"], Is.EqualTo(0.05).Within(Tol));
            Assert.That(n["blush.amount"], Is.EqualTo(0.175).Within(Tol));
            Assert.That(n["blush.row"], Is.EqualTo(0.56).Within(Tol), "a place is not scaled");
            Assert.That(n["shadow.smoke"], Is.EqualTo(0.8).Within(Tol));
            Assert.That(n["lip.amount"], Is.EqualTo(0.375).Within(Tol));
            Assert.That(n["lip.gloss"], Is.EqualTo(-0.05).Within(Tol));
            Assert.That(n["lip.gradient"], Is.EqualTo(0).Within(Tol));
            Assert.That(c["lip.colour"], Is.EqualTo("#abcdef"));
            Assert.That(c["shadow.crease"], Is.EqualTo("#5a3022"));
            Assert.That(mk.Number("blush.row"), Is.EqualTo(0.56));
            Assert.That(mk.Number("liner.amount"), Is.EqualTo(0.5), "a part is its look's until it is changed");
            Assert.That(mk.WithLook("goth").Look, Is.EqualTo("goth"));
            Assert.That(mk.WithLook("goth").Strength, Is.EqualTo(0.5));
            Assert.That(mk.WithLook("goth").Parts, Is.Empty);
        }

        [Test]
        public void MakeupIsWornOnlyWhenItDrawsSomething()
        {
            Assert.That(new FaceMakeup().Worn, Is.False);
            Assert.That(FaceMakeup.Normalize("goth").Worn, Is.True);
            Assert.That(Mk("{\"look\":\"goth\",\"strength\":0}").Worn, Is.False);
            Assert.That(Mk("{\"parts\":{\"lip.amount\":1}}").Worn, Is.True);
        }

        // ---- the solver -------------------------------------------------------------------------------------------------

        private static FaceSculpt Moved() => FaceSculpt.FromJson(WebMovedFace);

        [Test]
        public void TheDrives_AreTheWebs_MacrosCouplingAndEmphasisIncluded()
        {
            Dictionary<string, double> d = FaceSolver.Drives(Moved());
            Assert.That(d["browHeight"], Is.EqualTo(4.664573203955573).Within(Tol));
            Assert.That(d["bridgeDepth"], Is.EqualTo(0.7279885272214548).Within(Tol));
            Assert.That(d["eyePosition"], Is.EqualTo(0.37316585631644583).Within(Tol));
            Assert.That(d["lipThickness"], Is.EqualTo(-0.44029115964395177).Within(Tol));
            Assert.That(d["cheekWidth"], Is.EqualTo(-0.23722591541172441).Within(Tol));
            Assert.That(d["chinWidth"], Is.EqualTo(-0.2965323942646555).Within(Tol));
            Assert.That(d["age"], Is.EqualTo(0.740478515625).Within(Tol));
            Assert.That(d["emphasis"], Is.EqualTo(0.296875).Within(Tol));
            Assert.That(d["noseProtrusion"], Is.EqualTo(2.179426723549146).Within(Tol));
            Assert.That(d["jawWidth"], Is.EqualTo(-1.976882628431037).Within(Tol));
        }

        [Test]
        public void TheCouplingTable_StaysCrossTalk_NoWeightPastTheMost()
        {
            foreach (FaceSolver.Couple c in FaceSolver.Coupling) Assert.That(Math.Abs(c.Weight), Is.LessThanOrEqualTo(FaceSolver.CouplingMost), c.From + ">" + c.To);
            double[][] matrix = FaceSolver.CouplingMatrix(out List<string> ids);
            Assert.That(ids.Count, Is.EqualTo(34));
            Assert.That(matrix[ids.IndexOf("bridgeDepth")][ids.IndexOf("noseProtrusion")], Is.EqualTo(0.12).Within(Tol));
            Assert.That(matrix[ids.IndexOf("eyePosition")][ids.IndexOf("browHeight")], Is.EqualTo(0.08).Within(Tol));
            Assert.That(matrix[ids.IndexOf("browHeight")][ids.IndexOf("eyePosition")], Is.EqualTo(0.08).Within(Tol), "mutual");
            Assert.That(matrix[ids.IndexOf("browHeight")][ids.IndexOf("browHeight")], Is.EqualTo(1));
        }

        [Test]
        public void ANeutralFace_IsTheHeadUnchanged()
        {
            FaceSolver.CompiledFace c = FaceSolver.Compile(FaceSculpt.Default());
            Assert.That(c.Identity, Is.True);
            Assert.That(c.Steps, Is.EqualTo(0));
            double[] points = { 1.061, 0.191, 0.462, 1.332, -0.385, 0, -0.5, 0.2, -0.3 };
            Assert.That(c.Apply(points), Is.EqualTo(points));
            Assert.That(c.Point(new[] { 1.1, 0.1, 0.2 }), Is.EqualTo(new[] { 1.1, 0.1, 0.2 }));
        }

        [Test]
        public void ASliderMovesItsLandmark_AsTheWebsFlowDoes()
        {
            FaceSolver.CompiledFace c = FaceSolver.Compile(Moved());
            Assert.That(c.Steps, Is.EqualTo(12));
            Assert.That(c.Identity, Is.False);
            AssertPoint(c.Marks["noseTip"], 1.6434282136991316, -0.41335254130008026, 0);
            AssertPoint(c.Marks["browMid"], 1.1165659069646605, 0.5872334379161357, 0.46199416894542356);
            AssertPoint(c.Point(new[] { 1.061, 0.191, 0.462 }), 1.1165659069646605, 0.5872334379161357, 0.46199416894542356);
            AssertPoint(c.Point(new[] { 1.332, -0.385, 0 }), 1.6434282136991316, -0.41335254130008026, 0);
            AssertPoint(c.Point(new[] { 0.2, -0.6, 0.76 }), 0.1999153464650119, -0.6001173537184544, 0.5696293428292787);
            AssertPoint(c.Point(new[] { -0.5, 0, 0.3 }), -0.5, 0, 0.3);
        }

        [Test]
        public void TheEyeAndMouthSliders_MoveTheirOwnFeatures_AndTheMiddleLineStaysOnIt()
        {
            FaceSculpt face = FaceSculpt.Default("eastAsian", "female");
            face.Sliders["eyeSize"] = 255;
            face.Sliders["mouthWidth"] = 0;
            FaceSolver.CompiledFace c = FaceSolver.Compile(face);
            Assert.That(c.Steps, Is.EqualTo(17));
            AssertPoint(c.Marks["eye"], 0.9656746625578023, -0.07, 0.3655059969183517);
            AssertPoint(c.Point(new[] { 1.04, -0.768, 0.294 }), 1.04, -0.768, 0.13813912369724884);
            AssertPoint(c.Point(new[] { 1.099, -0.72, 0 }), 1.099, -0.72, 0);
            // the right side is the left's mirror
            double[] right = c.Point(new[] { 1.04, -0.768, -0.294 });
            AssertPoint(right, 1.04, -0.768, -0.13813912369724884);
        }

        [Test]
        public void EverySliderAtItsEnd_TakesTheMostSteps_AndNeverFlipsTheMidline()
        {
            FaceSculpt face = FaceSculpt.Default();
            foreach (string id in FaceSculpt.ShapeIds) if (id != "ethnicity") face.Sliders[id] = 255;
            FaceSolver.CompiledFace c = FaceSolver.Compile(face);
            Assert.That(c.Steps, Is.EqualTo(FaceSolver.FlowMost));
            AssertPoint(c.Marks["noseTip"], 1.5621127347358974, -0.052137951192137655, 0);
        }

        [Test]
        public void ALandmarkIsFoundOnAHeadsOwnPoints_ByTheAtlasPlace()
        {
            // a small head of two points per landmark place is enough: the point nearest the place is the landmark
            var points = new List<double>();
            var uvs = new List<double>();
            foreach (KeyValuePair<string, double[]> place in FaceSolver.LandmarkPlaces)
            {
                uvs.Add(0.5 + place.Value[0]); uvs.Add(1 - place.Value[1]);
                points.Add(1 + place.Value[1]); points.Add(-place.Value[1]); points.Add(place.Value[0] == 0 ? 0 : -place.Value[0]);
            }
            Dictionary<string, double[]> marks = FaceSolver.LandmarksOf(points.ToArray(), uvs.ToArray());
            Assert.That(marks.Count, Is.EqualTo(FaceSolver.LandmarkPlaces.Count));
            Assert.That(marks["eye"][2], Is.GreaterThan(0), "a side landmark is the left's (z >= 0)");
            Assert.That(marks["chin"][2], Is.EqualTo(0));
            Assert.That(FaceSolver.WithDerived(FaceSolver.HeadModelLandmarks()).ContainsKey("hinge"), Is.True);
        }

        private static void AssertPoint(double[] got, double x, double y, double z)
        {
            Assert.That(got[0], Is.EqualTo(x).Within(1e-9));
            Assert.That(got[1], Is.EqualTo(y).Within(1e-9));
            Assert.That(got[2], Is.EqualTo(z).Within(1e-9));
        }

        // ---- the screen's own reckoning --------------------------------------------------------------------------------

        [Test]
        public void ReadingAPresetFile_GivesTheFaceOrTheErrorWord()
        {
            Assert.That(FaceEditor.ParseText("").Error, Is.EqualTo("empty"));
            Assert.That(FaceEditor.ParseText("   ").Error, Is.EqualTo("empty"));
            Assert.That(FaceEditor.ParseText("x").Error, Is.EqualTo("notJson"));
            Assert.That(FaceEditor.ParseText("[1]").Error, Is.EqualTo("notFace"));
            Assert.That(FaceEditor.ParseText("{\"a\":1}").Error, Is.EqualTo("notFace"));
            Assert.That(FaceEditor.ParseText("{\"sliders\":[]}").Error, Is.EqualTo("notFace"));
            Assert.That(FaceEditor.ParseText(new string(' ', FaceEditor.MaxFileBytes) + "{}").Error, Is.EqualTo("tooLarge"));
            FaceParse ok = FaceEditor.ParseText(WebMovedFace);
            Assert.That(ok.Ok, Is.True);
            Assert.That(ok.Face.Sliders["noseProtrusion"], Is.EqualTo(220));
            Assert.That(FaceEditor.ErrorKey("notJson"), Is.EqualTo("face.error.notJson"));
        }

        [Test]
        public void SlidersAreSetAndReset_ByOneByGroupAndTheSurfaceToo()
        {
            FaceSculpt face = FaceSculpt.Default("pacific", "male");
            FaceSculpt moved = FaceEditor.WithSlider(face, "noseHeight", 999);
            Assert.That(moved.Sliders["noseHeight"], Is.EqualTo(255));
            Assert.That(face.Sliders["noseHeight"], Is.EqualTo(128));
            Assert.That(FaceEditor.WithSlider(face, "luster", 10).Surface["luster"], Is.EqualTo(10));
            Assert.That(FaceEditor.WithSlider(face, "noSuchSlider", 10), Is.SameAs(face));
            Assert.That(FaceEditor.WithSlider(face, "noseHeight", double.NaN), Is.SameAs(face));
            Assert.That(FaceEditor.SliderByte("12.6", out int b) && b == 13, Is.True);
            Assert.That(FaceEditor.SliderByte("", out int _), Is.False);
            Assert.That(FaceEditor.SliderByte("abc", out int _), Is.False);
            Assert.That(FaceEditor.SliderByte("-9", out int low) && low == 0, Is.True);
            Assert.That(FaceEditor.ResetSlider(moved, "noseHeight").Sliders["noseHeight"], Is.EqualTo(128));
            Assert.That(FaceEditor.BaselineOf(face, "ethnicity"), Is.EqualTo(167));
            FaceSculpt many = FaceEditor.WithSlider(FaceEditor.WithSlider(FaceEditor.WithSlider(face, "noseHeight", 10), "nostrilWidth", 240), "eyeSize", 3);
            FaceSculpt back = FaceEditor.ResetGroup(many, "nose");
            Assert.That(back.Sliders["noseHeight"], Is.EqualTo(128));
            Assert.That(back.Sliders["nostrilWidth"], Is.EqualTo(128));
            Assert.That(back.Sliders["eyeSize"], Is.EqualTo(3), "another group is left");
            FaceSculpt withEthnicity = FaceEditor.ResetGroup(FaceEditor.WithSlider(face, "ethnicity", 5), "general");
            Assert.That(withEthnicity.Sliders["ethnicity"], Is.EqualTo(5), "the preset select's slider is not reset by its group");
        }

        [Test]
        public void TheSidebarGroups_AreInOrder_WithoutThePresetSlider()
        {
            List<SliderGroup> groups = FaceEditor.SlidersByGroup();
            Assert.That(groups.Count, Is.EqualTo(6));
            Assert.That(groups[0].Id, Is.EqualTo("general"));
            Assert.That(groups[0].Sliders.Count, Is.EqualTo(3));
            Assert.That(groups[1].Sliders.Count, Is.EqualTo(7));
            Assert.That(groups[2].Sliders.Count, Is.EqualTo(9));
            Assert.That(groups[5].Id, Is.EqualTo("surface"));
            int all = 0;
            foreach (SliderGroup g in groups) all += g.Sliders.Count;
            Assert.That(all, Is.EqualTo(42));
        }

        [Test]
        public void MakeupControls_ShowNumbersInWholeSteps_AndColoursAsTheyAre()
        {
            FaceSculpt face = FaceSculpt.Default();
            MakeupControl blush = FaceEditor.MakeupControls[3];
            Assert.That(blush.Id, Is.EqualTo("blush.amount"));
            FaceSculpt made = FaceEditor.WithMakeupControl(face, blush, 40);
            Assert.That(made.Makeup.Number("blush.amount"), Is.EqualTo(0.4));
            Assert.That(FaceEditor.MakeupControlValue(made, blush), Is.EqualTo(40));
            MakeupControl finish = FaceEditor.MakeupControls[6];
            Assert.That(FaceEditor.MakeupControlValue(FaceEditor.WithMakeupControl(face, finish, -60), finish), Is.EqualTo(-60));
            MakeupControl lip = FaceEditor.MakeupControls[0];
            FaceSculpt red = FaceEditor.WithMakeupColour(face, lip, "#FF0000");
            Assert.That(FaceEditor.MakeupControlColour(red, lip), Is.EqualTo("#ff0000"));
            Assert.That(FaceEditor.ResetMakeup(red).Makeup.Parts, Is.Empty);
            Assert.That(FaceEditor.KeepMakeup(FaceSculpt.Default("pacific"), red).Makeup.Colour("lip.colour"), Is.EqualTo("#ff0000"));
            Assert.That(face.Makeup.Parts, Is.Empty, "the face given is left as it was");
        }

        // ---- carrying a made face to the fight ------------------------------------------------------------------------

        [Test]
        public void ASculptRidesInTheRecord_TheStoreAndTheHostsFlatFace()
        {
            FaceSculpt sculpt = Moved().With("eyeSize", 200);
            sculpt.Makeup = sculpt.Makeup.WithLook("korean");
            CustomFace face = CustomFace.FromSculpt(sculpt);
            Assert.That(face.FaceId, Is.EqualTo("british-m2"), "the preset's first set's pick");
            face.Hair = "#120d0a";
            string json = face.ToJson();
            Assert.That(json, Does.Contain("\"sculpt\":\""));

            CustomFace again = CustomFace.FromJson(json);
            Assert.That(again.Sculpt, Is.Not.Null);
            Assert.That(again.Sculpt.ToJson(), Is.EqualTo(sculpt.ToJson()));
            Assert.That(again.Hair, Is.EqualTo("#120d0a"));
            Assert.That(again.Copy().Sculpt, Is.Not.SameAs(again.Sculpt));

            // the store keeps it and hands it to a fight
            string kept = null;
            var store = new CustomFaceStore(() => kept, t => kept = t);
            Assert.That(store.Keep(face, true), Is.True);
            Assert.That(store.Load().Sculpt.ToJson(), Is.EqualTo(sculpt.ToJson()));
            string forFight = store.FaceForFight();
            Assert.That(forFight, Is.EqualTo(json));

            // the host reads the flat record: the sculpt is a text key beside the others, read whole
            OrderedMap<string, JsValue> made = BodyLook.ReadMade(Data.ParseJson(forFight, "face"));
            Assert.That(made["faceId"].Text, Is.EqualTo("british-m2"));
            Assert.That(FaceSculpt.FromJson(made["sculpt"].Text).ToJson(), Is.EqualTo(sculpt.ToJson()));

            // a fighter keeps it with his look (as FighterCreator.WithFace does)
            SetupValue look = SetupValue.NewObject();
            look.Set("faceCustom", SetupValue.Parse(json));
            Assert.That(CustomFace.FromJson(look.Get("faceCustom").Stringify()).Sculpt.ToJson(), Is.EqualTo(sculpt.ToJson()));
        }

        [Test]
        public void AFaceWithoutASculpt_IsTheRecordAsItWas()
        {
            CustomFace plain = new CustomFace { FaceId = "chinese-m2" };
            Assert.That(plain.ToJson(), Does.Not.Contain("sculpt"));
            Assert.That(CustomFace.FromJson(plain.ToJson()).Sculpt, Is.Null);
            Assert.That(CustomFace.FromJson("{\"faceId\":\"x\",\"sculpt\":{\"preset\":\"goth\",\"sliders\":{\"eyeSize\":9}}}").Sculpt.Sliders["eyeSize"], Is.EqualTo(9), "an object is read too");
        }

        [Test]
        public void AWomansSculpt_WearsHerSetsWomansPick()
        {
            FaceSculpt woman = FaceSculpt.Default("eastAsian", "female");
            Assert.That(CustomFace.FromSculpt(woman).FaceId, Is.EqualTo(FaceBaseTable.PickOf("chinese", true)));
            Assert.That(CustomFace.FromSculpt(woman).FaceId, Does.EndWith("-w1").Or.Match("-w[1-4]$"));
            FaceSculpt chosen = woman.WithPhoto("japanese-w3");
            Assert.That(CustomFace.FromSculpt(chosen).FaceId, Is.EqualTo("japanese-w3"));
            Assert.That(CustomFace.FromSculpt(FaceSculpt.Default("eastAsian", "male").WithPhoto("japanese-w3")).FaceId, Does.EndWith("-m1").Or.Match("-m[1-4]$"));
        }
    }
}
