// B-CEN: the pods' stops turned into what doctrine.js does, each held by a mechanism test (no JS recording: D54).
// - doctrine.js:187 keepDoctrine (DoctrineFns.KeepDoctrine, CommandFns.Keep.cs): a side of pods (inputs.doctrine or a pod, BodyInputs' since
//   B-CEN) keeps its picture of the field every DOCTRINE `every` s; a side of none keeps none. The enemy in a fight with ours are its prizes,
//   dearest first by worthOf (:176), which keeps each one's kit level once (`docWorth`, armycost.js kitLevel: World.KitLevel, the
//   content's, WorldOptions.KitLevel); a world not given it stops there.
// - doctrine.js:752, :805 the pod's `spot` (shape-overrides ADDED): a shooter whose man comes within `retire` m files back behind the nearest
//   pike, `behind` m back and `file` m to his side, and walks to it; the line's push clears it (the key kept, null).
// - doctrine.js:713 a volley made fresh (`{ opened: -Infinity, rank: null }`, no count: DoctrineVolley.rank a double? since B-CEN): his man
//   out of the gun's effective range, he holds; in it, his rank's volley opens and counts one.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class DoctrinePodsTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static BodyInputs Man(string preset, string pod = null, string style = null)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets[preset]);
            if (style != null) inputs.Style = style;
            // (Keys the preset lacks are added as the source's spread adds them: a field set alone is no key, and normaliseInputs' spread drops it.)
            return pod == null ? inputs : BodyInputs.JsWith(inputs, ("doctrine", "pods"), ("pod", pod));
        }

        /// <summary>A world of `red` then `blue`, each man put at his `[x, z]` on the floor.</summary>
        private static World Field((BodyInputs Inputs, double[] At)[] red, (BodyInputs Inputs, double[] At)[] blue)
        {
            var entries = new List<WorldEntry>();
            foreach (var man in red) entries.Add(new WorldEntry { Inputs = man.Inputs, Corner = "red" });
            foreach (var man in blue) entries.Add(new WorldEntry { Inputs = man.Inputs, Corner = "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            for (int i = 0; i < red.Length + blue.Length; i++) Put(world.Fighters[i], i < red.Length ? red[i].At : blue[i - red.Length].At);
            return world;
        }

        private static void Put(Fighter fighter, double[] at)
        {
            double[] was = DoctrineFns.DocAt(fighter);
            for (int i = 0; i < fighter.X.Length; i += 3)
            {
                fighter.X[i] += at[0] - was[0];
                fighter.X[i + 2] += at[1] - was[1];
                fighter.Prev[i] += at[0] - was[0];
                fighter.Prev[i + 2] += at[1] - was[1];
            }
        }

        [Test]
        public void ASideOfPodsKeepsItsPictureEveryHalfSecond_ASideOfNoneKeepsNone()
        {
            World world = Field(
                new[] { (Man("heavy", "delta"), new double[] { 0, 0 }), (Man("light", "delta"), new double[] { 0, 2 }) },
                new[] { (Man("heavy"), new double[] { 30, 0 }), (Man("light"), new double[] { 30, 2 }) });
            world.Time = 1;
            DoctrineFns.KeepDoctrine(D, world);
            Assert.That(world.Doctrine.ContainsKey("blue"), Is.False, "blue fights by no doctrine: no picture");
            Doctrine picture = world.Doctrine["red"];
            Assert.That(picture.At, Is.EqualTo(1));
            Assert.That(picture.Mid, Is.EqualTo(new double[] { 0, 1 }).Within(1e-9), "the middle of his foot");
            Assert.That(picture.Foe, Is.EqualTo(new double[] { 30, 1 }).Within(1e-9), "the enemy's middle");
            Assert.That(picture.Axis, Is.EqualTo(new double[] { 1, 0 }).Within(1e-9), "the way to him");
            double back = Js.Max(D.Doctrine.Doctrine.Pods.Alpha.Behind, 6);
            Assert.That(picture.Reserve, Is.EqualTo(new[] { -back, 1 }).Within(1e-9), "`behind` m back of the middle (or 6 behind his rearmost foot)");
            Assert.That(picture.Gap, Is.EqualTo(30).Within(1e-9), "the nearest of his foot to the nearest of ours");
            Assert.That((picture.Charge, picture.Hold), Is.EqualTo(((bool?)false, false)), "no charge beyond `halt` m (DOCTRINE.line.hold false: never held)");
            Assert.That(picture.Foot, Is.EqualTo(new double[] { 2, 3 }), "his men on foot, shooting nothing");
            Assert.That(picture.Prizes, Is.Empty, "none of his in a fight with ours");
            Assert.That(picture.ShotRank.Count, Is.EqualTo(0), "no shot of ours");
            Assert.That(picture.Ranks, Is.EqualTo(1), "`max(1, min(ranks, shooters))`");

            world.Time = 1.2;
            DoctrineFns.KeepDoctrine(D, world);
            Assert.That(world.Doctrine["red"], Is.SameAs(picture), "kept within DOCTRINE `every` s");
            world.Time = 1.5;
            DoctrineFns.KeepDoctrine(D, world);
            Assert.That(world.Doctrine["red"], Is.Not.SameAs(picture), "made afresh once `every` s have gone");
            Assert.That(world.Doctrine["red"].At, Is.EqualTo(1.5));
        }

        [Test]
        public void HisMenInAFightWithOursAreThePrizes_DearestFirst_EachOnesKitKeptOnce()
        {
            World world = Field(
                new[] { (Man("heavy", "delta"), new double[] { 0, 0 }), (Man("light", "delta"), new double[] { 0, 3 }) },
                new[] { (Man("heavy"), new double[] { 1.5, 0 }), (Man("light"), new double[] { 1.5, 3 }), (Man("heavy"), new double[] { 40, 0 }) });
            DoctrineFns.KeepDoctrine(D, world);
            Doctrine picture = world.Doctrine["red"];
            Fighter near0 = world.Fighters[2];
            Fighter near1 = world.Fighters[3];
            Fighter far = world.Fighters[4];
            Assert.That(near0.DocWorth, Is.EqualTo(world.KitLevel(near0.Body.Inputs)), "worthOf: `fighter.docWorth ??= kitLevel(inputs)`");
            Assert.That(near1.DocWorth, Is.EqualTo(world.KitLevel(near1.Body.Inputs)));
            Assert.That(far.DocWorth, Is.Null, "a man in no fight is not weighed");
            var engaged = new List<Fighter> { near0, near1 };
            Js.StableSort(engaged, (a, b) => DoctrineFns.WorthOf(world, b) - DoctrineFns.WorthOf(world, a));
            var want = new List<double>();
            for (int i = 0; i < engaged.Count && i < D.Doctrine.Doctrine.Pods.Alpha.Worthiest; i++) want.Add(engaged[i].Id);
            Assert.That(picture.Prizes, Is.EqualTo(want), "the engaged, dearest first (the general's worth doubled), the `worthiest` of them");
            Assert.That(picture.Worn, Is.EqualTo(new double[] { near0.Id, near1.Id }), "worn: in a fight with ours");
            Assert.That(picture.Pinned, Is.Empty, "pinned only on an epsilon's or a beta's point");
            Assert.That(picture.Gap, Is.EqualTo(1.5).Within(1e-9));
            Assert.That(picture.Charge, Is.True, "within `halt` m: the push");
        }

        [Test]
        public void AWorldNotGivenTheKitLevelStopsAtWorthOf()
        {
            World world = Field(
                new[] { (Man("heavy", "delta"), new double[] { 0, 0 }) },
                new[] { (Man("heavy"), new double[] { 1, 0 }), (Man("light"), new double[] { 0, 1 }) });
            world.KitLevel = null;
            Assert.That(() => DoctrineFns.KeepDoctrine(D, world), Throws.TypeOf<NotPortedException>().With.Message.Contains("doctrine.js:177 worthOf"));
        }

        [Test]
        public void AShooterWhoseManComesOnFilesBehindTheNearestPike_ThePushClearsHisSpot()
        {
            var spec = D.Doctrine.Doctrine.Pods.DeltaShot;
            World world = Field(
                new[] { (Man("heavy", "deltaShot", "matchlock"), new double[] { 0, 0 }), (Man("light", "delta"), new double[] { 0, 2 }) },
                new[] { (Man("heavy"), new double[] { spec.Retire - 3, 0 }) });
            Fighter shooter = world.Fighters[0];
            Fighter foe = world.Fighters[2];
            DoctrineFns.KeepDoctrine(D, world);
            Doctrine picture = world.Doctrine["red"];
            Assert.That(picture.Charge, Is.True, "his man within `halt` m");
            Assert.That(DoctrineFns.LineMove(D, world, shooter, foe), Is.Null, "the push: he fights as he would");
            Pod state = shooter.Pod;
            Assert.That((state.Phase, state.Filed, state.Spot), Is.EqualTo(("free", (bool?)false, (double[])null)));

            Assert.That(DoctrineFns.FileBehindPikes(D, world, shooter, foe), Is.True, "his man within `retire` m: he files back");
            double[] pike = DoctrineFns.DocAt(world.Fighters[1]);
            double[] left = { -picture.Axis[1], picture.Axis[0] };
            double side = shooter.Id % 2 != 0 ? 1 : -1;
            var spot = new[] { pike[0] - picture.Axis[0] * spec.Behind + left[0] * spec.File * side, pike[1] - picture.Axis[1] * spec.Behind + left[1] * spec.File * side };
            Assert.That(state.Spot, Is.EqualTo(spot).Within(1e-12), "`behind` m back of the pike, `file` m to his side");
            Assert.That((state.Phase, state.Filed), Is.EqualTo(("line", (bool?)true)));
            Assert.That(shooter.GoTo, Is.EqualTo(new[] { spot[0], 0, spot[1] }).Within(1e-12), "walking to it");

            Assert.That(DoctrineFns.LineMove(D, world, shooter, foe), Is.Null);
            Assert.That((state.Phase, state.Spot), Is.EqualTo(("free", (double[])null)), "the push: `phase = 'free'`, `spot = null`");
            Assert.That(((IJsKeyLogged)state).KeyLog.Has("spot"), Is.True, "`state.spot = null` keeps the key");
        }

        [Test]
        public void AVolleyMadeFreshHoldsNoRankNorCount_HisManInRangeItOpensAndCountsOne()
        {
            World world = Field(
                new[] { (Man("heavy", "deltaShot", "matchlock"), new double[] { 0, 0 }) },
                new[] { (Man("heavy"), new double[] { 400, 0 }) });
            Fighter shooter = world.Fighters[0];
            Fighter foe = world.Fighters[1];
            Assert.That(shooter.Weapon.Loaded && shooter.Weapon.Spec.Shot != null, Is.True, "a loaded gun");
            DoctrineFns.KeepDoctrine(D, world);
            world.Time = 2;
            Assert.That(DoctrineFns.DoctrineHoldsFire(D, world, shooter, foe), Is.True, "his man beyond the gun's effective range: held");
            DoctrineVolley volley = world.DoctrineVolley["red"];
            Assert.That((volley.Opened, volley.Rank, volley.Count), Is.EqualTo((double.NegativeInfinity, (double?)null, (double?)null)), "`{ opened: -Infinity, rank: null }`");

            double spread = shooter.Weapon.Spec.Shot.Spread;
            double range = D.Formation.Drill.HoldFire.HalfBreadth / (double.IsNaN(spread) ? 0.014 : spread);
            Put(foe, new[] { Js.Max(D.Doctrine.Doctrine.Pods.DeltaShot.Close + 1, range / 2), 0 });
            Assert.That(DoctrineFns.DoctrineHoldsFire(D, world, shooter, foe), Is.False, "in range, his rank's volley due: he fires");
            Assert.That(world.DoctrineVolley["red"], Is.SameAs(volley), "`??=`: the side's one volley");
            Assert.That((volley.Opened, volley.Rank, volley.Count), Is.EqualTo((2.0, (double?)0, (double?)1)), "opened now, by the foremost rank, the first");
            Assert.That(DoctrineFns.DoctrineHoldsFire(D, world, shooter, foe), Is.False, "within its `window`: his rank's own");
        }
    }
}
