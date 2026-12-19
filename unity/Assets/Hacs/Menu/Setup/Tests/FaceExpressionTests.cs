using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The face customiser's expressions and makeup colour fit (FaceExpressions, FaceMakeupColour) against numbers read off the web's own code (src/facecustom/solver.js,
    /// makeup.js): taken by running the JS once on a small synthetic head, not a recording. The head is a 26 by 21 lattice of an ellipsoid-ish shell, its points and uvs held
    /// to floats as the web's Float32Arrays hold them.
    /// </summary>
    public class FaceExpressionTests
    {
        private const int RowCount = 26, Stride = 21;
        private const double Tol = 1e-9, FloatTol = 1e-5;

        private static double[] _rows, _points, _uvs;

        private static void BuildHead()
        {
            if (_points != null) return;
            _rows = new double[RowCount];
            for (int r = 0; r < RowCount; r++) _rows[r] = r / (double)(RowCount - 1);
            var pts = new List<double>();
            var uvs = new List<double>();
            for (int r = 0; r < RowCount; r++)
                for (int c = 0; c < Stride; c++)
                {
                    double t = _rows[r], a = (c / (double)(Stride - 1) - 0.5) * Math.PI, bulge = 1 - 0.25 * t;
                    pts.Add((float)(1.1 * Math.Cos(a) * bulge)); pts.Add((float)(0.45 - 1.6 * t)); pts.Add((float)(0.8 * Math.Sin(a) * bulge));
                    uvs.Add((float)(c / (double)(Stride - 1))); uvs.Add((float)(1 - t));
                }
            _points = pts.ToArray();
            _uvs = uvs.ToArray();
        }

        private static Dictionary<string, double[]> Marks() { BuildHead(); return FaceSolver.WithDerived(FaceSolver.LandmarksOf(_points, _uvs)); }

        private static void Near(double got, double want, double tol, string what = "") => Assert.That(got, Is.EqualTo(want).Within(tol), what);

        // ---- the table and the lip line ---------------------------------------------------------------------------------

        [Test]
        public void TheExpressionTable_IsTheWebs_SixteenInOrder_SmirkOnTheLeftOnly()
        {
            var names = new List<string>();
            foreach (KeyValuePair<string, BoneChange[]> e in FaceSolver.Expressions) names.Add(e.Key);
            Assert.That(names, Is.EqualTo(new[] { "fury", "fear", "fearOpen", "press", "jawLeft", "jawRight", "shout", "calm", "pain", "smirk", "jawOpen", "browUp", "browDown", "squint", "smile", "frown" }));
            foreach (KeyValuePair<string, BoneChange[]> e in FaceSolver.Expressions)
                foreach (BoneChange change in e.Value)
                {
                    Assert.That(FaceSolver.Bones.ContainsKey(change.Bone), Is.True, e.Key + " " + change.Bone);
                    Assert.That(change.Side == 'L', Is.EqualTo(e.Key == "smirk"), e.Key);
                }
        }

        [Test]
        public void TheLipRows_AreThoseEitherSideOfTheAtlasMouthRow()
        {
            BuildHead();
            Assert.That(FaceSolver.LipRows(_rows), Is.EqualTo(new[] { 17, 18 }));
            Assert.That(FaceSolver.LipRows(new[] { 0.1, 0.2 }), Is.EqualTo(new[] { 0, 1 }), "none below the mouth row: the last pair");
        }

        // ---- jaw and lip shares ----------------------------------------------------------------------------------------

        [Test]
        public void JawShares_PartTheLipsAlongTheLipLine()
        {
            BuildHead();
            float[] jaw = FaceSolver.JawShares(_points, _uvs, Marks(), _rows, Stride);
            Near(jaw[5], 1.1292675594631874e-7, 1e-9);
            Near(jaw[367], 0, 1e-9, "above the lip line, on the middle: none");
            Near(jaw[388], 0.6600450873374939, FloatTol, "below it, off the middle");
            Near(jaw[381], 0.3443852365016937, FloatTol);
            Near(jaw[430], 0.5945205688476562, FloatTol, "the chin's own share, on the middle");
            Near(jaw[514], 0.5945205688476562, FloatTol);
            Near(jaw[378], 0.03401326388120651, FloatTol);
            double sum = 0;
            foreach (float s in jaw) sum += s;
            Near(sum, 75.08775894297708, 1e-3);
        }

        [Test]
        public void LipShares_KeepEachLipToItsSideOfTheLine()
        {
            BuildHead();
            FaceSolver.LipShares(_uvs, _rows, Stride, out float[] upper, out float[] lower);
            Assert.That(new[] { upper[0], lower[0] }, Is.EqualTo(new[] { 1f, 1f }));
            Assert.That(new[] { upper[10], lower[10] }, Is.EqualTo(new[] { 1f, 0f }), "the middle above the line");
            Assert.That(new[] { upper[388], lower[388] }, Is.EqualTo(new[] { 0f, 1f }), "the middle below it");
            Assert.That(new[] { upper[381], lower[381] }, Is.EqualTo(new[] { 1f, 1f }), "past the corner both are whole");
        }

        // ---- the expressions -------------------------------------------------------------------------------------------

        private static readonly object[][] WithJaw =
        {
            new object[] { "fury", 341, -0.08, -2.3843345505883917 }, new object[] { "fear", 103, 0.0, 2.2172549056995194 }, new object[] { "fearOpen", 332, -0.16, -4.7025723852311785 },
            new object[] { "press", 32, 0.0, -0.17588427244299965 }, new object[] { "jawLeft", 327, 0.0, 3.616281255497597 }, new object[] { "shout", 371, -0.32, -9.78324439660446 },
            new object[] { "calm", 69, 0.0, 0.3490850563393906 }, new object[] { "pain", 178, 0.0, 2.168741531933847 }, new object[] { "smirk", 89, 0.0, 1.0756300359189481 },
            new object[] { "jawOpen", 352, -0.32, -9.395594439418346 }, new object[] { "browUp", 69, 0.0, 1.6067658480023965 }, new object[] { "browDown", 65, 0.0, -1.5517395021161065 },
            new object[] { "squint", 134, 0.0, 0.8938802244374529 }, new object[] { "smile", 143, 0.0, 2.391544017009437 }, new object[] { "frown", 29, 0.0, -0.47946309379767627 },
        };

        [TestCaseSource(nameof(WithJaw))]
        public void AnExpression_MovesTheWebsPointsByTheWebsAmounts(object[] row)
        {
            BuildHead();
            Dictionary<string, double[]> marks = Marks();
            float[] jaw = FaceSolver.JawShares(_points, _uvs, marks, _rows, Stride);
            FaceSolver.LipShares(_uvs, _rows, Stride, out float[] up, out float[] low);
            Dictionary<string, ExpressionShape> compiled = FaceSolver.CompileExpressions(_points, marks, jaw, up, low);
            Assert.That(compiled.Count, Is.EqualTo(16));
            ExpressionShape shape = compiled[(string)row[0]];
            Assert.That(shape.Index.Length, Is.EqualTo((int)row[1]), (string)row[0]);
            Near(shape.Swing, (double)row[2], Tol, "swing");
            double sum = 0;
            foreach (float d in shape.Delta) sum += d;
            Near(sum, (double)row[3], 1e-3, "sum of the offsets");
        }

        [Test]
        public void WithoutTheJawShares_TheJawsOwnPatchTurnsAndNoSwingIsKept()
        {
            BuildHead();
            Dictionary<string, ExpressionShape> compiled = FaceSolver.CompileExpressions(_points, Marks());
            Assert.That(compiled["fury"].Swing, Is.EqualTo(0));
            Assert.That(compiled["fearOpen"].Index.Length, Is.EqualTo(341));
            Assert.That(compiled["jawOpen"].Index.Length, Is.EqualTo(362));
            double sum = 0;
            foreach (float d in compiled["shout"].Delta) sum += d;
            Near(sum, -9.617430462997618, 1e-3);
        }

        [Test]
        public void TheFirstPointsOfAnExpression_AreTheWebsToTheFloat()
        {
            BuildHead();
            Dictionary<string, double[]> marks = Marks();
            float[] jaw = FaceSolver.JawShares(_points, _uvs, marks, _rows, Stride);
            FaceSolver.LipShares(_uvs, _rows, Stride, out float[] up, out float[] low);
            Dictionary<string, ExpressionShape> compiled = FaceSolver.CompileExpressions(_points, marks, jaw, up, low);
            ExpressionShape fury = compiled["fury"];
            Assert.That(new[] { fury.Index[0], fury.Index[1], fury.Index[2] }, Is.EqualTo(new[] { 155, 156, 157 }));
            double[] want = { 0.00004932408774038777, -0.0010196272050961852, 0.00016241366392932832, 0.00004862785499426536, -0.002107779961079359, 0.0004059278580825776, 0, -0.0020789343398064375, 0 };
            for (int i = 0; i < want.Length; i++) Near(fury.Delta[i], want[i], 1e-7, "fury " + i);
            ExpressionShape smirk = compiled["smirk"];
            Assert.That(smirk.Index[0], Is.EqualTo(199));
            double[] smirkWant = { 0.000015264819012372755, -0.001131902332417667, 0, 0.000037171888834564015, -0.0019508840050548315, 0 };
            for (int i = 0; i < smirkWant.Length; i++) Near(smirk.Delta[i], smirkWant[i], 1e-7, "smirk " + i);
        }

        [Test]
        public void ABlend_AddsTheWeightedShapesInTheScale_AndIgnoresWhatItDoesNotKnow()
        {
            BuildHead();
            Dictionary<string, double[]> marks = Marks();
            float[] jaw = FaceSolver.JawShares(_points, _uvs, marks, _rows, Stride);
            FaceSolver.LipShares(_uvs, _rows, Stride, out float[] up, out float[] low);
            Dictionary<string, ExpressionShape> compiled = FaceSolver.CompileExpressions(_points, marks, jaw, up, low);
            var offsets = new float[_points.Length];
            var weights = new Dictionary<string, double> { ["fury"] = 0.5, ["shout"] = 0.25, ["smirk"] = 1, ["nope"] = 1 };
            Assert.That(FaceSolver.BlendExpressions(compiled, weights, offsets, new[] { 1, 1.1, 0.9 }), Is.True);
            double sum = 0, abs = 0;
            foreach (float o in offsets) { sum += o; abs += Math.Abs(o); }
            Near(sum, -2.525022609958114, 1e-3);
            Near(abs, 7.656175588066844, 1e-3);
            Near(offsets[388 * 3], -0.028960298746824265, 1e-6);
            Near(offsets[388 * 3 + 1], -0.04066550359129906, 1e-6);
            Near(offsets[388 * 3 + 2], 0.005162511952221394, 1e-6);
            Near(offsets[306 * 3 + 1], 0.0352201871573925, 1e-6);
            Assert.That(FaceSolver.BlendExpressions(compiled, new Dictionary<string, double> { ["calm"] = 0 }, offsets), Is.False);
            Assert.That(Array.TrueForAll(offsets, o => o == 0), Is.True, "cleared first");
        }

        // ---- the skin's stretch ----------------------------------------------------------------------------------------

        [Test]
        public void TheGridStretch_IsTheDistanceBetweenNeighboursAfterOverBefore_HeldToAQuarterAndFour()
        {
            BuildHead();
            var after = new double[_points.Length];
            for (int i = 0; i < after.Length; i++)
                after[i] = (float)(i % 3 == 0 ? _points[i] * 1.2 : i % 3 == 1 ? _points[i] * 0.8 + 0.1 * _points[i - 1] : _points[i] * 1.5);
            float[] st = FaceSolver.GridStretch(_points, after, RowCount, Stride);
            Assert.That(st.Length, Is.EqualTo(RowCount * Stride * 2));
            Near(st[0], 1.205243706703186, FloatTol); Near(st[1], 0.815333902835846, FloatTol);
            Near(st[5 * 2], 1.314061164855957, FloatTol); Near(st[5 * 2 + 1], 0.8264482021331787, FloatTol);
            Near(st[220 * 2], 1.5, FloatTol); Near(st[220 * 2 + 1], 0.8306339979171753, FloatTol);
            double total = 0;
            foreach (float s in st) total += s;
            Near(total, 1174.6971481442451, 1e-2);

            var crushed = new double[_points.Length];
            for (int i = 0; i < crushed.Length; i++) crushed[i] = (float)(i % 3 == 2 ? _points[i] * 20 : _points[i] * 0.01);
            float[] st2 = FaceSolver.GridStretch(_points, crushed, RowCount, Stride);
            Assert.That(st2[220 * 2], Is.EqualTo(4f));
            Assert.That(st2[220 * 2 + 1], Is.EqualTo(0.25f));
        }

        // ---- the head's own rig ----------------------------------------------------------------------------------------

        [Test]
        public void TheExpressionRig_MixesWeights_FollowsTheSkirt_AndTellsHowTheMouthIsParted()
        {
            BuildHead();
            var rig = new FaceExpressionRig(_points, _uvs, _rows, Stride, 20, new[] { 1, 1.1, 0.9 });
            Near(rig.LipRest, 0.07125420080042212, 1e-6);
            Assert.That(rig.LipPlaces, Is.EqualTo(new[] { 0.68, 0.72 }).Within(1e-12));
            Assert.That(rig.Compiled["fury"].Index.Length, Is.EqualTo(341));
            Assert.That(rig.Compiled["fearOpen"].Index.Length, Is.EqualTo(332));
            Assert.That(rig.Compiled["jawOpen"].Index.Length, Is.EqualTo(352));
            Assert.That(rig.Compiled["shout"].Index[rig.Compiled["shout"].Index.Length - 1], Is.EqualTo(545), "the skirt's last row follows the rim");
            Assert.That(rig.Compiled["fear"].Index[rig.Compiled["fear"].Index.Length - 1], Is.EqualTo(412));

            Assert.That(rig.Set(new Dictionary<string, double> { ["fury"] = 0.5, ["shout"] = 0.25 }), Is.True);
            Near(Sum(rig.Offsets), -3.0429521791431853, 1e-3);
            Near(rig.Parted(), 0.14241672076798573, 1e-5);
            rig.Mouth(out double parted, out double jaw, out double upper, out double lower);
            Near(parted, 0.14241672076798573, 1e-5); Near(jaw, 0.020915893843655574, 1e-5); Near(upper, 0.07804962992668152, 1e-5); Near(lower, 0.04027326590728284, 1e-5);

            Assert.That(rig.Set(new Dictionary<string, double> { ["fury"] = 0.5, ["shout"] = 0.252 }), Is.False, "a change under a few thousandths is not written again");

            Assert.That(rig.Set(new Dictionary<string, double> { ["fear"] = 0.6, ["bogus"] = 1 }, false), Is.True);
            Near(Sum(rig.Offsets), 1.3935053049208364, 1e-3);
            Near(rig.Parted(), 0, 1e-9);
            rig.Mouth(out parted, out jaw, out upper, out lower);
            Near(lower, 0.0049654110334813595, 1e-5);

            Assert.That(rig.Set(new Dictionary<string, double> { ["fear"] = 0.6, ["shout"] = 7 }, true), Is.True);
            Near(Sum(rig.Offsets), -8.687663602971043, 1e-3);
            rig.Mouth(out parted, out jaw, out upper, out lower);
            Near(parted, 0.1434919425839145, 1e-5); Near(jaw, 0.06916188897635442, 1e-5); Near(upper, 0.05737971514463425, 1e-5); Near(lower, 0, 1e-9);

            Assert.That(rig.Set(new Dictionary<string, double>()), Is.True, "the face back to rest is written once");
            Near(Sum(rig.Offsets), 0, 1e-9);
            rig.Mouth(out parted, out jaw, out upper, out lower);
            Assert.That(new[] { parted, jaw, upper, lower }, Is.EqualTo(new[] { 0.0, 0.0, 0.0, 0.0 }));
        }

        private static double Sum(float[] values)
        {
            double sum = 0;
            foreach (float v in values) sum += v;
            return sum;
        }

        // ---- makeup colour against the skin ----------------------------------------------------------------------------

        private static void AssertRgb(double[] got, double r, double g, double b, double tol = Tol)
        {
            Near(got[0], r, tol, "r"); Near(got[1], g, tol, "g"); Near(got[2], b, tol, "b");
        }

        [Test]
        public void ReadingAndWritingColours_RoundTripTheHex()
        {
            AssertRgb(FaceMakeupColour.Rgb("#ff8000"), 1, 128 / 255.0, 0);
            AssertRgb(FaceMakeupColour.Rgb("nonsense"), 0, 0, 0);
            Assert.That(FaceMakeupColour.HexOf(new[] { 1.0, 0.5, -3 }), Is.EqualTo("#ff8000"));
            Near(FaceMakeupColour.Luminance(new[] { 1.0, 1.0, 1.0 }), 1, 1e-12);
        }

        [Test]
        public void ANudeFollowsTheSkinsDepth_AStatementColourDoesNot()
        {
            // on the reference skin nothing changes
            AssertRgb(FaceMakeupColour.Fit("#d47a72", 1, "#c58c64"), 0.831372549019608, 0.47843137254901963, 0.44705882352941173);
            // a deep skin deepens a nude as far as its adapt allows: none, some, all
            AssertRgb(FaceMakeupColour.Fit("#d47a72", 0, "#4a3020"), 0.831372549019608, 0.47843137254901963, 0.44705882352941173);
            AssertRgb(FaceMakeupColour.Fit("#d47a72", 0.55, "#4a3020"), 0.49716882549729485, 0.2756193808575656, 0.2559260968895896);
            AssertRgb(FaceMakeupColour.Fit("#d47a72", 1, "#4a3020"), 0.32639116685677944, 0.17546210795628892, 0.16204619160957862);
            AssertRgb(FaceMakeupColour.Fit("#a8324a", 0.55, "#4a3020"), 0.4427580389744812, 0.12156836945804128, 0.186895081902063);
            AssertRgb(FaceMakeupColour.Fit("#ffffff", 1, "#4a3020"), 0.8600541260084692, 0.8600541260084692, 0.8600541260084692);
            AssertRgb(FaceMakeupColour.Fit("#3b2a22", 0.55, "#4a3020"), 0.21044953002874456, 0.1492363171984584, 0.12043009939597088);
            // a fair skin holds a colour nearly as it is (the exponent is a quarter)
            AssertRgb(FaceMakeupColour.Fit("#ffffff", 1, "#f3d9c4"), 1, 1, 1);
            // a vivid pink keeps almost all of itself even on black: the follow falls off with its saturation
            AssertRgb(FaceMakeupColour.Fit("#ff2d95", 0.55, "#000000"), 0.9373634303983602, 0.16210097579945182, 0.5460404771246257);
            AssertRgb(FaceMakeupColour.Fit("#ff2d95", 1, "#000000"), 0.8890388217751419, 0.15118479708800914, 0.5165982188378275);
            AssertRgb(FaceMakeupColour.Fit("#d47a72", 1, "#000000"), 0.23998790507257692, 0.12764262345711513, 0.1176563762024074);
        }

        [Test]
        public void TheValues_ForALookOnASkin_AreTheWebs()
        {
            MakeupValues korean = FaceMakeupColour.Values(FaceMakeup.None().WithLook("korean"), "#c58c64");
            Assert.That(korean.Worn, Is.True);
            AssertRgb(korean.Colours["blush"], 0.5459390862944162, 0.41484396956039465, 0.45091735821782003);
            AssertRgb(korean.Colours["shadow"], 0.5162436548223349, 0.5207142857142857, 0.6660000000000003);
            AssertRgb(korean.Colours["crease"], 0.4431472081218274, 0.3985714285714284, 0.513);
            AssertRgb(korean.Colours["lip"], 0.5116751269035533, 0.237857142857143, 0.3330000000000002);
            AssertRgb(korean.Colours["liner"], 0.04568527918781726, 0.04821428571428571, 0.07200000000000001);
            AssertRgb(korean.Colours["contour"], 0.30455999999999994, 0.324, 0.34344);
            AssertRgb(korean.Colours["highlight"], 0.58752, 0.5760000000000001, 0.5587200000000001);
            AssertRgb(korean.Colours["paleBase"], 0.526751269035533, 0.6814285714285714, 0.9108);
            Near(korean.Numbers["blush"], 0.85, Tol); Near(korean.Numbers["blushRow"], 0.54, Tol); Near(korean.Numbers["lip"], 0.95, Tol);
            Near(korean.Numbers["gradient"], 0.9, Tol); Near(korean.Numbers["finish"], 0.5, Tol); Near(korean.Numbers["reach"], 0.25, Tol);
            Assert.That(korean.Numbers.Count, Is.EqualTo(26));

            MakeupValues goth = FaceMakeupColour.Values(FaceMakeup.None().WithLook("goth"), "#4a3020");
            AssertRgb(goth.Colours["blush"], 0.5061268432002086, 0.37109221556348415, 0.3427183280107634);
            AssertRgb(goth.Colours["shadow"], 0.2325761791803628, 0.306776236230286, 0.5119430610182023);
            AssertRgb(goth.Colours["lip"], 0.11621188438847826, 0.12514964326525957, 0.2417348100648671);
            AssertRgb(goth.Colours["liner"], 0.12162162162162161, 0.140625, 0.225);
            AssertRgb(goth.Colours["paleBase"], 1.2527027027027027, 1.8150000000000004, 2.6550000000000007);
            Near(goth.Numbers["blush"], 0, Tol); Near(goth.Numbers["pale"], 1, Tol); Near(goth.Numbers["finish"], -0.5, Tol);

            MakeupValues bare = FaceMakeupColour.Values(FaceMakeup.None(), "#f3d9c4");
            Assert.That(bare.Worn, Is.False);
            AssertRgb(bare.Colours["blush"], 0.42526879250612426, 0.2809940262862298, 0.26364037021869213);
            AssertRgb(bare.Colours["paleBase"], 0.4440740740740741, 0.4715668202764977, 0.5087755102040817);
            Near(bare.Numbers["blush"], 0, Tol); Near(bare.Numbers["lip"], 0, Tol); Near(bare.Numbers["reach"], 0.4, Tol);
        }

        [Test]
        public void ChangedPartsAndAStrength_ScaleTheAmounts_AndAMetalKeepsItsColour()
        {
            FaceMakeup makeup = FaceMakeup.None().WithStrength(0.5).WithPart("lip.amount", 0.8).WithPart("blush.amount", 0.6).WithPart("shadow.metal", 1)
                .WithColour("lip.colour", "#aa1133").WithColour("shadow.colour", "#d4af37");
            MakeupValues v = FaceMakeupColour.Values(makeup, "#8d5524");
            Assert.That(v.Worn, Is.True);
            AssertRgb(v.Colours["blush"], 0.44672474863830774, 0.3323128033537717, 0.3084714905575586);
            AssertRgb(v.Colours["shadow"], 0.6058389025344425, 0.8275269295213445, 0.5950094921768585);
            AssertRgb(v.Colours["crease"], 0.27537452769541093, 0.29351154718682937, 0.5725331071236555);
            AssertRgb(v.Colours["lip"], 0.5031658378258954, 0.07814253633564953, 0.581443133909303);
            Near(v.Numbers["blush"], 0.37927223626223944, Tol, "blush amount scaled by strength and the skin's depth");
            Near(v.Numbers["lip"], 0.4, Tol); Near(v.Numbers["metal"], 0.5, Tol);
        }

        [Test]
        public void ACrowdHeadsVertex_IsPaintedByItsAtlasPlace()
        {
            MakeupValues v = FaceMakeupColour.Values(FaceMakeup.None().WithLook("korean").WithStrength(0.9), "#8d5524");
            double[][] want =
            {
                new[] { 0.6781009771064808, 0.24562428969794067, 0.2357931969555731 },
                new[] { 0.586275519359536, 0.3756135704895592, 0.27851869115011 },
                new[] { 0.5362690243763181, 0.39278933901387575, 0.3248296589342788 },
                new[] { 0.5737069536872994, 0.38456199287542725, 0.3148473405985113 },
                new[] { 0.5015105778117154, 0.35183685213104215, 0.2819428703742196 },
            };
            double[][] at = { new[] { 0.5, 0.3 }, new[] { 0.35, 0.45 }, new[] { 0.5, 0.62 }, new[] { 0.42, 0.56 }, new[] { 0.2, 0.7 } };
            for (int i = 0; i < at.Length; i++)
                AssertRgb(FaceMakeupColour.PaintAt(new[] { 0.5, 0.35, 0.28 }, at[i][0], at[i][1], v, "#8d5524", 0.0668, 0.44, 0.027, 0.013, 0.70), want[i][0], want[i][1], want[i][2], 1e-9);
            MakeupValues bare = FaceMakeupColour.Values(FaceMakeup.None(), "#8d5524");
            Assert.That(FaceMakeupColour.PaintAt(new[] { 0.5, 0.35, 0.28 }, 0.5, 0.62, bare, "#8d5524", 0.0668, 0.44, 0.027, 0.013, 0.70), Is.EqualTo(new[] { 0.5, 0.35, 0.28 }));
        }
    }
}
