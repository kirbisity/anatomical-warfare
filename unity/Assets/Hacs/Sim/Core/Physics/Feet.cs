// src/physics.js:4128-5063 (slice C7.3a): the footwork (the feet planted, the steps that catch the stance up, a run's strides, a foot
// come down on a man lying there), the stance on terrain, and jumping. plantFeet (:4130, the section's first function) is taken with it.
// Calls into other slices' code go through RootsFeetPlaceholders until the lead joins them; `point`, `toWorld` and `toLocal` (physics.js
// :2801-2822, C7.1) are copies there. A JS undefined number reads as NaN here (`N`).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>startJump's `hop` (:4672): a hop's own gather (s), its share of his full jump, and its push off the floor ([x, z] m/s, or null).</summary>
    public sealed class JumpHop
    {
        public double Crouch;
        public double Up;
        public double[] Away;
    }

    /// <summary>startJump's `leap` (stepover.js leapOver's, with `over`, the man leapt, by id).</summary>
    public sealed class JumpLeap
    {
        public double Cost;
        public double Up;
        public double Rise;
        public double? Over;
    }

    public static class Feet
    {
        private static double N(double? x) => x ?? double.NaN;

        private static double[] Point(double[] array, int index) => RootsFeetPlaceholders.Point(array, index);

        private static double[] ToWorld(Fighter fighter, double[] local) => RootsFeetPlaceholders.ToWorld(fighter, local);

        private static bool IsLeft(Foot foot) => foot.Index == P.LFoot;

        /// <summary>fighter.jump (null where null or undefined).</summary>
        public static JumpState JumpOf(Fighter fighter) => fighter.Jump;

        /// <summary>fighter.landBruise (:5001) as `{ l, r }` (null where undefined).</summary>
        public static Sided<double> LandBruiseOf(Fighter fighter) => fighter.LandBruise;

        /// <summary>plantFeet(fighter) (:4130): both feet planted where they are, no step, no floor of their own.</summary>
        public static void PlantFeet(Fighter fighter)
        {
            // (A man lying still is planted again every step: his two feet's objects as they are, all of each written over.)
            if (fighter.Feet?.L != null && fighter.Feet.R != null)
            {
                PlantAgain(fighter, fighter.Feet.L, P.LFoot);
                PlantAgain(fighter, fighter.Feet.R, P.RFoot);
                return;
            }
            fighter.Feet = new Sided<Foot>();
            fighter.Feet.L = new Foot { Index = P.LFoot, Planted = Point(fighter.X, P.LFoot), Step = null, Floor = null };
            fighter.Feet.R = new Foot { Index = P.RFoot, Planted = Point(fighter.X, P.RFoot), Step = null, Floor = null };
        }

        // plantFeet's `{ index, planted, step: null, floor: undefined }` in the foot there is.
        private static void PlantAgain(Fighter fighter, Foot foot, int index)
        {
            foot.Index = index;
            double[] planted = foot.NextLanding();
            planted[0] = fighter.X[index * 3];
            planted[1] = fighter.X[index * 3 + 1];
            planted[2] = fighter.X[index * 3 + 2];
            foot.Planted = planted;
            foot.Step = null;
            foot.Floor = null;
            foot.Lifted = null;
            foot.Desired = null;
        }

        /// <summary>WORLD.step as a step's spec (:4155 when not running): no `overlap`, `rest` or `walk`.</summary>
        private static Stride WorldStep(StrideRoom room, Config config)
        {
            CfgWorldStep step = config.World.Step;
            return room.Of(step.Seconds, double.NaN, null, step.Lead, step.Threshold, step.Lift);
        }

        /// <summary>The longest a step that is no stride takes (s): a walking man's swing.</summary>
        private const double SwingMost = 0.38;

        /// <summary>A walking swing's lead: the foot lands half a swing's way ahead of where his stance will have it, and is half a swing's way behind when the other lands.</summary>
        private const double SwungLead = 1.5;
        /// <summary>How far behind his hips a walking swing leaves the foot he stands on at the most, of his leg (thigh and shank).</summary>
        private const double SwingBehind = 0.3;
        /// <summary>The leg (thigh and shank, m) whose swing WORLD.step's times are: a man of 1.70 m. A longer leg swings slower, a shorter quicker, by the root of its length, as a pendulum.</summary>
        private const double SwingLeg = 0.835;

        /// <summary>
        /// A step that is no stride (Unity's own; the motion lane), as long as its way: his leg swings the foot with the same push however far it has to go, so the time goes by the root of the
        /// way (WORLD.step's `seconds` for its `threshold`, the short shift of a foot under a man who stands; a pace of half a metre twice that), and no longer than a walking swing.
        /// Every step took WORLD.step's 0.17 s whatever its way, so a man going at a metre a second in his guard set a foot down six times a second; he sets it down three times now, twice as far.
        /// </summary>
        private static Stride Swung(StrideRoom room, Fighter fighter, Foot foot, Stride spec)
        {
            double ahead = spec.Lead * spec.Seconds;
            double way = JsMath.Hypot(foot.Desired[0] + fighter.RootVelocity[0] * ahead - foot.Planted[0], foot.Desired[2] + fighter.RootVelocity[1] * ahead - foot.Planted[2]);
            if (!(way > spec.Threshold) || System.Environment.GetEnvironmentVariable("HACS_X")?.Contains("swung") == true) return spec;
            double leg = fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;
            // (His own leg's time: two men of one pace and unlike build do not keep step.)
            double seconds = Js.Min(SwingMost, spec.Seconds * JsMath.Sqrt(way / spec.Threshold)) * JsMath.Sqrt(leg / SwingLeg);
            // (Going fast his legs hurry: the foot he stands on is left behind his hips by half a swing's way, and that is no more than his leg lets it be.)
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            if (speed * seconds > 2 * SwingBehind * (fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank)) seconds = Js.Max(spec.Seconds, 2 * SwingBehind * (fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank) / speed);
            // (And it comes down ahead of him by as much as it will be left behind, as a walker's: at WORLD.step's lead a foot lands where his stance was half a swing ago, which a
            // quick shift never shows and a long swing would: both feet trailing him by most of a metre, his hips past his base.)
            double lead = !(SwingMost > spec.Seconds) ? spec.Lead : spec.Lead + (SwungLead - spec.Lead) * Js.Max(0, Js.Min(1, (seconds - spec.Seconds) / (SwingMost - spec.Seconds)));
            return With(room, spec, seconds, lead);
        }

        /// <summary>WORLD.runMode.stairs.step as a run's step (:4154).</summary>
        private static Stride StairStep(StrideRoom room, Config config)
        {
            CfgWorldRunModeStairsStep step = config.World.RunMode.Stairs.Step;
            return room.Of(step.Seconds, step.Overlap, null, step.Lead, step.Threshold, step.Lift);
        }

        private static Stride With(StrideRoom room, Stride spec, double seconds, double lead) =>
            room.Of(seconds, spec.Overlap, spec.Rest, lead, spec.Threshold, spec.Lift, spec.Walk);

        /// <summary>updateFeet(world, fighter, dt) (:4139): feet stay planted while the stance drifts, then step to catch up, one at a time.</summary>
        public static void UpdateFeet(World world, Fighter fighter, double dt)
        {
            Config config = world.Tables.Config;
            // In the stirrups: no steps. On a scaling ladder, its rungs take his feet (physics/ladders.js climbLadder).
            if (fighter.Mount != null || fighter.Climbing != null) return;
            if (fighter.State != FighterStates.Up && fighter.State != FighterStates.Rising)
            {
                PlantFeet(fighter);
                return;
            }
            // Getting up, he stands up off the feet where he put them; he steps once up.
            if (fighter.State == FighterStates.Rising) return;
            // A man lying in his way: seen or not, and what he means to do about it (physics/stepover.js).
            KeepCrossing(world, fighter, dt);
            StrideRoom strides = world.Engine.Physics.Strides;
            strides.Begin();
            bool stair = fighter.RunSlope > config.World.RunMode.Stairs.Slope;
            Stride run = Striding(config, fighter) ? (stair ? StairStep(strides, config) : GaitFns.StrideOf(world, fighter, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]))) : null;
            // ({ ...WORLD.step, ...run }: a run's spec has every key of WORLD.step's, so the spread is the run's own numbers.)
            Stride spec = run != null ? With(strides, run, run.Seconds, run.Lead) : WorldStep(strides, config);
            Sided<Foot> feet = fighter.Feet;
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? feet.L : feet.R;
                // A kicking, kneeing or checking leg is off the floor; when it comes down it is planted where it lands.
                bool lifted = s == 0
                    ? fighter.Intent.LFoot != null || fighter.Intent.LKnee != null || RootsFeetPlaceholders.IntentCheck(fighter)
                    : fighter.Intent.RFoot != null || fighter.Intent.RKnee != null;
                int at = (int)foot.Index;
                if (foot.Lifted == true && !lifted) foot.Planted = new[] { fighter.X[at * 3], fighter.Desired[at][1], fighter.X[at * 3 + 2] };
                foot.Lifted = lifted;
                if (lifted) foot.Step = null;
            }
            // (A walk's next foot goes once both have been down `rest` s since the last landing: the double support. gait.js walkStride.)
            bool resting = run != null && run.Rest.HasValue && world.Time - (fighter.GaitLanded ?? double.NegativeInfinity) < run.Rest.Value;
            bool stepping = resting || SteppingFoot(feet.L, run) || SteppingFoot(feet.R, run);
            Foot worst = null;
            double worstDrift = spec.Threshold;
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? feet.L : feet.R;
                // (The foot's own array, written over: nothing else holds it.)
                double[] desired = foot.Desired ?? (foot.Desired = new double[3]);
                Motors.ToWorldInto(fighter, fighter.Desired[(int)foot.Index], desired);
                double drift = JsMath.Hypot(desired[0] - foot.Planted[0], desired[2] - foot.Planted[2]);
                if (foot.Step == null && drift > worstDrift)
                {
                    worst = foot;
                    worstDrift = drift;
                }
            }
            // Running, a foot left as far behind his hips as his leg reaches (gait.js pushOff) goes now, the other in the air or not.
            bool overReach = worst != null && run != null && !run.Walk && !stair && worst.Lifted != true && RunBehind(world.Engine.Physics.Vec, fighter, worst) > GaitFns.PushOff(config, fighter);
            if (worst != null && (!stepping || overReach))
            {
                // Step to where the stance will be, not where it is: lead the motion. (On a hurt leg he hobbles: limpOf.)
                Stride own = run != null && !stair ? Limped(world, fighter, worst, spec) : run == null ? Swung(strides, fighter, worst, spec) : spec;
                double[] to = LandingOf(config, fighter, worst, own, run != null, 0);
                bool stride = run != null && !stair;
                Step taken = worst.NextStep();
                taken.From = V3Pool.Copy(worst.Planted, worst.StepFrom);
                taken.To = to;
                taken.Seconds = own.Seconds;
                taken.Lift = run != null ? spec.Lift : (double?)null;
                taken.Retarget = stride;
                taken.Early = stride;
                if (stride)
                {
                    taken.Rel = worst.StepRel;
                    taken.Rel[0] = worst.Planted[0] - fighter.Root[0];
                    taken.Rel[1] = worst.Planted[2] - fighter.Root[1];
                }
                worst.Step = taken;
                // Over a man he has seen lying there: the step lifted and lengthened to clear him (stepover.js clearStep).
                StepOverBody(world, fighter, worst.Step, run);
            }
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? feet.L : feet.R;
                if (foot.Step == null) continue;
                foot.Step.T += dt / foot.Step.Seconds;
                if (foot.Step.Retarget)
                {
                    if (foot.Step.T < config.World.RunMode.Settle && run != null)
                    {
                        Stride limped = Limped(world, fighter, foot, spec);
                        foot.Step.To = LandingOf(config, fighter, foot, With(strides, limped, foot.Step.Seconds, limped.Lead), true, foot.Step.T);
                        StepOverBody(world, fighter, foot.Step, run);
                    }
                    else foot.Step.Retarget = false;
                }
                if (foot.Step.T >= 1)
                {
                    // Heard: the foot coming down, where it lands, at the pace he is going.
                    if (RootsFeetPlaceholders.Ear(world))
                        SoundLog.SoundStep(world, fighter, IsLeft(foot) ? "l" : "r", new[] { foot.Step.To[0], fighter.X[(int)foot.Index * 3 + 1], foot.Step.To[2] }, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]));
                    foot.Planted = foot.Step.To;
                    foot.Step = null;
                    fighter.GaitLanded = world.Time;
                    FootDown(world, fighter, foot);
                }
            }
        }

        /// <summary>The some() of :4167: a foot in a step not yet past the run's overlap, or lifted.</summary>
        private static bool SteppingFoot(Foot foot, Stride run) => (foot.Step != null && !(run != null && foot.Step.T >= run.Overlap)) || foot.Lifted == true;

        /// <summary>
        /// The men near him (:4219, :4301): all (null) in a small fight; in a big one the contact grid's list for him (collideCrowd), or false
        /// (JS undefined) where none is listed yet.
        /// </summary>
        private static bool NearOf(World world, Fighter fighter, out List<double> near)
        {
            List<Fighter> fighters = world.Fighters;
            near = null;
            if (fighters.Count <= world.Tables.Config.World.Tiers.Full) return true;
            ContactCache cache = world.ContactCache;
            if (cache == null || cache.Count != fighters.Count) return false;
            if (fighter.Id < 0 || fighter.Id >= cache.Near.Count) return false;
            near = cache.Near[fighter.Id];
            return true;
        }

        /// <summary>keepCrossing(world, fighter, dt) (:4215): what lies in his way and what he means to do about it (stepover.js planCrossing).</summary>
        private static void KeepCrossing(World world, Fighter fighter, double dt)
        {
            if (fighter.Mount != null) return;
            if (!NearOf(world, fighter, out List<double> near) || (near != null && near.Count == 0))
            {
                fighter.Crossing = null;
                fighter.JsSet("crossing");
                fighter.Crossed = null;
                fighter.JsSet("crossed");
                return;
            }
            // (crossingTools :4228: `near`, legsOf = limbShares(fighter).leg, jumpNow, startLeap = startJump with { leap: { ...leap, over: crossing.id } }.)
            // (The source keeps one for the module and sets its `near`; no mutable statics here, so one is made for the call: A2c's CrossingTools.)
            List<int> nearMen = null;
            if (near != null)
            {
                nearMen = world.Engine.Physics.CrossingNear;
                nearMen.Clear();
                for (int i = 0; i < near.Count; i += 1) nearMen.Add((int)near[i]);
            }
            CrossingTools tools = world.Engine.Physics.CrossingTools;
            if (tools == null || tools.World != world) world.Engine.Physics.CrossingTools = tools = new CrossingTools(world);
            tools.Near = nearMen;
            StepOver.PlanCrossing(world, fighter, dt, tools);
        }

        /// <summary>stepOverBody(world, fighter, step, run) (:4231): a step just aimed, by a man who has seen a body in his way, moved off it and lifted over it.</summary>
        private static void StepOverBody(World world, Fighter fighter, Step step, Stride run)
        {
            bool crossingSeen = fighter.Crossing != null && fighter.Crossing.Seen;
            if (!crossingSeen && !(fighter.Crossed != null && fighter.Crossed.Seen)) return;
            Config config = world.Tables.Config;
            Clear clear = RootsFeetPlaceholders.ClearStep(fighter, step.From, step.To, run != null ? JsMath.Hypot(step.To[0] - step.From[0], step.To[2] - step.From[2]) : 0);
            if (clear == null) return;
            // A fighter's quick step is too quick for a step over a body: it takes a walking step's swing, and so is aimed again.
            if (run == null && clear.Seconds > step.Seconds)
            {
                double more = config.World.RunMode.Step.Lead * clear.Seconds - config.World.Step.Lead * step.Seconds;
                step.Seconds = clear.Seconds;
                step.To = new[] { step.To[0] + fighter.RootVelocity[0] * more, step.To[1], step.To[2] + fighter.RootVelocity[1] * more };
                clear = RootsFeetPlaceholders.ClearStep(fighter, step.From, step.To, 0) ?? new Clear { To = step.To, Lift = clear.Lift, From = clear.From, Until = clear.Until, Seconds = clear.Seconds };
            }
            step.To = clear.To;
            // The foot rises over him for as much of the swing as it is above him (`clear`: rawFootTarget), whatever the step's own arc.
            step.Clear = clear;
            // (Counted once a body, for the tools: world.crossings.)
            bool told = crossingSeen ? fighter.Crossing.Told == true : fighter.Crossed.Told == true;
            if (!told)
            {
                if (crossingSeen) fighter.Crossing.Told = true;
                else fighter.Crossed.Told = true;
                if (world.Crossings == null) { world.Crossings = new Crossings { Step = 0, Leap = 0 }; }
                world.Crossings.Step += 1;
            }
        }

        /// <summary>kickLying(world, fighter, under, side) (:4261): a running man's stride meeting a man lying on the floor: a blunt kick to the part.</summary>
        private static void KickLying(World world, Fighter fighter, Underfoot under, string side)
        {
            Config config = world.Tables.Config;
            Fighter lying = under.Fighter;
            double pace = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            if (pace < 1e-3) return;
            double[] way = { fighter.RootVelocity[0] / pace, 0, fighter.RootVelocity[1] / pace };
            double closing = pace * config.World.BodyFooting.Kick.Swing;
            double leg = side == "l" ? fighter.Body.LimbKg.LLeg : fighter.Body.LimbKg.RLeg;
            double part = Contacts.StruckMassOf(lying, under.Key, false);
            (double Reduced, double Impulse, double Energy) crash = Contacts.CrashOf(config, leg, part, closing);
            double hard = Contacts.CrashHardness(config, Arms.ProtectionAt(world.Tables, fighter.Body.Gear, side + "Shank").Blunt);
            SimEvent harm = Contacts.CrashHarm(world, lying, under.Key, crash.Impulse, part, closing, crash.Energy, under.Point, V3.Scale(way, -1), lying.Corner == fighter.Corner ? null : fighter, hard);
            List<double[]> shares;
            if (under.Key == "head") shares = new List<double[]> { new double[] { P.Head, 1 } };
            else
            {
                // (TRUNK_PARTICLES, physics.js:109: pelvis, lHip, rHip, neck, lShoulder, rShoulder.)
                shares = new List<double[]>
                {
                    new double[] { P.Pelvis, 1 }, new double[] { P.LHip, 1 }, new double[] { P.RHip, 1 },
                    new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 1 }, new double[] { P.RShoulder, 1 },
                };
            }
            Contacts.PushCrash(world, new Impulse { Fighter = lying, Shares = shares, Direction = way, ImpulseValue = crash.Impulse, Braced = 0 });
            // The runner checked by the kick: his speed change against what his legs hold.
            double check = crash.Impulse / (config.World.Balance.MassShare * N(fighter.Body.MassKg));
            double limit = config.World.Balance.Speed * Roots.BalanceFooting(world.Tables, fighter);
            var effects = new List<string> { "kicks him in passing" };
            if (harm != null) effects.Add("hurts his " + under.Key);
            if (check > limit)
            {
                fighter.Knock = new double[] { 0, 0, 0 };
                Balance.Fall(world, fighter, "trips over a man underfoot");
                effects.Add("falls");
            }
            else
            {
                fighter.Knock[0] -= way[0] * check;
                fighter.Knock[2] -= way[2] * check;
                if (check > config.World.Stagger.StartAt * limit)
                {
                    fighter.Wobble = RootsFeetPlaceholders.StandWobble(world.Tables, fighter);
                    effects.Add("stumbles");
                }
            }
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "trodden", Attacker = fighter.Id, Defender = lying.Id, Part = under.Key, Impulse = crash.Impulse, Kicked = true, Harmed = harm != null,
                Fell = effects.Contains("falls"), Effects = effects,
            });
        }

        /// <summary>
        /// footDown(world, fighter, foot, landing = false) (:4298): a foot come down on a man on the floor (footing.js): the man under it trodden
        /// on, and his own footing on the body: put over past what his legs hold, stumbling near it.
        /// </summary>
        private static void FootDown(World world, Fighter fighter, Foot foot, bool landing = false)
        {
            if (fighter.Mount != null || fighter.Crawling == true || fighter.Air == true || (fighter.Jump != null && !landing) || fighter.State != FighterStates.Up) return;
            Config config = world.Tables.Config;
            List<Fighter> fighters = world.Fighters;
            if (!NearOf(world, fighter, out List<double> near) || (near != null && near.Count == 0)) return;
            double legLength = fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;
            int index = (int)foot.Index;
            Underfoot under = Footing.PartUnder(world.Tables, world.Memo, fighters, near, foot.Planted[0], foot.Planted[2], fighter.Radius[index], null, legLength, fighter);
            if (under == null) return;
            // Not hurrying, nor broken: he sees a man lying low where he goes and steps over him. Carried in a press, he treads on him.
            CfgWorldBodyFootingStepOver over = config.World.BodyFooting.StepOver;
            bool pressed = Press.Carried(config, fighter);
            double pace = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            if (!pressed && fighter.Panicked != true && under.Fighter.Crawling != true && pace < over.Below && under.Height <= over.Height * legLength) return;
            string side = index == P.LFoot ? "l" : "r";
            Fighter lying = under.Fighter;
            // Going too fast to step over a man lying on the floor (or broken and fleeing): his stride kicks into him (kickLying).
            if (lying.Crawling != true && !(pressed && pace < over.Below))
            {
                KickLying(world, fighter, under, side);
                return;
            }
            double speed = Js.Max(0, -fighter.V[index * 3 + 1]);
            double massKg = N(fighter.Body.MassKg);
            double legKg = side == "l" ? fighter.Body.LimbKg.LLeg : fighter.Body.LimbKg.RLeg;
            Fighter source = lying.Corner == fighter.Corner ? null : fighter;
            double hard = Contacts.CrashHardness(config, Arms.ProtectionAt(world.Tables, fighter.Body.Gear, side + "Shank").Blunt);
            Tread tread = Footing.TreadOn(world, under, legKg + config.World.Trod.LegDrive * massKg, speed, massKg * config.World.Gravity, "knocked flat by a man treading on him", source, hard);
            double[] leg = V3.Normalize(V3.Sub(under.Point, Point(fighter.X, side == "l" ? P.LHip : P.RHip)));
            FootingFound footing = Footing.FootingOn(config, under, leg, new[] { fighter.RootVelocity[0], 0, fighter.RootVelocity[1] }, legLength, massKg, tread.Flattened);
            double limit = config.World.Balance.Speed * Roots.BalanceFooting(world.Tables, fighter);
            var effects = new List<string>();
            if (tread.Flattened) effects.Add("knocked him flat");
            if (tread.Harm != null) effects.Add("hurts his " + under.Key);
            if (footing.Size > limit)
            {
                fighter.Knock = new double[] { 0, 0, 0 };
                Balance.Fall(world, fighter, footing.Slipped ? "slips off a man underfoot" : "loses his footing on a man underfoot");
                effects.Add("falls");
            }
            else
            {
                fighter.Knock[0] += footing.Knock[0];
                fighter.Knock[2] += footing.Knock[2];
                if (footing.Size > config.World.Stagger.StartAt * limit)
                {
                    fighter.Wobble = RootsFeetPlaceholders.StandWobble(world.Tables, fighter);
                    effects.Add("stumbles");
                }
            }
            if (footing.Slipped) effects.Add("his foot slips");
            world.Events.Add(new SimEvent
            {
                Time = world.Time,
                Kind = "trodden",
                Attacker = fighter.Id,
                Defender = lying.Id,
                Part = under.Key,
                Height = footing.Height,
                Speed = speed,
                Impulse = tread.Impulse,
                Knock = footing.Size,
                Slipped = footing.Slipped,
                Flattened = tread.Flattened,
                Harmed = tread.Harm != null,
                Fell = effects.Contains("falls"),
                Effects = effects.Count > 0 ? effects : new List<string> { "steps on a man on the floor" },
            });
        }

        /// <summary>runBehind(fighter, foot) (:4347): how far (m) a foot's planted place is behind where his stance has that foot, along his facing.</summary>
        private static double RunBehind(V3Pool v, Fighter fighter, Foot foot)
        {
            int mark = v.Mark();
            double[] forward = v.YawRotate(1, 0, 0, fighter.Yaw);
            double behind = (foot.Desired[0] - foot.Planted[0]) * forward[0] + (foot.Desired[2] - foot.Planted[2]) * forward[2];
            v.Release(mark);
            return behind;
        }

        /// <summary>striding(fighter) (:4353): in the run's pose, or running (or carried on from a run) faster than a run's pace.</summary>
        internal static bool Striding(Config config, Fighter fighter)
        {
            if (fighter.Crawling == true || fighter.Pin != null || RootsFeetPlaceholders.OnKnees(fighter) || fighter.Rush != null) return false;
            return fighter.RunPose > 0.3 || (fighter.GaitCarry == true && JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) > config.World.Gait.RunFrom);
        }

        /// <summary>limped(fighter, foot, spec) (:4359): a run's step for this foot on a hurt leg: the swing off the bad leg quicker, the step shorter.</summary>
        private static Stride Limped(World world, Fighter fighter, Foot foot, Stride spec)
        {
            if (fighter.LegDamage.L + fighter.LegDamage.R <= 0 && fighter.Stamina > 0) return spec;
            Limp limp = GaitFns.LimpOf(world, fighter, IsLeft(foot) ? "l" : "r");
            if (limp.Seconds >= 1 && limp.Length >= 1) return spec;
            return With(world.Engine.Physics.Strides, spec, spec.Seconds * limp.Seconds, 1 + (spec.Lead - 1) * limp.Length);
        }

        /// <summary>landingOf(fighter, foot, spec, run, done) (:4370): where a foot's step is to land: where the stance will be when it does.</summary>
        private static double[] LandingOf(Config config, Fighter fighter, Foot foot, Stride spec, bool run, double done)
        {
            double time = done == 0 ? spec.Lead * spec.Seconds : spec.Seconds * (1 - done) + (spec.Lead - 1) * spec.Seconds;
            double vx = fighter.RootVelocity[0], vz = fighter.RootVelocity[1];
            if (run && JsValueRead.Truthy(fighter.Turn))
            {
                double half = (-fighter.Turn.Value * time) / 2;
                double chord = Math.Abs(half) > 1e-3 ? JsMath.Sin(half) / half : 1;
                double nx = (vx * JsMath.Cos(half) - vz * JsMath.Sin(half)) * chord;
                double nz = (vx * JsMath.Sin(half) + vz * JsMath.Cos(half)) * chord;
                vx = nx;
                vz = nz;
            }
            double[] to = foot.NextLanding();
            to[0] = foot.Desired[0] + vx * time;
            to[1] = foot.Desired[1];
            to[2] = foot.Desired[2] + vz * time;
            if (run) TurnedStep(config, fighter, foot, to);
            return to;
        }

        /// <summary>turnedStep(fighter, foot, to) (:4391): a step in a turn at a run, the landing moved in place onto the foot's own side and radius.</summary>
        private static void TurnedStep(Config config, Fighter fighter, Foot foot, double[] to)
        {
            CfgWorldRunModeTurn spec = config.World.RunMode.Turn;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double turn = fighter.Turn ?? 0;
            if (Math.Abs(turn) < spec.Full || speed < 0.5) return;
            double H = N(fighter.Body.HeightM);
            double ux = fighter.RootVelocity[0] / speed;
            double uz = fighter.RootVelocity[1] / speed;
            double dx = foot.Desired[0] - fighter.Root[0];
            double dz = foot.Desired[2] - fighter.Root[1];
            double across = -dx * uz + dz * ux;
            double along = dx * ux + dz * uz;
            double side = IsLeft(foot) ? 1 : -1;
            double middle = (fighter.Desired[P.LFoot][2] + fighter.Desired[P.RFoot][2]) / 2;
            double wanted = middle + side * Js.Max(side * (across - middle), spec.Gap * H);
            Foot other = side == 1 ? fighter.Feet.R : fighter.Feet.L;
            double[] there = other.Step != null ? other.Step.To : other.Planted;
            double gone0 = to[0] - foot.Desired[0], gone1 = to[2] - foot.Desired[2];
            double otherAcross = -(there[0] - fighter.Root[0] - gone0) * uz + (there[2] - fighter.Root[1] - gone1) * ux;
            if (side * (wanted - otherAcross) < spec.Gap * H) wanted = otherAcross + side * spec.Gap * H;
            double outBy = Js.Sign(turn) * across;
            double length = along * (1 + (Math.Abs(turn) * outBy) / speed);
            to[0] += (length - along) * ux - (wanted - across) * uz;
            to[2] += (length - along) * uz + (wanted - across) * ux;
        }

        /// <summary>footTarget(fighter, foot) (:4423).</summary>
        public static double[] FootTarget(Config config, Fighter fighter, Foot foot) => OnTheFloor(fighter, RawFootTarget(config, fighter, foot));

        /// <summary>
        /// FootTarget's numbers, in the same order, written into <paramref name="into"/> (three numbers) and the pool's slots, no new array
        /// (its caller marks and releases the pool).
        /// </summary>
        public static void FootTargetInto(V3Pool v, Config config, Fighter fighter, Foot foot, double[] into)
        {
            int index = (int)foot.Index;
            if (foot.Lifted == true) Motors.ToWorldInto(fighter, fighter.Desired[index], into);
            else if (foot.Step == null)
            {
                double @base = foot.Floor == null ? fighter.Desired[index][1] : fighter.Desired[index][1] + foot.Floor.Value;
                into[0] = foot.Planted[0];
                into[1] = @base + HeelRise(config, fighter, foot, @base, v);
                into[2] = foot.Planted[2];
            }
            else
            {
                double t = foot.Step.T;
                double ease = t * t * (3 - 2 * t);
                double[] along = v.Lerp(foot.Step.From, foot.Step.To, ease);
                if (foot.Step.Rel != null)
                {
                    RunSwingFound swing = RunSwing(config, fighter, foot.Step);
                    along[0] = swing.AtX;
                    along[2] = swing.AtZ;
                }
                // On terrain the foot rises to the next tread early (and drops to a lower one late), and clears the edge.
                double arc = JsMath.Sin(Math.PI * (foot.Step.Early ? JsMath.Pow(t, config.World.Gait.HeelUp) : t));
                double lifted = Js.Max((foot.Step.Lift ?? config.World.Step.Lift) * arc, foot.Step.Clear != null ? RootsFeetPlaceholders.ClearHeight(foot.Step.Clear, t) : 0);
                double y = foot.Step.FloorFrom != null ? fighter.Desired[index][1] + lifted + StepHeight(foot.Step, t) : fighter.Desired[index][1] + lifted;
                into[0] = along[0];
                into[1] = y;
                into[2] = along[2];
            }
            // onTheFloor: a foot is never aimed past the edge of the floor.
            Arena arena = fighter.Arena;
            if (arena == null) return;
            double margin = fighter.Radius[P.LFoot] + 0.01;
            double outer = arena.Drop != null && !arena.Drop.Turned ? arena.Drop.At - margin : arena.HalfZ - margin, inner = arena.Drop != null && arena.Drop.Turned ? arena.Drop.At - margin : arena.HalfZ - margin;
            into[0] = Js.Max(-(arena.HalfX - margin), Js.Min(arena.HalfX - margin, into[0]));
            into[2] = Js.Max(-inner, Js.Min(outer, into[2]));
        }

        /// <summary>SwingVelocity's numbers written into <paramref name="into"/> (three numbers); a run's swing still makes its small arrays.</summary>
        public static void SwingVelocityInto(Config config, Fighter fighter, Foot foot, double[] into)
        {
            Step step = foot.Step;
            if (!(step != null && step.Early) || foot.Lifted == true)
            {
                into[0] = 0;
                into[1] = 0;
                into[2] = 0;
                return;
            }
            if (step.Rel != null)
            {
                RunSwingFound swing = RunSwing(config, fighter, step);
                double tt = Js.Min(1, Js.Max(1e-3, step.T));
                double h = config.World.Gait.HeelUp;
                double rise = step.Lift.HasValue && step.Lift.Value != 0 && !double.IsNaN(step.Lift.Value)
                    ? (step.Lift.Value * JsMath.Cos(Math.PI * JsMath.Pow(tt, h)) * Math.PI * h * JsMath.Pow(tt, h - 1)) / step.Seconds
                    : 0;
                into[0] = swing.VelocityX;
                into[1] = rise;
                into[2] = swing.VelocityZ;
                return;
            }
            double t = step.T;
            double rate = (6 * t * (1 - t)) / step.Seconds;
            into[0] = (step.To[0] - step.From[0]) * rate;
            into[1] = 0;
            into[2] = (step.To[2] - step.From[2]) * rate;
        }

        /// <summary>onTheFloor(fighter, target) (:4431): a foot is never aimed past the edge of the floor.</summary>
        private static double[] OnTheFloor(Fighter fighter, double[] target)
        {
            Arena arena = fighter.Arena;
            if (arena == null) return target;
            double margin = fighter.Radius[P.LFoot] + 0.01;
            double outer = arena.Drop != null && !arena.Drop.Turned ? arena.Drop.At - margin : arena.HalfZ - margin, inner = arena.Drop != null && arena.Drop.Turned ? arena.Drop.At - margin : arena.HalfZ - margin;
            return new[] { Js.Max(-(arena.HalfX - margin), Js.Min(arena.HalfX - margin, target[0])), target[1], Js.Max(-inner, Js.Min(outer, target[2])) };
        }

        /// <summary>rawFootTarget(fighter, foot) (:4440).</summary>
        private static double[] RawFootTarget(Config config, Fighter fighter, Foot foot)
        {
            int index = (int)foot.Index;
            if (foot.Lifted == true) return ToWorld(fighter, fighter.Desired[index]);
            if (foot.Step == null)
            {
                double @base = foot.Floor == null ? fighter.Desired[index][1] : fighter.Desired[index][1] + foot.Floor.Value;
                return new[] { foot.Planted[0], @base + HeelRise(config, fighter, foot, @base), foot.Planted[2] };
            }
            double t = foot.Step.T;
            double ease = t * t * (3 - 2 * t);
            double[] along = V3.Lerp(foot.Step.From, foot.Step.To, ease);
            if (foot.Step.Rel != null)
            {
                RunSwingFound swing = RunSwing(config, fighter, foot.Step);
                along[0] = swing.AtX;
                along[2] = swing.AtZ;
            }
            // On terrain the foot rises to the next tread early (and drops to a lower one late), and clears the edge.
            double arc = JsMath.Sin(Math.PI * (foot.Step.Early ? JsMath.Pow(t, config.World.Gait.HeelUp) : t));
            double lifted = Js.Max((foot.Step.Lift ?? config.World.Step.Lift) * arc, foot.Step.Clear != null ? RootsFeetPlaceholders.ClearHeight(foot.Step.Clear, t) : 0);
            if (foot.Step.FloorFrom != null) return new[] { along[0], fighter.Desired[index][1] + lifted + StepHeight(foot.Step, t), along[2] };
            return new[] { along[0], fighter.Desired[index][1] + lifted, along[2] };
        }

        /// <summary>heelRise(fighter, foot, base) (:4468): running, how far a planted foot's ankle rises off the floor as his hips go on past it.</summary>
        private static double HeelRise(Config config, Fighter fighter, Foot foot, double @base, V3Pool v = null)
        {
            if (!(fighter.RunPose > 0) || fighter.State != FighterStates.Up) return 0;
            CfgWorldRunModeHeel spec = config.World.RunMode.Heel;
            int hipIndex = IsLeft(foot) ? P.LHip : P.RHip;
            double[] hip;
            if (v != null)
            {
                // (toWorld's sums, written into a pool slot.)
                hip = v.Take();
                Motors.ToWorldInto(fighter, fighter.Desired[hipIndex], hip);
            }
            else hip = ToWorld(fighter, fighter.Desired[hipIndex]);
            double behind = (hip[0] - foot.Planted[0]) * JsMath.Cos(fighter.Yaw) - (hip[2] - foot.Planted[2]) * JsMath.Sin(fighter.Yaw);
            if (behind <= 0) return 0;
            double reach = spec.Reach * (fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank);
            double flat = JsMath.Hypot(hip[0] - foot.Planted[0], hip[2] - foot.Planted[2]);
            double ankle = hip[1] - JsMath.Sqrt(Js.Max(0, reach * reach - flat * flat));
            return Js.Min(spec.Most * N(fighter.Body.HeightM), Js.Max(0, ankle - @base)) * fighter.RunPose.Value;
        }

        /// <summary>swingVelocity(fighter, foot) (:4487): how fast a run's swinging foot is meant to go; nothing for any other step.</summary>
        public static double[] SwingVelocity(Config config, Fighter fighter, Foot foot)
        {
            Step step = foot.Step;
            if (!(step != null && step.Early) || foot.Lifted == true) return new double[] { 0, 0, 0 };
            if (step.Rel != null)
            {
                RunSwingFound swing = RunSwing(config, fighter, step);
                double tt = Js.Min(1, Js.Max(1e-3, step.T));
                double h = config.World.Gait.HeelUp;
                double rise = step.Lift.HasValue && step.Lift.Value != 0 && !double.IsNaN(step.Lift.Value)
                    ? (step.Lift.Value * JsMath.Cos(Math.PI * JsMath.Pow(tt, h)) * Math.PI * h * JsMath.Pow(tt, h - 1)) / step.Seconds
                    : 0;
                return new[] { swing.VelocityX, rise, swing.VelocityZ };
            }
            double t = step.T;
            double rate = (6 * t * (1 - t)) / step.Seconds;
            return new[] { (step.To[0] - step.From[0]) * rate, 0, (step.To[2] - step.From[2]) * rate };
        }

        /// <summary>runSwing's answer (:4535): where the foot is on the floor's plane ([x, z]) and how fast it goes ([x, z]).</summary>
        private struct RunSwingFound
        {
            public double AtX, AtZ;
            public double VelocityX, VelocityZ;
        }

        /// <summary>runSwing(fighter, step) (:4510): a run's swinging foot on a cubic (Hermite) path in the frame that goes with his stance.</summary>
        private static RunSwingFound RunSwing(Config config, Fighter fighter, Step step)
        {
            CfgWorldRunModeSwing spec = config.World.RunMode.Swing;
            double t = Js.Min(1, step.T);
            double T = step.Seconds;
            double vx = fighter.RootVelocity[0], vz = fighter.RootVelocity[1];
            double root0 = fighter.Root[0], root1 = fighter.Root[1];
            double left = (1 - t) * T;
            double end0 = step.To[0] - (root0 + vx * left), end1 = step.To[2] - (root1 + vz * left);
            double[] start = step.Rel;
            double back0 = -vx * T * spec.Back, back1 = -vz * T * spec.Back;
            double pull0 = -vx * T * spec.Pull, pull1 = -vz * T * spec.Pull;
            double t2 = t * t;
            double t3 = t2 * t;
            double h00 = 2 * t3 - 3 * t2 + 1;
            double h10 = t3 - 2 * t2 + t;
            double h01 = -2 * t3 + 3 * t2;
            double h11 = t3 - t2;
            double d00 = 6 * t2 - 6 * t;
            double d10 = 3 * t2 - 4 * t + 1;
            double d01 = -6 * t2 + 6 * t;
            double d11 = 3 * t2 - 2 * t;
            return new RunSwingFound
            {
                AtX = root0 + h00 * start[0] + h10 * back0 + h01 * end0 + h11 * pull0,
                AtZ = root1 + h00 * start[1] + h10 * back1 + h01 * end1 + h11 * pull1,
                VelocityX = vx + (d00 * start[0] + d10 * back0 + d01 * end0 + d11 * pull0) / T,
                VelocityZ = vz + (d00 * start[1] + d10 * back1 + d01 * end1 + d11 * pull1) / T,
            };
        }

        /// <summary>stepHeight(step, t) (:4539): the floor height under a foot a share `t` of the way through a step onto terrain, and the clearance over the edge.</summary>
        private static double StepHeight(Step step, double t) =>
            StepBase(N(step.FloorFrom), N(step.FloorTo), t) + Js.Max(0, N(step.FloorTo) - N(step.FloorFrom)) * 0.25 * JsMath.Sin(Math.PI * t);

        /// <summary>stepBase(from, to, t) (:4544): the floor height a foot a share `t` through a step from one floor to another has come to.</summary>
        private static double StepBase(double from, double to, double t)
        {
            double change = to - from;
            double early = Js.Min(1, t * 1.7);
            double late = Js.Min(1, Js.Max(0, t * 1.5 - 0.4));
            return from + change * (change > 0 ? early * early * (3 - 2 * early) : late * late * (3 - 2 * late));
        }

        /// <summary>groundStance(fighter, dt) (:4559): on terrain, each step: the floor under each foot, and the height the stance stands at.</summary>
        public static void GroundStance(Config config, Fighter fighter, double dt)
        {
            TerrainData terrain = fighter.Arena.Terrain;
            CfgWorldTerrain spec = config.World.Terrain;
            double lift = fighter.Lift ?? 0;
            int pelvis = P.Pelvis * 3;
            Sided<Foot> feet = fighter.Feet;
            if (!(fighter.State == FighterStates.Up && fighter.Mount == null && fighter.Crawling != true && fighter.Pin == null && !RootsFeetPlaceholders.OnKnees(fighter)))
            {
                fighter.Air = false;
                if (fighter.State != FighterStates.Rising)
                {
                    double under = Terrain.FloorAt(terrain, fighter.X[pelvis], fighter.X[pelvis + 2], fighter.X[pelvis + 1] + spec.StepUp);
                    if (under > double.NegativeInfinity) fighter.Lift = under;
                    // Well clear of the floor (thrown, fallen, knocked off a ledge): falling.
                    fighter.Air = fighter.X[pelvis + 1] - (under > double.NegativeInfinity ? under : double.NegativeInfinity) > spec.Airborne;
                }
                // (feet.l.floor = feet.r.floor = ...: the right's first.)
                double floorNow = fighter.Lift ?? 0;
                feet.R.Floor = floorNow;
                feet.L.Floor = floorNow;
                return;
            }
            double reach = lift - spec.ReachDown;
            double real0 = double.NegativeInfinity, real1 = double.NegativeInfinity;
            double bearing = 0;
            double lowest = double.PositiveInfinity;
            for (int k = 0; k < 2; k += 1)
            {
                Foot foot = k == 0 ? feet.L : feet.R;
                if (foot.Lifted == true) continue;
                // A step just begun is aimed to land on one floor, not astride the edge of two, and no more than a stride up.
                if (foot.Step != null && (foot.Step.FloorFrom == null || foot.Step.Retarget))
                {
                    double[] from = foot.Step.From, to = foot.Step.To;
                    double share = 1;
                    while (share > 0.2 && Terrain.FloorAt(terrain, from[0] + (to[0] - from[0]) * share, from[2] + (to[2] - from[2]) * share, lift + spec.StepUp + 0.6) > lift + spec.Sag + spec.StepUp) share -= 0.2;
                    double[] aim = Terrain.AwayFromEdges(terrain, new[] { from[0] + (to[0] - from[0]) * share, from[2] + (to[2] - from[2]) * share }, lift + spec.StepUp);
                    foot.Step.To = new[] { aim[0], to[1], aim[1] };
                }
                double[] at = foot.Step != null ? foot.Step.To : foot.Planted;
                // (As far above the stance as the aim above allows: the stance is held `sag` under the lower foot's floor.)
                double real = Terrain.FloorAt(terrain, at[0], at[2], lift + spec.Sag + spec.StepUp);
                if (k == 0) real0 = real;
                else real1 = real;
                if (real >= reach)
                {
                    bearing += 1;
                    // The stance rises with the foot, not ahead of it: a foot part way through a step has come that far.
                    lowest = Js.Min(lowest, foot.Step != null ? StepBase(foot.Step.FloorFrom ?? foot.Floor ?? real, real, foot.Step.T) : real);
                }
            }
            double now = lift;
            bool falling = fighter.Air == true && fighter.V[pelvis + 1] < -spec.FallingSpeed;
            fighter.Air = bearing == 0;
            // Coming down fast, he is in the air until a foot is on the floor (not caught by his legs in mid-air).
            if (falling && fighter.Air != true)
            {
                bool touching = false;
                for (int s = 0; s < 2; s += 1)
                {
                    Foot foot = s == 0 ? feet.L : feet.R;
                    int index = (int)foot.Index;
                    double y = fighter.X[index * 3 + 1] - fighter.Radius[index];
                    if (y - Terrain.FloorAt(terrain, fighter.X[index * 3], fighter.X[index * 3 + 2], y + spec.StepUp) < spec.Touching) touching = true;
                }
                fighter.Air = !touching;
            }
            if (fighter.Air == true)
            {
                // Nothing under his feet: the stance goes down with him, the feet hanging under it.
                now = Js.Min(lift, fighter.X[pelvis + 1] - fighter.Desired[P.Pelvis][1]);
                for (int s = 0; s < 2; s += 1)
                {
                    Foot foot = s == 0 ? feet.L : feet.R;
                    if (foot.Step != null) foot.Planted = foot.Step.To;
                    foot.Step = null;
                    int index = (int)foot.Index;
                    if (foot.Lifted != true) foot.Planted = new[] { fighter.X[index * 3], fighter.Desired[index][1], fighter.X[index * 3 + 2] };
                }
            }
            else now = lift + (lowest - spec.Sag - lift) * Js.Min(1, dt * spec.LiftRate);
            fighter.Lift = now;
            for (int k = 0; k < 2; k += 1)
            {
                Foot foot = k == 0 ? feet.L : feet.R;
                if (foot.Lifted == true) continue;
                double real = k == 0 ? real0 : real1;
                double floor = fighter.Air == true ? now - spec.AirReach : real >= reach ? real : now - spec.StepDown;
                if (foot.Step != null)
                {
                    if (foot.Step.FloorFrom == null) foot.Step.FloorFrom = foot.Floor ?? floor;
                    foot.Step.FloorTo = floor;
                }
                else foot.Floor = floor;
            }
        }

        /// <summary>airSpell(world, fighter) (:4638): how long (s) he was in the air in the spell on now, or ended no more than `together` ago; 0 if none.</summary>
        public static double AirSpell(World world, Fighter fighter)
        {
            if (fighter.AirEnd == null || world.Time - fighter.AirEnd.Value > world.Tables.Config.World.Terrain.Fall.Together) return 0;
            return fighter.AirEnd.Value - N(fighter.AirSince);
        }

        /// <summary>trackAir(fighter, time) (:4644): on terrain, when each spell in the air begins and ends.</summary>
        public static void TrackAir(Fighter fighter, double time)
        {
            if (fighter.Air == true)
            {
                if (fighter.AirWas != true)
                {
                    fighter.AirSince = time;
                }
                fighter.AirEnd = time;
            }
            fighter.AirWas = fighter.Air == true;
        }

        // ---- Jumping (physics/jump.js: the body's numbers; WORLD.jump) ----

        /// <summary>jumpNow(world, fighter) (:4655): the jump he could make now, and why he cannot (null if he can).</summary>
        public static JumpTry JumpNow(World world, Fighter fighter)
        {
            // (On a robot dog's back: the robot's jump, physics/mounted.js.)
            if (RootsFeetPlaceholders.RobotMount(fighter)) return RootsFeetPlaceholders.MountJumpNow(world, fighter);
            Config config = world.Tables.Config;
            Shares shares = Motors.LimbShares(world, fighter);
            JumpModel model = Jump.JumpOf(config, fighter, shares.Leg, fighter.MotorScale);
            string blocked = Jump.JumpBlocked(fighter, world.Time);
            if (blocked == null && RootsFeetPlaceholders.LegBroken(world, fighter)) blocked = "hurt";
            if (blocked == null && !model.Can) blocked = "weak";
            // (Anyone but the man played stops at empty: he cannot pay for it. The player can, into his overdraft.)
            if (blocked == null && fighter.Player != true && fighter.Stamina < model.Cost) blocked = "spent";
            return new JumpTry { V = model.V, Height = model.Height, Flight = model.Flight, Force = model.Force, Push = model.Push, Cost = model.Cost, Can = model.Can, Blocked = JsValue.Of(blocked) };
        }

        /// <summary>
        /// startJump(world, fighter, { hop = null, leap = null }) (:4672): he gathers, then goes up at the speed his body gives, carrying the way he
        /// was going; it costs stamina by the work. False if he cannot jump now.
        /// </summary>
        public static bool StartJump(World world, Fighter fighter, JumpHop hop = null, JumpLeap leap = null)
        {
            // On a robot dog's back, the robot jumps (physics/mounted.js mountJump): on the move, a leap the way it is going; standing, straight up.
            Horse robot = RootsFeetPlaceholders.RobotMount(fighter) ? fighter.Mount : null;
            if (robot != null)
            {
                if (fighter.State != FighterStates.Up) return false;
                bool moving = Math.Abs(robot.Speed) > 0.3 || robot.Goal.Speed > 0.3;
                return Mounted.MountJump(world, robot, moving ? "leap" : "up", moving ? robot.Goal.Heading : robot.Yaw);
            }
            Config config = world.Tables.Config;
            JumpTry model = JumpNow(world, fighter);
            if (JsValueRead.Truthy(model.Blocked)) return false;
            double running = Js.Max(config.World.Jump.Crouch.Running, 1 - JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) / config.World.Jump.Crouch.Fast);
            if (leap != null)
            {
                Overdraft.DrawStamina(config, fighter, leap.Cost);
                hop = new JumpHop { Crouch = RootsFeetPlaceholders.StepoverLeapCrouch(), Up = leap.Up, Away = new[] { fighter.RootVelocity[0], fighter.RootVelocity[1] } };
                fighter.Punch = null;
                fighter.JsSet("punch");
                fighter.GuardHeld = false;
            }
            else if (hop == null) Overdraft.DrawStamina(config, fighter, model.Cost);
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.Rush = null;
            fighter.JsSet("rush");
            var jump = new JumpState
            {
                // (Gathered quicker and shallower on the run: a running takeoff has little dip.)
                Phase = "crouch",
                T = 0,
                Model = model,
                Base = fighter.Lift.HasValue ? JsValue.Of(fighter.Lift.Value) : JsValue.Undefined,
                Standing = fighter.Lift ?? 0,
                Depth = config.World.Jump.Crouch.Depth * model.Push * running,
                Crouch = hop != null ? hop.Crouch : config.World.Jump.Crouch.Seconds * running,
                From = fighter.X[P.Pelvis * 3 + 1],
                Apex = double.NegativeInfinity,
                Takeoff = 0,
                Ground = 0,
                Landing = null,
                Bumped = false,
                Away = hop?.Away,
                Up = hop != null ? hop.Up : 1,
                Over = leap != null ? leap.Over : null,
            };
            fighter.Jump = jump;
            if (hop != null) jump.Depth *= hop.Up;
            if (leap != null)
            {
                if (world.Crossings == null) { world.Crossings = new Crossings { Step = 0, Leap = 0 }; }
                world.Crossings.Leap += 1;
            }
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "jump", Fighter = fighter.Id, Height = leap != null ? leap.Rise : model.Height, Leap = leap != null ? leap.Over : (double?)null,
                Effects = new List<string> { "jumps" },
            });
            return true;
        }

        /// <summary>evadeKind(punch) (:4716): how to get out of the blow coming at him, by where it comes.</summary>
        public static string EvadeKind(Tables t, Punch punch)
        {
            MoveSpec spec = punch?.Spec;
            if (spec == null || spec.Kind != "strike") return "aside";
            if (punch.Zone == "legs" || punch.Zone == "shins") return "hop";
            if (spec.Mode == "thrust" || spec.Path == "aim") return "aside";
            bool level = RootsFeetPlaceholders.BlowSide(t, spec) != 0 || spec.Path == "hook";
            if (!level) return "aside";
            return punch.Zone == "head" ? "duck" : "back";
        }

        /// <summary>startEvade(world, fighter) (:4732): step out, a whole-body evasion as the blow coming at him asks.</summary>
        public static bool StartEvade(World world, Fighter fighter)
        {
            if (fighter.State != FighterStates.Up || fighter.Netted != null || fighter.Mount != null || fighter.Jump != null || fighter.Crawling == true || fighter.Committed > 0) return false;
            Config config = world.Tables.Config;
            CfgWorldEvade rule = config.World.Evade;
            Fighter striker = null;
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i += 1)
            {
                Fighter other = fighters[i];
                if (other.Corner != fighter.Corner && other.Punch != null && other.Punch.Target == fighter.Id && !other.Punch.Landed)
                {
                    striker = other;
                    break;
                }
            }
            // Going forward faster than a step can catch, the step out is a dive into a forward roll (physics/diveroll.js).
            if (RootsFeetPlaceholders.WantsDiveRoll(world, fighter, striker)) return RootsFeetPlaceholders.StartDiveRoll(world, fighter, false, striker != null ? "dives under the blow into a roll" : "dives into a roll");
            string kind = EvadeKind(world.Tables, striker?.Punch);
            Shares shares = Motors.LimbShares(world, fighter);
            JumpModel model = Jump.JumpOf(config, fighter, shares.Leg, fighter.MotorScale);
            double cost = rule.CostJumps * model.Cost;
            if (fighter.Player != true && fighter.Stamina < cost) return false;
            // Away from the weapon's side (his left +1), else either way.
            string main = striker != null && striker.Punch != null && striker.Punch.Spec.Path == "blade" ? Arms.BladeFor(striker, striker.Punch.Spec)?.Main : null;
            double across = striker != null ? RootsFeetPlaceholders.ToLocal(fighter, Point(striker.X, (main ?? "r") == "l" ? P.LHand : P.RHand))[2] : 0;
            double side = Math.Abs(across) > 0.05 ? -Js.Sign(across) : world.Rng.Next() < 0.5 ? 1 : -1;
            // A low cut is hopped out of if his legs can (the jump he has now: jumpNow); else stepped back from.
            bool hop = kind == "hop" && !JsValueRead.Truthy(JumpNow(world, fighter).Blocked);
            Overdraft.DrawStamina(config, fighter, cost);
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.GuardHeld = false;
            fighter.Defence = new Defence
            {
                Name = "evade", Kind = kind == "hop" && !hop ? "back" : kind, T = 0, Seconds = rule.Seconds.Num(kind) ?? rule.Seconds.Aside, Side = side, From = striker?.Id, Cover = null,
            };
            if (hop)
            {
                double[] away = V3.Add(Yaw.Rotate(new[] { -rule.Hop.Back, 0, 0 }, fighter.Yaw), Yaw.Rotate(new[] { 0, 0, side * rule.Hop.Aside }, fighter.Yaw));
                fighter.Defence = null;
                fighter.JsSet("defence");
                StartJump(world, fighter, new JumpHop { Crouch = rule.Hop.Crouch, Up = rule.Hop.Up, Away = new[] { away[0], away[2] } });
            }
            // physics.js:4757 `{ time, kind: 'evade', fighter, how: kind, from: striker?.id ?? null, effects }` (the census' since B1b-2's evade
            // fights: `how`, and `from` a JsValue, a shot's point or this id or null).
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "evade", Fighter = fighter.Id, How = kind, From = striker != null ? JsValue.Of(striker.Id) : JsValue.Null, Effects = new List<string> { "steps out (" + kind + ")" } });
            return true;
        }

        /// <summary>floorBelow(fighter, x, y, z) (:4762): the floor under a foot (or any part) at (x, z), a stride above y.</summary>
        private static double FloorBelow(Config config, MemoTables memo, Fighter fighter, double x, double y, double z)
        {
            TerrainData terrain = fighter.Arena.Terrain;
            if (terrain != null) return Terrain.FloorAt(terrain, x, z, y + config.World.Terrain.StepUp);
            return GroundContact.FloorUnder(config, fighter.Arena, z, 0, 0, memo);
        }

        /// <summary>healLandBruise(fighter, dt) (:4769): a landing's bruise heals at WORLD.jump.land.heal (leg damage per s).</summary>
        public static void HealLandBruise(Config config, Fighter fighter, double dt)
        {
            Sided<double> bruise = LandBruiseOf(fighter);
            double left = 0;
            for (int s = 0; s < 2; s += 1)
            {
                double heal = Js.Min(s == 0 ? bruise.L : bruise.R, config.World.Jump.Land.Heal * dt);
                if (s == 0)
                {
                    bruise.L -= heal;
                    fighter.LegDamage.L = Js.Max(0, fighter.LegDamage.L - heal);
                    left += bruise.L;
                }
                else
                {
                    bruise.R -= heal;
                    fighter.LegDamage.R = Js.Max(0, fighter.LegDamage.R - heal);
                    left += bruise.R;
                }
            }
            if (left <= 0) { fighter.LandBruise = null; fighter.JsSetUndefined("landBruise"); }
        }

        /// <summary>endJump(fighter) (:4782): a jump's end: the stance his again, the flight over.</summary>
        private static void EndJump(Fighter fighter)
        {
            JumpState jump = JumpOf(fighter);
            if (jump == null) return;
            fighter.Jump = null;
            fighter.JsSet("jump");
            fighter.Air = false;
            if (fighter.Arena.Terrain != null) return;
            fighter.Lift = JsValueRead.Number(jump.Base);
            fighter.Feet.L.Floor = null;
            fighter.Feet.R.Floor = null;
        }

        private static double JumpLegLength(Fighter fighter) => fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;

        /// <summary>jumpStance(world, fighter, dt) (:4793): each step of a jump: the crouch, the flight, and the landing's dip.</summary>
        public static void JumpStance(World world, Fighter fighter, double dt)
        {
            JumpState jump = JumpOf(fighter);
            // Knocked down, mounted or on his knees in the meantime: the jump is over (a man falling is the floor's).
            if (fighter.State != FighterStates.Up || fighter.Mount != null || fighter.Crawling == true)
            {
                EndJump(fighter);
                return;
            }
            Config config = world.Tables.Config;
            CfgWorldJump spec = config.World.Jump;
            int pelvis = P.Pelvis * 3;
            jump.T += dt;
            if (jump.Phase == "crouch")
            {
                double share = Js.Min(1, jump.T / jump.Crouch);
                fighter.Lift = jump.Standing - jump.Depth * share * share * (3 - 2 * share);
                // (Run off the edge while gathering: he goes from the last foot down, not on over the drop.)
                if (share >= 1 || OverTheDrop(config, world.Memo, fighter, jump.Standing)) Launch(world, fighter);
                return;
            }
            Sided<Foot> feet = fighter.Feet;
            if (jump.Phase == "air")
            {
                fighter.Air = true;
                double y = fighter.X[pelvis + 1];
                double vy = fighter.V[pelvis + 1];
                jump.Apex = Js.Max(jump.Apex, y);
                bool leaping = jump.Over != null;
                double tuck = (leaping ? RootsFeetPlaceholders.StepoverLeapTuck() : spec.Tuck) * JumpLegLength(fighter) * Js.Max(0, Js.Min(1, 1 + vy / (0.35 * Js.Max(0.5, jump.Model.V))));
                // (Over a body, one leg leads and the other trails, widest at the top of the flight, together again as he comes down.)
                double split = leaping ? RootsFeetPlaceholders.StepoverLeapSplit() * JumpLegLength(fighter) * Js.Max(0, Js.Min(1, 1 - Math.Abs(vy) / Js.Max(0.5, jump.Model.V * jump.Up))) : 0;
                double pace = split != 0 && !double.IsNaN(split) ? JsMath.Hypot(fighter.V[pelvis], fighter.V[pelvis + 2]) : 0;
                fighter.Lift = y - fighter.Desired[P.Pelvis][1] + tuck;
                double[] turned = Yaw.Rotate(fighter.Desired[P.Pelvis], fighter.Yaw);
                fighter.Root[0] = fighter.X[pelvis] - turned[0];
                fighter.Root[1] = fighter.X[pelvis + 2] - turned[2];
                fighter.RootVelocity[0] = fighter.V[pelvis];
                fighter.RootVelocity[1] = fighter.V[pelvis + 2];
                for (int s = 0; s < 2; s += 1)
                {
                    Foot foot = s == 0 ? feet.L : feet.R;
                    if (foot.Step != null) foot.Planted = foot.Step.To;
                    foot.Step = null;
                    if (foot.Lifted != true)
                    {
                        int index = (int)foot.Index;
                        double[] under = ToWorld(fighter, fighter.Desired[index]);
                        foot.Planted = new[] { under[0], fighter.Desired[index][1], under[2] };
                        if (pace > 0.3)
                        {
                            double lead = IsLeft(foot) ? 1 : -1;
                            foot.Planted[0] += (lead * split * fighter.V[pelvis]) / pace;
                            foot.Planted[2] += (lead * split * fighter.V[pelvis + 2]) / pace;
                        }
                    }
                    foot.Floor = fighter.Lift;
                }
                // Come to rest across a ledge on his hips or his belly, his feet hanging under its edge: the jump fell short.
                if (jump.T > 0.15 && Math.Abs(vy) < 0.05)
                {
                    double hips = FloorBelow(config, world.Memo, fighter, fighter.X[pelvis], y - fighter.Radius[P.Pelvis], fighter.X[pelvis + 2]);
                    if (y - fighter.Radius[P.Pelvis] - hips < 0.03)
                    {
                        EndJump(fighter);
                        fighter.Knock = new double[] { 0, 0, 0 };
                        double[] back = Yaw.Rotate(new[] { -spec.SlideBack, 0, 0 }, fighter.Yaw);
                        for (int index = 0; index < fighter.V.Length; index += 3)
                        {
                            fighter.V[index] += back[0];
                            fighter.V[index + 2] += back[2];
                        }
                        Balance.Fall(world, fighter, "falls short of the ledge");
                        return;
                    }
                }
                // Headroom: rising into a ceiling, his head stops there and so does he.
                TerrainData terrain = fighter.Arena.Terrain;
                if (terrain != null && terrain.Ceilings && vy > 0)
                {
                    int head = P.Head * 3;
                    double radius = fighter.Radius[P.Head];
                    double ceiling = Terrain.CeilingAt(terrain, fighter.X[head], fighter.X[head + 2], fighter.X[head + 1] - radius);
                    if (fighter.X[head + 1] + radius >= ceiling - 0.03)
                    {
                        for (int index = 1; index < fighter.V.Length; index += 3) fighter.V[index] = Js.Min(0, fighter.V[index]);
                        if (!jump.Bumped)
                            world.Events.Add(new SimEvent { Time = world.Time, Kind = "impact", Fighter = fighter.Id, Target = JsValue.Of("head"), Speed = vy, Effects = new List<string> { "head against the ceiling" } });
                        jump.Bumped = true;
                    }
                }
                // Coming down (or come to rest on a ledge): the first foot on a floor is the landing. (A flight cannot last: 3 s is down.)
                if ((vy < 0.2 && jump.T > 0.1) || jump.T > 3)
                {
                    double floor = double.NegativeInfinity;
                    bool touched = false;
                    for (int s = 0; s < 2; s += 1)
                    {
                        Foot foot = s == 0 ? feet.L : feet.R;
                        int at = (int)foot.Index * 3;
                        double bottom = fighter.X[at + 1] - fighter.Radius[(int)foot.Index];
                        double under = FloorBelow(config, world.Memo, fighter, fighter.X[at], bottom, fighter.X[at + 2]);
                        floor = Js.Max(floor, under);
                        // (A step ahead at the speed he falls: met the step before, not a step into the floor at full speed.)
                        if (bottom - under < config.World.Terrain.Touching + 0.02 + Js.Max(0, -fighter.V[at + 1]) * dt) touched = true;
                    }
                    // (Or the hips are down to standing height over that floor: the legs, reaching down, are on it.)
                    if (y - floor <= fighter.Desired[P.Pelvis][1] - config.World.Terrain.Sag || jump.T > 3) touched = true;
                    if (touched) LandJump(world, fighter, -vy, floor);
                }
                return;
            }
            // The landing: the knees give and come back.
            JumpLanding landing = jump.Landing;
            double landShare = Js.Min(1, jump.T / landing.Seconds);
            double dip = landing.Dip * (landShare < 0.3 ? JsMath.Sin((landShare / 0.3) * Math.PI * 0.5) : 0.5 + 0.5 * JsMath.Cos(((landShare - 0.3) / 0.7) * Math.PI));
            fighter.Lift = jump.Ground - dip;
            if (landShare >= 1)
            {
                fighter.Lift = fighter.Arena.Terrain != null ? jump.Ground : JsValueRead.Number(jump.Base);
                EndJump(fighter);
            }
        }

        /// <summary>overTheDrop(fighter, standing) (:4903): whether both feet are over a floor well under the one he gathered on.</summary>
        private static bool OverTheDrop(Config config, MemoTables memo, Fighter fighter, double standing)
        {
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? fighter.Feet.L : fighter.Feet.R;
                int at = (int)foot.Index * 3;
                if (FloorBelow(config, memo, fighter, fighter.X[at], fighter.X[at + 1] - fighter.Radius[(int)foot.Index], fighter.X[at + 2]) > standing - config.World.Terrain.ReachDown) return false;
            }
            return true;
        }

        /// <summary>launch(world, fighter) (:4912): off the floor: every part given the takeoff speed.</summary>
        private static void Launch(World world, Fighter fighter)
        {
            JumpState jump = JumpOf(fighter);
            Config config = world.Tables.Config;
            CfgWorldJump spec = config.World.Jump;
            int pelvis = P.Pelvis * 3;
            double standingY = jump.Standing + fighter.Desired[P.Pelvis][1];
            double below = Js.Max(0, standingY - fighter.X[pelvis + 1]);
            double up = JsMath.Sqrt(JsMath.Pow(jump.Model.V * jump.Up, 2) + 2 * config.World.Gravity * below);
            // A hop out of a blow (startEvade) is pushed away off the floor as much as up.
            if (jump.Away != null)
            {
                fighter.RootVelocity[0] = jump.Away[0];
                fighter.RootVelocity[1] = jump.Away[1];
                for (int index = 0; index < fighter.V.Length; index += 3)
                {
                    fighter.V[index] = jump.Away[0];
                    fighter.V[index + 1] = up;
                    fighter.V[index + 2] = jump.Away[1];
                }
                jump.Phase = "air";
                jump.T = 0;
                jump.Takeoff = world.Time;
                fighter.Air = true;
                return;
            }
            // Moving, the jump goes along his way.
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double along0 = speed > 0.3 ? fighter.RootVelocity[0] / speed : 0, along1 = speed > 0.3 ? fighter.RootVelocity[1] / speed : 0;
            double push = spec.Forward * jump.Model.V;
            fighter.RootVelocity[0] += along0 * push;
            fighter.RootVelocity[1] += along1 * push;
            for (int index = 0; index < fighter.V.Length; index += 3)
            {
                fighter.V[index] += along0 * push;
                fighter.V[index + 1] = up;
                fighter.V[index + 2] += along1 * push;
            }
            jump.Phase = "air";
            jump.T = 0;
            jump.Takeoff = world.Time;
            fighter.Air = true;
        }

        /// <summary>landJump(world, fighter, speed, floor) (:4957): down on his feet at `speed` m/s onto the floor at `floor`: his legs take it.</summary>
        private static void LandJump(World world, Fighter fighter, double speed, double floor)
        {
            JumpState jump = JumpOf(fighter);
            Config config = world.Tables.Config;
            Shares shares = Motors.LimbShares(world, fighter);
            JumpLandingResult landing = Jump.JumpLanding(config, fighter, speed, shares.Leg, fighter.MotorScale);
            if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundDown(world, fighter, "land", SoundLog.ParticleAt(fighter, P.LFoot), speed);
            jump.Phase = "land";
            jump.T = 0;
            jump.Landing = new JumpLanding
            {
                Speed = landing.Speed, Force = landing.Force, KN = landing.KN, Ratio = landing.Ratio, Dip = landing.Dip, Seconds = landing.Seconds, Buckle = landing.Buckle,
                Stumble = landing.Stumble, Fall = landing.Fall, LegDamage = landing.LegDamage, Bruise = landing.Bruise, Fracture = landing.Fracture, FractureFrom = landing.FractureFrom,
                Trunk = landing.Trunk, Stamina = landing.Stamina, Recover = landing.Recover,
            };
            fighter.Air = false;
            TerrainData terrain = fighter.Arena.Terrain;
            jump.Ground = terrain != null ? floor - config.World.Terrain.Sag : 0;
            double hips0 = fighter.X[P.Pelvis * 3], hips1 = fighter.X[P.Pelvis * 3 + 2];
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? fighter.Feet.L : fighter.Feet.R;
                if (foot.Lifted == true) continue;
                int index = (int)foot.Index;
                int at = index * 3;
                foot.Planted = new[] { fighter.X[at], fighter.Desired[index][1], fighter.X[at + 2] };
                foot.Floor = terrain != null ? FloorBelow(config, world.Memo, fighter, fighter.X[at], fighter.X[at + 1] - fighter.Radius[index], fighter.X[at + 2]) : (double?)null;
                // Come down with one foot on a ledge and the other over the floor below: that foot is brought in onto the ledge.
                if (terrain != null && foot.Floor < floor - 0.04)
                {
                    double toward0 = hips0 - fighter.X[at], toward1 = hips1 - fighter.X[at + 2];
                    double reach = JsMath.Hypot(toward0, toward1);
                    if (reach == 0 || double.IsNaN(reach)) reach = 1;
                    for (double along = 0.05; along <= 0.6; along += 0.05)
                    {
                        double[] place = { fighter.X[at] + (toward0 / reach) * along, fighter.X[at + 2] + (toward1 / reach) * along };
                        if (Math.Abs(Terrain.FloorAt(terrain, place[0], place[1], floor + config.World.Terrain.StepUp) - floor) > 0.04) continue;
                        Terrain.AwayFromEdges(terrain, place, floor + config.World.Terrain.StepUp, 0.08);
                        foot.Planted = new[] { place[0], fighter.Desired[index][1], place[1] };
                        foot.Floor = floor;
                        break;
                    }
                }
            }
            // Come down on a ledge near its edge: the stance is brought on over it (along his way).
            if (terrain != null) SettleOnLedge(config, fighter, terrain, floor);
            // (A leap over a man is a long stride: he can bound again once his legs are back under him, the dip over.)
            fighter.JumpReadyAt = world.Time + landing.Seconds + (jump.Over != null ? 0 : landing.Recover);
            fighter.JumpLandedAt = world.Time;
            // His legs take the fall: the body's way down is stopped by them (the dip is the stance's), not by the floor.
            for (int index = 1; index < fighter.V.Length; index += 3) fighter.V[index] = Js.Max(0, fighter.V[index]);
            if (landing.Stamina > 0) Overdraft.DrawStamina(config, fighter, landing.Stamina);
            var effects = new List<string> { landing.Fall ? "lands hard and goes over" : landing.Stumble ? "stumbles as he lands" : landing.Buckle ? "knees buckle" : "lands lightly" };
            if (landing.Bruise > 0)
            {
                // A bruise, healing (updateTimers): his legs a little weaker for some seconds.
                Sided<double> bruise = LandBruiseOf(fighter);
                if (bruise == null)
                {
                    bruise = new Sided<double> { L = 0, R = 0 };
                    fighter.LandBruise = bruise;
                }
                fighter.LegDamage.L += landing.Bruise;
                bruise.L += landing.Bruise;
                fighter.LegDamage.R += landing.Bruise;
                bruise.R += landing.Bruise;
                effects.Add("legs jarred by the landing");
            }
            if (landing.Fracture > 0 && world.Rng.Next() < landing.Fracture)
            {
                string side = world.Rng.Next() < 0.5 ? "l" : "r";
                if (side == "l") fighter.LegDamage.L += landing.LegDamage - landing.Bruise;
                else fighter.LegDamage.R += landing.LegDamage - landing.Bruise;
                effects.Add("a leg broken by the landing");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "land", Fighter = fighter.Id, Speed = speed, Ratio = landing.Ratio, Height = jump.Apex - jump.From, Effects = effects });
                Solver.BreakJoint(world, fighter, side + "Knee");
                EndJump(fighter);
                return;
            }
            if (landing.Trunk > 0) RootsFeetPlaceholders.AddDamage(world.Tables, fighter, "trunk", landing.Trunk, false);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "land", Fighter = fighter.Id, Speed = speed, Ratio = landing.Ratio, Height = jump.Apex - jump.From, Effects = effects });
            if (landing.Fall)
            {
                EndJump(fighter);
                fighter.Knock = new double[] { 0, 0, 0 };
                // Coming down going forward faster than his feet can catch, and pressing on, he rolls it out instead (physics/diveroll.js).
                if (RootsFeetPlaceholders.WantsDiveRoll(world, fighter, null)) RootsFeetPlaceholders.StartDiveRoll(world, fighter, true, "lands and rolls it out");
                else Balance.Fall(world, fighter, "lands hard");
                return;
            }
            if (landing.Stumble) fighter.Wobble = RootsFeetPlaceholders.StandWobble(world.Tables, fighter);
            // A leap over a man that came down short, or on the next man: the foot's footing on him, as any step's (footDown).
            if (jump.Over != null)
                for (int s = 0; s < 2; s += 1)
                {
                    Foot foot = s == 0 ? fighter.Feet.L : fighter.Feet.R;
                    if (fighter.State == FighterStates.Up && foot.Lifted != true) FootDown(world, fighter, foot, true);
                }
        }

        /// <summary>
        /// settleOnLedge(fighter, terrain, floor) (:5037): after a landing on terrain, the root moved on along his way by as little as puts it and
        /// both feet's places on the landing floor, at most WORLD.jump.settle m; the feet planted there.
        /// </summary>
        private static void SettleOnLedge(Config config, Fighter fighter, TerrainData terrain, double floor)
        {
            double stepUp = config.World.Terrain.StepUp;
            if (AllOnIt(fighter, terrain, floor, stepUp, 0, 0)) return;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double way0 = speed > 0.2 ? fighter.RootVelocity[0] / speed : JsMath.Cos(fighter.Yaw);
            double way1 = speed > 0.2 ? fighter.RootVelocity[1] / speed : -JsMath.Sin(fighter.Yaw);
            for (double along = 0.05; along <= config.World.Jump.Settle + 1e-9; along += 0.05)
            {
                double dx = way0 * along;
                double dz = way1 * along;
                if (!AllOnIt(fighter, terrain, floor, stepUp, dx, dz)) continue;
                fighter.Root[0] += dx;
                fighter.Root[1] += dz;
                for (int s = 0; s < 2; s += 1)
                {
                    Foot foot = s == 0 ? fighter.Feet.L : fighter.Feet.R;
                    if (foot.Lifted == true) continue;
                    int index = (int)foot.Index;
                    double[] at = ToWorld(fighter, fighter.Desired[index]);
                    foot.Step = null;
                    foot.Planted = new[] { at[0], fighter.Desired[index][1], at[2] };
                    foot.Floor = floor;
                }
                return;
            }
        }

        /// <summary>`places(dx, dz).every(([x, z]) => onIt(x, z))` (:5039-5044): the root and both feet's places in his stance, moved by (dx, dz), on the floor.</summary>
        private static bool AllOnIt(Fighter fighter, TerrainData terrain, double floor, double stepUp, double dx, double dz)
        {
            double[] l = ToWorld(fighter, fighter.Desired[(int)fighter.Feet.L.Index]);
            double[] r = ToWorld(fighter, fighter.Desired[(int)fighter.Feet.R.Index]);
            return OnIt(terrain, floor, stepUp, fighter.Root[0] + dx, fighter.Root[1] + dz) && OnIt(terrain, floor, stepUp, l[0] + dx, l[2] + dz) && OnIt(terrain, floor, stepUp, r[0] + dx, r[2] + dz);
        }

        private static bool OnIt(TerrainData terrain, double floor, double stepUp, double x, double z) => Math.Abs(Terrain.FloorAt(terrain, x, z, floor + stepUp) - floor) <= 0.04;
    }
}
