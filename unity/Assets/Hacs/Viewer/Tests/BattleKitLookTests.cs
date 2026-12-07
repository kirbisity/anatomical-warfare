using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice P1d and P1e, a kit a look: a battle's crowd is dressed with one armour build a look (ArmourPipeline.LookKey: the sex and the dress's pieces,
    /// whatever their colours; the record's template, crowdview.js crowdShapeKey, is nearly a man a shape in a cast battle), and every other colouring of
    /// the look is that mesh with its own colours and materials, as the page shares a shape between its colourings (render.js shareShape). Held here
    /// against the build a colouring that slice P1b made:
    /// - the shape: the armour built from the colouring's OWN dress on the look's first man (his body record and his body's muscleKg, statureM and
    ///   exercise, which sculpt the girths: the kit's girth is its look's first man's, and that is this slice's stated difference from a build a
    ///   colouring) is the shared build, every array bit for bit: nothing of a dress outside the look's key shapes the armour;
    /// - the colours: the colours the renderer hands the shader for the colouring are the page's paint of that own build (ArmourSkins.Paint with no
    ///   shape: render.js paintBody's port), float for float, on the same split of the triangles, with the same materials' palette.
    /// Node needed, as <see cref="BattleKitTests"/>.
    /// </summary>
    public class BattleKitLookTests
    {
        private static int HexOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        private static void Same<T>(T[] want, T[] got, string what)
        {
            if (want == null || got == null) { Assert.IsTrue(want == null && got == null, what + ": one is null"); return; }
            Assert.AreEqual(want.Length, got.Length, what + " length");
            var compare = EqualityComparer<T>.Default;
            // (a float's NaN is its own equal here: EqualityComparer<float> compares as Equals does)
            for (int i = 0; i < want.Length; i++) if (!compare.Equals(want[i], got[i])) Assert.Fail($"{what}[{i}]: {want[i]} against {got[i]}");
        }

        private static void SameBuild(FitFinal want, FitFinal got, string what)
        {
            Assert.AreEqual(want.Vertices, got.Vertices, what + " vertices");
            Assert.AreEqual(want.HiddenTriangles, got.HiddenTriangles, what + " hidden triangles");
            Same(want.Positions, got.Positions, what + " positions");
            Same(want.Normals, got.Normals, what + " normals");
            Same(want.Uvs, got.Uvs, what + " uvs");
            Same(want.Indices, got.Indices, what + " indices");
            Same(want.Regions, got.Regions, what + " regions");
            Same(want.Rigid, got.Rigid, what + " rigid");
            Same(want.SkinIndex, got.SkinIndex, what + " skinIndex");
            Same(want.SkinWeight, got.SkinWeight, what + " skinWeight");
            Same(want.Sway, got.Sway, what + " sway");
            Same(want.Air, got.Air, what + " air");
            Same(want.FallOff, got.FallOff, what + " fallOff");
            Same(want.FallWay, got.FallWay, what + " fallWay");
        }

        private static void SameSplit(SplitParts want, SplitParts got, string what)
        {
            Same(want.Body, got.Body, what + " body part");
            Same(want.Steel, got.Steel, what + " steel part");
            Same(want.Cloth, got.Cloth, what + " cloth part");
            Same(want.Foil, got.Foil, what + " foil part");
            Same(want.Worn, got.Worn, what + " worn part");
            Same(want.Kinds, got.Kinds, what + " tile kinds");
            for (int k = 0; k < want.Kinds.Length; k++) Same(want.Tiles[k], got.Tiles[k], what + " tiles of " + want.Kinds[k]);
        }

        /// <summary>
        /// <paramref name="everyColouring"/>: every colouring that shares a shape's mesh is built again on its own (the 74 men); else the first such
        /// colouring of each shape (the 510: a build a shape more, not a build a colouring).
        /// </summary>
        [TestCase("battle-pyongyang", 74, true)]
        [TestCase("battle-pyongyang-walls", 510, false)]
        public void AColouringIsItsShapesKitInItsOwnColours(string fight, int men, bool everyColouring)
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
            Shader armour = Shader.Find(BattleViewer.ArmourShader);
            Assert.IsNotNull(armour, "Hacs/Armour");
            bool was = BodyRenderer.DressCrowd;
            var sim = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-kitlook-test.log"));
            var bodies = new BodyRenderer(null, armour);
            try
            {
                Assert.IsTrue(sim.WaitHello(20000), "hello: " + sim.Failure);
                sim.StartBout(fight, 1593);
                Assert.IsTrue(sim.WaitStatus(60000), "the start's answer: " + sim.Failure);
                LiveJsFrames bout = sim.Frames;
                Assert.AreEqual(men, bout.FighterCount);
                BodyRenderer.DressCrowd = true;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                bodies.Build(bout);
                long ms = watch.ElapsedMilliseconds;
                Assert.Greater(bodies.CrowdKitShapes, 0, "kits built");
                Assert.Less(bodies.CrowdKitShapes, bodies.CrowdKits, "fewer kits built than colourings dressed");
                BaseRig[] rigs = BaseRig.Shared();
                var kitOfShape = new Dictionary<int, ArmourSkin>();
                for (int s = 0; s < bodies.SkinCount; s++)
                {
                    bodies.KitOfSkin(s, out int[] ownMen, out int shape, out ArmourSkin kit, out _, out float[] colours);
                    // (the shape's own skin: its first man's colouring's)
                    if (shape >= 0 && colours == null && ownMen.Length > 0 && bout.Fighter(ownMen[0]).Colouring == shape) kitOfShape[shape] = kit;
                }
                int shared = 0, checkedColourings = 0, differentColours = 0;
                var seen = new HashSet<int>();
                var farOfShape = new Dictionary<int, FarMesh>();
                for (int s = 0; s < bodies.SkinCount; s++)
                {
                    bodies.KitOfSkin(s, out int[] skinMen, out int shape, out ArmourSkin kit, out Mesh mesh, out float[] colours);
                    if (shape < 0 || colours == null) continue;
                    shared++;
                    Assert.IsTrue(kitOfShape.TryGetValue(shape, out ArmourSkin first), "skin " + s + ": its shape's own kit");
                    Assert.AreSame(first.Split.Mesh, mesh, "skin " + s + " is drawn on its shape's mesh");
                    Assert.AreEqual(first.Paint.Final.Vertices * 3, colours.Length, "skin " + s + ": a colour a vertex");
                    // (slice P1e) his far body is his shape's kit merged (crowdview.js simplifyTemplate), in his own colours (clusterColors): never the bare skin's
                    bodies.FarOfSkin(s, out Mesh far, out float[] farColours);
                    Assert.IsNotNull(farColours, "skin " + s + ": a far body in its kit's colours");
                    Assert.AreEqual(far.vertexCount * 3, farColours.Length, "skin " + s + ": a colour a far vertex");
                    if (!farOfShape.TryGetValue(shape, out FarMesh shapeFar)) farOfShape[shape] = shapeFar = FarBody.Build(first.Paint.Final, first.Paint.Colors, first.Paint.SkinMask);
                    Assert.Less(shapeFar.Vertices, first.Paint.Final.Vertices / 2, "skin " + s + ": the far body is the coarser");
                    Same(FarBody.ClusterColors(shapeFar, colours), farColours, "skin " + s + " far colours");
                    if (!everyColouring && !seen.Add(shape)) continue;
                    // the colouring's own build and paint, as slice P1b made a kit a colouring (on the shape's man: the body the page's shape is built on)
                    FighterInfo of = bout.Fighter(bout.Fighter(skinMen[0]).Colouring), on = bout.Fighter(shape);
                    string k = fight + " " + of.Name + " (shape of " + on.Name + ")";
                    BaseRig rig = rigs[on.Body.Has(BodyRecord.Female) ? 1 : 0];
                    ArmourDress ownDress = ArmourPipeline.DressOf(of.Dress), firstDress = ArmourPipeline.DressOf(on.Dress);
                    // (the body is the look's first man's: his record, and the three numbers of his body the sculpt reads beside it)
                    ownDress.MuscleKg = firstDress.MuscleKg;
                    ownDress.StatureM = firstDress.StatureM;
                    ownDress.Exercise = firstDress.Exercise;
                    FitFinal own = ArmourPipeline.Build(on.Body, ownDress, rig);
                    SameBuild(own, first.Paint.Final, k);
                    ArmourPaint paint = ArmourSkins.Paint(on.Body, of.Dress, rig, HexOf(of.Skin), HexOf(of.CornerColour), own);
                    Same(paint.Colors, colours, k + " colours");
                    SameSplit(paint.Parts, first.Paint.Parts, k);
                    Assert.AreEqual(paint.Matte, kit.Paint.Matte, k + " matte");
                    Assert.AreEqual(paint.Lacquer, kit.Paint.Lacquer, k + " lacquer");
                    Assert.AreEqual(paint.Cord, kit.Paint.Cord, k + " cord");
                    Assert.AreEqual(first.Split.Parts.Length, kit.Materials.Length, k + ": a material a part");
                    bool differs = false;
                    for (int i = 0; i < colours.Length && !differs; i++) differs = colours[i] != first.Paint.Colors[i];
                    if (differs) differentColours++;
                    checkedColourings++;
                }
                TestContext.WriteLine($"{fight}: {men} men, {bodies.CrowdKits} colourings in their kit on {bodies.CrowdKitShapes} kits built ({bodies.CrowdKitLooks} looks), {shared} of them a shape's mesh in their own colours; {checkedColourings} built again on their own and the same, {differentColours} of those coloured otherwise than their shape's first; the bodies built in {ms} ms, {bodies.Vertices} vertices; {bodies.OpenTimes}");
                Assert.LessOrEqual(bodies.CrowdKitShapes, bodies.CrowdKitLooks, "a kit a look at most");
                Assert.Greater(shared, 0, "colourings drawn on a shape's mesh");
                Assert.Greater(checkedColourings, 0, "colourings checked");
                Assert.Greater(differentColours, 0, "colourings whose colours are not their shape's");
            }
            finally
            {
                BodyRenderer.DressCrowd = was;
                bodies.Dispose();
                sim.Dispose();
            }
        }
    }
}
