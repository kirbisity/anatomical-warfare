// src/physics/stepover.js (slice C7.5d): stepping and leaping over a man on the floor (STEPOVER). What lies in his way
// (crossingsAhead), whether he knows it is there (groundAttention), what he does about it (planCrossing: a raised step, a picked
// way, a leap, or onto it), the step moved off the body and lifted over it (clearStep, clearHeight). Kept on the fighter as
// `crossing` (the run ahead, the engine's Crossing), `crossed` (the run his hips have passed, the engine's Crossed) and
// `crossingOwed` (his beat). No module state in the source. Called from physics.js updateFeet (C7.3a's): the tools are its.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>stepover.js:27 STEPOVER (every figure as the source has it; see the source for its grounds).</summary>
    public static class StepOverSpec
    {
        public const double Look = 1, LookLeast = 1.4;
        public const double Behind = 0.9;
        public const double Track = 0.15;
        public const double Toe = 0.08;
        public const double Heap = 0.25;
        public const double Clear = 0.1;
        public const double Rise = 0.45, Span = 1.0, Stretch = 1.25;
        public const double Swing = 0.4, SwingStep = 0.7;
        public const double LeapFrom = 1.8;

        public static class Leap
        {
            public const double Tuck = 0.3, Crouch = 0.08, Least = 0.05, Most = 0.95, Split = 0.28;
        }

        public const double Threat = 3;
        public const double Glance = 0.4, React = 0.3;

        public static class Attention
        {
            public const double Engaged = 0.45, EngagedWithin = 2.5, Striking = 0.25, Fleeing = 0.6;
        }

        public const double Hides = 0.35;
        public const double Every = 0.1, Still = 0.25;

        /// <summary>STEPOVER.horse: read by physics/mounted.js hoofClear (C7.5b).</summary>
        public static class Horses
        {
            public const double Shift = 0.28, Shock = 0.25, Shove = 0.6;
        }

        public const double Round = 0.6, RoundInRank = 0.5;
    }

    /// <summary>
    /// leapOver's result (stepover.js:229): `{ rise, up, flight, runUp, cost }`, a fresh object. physics.js's startLeap stores it as
    /// `fighter.jump.leap` with `over` added (physics.js:4228); fighter.jump is untyped in the census (E4).
    /// </summary>
    [JsKeys("rise,up,flight,runUp,cost")]
    public sealed class LeapPlan
    {
        public double Rise;
        public double Up;
        public double Flight;
        public double RunUp;
        public double Cost;
    }

    /// <summary>
    /// physics.js:4228 crossingTools, handed to planCrossing (this module decides; physics.js does the jumping). SEAM (C7.3a): updateFeet's
    /// tools implement this.
    /// </summary>
    public interface ICrossingTools
    {
        /// <summary>`tools.near`: the indices of the men to look at (null: all).</summary>
        IReadOnlyList<int> Near { get; }

        /// <summary>`tools.legsOf`: physics.js limbShares(fighter).leg.</summary>
        Sided<double> LegsOf(Fighter fighter);

        /// <summary>`tools.jumpNow` (physics.js:4655): the jump he has now, and why he cannot make it (null: he can).</summary>
        JumpModel JumpNow(World world, Fighter fighter, out string blocked);

        /// <summary>`tools.startLeap`: physics.js startJump with `{ leap: { ...leap, over: crossing.id } }`; false if he cannot jump now.</summary>
        bool StartLeap(World world, Fighter fighter, LeapPlan leap, Crossing crossing);
    }

    public static class StepOver
    {
        /// <summary>wayOf (:101): his way over the ground: where he is (hips' stance), the unit direction he moves in, and his pace.</summary>
        private readonly struct Way
        {
            public readonly double X, Z, Dx, Dz, Pace;

            public Way(double x, double z, double dx, double dz, double pace)
            {
                X = x;
                Z = z;
                Dx = dx;
                Dz = dz;
                Pace = pace;
            }
        }

        /// <summary>One lying man's part across his way (crossingsAhead's `spans`).</summary>
        private struct CrossingSpan
        {
            public double From, To, Top, Left, Right, Id;
            public bool Moving;
        }

        // ---- Placeholders: other slices' code ----

        private static List<CapsuleCacheList> Capsules(Fighter fighter) => throw new NotPortedException("physics.js:7897 capsules (C7.3a)");

        private static void CapsuleEnds(Fighter fighter, CapsuleCacheList capsule, out double[] a, out double[] b) => throw new NotPortedException("physics.js:7954 capsuleEnds (C7.3a)");

        private static double FloorUnder(Arena arena, double z, double x, double y) => throw new NotPortedException("physics.js:7608 floorUnder (C7.2)");

        private static Fighter OpponentFor(World world, Fighter fighter) => throw new NotPortedException("physics.js:2828 opponentFor (C7.1)");

        private static double SightAngle(Fighter fighter) => throw new NotPortedException("physics.js:7756 sightAngle (C7.2)");

        private static bool LyingLow(Fighter fighter) => throw new NotPortedException("footing.js:35 lyingLow (C7.3a)");

        private static bool Carried(Fighter fighter) => throw new NotPortedException("press.js:259 carried (C7.4a)");

        // ---- Census gaps: read as absent ----

        /// <summary>`fighter.brokenOpen` (physics.js throwDownOpen): no field on the census's Fighter; absent reads as undefined (`undefined &gt; 0` is false).</summary>
        private static double? BrokenOpenOf(Fighter fighter) => null;

        /// <summary>`fighter.jump.over` (physics.js:4228): the id of the man he leaps; Undefined where he is not in a jump or it has none.</summary>
        private static JsValue JumpOver(Fighter fighter)
        {
            if (!FieldJs.Truthy(fighter.Jump)) return JsValue.Undefined;
            if (fighter.Jump.Object is OrderedMap<string, JsValue> loaded) return loaded.TryGetValue("over", out JsValue over) ? over : JsValue.Undefined;
            throw FieldJs.Census("world.fighters[].jump");
        }

        /// <summary>wayOf (:101): false standing still.</summary>
        private static bool WayOf(Fighter fighter, out Way way)
        {
            double vx = fighter.RootVelocity[0];
            double vz = fighter.RootVelocity[1];
            double pace = JsMath.Hypot(vx, vz);
            if (pace < StepOverSpec.Still)
            {
                way = default;
                return false;
            }
            way = new Way(fighter.Root[0], fighter.Root[1], vx / pace, vz / pace, pace);
            return true;
        }

        /// <summary>
        /// crossingsAhead (:116): the runs of lying men's parts his track passes over, from STEPOVER.behind m behind him to `reach` m
        /// ahead, nearest first (Crossing objects with the run's keys only). `near`: the indices of the men to look at (null: all).
        /// Null standing still.
        /// </summary>
        public static List<Crossing> CrossingsAhead(World world, Fighter fighter, IReadOnlyList<int> near, double reach)
        {
            if (!WayOf(fighter, out Way way)) return null;
            CfgWorld w = world.Tables.Config.World;
            List<Fighter> fighters = world.Fighters;
            int count = near != null ? near.Count : fighters.Count;
            var spans = new List<CrossingSpan>();
            double within = reach + w.BodyReach;
            double back = StepOverSpec.Behind;
            for (int k = 0; k < count; k += 1)
            {
                int index = near != null ? near[k] : k;
                Fighter lying = index < fighters.Count ? fighters[index] : null;
                if (lying == null || lying == fighter || (lying.State == FighterStates.Up && lying.Crawling != true) || lying.Mount != null) continue;
                double hx = lying.X[P.Pelvis * 3] - way.X;
                double hz = lying.X[P.Pelvis * 3 + 2] - way.Z;
                double along = hx * way.Dx + hz * way.Dz;
                if (along < -w.BodyReach - back || along > within || System.Math.Abs(hz * way.Dx - hx * way.Dz) > w.BodyReach + StepOverSpec.Track) continue;
                if (!LyingLow(lying)) continue;
                List<CapsuleCacheList> parts = Capsules(lying);
                for (int c = 0; c < parts.Count; c++)
                {
                    CapsuleCacheList capsule = parts[c];
                    CapsuleEnds(lying, capsule, out double[] a, out double[] b);
                    double radius = capsule.Radius * (capsule.Key == "head" ? lying.Body.Gear.HeadBulk : 1);
                    // (Three places along the part: its ends and its middle. A trunk is ~0.5 m of a ~0.14 m radius, a shin ~0.4 m of 0.05.)
                    for (int n = 0; n < 3; n += 1)
                    {
                        double t = n / 2.0;
                        double px = a[0] + (b[0] - a[0]) * t - way.X;
                        double py = a[1] + (b[1] - a[1]) * t;
                        double pz = a[2] + (b[2] - a[2]) * t - way.Z;
                        double s = px * way.Dx + pz * way.Dz;
                        // (Across his way: + to his left, as the stance's strafe is.)
                        double off = pz * way.Dx - px * way.Dz;
                        double outside = Js.Max(0, System.Math.Abs(off) - StepOverSpec.Track);
                        if (outside >= radius) continue;
                        double top = py + radius - FloorUnder(lying.Arena, pz + way.Z, px + way.X, py);
                        if (top < w.BodyFooting.Least) continue;
                        double half = JsMath.Sqrt(radius * radius - outside * outside);
                        if (s + half < -back || s - half > reach) continue;
                        spans.Add(new CrossingSpan { From = s - half, To = s + half, Top = top, Left = off + radius, Right = radius - off, Id = lying.Id, Moving = lying.Crawling == true && lying.State == FighterStates.Up });
                    }
                }
            }
            var runs = new List<Crossing>();
            if (spans.Count == 0) return runs;
            Js.StableSort(spans, (one, two) => one.From - two.From);
            Crossing run = null;
            for (int i = 0; i < spans.Count; i++)
            {
                CrossingSpan span = spans[i];
                if (run == null || span.From > run.To + StepOverSpec.Heap)
                {
                    run = new Crossing { From = span.From, To = span.To, Height = span.Top, Left = span.Left, Right = span.Right, Id = span.Id, Moving = span.Moving, Ox = way.X, Oz = way.Z, Dx = way.Dx, Dz = way.Dz };
                    runs.Add(run);
                    continue;
                }
                run.To = Js.Max(run.To, span.To);
                run.Height = Js.Max(run.Height, span.Top);
                run.Left = Js.Max(run.Left, span.Left);
                run.Right = Js.Max(run.Right, span.Right);
                run.Moving = run.Moving || span.Moving;
            }
            return runs;
        }

        /// <summary>
        /// groundAttention (:177): the share of a glance at the ground that finds what lies `crossing` m ahead on his way (0: he cannot
        /// see it; 1: a man walking free who looks where he goes). `opponent` his man (or null), `near` the men about him (null: all).
        /// </summary>
        public static double GroundAttention(World world, Fighter fighter, Crossing crossing, Fighter opponent, IReadOnlyList<int> near)
        {
            if (fighter.State != FighterStates.Up || fighter.Stagger > 0 || fighter.Dazed > 0 || BrokenOpenOf(fighter) > 0 || Carried(fighter)) return 0;
            // In what he sees: off his facing by no more than his sight (his helmet's; backing, the ground he treads is behind him).
            double facing0 = JsMath.Cos(fighter.Yaw);
            double facing1 = -JsMath.Sin(fighter.Yaw);
            double sight = SightAngle(fighter);
            if (facing0 * crossing.Dx + facing1 * crossing.Dz < JsMath.Cos(sight)) return 0;
            // No man on his feet between him and it.
            List<Fighter> fighters = world.Fighters;
            int count = near != null ? near.Count : fighters.Count;
            for (int k = 0; k < count; k += 1)
            {
                int index = near != null ? near[k] : k;
                Fighter other = index < fighters.Count ? fighters[index] : null;
                if (other == null || other == fighter || other.State != FighterStates.Up || other.Crawling == true || other.Mount != null) continue;
                double hx = other.X[P.Pelvis * 3] - crossing.Ox;
                double hz = other.X[P.Pelvis * 3 + 2] - crossing.Oz;
                double along = hx * crossing.Dx + hz * crossing.Dz;
                if (along > 0.2 && along < crossing.From && System.Math.Abs(hx * crossing.Dz - hz * crossing.Dx) < StepOverSpec.Hides) return 0;
            }
            double share = Js.Min(1, sight / world.Tables.Config.World.BlindsideAngle);
            if (fighter.Punch != null) share *= StepOverSpec.Attention.Striking;
            if (fighter.Panicked == true) share *= StepOverSpec.Attention.Fleeing;
            if (opponent != null && opponent.State == FighterStates.Up && JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) < StepOverSpec.Attention.EngagedWithin) share *= StepOverSpec.Attention.Engaged;
            return share;
        }

        /// <summary>
        /// stepReach (:206): what one step takes him over now, { rise, span } (m), from his leg length, his worse leg's share (`legs`:
        /// physics.js limbShares().leg; null is the source's default { l: 1, r: 1 }), his armour's stiffness and the ground's hold on his feet.
        /// </summary>
        public static Reach StepReach(Fighter fighter, Sided<double> legs = null)
        {
            double legL = legs != null ? legs.L : 1;
            double legR = legs != null ? legs.R : 1;
            double legLength = fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;
            double share = Js.Max(0, Js.Min(legL, legR)) * Js.Min(1, fighter.Body.Gear.Foot) * (fighter.Mired != null ? fighter.Mired.Footing : 1);
            return new Reach { Rise = StepOverSpec.Rise * legLength * share, Span = StepOverSpec.Span * legLength * share };
        }

        /// <summary>
        /// leapOver (:219): the leap that takes his feet over `crossing` at `pace` m/s, from the jump he has now (`model`: physics.js
        /// jumpNow). Null if his jump cannot do it.
        /// </summary>
        public static LeapPlan LeapOver(Config config, Fighter fighter, JumpModel model, Crossing crossing, double pace)
        {
            if (!(model.Height > 0) || pace <= 0) return null;
            double legLength = fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;
            double g = config.World.Gravity;
            double over = (crossing.To - crossing.From + 2 * StepOverSpec.Toe) / pace;
            double rise = Js.Max(StepOverSpec.Leap.Least, crossing.Height + StepOverSpec.Clear - StepOverSpec.Leap.Tuck * legLength) + (g * over * over) / 8;
            double up = JsMath.Sqrt(rise / model.Height);
            if (up > StepOverSpec.Leap.Most) return null;
            double flight = (2 * up * model.V) / g;
            return new LeapPlan { Rise = rise, Up = up, Flight = flight, RunUp = pace * (flight / 2 + StepOverSpec.Leap.Crouch), Cost = model.Cost * up * up };
        }

        /// <summary>glanceFinds (:233): whether the glance that falls now finds it: a draw on the world's dice against the ground's share of his attention.</summary>
        private static bool GlanceFinds(World world, double share) => share >= 1 || (share > 0 && world.Rng.Next() < share);

        /// <summary>
        /// planCrossing (:245): kept each step for a man on his feet (physics.js updateFeet): what lies in his way and what he means to do
        /// about it (`fighter.crossing`), and what his hips have passed but a foot has yet to come over (`fighter.crossed`).
        /// </summary>
        public static void PlanCrossing(World world, Fighter fighter, double dt, ICrossingTools tools)
        {
            // (In a jump's flight and its landing he still looks where he is going: the next body is seen from the air.)
            if (fighter.State != FighterStates.Up || fighter.Crawling == true || FieldJs.Truthy(fighter.Climbing))
            {
                fighter.Crossing = null;
                fighter.Crossed = null;
                return;
            }
            // (Each on his own beat; the leap's take-off is watched every step once he means to make one.)
            fighter.CrossingOwed = (fighter.CrossingOwed ?? (fighter.Id % 6) * dt) + dt;
            if (fighter.CrossingOwed >= StepOverSpec.Every)
            {
                fighter.CrossingOwed = 0;
                bool moving = WayOf(fighter, out Way way);
                double reach = moving ? Js.Max(StepOverSpec.LookLeast, way.Pace * StepOverSpec.Look) : 0;
                IReadOnlyList<int> near = tools.Near;
                List<Crossing> runs = moving && (near == null || near.Count != 0) ? CrossingsAhead(world, fighter, near, reach) : null;
                Crossing held = fighter.Crossing;
                Crossed passed = fighter.Crossed;
                Crossing ahead = null;
                Crossing behind = null;
                if (runs != null)
                {
                    for (int i = 0; i < runs.Count && ahead == null; i++) if (runs[i].To >= 0) ahead = runs[i];
                    for (int i = runs.Count - 1; i >= 0 && behind == null; i--) if (runs[i].To < 0) behind = runs[i];
                }
                // The same thing as before (the same man first in it): what he knew of it he still knows.
                if (ahead != null) Recall(ahead, held, passed);
                if (behind != null) Recall(behind, held, passed);
                if (behind != null) behind.How = behind.Seen ? "pick" : null;
                fighter.Crossed = behind == null ? null : Passed(behind);
                fighter.Crossing = ahead;
                if (ahead == null) return;
                if (!ahead.Seen && world.Time - ahead.GlanceAt >= StepOverSpec.Glance)
                {
                    ahead.GlanceAt = world.Time;
                    if (GlanceFinds(world, GroundAttention(world, fighter, ahead, OpponentFor(world, fighter), near)))
                    {
                        ahead.Seen = true;
                        ahead.SeenAt = world.Time;
                    }
                }
                // Seen, it stays known only while it is still before him (turned from it, backing onto it, he has lost it).
                if (ahead.Seen && JsMath.Cos(fighter.Yaw) * ahead.Dx - JsMath.Sin(fighter.Yaw) * ahead.Dz < 0) ahead.Seen = false;
                ahead.How = null;
                if (ahead.Seen)
                {
                    Reach reachNow = StepReach(fighter, tools.LegsOf(fighter));
                    double width = ahead.To - ahead.From + 2 * StepOverSpec.Toe;
                    ahead.Round = new Round { Side = ahead.Left <= ahead.Right ? 1 : -1, Need = Js.Min(ahead.Left, ahead.Right) + StepOverSpec.Track };
                    ahead.Reach = reachNow;
                    if (ahead.Moving) ahead.How = "onto";
                    else if (way.Pace >= StepOverSpec.LeapFrom && ahead.From > 0 && string.IsNullOrEmpty(ahead.Failed)) ahead.How = "leap";
                    else if (ahead.Height > reachNow.Rise) ahead.How = "onto";
                    else ahead.How = width <= reachNow.Span ? "step" : "pick";
                    // (The man he is in the air over is being leapt.)
                    if (FieldJs.Truthy(fighter.Jump))
                    {
                        JsValue over = JumpOver(fighter);
                        if (over.Kind == JsKind.Number && over.Number == ahead.Id) ahead.How = "leap";
                    }
                }
            }
            Crossing crossing = fighter.Crossing;
            if (crossing != null && crossing.Seen && crossing.How == "leap" && !FieldJs.Truthy(fighter.Jump)) TryLeap(world, fighter, crossing, tools);
        }

        /// <summary>planCrossing's `for (const found of [ahead, behind])` (:265): what he knew of the same run (the same man first in it).</summary>
        private static void Recall(Crossing found, Crossing held, Crossed passed)
        {
            if (held != null && held.Id == found.Id)
            {
                found.Seen = held.Seen;
                found.SeenAt = held.SeenAt;
                found.GlanceAt = held.GlanceAt;
                found.Told = held.Told;
                found.Failed = held.Failed;
                found.Reach = held.Reach;
            }
            else if (passed != null && passed.Id == found.Id)
            {
                found.Seen = passed.Seen;
                found.SeenAt = passed.SeenAt;
                found.GlanceAt = passed.GlanceAt;
                found.Told = passed.Told;
                found.Failed = passed.Failed;
                found.Reach = passed.Reach;
            }
            else
            {
                found.Seen = false;
                found.SeenAt = null;
                found.GlanceAt = double.NegativeInfinity;
                found.Told = null;
                found.Failed = null;
                found.Reach = null;
            }
        }

        /// <summary>
        /// The run behind him as `fighter.crossed` (:276): the source keeps the same object; the engine types the two keys apart (Crossed
        /// has no `round`, which only the run ahead gets), so the run is moved into a Crossed with the same keys in the same order.
        /// </summary>
        private static Crossed Passed(Crossing run) => new Crossed
        {
            From = run.From, To = run.To, Height = run.Height, Left = run.Left, Right = run.Right, Id = run.Id, Moving = run.Moving,
            Ox = run.Ox, Oz = run.Oz, Dx = run.Dx, Dz = run.Dz,
            Seen = run.Seen, SeenAt = run.SeenAt, GlanceAt = run.GlanceAt, Told = run.Told, Failed = run.Failed, Reach = run.Reach, How = run.How,
        };

        /// <summary>alongCrossing (:307): how far along the line his crossing was measured on he has come since (m); x, z default to his root.</summary>
        public static double AlongCrossing(Fighter fighter, Crossing crossing, double? x = null, double? z = null) =>
            ((x ?? fighter.Root[0]) - crossing.Ox) * crossing.Dx + ((z ?? fighter.Root[1]) - crossing.Oz) * crossing.Dz;

        /// <summary>tryLeap's `fail` (:316): not leapt; he takes it in his stride as he can, its lifted steps or his shins.</summary>
        private static void Fail(Crossing crossing, string why)
        {
            crossing.How = crossing.Height > crossing.Reach.Rise ? "onto" : "pick";
            crossing.Failed = why;
        }

        /// <summary>tryLeap (:312): a leap meant, begun when he is its run-up short of the body's middle, if his jump, his breath and the men about him allow.</summary>
        private static void TryLeap(World world, Fighter fighter, Crossing crossing, ICrossingTools tools)
        {
            double pace = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            JumpModel model = tools.JumpNow(world, fighter, out string blocked);
            if (pace < StepOverSpec.Still) return;
            // (Blocked for a moment, as just down from the last leap, he may yet be ready in time.)
            if (!string.IsNullOrEmpty(blocked) && blocked != "recovering" && blocked != "spent" && blocked != "air")
            {
                Fail(crossing, blocked);
                return;
            }
            LeapPlan leap = LeapOver(world.Tables.Config, fighter, model, crossing, pace);
            double gone = AlongCrossing(fighter, crossing);
            // (Not at the pace he has now: still gathering speed, he may yet have it; a stride short of it he takes it as he can.)
            if (leap == null)
            {
                if (crossing.From - gone < pace * StepOverSpec.React) Fail(crossing, "too high or too wide for his jump");
                return;
            }
            double middle = (crossing.From + crossing.To) / 2 - gone;
            if (middle > leap.RunUp) return;
            // Too near when he saw it, or not ready when he came to it: past where the flight would be centred by more than half the room it has to spare.
            double spare = (leap.Flight * pace - (crossing.To - crossing.From)) / 2;
            if (leap.RunUp - middle > Js.Max(0.1, spare * 0.5))
            {
                Fail(crossing, "too near to gather");
                return;
            }
            // (`world.time - undefined` is NaN, and NaN < react is false.)
            if (world.Time - FieldJs.Num(crossing.SeenAt) < StepOverSpec.React)
            {
                Fail(crossing, "seen too late");
                return;
            }
            if (!string.IsNullOrEmpty(blocked))
            {
                Fail(crossing, blocked);
                return;
            }
            if (!FieldJs.Truthy(fighter.Player) && fighter.Stamina < leap.Cost)
            {
                Fail(crossing, "spent");
                return;
            }
            // An enemy on his feet within reach: he keeps his feet on the ground and his guard.
            Fighter opponent = OpponentFor(world, fighter);
            if (opponent != null && opponent.State == FighterStates.Up && JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) < StepOverSpec.Threat)
            {
                Fail(crossing, "an enemy in reach");
                return;
            }
            if (tools.StartLeap(world, fighter, leap, crossing)) fighter.Crossing = null;
            else Fail(crossing, "could not jump");
        }

        /// <summary>
        /// clearStep (:350): a step about to be taken (physics.js updateFeet), from `from` to `to` ([x, y, z], world), by a man who knows what
        /// lies in his way (or what a foot of his has yet to come over): the landing moved off the body and the foot lifted over what the
        /// swing passes. Null if nothing changes.
        /// </summary>
        public static Clear ClearStep(Fighter fighter, double[] from, double[] to, double stride = 0)
        {
            Crossing ahead = fighter.Crossing;
            Crossed behind = fighter.Crossed;
            return (ahead == null ? null : ClearOne(ahead.Seen, ahead.How, ahead.Ox, ahead.Oz, ahead.Dx, ahead.Dz, ahead.From, ahead.To, ahead.Height, ahead.Reach, from, to, stride))
                ?? (behind == null ? null : ClearOne(behind.Seen, behind.How, behind.Ox, behind.Oz, behind.Dx, behind.Dz, behind.From, behind.To, behind.Height, behind.Reach, from, to, stride));
        }

        /// <summary>clearOne (:354), on the run's keys (the run ahead or the run behind).</summary>
        private static Clear ClearOne(bool seen, string how, double ox, double oz, double dx, double dz, double runFrom, double runTo, double height, Reach reach, double[] from, double[] to, double stride)
        {
            if (!seen || (how != "step" && how != "pick")) return null;
            double a = (from[0] - ox) * dx + (from[2] - oz) * dz;
            double b = (to[0] - ox) * dx + (to[2] - oz) * dz;
            double near = runFrom - StepOverSpec.Toe;
            double far = runTo + StepOverSpec.Toe;
            // (A step that neither lands in it nor swings over it is as it was.)
            if (Js.Max(a, b) < near || Js.Min(a, b) > far) return null;
            double land = b;
            if (b > near && b < far)
            {
                bool forward = b >= a;
                double beyond = forward ? far : near;
                double shortOf = forward ? near : far;
                double span = Js.Max(reach.Span, stride * StepOverSpec.Stretch);
                if (System.Math.Abs(beyond - a) <= span) land = beyond;
                else if (forward ? shortOf > a + StepOverSpec.Toe : shortOf < a - StepOverSpec.Toe) land = shortOf;
            }
            double moved = land - b;
            double length = System.Math.Abs(land - a);
            double lo = Js.Min(a, land);
            // The shares of the swing between which the foot is over it (the foot's way taken as even along the step).
            double over0 = length > 1e-6 ? Js.Max(0, (Js.Max(near, lo) - lo) / length) : 0;
            double over1 = length > 1e-6 ? Js.Min(1, (Js.Min(far, lo + length) - lo) / length) : 1;
            double start = land >= a ? over0 : 1 - over1;
            double end = land >= a ? over1 : 1 - over0;
            return new Clear
            {
                To = new[] { to[0] + dx * moved, to[1], to[2] + dz * moved },
                Lift = Js.Min(reach.Rise, height) + StepOverSpec.Clear,
                From = start,
                Until = end,
                Seconds = StepOverSpec.Swing * Js.Max(0.5, length / StepOverSpec.SwingStep),
            };
        }

        /// <summary>clearHeight (:382): how high (m) a step lifted over a body (`clear`: clearStep's lift, from, until) has the foot at share `t` of its swing.</summary>
        public static double ClearHeight(Clear clear, double t)
        {
            // (A tenth of the swing's room either side: the foot's way along the step is not even, it starts and ends slow.)
            double from = Js.Max(1e-3, clear.From - 0.1);
            double until = Js.Min(1 - 1e-3, clear.Until + 0.1);
            if (t < from) return clear.Lift * JsMath.Sin((System.Math.PI / 2) * (t / from));
            if (t > until) return clear.Lift * JsMath.Sin((System.Math.PI / 2) * ((1 - t) / (1 - until)));
            return clear.Lift;
        }
    }
}
