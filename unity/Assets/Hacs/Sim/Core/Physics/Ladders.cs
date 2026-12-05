// src/physics/ladders.js (slice C7.5d): scaling ladders as things in the battle (a story wall's `works.ladders`): raised, climbed, held,
// pushed off; the orders at their feet; the step's `Ladders` phase (physics.js:5231 stepLadders). Every function in the source's order, whole.
// Module state: none. The kinds the field census never saw (no corpus fight has a ladder: only story battles make them) are typed here, as
// their literals write them: SiegeLadder (`world.siegeLadders[]`), LadderClimb (`fighter.climbing`), LadderPost (`fighter.ladderPost`),
// LadderQueue (`fighter.ladderQueue`, a key no Fighter field holds yet), WorksLadder (`arena.works.ladders[]`, a key Works lacks). They are
// held in the engine's JsValue fields; one loaded untyped (or a key with no field) is a census need (E4), thrown, never guessed. Calls into
// other slices' code are placeholders that throw (point, toLocal: C7.1; fall: C7.3a).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>LADDERS (ladders.js:43).</summary>
    public static class LaddersSpec
    {
        public const double Lean = (25 * Math.PI) / 180;
        public const int Lanes = 2;
        public const double LaneApart = 0.7;
        public const double Kg = 40;
        public const double Push = 350;
        public const int Pushers = 2;
        public const double Reach = 1.1;
        public const double Held = 1.5;
        public const double HeldBelow = 1.4;
        public const double PushSpeed = 0.75;
        public const double FallSeconds = 1.4;
        public const double Climber = 0.4;
        public const double ThrownSpeed = 1.5;
        public const double ThrownOut = 0.5;
        public const double DefendWithin = 2.6;
        public const int Raisers = 2;
        public const double RaiseWithin = 2.2;
        public const double RaiseSeconds = 8;
        public const double Rung = 0.3;
        public const double Over = 0.6;
        public const double Width = 1.6;
        public const double Call = 10;
        public const double PostOut = 1;
        public const double PostSide = 0.6;

        public static class Climb
        {
            public const double Pace = 0.6;
            public const double Spacing = 1.2;
            public const double Top = 1.2;
            public const double Onto = 0.5;
            public const double Clear = 0.7;
            public const double Mount = 0.8;
            public const double EnemyWithin = 14;
            public const double Board = 1.5;
            public const double OnPlace = 0.15;
            public const double Slip = 0.5;
            public const double Hold = 2;
            public const double Heel = 0.1;
            public const double FeetApart = 0.22;
            public const double Clearance = 0.08;
            public const double Stand = 0.75;
            public const double Grip = 0.75;
            public const double HandsApart = 0.4;
            public const double Trunk = 1;
            public const double Wish = 0.5;
            public const double From = 0.3;
        }

        public static class Queue
        {
            public const double Back = 1;
            public const double Apart = 1;
            public const double Above = 1.2;
            public const double Walk = 1.4;
            public const double Stale = 1;
            public const double Arrive = 0.25;
            public const double RunFrom = 4;
            public const double Keep = 3;
            public const double Face = 0.5;
        }
    }

    /// <summary>A ladder of a wall's works spec (`arena.works.ladders[]`, story/ground/walls.js): `{ x, z, height, base?, run? }`.</summary>
    public sealed class WorksLadder
    {
        public double X;
        public double Z;
        public double Height;
        public double? Base;
        public double? Run;
    }

    /// <summary>ladderStance's result (:229).</summary>
    public sealed class LadderStance
    {
        public Wall Wall;
        public double[] U;
        public double[] Out;
        public double Run;
        public double Top;
        public double Base;
        public double Height;
        public double FootOut;
        public double[] Foot;
        public double[] Head;
    }

    /// <summary>A ladder in the world (`world.siegeLadders[]`, createLadders :248's literal, its keys in that order).</summary>
    [JsKeys("index,x,z,base,height,run,u,out,head,foot,footOut,attackers,piece,queue,up,push,raise,tilt,pushedOff,pushedLoaded,raised,thrown,climbed,fell")]
    public sealed class SiegeLadder
    {
        public double Index;
        public double X;
        public double Z;
        public double Base;
        public double Height;
        public double Run;
        public double[] U;
        public double[] Out;
        public double[] Head;
        public double[] Foot;
        public double FootOut;
        public string Attackers;
        /// <summary>Its gap's piece of the face, closed while it is down: a wall piece without `screenHeight` (Wall writes one: E4).</summary>
        public Wall Piece;
        /// <summary>A file of fighter ids to each lane.</summary>
        public List<List<double>> Queue;
        public bool Up;
        public double Push;
        public double Raise;
        public double Tilt;
        public double PushedOff;
        public double PushedLoaded;
        public double Raised;
        public double Thrown;
        public double Climbed;
        public double Fell;
    }

    /// <summary>`fighter.climbing` (boardLadder :397): `{ ladder (its index), lane, up, top }`.</summary>
    [JsKeys("ladder,lane,up,top")]
    public sealed class LadderClimb
    {
        public double Ladder;
        public double Lane;
        public double Up;
        public bool Top;
    }

    /// <summary>`fighter.ladderPost` (ladderPosts :594): `{ ladder (its index), at: [x, z] }`.</summary>
    [JsKeys("ladder,at")]
    public sealed class LadderPost
    {
        public double Ladder;
        public double[] At;
    }

    /// <summary>`fighter.ladderQueue` (ladderApproach :825): `{ ladder (index or null), lane (or null), seen, cover ('roof', 'wall' or null) }`.</summary>
    [JsKeys("ladder,lane,seen,cover")]
    public sealed class LadderQueue
    {
        public double? Ladder;
        public double? Lane;
        public double Seen;
        public string Cover;
    }

    /// <summary>One hand and one foot on a ladder (ladderLimbs' `{ foot, hand }`, each [x, y, z]).</summary>
    public sealed class LadderLimb
    {
        public double[] Foot;
        public double[] Hand;
    }

    /// <summary>ladderLoad's `{ torque, climbers: [{ fighter, up }] }`.</summary>
    public sealed class LadderLoad
    {
        public double Torque;
        public List<Fighter> Climbers = new List<Fighter>();
        public List<double> Ups = new List<double>();
    }

    public static class Ladders
    {
        // ---- the kinds' fields on the engine's types (see the header) ----

        /// <summary>`world.siegeLadders` (null, or the ladders createLadders made).</summary>
        public static List<SiegeLadder> SiegeLaddersOf(World world) =>
            world.SiegeLadders.IsNullish ? null : world.SiegeLadders.Object as List<SiegeLadder> ?? throw FieldJs.Census("world.siegeLadders");

        /// <summary>`fighter.climbing` (null where falsy).</summary>
        public static LadderClimb ClimbingOf(Fighter fighter) =>
            !FieldJs.Truthy(fighter.Climbing) ? null : fighter.Climbing.Object as LadderClimb ?? throw FieldJs.Census("world.fighters[].climbing");

        private static void SetClimbing(Fighter fighter, LadderClimb climbing) => fighter.Climbing = climbing == null ? JsValue.Null : JsValue.OfObject(climbing);

        /// <summary>`fighter.ladderPost` (null where falsy).</summary>
        public static LadderPost LadderPostOf(Fighter fighter) =>
            !FieldJs.Truthy(fighter.LadderPost) ? null : fighter.LadderPost.Object as LadderPost ?? throw FieldJs.Census("world.fighters[].ladderPost");

        private static void SetLadderPost(Fighter fighter, LadderPost post) => fighter.LadderPost = post == null ? JsValue.Null : JsValue.OfObject(post);

        /// <summary>`fighter.ladderQueue`: no Fighter field holds the key yet (E4), so it reads undefined.</summary>
        public static LadderQueue LadderQueueOf(Fighter fighter) => null;

        /// <summary>A write of `fighter.ladderQueue`: no field holds it yet.</summary>
        private static void SetLadderQueue(Fighter fighter, LadderQueue queue) => throw FieldJs.Census("world.fighters[].ladderQueue");

        /// <summary>`arena.works.ladders` (story/ground/walls.js): Works lacks the key (E4), so undefined.</summary>
        private static List<WorksLadder> WorksLaddersOf(GridWorks works) => null;

        /// <summary>An event of kind 'ladder' (`{ time, kind, ladder, up, onto?, attacker?, fighters, effects }`): SimEvent has no `ladder`, `up`, `onto` or `fighters` (E4).</summary>
        private static void LadderEvent(World world) => throw FieldJs.Census("world.events[] of kind 'ladder' (ladder, up, onto, fighters)");

        /// <summary>physics.js:2801 point (C7.1's).</summary>
        private static double[] Point(double[] array, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");

        /// <summary>physics.js:2820 toLocal (C7.1's).</summary>
        private static double[] ToLocal(Fighter fighter, double[] at) => throw new NotPortedException("physics.js:2820 toLocal (C7.1)");

        /// <summary>physics.js:5368 fall (C7.3a's).</summary>
        private static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a)");

        // ---- ladders.js ----

        /// <summary>ladderPushSeconds (:200): the push at a ladder's head, from the hands on it to past the upright.</summary>
        public static double LadderPushSeconds(SiegeLadder ladder) => (ladder.Height * JsMath.Sin(LaddersSpec.Lean)) / LaddersSpec.PushSpeed;

        /// <summary>ladderLaneSide (:203): m along its line (u) of lane `lane`'s middle, from the ladder's middle.</summary>
        private static double LadderLaneSide(double lane) => (lane - (LaddersSpec.Lanes - 1) / 2.0) * LaddersSpec.LaneApart;

        /// <summary>ladderStance (:211): where a ladder of a wall's works stands: the wall it leans on, its foot out by its lean, its head.</summary>
        public static LadderStance LadderStanceOf(GridWorks works, WorksLadder ladder)
        {
            // The wall the ladder stands against, its line and height (the face's stretch nearest its gap).
            Wall wall = null;
            double bestOff = 0;
            for (int w = 0; w < works.Walls.Count; w++)
            {
                Wall each = works.Walls[w];
                double off = Js.Min(JsMath.Hypot(each.A[0] - ladder.X, each.A[1] - ladder.Z), JsMath.Hypot(each.B[0] - ladder.X, each.B[1] - ladder.Z));
                if (wall == null || off < bestOff)
                {
                    wall = each;
                    bestOff = off;
                }
            }
            double[] u = wall?.U ?? new double[] { 0, 1 };
            // Outward: from the wall to the ladder's foot, the side away from the rampart (the lower ground a metre off its line).
            double[] normal = { -u[1], u[0] };
            double[] outward = FieldWorks.ReliefAt(works, ladder.X + normal[0], ladder.Z + normal[1]) > FieldWorks.ReliefAt(works, ladder.X - normal[0], ladder.Z - normal[1]) ? new[] { -normal[0], -normal[1] } : normal;
            double run = ladder.Run ?? 0.3;
            double top = (ladder.Base ?? 0) + ladder.Height;
            double baseHeight = ladder.Base ?? 0;
            double footOut = 0;
            for (int round = 0; round < 4; round += 1)
            {
                footOut = Js.Max(0, (top - baseHeight) * JsMath.Tan(LaddersSpec.Lean) - run);
                baseHeight = FieldWorks.ReliefAt(works, ladder.X + outward[0] * footOut, ladder.Z + outward[1] * footOut);
            }
            return new LadderStance
            {
                Wall = wall,
                U = u,
                Out = outward,
                Run = run,
                Top = top,
                Base = baseHeight,
                Height = top - baseHeight,
                FootOut = footOut,
                Foot = new[] { ladder.X + outward[0] * footOut, ladder.Z + outward[1] * footOut },
                // The head: at the walk's edge, its top.
                Head = new[] { ladder.X - outward[0] * run, top, ladder.Z - outward[1] * run },
            };
        }

        /// <summary>createLadders (:238): the ladders of an arena's works as things in this world (null for works without ladders).</summary>
        public static List<SiegeLadder> CreateLadders(World world, Arena arena)
        {
            GridWorks works = FieldWorks.WorksOf(world.Memo, arena);
            List<WorksLadder> ladders = works == null ? null : WorksLaddersOf(works);
            if (ladders == null || ladders.Count == 0) return null;
            var made = new List<SiegeLadder>(ladders.Count);
            for (int index = 0; index < ladders.Count; index++)
            {
                WorksLadder ladder = ladders[index];
                LadderStance stance = LadderStanceOf(works, ladder);
                int reds = 0;
                int blues = 0;
                for (int f = 0; f < world.Fighters.Count; f++)
                {
                    Fighter fighter = world.Fighters[f];
                    bool outside = (fighter.Root[0] - ladder.X) * stance.Out[0] + (fighter.Root[1] - ladder.Z) * stance.Out[1] > 0;
                    if (fighter.Corner == "red" && outside) reds += 1;
                    if (fighter.Corner == "blue" && outside) blues += 1;
                }
                const double half = LaddersSpec.Width / 2;
                double[] u = stance.U;
                var one = new SiegeLadder
                {
                    // (base: the ground at its foot; height: its rise from there to the walk.)
                    Index = index,
                    X = ladder.X,
                    Z = ladder.Z,
                    Base = stance.Base,
                    Height = stance.Height,
                    Run = stance.Run,
                    U = u,
                    Out = stance.Out,
                    Head = stance.Head,
                    Foot = stance.Foot,
                    FootOut = stance.FootOut,
                    Attackers = reds >= blues ? "red" : "blue",
                    // Its gap's piece of the face, closed while it is down (fieldworks.js wallsOf).
                    Piece = new Wall { A = new[] { ladder.X - u[0] * half, ladder.Z - u[1] * half }, B = new[] { ladder.X + u[0] * half, ladder.Z + u[1] * half }, U = u, Length = LaddersSpec.Width, Height = stance.Wall?.Height ?? stance.Top + 1.1, Kind = stance.Wall?.Kind ?? "stone", Cover = JsValue.Null },
                    // Its order at its foot (ladderQueues): a file of fighter ids to each lane, the first of each the next up it.
                    Queue = new List<List<double>>(),
                    // Lying at the wall's foot, as it was carried up: its gap closed until it is raised.
                    Up = false,
                    Push = 0,
                    Raise = 0,
                    Tilt = 1,
                    PushedOff = 0,
                    PushedLoaded = 0,
                    Raised = 0,
                    Thrown = 0,
                    Climbed = 0,
                    Fell = 0,
                };
                for (int lane = 0; lane < LaddersSpec.Lanes; lane++) one.Queue.Add(new List<double>());
                WorksState state = FieldWorks.WorksStateOf(world);
                state.Closed = new List<JsValue>(state.Closed) { JsValue.OfObject(one.Piece) };
                state.Version += 1;
                made.Add(one);
            }
            return made;
        }

        /// <summary>standLadder (:267): a ladder set up against the wall: standing, its gap open.</summary>
        public static void StandLadder(World world, SiegeLadder ladder)
        {
            ladder.Up = true;
            ladder.Raise = 0;
            ladder.Push = 0;
            ladder.Raised += 1;
            WorksState state = FieldWorks.WorksStateOf(world);
            var open = new List<JsValue>(state.Closed.Count);
            for (int i = 0; i < state.Closed.Count; i++) if (!ReferenceEquals(state.Closed[i].Object, ladder.Piece)) open.Add(state.Closed[i]);
            state.Closed = open;
            state.Version += 1;
        }

        /// <summary>ladderPlace (:278): the place on the floor ([x, z]) of a man `up` m up the ladder in lane `lane` (past its height: onto the walk).</summary>
        public static double[] LadderPlace(SiegeLadder ladder, double up, double lane = 0)
        {
            double share = Js.Min(1, Js.Max(0, up / ladder.Height));
            double over = Js.Max(0, up - ladder.Height);
            double side = LadderLaneSide(lane);
            return new[]
            {
                ladder.Foot[0] + (ladder.Head[0] - ladder.Foot[0]) * share - ladder.Out[0] * over + ladder.U[0] * side,
                ladder.Foot[1] + (ladder.Head[2] - ladder.Foot[1]) * share - ladder.Out[1] * over + ladder.U[1] * side,
            };
        }

        /// <summary>ladderRise (:289): m up a ladder from rung to rung.</summary>
        private static double LadderRise() => LaddersSpec.Rung * JsMath.Cos(LaddersSpec.Lean);

        /// <summary>ladderRailPoint (:295): a point on a ladder's rails `h` m up it, `across` m to the side of lane `lane`'s line, `out` m out: [x, y, z].</summary>
        private static double[] LadderRailPoint(SiegeLadder ladder, double h, double lane, double across = 0, double outward = 0)
        {
            double share = h / ladder.Height;
            double side = LadderLaneSide(lane) + across;
            return new[]
            {
                ladder.Foot[0] + (ladder.Head[0] - ladder.Foot[0]) * share + ladder.U[0] * side + ladder.Out[0] * outward,
                ladder.Base + h,
                ladder.Foot[1] + (ladder.Head[2] - ladder.Foot[1]) * share + ladder.U[1] * side + ladder.Out[1] * outward,
            };
        }

        /// <summary>ladderRungOf (:310): a hand or foot of parity `parity`, the climber `n` rungs up: from its rung, to the next (`t` of the way).</summary>
        private static void LadderRungOf(double n, double parity, out double from, out double to, out double t)
        {
            from = parity + 2 * Math.Floor((n - parity) / 2);
            double share = n - from - 1;
            if (share > 0)
            {
                to = from + 2;
                t = share;
            }
            else
            {
                to = from;
                t = 0;
            }
        }

        /// <summary>
        /// ladderLimbs (:321): a climber's hands and feet on his ladder now (`{ l: { foot, hand }, r: ... }`, each [x, y, z]): his left foot on
        /// the even rungs, his right on the odd, each hand going up with the other side's foot `grip` of his height above it.
        /// </summary>
        public static Sided<LadderLimb> LadderLimbs(SiegeLadder ladder, Fighter fighter)
        {
            LadderClimb climbing = ClimbingOf(fighter);
            double rise = LadderRise();
            double lane = climbing.Lane;
            double n = climbing.Up / rise + LaddersSpec.Climb.Stand;
            double grip = Js.Round((LaddersSpec.Climb.Grip * FieldJs.Num(fighter.Body.HeightM)) / rise);
            double railTop = ladder.Height + LaddersSpec.Over * JsMath.Cos(LaddersSpec.Lean);
            // His left along the rungs (facing the wall, as he climbs): which way of its line (u) that is.
            double[] leftWay = Yaw.Rotate(new double[] { 0, 0, 1 }, JsMath.Atan2(ladder.Out[1], -ladder.Out[0]));
            double left = Js.Or(Js.Sign(leftWay[0] * ladder.U[0] + leftWay[2] * ladder.U[1]), 1);
            var limbs = new Sided<LadderLimb>();
            for (int s = 0; s < 2; s++)
            {
                double parity = s;
                double sign = s == 0 ? left : -left;
                LadderRungOf(n, parity, out double footFrom, out double footTo, out double footT);
                // (His other hand goes with this foot: the rungs of this foot's parity, `grip` up.)
                LadderRungOf(n, 1 - parity, out double handFrom, out double handTo, out double handT);
                var limb = new LadderLimb
                {
                    Foot = Moving(ladder, lane, railTop, true, footFrom, footTo, footT, (sign * LaddersSpec.Climb.FeetApart) / 2),
                    Hand = Moving(ladder, lane, railTop, false, handFrom + grip, handTo + grip, handT, (sign * LaddersSpec.Climb.HandsApart) / 2),
                };
                if (s == 0) limbs.L = limb;
                else limbs.R = limb;
            }
            return limbs;
        }

        /// <summary>ladderLimbs' `footAt(rung, across)` (`foot`) or `handAt(rung, across)`.</summary>
        private static double[] LimbAt(SiegeLadder ladder, double lane, double railTop, bool foot, double rung, double across)
        {
            double rise = LadderRise();
            if (!foot) return LadderRailPoint(ladder, Js.Min(railTop, Js.Max(0, rung * rise)), lane, across, 0);
            double h = Js.Max(0, rung * rise);
            if (h <= ladder.Height) return LadderRailPoint(ladder, h, lane, across, LaddersSpec.Climb.Heel);
            double[] place = LadderPlace(ladder, h, lane);
            return new[] { place[0] + ladder.U[0] * across, ladder.Base + ladder.Height, place[1] + ladder.U[1] * across };
        }

        /// <summary>ladderLimbs' `moving(at, { from, to, t }, across)`: on its rung, or on its way to the next, drawn out from the rungs at the middle.</summary>
        private static double[] Moving(SiegeLadder ladder, double lane, double railTop, bool foot, double from, double to, double t, double across)
        {
            double[] a = LimbAt(ladder, lane, railTop, foot, from, across);
            double[] b = LimbAt(ladder, lane, railTop, foot, to, across);
            double ease = t * t * (3 - 2 * t);
            double clear = LaddersSpec.Climb.Clearance * JsMath.Sin(Math.PI * t);
            var at = new double[3];
            for (int k = 0; k < 3; k++) at[k] = a[k] + (b[k] - a[k]) * ease + (k == 1 ? 0 : ladder.Out[k == 0 ? 0 : 1] * clear);
            return at;
        }

        /// <summary>The ladder `fighter.climbing.ladder` names (`world.siegeLadders?.[index]`), or null.</summary>
        private static SiegeLadder LadderAt(World world, double? index)
        {
            List<SiegeLadder> ladders = SiegeLaddersOf(world);
            if (ladders == null || index == null) return null;
            double at = index.Value;
            return at >= 0 && at < ladders.Count && at == Math.Floor(at) ? ladders[(int)at] : null;
        }

        /// <summary>ladderPose (:364): a climber's pose on his ladder (physics.js updateIntent): square to it, his trunk along it, his hands on its rungs.</summary>
        public static void LadderPose(World world, Fighter fighter, Intent intent)
        {
            SiegeLadder ladder = LadderAt(world, ClimbingOf(fighter)?.Ladder);
            if (ladder == null) return;
            intent.Twist = 0;
            intent.HipYaw = 0;
            intent.Lean = LaddersSpec.Lean * LaddersSpec.Climb.Trunk - (intent.Stance != null ? intent.Stance.Lean : world.Tables.Pose.Pose.ForwardLean);
            if (fighter.Punch != null || fighter.Defence != null) return;
            Sided<LadderLimb> limbs = LadderLimbs(ladder, fighter);
            intent.LHand = ToLocal(fighter, limbs.L.Hand);
            intent.RHand = ToLocal(fighter, limbs.R.Hand);
            intent.TwoHanded = false;
            intent.WeaponArms = null;
            intent.GuardTight = false;
            // Up along its rails, in his frame.
            double length = JsMath.Hypot(ladder.Head[0] - ladder.Foot[0], ladder.Height, ladder.Head[2] - ladder.Foot[1]);
            double[] up = Yaw.Rotate(new[] { (ladder.Head[0] - ladder.Foot[0]) / length, ladder.Height / length, (ladder.Head[2] - ladder.Foot[1]) / length }, -fighter.Yaw);
            if (intent.BladeDir != null) intent.BladeDir = up;
            if (intent.OffBladeDir != null) intent.OffBladeDir = up;
        }

        /// <summary>ladderClimbers (:385): the men on a ladder now (on their feet; in one lane of it, if given), the highest first.</summary>
        private static List<Fighter> LadderClimbers(World world, SiegeLadder ladder, double? lane = null)
        {
            var climbers = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                LadderClimb climbing = ClimbingOf(fighter);
                if (climbing != null && climbing.Ladder == ladder.Index && fighter.State == FighterStates.Up && (lane == null || climbing.Lane == lane.Value)) climbers.Add(fighter);
            }
            Js.StableSort(climbers, (a, b) => ClimbingOf(b).Up - ClimbingOf(a).Up);
            return climbers;
        }

        /// <summary>ladderLaneNear (:388): the lane of a ladder nearest a man standing at (x, z).</summary>
        private static double LadderLaneNear(SiegeLadder ladder, double x, double z)
        {
            double across = (x - ladder.X) * ladder.U[0] + (z - ladder.Z) * ladder.U[1];
            double best = 0;
            for (int lane = 1; lane < LaddersSpec.Lanes; lane += 1) if (Math.Abs(across - LadderLaneSide(lane)) < Math.Abs(across - LadderLaneSide(best))) best = lane;
            return best;
        }

        /// <summary>boardLadder (:396): put a man on a ladder `up` m up it, in a lane (by default the one nearest him).</summary>
        public static void BoardLadder(World world, Fighter fighter, SiegeLadder ladder, double up = 0, double? lane = null)
        {
            double chosen = lane ?? LadderLaneNear(ladder, fighter.Root[0], fighter.Root[1]);
            SetClimbing(fighter, new LadderClimb { Ladder = ladder.Index, Lane = chosen, Up = up, Top = up >= ladder.Height - LaddersSpec.Climb.Top });
            LadderLeave(fighter);
            SetLadderPost(fighter, null);
            fighter.GoTo = null;
            fighter.Punch = null;
        }

        /// <summary>ladderWish (:408): the player's way with a ladder, -1 to 1 (null for any other man).</summary>
        public static double? LadderWish(Fighter fighter, SiegeLadder ladder)
        {
            if (!FieldJs.Truthy(fighter.Player)) return null;
            double move = fighter.Move;
            if (fighter.GoTo != null && move > 0.05)
            {
                double dx = fighter.GoTo[0] - fighter.Root[0];
                double dz = fighter.GoTo[2] - fighter.Root[1];
                double apart = JsMath.Hypot(dx, dz);
                return apart > 1e-6 ? -(dx * ladder.Out[0] + dz * ladder.Out[1]) / apart : 0;
            }
            if (Math.Abs(move) <= 0.05) return 0;
            // Locked on: his forward (yaw) in or out, as his move says.
            double f0 = JsMath.Cos(fighter.Yaw);
            double f1 = -JsMath.Sin(fighter.Yaw);
            return -Js.Sign(move) * (f0 * ladder.Out[0] + f1 * ladder.Out[1]);
        }

        /// <summary>
        /// climbLadder (:428): a man on a ladder, each step (physics.js moveRoot, in place of his own steps): up his lane at its pace, onto the
        /// walk at its head when nobody stands there; his stance on his lane's line, facing the wall. False when it is gone from under him.
        /// </summary>
        public static bool ClimbLadder(World world, Fighter fighter, double dt)
        {
            LadderClimb climbing = ClimbingOf(fighter);
            SiegeLadder ladder = LadderAt(world, climbing.Ladder);
            if (ladder == null || !ladder.Up)
            {
                SetClimbing(fighter, null);
                return false;
            }
            double along = 1 / JsMath.Cos(LaddersSpec.Lean);
            // m/s up: his pace along it, as its slope rises.
            double rate = LaddersSpec.Climb.Pace / along;
            double? wish = LadderWish(fighter, ladder);
            double lane = climbing.Lane;
            bool down = fighter.Panicked == true || fighter.Fled == true || (wish != null && wish.Value <= -LaddersSpec.Climb.Wish);
            // Not yet over his rung (getting on from where he stood at its foot, or under it): he steps to it before he climbs.
            double[] was = LadderPlace(ladder, climbing.Up, lane);
            double off = JsMath.Hypot(was[0] + ladder.Out[0] * LaddersSpec.Climb.Heel - fighter.Root[0], was[1] + ladder.Out[1] * LaddersSpec.Climb.Heel - fighter.Root[1]);
            double going = down ? -1 : (wish == null || wish.Value >= LaddersSpec.Climb.Wish) && off <= LaddersSpec.Climb.OnPlace ? 1 : 0;
            double up = climbing.Up + going * rate * dt;
            List<Fighter> others = LadderClimbers(world, ladder, lane);
            for (int i = 0; i < others.Count; i++)
            {
                LadderClimb above = ClimbingOf(others[i]);
                if (!ReferenceEquals(others[i], fighter) && above.Up > climbing.Up) up = Js.Min(up, above.Up - LaddersSpec.Climb.Spacing / along);
            }
            // At its head: in onto the walk only if no enemy stands where he would step.
            if (up > ladder.Height)
            {
                double[] landing = LadderPlace(ladder, ladder.Height + LaddersSpec.Climb.Onto, lane);
                bool barred = false;
                for (int i = 0; i < world.Fighters.Count && !barred; i++)
                {
                    Fighter other = world.Fighters[i];
                    barred = other.Corner != fighter.Corner && other.Corner != "grey" && other.State == FighterStates.Up && JsMath.Hypot(other.Root[0] - landing[0], other.Root[1] - landing[1]) < LaddersSpec.Climb.Clear;
                }
                if (barred) up = Js.Max(climbing.Up, Js.Min(up, ladder.Height));
            }
            climbing.Up = Js.Max(climbing.Up - rate * dt, up);
            climbing.Top = climbing.Up >= ladder.Height - LaddersSpec.Climb.Top;
            double[] place = LadderPlace(ladder, climbing.Up, lane);
            // His stance carried to his place on its line (as he gets on it: a step or two), and held there.
            double dx = place[0] + ladder.Out[0] * LaddersSpec.Climb.Heel - fighter.Root[0];
            double dz = place[1] + ladder.Out[1] * LaddersSpec.Climb.Heel - fighter.Root[1];
            double apart = JsMath.Hypot(dx, dz);
            double most = LaddersSpec.Climb.Board * dt + LaddersSpec.Climb.Pace * dt;
            double moved = apart > most ? most / apart : 1;
            fighter.RootVelocity = new[] { (dx * moved) / Js.Max(dt, 1e-9), (dz * moved) / Js.Max(dt, 1e-9) };
            fighter.Root = new[] { fighter.Root[0] + dx * moved, fighter.Root[1] + dz * moved };
            // (Still stepping to it at its foot, his feet are on the ground he crosses: his stance on its relief.)
            bool stepping = climbing.Up <= 0 && apart * (1 - moved) > LaddersSpec.Climb.OnPlace;
            fighter.Lift = stepping ? FieldWorks.ReliefAt(FieldWorks.WorksOf(world.Memo, world.Arena), fighter.Root[0], fighter.Root[1]) : ladder.Base + Js.Min(climbing.Up, ladder.Height);
            // His feet on its rungs (ladderLimbs): set there each step, his own steps given up while he is on it.
            Sided<LadderLimb> limbs = LadderLimbs(ladder, fighter);
            SetFootOnRung(fighter, fighter.Feet.L, limbs.L.Foot);
            SetFootOnRung(fighter, fighter.Feet.R, limbs.R.Foot);
            // Facing the wall.
            double wallYaw = JsMath.Atan2(ladder.Out[1], -ladder.Out[0]);
            double turn = JsMath.Atan2(JsMath.Sin(wallYaw - fighter.Yaw), JsMath.Cos(wallYaw - fighter.Yaw));
            fighter.Yaw += turn * Js.Min(1, dt * world.Tables.Config.World.Footing.TurnRate);
            // Knocked off his place on it: his hold is gone.
            double[] hips = Point(fighter.X, P.Pelvis);
            if (JsMath.Hypot(hips[0] - fighter.Root[0], hips[2] - fighter.Root[1]) > LaddersSpec.Climb.Slip)
            {
                SetClimbing(fighter, null);
                ladder.Fell += 1;
                Fall(world, fighter, "knocked off the ladder");
                return true;
            }
            // Off it: at its foot again (stepped off it onto the ground), or in on the walk.
            if (climbing.Up <= 0 && down) SetClimbing(fighter, null);
            if (climbing.Up >= ladder.Height + LaddersSpec.Climb.Onto)
            {
                SetClimbing(fighter, null);
                ladder.Climbed += 1;
                LadderEvent(world);
            }
            return true;
        }

        /// <summary>climbLadder's `for (const side of ['l', 'r'])`: a foot set on its rung.</summary>
        private static void SetFootOnRung(Fighter fighter, Foot foot, double[] at)
        {
            foot.Step = null;
            foot.Lifted = false;
            double[] desired = fighter.Desired != null && (int)foot.Index < fighter.Desired.Count ? fighter.Desired[(int)foot.Index] : null;
            foot.Planted = new[] { at[0], desired != null ? desired[1] : 0, at[2] };
            foot.Floor = at[1];
        }

        /// <summary>ladderMassOf (:505): a man's whole mass (kg), his armour and kit with him: his parts'.</summary>
        private static double LadderMassOf(Fighter fighter)
        {
            double sum = 0;
            for (int i = 0; i < fighter.InvMass.Length; i++) sum = sum + (fighter.InvMass[i] > 0 ? 1 / fighter.InvMass[i] : 0);
            return sum;
        }

        /// <summary>ladderFootingUp (:508): his footing's height (m) over the ladder's foot: his rung on it, or the ground's relief where he stands.</summary>
        private static double LadderFootingUp(GridWorks works, SiegeLadder ladder, Fighter fighter)
        {
            LadderClimb climbing = ClimbingOf(fighter);
            if (climbing != null && climbing.Ladder == ladder.Index) return climbing.Up;
            return FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]) - ladder.Base;
        }

        /// <summary>ladderStanding (:513).</summary>
        private static bool LadderStanding(Fighter fighter) => fighter.State == FighterStates.Up && fighter.Panicked != true && fighter.Fled != true && fighter.Crawling != true && fighter.Mount == null;

        /// <summary>ladderLoad (:516): the torque (N·m) about its foot its own weight and its climbers' hold it to the wall with, and its climbers.</summary>
        public static LadderLoad LadderLoadOf(World world, SiegeLadder ladder)
        {
            const double g = 9.81;
            double run = ladder.Height * JsMath.Tan(LaddersSpec.Lean);
            var load = new LadderLoad { Torque = g * LaddersSpec.Kg * run / 2 };
            List<Fighter> climbers = LadderClimbers(world, ladder);
            for (int i = 0; i < climbers.Count; i++)
            {
                Fighter fighter = climbers[i];
                double up = ClimbingOf(fighter).Up;
                if (up < LaddersSpec.Climber || up > ladder.Height) continue;
                load.Climbers.Add(fighter);
                load.Ups.Add(up);
                load.Torque += g * LadderMassOf(fighter) * run * Js.Min(1, up / ladder.Height);
            }
            return load;
        }

        /// <summary>stepLadders (:532), the step's Ladders phase: every ladder pushed at, gone over, lying, or raised again.</summary>
        public static void StepLadders(World world, double dt)
        {
            List<SiegeLadder> ladders = SiegeLaddersOf(world);
            if (ladders == null || ladders.Count == 0) return;
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            // A man come off his ladder (struck down, thrown) is off it.
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (FieldJs.Truthy(fighter.Climbing) && fighter.State != FighterStates.Up) SetClimbing(fighter, null);
            }
            LadderPosts(world, ladders);
            LadderQueues(world, ladders);
            for (int l = 0; l < ladders.Count; l++)
            {
                SiegeLadder ladder = ladders[l];
                if (ladder.Up) LadderBoard(world, ladder, works);
                if (ladder.Up)
                {
                    ladder.Tilt = Js.Max(0, ladder.Tilt - dt / LaddersSpec.FallSeconds);
                    // Held: an attacker at its head.
                    bool held = false;
                    for (int i = 0; i < world.Fighters.Count && !held; i++)
                    {
                        Fighter fighter = world.Fighters[i];
                        held = fighter.Corner == ladder.Attackers && LadderStanding(fighter) && NearHead(ladder, fighter, LaddersSpec.Held) && LadderFootingUp(works, ladder, fighter) > ladder.Height - LaddersSpec.HeldBelow;
                    }
                    var pushers = new List<Fighter>();
                    if (!held)
                    {
                        for (int i = 0; i < world.Fighters.Count && pushers.Count < LaddersSpec.Pushers; i++)
                        {
                            Fighter fighter = world.Fighters[i];
                            if (fighter.Corner != ladder.Attackers && fighter.Corner != "grey" && LadderStanding(fighter) && fighter.Punch == null && NearHead(ladder, fighter, LaddersSpec.Reach) && LadderFootingUp(works, ladder, fighter) > ladder.Height - 0.3) pushers.Add(fighter);
                        }
                    }
                    if (pushers.Count == 0)
                    {
                        ladder.Push = 0;
                        continue;
                    }
                    LadderLoad load = LadderLoadOf(world, ladder);
                    if (pushers.Count * LaddersSpec.Push * ladder.Height < load.Torque)
                    {
                        ladder.Push = 0;
                        continue;
                    }
                    ladder.Push += dt;
                    if (ladder.Push < LadderPushSeconds(ladder)) continue;
                    LadderPushOff(world, ladder, pushers, load);
                    continue;
                }
                // Lying: raised by enough of its men at its foot, none of them on the wall's side of it.
                var raisers = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner == ladder.Attackers && LadderStanding(fighter) && JsMath.Hypot(fighter.Root[0] - ladder.X, fighter.Root[1] - ladder.Z) < LaddersSpec.RaiseWithin && (fighter.Root[0] - ladder.X) * ladder.Out[0] + (fighter.Root[1] - ladder.Z) * ladder.Out[1] > 0) raisers.Add(fighter);
                }
                ladder.Raise = raisers.Count >= LaddersSpec.Raisers ? ladder.Raise + dt : 0;
                ladder.Tilt = ladder.Raise > 0 ? 1 - ladder.Raise / LaddersSpec.RaiseSeconds : Js.Min(1, ladder.Tilt + dt / LaddersSpec.FallSeconds);
                if (ladder.Raise < LaddersSpec.RaiseSeconds) continue;
                StandLadder(world, ladder);
                LadderEvent(world);
            }
        }

        /// <summary>stepLadders' `near(fighter, within)`: his stance within `within` m of its head.</summary>
        private static bool NearHead(SiegeLadder ladder, Fighter fighter, double within) => JsMath.Hypot(fighter.Root[0] - ladder.Head[0], fighter.Root[1] - ladder.Head[2]) < within;

        /// <summary>ladderPosts (:578): the men sent to raise each lying ladder, those sent already kept to it while within `call` m.</summary>
        private static void LadderPosts(World world, List<SiegeLadder> ladders)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                LadderPost post = LadderPostOf(fighter);
                if (post != null && ladders[(int)post.Ladder].Up) SetLadderPost(fighter, null);
            }
            for (int l = 0; l < ladders.Count; l++)
            {
                SiegeLadder ladder = ladders[l];
                if (ladder.Up) continue;
                var near = new List<Fighter>();
                var apartOf = new OrderedMap<Fighter, double>(new ReferenceComparer());
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    LadderPost post = LadderPostOf(fighter);
                    if (!(fighter.Corner == ladder.Attackers && LadderStanding(fighter) && !FieldJs.Truthy(fighter.Climbing) && !FieldJs.Truthy(fighter.Player) && fighter.GunCrew.Kind == JsKind.Undefined && (post == null || post.Ladder == ladder.Index) && (fighter.Root[0] - ladder.X) * ladder.Out[0] + (fighter.Root[1] - ladder.Z) * ladder.Out[1] > 0)) continue;
                    double apart = JsMath.Hypot(fighter.Root[0] - ladder.Foot[0], fighter.Root[1] - ladder.Foot[1]);
                    if (!(apart < LaddersSpec.Call)) continue;
                    near.Add(fighter);
                    apartOf[fighter] = apart;
                }
                // (Those sent already first: told off to it, a man keeps at it.)
                Js.StableSort(near, (a, b) =>
                {
                    double first = (LadderPostOf(b) != null ? 1 : 0) - (LadderPostOf(a) != null ? 1 : 0);
                    return FieldJs.Truthy(first) ? first : apartOf[a] - apartOf[b];
                });
                int sent = near.Count < LaddersSpec.Raisers ? near.Count : LaddersSpec.Raisers;
                for (int i = sent; i < near.Count; i++) if (LadderPostOf(near[i])?.Ladder == ladder.Index) SetLadderPost(near[i], null);
                for (int k = 0; k < sent; k++)
                {
                    double side = (k % 2 != 0 ? 1 : -1) * LaddersSpec.PostSide;
                    SetLadderPost(near[k], new LadderPost { Ladder = ladder.Index, At = new[] { ladder.X + ladder.Out[0] * LaddersSpec.PostOut + ladder.U[0] * side, ladder.Z + ladder.Out[1] * LaddersSpec.PostOut + ladder.U[1] * side } });
                }
            }
        }

        /// <summary>ladderFoeNear (:603): whether an enemy on his feet is within `defendWithin` m of a man, on his own ground.</summary>
        private static bool LadderFoeNear(World world, Fighter fighter, GridWorks works)
        {
            double ground = FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner != fighter.Corner && other.Corner != "grey" && other.State == FighterStates.Up && JsMath.Hypot(other.Root[0] - fighter.Root[0], other.Root[1] - fighter.Root[1]) < LaddersSpec.DefendWithin && Math.Abs(FieldWorks.ReliefAt(works, other.Root[0], other.Root[1]) - ground) < LaddersSpec.Queue.Above) return true;
            }
            return false;
        }

        /// <summary>raiseLadder (:612): a man sent to raise a ladder goes to his place at its foot and puts his hands to it (true: his think is done).</summary>
        public static bool RaiseLadder(World world, Fighter fighter)
        {
            LadderPost post = LadderPostOf(fighter);
            SiegeLadder ladder = LadderAt(world, post?.Ladder);
            if (ladder == null || ladder.Up) return false;
            if (LadderFoeNear(world, fighter, FieldWorks.WorksOf(world.Memo, world.Arena))) return false;
            double apart = JsMath.Hypot(post.At[0] - fighter.Root[0], post.At[1] - fighter.Root[1]);
            bool moving = apart > LaddersSpec.Queue.Arrive;
            fighter.Punch = null;
            fighter.GoTo = moving ? new[] { post.At[0], 0, post.At[1] } : null;
            fighter.Move = moving ? 1 : 0;
            fighter.Running = apart > LaddersSpec.Queue.RunFrom;
            // (His steps go the way he faces, physics.js moveRoot: to his post facing it; there, to the ladder.)
            fighter.FaceAt = moving ? null : new FaceAt { At = new[] { ladder.X, 1, ladder.Z }, Until = world.Time + LaddersSpec.Queue.Face };
            return true;
        }

        /// <summary>ladderBoard (:636): men at a standing ladder's foot get on it, a man to each open lane, while the enemy holds the walk above.</summary>
        private static void LadderBoard(World world, SiegeLadder ladder, GridWorks works)
        {
            bool held = false;
            for (int i = 0; i < world.Fighters.Count && !held; i++)
            {
                Fighter other = world.Fighters[i];
                held = other.Corner != ladder.Attackers && other.Corner != "grey" && other.State == FighterStates.Up && other.Fled != true && JsMath.Hypot(other.Root[0] - ladder.Head[0], other.Root[1] - ladder.Head[2]) < LaddersSpec.Climb.EnemyWithin && FieldWorks.ReliefAt(works, other.Root[0], other.Root[1]) > ladder.Base + ladder.Height / 2;
            }
            if (!held) return;
            for (int lane = 0; lane < LaddersSpec.Lanes; lane += 1)
            {
                if (!LadderLaneOpen(world, ladder, lane)) continue;
                double side = LadderLaneSide(lane);
                Fighter best = null;
                double bestApart = 0;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner != ladder.Attackers || !LadderStanding(fighter) || FieldJs.Truthy(fighter.Climbing) || fighter.GunCrew.Kind != JsKind.Undefined) continue;
                    if (!FieldJs.Truthy(fighter.Player))
                    {
                        LadderQueue queued = LadderQueueOf(fighter);
                        if (queued?.Ladder != ladder.Index || queued.Lane != lane || ladder.Queue[lane].Count == 0 || ladder.Queue[lane][0] != fighter.Id) continue;
                        double[] foot = LadderQueuePlace(ladder, lane, 0, true);
                        double gap = JsMath.Hypot(fighter.Root[0] - foot[0], fighter.Root[1] - foot[1]);
                        if (gap < LaddersSpec.Climb.From && (best == null || gap < bestApart))
                        {
                            best = fighter;
                            bestApart = gap;
                        }
                        continue;
                    }
                    if ((LadderWish(fighter, ladder) ?? 0) < LaddersSpec.Climb.Wish) continue;
                    // (Anywhere at its foot or under it, between its foot and the wall, on the ground there.)
                    double outward = (fighter.Root[0] - ladder.X) * ladder.Out[0] + (fighter.Root[1] - ladder.Z) * ladder.Out[1];
                    if (outward < -0.05 || LadderFootingUp(works, ladder, fighter) > LaddersSpec.Climber) continue;
                    double across = (fighter.Root[0] - ladder.X) * ladder.U[0] + (fighter.Root[1] - ladder.Z) * ladder.U[1] - side;
                    double apart = JsMath.Hypot(across, Js.Max(0, outward - ladder.FootOut));
                    if (apart < LaddersSpec.Climb.Mount && (best == null || apart < bestApart))
                    {
                        best = fighter;
                        bestApart = apart;
                    }
                }
                if (best != null) BoardLadder(world, best, ladder, 0, lane);
            }
        }

        /// <summary>ladderLaneOpen (:667): whether a lane takes a man at its foot now: its last man a spacing up it, or nobody on it.</summary>
        private static bool LadderLaneOpen(World world, SiegeLadder ladder, double lane)
        {
            List<Fighter> climbers = LadderClimbers(world, ladder, lane);
            double lowest = climbers.Count > 0 ? ClimbingOf(climbers[climbers.Count - 1]).Up : double.PositiveInfinity;
            return lowest >= LaddersSpec.Climb.Spacing * JsMath.Cos(LaddersSpec.Lean);
        }

        /// <summary>ladderDepth (:674): how many wait in each lane's file at a ladder's foot.</summary>
        private static double LadderDepth(SiegeLadder ladder) => Js.Max(1, Math.Floor(ladder.Height / JsMath.Cos(LaddersSpec.Lean) / LaddersSpec.Climb.Spacing));

        /// <summary>ladderStandOff (:677): m out from a ladder's gap to the line its men with no place in its order hold at.</summary>
        private static double LadderStandOff(SiegeLadder ladder) => ladder.FootOut + LaddersSpec.Climb.Heel + LaddersSpec.Queue.Back + LadderDepth(ladder) * LaddersSpec.Queue.Apart;

        /// <summary>ladderQueuePlace (:683): the place ([x, z]) of the man `depth` back in lane `lane`'s file; stepping up (`up`), on its bottom rung.</summary>
        public static double[] LadderQueuePlace(SiegeLadder ladder, double lane, double depth, bool up = false)
        {
            double[] at = LadderPlace(ladder, 0, lane);
            double back = LaddersSpec.Climb.Heel + (up ? 0 : LaddersSpec.Queue.Back + depth * LaddersSpec.Queue.Apart);
            return new[] { at[0] + ladder.Out[0] * back, at[1] + ladder.Out[1] * back };
        }

        /// <summary>ladderLeave (:690): out of a ladder's order: his shield down from the cover it held.</summary>
        public static void LadderLeave(Fighter fighter)
        {
            LadderQueue queued = LadderQueueOf(fighter);
            if (queued == null) return;
            if (queued.Cover != null && fighter.ShieldPose == queued.Cover) fighter.ShieldPose = null;
            SetLadderQueue(fighter, null);
        }

        /// <summary>ladderWaitFor (:701): s until a man who joined a ladder's order now would be at its foot with his lane free.</summary>
        private static double LadderWaitFor(SiegeLadder ladder, Fighter fighter)
        {
            double walk = JsMath.Hypot(fighter.Root[0] - ladder.Foot[0], fighter.Root[1] - ladder.Foot[1]) / LaddersSpec.Queue.Walk;
            double ahead = double.PositiveInfinity;
            for (int f = 0; f < ladder.Queue.Count; f++) ahead = Js.Min(ahead, ladder.Queue[f].Count);
            double raising = ladder.Up ? 0 : LaddersSpec.RaiseSeconds - ladder.Raise;
            return Js.Max(walk, raising + (ahead * LaddersSpec.Climb.Spacing) / LaddersSpec.Climb.Pace);
        }

        /// <summary>ladderRoom (:712): whether a ladder's order has a place free.</summary>
        private static bool LadderRoom(SiegeLadder ladder)
        {
            for (int f = 0; f < ladder.Queue.Count; f++) if (ladder.Queue[f].Count < LadderDepth(ladder)) return true;
            return false;
        }

        /// <summary>ladderJoin (:719): a man bound for the wall takes the ladder he would be up soonest at, at the back of its shorter file.</summary>
        private static void LadderJoin(World world, Fighter fighter)
        {
            LadderQueue queued = LadderQueueOf(fighter);
            SiegeLadder best = null;
            double bestWait = 0;
            bool bestRoom = false;
            List<SiegeLadder> ladders = SiegeLaddersOf(world);
            for (int l = 0; l < ladders.Count; l++)
            {
                SiegeLadder ladder = ladders[l];
                if (ladder.Attackers != fighter.Corner) continue;
                double wait = LadderWaitFor(ladder, fighter);
                bool room = LadderRoom(ladder);
                if (best == null || (room && !bestRoom) || (room == bestRoom && wait < bestWait))
                {
                    best = ladder;
                    bestWait = wait;
                    bestRoom = room;
                }
            }
            if (best == null) return;
            queued.Ladder = best.Index;
            queued.Lane = null;
            if (!bestRoom) return;
            List<List<double>> files = best.Queue;
            int lane = 0;
            for (int each = 1; each < files.Count; each += 1)
            {
                if (files[each].Count < files[lane].Count || (files[each].Count == files[lane].Count && QueueFrom(best, fighter, each) < QueueFrom(best, fighter, lane))) lane = each;
            }
            files[lane].Add(fighter.Id);
            queued.Lane = lane;
        }

        /// <summary>ladderJoin's `from(lane)`: how far he is from the back of that lane's file.</summary>
        private static double QueueFrom(SiegeLadder ladder, Fighter fighter, int lane)
        {
            double[] at = LadderQueuePlace(ladder, lane, ladder.Queue[lane].Count);
            return JsMath.Hypot(fighter.Root[0] - at[0], fighter.Root[1] - at[1]);
        }

        /// <summary>ladderQueues (:750): each step, the orders at the ladders' feet: the gone out of them, the files closed up, places taken.</summary>
        private static void LadderQueues(World world, List<SiegeLadder> ladders)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                LadderQueue queued = LadderQueueOf(fighter);
                if (queued != null && (world.Time - queued.Seen > LaddersSpec.Queue.Stale || !LadderStanding(fighter) || FieldJs.Truthy(fighter.Climbing) || FieldJs.Truthy(fighter.LadderPost))) LadderLeave(fighter);
            }
            bool room = false;
            for (int l = 0; l < ladders.Count; l++)
            {
                SiegeLadder ladder = ladders[l];
                for (int lane = 0; lane < ladder.Queue.Count; lane += 1)
                {
                    List<double> file = ladder.Queue[lane];
                    bool every = true;
                    for (int k = 0; k < file.Count && every; k++) every = Kept(world, ladder, lane, file[k]);
                    if (every) continue;
                    var keptFile = new List<double>();
                    for (int k = 0; k < file.Count; k++) if (Kept(world, ladder, lane, file[k])) keptFile.Add(file[k]);
                    ladder.Queue[lane] = keptFile;
                }
                room = room || LadderRoom(ladder);
            }
            if (!room) return;
            var holding = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                LadderQueue queued = LadderQueueOf(world.Fighters[i]);
                if (queued != null && queued.Lane == null) holding.Add(world.Fighters[i]);
            }
            Js.StableSort(holding, (a, b) => HoldingApart(ladders, a) - HoldingApart(ladders, b));
            for (int i = 0; i < holding.Count; i++) LadderJoin(world, holding[i]);
        }

        /// <summary>ladderQueues' `kept(ladder, lane)(id)`.</summary>
        private static bool Kept(World world, SiegeLadder ladder, int lane, double id)
        {
            LadderQueue queued = LadderQueueOf(world.Fighters[(int)id]);
            return queued != null && queued.Ladder == ladder.Index && queued.Lane == lane;
        }

        /// <summary>ladderQueues' `apart(fighter)`: how far he is from his ladder's foot (his own root if it has none).</summary>
        private static double HoldingApart(List<SiegeLadder> ladders, Fighter fighter)
        {
            double? index = LadderQueueOf(fighter).Ladder;
            double[] foot = index != null && index.Value >= 0 && index.Value < ladders.Count ? ladders[(int)index.Value].Foot : fighter.Root;
            return JsMath.Hypot(fighter.Root[0] - foot[0], fighter.Root[1] - foot[1]);
        }

        /// <summary>ladderCover (:778): how a man waiting at the wall holds his shield against the walk's shot ('roof', 'wall'), or null.</summary>
        private static string LadderCover(World world, Fighter fighter, SiegeLadder ladder, GridWorks works)
        {
            if (fighter.Shield == null) return null;
            double walk = ladder.Base + ladder.Height / 2;
            bool found = false;
            double nearestApart = 0;
            double nearestRise = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == fighter.Corner || other.Corner == "grey" || other.State != FighterStates.Up) continue;
                double footing = FieldWorks.ReliefAt(works, other.Root[0], other.Root[1]);
                if (footing < walk) continue;
                double apart = JsMath.Hypot(other.Root[0] - fighter.Root[0], other.Root[1] - fighter.Root[1]);
                if (!found || apart < nearestApart)
                {
                    found = true;
                    nearestApart = apart;
                    nearestRise = footing - FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]);
                }
            }
            if (!found) return null;
            double roof = Math.PI / 2 - JsMath.Atan(world.Tables.Config.World.Shield.RoofTilt);
            return JsMath.Atan2(nearestRise, nearestApart) > roof / 2 ? "roof" : "wall";
        }

        /// <summary>
        /// ladderApproach (:804): a man bound for the wall (ai.js) goes to his place in a ladder's order and waits there facing it, his shield up;
        /// true when he did (his think is done).
        /// </summary>
        public static bool LadderApproach(World world, Fighter fighter, Fighter opponent, bool shoots = false)
        {
            List<SiegeLadder> ladders = SiegeLaddersOf(world);
            // (A man sent to raise a ladder is at that: raiseLadder.)
            if (ladders == null || ladders.Count == 0 || opponent == null || FieldJs.Truthy(fighter.Climbing) || FieldJs.Truthy(fighter.LadderPost) || FieldJs.Truthy(fighter.Player) || fighter.Mount != null || fighter.GunCrew.Kind != JsKind.Undefined) return false;
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            // (The nearest of his side's ladders: its side of the wall is the ground before it.)
            SiegeLadder gap = null;
            for (int l = 0; l < ladders.Count; l++)
            {
                SiegeLadder ladder = ladders[l];
                if (ladder.Attackers == fighter.Corner && (gap == null || JsMath.Hypot(fighter.Root[0] - ladder.X, fighter.Root[1] - ladder.Z) < JsMath.Hypot(fighter.Root[0] - gap.X, fighter.Root[1] - gap.Z))) gap = ladder;
            }
            if (gap == null) return false;
            double outward = (fighter.Root[0] - gap.X) * gap.Out[0] + (fighter.Root[1] - gap.Z) * gap.Out[1];
            if (outward > LadderStandOff(gap) + LaddersSpec.Queue.Apart * (LadderQueueOf(fighter) != null ? LaddersSpec.Queue.Keep : 1)) return false;
            double ground = FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]);
            // (On the ground before the walk: out from its edge, `run` in from the face's foot, and below it.)
            bool bound = outward > -gap.Run && ground < gap.Base + gap.Height / 2 && FieldWorks.ReliefAt(works, opponent.Root[0], opponent.Root[1]) - ground > LaddersSpec.Queue.Above;
            if (!bound || shoots || LadderFoeNear(world, fighter, works))
            {
                LadderLeave(fighter);
                return false;
            }
            if (LadderQueueOf(fighter) == null) SetLadderQueue(fighter, new LadderQueue { Ladder = null, Lane = null, Seen = world.Time, Cover = null });
            LadderQueue queued = LadderQueueOf(fighter);
            queued.Seen = world.Time;
            if (queued.Ladder == null || (queued.Lane != null && !ladders[(int)queued.Ladder.Value].Queue[(int)queued.Lane.Value].Contains(fighter.Id))) LadderJoin(world, fighter);
            SiegeLadder chosen = LadderAt(world, queued.Ladder);
            if (chosen == null) return false;
            double[] target;
            bool stepping = false;
            if (queued.Lane != null)
            {
                int lane = (int)queued.Lane.Value;
                double depth = chosen.Queue[lane].IndexOf(fighter.Id);
                stepping = depth == 0 && chosen.Up && LadderLaneOpen(world, chosen, lane);
                target = LadderQueuePlace(chosen, lane, depth, stepping);
            }
            else
            {
                // Holding back: where he is along the wall, a place behind its orders out from it.
                double across = (fighter.Root[0] - chosen.X) * chosen.U[0] + (fighter.Root[1] - chosen.Z) * chosen.U[1];
                double off = LadderStandOff(chosen) + LaddersSpec.Queue.Apart;
                target = new[] { chosen.X + chosen.U[0] * across + chosen.Out[0] * off, chosen.Z + chosen.U[1] * across + chosen.Out[1] * off };
            }
            double apart = JsMath.Hypot(target[0] - fighter.Root[0], target[1] - fighter.Root[1]);
            bool moving = apart > LaddersSpec.Queue.Arrive;
            fighter.GoTo = moving ? new[] { target[0], 0, target[1] } : null;
            fighter.Move = moving ? 1 : 0;
            fighter.Strafe = 0;
            fighter.Running = apart > LaddersSpec.Queue.RunFrom;
            // (His steps go the way he faces, physics.js moveRoot: to his place facing it, and there he turns to the ladder.)
            fighter.FaceAt = moving ? null : new FaceAt { At = new[] { chosen.X, 1, chosen.Z }, Until = world.Time + LaddersSpec.Queue.Face };
            // His shield up while he waits; down to his guard as he steps up to climb.
            string cover = stepping ? null : LadderCover(world, fighter, chosen, works);
            if (queued.Cover != null && fighter.ShieldPose == queued.Cover && cover != queued.Cover) fighter.ShieldPose = null;
            queued.Cover = cover;
            if (cover != null) fighter.ShieldPose = cover;
            return true;
        }

        /// <summary>ladderPushOff (:860): over it goes: the gap closed, the men on it thrown out from the face and falling from where they stood.</summary>
        private static void LadderPushOff(World world, SiegeLadder ladder, List<Fighter> pushers, LadderLoad load)
        {
            List<Fighter> climbers = load.Climbers;
            ladder.Up = false;
            ladder.Push = 0;
            ladder.PushedOff += 1;
            ladder.PushedLoaded += climbers.Count > 0 ? 1 : 0;
            ladder.Thrown += climbers.Count;
            WorksState state = FieldWorks.WorksStateOf(world);
            state.Closed = new List<JsValue>(state.Closed) { JsValue.OfObject(ladder.Piece) };
            state.Version += 1;
            for (int c = 0; c < climbers.Count; c++)
            {
                Fighter fighter = climbers[c];
                SetClimbing(fighter, null);
                // Out from the face (the ladder under him swinging away), his whole body as it is, moving outward.
                double[] hips = Point(fighter.X, P.Pelvis);
                double outward = (hips[0] - ladder.X) * ladder.Out[0] + (hips[2] - ladder.Z) * ladder.Out[1];
                double shift = Js.Max(0, LaddersSpec.ThrownOut - outward);
                double step = Js.Coalesce(world.LastDt, 1.0 / 60);
                for (int index = 0; index < fighter.X.Length / 3; index += 1)
                {
                    fighter.X[index * 3] += ladder.Out[0] * shift;
                    fighter.X[index * 3 + 2] += ladder.Out[1] * shift;
                    fighter.Prev[index * 3] = fighter.X[index * 3] - ladder.Out[0] * LaddersSpec.ThrownSpeed * step;
                    fighter.Prev[index * 3 + 2] = fighter.X[index * 3 + 2] - ladder.Out[1] * LaddersSpec.ThrownSpeed * step;
                }
                fighter.Root = new[] { fighter.Root[0] + ladder.Out[0] * shift, fighter.Root[1] + ladder.Out[1] * shift };
                Fall(world, fighter, "thrown down with the ladder");
            }
            LadderEvent(world);
        }
    }
}
