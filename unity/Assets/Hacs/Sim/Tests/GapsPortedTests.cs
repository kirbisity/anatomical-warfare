using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B9r: test/gaps.test.js (515af919), the source test of physics/gaps.js (Gaps.cs), its cases, assertions and tolerances as the JS has
    /// them. All ten pass under `node --test test/gaps.test.js` at 515af919. Not ported here, as they measure through tools with no C# port:
    /// :161 (tools/weapon-strikes.js strikeAt, which WeaponArtsPlayedTests waits on too) and :174 (tools/gaps.js pairing). Gaps.cs's three
    /// guards (gapsOf's key outside GapsView, gapOpening's part with no bend, gapUnder's gaps.mail of another kind) are for shapes the data
    /// never holds: outfits.js builds every `gear.gaps` (spec.gaps, gapsWithArms, gapsWithHelm) of the nine keys GapsView carries, with
    /// `mail` 'all', a list or absent, and BLADES.gaps.zones' bend shapes are only on UpperArm, Forearm, Thigh and Shank (B9r's findings).
    /// </summary>
    public class GapsPortedTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static readonly WorldContent Content = WorldContent.Load(T);

        private static BladesGaps Rule => T.Weapons.Blades.Gaps;

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static World Made(BodyInputs red, BodyInputs blue, uint seed) =>
            Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = red }, new WorldEntry { Inputs = blue } }, Content.Given(new WorldOptions { Seed = seed }));

        /// <summary>gaps.test.js:22 standing: a man of the knight's build in `kind`, standing a moment.</summary>
        private static Fighter Standing(string kind, double design = 0)
        {
            BodyInputs inputs = BodyInputs.JsWith(Preset("knight"), ("style", "boxing"), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design))), ("accessories", new string[0]));
            World world = Made(inputs, Preset("contender"), 1);
            Engine.Sim.Advance(world, 0.5, null);
            return world.Fighters[0];
        }

        private static double[] At(Fighter man, int particle) => Fighters.Point(man.X, particle);

        /// <summary>gaps.test.js:29 onTrunk: the surface of his trunk `height` of the way up from hips to neck, `round` degrees from the front towards his left.</summary>
        private static (double[] Point, double[] Normal) OnTrunk(Fighter man, double height, double round)
        {
            GapTrunkFrame frame = Gaps.TrunkFrame(T, man);
            double angle = (round * Math.PI) / 180;
            double[] normal = V3.Add(V3.Scale(frame.Forward, JsMath.Cos(angle)), V3.Scale(frame.Left, JsMath.Sin(angle)));
            double radius = man.Body.Segments["trunk"].SkinRadius * 0.78;
            return (V3.Add(V3.Add(frame.Pelvis, V3.Scale(frame.Spine, height)), V3.Scale(normal, radius)), normal);
        }

        /// <summary>gaps.test.js:38 onHead: the surface of his head facing `rise` up (the sine) and `round` degrees round from his front.</summary>
        private static (double[] Point, double[] Normal) OnHead(Fighter man, double rise, double round)
        {
            GapTrunkFrame frame = Gaps.TrunkFrame(T, man);
            double[] up = V3.Normalize(V3.Sub(At(man, P.Head), At(man, P.Neck)));
            double[] forward = V3.Normalize(V3.Sub(frame.Forward, V3.Scale(up, V3.Dot(frame.Forward, up))));
            double[] side = V3.Cross(up, forward);
            double angle = (round * Math.PI) / 180;
            double flat = JsMath.Sqrt(1 - rise * rise);
            double[] normal = V3.Add(V3.Scale(up, rise), V3.Scale(V3.Add(V3.Scale(forward, JsMath.Cos(angle)), V3.Scale(side, JsMath.Sin(angle))), flat));
            return (V3.Add(At(man, P.Head), V3.Scale(normal, man.Body.Lengths.HeadRadius)), normal);
        }

        private static string ZoneOnTrunk(Fighter man, double height, double round)
        {
            (double[] point, double[] normal) = OnTrunk(man, height, round);
            return Gaps.GapZoneAt(T, man, "trunk", point, normal);
        }

        private static string ZoneOnHead(Fighter man, double rise, double round)
        {
            (double[] point, double[] normal) = OnHead(man, rise, round);
            return Gaps.GapZoneAt(T, man, "head", point, normal);
        }

        /// <summary>physics.js protectionAt(gear, key), read as the callers of gapUnder read it.</summary>
        private static WoundGuard ProtectionAt(GearTraits gear, string key) => WoundGuard.Of(Arms.ProtectionAt(T, gear, key));

        // test/gaps.test.js:52
        [Test]
        public void TheMiddleOfTheBreastplateTheBackPlateAndTheCrownNeverHaveAGap_TheArmpitTheGroinTheThroatAndTheSightsDo()
        {
            foreach (string kind in new[] { "knight", "samuraiTosei", "mingElite", "ottomanHeavy", "samurai", "conquistadorPlate" })
            {
                Fighter man = Standing(kind);
                foreach (double height in new[] { 0.2, 0.4, 0.6, 0.75 })
                    foreach (double round in new double[] { 0, 20, 40, -40 })
                        Assert.That(ZoneOnTrunk(man, height, round), Is.Null, kind + ": the breast at " + height + ", " + round + "°");
                foreach (double height in new[] { 0.1, 0.5, 0.8 })
                    foreach (double round in new double[] { 150, 180, -160 })
                        Assert.That(ZoneOnTrunk(man, height, round), Is.Null, kind + ": the back at " + height + ", " + round + "°");
                foreach (double round in new double[] { 0, 90, 180 }) Assert.That(ZoneOnHead(man, 0.8, round), Is.Null, kind + ": the crown");
                Assert.That(ZoneOnTrunk(man, 0.8, 90), Is.EqualTo("armpit"), kind + ": under the arm");
                Assert.That(ZoneOnTrunk(man, 0.8, -95), Is.EqualTo("armpit"), kind + ": under the other arm");
                Assert.That(ZoneOnTrunk(man, 0.82, 132), Is.EqualTo("armpit"), kind + ": behind the arm, high");
                // (The Ming long coat's skirt closes the groin: outfits.js BRIGANDINE_MAKES.ming; a point there finds only its seams.)
                if (kind == "mingElite") Assert.That(ZoneOnTrunk(man, 0.02, 10), Is.Not.EqualTo("groin"), kind + ": under the long coat's skirt");
                else Assert.That(ZoneOnTrunk(man, 0.02, 10), Is.EqualTo("groin"), kind + ": under the fauld");
                Assert.That(ZoneOnHead(man, -0.75, 10), Is.EqualTo("neck"), kind + ": the throat");
                Assert.That(ZoneOnHead(man, -0.4, 170), Is.EqualTo("neck"), kind + ": the nape");
            }
            // The flank of the breastplate is plate; laced armour parts a little there (`lacing`), never at the breast.
            Assert.That(ZoneOnTrunk(Standing("knight"), 0.4, 90), Is.Null);
            Assert.That(ZoneOnTrunk(Standing("samurai"), 0.4, 90), Is.EqualTo("lacing"));
        }

        // test/gaps.test.js:76
        [Test]
        public void TheSightsOfAClosedHelm_TheFaceOfAnOpenOne_AClearVisorNone_TheHelmetsCheekAndBrowAreSteel()
        {
            Assert.That(Standing("knight").Body.Gear.HelmFace, Is.EqualTo("closed"));
            Assert.That(Standing("samuraiTosei").Body.Gear.HelmFace, Is.EqualTo("closed"));
            Assert.That(Standing("ottomanHeavy").Body.Gear.HelmFace, Is.EqualTo("closed"));
            Assert.That(Standing("ottomanHeavy", 1).Body.Gear.HelmFace, Is.EqualTo("open"));
            Assert.That(Standing("oyoroi").Body.Gear.HelmFace, Is.EqualTo("open"));
            Assert.That(Standing("riot").Body.Gear.HelmFace, Is.EqualTo("sealed"));
            Assert.That(ZoneOnHead(Standing("knight"), 0.15, 10), Is.EqualTo("visor"));
            Assert.That(ZoneOnHead(Standing("knight"), -0.3, 10), Is.Null, "the bevor");
            Assert.That(ZoneOnHead(Standing("knight"), 0.15, 80), Is.Null, "the side of the helm");
            Assert.That(ZoneOnHead(Standing("ottomanHeavy", 1), -0.3, 30), Is.EqualTo("face"));
            Assert.That(ZoneOnHead(Standing("riot"), 0.15, 0), Is.Null);
            Assert.That(ZoneOnHead(Standing("riot"), -0.75, 0), Is.EqualTo("neck"));
        }

        // test/gaps.test.js:93
        [Test]
        public void TheBendOfTheKneeAndTheInsideOfTheElbowAreGaps_TheShinAndTheForearmsMiddleArePlate()
        {
            Fighter man = Standing("knight");
            double[] knee = At(man, P.LKnee);
            double[] thigh = V3.Normalize(V3.Sub(knee, At(man, P.LHip)));
            double[] fold = V3.Sub(At(man, P.LFoot), knee);
            double[] back = V3.Normalize(V3.Sub(fold, V3.Scale(thigh, V3.Dot(fold, thigh))));
            double thighSkin = man.Body.Segments["lThigh"].SkinRadius;
            double[] behind = V3.Add(V3.Lerp(At(man, P.LHip), knee, 0.9), V3.Scale(back, thighSkin));
            Assert.That(Gaps.GapZoneAt(T, man, "lThigh", behind, back), Is.EqualTo("knee"));
            Assert.That(Gaps.GapZoneAt(T, man, "lThigh", V3.Add(V3.Lerp(At(man, P.LHip), knee, 0.9), V3.Scale(back, -thighSkin)), V3.Scale(back, -1)), Is.Null, "the knee cop");
            double[] shin = V3.Normalize(V3.Sub(At(man, P.LFoot), knee));
            double[] across = V3.Normalize(V3.Cross(shin, new double[] { 0, 1, 0 }));
            Assert.That(Gaps.GapZoneAt(T, man, "lShank", V3.Add(V3.Lerp(knee, At(man, P.LFoot), 0.5), across), across), Is.Null, "the greave");
            double[] elbow = At(man, P.RElbow);
            double[] upper = V3.Normalize(V3.Sub(elbow, At(man, P.RShoulder)));
            double[] lower = V3.Sub(At(man, P.RHand), elbow);
            double[] crease = V3.Normalize(V3.Sub(lower, V3.Scale(upper, V3.Dot(lower, upper))));
            Assert.That(Gaps.GapZoneAt(T, man, "rUpperArm", V3.Add(V3.Lerp(At(man, P.RShoulder), elbow, 0.9), crease), crease), Is.EqualTo("elbow"));
            Assert.That(Gaps.GapZoneAt(T, man, "rUpperArm", V3.Lerp(At(man, P.RShoulder), elbow, 0.5), crease), Is.Null, "the rerebrace");
        }

        // test/gaps.test.js:114
        [Test]
        public void APointFindsAGapFarMoreThanAnEdge_NoEdgeFindsOneInAFullHarnessNorGoesThroughTheSights_TheLacingOnlyAPoint()
        {
            GearTraits knight = Standing("knight").Body.Gear;
            GearTraits lamellar = Standing("samurai").Body.Gear;
            Assert.That(Gaps.GapChance(T, knight, "armpit", "thrust"), Is.EqualTo(Rule.Thrust));
            Assert.That(Gaps.GapChance(T, knight, "armpit", "swing"), Is.EqualTo(0), "cutProof");
            Assert.That(Gaps.GapChance(T, knight, null, "thrust"), Is.EqualTo(0), "no zone, no gap");
            Assert.That(Gaps.GapChance(T, lamellar, "armpit", "swing"), Is.EqualTo(Rule.Swing));
            Assert.That(Gaps.GapChance(T, lamellar, "visor", "swing"), Is.EqualTo(0), "an edge does not go through a slit");
            double lacing = Gaps.GapChance(T, lamellar, "lacing", "thrust");
            Assert.That(lacing > 0 && lacing <= 0.15 * Rule.Thrust, Is.True, "the lacing: a small share");
            Assert.That(Gaps.GapChance(T, lamellar, "lacing", "swing"), Is.EqualTo(0));
            Assert.That(Rule.Swing < Rule.Thrust / 2, Is.True);
        }

        /// <summary>gaps.test.js:129 under: what a blow into gap `zone` of kit `kind` meets on part `key`.</summary>
        private static WoundGuard Under(string kind, string zone, string key = "trunk")
        {
            GearTraits gear = Standing(kind).Body.Gear;
            return Gaps.GapUnder(T, gear, zone, ProtectionAt(gear, key));
        }

        /// <summary>`assert.deepEqual(guard, { blunt, cut, pierce })`: those three keys, of those values, and no other.</summary>
        private static void AssertGuardIs(WoundGuard guard, BladesGapLayer layer, string message)
        {
            Assert.That(guard.Blunt, Is.EqualTo(layer.Blunt), message + ": blunt");
            Assert.That(guard.Cut, Is.EqualTo(layer.Cut), message + ": cut");
            Assert.That(guard.Pierce, Is.EqualTo(layer.Pierce), message + ": pierce");
            Assert.That(guard.Deflects == null && guard.Worn == null && guard.Bites == null && guard.Stuff == null, Is.True, message + ": no other key");
        }

        // test/gaps.test.js:127
        [Test]
        public void MailUnderTheGapsWhereHistoryPutsIt_ElseTheDoublet_TheBareFaceBehindTheSights()
        {
            BladesGapLayer mail = Rule.Layers["mail"];
            foreach (string zone in new[] { "armpit", "elbow", "groin", "neck" })
            {
                AssertGuardIs(Under("knight", zone), mail, "knight: " + zone);
                AssertGuardIs(Under("joan", zone), mail, "Joan: " + zone);
            }
            // The tosei's kusari only in the kote's sleeve at the elbow, and butted: a point opens it. The armpit, the groin and the
            // throat (wakibiki, a mailed haidate, the nodowa: extras few wore) the clothes under the dō.
            BladesGapLayer butted = Rule.Layers["butted"];
            Assert.That(Under("samuraiTosei", "elbow", "lForearm").Pierce, Is.LessThanOrEqualTo(butted.Pierce), "tosei: the kote at the elbow");
            Assert.That(butted.Pierce < mail.Pierce && butted.Cut < mail.Cut, Is.True, "butted rings below riveted mail");
            foreach (string zone in new[] { "armpit", "groin", "neck" }) Assert.That(Under("samuraiTosei", zone).Pierce, Is.EqualTo(Rule.Under.Pierce), "tosei: " + zone);
            Assert.That(Under("knight", "knee").Pierce, Is.EqualTo(Rule.Under.Pierce), "the back of the knee: the arming hose");
            Assert.That(Under("knight", "visor", "head").Pierce, Is.EqualTo(0), "behind the sights, the face");
            Assert.That(Under("conquistadorPlate", "armpit").Cut, Is.EqualTo(mail.Cut), "the mail sleeves");
            Assert.That(Under("conquistadorPlate", "groin").Pierce, Is.EqualTo(Rule.Under.Pierce), "his breeches");
            // Mail-and-plate and mail coats: a gap meets mail, never more than the coat itself.
            WoundGuard krug = ProtectionAt(Standing("ottomanHeavy").Body.Gear, "trunk");
            Assert.That(Under("ottomanHeavy", "armpit").Pierce, Is.EqualTo(Js.Min(mail.Pierce, krug.Pierce ?? double.NaN)));
            // (The alp's mirror plates over the breast stop a point better than his rings: in a gap only the rings.)
            Assert.That(Under("gaziAlp", "groin").Pierce, Is.EqualTo(Js.Min(mail.Pierce, ProtectionAt(Standing("gaziAlp").Body.Gear, "trunk").Pierce ?? double.NaN)));
            Assert.That(Under("ottomanHeavy", "face", "head").Pierce, Is.EqualTo(0), "the chichak leaves the face");
            // No documented voiders: the coat's padding.
            Assert.That(Under("mingElite", "armpit").Pierce, Is.EqualTo(Rule.Under.Pierce));
            // The Stechzeug's helm is bolted to the breast: no throat between them.
            Fighter max = Standing("tournament");
            Assert.That(ZoneOnHead(max, -0.75, 10), Is.Null);
            Assert.That(ZoneOnTrunk(max, 0.8, 90), Is.EqualTo("armpit"));
        }

        // test/gaps.test.js:190
        [Test]
        public void TheFinishersDaggerLooksForAGapInAKnightOnTheFloorAndGoesInAtIt_PutToTheBreastNever()
        {
            // (34 of the first 40 seeds find the gap; 3, 12, 15, 19, 25 and 31 strike the helm beside it)
            foreach (uint seed in new uint[] { 1, 2, 4, 5, 6 })
            {
                foreach (string region in new[] { null, "breast" })
                {
                    World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = Preset("light"), Corner = "red" }, new WorldEntry { Inputs = Preset("knight"), Corner = "blue" } },
                        Content.Given(new WorldOptions { Seed = seed }));
                    world.Armed = true;
                    ControlOrders orders = ControlFns.NewOrders();
                    ControlPlay k = Play.Fresh();
                    Fighter me = world.Fighters[0], him = world.Fighters[1];
                    Fighters.PlaceFighter(him, me.Root[0] + 1, me.Root[1] + 0.1 * (seed % 2));
                    void Step(double seconds) => Engine.Sim.Advance(world, seconds, (w, dt) =>
                    {
                        Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                        ControlFns.DirectFighter(k, w, me, orders, dt);
                    });
                    Step(0.3);
                    him.State = "down";
                    him.DownTimer = 8;
                    him.Knockdowns = 1;
                    Step(0.8);
                    // (Of his kit alone, the sights of his helm (bare behind) or the throat (the mail standard); lying, the gap he can get at: planFinisher.)
                    string least = FinisherFns.LeastProtected(Ai, T, him).Region;
                    Assert.That(least == "face" || least == "throat", Is.True, least);
                    Assert.That(FinisherFns.StartFinisher(Ai, world, me, him, region != null ? new StartFinisherOptions { Region = region } : new StartFinisherOptions()), Is.True);
                    Step(3);
                    List<SimEvent> struck = world.Events.Where(each => each.Kind == "landed" && each.Attacker == me.Id && each.Defender == him.Id).ToList();
                    Assert.That(struck.Count >= 1, Is.True, "seed " + seed + ": struck");
                    bool IntoAGap(SimEvent each) => each.Effects != null && each.Effects.Contains("into a gap in the armour");
                    if (region != null) Assert.That(struck.All(each => !IntoAGap(each)), Is.True, "seed " + seed + ": the breastplate has no gap");
                    else Assert.That(struck.Any(each => !string.IsNullOrEmpty(each.GapZone) && IntoAGap(each)), Is.True, "seed " + seed + ": in at a gap");
                }
            }
        }

        // test/gaps.test.js:217
        [Test]
        public void AnOpenFaceIsMetNotFound_APointOrAnEdgeAlike_AsOftenAsTheHelmetLeavesItBare_ASlotIsStillFound()
        {
            double open = Rule.Zones["face"].Open.Value;
            Assert.That(Gaps.GapChance(T, new GearTraits(), "face", "thrust"), Is.EqualTo(open));
            Assert.That(Gaps.GapChance(T, new GearTraits(), "face", "swing"), Is.EqualTo(open));
            // Broad cheek pieces (the galea, the Montefortino) and a nasal (the chichak) leave less of it bare.
            HelmetSpec galea = T.Outfits.Helmets["galea"], chichak = T.Outfits.Helmets["chichak"];
            Assert.That(galea.FaceOpen < chichak.FaceOpen && chichak.FaceOpen < open, Is.True);
            Assert.That(Gaps.GapChance(T, new GearTraits { Helmet = galea }, "face", "swing"), Is.EqualTo(galea.FaceOpen));
            Assert.That(Gaps.GapChance(T, new GearTraits(), "visor", "thrust"), Is.EqualTo(Rule.Thrust));
        }

        // test/gaps.test.js:226
        [Test]
        public void JapaneseArmourLeavesMoreOfEachZoneOpenThanAHarness_TheOyoroiMost_ThenTheLacedAndTheToseiSamurai()
        {
            // (`gapsOf(OUTFITS[kind])`: the outfit spec read as gear, of which gapsOf reads only `gaps`.)
            GapsView Of(string kind) => Gaps.GapsOf(T, new GearTraits { Gaps = T.Outfits.Outfits[kind].Gaps });
            double Open(string kind) => Of(kind).Thrust ?? double.NaN;
            Assert.That(Open("oyoroi") > Open("samuraiTosei") && Open("samuraiTosei") > Rule.Thrust && Open("samurai") > Rule.Thrust, Is.True);
            Assert.That(Of("oyoroi").Lacing > Of("samuraiTosei").Lacing && Of("samuraiTosei").Lacing > 0, Is.True);
        }
    }
}
