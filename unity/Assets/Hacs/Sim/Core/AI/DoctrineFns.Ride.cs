// src/doctrine.js's riders (slice B5), line for line in the source's order: podOf (doctrine.js:136), worthOf (:176), alphaHome (:308),
// isKnight (:345), lancerPrey (:361), alphaPrize (:384), gammaPrey (:398), doctrineRide (:516), alphaRide (:565), gammaRide (:620).
// Written against the census' types (the side's picture: Doctrine; his pod's state: Pod). What the census never saw is read as absent through a
// named stand-in and throws where written (D19, needs/b5.md; the tripwires in AiRidingGoldenTests): the pod's `closeSince`, `charges`,
// `lastCharge` and `side`, a man's `docWorth`. worthOf's measure is armycost.js kitLevel, the content's (WorldOptions.KitLevel, which the world
// does not keep): it throws NotPorted, so every pick that weighs a man's kit (isKnight, lancerPrey, gammaPrey) waits on it.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class DoctrineFns
    {
        // ---- doctrine.js:133 RANK_PODS, :136 podOf --------------------------------------------------------------------------------------

        /// <summary>doctrine.js:133 RANK_PODS: the pod of a man of the order's ranks by his rank (`army.rank.style`'s middle word), or undefined.</summary>
        private static string RankPod(string rank)
        {
            switch (rank)
            {
                case "alpha": return "alpha";
                case "beta": return "beta";
                case "gamma": return "gamma";
                case "pike": return "delta";
                case "shot": return "deltaShot";
                case "epsilon": return "epsilon";
                case "lancer": return "epsilonHorse";
                default: return null;
            }
        }

        /// <summary>
        /// doctrine.js:136 podOf(fighter): a man's pod (inputs `pod`, cast.js ORDER_PODS; else read off his rank under a doctrine), or null.
        /// His inputs are his body's (else `fighter.inputs`, the census' none); a man with neither is read as his own inputs in the source
        /// (`?? fighter`), whose `pod` is his pod's state: that case throws.
        /// </summary>
        public static string PodOf(Fighter fighter)
        {
            if (fighter == null) return null;
            BodyInputs inputs = fighter.Body?.Inputs ?? FighterInputsOf(fighter);
            if (inputs == null) throw new NotPortedException("doctrine.js:137 podOf: a man with no inputs (`?? fighter`: his pod's state read as his pod)");
            if (!string.IsNullOrEmpty(inputs.Pod)) return inputs.Pod;
            if (string.IsNullOrEmpty(InputsDoctrineOf(inputs))) return null;
            string unit = inputs.RankUnit;
            if (unit == null) return null;
            string[] words = unit.Split('.');
            return words.Length > 1 ? RankPod(words[1]) : null;
        }

        // ---- doctrine.js:176 worthOf, :308 alphaHome, :345 isKnight ---------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:176 worthOf(world, fighter): what a man's kit is worth to a charge (armycost.js kitLevel, kept once as `fighter.docWorth`),
        /// the enemy general's twice. kitLevel is the content's measure, which the world does not keep: a man not yet worth anything (`docWorth`
        /// unset) waits on it; one whose worth is kept is read.
        /// </summary>
        public static double WorthOf(World world, Fighter fighter)
        {
            if (fighter.DocWorth == null)
                throw new NotPortedException("doctrine.js:177 worthOf: armycost.js kitLevel (the content's, WorldOptions.KitLevel: not kept on the world)");
            double? general = null;
            if (world.Generals != null && fighter.Corner != null && world.Generals.TryGetValue(fighter.Corner, out General entry) && entry != null) general = entry.Id;
            if (general == null && world.Commanders != null && fighter.Corner != null && world.Commanders.TryGetValue(fighter.Corner, out double? commander)) general = commander;
            return fighter.DocWorth.Value * (general == fighter.Id ? 2 : 1);
        }

        /// <summary>doctrine.js:308 alphaHome(world, fighter, picture): a reserve rider's place: the side's reserve, the riders of his pod spread across it.</summary>
        public static double[] AlphaHome(AiData d, World world, Fighter fighter, Doctrine picture)
        {
            string pod = PodOf(fighter);
            var riders = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner == fighter.Corner && PodOf(man) == pod) riders.Add(man);
            }
            int index = riders.IndexOf(fighter);
            double offset = (index - (riders.Count - 1) / 2.0) * d.Doctrine.Doctrine.Pods.Alpha.Spacing;
            return new[] { picture.Reserve[0] - picture.Axis[1] * offset, picture.Reserve[1] + picture.Axis[0] * offset };
        }

        /// <summary>doctrine.js:345 isKnight(world, fighter, man): a rider kitted at DOCTRINE.pods.alpha `knightShare` of the alpha's own kit or more.</summary>
        public static bool IsKnight(AiData d, World world, Fighter fighter, Fighter man) =>
            man.Mount != null && WorthOf(world, man) >= d.Doctrine.Doctrine.Pods.Alpha.KnightShare * WorthOf(world, fighter);

        // ---- doctrine.js:361 lancerPrey, :384 alphaPrize, :398 gammaPrey -------------------------------------------------------------------

        /// <summary>doctrine.js:361 lancerPrey(world, fighter): the enemy's dearest-kitted rider up, else his dearest-kitted man on foot stuck in a fight; or null.</summary>
        public static Fighter LancerPrey(AiData d, World world, Fighter fighter)
        {
            Doctrine picture = PictureOf(world, fighter);
            var prizes = new OrderedSet<double>();
            if (picture?.Prizes != null) for (int i = 0; i < picture.Prizes.Length; i++) prizes.Add(picture.Prizes[i]);
            Fighter best = null;
            bool bestRider = false;
            double most = double.NegativeInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner == fighter.Corner || man.Corner == "grey" || man.Dormant == true || !DocUp(man)) continue;
                bool rider = man.Mount != null;
                // Never head-on into a knight's levelled lance: a rider only while he is stuck in a fight with ours or riding at a man of ours on foot.
                Fighter focused = man.Focus != null ? ManAt(world, man.Focus.Value) : null;
                if (!prizes.Contains(man.Id) && !(rider && focused != null && focused.Mount == null)) continue;
                if (bestRider && !rider) continue;
                double worth = WorthOf(world, man);
                if ((rider && !bestRider) || worth > most)
                {
                    best = man;
                    bestRider = rider;
                    most = worth;
                }
            }
            return best;
        }

        /// <summary>doctrine.js:384 alphaPrize(world, fighter, picture): the worthiest prize stuck in a fight within reach, by a clear lane; or null.</summary>
        public static Fighter AlphaPrize(AiData d, World world, Fighter fighter, Doctrine picture)
        {
            var spec = d.Doctrine.Doctrine.Pods.Alpha;
            double[] at = DocAt(fighter);
            for (int i = 0; i < picture.Prizes.Length; i++)
            {
                Fighter man = ManAt(world, picture.Prizes[i]);
                if (man == null || !DocUp(man) || DocApart(at, DocAt(man)) > spec.Reach || InHedge(world, man, spec.Hedge, spec.HedgeWithin)) continue;
                // A knight only worn down (wounded or unhorsed: the finisher), never fresh.
                if ((IsKnight(d, world, fighter, man) && man.LastWoundedBy == null && !(man.Body?.Inputs?.Mounted == true && man.Mount == null)) || PackedAbout(world, man, spec.Packed, spec.PackWithin)) continue;
                if (LaneClear(d, world, fighter, at, man)) return man;
            }
            return null;
        }

        /// <summary>`picture[kind]` for a gamma's order (DOCTRINE.pods.gamma.order: gun, bow, horse, foot): the ids of the enemy's men of that kind.</summary>
        private static IReadOnlyList<double> PictureKind(Doctrine picture, string kind)
        {
            switch (kind)
            {
                case "gun": return picture.Gun;
                case "foot": return picture.Foot;
                case "shot": return picture.Shot;
                case "bow": return Ids(picture.Bow);
                case "horse": return Ids(picture.Horse);
                default: throw new NotPortedException("doctrine.js:409 gammaPrey: picture." + kind + " (no such list)");
            }
        }

        private static IReadOnlyList<double> Ids(List<JsValue> list)
        {
            var ids = new double[list.Count];
            for (int i = 0; i < list.Count; i++) ids[i] = list[i].Number;
            return ids;
        }

        /// <summary>doctrine.js:398 gammaPrey(world, fighter, picture): the enemy's shot first, then his horse, then his foot; nearest of the first kind there is, out of any hedge of points.</summary>
        public static Fighter GammaPrey(AiData d, World world, Fighter fighter, Doctrine picture)
        {
            var spec = d.Doctrine.Doctrine.Pods.Gamma;
            double[] at = DocAt(fighter);
            string[] order = spec.Order;
            double ceiling = spec.Outclass * WorthOf(world, fighter);
            var worn = new OrderedSet<double>();
            if (picture.Worn != null) for (int i = 0; i < picture.Worn.Length; i++) worn.Add(picture.Worn[i]);
            for (int k = 0; k < order.Length; k++)
            {
                string kind = order[k];
                Fighter best = null;
                double least = double.PositiveInfinity;
                Fighter fallback = null;
                IReadOnlyList<double> ids = PictureKind(picture, kind);
                for (int i = 0; i < ids.Count; i++)
                {
                    double id = ids[i];
                    Fighter man = ManAt(world, id);
                    if (man == null || !DocUp(man) || (WorthOf(world, man) >= ceiling && !worn.Contains(id))) continue;
                    if (kind == "foot" && PackedAbout(world, man, spec.Packed, spec.PackWithin)) continue;
                    double apart = DocApart(at, DocAt(man));
                    if (apart >= least) continue;
                    if (InHedge(world, man, spec.Hedge, spec.HedgeWithin))
                    {
                        if (fallback == null) fallback = man;
                        continue;
                    }
                    best = man;
                    least = apart;
                }
                if (best != null) return best;
                if (kind == order[order.Length - 1] && fallback != null) return fallback;
            }
            return null;
        }

        // ---- the pod's keys the census never saw (D19) ----------------------------------------------------------------------------------

        /// <summary>`state.closeSince`: since when an enemy has been close (null: none).</summary>
        internal static double? PodCloseSinceOf(Pod state) => state.CloseSince.Kind == JsKind.Number ? state.CloseSince.Number : (double?)null;

        /// <summary>`state.lastCharge`: when the pod last charged (absent: never).</summary>
        internal static double? PodLastChargeOf(Pod state) => state.LastCharge;

        // ---- doctrine.js:516 doctrineRide -----------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:516 doctrineRide(world, fighter, opponent, style, dt, { ride, gunfight }): a rider's horse under his pod's doctrine
        /// (ai.js decide, before the wing or the riding AI): true when it has set his horse's goal this think.
        /// </summary>
        public static bool DoctrineRide(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt, DoctrineRideOptions options)
        {
            RideFn ride = options?.Ride;
            GunfightFn gunfight = options?.Gunfight;
            string pod = PodNowOf(d, world, fighter);
            Doctrine picture = !string.IsNullOrEmpty(pod) ? PictureOf(world, fighter) : null;
            if (picture == null || picture.Mid == null || fighter.Mount == null) return false;
            Pod state = fighter.Pod;
            if (state == null) return false;
            if (pod == "alpha") return AlphaRide(d, world, fighter, opponent, style, dt, ride, gunfight, picture, state);
            if (pod == "gamma") return GammaRide(d, world, fighter, opponent, style, dt, ride, gunfight, picture, state);
            if (pod == "epsilonHorse")
            {
                var spec = d.Doctrine.Doctrine.Pods.EpsilonHorse;
                Horse horse = fighter.Mount;
                double[] home = AlphaHome(d, world, fighter, picture);
                if (state.Phase == "withdraw")
                {
                    if (DocApart(new[] { horse.At[0], horse.At[1] }, home) < spec.Home)
                    {
                        state.Phase = "free";
                        state.Since = world.Time;
                    }
                    else
                    {
                        RideTo(world, fighter, home, horse.Tire > 0.25 ? horse.Paces?.Canter ?? 6 : horse.Paces?.Gallop ?? 10, picture.Foe);
                        return true;
                    }
                }
                // Straight at his man, as the riding AI charges; no man for him, with the reserve.
                Fighter target = PodTargetOf(world, state);
                if (target == null || !DocUp(target))
                {
                    SetCloseSince(state, null);
                    RideTo(world, fighter, home, horse.Paces?.Canter ?? 6, picture.Foe);
                    return true;
                }
                if (state.Phase != "charge")
                {
                    state.Phase = "charge";
                    state.Since = world.Time;
                    SetCloseSince(state, null);
                }
                bool close = NearestFoe(world, fighter) < spec.Close;
                SetCloseSince(state, close ? PodCloseSinceOf(state) ?? world.Time : (double?)null);
                double? closeSince = PodCloseSinceOf(state);
                if ((closeSince != null && world.Time - closeSince.Value > spec.Stuck) || world.Time - state.Since > spec.Longest)
                {
                    state.Phase = "withdraw";
                    state.Since = world.Time;
                    SetCloseSince(state, null);
                    fighter.Ride = null;
                    fighter.JsSet("ride");
                    RideTo(world, fighter, home, horse.Paces?.Gallop ?? 10, picture.Foe);
                    return true;
                }
                ride(world, fighter, target, style, dt, new RideOptions { Gunfight = gunfight });
                return true;
            }
            return false;
        }

        /// <summary>`state.closeSince = value` (null included).</summary>
        private static void SetCloseSince(Pod state, double? value)
        {
            state.CloseSince = value.HasValue ? JsValue.Of(value.Value) : JsValue.Null;
            state.JsSet("closeSince");
        }

        // ---- doctrine.js:565 alphaRide, :620 gammaRide ---------------------------------------------------------------------------------

        /// <summary>doctrine.js:565 alphaRide: the alpha's reserve, his charge at a prize (the riding AI's), his withdrawal to the reserve.</summary>
        private static bool AlphaRide(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt, RideFn ride, GunfightFn gunfight, Doctrine picture, Pod state)
        {
            var spec = d.Doctrine.Doctrine.Pods.Alpha;
            Horse horse = fighter.Mount;
            double[] home = AlphaHome(d, world, fighter, picture);
            void ToPhase(string phase)
            {
                state.Phase = phase;
                state.Since = world.Time;
                SetCloseSince(state, null);
            }
            if (state.Phase == "reserve")
            {
                bool rested = horse.Tire <= spec.Tired && world.Time - (PodLastChargeOf(state) ?? double.NegativeInfinity) >= spec.Rest;
                // An enemy riding at him where he waits: he meets him, then rides off as from any charge; not again before `rest` s.
                Fighter threat = world.Time - (PodLastChargeOf(state) ?? double.NegativeInfinity) >= spec.Rest && opponent != null && opponent.Mount != null && DocUp(opponent)
                    && !IsKnight(d, world, fighter, opponent) && DocApart(DocAt(fighter), DocAt(opponent)) < spec.Meet ? opponent : null;
                Fighter prize = threat ?? (rested ? AlphaPrize(d, world, fighter, picture) : null);
                if (prize != null)
                {
                    ToPhase("charge");
                    state.Target = prize.Id;
                    state.Charges = (state.Charges ?? 0) + 1;
                    state.JsSet("charges");
                    state.LastCharge = world.Time;
                    state.JsSet("lastCharge");
                    fighter.Ride = null;
                    fighter.JsSet("ride");
                    fighter.Focus = prize.Id;
                    fighter.JsSet("focus");
                    world.Events?.Add(new SimEvent { Time = world.Time, Kind = "podCharge", Fighter = fighter.Id, Target = JsValue.Of(prize.Id), Effects = new List<string> { "charges" } });
                }
                else
                {
                    RideTo(world, fighter, home, horse.Paces?.Canter ?? 6, picture.Foe);
                    return true;
                }
            }
            if (state.Phase == "charge")
            {
                Fighter target = PodTargetOf(world, state);
                bool close = NearestFoe(world, fighter) < spec.Close;
                SetCloseSince(state, close ? PodCloseSinceOf(state) ?? world.Time : (double?)null);
                bool through = fighter.Ride?.Phase == "past" || fighter.Ride?.Phase == "wheel";
                double? closeSince = PodCloseSinceOf(state);
                bool stuck = closeSince != null && world.Time - closeSince.Value > spec.Stuck;
                if (target == null || !DocUp(target) || through || stuck || world.Time - state.Since > spec.Longest)
                {
                    ToPhase("withdraw");
                    state.Target = null;
                    fighter.Ride = null;
                    fighter.JsSet("ride");
                }
                else
                {
                    ride(world, fighter, target, style, dt, new RideOptions { Gunfight = gunfight });
                    return true;
                }
            }
            // Withdrawing: back to the reserve at the gallop (the canter on a blown horse), then re-formed there.
            double apart = DocApart(new[] { horse.At[0], horse.At[1] }, home);
            if (apart < spec.Home)
            {
                ToPhase("reserve");
                RideTo(world, fighter, home, horse.Paces?.Walk ?? 1.5, picture.Foe);
                return true;
            }
            double pace = horse.Tire > 0.25 ? horse.Paces?.Canter ?? 6 : horse.Paces?.Gallop ?? 10;
            RideTo(world, fighter, home, pace, picture.Foe);
            return true;
        }

        /// <summary>doctrine.js:620 gammaRide: the gamma's ride round the flank to his prey, his strike (the riding AI's), his withdrawal.</summary>
        private static bool GammaRide(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt, RideFn ride, GunfightFn gunfight, Doctrine picture, Pod state)
        {
            var spec = d.Doctrine.Doctrine.Pods.Gamma;
            Fighter target = PodTargetOf(world, state);
            Horse horse = fighter.Mount;
            if (state.Phase == "withdraw")
            {
                double[] home = AlphaHome(d, world, fighter, picture);
                if (DocApart(new[] { horse.At[0], horse.At[1] }, home) >= spec.Home)
                {
                    RideTo(world, fighter, home, horse.Tire > 0.4 ? horse.Paces?.Canter ?? 6 : horse.Paces?.Gallop ?? 10, picture.Foe);
                    return true;
                }
                state.Phase = "flank";
                state.Since = world.Time;
                state.Side = null;
                state.JsSetUndefined("side");
            }
            if (target == null || !DocUp(target))
            {
                RideTo(world, fighter, AlphaHome(d, world, fighter, picture), horse.Paces?.Canter ?? 6, picture.Foe);
                return true;
            }
            double[] me = { horse.At[0], horse.At[1] };
            double[] there = DocAt(target);
            if (state.Phase == "flank")
            {
                // Out on the flank he is on (of the enemy's middle, across the way to him), and past his target.
                double[] across = { -picture.Axis[1], picture.Axis[0] };
                double side = Js.Or(Js.Sign((me[0] - picture.Foe[0]) * across[0] + (me[1] - picture.Foe[1]) * across[1]), fighter.Id % 2 != 0 ? 1 : -1);
                if (PodSideOf(state) == null)
                {
                    state.Side = side;
                    state.JsSet("side");
                }
                double held = PodSideOf(state) ?? side;
                double[] point = { there[0] + across[0] * held * spec.Wide + picture.Axis[0] * spec.Deep, there[1] + across[1] * held * spec.Wide + picture.Axis[1] * spec.Deep };
                if (DocApart(me, there) < spec.StrikeFrom || DocApart(me, point) < spec.TurnIn || world.Time - state.Since > spec.Longest)
                {
                    state.Phase = "strike";
                    state.Since = world.Time;
                    fighter.Ride = null;
                    fighter.JsSet("ride");
                }
                else
                {
                    double pace = horse.Tire > 0.4 ? horse.Paces?.Canter ?? 6 : horse.Paces?.Gallop ?? 10;
                    RideTo(world, fighter, point, pace, there);
                    return true;
                }
            }
            // In among his foot (not his prey) `stuck` s: out, back to the reserve.
            bool footClose = FootNear(world, fighter, target, spec.Close);
            SetCloseSince(state, footClose ? PodCloseSinceOf(state) ?? world.Time : (double?)null);
            double? closeSince = PodCloseSinceOf(state);
            if (closeSince != null && world.Time - closeSince.Value > spec.Stuck)
            {
                state.Phase = "withdraw";
                state.Since = world.Time;
                SetCloseSince(state, null);
                fighter.Ride = null;
                fighter.JsSet("ride");
                world.Events?.Add(new SimEvent { Time = world.Time, Kind = "podWithdraw", Fighter = fighter.Id, Effects = new List<string>() });
                RideTo(world, fighter, AlphaHome(d, world, fighter, picture), horse.Paces?.Gallop ?? 10, picture.Foe);
                return true;
            }
            ride(world, fighter, target, style, dt, new RideOptions { Gunfight = gunfight });
            return true;
        }

        /// <summary>`state.side`: the flank he took (+1 / -1; undefined back at the reserve).</summary>
        internal static double? PodSideOf(Pod state) => state.Side;
    }
}
