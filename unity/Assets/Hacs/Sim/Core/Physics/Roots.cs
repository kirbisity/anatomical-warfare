// src/physics.js:5429-5876 (slice C7.3a): the stance's root, moved each step (moveRoot: the turn to face, the footwork's inertia, a run,
// a walk, a charge, a sidestep, the slope, the pen, the press, the shove that carries the stance), and its helpers. Also the step's
// Prelude phase (:5086-5118), whose per-man stages are moveRoot, updateTimers (Timers.cs), updateIntent (C7.3b's) and updateFeet
// (Feet.cs). Calls into other slices' code go through RootsFeetPlaceholders until the lead joins them.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Roots
    {
        // physics.js:5691 PEN_LOOK, :5692 PEN_BACK: PenLook, PenBack, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>
        /// The Prelude phase (physics.js:5086-5118): per man, the time out, the bleeding of a man gone, the horse's goal, the brace, his root,
        /// his timers (on the pose's beat with the table on), then his intent, his feet, a jump's stance and the stance on terrain.
        /// </summary>
        public static void Prelude(World world, double dt)
        {
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i += 1)
            {
                Fighter fighter = fighters[i];
                if (fighter.State == FighterStates.Out) fighter.OutFor = (fighter.OutFor ?? 0) + dt;
                if (Solver.Gone(world.Tables, fighter))
                {
                    // (Left lying, he bleeds on.)
                    if (fighter.Dormant != true) Timers.BleedOn(world, fighter, dt);
                    continue;
                }
                if (fighter.Mount != null) Mounted.GoalFromFootwork(world, fighter, dt);
                // Set for horse, or getting into it or out of it (physics/setpoint.js).
                if (fighter.Brace != null) RootsFeetPlaceholders.StepBrace(world, fighter, dt);
                // (lane pace: a far pose's root moved on its own beat, for the time since; at level 0, and anyone else, every step)
                if (!PacedRoot(world, fighter, i, dt)) MoveRoot(world, fighter, dt);
                // With the table on, a pose on foot has his timers run on his own beat, for the time since (TABLE_DUEL poseBeat).
                double owed = (fighter.PoseOwed ?? 0) + dt;
                if (TableDuelFns.TableOn(world) && world.Tables.Config.TableDuel.PoseBeat && fighter.Detail == FighterDetails.Proxy && fighter.Mount == null)
                {
                    fighter.PoseOwed = owed;
                    // physics.js:5102, the key's first write (it joins Object.keys here)
                    if (!RootsFeetPlaceholders.ProxyBeat(world, fighter)) continue;
                }
                // (His first step's write is a new key, before chooseDetail's poseFar, physics.js:5119.)
                fighter.PoseOwed = 0;
                // physics.js:5105
                Timers.UpdateTimers(world, fighter, owed);
                // A pose (a proxy) is worked out on its own beat, every WORLD.tiers.proxyEvery steps, for that long.
                if (fighter.Detail == FighterDetails.Proxy && !RootsFeetPlaceholders.ProxyBeat(world, fighter)) continue;
                double span = fighter.Detail == FighterDetails.Proxy ? dt * RootsFeetPlaceholders.ProxyEveryOf(world, fighter) : dt;
                RootsFeetPlaceholders.UpdateIntent(world, fighter, span);
                Feet.UpdateFeet(world, fighter, span);
                // A jump under way holds the stance itself (crouch, flight, landing); otherwise, on terrain, the floor does.
                if (fighter.Jump != null) Feet.JumpStance(world, fighter, span);
                if (fighter.Arena.Terrain != null)
                {
                    if (fighter.Jump == null && fighter.Climbing == null) Feet.GroundStance(world.Tables.Config, fighter, span);
                    Feet.TrackAir(fighter, world.Time);
                }
            }
        }

        /// <summary>
        /// (lane pace) With the battle paced, a pose on foot the player does not perceive (a ghost, a far pose) has his root moved every
        /// PaceNow.RootEvery steps (spread by his id), for the time owed since; the time is kept by his index. True: done here (moved or owed).
        /// Anyone else, or level 0, false: his root moved this step as ever, with any time still owed added.
        /// </summary>
        private static bool PacedRoot(World world, Fighter fighter, int index, double dt)
        {
            PaceNow pace = world.Engine.Pace;
            if (pace.Level == 0) return false;
            if (pace.RootOwed.Length < world.Fighters.Count) System.Array.Resize(ref pace.RootOwed, world.Fighters.Count);
            double owed = pace.RootOwed[index];
            bool far = pace.RootEvery > 1 && fighter.Detail == FighterDetails.Proxy && fighter.Mount == null && fighter.Brace == null && (fighter.Ghost == true || fighter.PoseFar == true);
            if (far && (N(world.Steps) + fighter.Id) % pace.RootEvery != 0)
            {
                pace.RootOwed[index] = owed + dt;
                return true;
            }
            pace.RootOwed[index] = 0;
            MoveRoot(world, fighter, owed + dt);
            return true;
        }

        /// <summary>The legs' share of the footwork (:5491-5492, :5794-5795): leg strength for his weight, his joints.</summary>
        private static double LegsOf(CfgWorld w, Fighter fighter)
        {
            double legRatio = fighter.Body.MotorForce[P.Pelvis] / (N(fighter.Body.MassKg) * w.Gravity);
            return Js.Max(0.5, Js.Min(1.3, legRatio / w.LegStrengthTypical)) * (w.JointFootwork + (1 - w.JointFootwork) * (fighter.Body.Joints ?? 1));
        }

        /// <summary>moveRoot(world, fighter, dt) (:5429): the stance turned to face, driven and carried, and kept on the floor.</summary>
        public static void MoveRoot(World world, Fighter fighter, double dt)
        {
            // (His pelvis, his forward and his left are slots of the world's vector pool, given back when he is done: none is kept.)
            V3Pool vec = world.Engine.Physics.Vec;
            int mark = vec.Mark();
            MoveRootWith(world, fighter, dt, vec);
            vec.Release(mark);
        }

        private static void MoveRootWith(World world, Fighter fighter, double dt, V3Pool vec)
        {
            Config config = world.Tables.Config;
            CfgWorld w = config.World;
            Fighter opponent = Arms.OpponentFor(world, fighter);
            if (fighter.Mount != null)
            {
                // In the saddle: the horse carries him (seatRider); he turns his shoulders to his man or his mark.
                double[] faced = fighter.FaceAt != null && world.Time < fighter.FaceAt.Until ? fighter.FaceAt.At : null;
                Mounted.RiderFacing(world, fighter, fighter.Punch?.At ?? faced ?? (opponent != null ? Arms.AimPoint(world.Tables, world.Memo, opponent, "body") : null), dt);
                return;
            }
            if (fighter.State != FighterStates.Up)
            {
                // (At rest already, as he is every step but his first down: the array he has.)
                double[] still = fighter.RootVelocity;
                if (still != null && still.Length == 2 && still[0] == 0 && still[1] == 0) still[0] = still[1] = 0;
                else fighter.RootVelocity = new double[] { 0, 0 };
                return;
            }
            // On a scaling ladder: it carries his stance, up its rungs at a climb's pace (physics/ladders.js).
            if (fighter.Climbing != null && RootsFeetPlaceholders.ClimbLadder(world, fighter, dt)) return;
            // A place he means to strike (faceAt, for a moment) first; then where he is going; then his man.
            double[] facing = fighter.FaceAt != null && world.Time < fighter.FaceAt.Until ? fighter.FaceAt.At : null;
            double[] facePoint = facing ?? fighter.GoTo ?? (opponent != null && fighter.FaceFoe != false ? vec.Point(opponent.X, P.Pelvis) : null);
            // Among buildings, a man going for his man or a place he cannot walk to straight makes for the corner or the gate on the way round.
            if (facing == null && facePoint != null && fighter.Player != true && (fighter.Move > 0 || fighter.Running == true) && world.Arena.Terrain != null && !RootsFeetPlaceholders.Stage(world))
                facePoint = RootsFeetPlaceholders.WayOnFoot(world, fighter, facePoint, fighter.GoTo != null ? null : opponent) ?? facePoint;
            // (How far round he has yet to turn to face it, rad: a runner slows for a turn he has begun, below.)
            double toTurn = 0;
            if (facePoint != null)
            {
                double[] from = vec.Point(fighter.X, P.Pelvis);
                double[] to = facePoint;
                // (A weapon art that turns the whole body away and back through the blow, `turn`: physics/arts.js artTurn.)
                double desiredYaw = JsMath.Atan2(-(to[2] - from[2]), to[0] - from[0]) + RootsFeetPlaceholders.ArtTurn(fighter.Punch);
                double turn = desiredYaw - fighter.Yaw;
                turn = JsMath.Atan2(JsMath.Sin(turn), JsMath.Cos(turn));
                toTurn = Math.Abs(turn);
                // A man who cannot turn his head turns his whole body to follow, slowly.
                // (And in armour as much slower as the same legs take to turn its weight with him, the root of the inertia about the upright: body.load.turn.)
                double change = turn * Js.Min(1, dt * w.Footing.TurnRate * (fighter.Body.Load != null ? JsMath.Sqrt(fighter.Body.Load.Turn) : 1) * (fighter.Body.Gear.HeadLocked ? w.HeadLock.Turn : 1) * (fighter.Wading != null ? fighter.Wading.Act : 1));
                if (fighter.Crawling == true)
                {
                    // On his knees he turns only as fast as his steps carry him round.
                    CfgWorldCrawl spec = w.Crawl;
                    double pace = Js.Min(1, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) / (spec.Speed * w.FootSpeed));
                    double most = spec.TurnSpeed * Js.Max(spec.TurnOnSpot, pace) * dt;
                    change = Js.Max(-most, Js.Min(most, change));
                    fighter.CrawlTurn = change / Js.Max(dt, 1e-6) / spec.TurnSpeed;
                }
                Punch blow = fighter.Punch;
                // A blow aimed by the line he runs (a couched lance: `holdHeading`) is not turned once it is going.
                if (blow != null && blow.Spec.HoldHeading == true && blow.T >= N(blow.Spec.Windup)) change = 0;
                // A blow launched (past its wind-up, till it is out) keeps its line: it turns after a man stepping off it only `strikeTurn` as fast.
                else if (blow != null && blow.Spec.Kind == "strike" && blow.Spec.Path != "aim" && blow.T >= N(blow.Spec.Windup) && blow.T <= N(blow.Spec.ExtendUntil) && !JsValueRead.Truthy(RootsFeetPlaceholders.ArtTurn(blow))) change *= w.Evade.StrikeTurn;
                // Running, his heading turns no faster than the floor can carry his path round (gait.js turnRateMost).
                if ((fighter.Running == true && fighter.Rush == null && fighter.Crawling != true && fighter.Air != true) || fighter.GaitCarry == true)
                {
                    double most = GaitFns.TurnRateMost(world, fighter, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1])) * dt;
                    change = Js.Max(-most, Js.Min(most, change));
                }
                // Set for horse, the butt in the ground: he turns it by shifting his feet round it, slowly (physics/setpoint.js).
                if (fighter.Brace != null) change = RootsFeetPlaceholders.BraceTurn(world, fighter, change);
                fighter.Yaw += change;
            }
            // Footwork has inertia: the stance accelerates and brakes at what the legs can push (in the fight's footwork as quick as his leg muscle is).
            double legs = LegsOf(w, fighter) * (RootsFeetPlaceholders.Walking(fighter) ? 1 : GaitFns.FootworkQuickness(config, fighter));
            double[] forward = vec.YawRotate(1, 0, 0, fighter.Yaw);
            double drive = fighter.Move;
            // A lunge: the legs drive the body in behind the point while it travels.
            Punch punch = fighter.Punch;
            if (punch != null && JsValueRead.Truthy(punch.Spec.Step) && !(punch.Load > 0) && !RootsFeetPlaceholders.OnKnees(fighter) && !JsValueRead.Truthy(punch.Low) && punch.Planted != true
                && punch.T >= N(punch.Spec.Windup) - (punch.Spec.StepLead ?? 0) && punch.T <= N(punch.Spec.ExtendUntil))
                drive = Js.Max(drive, punch.Spec.Step.Value);
            // A weapon art that steps back first (arts.js retreatDrive); a whip stroke at a man drawing out of reach (whip.js).
            drive = RootsFeetPlaceholders.RetreatDrive(punch) ?? RootsFeetPlaceholders.RangeDrive(punch) ?? Whip.WhipDrive(world, fighter) ?? drive;
            // Running: as fast as his body runs (physics/gait.js): flat out in the player's run mode, a run's pace else, at the share asked.
            double? runPace = null;
            double walkSpeed = fighter.WalkSpeed ?? double.NaN;
            if (fighter.Running == true && fighter.Rush == null && fighter.Crawling != true)
            {
                bool sprint = fighter.RunMode == true;
                runPace = Js.Max(0, fighter.Move) * (RootsFeetPlaceholders.QuadRunSpeed(world, fighter, sprint) ?? GaitFns.RunSpeed(world, fighter, sprint));
                // A turn still to make slows him to the pace at which his grip carries him round it in `room` m (gait.js cornerPace).
                double room = fighter.GoTo != null
                    ? Js.Max(w.Gait.Corner.RoomLeast, Js.Min(w.Gait.Corner.Room, JsMath.Hypot(fighter.GoTo[0] - fighter.Root[0], fighter.GoTo[2] - fighter.Root[1])))
                    : w.Gait.Corner.Room;
                runPace = Js.Min(runPace.Value, GaitFns.CornerPace(world, fighter, toTurn, room));
                // Running to a place (an AI man's goTo): no faster than he can stop there.
                if (fighter.GoTo != null && fighter.RunMode != true) runPace = Js.Min(runPace.Value, ArrivalSpeed(world, fighter, JsMath.Hypot(fighter.GoTo[0] - fighter.Root[0], fighter.GoTo[2] - fighter.Root[1])));
            }
            else if (walkSpeed > 0 && fighter.Rush == null && fighter.Crawling != true && fighter.Punch == null && fighter.Defence == null)
            {
                // A walk at the pace the player chose (control.js walkPace), round a turn no faster than the floor carries him.
                runPace = Js.Min(walkSpeed, GaitFns.CornerPace(world, fighter, toTurn));
            }
            // (The pace his legs are set for, a run's or a walk's: gait.js gaitKind.)
            fighter.GaitWanted = runPace ?? 0;
            // On his knees: slow, and no faster for trying.
            if (fighter.Crawling == true)
            {
                bool shut = CrawlUnder(world, fighter, dt);
                // (On his belly he gets on about two thirds as fast.)
                drive = Js.Max(-0.3, Js.Min(1, fighter.Move)) * w.Crawl.Speed * (1 - 0.35 * fighter.CrawlLow);
                if (shut) drive = Js.Min(0, drive);
            }
            else
            {
                fighter.CrawlLow = 0;
                fighter.CrawlClear = double.PositiveInfinity;
            }
            // In the net: short steps, stumbling.
            bool netted = fighter.Netted != null;
            if (netted) drive *= world.Tables.Weapons.Net.Step;
            if (netted && runPace != null) runPace *= world.Tables.Weapons.Net.Step;
            // Set for horse (or getting into it or out of it): his feet are set, he takes no step (physics/setpoint.js).
            if (fighter.Brace != null)
            {
                drive = 0;
                runPace = null;
            }
            // Flinching from a near miss (physics/suppression.js): he does not go forward at its start, then by less as it passes.
            if (fighter.Flinch > 0 && fighter.Player != true)
            {
                double held = 1 - world.Tables.Shot.NearMiss.Halt * Suppression.FlinchShare(fighter);
                if (drive > 0) drive *= held;
                if (runPace != null) runPace *= held;
            }
            if (fighter.Rush != null)
            {
                // A charge (the bull rush of a bout, from a step or two away): at what the legs can reach in it.
                fighter.Rush.T += dt;
                drive = w.Rush.SpeedFactor;
                // (On all fours, a gallop at the body's own pace: physics/quadruped.js quadRush.)
                QuadRushFound galloping = RootsFeetPlaceholders.QuadRush(world, fighter);
                if (galloping != null) drive = galloping.Speed / (w.FootSpeed * legs * fighter.Body.Gear.Foot);
                if (fighter.Rush.T >= fighter.Rush.Duration) { fighter.Rush = null; fighter.JsSet("rush"); }
            }
            // A sidestep (+ to the left), slower than stepping in or out.
            double[] left = vec.YawRotate(0, 0, 1, fighter.Yaw);
            double side = fighter.Rush != null ? 0 : (fighter.Strafe ?? 0) * w.SidestepShare * (fighter.Crawling == true ? w.Crawl.Speed : 1) * (netted ? world.Tables.Weapons.Net.Step : 1);
            // Off the line (a sidestep defence): one quick step to the side, as fast as his legs and gear let him.
            if (fighter.Defence?.Name == "sidestep" && fighter.Rush == null && fighter.Crawling != true) side = fighter.Defence.Side * RootsFeetPlaceholders.SidestepStep(world.Tables) * (netted ? world.Tables.Weapons.Net.Step : 1);
            // Step out (startEvade): a burst of the legs, hardest at its start, aside or back (a duck takes half a step back under it).
            if (fighter.Defence?.Name == "evade" && fighter.Rush == null)
            {
                Defence evading = fighter.Defence;
                double share = evading.T / evading.Seconds;
                double burst = share < 0.6 ? 1 : Js.Max(0, (1 - share) / 0.4);
                CfgWorldEvade rule = w.Evade;
                string kind = evading.Kind;
                if (kind == "aside")
                {
                    side = evading.Side * rule.Aside.Step * burst;
                    drive = -rule.Aside.Back * burst;
                }
                else if (kind == "back")
                {
                    drive = -rule.Back.Step * burst;
                    side = evading.Side * rule.Back.Aside * burst;
                }
                else if (kind == "duck") drive = -rule.Duck.Back * burst;
            }
            // Footwork in this outfit: free in trunks, stiff in a suit or in plate.
            GearTraits gear = fighter.Body.Gear;
            double footwork = w.FootSpeed * legs * gear.Foot;
            double[] wanted = runPace == null
                ? vec.Of((forward[0] * drive + left[0] * side) * w.FootSpeed * legs * gear.Foot, (forward[2] * drive + left[2] * side) * w.FootSpeed * legs * gear.Foot, 0)
                : vec.Of(forward[0] * runPace.Value + left[0] * side * footwork, forward[2] * runPace.Value + left[2] * side * footwork, 0);
            // Spent in mud (or sludge), he goes no faster than his breathing pays for (fieldworks.js spentPace).
            if (fighter.Stamina <= 0 && !RootsFeetPlaceholders.Overdraws(fighter)
                && ((fighter.Mired != null && fighter.Mired.Sunk > 0) || (fighter.Wading != null && fighter.Wading.Mud) || RootsFeetPlaceholders.MiredByWater(fighter)) && fighter.Rush == null)
            {
                double sunk = fighter.Mired != null && fighter.Mired.Sunk > 0 ? fighter.Mired.Sunk : fighter.Wading?.Drag != null ? w.Spent.WadeSunk : 0;
                double most = RootsFeetPlaceholders.SpentPace(config, fighter, sunk, w.StaminaRecovery * N(fighter.Body.Aerobic) * HeatFns.HeatRecovery(config, fighter));
                double asked = JsMath.Hypot(wanted[0], wanted[1]);
                if (asked > most)
                {
                    wanted[0] *= most / asked;
                    wanted[1] *= most / asked;
                }
            }
            // Flat out (a charge, a run), the slope's pull adds to his legs' drive down it and takes from it up it (downhillPull).
            double downhill = 0;
            double uphill = 1;
            if (world.Arena.Terrain != null)
            {
                fighter.GroundSlope = SlopeUnder(config, fighter, fighter.GroundSlope);
                if (fighter.Rush != null || runPace != null)
                {
                    double accel = fighter.Rush != null ? w.FootAcceleration * legs * gear.Accel * 1.6 : GaitFns.RunChange(world, fighter, 0, 1, 1);
                    downhill = DownhillPull(config, fighter, wanted);
                    double share = Js.Max(w.Gait.Least, 1 + downhill / accel);
                    if (share >= 1)
                    {
                        wanted[0] *= share;
                        wanted[1] *= share;
                    }
                    else uphill = share;
                }
            }
            // On a stair or a steep slope he goes only as fast as his feet can climb (up or down) it.
            if (world.Arena.Terrain != null)
            {
                double slowed = Js.Min(Js.Min(ClimbShare(config, fighter, wanted), uphill), LeashShare(world.Tables, fighter));
                wanted[0] *= slowed;
                wanted[1] *= slowed;
            }
            // Held to a pen (level mode: his spawn's `pen`): his steps stop at its edge.
            if (fighter.Spawn?.Pen != null) KeepToPen(fighter.Spawn.Pen.At, fighter.Spawn.Pen.Size, fighter, wanted, footwork);
            // On fieldworks: a ditch's slope slows him as it is steep, and a step into a palisade or a wood's edge goes along it.
            GridWorks works = RootsFeetPlaceholders.WorksOf(world);
            if (works != null)
            {
                double[] kept = RootsFeetPlaceholders.StepOnWorks(works, fighter, wanted, world, vec.Take());
                wanted[0] = kept[0];
                wanted[1] = kept[1];
            }
            // His blade caught in a wolf-brush: its branches in his face, he does not get in on its bearer (physics/brush.js).
            if (fighter.Caught != null)
            {
                double[] kept = RootsFeetPlaceholders.BrushKeepsOff(world, fighter, wanted);
                wanted[0] = kept[0];
                wanted[1] = kept[1];
            }
            // In a press (physics/press.js): his drive into the bodies before him, and no step back into one bearing on him.
            Press.SetDrive(config, fighter, wanted, footwork);
            Press.BlockStep(fighter, wanted, forward);
            double change0 = wanted[0] - fighter.RootVelocity[0], change1 = wanted[1] - fighter.RootVelocity[1];
            double size = JsMath.Hypot(change0, change1);
            double speedNow = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            // (A run let go carries on at a run's pace until he has braked to his footwork's.) `runPace !== null || (gaitCarry && ...)`:
            // a falsy gaitCarry is the value, so one never set stays undefined (null here) and a false stays false.
            fighter.GaitCarry = runPace != null ? true : fighter.GaitCarry == true ? speedNow > footwork * 1.05 : fighter.GaitCarry;
            if (fighter.GaitCarry == true && fighter.Rush == null && fighter.Crawling != true && fighter.Air != true)
            {
                // Running, or carried on from a run: he gathers speed and brakes as his body can, and turns no sharper than his brake allows.
                RunTowards(world, fighter, wanted, speedNow, dt);
                if (downhill != 0 && !double.IsNaN(downhill) && speedNow > 0.1 && fighter.Air != true)
                {
                    fighter.RootVelocity[0] += (fighter.RootVelocity[0] / speedNow) * downhill * dt;
                    fighter.RootVelocity[1] += (fighter.RootVelocity[1] / speedNow) * downhill * dt;
                    double now = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
                    double most = JsMath.Hypot(wanted[0], wanted[1]);
                    if (now > most && now > 1e-6)
                    {
                        fighter.RootVelocity[0] *= most / now;
                        fighter.RootVelocity[1] *= most / now;
                    }
                }
            }
            else
            {
                // (A step out, startEvade, is the legs thrown into it as a charge is, harder still: WORLD.evade `accel`.)
                QuadRushFound galloping = fighter.Rush != null ? RootsFeetPlaceholders.QuadRush(world, fighter) : null;
                double limit = galloping != null
                    ? galloping.Accel * dt
                    : w.FootAcceleration * legs * gear.Accel * (fighter.Rush != null ? 1.6 : fighter.Crawling == true ? w.Crawl.Accel : fighter.Defence?.Name == "evade" ? w.Evade.Accel : 1) * dt;
                // (Off the ground, the legs push on nothing.)
                double scale = fighter.Air == true ? 0 : size > limit ? limit / size : 1;
                fighter.RootVelocity[0] += change0 * scale;
                fighter.RootVelocity[1] += change1 * scale;
            }
            Arena arena = world.Arena;
            double margin = w.Footing.EdgeMargin;
            double walkedFrom = fighter.Root[1];
            double[] stoodAt = vec.Of(fighter.Root[0], fighter.Root[1], 0);
            fighter.Root[0] += fighter.RootVelocity[0] * dt;
            fighter.Root[1] += fighter.RootVelocity[1] * dt;
            // Toward a drop edge his own steps never take him past the floor's edge (he keeps off it, as at any edge).
            if (arena.Drop != null) fighter.Root[1] = arena.Drop.Side * Js.Min(arena.Drop.Side * fighter.Root[1], Js.Max(arena.HalfZ - margin, arena.Drop.Side * walkedFrom));
            // His own steps do not take him up or down a face of the works: he goes along it as far as it lets him.
            if (works != null && RootsFeetPlaceholders.FaceBetween(works, stoodAt, fighter.Root) != 0)
            {
                double[] alongX = { fighter.Root[0], stoodAt[1] };
                double[] alongZ = { stoodAt[0], fighter.Root[1] };
                double[] kept = RootsFeetPlaceholders.FaceBetween(works, stoodAt, alongX) == 0 ? alongX : RootsFeetPlaceholders.FaceBetween(works, stoodAt, alongZ) == 0 ? alongZ : stoodAt;
                fighter.RootVelocity = new[] { (kept[0] - stoodAt[0]) / Js.Max(dt, 1e-9), (kept[1] - stoodAt[1]) / Js.Max(dt, 1e-9) };
                fighter.Root = new[] { kept[0], kept[1] };
            }
            double[] walked = vec.Of(fighter.Root[0], fighter.Root[1], 0);
            // A shove moves the stance too: the root drifts to where the pelvis was pushed.
            double[] pelvis = vec.Point(fighter.X, P.Pelvis);
            // (toWorld(fighter, desired pelvis), whose x and z are all that are read: his root and the point turned by his yaw, read before the root is moved.)
            double[] stancePelvis = fighter.Desired[P.Pelvis];
            double[] turnedPelvis = vec.YawRotate(stancePelvis[0], stancePelvis[1], stancePelvis[2], fighter.Yaw);
            double rootPelvis0 = fighter.Root[0] + turnedPelvis[0], rootPelvis2 = fighter.Root[1] + turnedPelvis[2];
            double follow = Js.Min(1, dt * w.Footing.FollowPushed);
            // (Unity's own, 12-25: on hands and knees and still, his hips hang a little before his knees; taken for a shove, that carried a man who only lay there forward, a metre in a minute and a
            // half. Hands and knees on the floor hold him where he is: only what is more than that sag is a shove.)
            if (fighter.Crawling == true && JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]) < 0.02)
            {
                double off = JsMath.Hypot(pelvis[0] - rootPelvis0, pelvis[2] - rootPelvis2);
                follow = off > CrawlSag ? follow * (off - CrawlSag) / off : 0;
            }
            fighter.Root[0] += (pelvis[0] - rootPelvis0) * follow;
            fighter.Root[1] += (pelvis[2] - rootPelvis2) * follow;
            // ... a shove neither up a face nor down one, unless the ground beyond is a fall below him.
            double shoved = works != null ? RootsFeetPlaceholders.FaceBetween(works, walked, fighter.Root) : 0;
            if (shoved != 0 && !double.IsNaN(shoved))
            {
                double way0 = fighter.Root[0] - walked[0], way1 = fighter.Root[1] - walked[1];
                double wayLength = JsMath.Hypot(way0, way1);
                if (wayLength == 0 || double.IsNaN(wayLength)) wayLength = 1;
                double reach = RootsFeetPlaceholders.FieldworksFaceReach() / wayLength;
                double beyond = RootsFeetPlaceholders.ReliefAt(works, fighter.Root[0] + way0 * reach, fighter.Root[1] + way1 * reach);
                if (shoved < 0 && N(fighter.Lift) - beyond > RootsFeetPlaceholders.FieldworksFaceDrop())
                {
                    Balance.Fall(world, fighter, "pushed off the edge");
                    return;
                }
                fighter.Root = new[] { walked[0], walked[1] };
            }
            fighter.Root[0] = Js.Max(-(arena.HalfX - margin), Js.Min(arena.HalfX - margin, fighter.Root[0]));
            // ... but a shove can: out across the strip to the edge and over it.
            double within = arena.HalfZ - margin, over = arena.Drop != null ? arena.Drop.At + w.Drop.Footing : within;
            bool turned = arena.Drop != null && arena.Drop.Turned;
            fighter.Root[1] = Js.Max(-(turned ? over : within), Js.Min(turned ? within : over, fighter.Root[1]));
            if (arena.Terrain != null) KeepClearOfSolids(world, config, arena.Terrain, fighter, OperativeOf(world, fighter));
            if (works != null) RootsFeetPlaceholders.KeepRootOff(works, fighter, world);
        }

        /// <summary>keepToPen(pen, fighter, wanted, pace) (:5693): a man's wanted stance velocity kept to his pen, axis by axis.</summary>
        public static void KeepToPen(double[] penAt, double[] penSize, Fighter fighter, double[] wanted, double pace)
        {
            for (int axis = 0; axis < 2; axis += 1)
            {
                double low = penAt[axis] - penSize[axis] / 2;
                double high = penAt[axis] + penSize[axis] / 2;
                double at = fighter.Root[axis];
                if (at < low) wanted[axis] = Js.Max(wanted[axis], pace * PenBack);
                else if (at > high) wanted[axis] = Js.Min(wanted[axis], -pace * PenBack);
                else wanted[axis] = Js.Max((low - at) / PenLook, Js.Min((high - at) / PenLook, wanted[axis]));
            }
        }

        /// <summary>arrivalSpeed(fighter, distance) (:5705): the speed (m/s) from which a runner stops in `distance` m, never under a walk.</summary>
        private static double ArrivalSpeed(World world, Fighter fighter, double distance) =>
            Js.Max(world.Tables.Config.World.FootSpeed, JsMath.Sqrt(2 * world.Tables.Config.World.Gait.Arrive * GaitFns.RunChange(world, fighter, 1, 0, 1) * Js.Max(0, distance)));

        /// <summary>The walk's or the run's change (:5719, :5736): walkChange for a chosen walk, runChange else.</summary>
        private static double ChangeOf(World world, Fighter fighter, double speed, double wanted, double dt) =>
            fighter.WalkSpeed > 0 ? GaitFns.WalkChange(world, fighter, speed, wanted, dt) : GaitFns.RunChange(world, fighter, speed, wanted, dt);

        /// <summary>runTowards(fighter, wanted, speed, dt) (:5713): the stance's velocity changed towards `wanted` as a runner's can.</summary>
        private static void RunTowards(World world, Fighter fighter, double[] wanted, double speed, double dt)
        {
            double[] velocity = fighter.RootVelocity;
            double wantedSpeed = JsMath.Hypot(wanted[0], wanted[1]);
            if (speed < 0.1)
            {
                double c0 = wanted[0] - velocity[0], c1 = wanted[1] - velocity[1];
                double size = JsMath.Hypot(c0, c1);
                double limit = ChangeOf(world, fighter, speed, wantedSpeed, dt);
                double scale = size > limit ? limit / size : 1;
                velocity[0] += c0 * scale;
                velocity[1] += c1 * scale;
                return;
            }
            double ux = velocity[0] / speed;
            double uz = velocity[1] / speed;
            double change0 = wanted[0] - velocity[0], change1 = wanted[1] - velocity[1];
            double along = change0 * ux + change1 * uz;
            double across0 = change0 - along * ux, across1 = change1 - along * uz;
            // Across his way (a turn) the floor gives what the foot and the leg hold; along it he gathers speed at his start and brakes at his brake.
            double acrossMost = GaitFns.CorneringOf(world, fighter).Accel * dt;
            double acrossSize = JsMath.Hypot(across0, across1);
            double acrossScale = acrossSize > acrossMost ? acrossMost / acrossSize : 1;
            double alongMost = ChangeOf(world, fighter, speed, speed + along, dt) * (along > 0 ? GaitFns.CornerShare(world, fighter, speed * (fighter.Turn ?? 0)) : 1);
            double alongDone = Js.Max(-alongMost, Js.Min(alongMost, along));
            velocity[0] += alongDone * ux + across0 * acrossScale;
            velocity[1] += alongDone * uz + across1 * acrossScale;
        }

        /// <summary>leashShare(fighter) (:5748): on terrain, the share of the speed he wants that his feet can follow.</summary>
        private static double LeashShare(Tables tables, Fighter fighter)
        {
            if (fighter.Air == true || fighter.RunPose > 0.5 || fighter.Feet == null || fighter.Feet.L.Lifted == true || fighter.Feet.R.Lifted == true) return 1;
            double outside = Balance.OutsideBase(RootsFeetPlaceholders.Point(fighter.X, P.Pelvis), RootsFeetPlaceholders.Point(fighter.X, P.LFoot), RootsFeetPlaceholders.Point(fighter.X, P.RFoot));
            Config config = tables.Config;
            double reach = config.World.Balance.Reach * (fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank) * BalanceFooting(tables, fighter);
            CfgWorldTerrainLeash leash = config.World.Terrain.Leash;
            double used = outside / reach;
            return used <= leash.From ? 1 : Js.Max(0, 1 - (used - leash.From) / (leash.To - leash.From));
        }

        /// <summary>slopeUnder(fighter, into = [0, 0]) (:5761): the floor's slope under his stance (rise per metre along x and z), written into `into`.</summary>
        private static double[] SlopeUnder(Config config, Fighter fighter, double[] into)
        {
            if (into == null) into = new double[] { 0, 0 };
            TerrainData terrain = fighter.Arena.Terrain;
            CfgWorldTerrain spec = config.World.Terrain;
            double y = (fighter.Lift ?? 0) + spec.StepUp + spec.SlopeHeadroom;
            double x = fighter.Root[0], z = fighter.Root[1];
            double span = spec.SlopeSpan;
            into[0] = Grade(terrain, spec, y, span, x + span, z, x - span, z);
            into[1] = Grade(terrain, spec, y, span, x, z + span, x, z - span);
            return into;
        }

        private static double Grade(TerrainData terrain, CfgWorldTerrain spec, double y, double span, double ax, double az, double bx, double bz)
        {
            double a = Terrain.FloorAt(terrain, ax, az, y);
            double b = Terrain.FloorAt(terrain, bx, bz, y);
            return Math.Abs(a - b) <= spec.SlopeMost ? (a - b) / (2 * span) : 0;
        }

        /// <summary>downhillPull(fighter, wanted) (:5783): the slope's pull along the way he wants to go: g sin θ of the grade that way (m/s², + down it).</summary>
        private static double DownhillPull(Config config, Fighter fighter, double[] wanted)
        {
            double speed = JsMath.Hypot(wanted[0], wanted[1]);
            double[] slope = fighter.GroundSlope;
            if (speed < 1e-6 || slope == null) return 0;
            // (Up a grade a run is stepped at, no more of it than that grade's: the climb past it is climbShare's.)
            double grade = Js.Max(-config.World.RunMode.Stairs.Slope, -(slope[0] * wanted[0] + slope[1] * wanted[1]) / speed);
            return (config.World.Gravity * grade) / JsMath.Sqrt(1 + grade * grade);
        }

        /// <summary>balanceFooting(fighter) (:5793): how well his legs hold him: strong legs, sound joints and legs, gear made for it, no net.</summary>
        public static double BalanceFooting(Tables tables, Fighter fighter)
        {
            CfgWorld w = tables.Config.World;
            double legs = LegsOf(w, fighter) * (1 - w.Balance.LegDamageCost * Js.Min(1, (fighter.LegDamage.L + fighter.LegDamage.R) / (2 * RootsFeetPlaceholders.LegCapacity(tables))));
            return legs * fighter.Body.Gear.Balance * (fighter.Netted != null ? tables.Weapons.Net.Footing : 1) * (fighter.Mired != null ? fighter.Mired.Footing : 1);
        }

        /// <summary>SLOPE_FAN[k] (:5800): the turns (rad) from his way at which the floor's slope is looked at: 0, 0.6, -0.6.</summary>
        private static double SlopeFan(int k) => k == 0 ? 0 : k == 1 ? 0.6 : -0.6;

        /// <summary>climbShare(fighter, wanted) (:5808): on terrain, the share of the speed he wants that his feet can climb; keeps `runSlope`.</summary>
        private static double ClimbShare(Config config, Fighter fighter, double[] wanted)
        {
            double speed = JsMath.Hypot(wanted[0], wanted[1]);
            if (speed < 1e-6 || fighter.Air == true) return 1;
            TerrainData terrain = fighter.Arena.Terrain;
            CfgWorldTerrain spec = config.World.Terrain;
            double y = (fighter.Lift ?? 0) + spec.StepUp + spec.SlopeHeadroom;
            double here = Terrain.FloorAt(terrain, fighter.Root[0], fighter.Root[1], y);
            // (Along his way, and a little to each side of it: a winding stair turns under him.)
            double steepest = 0;
            for (int k = 0; k < 3; k += 1)
            {
                double turn = SlopeFan(k);
                double cos = JsMath.Cos(turn);
                double sin = JsMath.Sin(turn);
                double ux = (wanted[0] * cos - wanted[1] * sin) / speed;
                double uz = (wanted[0] * sin + wanted[1] * cos) / speed;
                double ahead = Terrain.FloorAt(terrain, fighter.Root[0] + ux * spec.SlopeSpan, fighter.Root[1] + uz * spec.SlopeSpan, y);
                double behind = Terrain.FloorAt(terrain, fighter.Root[0] - ux * spec.SlopeSpan, fighter.Root[1] - uz * spec.SlopeSpan, y);
                // (No floor one side, or a face of a ledge's height: not a slope. He walks to the edge, and off it.)
                if (!(Math.Abs(ahead - here) <= spec.SlopeMost) || !(Math.Abs(here - behind) <= spec.SlopeMost)) continue;
                steepest = Js.Max(steepest, Math.Abs(ahead - behind) / (2 * spec.SlopeSpan));
            }
            // (The run's step reads the slope: a stair is stepped, a flat is leapt along: updateFeet.)
            fighter.RunSlope = steepest;
            double rate = steepest * speed;
            return rate > spec.Climb ? spec.Climb / rate : 1;
        }

        /// <summary>standingOn(fighter) (:5840): the height of the highest floor a man's feet are planted on or stepping to (never below his `lift`).</summary>
        private static double StandingOn(Fighter fighter)
        {
            double height = fighter.Lift ?? 0;
            if (fighter.Air == true || fighter.Feet == null) return height;
            for (int s = 0; s < 2; s += 1)
            {
                Foot foot = s == 0 ? fighter.Feet.L : fighter.Feet.R;
                double? floor = foot.Step != null ? foot.Step.FloorTo : foot.Floor;
                if (floor != null && floor.Value > height) height = floor.Value;
            }
            return height;
        }

        /// <summary>operativeOf(world, fighter) (:5852): the man played: marked by the screen (`player`), or in a stage its first fighter.</summary>
        private static bool OperativeOf(World world, Fighter fighter) => fighter.Player == true || (RootsFeetPlaceholders.Stage(world) && fighter == world.Fighters[0]);

        // ---- Under low things: a man on hands and knees goes down on his belly where what hangs over him asks for it (Unity's own, 12-25) ----

        /// <summary>
        /// How high he is from the floor as he creeps (m): on hands and knees (`low` 0) and flat on his belly (1), from his own limbs, his trunk's depth and his head, by the pose he
        /// is asked for (Intent.Poses.cs CrawlPose), and a hand's breadth over it that his swaying takes.
        /// </summary>
        public static double CrawlHeight(World world, Fighter fighter, double low)
        {
            const double sway = 0.12;
            IntentFns.CrawlShape shape = IntentFns.CrawlShapeOf(world, fighter, low);
            Lengths L = fighter.Body.Lengths;
            double neck = shape.Hips + JsMath.Cos(shape.Lean) * L.Trunk;
            return Js.Max(neck + shape.HeadUp + fighter.Radius[P.Head], shape.Hips + fighter.Radius[P.Pelvis]) + sway;
        }

        /// <summary>The height of the lowest thing over him or close before him (m over the floor he creeps on; Infinity: nothing). `ahead` and `behind`: how far along his body it is looked for.</summary>
        private static double ClearOver(Config config, TerrainData terrain, Fighter fighter, double ahead, double behind)
        {
            double step = config.World.Terrain.StepUp;
            double floor = fighter.Lift ?? 0, best = double.PositiveInfinity;
            double fx = JsMath.Cos(fighter.Yaw), fz = -JsMath.Sin(fighter.Yaw);
            for (double along = -behind; along <= ahead + 1e-9; along += 0.2)
                for (int side = -1; side <= 1; side++)
                    best = Js.Min(best, Terrain.UndersideAt(terrain, fighter.Root[0] + fx * along - fz * side * 0.28, fighter.Root[1] + fz * along + fx * side * 0.28, floor, LeastUnder, step));
            return best - floor;
        }

        // (How far his hips hang from where his pose has them as he rests on hands and knees, m.)
        private const double CrawlSag = 0.08;

        // (What hangs lower than this over the floor no man goes under, at any depth: it is a step or a wall to him.)
        private const double LeastUnder = 0.25;

        /// <summary>
        /// How flat he goes: as flat as what is over him or before him needs, no flatter. Where he would not pass even on his belly he does not put his head in: he stops before it (true). He goes down before
        /// his head comes to its edge, and up again when his feet are out.
        /// </summary>
        private static bool CrawlUnder(World world, Fighter fighter, double dt)
        {
            bool shut = false;
            TerrainData terrain = world.Arena?.Terrain;
            double wanted = 0;
            if (terrain != null)
            {
                double clear = fighter.CrawlClear = ClearOver(world.Tables.Config, terrain, fighter, 1.5, 1.1);
                double knees = CrawlHeight(world, fighter, 0);
                if (clear < knees)
                {
                    double belly = CrawlHeight(world, fighter, 1);
                    // (A finger's breadth to spare, or he would lie against it. What he needs to get in is more than what he needs to lie there: his back and his seat rise as a knee is
                    // drawn up. Measured on two thin bodies, 160 and 173 cm, 12-25: both go through at 0.70, belly height and 0.27; at 0.60 they were caught by the edge.)
                    if (clear >= belly + 0.24) wanted = Js.Max(0, Js.Min(1, (knees + 0.03 - clear) / (knees - belly)));
                    else
                    {
                        wanted = fighter.CrawlLow > 0 ? 1 : 0;
                        shut = ClearOver(world.Tables.Config, terrain, fighter, 1.1, 0) < belly + 0.24;
                    }
                }
            }
            if (fighter.CrawlRest > wanted) wanted = Js.Min(1, fighter.CrawlRest);
            const double seconds = 0.8;
            double most = dt / seconds;
            fighter.CrawlLow = Js.Max(fighter.CrawlLow - most, Js.Min(fighter.CrawlLow + most, wanted));
            return shut;
        }

        /// <summary>Whether something hangs over a man on his knees too low for him to stand up under.</summary>
        public static bool LowOver(World world, Fighter fighter)
        {
            TerrainData terrain = world.Arena?.Terrain;
            if (terrain == null || fighter.Crawling != true) return false;
            return ClearOver(world.Tables.Config, terrain, fighter, 0.4, 0.4) < world.Tables.Config.World.Terrain.BodyHeight;
        }

        /// <summary>keepClearOfSolids(terrain, fighter, played = false) (:5858): on terrain, the stance's root kept out of the walls and ledge faces.</summary>
        private static void KeepClearOfSolids(World world, Config config, TerrainData terrain, Fighter fighter, bool played = false)
        {
            CfgWorldTerrain spec = config.World.Terrain;
            // (The man played stands off the stone by more than the others: WORLD.terrain.playerClearance.)
            double clearance = played ? spec.PlayerClearance : 0;
            double radius = spec.BodyRadius;
            double lift = fighter.Lift ?? 0;
            double[] at = { fighter.Root[0], fighter.Root[1] };
            // A face a foot can be put on (stepUp) is not a wall to him; in a jump's flight, only one his feet are nearly over (WORLD.jump.clear).
            JumpState jump = fighter.Jump != null ? Feet.JumpOf(fighter) : null;
            double stepUp = jump != null && jump.Phase == "air" ? config.World.Jump.Clear : spec.StepUp;
            // (The faces are reckoned from the higher of his feet, as the walls are, not from where his body still hangs: with one foot up on a tread the next tread is a step to him. By his body's
            // height alone a flight steeper than some 37 degrees held him at its foot, one leg up, for good.)
            double stands = StandingOn(fighter) + spec.Sag;
            if (!Terrain.PushOut(config, terrain, at, radius, stands, lift + spec.Sag + (fighter.Crawling == true && fighter.CrawlClear < spec.BodyHeight ? CrawlHeight(world, fighter, fighter.CrawlLow) - spec.Sag : spec.BodyHeight), stepUp, stands, clearance)) return;
            fighter.Root[0] = at[0];
            fighter.Root[1] = at[1];
            double into = fighter.RootVelocity[0] * terrain.Normal[0] + fighter.RootVelocity[1] * terrain.Normal[1];
            if (into < 0)
            {
                fighter.RootVelocity[0] -= into * terrain.Normal[0];
                fighter.RootVelocity[1] -= into * terrain.Normal[1];
            }
        }
    }
}
