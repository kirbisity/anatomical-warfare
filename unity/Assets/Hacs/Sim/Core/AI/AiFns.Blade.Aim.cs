// C8e (the blade, A10): src/ai.js's choice of where to put a blow on a man's kit and the half-sword: ai.js:5499 zoneWeights, :5516 senseArmour,
// :5540 aimZone, :5561 halfSwordPays, :5580 halfLineClear, :5596 halfMarkWorth, :5605 halfGuardFor, :5647 keepHalfSword, :5683 aimsForGap; line
// for line, in the source's order. `random` is the world's generator (world.random: Rng), drawn as the source draws it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:5499 zoneWeights' result `{ zones, weights, through }`: `through` null where he reads nothing.</summary>
    public sealed class ZoneWeights
    {
        public string[] Zones;
        public double[] Weights;
        public double[] Through;
    }

    public static partial class AiFns
    {
        /// <summary>`Math.max(...values)`: -Infinity for none; NaN if any is.</summary>
        private static double MaxOf(List<double> values)
        {
            double most = double.NegativeInfinity;
            for (int i = 0; i < values.Count; i++) most = Js.Max(most, values[i]);
            return most;
        }

        /// <summary>`values.reduce((sum, value) => sum + value, 0)`.</summary>
        private static double SumOf(double[] values)
        {
            double sum = 0;
            for (int i = 0; i < values.Length; i++) sum = sum + values[i];
            return sum;
        }

        // ---- ai.js:5499 zoneWeights, :5516 senseArmour, :5540 aimZone ---------------------------------------------------------------------

        /// <summary>ai.js:5499 zoneWeights: the places a move is aimed at and the weight of each: its drilled shares, then his reading of the kit.</summary>
        public static ZoneWeights ZoneWeightsOf(AiData d, Tables t, Fighter fighter, Fighter opponent, MoveSpec spec, double power)
        {
            var ai = d.Ai.Ai;
            string[] zones = spec.Zones ?? new[] { "body" };
            double thigh = zones.Length > 2 && zones[2] == "legs" ? ai.ThighShare : 0;
            double[] baseShares = { (1 - thigh) * (1 - ai.BodyShotShare), (1 - thigh) * ai.BodyShotShare, thigh };
            double[] drilled;
            if (zones.Length == 1) drilled = new double[] { 1 };
            else
            {
                drilled = new double[zones.Length < 3 ? zones.Length : 3]; // (`zones.slice(0, 3)`)
                for (int index = 0; index < drilled.Length; index++) drilled[index] = baseShares[index];
            }
            if (!(power > 0) || opponent?.Body?.Gear == null) return new ZoneWeights { Zones = zones, Weights = drilled, Through = null };
            var through = new double[drilled.Length];
            for (int index = 0; index < drilled.Length; index++) through[index] = HarmThrough(d, t, fighter, opponent, spec, zones[index]);
            double total = SumOf(drilled);
            double sum = 0;
            for (int index = 0; index < drilled.Length; index++) sum = sum + drilled[index] * through[index];
            double mean = sum / Js.Max(1e-6, total);
            var weights = new double[drilled.Length];
            for (int index = 0; index < drilled.Length; index++) weights[index] = drilled[index] * SensedWorth(through[index], mean, power);
            return new ZoneWeights { Zones = zones, Weights = weights, Through = through };
        }

        /// <summary>
        /// ai.js:5516 senseArmour(fighter, opponent, choices): weights the moves he might make (`choices`, in place) by how much of each gets
        /// through the kit of the man before him, as far as he reads it (sensedWorth against his drilled mix). Returns each move's worth.
        /// </summary>
        public static Func<string, double> SenseArmour(AiData d, Tables t, Fighter fighter, Fighter opponent, OrderedMap<string, double> choices)
        {
            double power = d.Ai.Ai.ArmourSense.Power * ArmourSense(d, fighter);
            if (power <= 0 || opponent?.Body?.Gear == null) return (name) => 1;
            Func<string, bool> strike = (name) => MoveNamed(t, name)?.Kind == "strike";
            Func<string, double> aimed = (name) =>
            {
                ZoneWeights zoned = ZoneWeightsOf(d, t, fighter, opponent, MoveNamed(t, name), power);
                double total = SumOf(zoned.Weights);
                double sum = 0;
                for (int index = 0; index < zoned.Weights.Length; index++) sum = sum + zoned.Weights[index] * zoned.Through[index];
                return sum / Js.Max(1e-6, total);
            };
            var strikes = new List<string>();
            foreach (KeyValuePair<string, double> entry in choices) if (strike(entry.Key)) strikes.Add(entry.Key); // js-for-of (Object.keys: a copy)
            var through = new OrderedMap<string, double>();
            for (int i = 0; i < strikes.Count; i++) through[strikes[i]] = aimed(strikes[i]);
            double chosen = 0;
            for (int i = 0; i < strikes.Count; i++) chosen = chosen + choices[strikes[i]];
            double mean = 1;
            if (chosen > 0)
            {
                double sum = 0;
                for (int i = 0; i < strikes.Count; i++) sum = sum + choices[strikes[i]] * through[strikes[i]];
                mean = sum / chosen;
            }
            Func<string, double> worth = (name) => strike(name) ? SensedWorth(through.TryGetValue(name, out double known) ? known : aimed(name), mean, power) : 1;
            for (int i = 0; i < strikes.Count; i++) choices[strikes[i]] *= worth(strikes[i]);
            return worth;
        }

        /// <summary>
        /// ai.js:5540 aimZone: the zone a move is aimed at, drawn by zoneWeights (its drilled shares, his reading of the kit); a half-sword
        /// point laid by the hand (`placed`) on the mark open from where it is (halfMarkWorth).
        /// </summary>
        public static string AimZone(AiData d, World world, Fighter fighter, Fighter opponent, MoveSpec spec, Rng random)
        {
            string[] zones = spec.Zones;
            double power = d.Ai.Ai.ArmourSense.Power * ArmourSense(d, fighter);
            if (spec.Placed.HasValue && spec.Half == true && opponent != null && fighter.Weapon?.Spec.HalfSword != null)
            {
                var marks = new OrderedMap<string, double>(jsObjectKeys: true);
                for (int i = 0; i < zones.Length; i++) marks[zones[i]] = HalfMarkWorth(d, world, fighter, opponent, spec, zones[i], power);
                return PickWeighted(marks, random) ?? zones[0];
            }
            ZoneWeights zoned = ZoneWeightsOf(d, world.Tables, fighter, opponent, spec, power);
            OpenLine(world.Tables, fighter, opponent, zoned);
            double pick = random.Next() * SumOf(zoned.Weights);
            for (int index = 0; index < zoned.Weights.Length; index += 1)
            {
                pick -= zoned.Weights[index];
                if (pick < 0) return ZoneAt(zones, index);
            }
            return ZoneAt(zones, 0);
        }

        /// <summary>
        /// (The port's own, duel-guard.) The open line: against a blade held up as a guard, a place is worth aiming at as it lies far from
        /// that blade (the blade must travel there to stop the blow): each place's weight by its distance from the guarding blade over the
        /// mean of them, to the power of his own reading of blades (WORLD.guardRead: a man who reads nothing of a guard aims as he was
        /// drilled). So the legs under a guard held high, the head over one held low. Nothing against a shield, which is not a line.
        /// </summary>
        private static void OpenLine(Tables t, Fighter fighter, Fighter opponent, ZoneWeights zoned)
        {
            double[] weights = zoned.Weights;
            if (opponent == null || opponent.GuardUp != true || opponent.Shield != null || weights.Length < 2) return;
            Weapon blade = opponent.Weapon;
            if (blade == null || !blade.Held || blade.Tip == null) return;
            double read = WeaponIntentFns.GuardReading(t, fighter) ?? 0;
            if (!(read > 0)) return;
            double[] hand = PointNamed(t, opponent.X, blade.Main + "Hand");
            double[] tip = blade.Tip;
            double ax = tip[0] - hand[0], ay = tip[1] - hand[1], az = tip[2] - hand[2];
            double along = ax * ax + ay * ay + az * az;
            double[] x = opponent.X;
            var gaps = new double[weights.Length];
            double mean = 0;
            for (int i = 0; i < gaps.Length; i++)
            {
                string zone = zoned.Zones[i];
                int a = zone == "head" ? P.Head : zone == "legs" ? P.LKnee : P.Pelvis, b = zone == "head" ? P.Head : zone == "legs" ? P.RKnee : P.Neck;
                double px = (x[a * 3] + x[b * 3]) / 2, py = (x[a * 3 + 1] + x[b * 3 + 1]) / 2, pz = (x[a * 3 + 2] + x[b * 3 + 2]) / 2;
                double s = along > 1e-9 ? Js.Max(0, Js.Min(1, ((px - hand[0]) * ax + (py - hand[1]) * ay + (pz - hand[2]) * az) / along)) : 0;
                gaps[i] = JsMath.Hypot(px - hand[0] - ax * s, py - hand[1] - ay * s, pz - hand[2] - az * s);
                mean += gaps[i] / gaps.Length;
            }
            if (!(mean > 1e-6)) return;
            for (int i = 0; i < gaps.Length; i++) weights[i] *= JsMath.Pow(gaps[i] / mean, read);
        }

        /// <summary>`spec.zones[index]`: a TypeError of the source's where the move has none; undefined (null) past them.</summary>
        private static string ZoneAt(string[] zones, int index)
        {
            if (zones == null) throw new InvalidOperationException("TypeError: ai.js:5550 aimZone: spec.zones is undefined");
            return index < zones.Length ? zones[index] : null;
        }

        // ---- ai.js:5561 halfSwordPays, :5580 halfLineClear, :5596 halfMarkWorth, :5605 halfGuardFor ------------------------------------------

        /// <summary>
        /// ai.js:5561 halfSwordPays: whether the half-sword gets more of itself through his man's kit than his ordinary blows (AI.halfSword
        /// `gain`): the best of its thrusts and the murder-stroke at their marks against bestHarmThrough.
        /// </summary>
        public static bool HalfSwordPays(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            Tables t = world.Tables;
            WeaponHalfSword grip = Held(fighter) ? fighter.Weapon.Spec.HalfSword : null;
            if (grip == null || opponent?.Body?.Gear == null) return false;
            var moves = new List<MoveSpec>();
            List<HalfGuard> guards = HalfGuards(grip);
            for (int i = 0; i < guards.Count; i++) moves.Add(MoveNamed(t, guards[i].Move));
            // (MOVES.mordschlag: the murder-stroke from the same bind, weapons.js's half-sword art.)
            moves.Add(MoveNamed(t, "mordschlag"));
            moves.RemoveAll((move) => move == null);   // (`.filter(Boolean)`)
            var best = new List<double>();
            for (int m = 0; m < moves.Count; m++)
            {
                var each = new List<double>();
                for (int z = 0; z < moves[m].Zones.Length; z++) each.Add(HarmThrough(d, world.Tables, fighter, opponent, moves[m], moves[m].Zones[z]));
                best.Add(MaxOf(each));
            }
            double half = MaxOf(best);
            return half >= BestHarmThrough(d, world.Tables, fighter, opponent) * d.Ai.Ai.HalfSword.Gain;
        }

        /// <summary>
        /// ai.js:5580 halfLineClear: whether the line from his point (as `guard` holds it) to his man's mark `zone` is clear of the man's blade
        /// and hands (within AI.halfSword.guard `clear` of them it is covered): 1 clear, `covered` across it.
        /// </summary>
        public static double HalfLineClear(AiData d, World world, Fighter fighter, Fighter opponent, MovePlace guard, string zone)
        {
            Tables t = world.Tables;
            var spec = d.Ai.Ai.HalfSword.Guard;
            double clear = spec.Clear;
            double covered = spec.Covered;
            double[] hand = Fighters.ToWorld(fighter, V3.Scale(guard.Hand, N(fighter.Body.HeightM)));
            double[] tip = V3.Add(hand, V3.Scale(Yaw.Rotate(V3.Normalize(guard.Dir), fighter.Yaw), N(fighter.Weapon.Spec.Length)));
            double[] mark = Arms.AimPoint(t, world.Memo, opponent, zone);
            Func<double[], double[], double, bool> near = (from, to, room) =>
            {
                Closest met = Contacts.ClosestBetween(tip, mark, from, to);
                return V3.Length(V3.Sub(met.OnFirst, met.OnSecond)) < room;
            };
            Weapon his = opponent.Weapon != null && opponent.Weapon.Held ? opponent.Weapon : null;
            bool blade = his != null && near(PointNamed(t, opponent.X, his.Main + "Hand"), his.Tip, clear + N(his.Spec.Radius));
            bool hands = near(Fighters.Point(opponent.X, P.LHand), Fighters.Point(opponent.X, P.LHand), clear) || near(Fighters.Point(opponent.X, P.RHand), Fighters.Point(opponent.X, P.RHand), clear);
            return blade || hands ? covered : 1;
        }

        /// <summary>ai.js:5596 halfMarkWorth: a half-sword thrust (`spec`) at mark `zone` from its own guard: harmThrough^power × the line's clearness.</summary>
        public static double HalfMarkWorth(AiData d, World world, Fighter fighter, Fighter opponent, MoveSpec spec, string zone, double? power = null)
        {
            double sense = power ?? d.Ai.Ai.ArmourSense.Power * ArmourSense(d, fighter);
            double through = sense > 0 ? JsMath.Pow(HarmThrough(d, world.Tables, fighter, opponent, spec, zone), sense) : 1;
            return through * HalfLineClear(d, world, fighter, opponent, spec.From, zone);
        }

        /// <summary>
        /// ai.js:5605 halfGuardFor(fighter, opponent, grip, current = 'high'): the half-sword's guard he takes against this man: the one whose
        /// thrust has the best open mark; the guard he is in kept unless another is `keep` × better.
        /// </summary>
        public static string HalfGuardFor(AiData d, World world, Fighter fighter, Fighter opponent, WeaponHalfSword grip, string current = "high")
        {
            Tables t = world.Tables;
            string bestName = null;
            double bestWorth = 0;
            double mine = 0;
            List<HalfGuard> guards = HalfGuards(grip);
            for (int g = 0; g < guards.Count; g++) // js-for-of
            {
                MoveSpec spec = MoveNamed(t, guards[g].Move);
                var each = new List<double>();
                for (int z = 0; z < spec.Zones.Length; z++) each.Add(HalfMarkWorth(d, world, fighter, opponent, spec, spec.Zones[z]));
                double worth = MaxOf(each);
                if (guards[g].Name == current) mine = worth;
                if (bestName == null || worth > bestWorth)
                {
                    bestName = guards[g].Name;
                    bestWorth = worth;
                }
            }
            return bestName != null && bestName != current && bestWorth > mine * d.Ai.Ai.HalfSword.Guard.Keep ? bestName : current;
        }

        // ---- ai.js:5647 keepHalfSword, :5683 aimsForGap -----------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:5647 keepHalfSword: whether he goes to (or stays at) the half-sword against this man: a bind of his just won weighed once (his
        /// man out of line long enough, near, his kit glancing ordinary blows), kept while his man stays near. Sets fighter.halfSword; returns
        /// the half-sword thrust's name, or null.
        /// </summary>
        public static string KeepHalfSword(AiData d, World world, Fighter fighter, Fighter opponent, double distance)
        {
            var spec = d.Ai.Ai.HalfSword;
            WeaponHalfSword grip = Held(fighter) ? fighter.Weapon.Spec.HalfSword : null;
            if (grip == null || fighter.Mount != null || fighter.Clinch != null || opponent.State != "up")
            {
                fighter.HalfSword = null;
                fighter.JsSet("halfSword");
                return null;
            }
            AiBind bind = fighter.AiBind;
            if (bind != null && !bind.Weighed && bind.Man == opponent.Id)
            {
                bind.Weighed = true;
                double time = bind.Clash == true ? (OutOfLine(opponent) >= OutOfLine(fighter) ? OutOfLine(opponent) : 0) : OutOfLine(opponent);
                bool open = world.Time - bind.Time <= spec.Fresh && time >= spec.Change && distance <= Wounding.ReachOf(fighter) + spec.Within;
                if (open && HalfSwordPays(d, world, fighter, opponent))
                {
                    if (fighter.HalfSword?.Man == opponent.Id) fighter.HalfSword.Until = world.Time + spec.Hold;
                    else if (world.Rng.Next() < spec.Take * ArmourSense(d, fighter))
                    {
                        fighter.HalfSword = new HalfSword { Man = opponent.Id, Since = world.Time, Until = world.Time + spec.Hold, Guard = HalfGuardFor(d, world, fighter, opponent, grip), From = bind.Clash == true ? "clash" : "bind" };
                        fighter.AiCombo = null;
                        fighter.JsSet("aiCombo");
                        fighter.Cooldown = 0;
                        fighter.JsSet("cooldown");
                        world.Events.Add(new SimEvent { Time = world.Time, Kind = "halfSword", Fighter = fighter.Id, Defender = opponent.Id, Effects = new List<string> { "takes his blade by the middle" } });
                    }
                }
            }
            HalfSword half = fighter.HalfSword;
            if (half != null && (half.Man != opponent.Id || world.Time > half.Until || distance > Wounding.ReachOf(fighter) + spec.Leave))
            {
                fighter.HalfSword = null;
                fighter.JsSet("halfSword");
            }
            if (fighter.HalfSword == null) return null;
            if (fighter.Punch == null) fighter.HalfSword.Guard = HalfGuardFor(d, world, fighter, opponent, grip, fighter.HalfSword.Guard ?? "high");
            return fighter.HalfSword.Guard == "low" && grip.Low != null ? grip.Low.Move : grip.Move;
        }

        /// <summary>
        /// ai.js:5683 aimsForGap: whether a thrust at `zone` is laid for where his armour parts there (AI.gapAim): only at rigid armour, as he
        /// reads it, and only where a point laid there gets more through (harmThrough `laid`) than one driven at the man.
        /// </summary>
        public static bool AimsForGap(AiData d, Tables t, Fighter fighter, Fighter opponent, MoveSpec spec, string zone, Rng random)
        {
            if (spec?.Mode != "thrust" || opponent == null || string.IsNullOrEmpty(AimForOf(t, zone))) return false;
            GearTraits gear = opponent.Body.Gear;
            bool rigid = Gaps.RigidAt(t, GuardRead(Arms.ProtectionAt(t, gear, zone == "head" ? "head" : "trunk")), gear);
            if (!rigid || !(random.Next() < d.Ai.Ai.GapAim * ArmourSense(d, fighter))) return false;
            return HarmThrough(d, t, fighter, opponent, spec, zone, laid: true) > HarmThrough(d, t, fighter, opponent, spec, zone);
        }
    }
}
