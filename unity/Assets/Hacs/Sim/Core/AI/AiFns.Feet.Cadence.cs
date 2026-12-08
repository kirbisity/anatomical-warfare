// Slice C8d (the feet, A10): src/ai.js's cadence and range-keeping, line for line in the source's order: hesitancy (ai.js:2522), comingAt
// (:2556), holdShort (:2572), cadenceStep (:2603), catchBreath (:2721), holdTheRange (:2751), pointGap (:2792), giveGround (:2818), pressOn
// (:2840), makeRoom (:2867), plantNearPoint (:2921), nextGap (:2932). The draws are the world's generator (world.Rng; world.random), drawn
// where and as often as the source draws. What another lane owns is called through AiFns.FeetPending.cs.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>`fighter.id % 2 ? 1 : -1`: his own way round, by his id's parity.</summary>
        private static double OwnWay(Fighter fighter) => fighter.Id % 2 != 0 ? 1 : -1;

        /// <summary>moves.js pointRoomOf(fighter, man) on the engine's men (Moves.PointRoomOf through the IMoveFighter seam).</summary>
        private static double? PointRoomOf(Tables t, Fighter fighter, Fighter man) => t.Moves.PointRoomOf(new MoveFighterOf(fighter), new MoveFighterOf(man));

        /// <summary>A Fighter as moves.js's IMoveFighter (its body; `weapon.spec` when held), read through: Fighter does not implement it yet (findings).</summary>
        internal sealed class MoveFighterOf : IMoveFighter
        {
            private readonly Fighter _fighter;
            public MoveFighterOf(Fighter fighter) { _fighter = fighter; }
            public IMoveBody Body => _fighter.Body;
            public IMoveWeapon HeldWeapon => Held(_fighter) ? new MoveWeaponOf(_fighter.Weapon.Spec) : null;
        }

        private static Formation FormationOf(World world, Fighter fighter)
        {
            Formation formation = null;
            if (world.Formations != null && fighter.Formation != null) world.Formations.TryGetValue(fighter.Formation, out formation);
            return formation;
        }

        // ---- ai.js:2522 hesitancy, :2556 comingAt, :2572 holdShort -----------------------------------------------------------------------

        /// <summary>How readily he stalls short of contact with `opponent`, 0..1 (AI.hesitation). A frenzied man never does.</summary>
        public static double Hesitancy(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Hesitation;
            if (fighter.Body.Gear.Frenzy) return 0;
            double[] at = { HipX(fighter), HipZ(fighter) };
            double beside = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other != fighter && other.Corner == fighter.Corner && other.State == "up" && other.Panicked != true && other.Crawling != true && JsMath.Hypot(HipX(other) - at[0], HipZ(other) - at[1]) <= spec.Beside) beside += 1;
            }
            double formed = fighter.Slot != null && FormationOf(world, fighter) != null ? 1 : 0;
            double odds = Js.Max(-1, Js.Min(1, JsMath.Log(Js.Max(1e-6, StrengthOf(d, world.Tables, opponent)) / Js.Max(1e-6, StrengthOf(d, world.Tables, fighter))) / spec.OddsSpan));
            double nerve = spec.Base + spec.Fear * (fighter.Fear ?? 0) + spec.Odds * odds - spec.Support * Js.Min(beside, spec.SupportMost) - spec.Formed * formed - spec.Led * (LedNear(d, world, fighter) ? 1 : 0);
            return Js.Max(0, Js.Min(1, JsMath.Pow(1 - TroopQuality(d, world, fighter), spec.Quality.Power) * (1 - fighter.Body.Gear.Courage) * nerve));
        }

        /// <summary>Whether `other` comes at him from within `within` m (AI.hesitation metAt): an enemy going in, not stalled, not walking up to stall.</summary>
        public static bool ComingAt(AiData d, World world, Fighter other, Fighter fighter, double within, Fighter opponent)
        {
            if (!FoeOf(d, world.Tables, fighter, other) || other.State != "up" || other.Panicked == true || other.Hesitant?.Stalled == true) return false;
            double[] toMe = { HipX(fighter) - HipX(other), HipZ(fighter) - HipZ(other) };
            double apart = JsMath.Hypot(toMe[0], toMe[1]);
            if (apart > within) return false;
            double[] his = other.RootVelocity ?? new double[] { 0, 0 };
            if ((his[0] * toMe[0] + his[1] * toMe[1]) / Js.Max(1e-6, apart) < d.Ai.Ai.Hesitation.MetAt) return false;
            return (other == opponent && other.Hesitant != null) || (other.Body.Inputs.Charging ?? 1) > 1 || Hesitancy(d, world, other, fighter) == 0;
        }

        /// <summary>Hesitation before contact (AI.hesitation): stalled in the band short of his man's reach; true while he holds short (his feet set).</summary>
        public static bool HoldShort(AiData d, World world, Fighter fighter, Fighter opponent, double distance, double range, double dt)
        {
            var ai = d.Ai.Ai;
            var spec = ai.Hesitation;
            double near = Js.Max(range, Wounding.ReachOf(opponent) + fighter.Body.Lengths.HeadRadius);
            Side side = null;
            if (world.Sides != null) world.Sides.TryGetValue(fighter.Corner, out side);
            bool battle = (side?.Men ?? 0) >= ai.Rout.MinSide;
            bool exempt = !spec.On || !battle || fighter.Player == true || opponent.State != "up" || KnowsNoFear(d, world, fighter) || (fighter.Body.Inputs.Charging ?? 1) > 1;
            bool fought = world.Time - (fighter.ContactAt ?? double.NegativeInfinity) < spec.AfterContact;
            if (exempt || fought || distance <= range + ai.RangeSlack || distance > near + spec.Band)
            {
                fighter.Hesitant = null;
                fighter.JsSet("hesitant");
                return false;
            }
            double hesitant = Hesitancy(d, world, fighter, opponent);
            if (fighter.Hesitant == null)
            {
                fighter.Hesitant = new Hesitant { Since = world.Time, Stalled = hesitant > 0 && world.Rng.Next() < hesitant };
                fighter.JsSet("hesitant"); // ai.js:2583 `??=` on the key the fighter's literal holds (physics.js:262 `hesitant: undefined`, or :2579's null): in its place, a value now
            }
            Hesitant state = fighter.Hesitant;
            if (!state.Stalled) return false;
            double rate = spec.Go * (1 - hesitant) + spec.GoLeast + (LedNear(d, world, fighter) ? spec.Push : 0) + (ComradeWentIn(d, world, fighter) ? spec.Follow * (1 - spec.FollowTimid * hesitant) : 0);
            bool comeAt = false;
            for (int i = 0; i < world.Fighters.Count && !comeAt; i++) comeAt = ComingAt(d, world, world.Fighters[i], fighter, near + spec.Band, opponent);
            if (comeAt || world.Time - state.Since > spec.Longest || world.Rng.Next() < rate * dt)
            {
                state.Stalled = false;
                return false;
            }
            double hold = near + spec.HoldOff;
            double sway = JsMath.Sin(world.Time * spec.FeintRate * System.Math.PI * 2 + fighter.Id * 1.7);
            if (distance > hold + spec.Slack) fighter.Move = spec.Shuffle;
            else if (distance < hold - spec.Slack) fighter.Move = 0;
            else fighter.Move = spec.Feint * sway;
            fighter.Running = false;
            fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? double.NaN) + spec.Sway * JsMath.Cos(world.Time * spec.FeintRate * System.Math.PI + fighter.Id)));
            return true;
        }

        // ---- ai.js:2603 cadenceStep ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Move or work (AI.cadence; AI.blade when `wary`): his footwork set for this think, and whether he may start an attack now. The options
        /// object `{ distance, range, wary, cadence, dt, pressing = false }` as arguments (`pressing` absent or undefined: false).
        /// </summary>
        public static bool CadenceStep(AiData d, World world, Fighter fighter, Fighter opponent, double distance, double range, bool wary, CadenceRates cadence, double dt, bool pressing = false)
        {
            var ai = d.Ai.Ai;
            Tables t = world.Tables;
            Rng random = world.Rng;
            var blade = ai.Blade;
            double safe = Wounding.ReachOf(opponent) + fighter.Body.Lengths.HeadRadius + blade.Margin;
            double myRange = Wounding.ReachOf(fighter) + opponent.Body.Lengths.HeadRadius;
            AiCadence phase = fighter.AiCadence;
            if (HeldByMine(world, fighter, opponent))
            {
                double? line = PointRoomOf(t, fighter, opponent);
                if (line == null)
                {
                    double at = myRange * ai.Squad.StrikeAt;
                    fighter.Move = distance > at + ai.RangeSlack ? 1 : distance < at - ai.RangeSlack * 2 ? -0.5 : 0;
                }
                else
                {
                    double far = Js.Max(line.Value, HeadReach(t, fighter, opponent));
                    double at = (line.Value + far) / 2;
                    double band = (far - line.Value) / 4;
                    fighter.Move = distance > at + band ? 1 : distance < at - band ? -0.5 : 0;
                }
                return true;
            }
            if (CatchBreath(d, world, fighter, opponent, distance, dt)) return distance <= myRange + ai.RangeSlack;
            bool outreaching = !wary && !Relentless(d, world.Tables, fighter) && Held(fighter) && Wounding.ReachOf(fighter) - Wounding.ReachOf(opponent) > blade.OutreachedBy;
            if (outreaching) return HoldTheRange(d, world, fighter, opponent, distance, cadence, dt);
            void Start(string name, double length)
            {
                phase = fighter.AiCadence = new AiCadence { Name = name, T = 0, Length = length, ThrownAtStart = fighter.Stats.Thrown, BurstLeft = 0 };
                if (name == "work" && wary) world.Events.Add(new SimEvent { Time = world.Time, Kind = "surge", Fighter = fighter.Id, Style = fighter.Style, Effects = new List<string>() });
            }
            if (fighter.Body.Gear.Machine || Relentless(d, world.Tables, fighter))
            {
                wary = false;
                if (phase?.Name != "work") Start("work", double.PositiveInfinity);
            }
            if (phase == null) Start(wary ? "move" : "work", PhaseLength(random, wary ? cadence.Move : cadence.Work));
            phase.T += dt;
            bool offLine = false;
            if (Held(opponent))
            {
                double[] toMe = V3.Normalize(V3.Sub(Fighters.Point(fighter.X, P.Pelvis), Fighters.Point(opponent.X, P.Pelvis)));
                double[] dir = opponent.Weapon.Dir;
                offLine = (dir[0] * toMe[0] + dir[2] * toMe[2]) / Js.Or(JsMath.Hypot(dir[0], dir[2]), 1) < ai.OpeningAngle;
            }
            bool recovering = (opponent.Punch != null && opponent.Punch.T > N(opponent.Punch.Spec.ExtendUntil)) || (opponent.Committed ?? double.NaN) > 0 || opponent.Defence?.Name == "stepBack" || offLine;
            double approach = Js.Max(0.3, 1 + Js.Min(0, cadence.Nerve) * ai.Confidence.Pressure * 0.5);
            if (phase.Name == "move")
            {
                bool drawing = wary && phase.T > phase.Length && !recovering && WaitsOnPoint(d, world, fighter, opponent, phase);
                double hold = wary ? (drawing ? HeadReach(t, opponent, fighter) - ai.PointInLine.Draw : safe) : range;
                if (distance < hold - blade.Slack) fighter.Move = wary ? -1 : -0.7;
                else if (distance > hold + blade.Slack) fighter.Move = (wary ? 0.6 : 1) * approach;
                else fighter.Move *= JsMath.Exp(-dt * 4);
                fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? double.NaN) + OwnWay(fighter) * cadence.Mobility + UphillStrafe(d, fighter, opponent) * cadence.Mobility));
                bool met = pressing && ai.Press.Meet && (recovering || distance <= (wary ? myRange : range) + ai.RangeSlack);
                bool opening = met || (recovering && (phase.OnPoint == true || random.Next() < cadence.Opening * dt * 10));
                if (((phase.T > phase.Length && !drawing) || opening) && fighter.Stamina > (wary ? 0.3 : 0.15)) Start("work", wary ? blade.SurgeSeconds : PhaseLength(random, cadence.Work));
                return false;
            }
            if (phase.Name == "retreat")
            {
                fighter.Move = -blade.RetreatSpeed;
                if (distance > safe || !wary) Start("move", PhaseLength(random, cadence.Move));
                return false;
            }
            if (wary)
            {
                fighter.Move = distance > myRange * 0.85 ? blade.SurgeSpeed : 0.4;
                fighter.Strafe = 0;
                double thrown = fighter.Stats.Thrown - phase.ThrownAtStart;
                bool hit = (fighter.AiLastHit ?? double.NegativeInfinity) > world.Time - phase.T;
                if (!(phase.BurstSize.HasValue && Truthy(phase.BurstSize.Value))) phase.BurstSize = 1 + System.Math.Floor(random.Next() * (1 + 3 * cadence.Burst));
                if ((thrown >= phase.BurstSize && fighter.Punch == null) || phase.T > phase.Length || hit) Start("retreat", 0);
                fighter.Cooldown = Js.Min(fighter.Cooldown, ai.Cadence.BurstGap);
                return true;
            }
            double workRange = range - ai.Confidence.Closer * Js.Max(0, cadence.Nerve);
            if (distance > workRange + ai.RangeSlack) fighter.Move = approach * Js.Min(1, ai.ApproachFloor + (distance - workRange) / ai.ApproachBrake);
            else if (distance < workRange - ai.RangeSlack * 2 && fighter.Clinch == null) fighter.Move = Relentless(d, world.Tables, fighter) ? 0 : -0.7;
            else fighter.Move *= JsMath.Exp(-dt * 4);
            double[] away = { HipX(opponent) - HipX(fighter), HipZ(opponent) - HipZ(fighter) };
            double[] rv = opponent.RootVelocity;
            bool giving = ((rv != null && rv.Length > 0 ? rv[0] : 0) * away[0] + (rv != null && rv.Length > 1 ? rv[1] : 0) * away[1]) / Js.Max(1e-6, distance) > 0.2;
            if (pressing && giving && distance > workRange + ai.RangeSlack && distance < workRange + ai.Press.ChaseWithin) fighter.Move = Js.Max(fighter.Move, ai.Press.Chase * approach);
            if (fighter.Stamina < 0.25 && distance < range + 0.4 && !Relentless(d, world.Tables, fighter)) fighter.Move = -0.6;
            if (phase.T > phase.Length && fighter.Punch == null && !(fighter.AiCombo != null && fighter.AiCombo.Count > 0)) Start("move", PhaseLength(random, cadence.Move));
            return true;
        }

        // ---- ai.js:2721 catchBreath, :2751 holdTheRange ----------------------------------------------------------------------------------

        /// <summary>Getting his wind (AI.breather): blown and out of danger, he stands off out of his man's reach till his stamina is back.</summary>
        public static bool CatchBreath(AiData d, World world, Fighter fighter, Fighter opponent, double distance, double dt)
        {
            if (fighter.Body.Gear.Machine || Relentless(d, world.Tables, fighter) || fighter.Player == true) return false;
            var ai = d.Ai.Ai;
            var spec = ai.Breather;
            if (fighter.AiBreather != null && fighter.Stamina >= spec.Until)
            {
                fighter.AiBreather = null;
                fighter.JsSet("aiBreather");
                fighter.AiCadence = null;
                fighter.JsSet("aiCadence");
                return false;
            }
            if (fighter.AiBreather == null)
            {
                bool spent = fighter.Stamina < spec.Below + spec.Hot * HeatFns.HeatStrain(world.Tables.Config, fighter);
                bool danger = (opponent.Punch != null && opponent.Punch.Target == fighter.Id) || fighter.Clinch != null || (opponent.Clinch != null && opponent.Clinch.Target == fighter.Id);
                if (!spent || danger) return false;
                fighter.AiBreather = new AiBreather { Since = world.Time };
            }
            double safe = Wounding.ReachOf(opponent) + fighter.Body.Lengths.HeadRadius + spec.Margin;
            if (distance < safe - ai.Blade.Slack) fighter.Move = -spec.Pace;
            else if (distance > safe + ai.Blade.Slack) fighter.Move = 0.3;
            else fighter.Move *= JsMath.Exp(-dt * 4);
            fighter.Strafe = 0;
            fighter.Running = false;
            return true;
        }

        /// <summary>The longer weapon's footwork (AI.range): just outside his reach, well inside mine; a burst as he comes in; ground given.</summary>
        public static bool HoldTheRange(AiData d, World world, Fighter fighter, Fighter opponent, double distance, CadenceRates cadence, double dt)
        {
            var ai = d.Ai.Ai;
            var spec = ai.Range;
            double mine = Wounding.ReachOf(fighter) + opponent.Body.Lengths.HeadRadius;
            double his = Wounding.ReachOf(opponent) + fighter.Body.Lengths.HeadRadius;
            StyleSpec style = fighter.Style != null && world.Tables.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec found) ? found : null;
            double hold = Js.Max(Js.Min(mine - (style?.RangeInside ?? spec.Inside), Js.Max(his + spec.Outside, mine * 0.6)), mine * (style?.KeepPoint ?? 0));
            if (distance < his) fighter.Move = -1;
            else if (distance < hold - ai.Blade.Slack) fighter.Move = -0.6;
            else if (distance > hold + ai.Blade.Slack) fighter.Move = 0.8;
            else fighter.Move *= JsMath.Exp(-dt * 4);
            fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? double.NaN) + (OwnWay(fighter) + UphillStrafe(d, fighter, opponent)) * cadence.Mobility * 0.5));
            if (distance < hold - ai.Blade.Slack) GiveGround(d, world, fighter, opponent);
            double closing = (fighter.AiLastGap ?? distance) - distance;
            fighter.AiLastGap = distance;
            bool comingIn = distance < mine && (closing > spec.ClosingSpeed * dt || opponent.AiCadence?.Name == "work");
            bool fresh = false;
            if (comingIn && fighter.Punch == null && fighter.AiBurst == null && fighter.Stamina > (style?.BurstAbove ?? 0))
            {
                fighter.AiBurst = new AiBurst { Left = spec.BurstMin + System.Math.Floor(world.Rng.Next() * (1 + spec.BurstRange * cadence.Burst)) };
                fresh = true;
            }
            if (fighter.AiBurst != null)
            {
                fighter.Cooldown = Js.Min(fighter.Cooldown, ai.Cadence.BurstGap);
                // (`aiBurst.thrown === undefined`: only a burst made just now has none; a kept one had it set in the think that made it.)
                if (fresh) fighter.AiBurst.Thrown = fighter.Stats.Thrown;
                if (fighter.Stats.Thrown - fighter.AiBurst.Thrown >= fighter.AiBurst.Left || distance > mine + 0.3)
                {
                    fighter.AiBurst = null;
                    fighter.JsSet("aiBurst");
                }
            }
            return true;
        }

        // ---- ai.js:2792 pointGap, :2818 giveGround, :2840 pressOn, :2867 makeRoom, :2921 plantNearPoint -------------------------------------

        /// <summary>How far (m) his man stands beyond where his long weapon begins to strike (pointRoomOf); null for a short one.</summary>
        public static double? PointGap(Tables t, Fighter fighter, Fighter opponent)
        {
            double? line = PointRoomOf(t, fighter, opponent);
            if (line == null) return null;
            return JsMath.Hypot(HipX(opponent) - HipX(fighter), HipZ(opponent) - HipZ(fighter)) - line.Value;
        }

        /// <summary>Giving ground with the longer weapon (AI.giveGround): back and off his man's line; at a wall, along it to the open side.</summary>
        public static void GiveGround(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.GiveGround;
            if (fighter.Slot != null || fighter.Clinch != null || fighter.Move >= 0) return;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            double[] away = { at[0] - HipX(opponent), at[2] - HipZ(opponent) };
            double length = Js.Or(JsMath.Hypot(away[0], away[1]), 1);
            double[] back = { away[0] / length, away[1] / length };
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            AiGive recent = fighter.AiGive != null && world.Time - fighter.AiGive.Seen < 0.5 ? fighter.AiGive : null;
            double sign = recent?.Sign ?? OwnWay(fighter);
            double offLine = spec.OffLine * (0.5 + (fighter.Body.Skill ?? 0.5));
            if (WayBlocked(world, fighter, at, back[0], back[1], spec.WallProbe))
            {
                var clear = new List<double>();
                double[] both = { sign, -sign };
                for (int i = 0; i < both.Length; i++) if (!WayBlocked(world, fighter, at, left[0] * both[i], left[2] * both[i], spec.SideProbe)) clear.Add(both[i]);
                if (clear.Count > 0) sign = clear[0];
                fighter.Move = Js.Max(fighter.Move, -spec.AlongBack);
                fighter.Strafe = sign;
            }
            else
            {
                fighter.Strafe = Js.Max(-1, Js.Min(1, sign * offLine));
            }
            fighter.AiGive = new AiGive { Sign = sign, Seen = world.Time };
            fighter.JsSet("aiGive"); // ai.js:2837 (a first write: the key goes last)
        }

        /// <summary>A relentless man's footwork (AI.relentless): never back; pinned at a wall, out along it to the clear side.</summary>
        public static void PressOn(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Relentless;
            if (fighter.Move < 0) fighter.Move = 0;
            if (fighter.Clinch != null || opponent.State != "up") return;
            fighter.Move = Js.Max(fighter.Move, spec.Drive);
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            double[] away = { at[0] - HipX(opponent), at[2] - HipZ(opponent) };
            double length = Js.Or(JsMath.Hypot(away[0], away[1]), 1);
            double[] back = { away[0] / length, away[1] / length };
            if (!WayBlocked(world, fighter, at, back[0], back[1], spec.WallProbe)) return;
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            var sides = new List<double>();
            double[] signs = { 1, -1 };
            for (int i = 0; i < signs.Length; i++) if (!WayBlocked(world, fighter, at, left[0] * signs[i], left[2] * signs[i], spec.SideProbe)) sides.Add(signs[i]);
            if (sides.Count == 0) return;
            double sign = sides.Count == 1 ? sides[0] : (left[0] * back[0] + left[2] * back[1] <= 0 ? 1 : -1);
            fighter.Strafe = sign;
            fighter.Move = Js.Max(fighter.Move, spec.OutPace);
            fighter.AiUnpinned = world.Time;
            fighter.JsSet("aiUnpinned");
        }

        /// <summary>A long weapon's room (AI.pointRoom): his man inside its striking part, he gives ground and holds its head's blows a while.</summary>
        public static bool MakeRoom(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.PointRoom;
            double? gap = opponent.State == "up" && fighter.Clinch == null && fighter.Mount == null ? PointGap(world.Tables, fighter, opponent) : null;
            AiRoom kept = fighter.AiRoom != null && world.Time - fighter.AiRoom.Seen <= spec.Forget ? fighter.AiRoom : null;
            if (gap == null || gap.Value >= (kept != null && !HeldByMine(world, fighter, opponent) ? spec.Room : 0))
            {
                fighter.AiRoom = null;
                fighter.JsSet("aiRoom");
                return false;
            }
            fighter.AiRoom = new AiRoom { Since = kept?.Since ?? world.Time, Seen = world.Time };
            Formation formation = fighter.Slot != null ? FormationOf(world, fighter) : null;
            if (formation != null && -FormationFns.AheadOfSlot(fighter, formation) >= spec.RankGive) return false;
            fighter.Move = Js.Min(fighter.Move, -spec.Pace);
            fighter.Running = false;
            GiveGround(d, world, fighter, opponent);
            return world.Time - fighter.AiRoom.Since < (gap.Value < -spec.Deep ? spec.DeepPatience : spec.Patience);
        }

        /// <summary>A blow of the weapon's head just begun with his man within `lungeFrom` of where it strikes: made planted (AI.pointRoom).</summary>
        public static void PlantNearPoint(AiData d, Tables t, Fighter fighter, Fighter opponent)
        {
            if (fighter.Punch == null || !StrikesWithHead(t, fighter.Punch.TypeValue)) return;
            double? gap = PointGap(t, fighter, opponent);
            if (gap != null && gap.Value < d.Ai.Ai.PointRoom.LungeFrom) fighter.Punch.Planted = true;
        }

        // ---- ai.js:2932 nextGap ---------------------------------------------------------------------------------------------------------

        /// <summary>The rest after an attack (AI.cadence): in a burst hardly any; between bursts the style's, stretched by the burst drawn.</summary>
        public static double NextGap(AiData d, World world, Fighter fighter, StyleSpec style, StrategySpec plan, CadenceRates cadence)
        {
            var ai = d.Ai.Ai;
            Rng random = world.Rng;
            AiCadence phase = fighter.AiCadence;
            if (fighter.Body.Gear.Machine) return RestAfterAttack(d, fighter, style, random) * ai.Machine.Rest;
            if (Relentless(d, world.Tables, fighter)) return RestAfterAttack(d, fighter, style, random) * ai.Relentless.Rest;
            if (phase != null && phase.BurstLeft > 0)
            {
                phase.BurstLeft -= 1;
                return ai.Cadence.BurstGap;
            }
            double size = random.Next() < cadence.Burst ? 1 + System.Math.Floor(random.Next() * (1 + 3 * cadence.Burst)) : 0;
            if (phase != null) phase.BurstLeft = size;
            return RestAfterAttack(d, fighter, style, random) * N(plan.Tempo) * (1 + size * 0.6);
        }
    }
}
