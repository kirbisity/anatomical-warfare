// C8e (the blade, A10): src/ai.js's choice of whom to fight and the looks round it (ai.js:1882 foeOf, :1891 chooseFocus, :2066 holdWithBrush,
// :2084 closerAtHand, :2143 strikeFouled), and the reading of blows (:5429 guardWill, :5435 byReading, :5622 clashStrength), line for line, in
// the source's order. The draws are the world's generator (world.Rng).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:1882 foeOf ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1882 foeOf: whether `other` is a man `fighter` may fight: of the other side (hostile), awake, not hidden, and one his awareness
        /// allows (fighter.mayTarget: only a stage has one, StageHooks.AskMayTarget).
        /// </summary>
        public static bool FoeOf(AiData d, World world, Fighter fighter, Fighter other) =>
            IntentFns.Hostile(other, fighter) && other.Dormant != true && other.Hidden != true && (world.Stage == null || StageHooks.AskMayTarget(world, fighter, other));

        // ---- ai.js:1891 chooseFocus ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1891 chooseFocus: who to fight. Whoever just hit him, if not the man he is on; the man held in his side's wolf-brush; the enemy
        /// on his general; else the man he is on, or the nearest standing, least crowded, nearer his leader. Reads the events since his cursor
        /// (surge, the binds he won, the blows felt) and sets fighter.focus. Null when he lets them go.
        /// </summary>
        public static Fighter ChooseFocus(AiData d, World world, Fighter fighter)
        {
            Tables t = world.Tables;
            var ai = d.Ai.Ai;
            List<SimEvent> events = world.Events;
            if ((fighter.AiEventCursor ?? 0) > events.Count)
            {
                fighter.AiEventCursor = events.Count;
                fighter.JsSet("aiEventCursor");
            }
            bool hit = false;           // (`hitBy !== null`)
            double? hitBy = null;       // (its value: null is a JS undefined attacker)
            for (double index = fighter.AiEventCursor ?? 0; index < events.Count; index += 1)
            {
                SimEvent e = events[(int)index];
                Surge(d, t, fighter, e);
                string kind = e.Kind; // (read once; Js.SameText for the string.Equals Mono does not make cheap: this loop is every new event for every man)
                bool guarded = Js.SameText(kind, "parry") || Js.SameText(kind, "deflect");
                if (guarded && e.Fighter == fighter.Id && e.Off != true)
                {
                    fighter.AiBind = new AiBind { Time = e.Time, Man = Defined(e.Attacker, "ai.js:1899 aiBind.man (event.attacker undefined)"), Weighed = false };
                }
                // (The port's own, duel-feel: a blow stopped on his shield opens his answer as one met with his blade does. The web gave the
                // answer to the blade alone, so a shield man who had stopped a blow stood behind it.)
                bool onShield = Js.SameText(kind, "blocked") && e.Target.Kind == JsKind.String && e.Target.Text == "shield";
                if (((guarded && e.Fighter == fighter.Id) || (onShield && e.Defender == fighter.Id)) && fighter.Player != true)
                {
                    fighter.Cooldown = Js.Min(fighter.Cooldown, ByReading(d, world.Tables, fighter, ai.GuardIntent.Counter));
                    fighter.JsSet("cooldown");
                }
                // (The port's own, duel-feel.) His own blow stopped on his man's blade or shield: the attack is over. What he had drilled to
                // follow it (the rest of a combination, a burst's next blow, both thrown "as soon as the hand is back" whatever became of the
                // first) is not thrown blind into a guard that has just stopped him; his next attack comes after the rest that follows any
                // attack, and till then the time is his man's to answer in. (The web threw the rest of the combination: after a blow stopped
                // the striker struck again in 52 of 100, the man who stopped it answered in 39.)
                if ((guarded || onShield) && e.Attacker == fighter.Id && fighter.Player != true)
                {
                    // (duel-feint: turned aside by a guard timed to his blow, AiFns.Decide.)
                    if (Js.SameText(kind, "deflect")) fighter.AiTurned = e.Time;
                    AttackStopped(d, world, fighter);
                    // (duel-guard: stopped on a guard that is held up against him, AiFns.Decide: the wall he has struck.)
                    Fighter stopper = JsObj.At(world.Fighters, (onShield ? e.Defender : e.Fighter) ?? -1);
                    if (stopper != null && stopper.GuardHeld == true) fighter.AiWalled = e.Time;
                }
                if (Js.SameText(kind, "clash") && e.Struck == true)
                {
                    double? strong = ClashStrength(e, fighter.Id);
                    if (strong != null && strong.Value >= ai.HalfSword.Clash.Strong)
                    {
                        fighter.AiBind = new AiBind { Time = e.Time, Man = Defined(e.Fighter == fighter.Id ? e.Other : e.Fighter, "ai.js:1905 aiBind.man (undefined)"), Weighed = false, Clash = true };
                    }
                }
                bool shooting = Js.SameText(kind, "shot") || Js.SameText(kind, "arrow");
                if (!Js.SameText(kind, "landed") && !Js.SameText(kind, "blocked") && !shooting) continue;
                Feel(world, fighter, e);
                Fighter shooter = e.Attacker.HasValue ? JsObj.At(world.Fighters, e.Attacker.Value) : null;
                bool far = (e.Kind == "shot" || e.Kind == "arrow") && shooter != null
                    && JsMath.Hypot(shooter.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], shooter.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) > ai.Retarget.ShooterWithin;
                if (e.Defender == fighter.Id && shooter?.Corner != fighter.Corner && !far)
                {
                    hit = true;
                    hitBy = e.Attacker;
                    if (e.Kind != "blocked")
                    {
                        fighter.AiLastHit = e.Time;
                        fighter.JsSet("aiLastHit");
                    }
                }
            }
            fighter.AiEventCursor = events.Count;
            fighter.JsSet("aiEventCursor");
            Fighter current = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
            if (hit && hitBy != fighter.Focus && Indexed(world, hitBy, "ai.js:1920 world.fighters[hitBy]").State == "up" && !PastFighting(Indexed(world, hitBy, "ai.js:1920")))
            {
                fighter.Focus = hitBy;
                fighter.JsSet("focus");
                return Indexed(world, hitBy, "ai.js:1922");
            }
            Fighter held = HeldByMyBrush(d, world, fighter);
            if (held != null)
            {
                if (held.Id != fighter.Focus) FocusEvent(world, fighter, held);
                fighter.Focus = held.Id;
                fighter.JsSet("focus");
                return held;
            }
            Fighter threat = GuardingAgainst(world, fighter);
            if (threat != null)
            {
                if (threat.Id != fighter.Focus) FocusEvent(world, fighter, threat);
                fighter.Focus = threat.Id;
                fighter.JsSet("focus");
                return threat;
            }
            if (FarFromFoes(world, fighter))
            {
                if (current != null && current.State == "up" && !PastFighting(current) && world.Time < (fighter.FocusKeptUntil ?? double.NegativeInfinity)) return current;
                fighter.FocusKeptUntil = world.Time + t.Config.TableDuel.FocusEvery;
            }
            AiScratch scratch = world.Engine.Ai.Scratch;
            CrowdCounts crowds = scratch.Crowds;
            crowds.Clear();
            for (int i = 0; i < world.Fighters.Count; i++) // js-for-of
            {
                Fighter mate = world.Fighters[i];
                if (mate != fighter && Js.SameText(mate.Corner, fighter.Corner) && Js.SameText(mate.State, "up") && mate.Focus != null)
                    crowds.AddOne(mate.Focus.Value);
            }
            // (Functions of their own, not delegates: nothing made for them. The same below.)
            bool chased(Fighter other) => !PursuedByOthers(d, world, fighter, other, crowds);
            if (current != null && current.State == "up" && !PastFighting(current) && chased(current) && !CloserAtHand(d, world, fighter, current) && !LeavesHeld(d, world, fighter, current)) return current;
            List<Fighter> standing = scratch.Standing;
            standing.Clear();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (FoeOf(d, world, fighter, other) && Js.SameText(other.State, "up") && !PastFighting(other)) standing.Add(other);
            }
            List<Fighter> worth = scratch.Worth;
            worth.Clear();
            for (int i = 0; i < standing.Count; i++) if (chased(standing[i])) worth.Add(standing[i]);
            bool leftToOthers = worth.Count < standing.Count;
            if (standing.Count > 0 && worth.Count == 0)
            {
                fighter.Focus = null;
                fighter.JsSetUndefined("focus"); // ai.js:1956, :1961, :1982 `fighter.focus = undefined`
                return null;
            }
            standing = worth;   // (`standing.splice(0, standing.length, ...worth)`)
            if (standing.Count == 0)
            {
                fighter.Focus = null;
                fighter.JsSetUndefined("focus"); // ai.js:1956, :1961, :1982 `fighter.focus = undefined`
                Fighter nearest = StageHooks.AskHasMayTarget(world, fighter) ? null : RiderReach.NearestOpponent(world, fighter);
                return nearest?.Hidden == true || (nearest != null && PastFighting(nearest)) ? null : nearest;
            }
            // (his pelvis as three numbers, the arrays' Sub and Length expression for expression; his formation, the same for every man scored)
            double atX = fighter.X[P.Pelvis * 3], atY = fighter.X[P.Pelvis * 3 + 1], atZ = fighter.X[P.Pelvis * 3 + 2];
            double shooters = fighter.Wing != null && !fighter.Wing.Held ? d.Formation.Wings.Shooters : 0;
            Formation formation = null;
            if (world.Formations != null) world.Formations.TryGetValue(fighter.Formation ?? "undefined", out formation);
            double crowding(Fighter other)
            {
                double crowd = crowds.Get(other.Id);
                return fighter.Slot != null && formation != null && formation.Drill.Squad == true && crowd < ai.EngageSlots ? -ai.Squad.Together * crowd : ai.CrowdPenalty * crowd;
            }
            double score(Fighter other)
            {
                double dx = other.X[P.Pelvis * 3] - atX, dy = other.X[P.Pelvis * 3 + 1] - atY, dz = other.X[P.Pelvis * 3 + 2] - atZ;
                // (Unity's own: a man he can strike from where he stands crowds nobody and takes him nowhere.)
                if (InHisReach(d, world, fighter, other, JsMath.Hypot(dx, dz))) return JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
                return JsMath.Sqrt(dx * dx + dy * dy + dz * dz) + crowding(other) + ai.Cohesion.Focus * FromMyLeader(world, fighter, other)
                    - (Truthy(shooters) && other.Mount == null && StyleRanged(t, other.Style) ? shooters : 0);
            }
            List<Fighter> facing = scratch.Facing;
            facing.Clear();
            for (int i = 0; i < standing.Count; i++) if (!LeavesHeld(d, world, fighter, standing[i])) facing.Add(standing[i]);
            if (facing.Count == 0 && leftToOthers)
            {
                fighter.Focus = null;
                fighter.JsSetUndefined("focus"); // ai.js:1956, :1961, :1982 `fighter.focus = undefined`
                return null;
            }
            List<Fighter> pool = facing.Count > 0 ? facing : standing;
            Fighter next = pool[0];
            double best = score(next);
            for (int index = 1; index < pool.Count; index += 1)
            {
                double value = score(pool[index]);
                if (value < best)
                {
                    next = pool[index];
                    best = value;
                }
            }
            if (next.Id != fighter.Focus) FocusEvent(world, fighter, next);
            fighter.Focus = next.Id;
            fighter.JsSet("focus");
            return next;
        }

        /// <summary>`{ time, kind: 'focus', fighter, target, effects: [] }`.</summary>
        private static void FocusEvent(World world, Fighter fighter, Fighter target) =>
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "focus", Fighter = fighter.Id, Target = JsValue.Of(target.Id), Effects = new List<string>() });

        /// <summary>`STYLES[key]?.ranged` read for truth.</summary>
        private static bool StyleRanged(Tables t, string key) => key != null && t.Moves.Styles.TryGetValue(key, out StyleSpec style) && style.Ranged != null;

        /// <summary>A JS number the C# field holds as a double, where the source might hold undefined: thrown there (no field can say it).</summary>
        private static double Defined(double? value, string site) => value ?? throw new NotPortedException(site + ": a JS undefined the census' double cannot hold");

        /// <summary>`world.fighters[id]` where the next read is a property of it: a TypeError of the source's past the list or on undefined.</summary>
        private static Fighter Indexed(World world, double? id, string site)
        {
            Fighter man = id.HasValue ? JsObj.At(world.Fighters, id.Value) : null;
            return man ?? throw new InvalidOperationException("TypeError: " + site + " is undefined (the source throws here)");
        }

        /// <summary>(duel-feel) His blow stopped on a guard: his combination and his burst are over, and he rests as after any attack (nextGap's rest, without a burst).</summary>
        private static void AttackStopped(AiData d, World world, Fighter fighter)
        {
            StyleSpec style = StyleAt(world.Tables, fighter.Style);
            if (style == null) return;
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            // (His spell of work is over with it, AI.cadence: the next begins as any does. A man who never rests, a machine or a relentless one, has no such spell.)
            AiCadence phase = fighter.AiCadence;
            if (phase != null)
            {
                phase.BurstLeft = 0;
                if (phase.Name == "work" && !double.IsInfinity(phase.Length)) phase.T = Js.Max(phase.T, phase.Length + 1e-6);
            }
            if (fighter.AiBurst != null) { fighter.AiBurst = null; fighter.JsSet("aiBurst"); }
            double rest = RestAfterAttack(d, fighter, style, world.Rng)
                * (fighter.Body.Gear.Machine ? d.Ai.Ai.Machine.Rest : Relentless(d, world.Tables, fighter) ? d.Ai.Ai.Relentless.Rest : 1);
            fighter.Cooldown = Js.Max(fighter.Cooldown, rest);
            fighter.JsSet("cooldown");
        }

        // ---- ai.js:2066 holdWithBrush, :2084 closerAtHand -----------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2066 holdWithBrush: a wolf-brush holding his man: he does not strike but keeps it in his face at the distance it holds him at
        /// (brush.js heldOffAt), thrusting it once it has held him AI.brush.thrustAfter s. True if that is what he does.
        /// </summary>
        public static bool HoldWithBrush(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Brush;
            if (fighter.Holding.Kind == JsKind.Undefined || !(fighter.Holding.Kind == JsKind.Number && opponent.Id == fighter.Holding.Number) || opponent.Caught?.By != fighter.Id) return false;
            double distance = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            double want = Brush.HeldOffAt(opponent);
            fighter.Move = distance < want - spec.Band ? -spec.Give : distance > want + spec.Band ? spec.Give : 0;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            if (opponent.Caught.T >= spec.ThrustAfter && fighter.Punch == null) IntentFns.ThrowPunch(world, fighter, spec.Thrust, "head");
            return true;
        }

        /// <summary>
        /// ai.js:2084 closerAtHand: whether a man of the other side stands clearly nearer than the one he is on (AI.retarget), looked at every
        /// `every` s (the look's time is written: fighter.aiRetargetAt).
        /// </summary>
        public static bool CloserAtHand(AiData d, World world, Fighter fighter, Fighter current)
        {
            var spec = d.Ai.Ai.Retarget;
            if (world.Time < (fighter.AiRetargetAt ?? 0)) return false;
            fighter.AiRetargetAt = world.Time + spec.Every;
            fighter.JsSet("aiRetargetAt");
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            double away(Fighter other) => JsMath.Hypot(other.X[P.Pelvis * 3] - atX, other.X[P.Pelvis * 3 + 2] - atZ);
            double mine = away(current);
            for (int i = 0; i < world.Fighters.Count; i++) // js-for-of
            {
                Fighter other = world.Fighters[i];
                if (other == current || !FoeOf(d, world, fighter, other) || other.State != "up" || PastFighting(other)) continue;
                double distance = away(other);
                if (distance < mine - spec.Margin && distance < mine * spec.Ratio) return true;
                // (Unity's own: or one he can strike from where he stands, while the one he is on is out of his reach by a hand and more.)
                if (distance < mine - 0.2 && InHisReach(d, world, fighter, other, distance) && !InHisReach(d, world, fighter, current, mine - 0.2)) return true;
            }
            return false;
        }

        /// <summary>
        /// (Unity's own.) Whether a man who fights hand to hand on foot can strike `other`, `distance` m off, from where he stands: within his weapon's reach and no comrade in the line. (In a press
        /// men stood with an enemy at arm's length and their eyes on one further off, whom fewer of their comrades were at.)
        /// </summary>
        private static bool InHisReach(AiData d, World world, Fighter fighter, Fighter other, double distance) =>
            fighter.Mount == null && other.Mount == null && distance < Wounding.ReachOf(fighter) + other.Body.Lengths.HeadRadius && !ShootsAt(world.Tables, fighter)
            && !LineBlocked(d, world, fighter, other, d.Ai.Ai.LineOfFire);

        // ---- ai.js:2143 strikeFouled --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2143 strikeFouled: whether a comrade on his feet stands in the way of a blow at his man: within WORLD.press `body` of the line
        /// from the striking limb's root (shoulder, or hip for a kick or a knee) to his man's middle (aimPoint 'body').
        /// </summary>
        public static bool StrikeFouled(AiData d, World world, Fighter fighter, MoveSpec spec, Fighter opponent)
        {
            if (spec == null || spec.Kind != "strike" || spec.Reach == "gun" || string.IsNullOrEmpty(spec.Limb)) return false;
            Tables t = world.Tables;
            string side = spec.Limb[0] == 'l' ? "l" : "r";
            bool leg = spec.Limb.Contains("Foot") || spec.Limb.Contains("Knee");
            double[] root = Fighters.Point(fighter.X, leg ? (side == "l" ? P.LHip : P.RHip) : (side == "l" ? P.LShoulder : P.RShoulder));
            double[] aim = Arms.AimPoint(t, world.Memo, opponent, "body");
            double clear = t.Config.World.Press.Body;
            double span = JsMath.Hypot(aim[0] - root[0], aim[2] - root[2]) + clear;
            for (int i = 0; i < world.Fighters.Count; i++) // js-for-of
            {
                Fighter other = world.Fighters[i];
                if (other == fighter || other == opponent || other.Corner != fighter.Corner || other.State != "up" || other.Mount != null || other.Dormant == true) continue;
                double ox = other.X[P.Pelvis * 3];
                double oz = other.X[P.Pelvis * 3 + 2];
                if (Math.Abs(ox - root[0]) > span || Math.Abs(oz - root[2]) > span) continue;
                if (LevelGap(ox, oz, root[0], root[2], aim[0], aim[2]) < clear) return true;
            }
            return false;
        }

        // ---- ai.js:5429 guardWill, :5435 byReading ------------------------------------------------------------------------------------------

        /// <summary>ai.js:5429 guardWill: his will to meet a blow with his guard, before his kit (AI.guardIntent): `untrained` of it to all of it.</summary>
        public static double GuardWill(AiData d, Tables t, Fighter fighter)
        {
            double read = JsMath.Pow(WeaponIntentFns.GuardReading(t, fighter) ?? 0, t.Config.World.GuardRead.Chance.Power);
            return d.Ai.Ai.GuardIntent.Untrained + (1 - d.Ai.Ai.GuardIntent.Untrained) * read;
        }

        /// <summary>ai.js:5435 byReading: a [novice, master] pair at his reading of blows (guardReading; an untrained man the novice's).</summary>
        public static double ByReading(AiData d, Tables t, Fighter fighter, double[] span)
        {
            double novice = span.Length > 0 ? span[0] : double.NaN;
            double master = span.Length > 1 ? span[1] : double.NaN;
            return novice + (master - novice) * (WeaponIntentFns.GuardReading(t, fighter) ?? 0);
        }

        // ---- ai.js:5622 clashStrength -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:5622 clashStrength: who had the stronger of a clash of two strokes (event.along: where each blade was met, m out from its hands):
        /// the other man's lever over this man's. Null when he was not in it. (SimEvent.Along is a JsValue in the census: read as the array it is.)
        /// </summary>
        public static double? ClashStrength(SimEvent e, double id)
        {
            if (!JsValueRead.Truthy(e.Along) || (e.Fighter != id && e.Other != id)) return null;
            if (!(e.Along.Object is List<JsValue> along)) throw new NotPortedException("ai.js:5624 clashStrength: event.along of kind " + e.Along.Kind + " that is no array");
            JsValue first = along.Count > 0 ? along[0] : JsValue.Undefined;
            JsValue second = along.Count > 1 ? along[1] : JsValue.Undefined;
            JsValue mine = e.Fighter == id ? first : second;
            JsValue his = e.Fighter == id ? second : first;
            return NumberOf(his) / Js.Max(1e-3, NumberOf(mine));
        }

        /// <summary>A JS value read as a number in arithmetic (a number itself; undefined NaN; null 0).</summary>
        private static double NumberOf(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Number: return value.Number;
                case JsKind.Undefined: return double.NaN;
                case JsKind.Null: return 0;
                default: throw new NotPortedException("ai.js:5626 clashStrength: event.along holding a " + value.Kind);
            }
        }
    }
}
