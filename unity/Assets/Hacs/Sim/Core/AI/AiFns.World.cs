// src/ai.js's world-bound functions that today's engine types carry and that C8a left (slice C8b part 1, census class (b)): readers, the
// generator's users and the writers, line for line, in the source's order. The draws are the world's generator (world.Rng, world.random in
// the source), drawn where and as often as the source draws. Tables: d (AiData) for the AI cluster's, world.Tables or t for the engine's.
// Waiting here (scratchpad c8a/CENSUS.md says on what): seeingField, wayRound, waitingTurn, shakeComrades (crowdgrid.js over the engine's World,
// C7.1), perceivedBy (the view perceptionOf makes), roundFallen (STEPOVER, C7.5d), clashStrength (SimEvent.along untyped).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js cadenceOf's result: the rhythm he works and moves to (a local object of the source, never kept on the world).</summary>
    public struct CadenceRates
    {
        public double Work;
        public double Move;
        public double Burst;
        public double Mobility;
        public double Opening;
        public double Nerve;
    }

    public static partial class AiFns
    {
        private static bool Truthy(OrderedMap<string, double> map, string key) => map.TryGetValue(key, out double value) && Truthy(value);

        private static double HipX(Fighter f) => f.X[P.Pelvis * 3];

        private static double HipZ(Fighter f) => f.X[P.Pelvis * 3 + 2];

        private static bool Held(Fighter f) => f.Weapon != null && f.Weapon.Held;

        // ---- ai.js:862 chooseStrategy ------------------------------------------------------------------------------------------------------

        /// <summary>His plan for the bout (STRATEGIES): kept a while, flipped when he is hurt or his man is, else drawn by weight.</summary>
        public static StrategySpec ChooseStrategy(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            Tables t = world.Tables;
            var ai = d.Ai.Ai;
            bool hurt = fighter.Hurt > 0;
            bool finishing = opponent.Hurt > 0 || opponent.State == "rising";
            fighter.AiStrategyFor = (fighter.AiStrategyFor ?? 0) - dt;
            fighter.JsSet("aiStrategyFor");
            bool held = world.Time - (fighter.AiStrategySince ?? double.NegativeInfinity) < ai.StrategyMinimum;
            string next = null;
            if (hurt && fighter.AiStrategy != "outboxer" && !held) next = "outboxer";
            else if (!hurt && finishing && !(fighter.AiStrategy == "pressure" || fighter.AiStrategy == "brawler") && !held) next = world.Rng.Next() < 0.5 ? "pressure" : "brawler";
            else if (string.IsNullOrEmpty(fighter.AiStrategy) || fighter.AiStrategyFor <= 0)
            {
                TableMap<double> pressed = ai.Press.On ? ai.Press.Plans : null;
                StyleSpec style = t.Moves.Styles[fighter.Style];
                var weights = new OrderedMap<string, double>(jsObjectKeys: true);
                OrderedMap<string, StrategySpec> plans = t.Moves.Strategies;
                for (int slot = 0; slot < plans.Slots; slot++)
                {
                    if (!plans.TryAt(slot, out string key, out StrategySpec plan)) continue;
                    double own = style.Plans != null && style.Plans.TryGetValue(key, out double p) ? p : 1;
                    double press = pressed != null && pressed.TryGetValue(key, out double q) ? q : 1;
                    weights[key] = (plan.Weight ?? double.NaN) * own * press;
                }
                next = PickWeighted(weights, world.Rng);
            }
            if (next != null)
            {
                if (next != fighter.AiStrategy) world.Events.Add(new SimEvent { Time = world.Time, Kind = "strategy", Fighter = fighter.Id, Strategy = next, Effects = new List<string>() });
                fighter.AiStrategy = next;
                fighter.JsSet("aiStrategy");
                fighter.AiStrategyFor = ai.StrategySeconds + world.Rng.Next() * ai.StrategyRange;
                fighter.JsSet("aiStrategyFor");
                fighter.AiStrategySince = world.Time;
                fighter.JsSet("aiStrategySince");
            }
            return fighter.AiStrategy != null && t.Moves.Strategies.TryGetValue(fighter.AiStrategy, out StrategySpec chosen) ? chosen : null;
        }

        // ---- ai.js:925 menAround, :1084 thinkSlot, :1090 owedBeforeSlot ---------------------------------------------------------------------

        /// <summary>The men (indices) within `radius` of (x, z) on one of the think's floor grids, or null outside a think (seeingField).</summary>
        public static List<double> MenAround(AiData d, World world, FloorGrid grid, double x, double z, double radius, bool sorted = true) =>
            world.Engine.Ai.FieldSeen == world ? Timers.GridAround(grid, x, z, radius + d.Ai.Ai.FieldSlack, sorted) : null;

        /// <summary>Whether this step is his to think a slow thought on, once every `every` s, the men's turns spread over the steps.</summary>
        public static bool ThinkSlot(World world, Fighter fighter, double every, double dt)
        {
            double steps = Js.Max(1, Js.Round(every / dt));
            return ((world.Steps ?? 0) + fighter.Id) % steps == 0;
        }

        /// <summary>The time since his last slot (s): the share of `every` he has waited.</summary>
        public static double OwedBeforeSlot(World world, Fighter fighter, double every, double dt)
        {
            double steps = Js.Max(1, Js.Round(every / dt));
            return (((world.Steps ?? 0) + fighter.Id + steps - 1) % steps) * dt;
        }

        // ---- ai.js:1195 doctrineMiddle, :1216 appointGeneral, :1326 nearestTo, :1486 holdsFire --------------------------------------------

        /// <summary>The middle (x, y, z) of a side's men standing and unbroken, its foot if it has any, or null.</summary>
        public static double[] DoctrineMiddle(List<Fighter> side)
        {
            var up = new List<Fighter>();
            for (int i = 0; i < side.Count; i++) if (side[i].State == "up" && side[i].Panicked != true) up.Add(side[i]);
            var foot = new List<Fighter>();
            for (int i = 0; i < up.Count; i++) if (up[i].Mount == null) foot.Add(up[i]);
            List<Fighter> men = foot.Count > 0 ? foot : up;
            if (men.Count == 0) return null;
            var sum = new double[] { 0, 0, 0 };
            for (int m = 0; m < men.Count; m++) for (int axis = 0; axis < 3; axis += 1) sum[axis] += men[m].X[P.Pelvis * 3 + axis];
            return new[] { sum[0] / men.Count, sum[1] / men.Count, sum[2] / men.Count };
        }

        /// <summary>Makes `fighter` his side's general (world.generals' entry), or none, and tells of it.</summary>
        public static void AppointGeneral(World world, General entry, Fighter fighter, string how)
        {
            entry.Id = fighter?.Id;
            if (fighter != null) world.Events.Add(new SimEvent { Time = world.Time, Kind = "newGeneral", Fighter = fighter.Id, Effects = new List<string> { how } });
        }

        /// <summary>The man of `fighters` nearest the point (x, _, z), or null.</summary>
        public static Fighter NearestTo(List<Fighter> fighters, double[] at)
        {
            Fighter nearest = null;
            double least = double.PositiveInfinity;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter fighter = fighters[i];
                double distance = JsMath.Hypot(HipX(fighter) - at[0], HipZ(fighter) - at[2]);
                if (distance < least)
                {
                    least = distance;
                    nearest = fighter;
                }
            }
            return nearest;
        }

        /// <summary>A squad's gunner in front holds his fire till they are within his reload's run (DRILL.runIn), the volley not yet called.</summary>
        public static bool HoldsFire(AiData d, Fighter fighter, Formation formation, double distance)
        {
            WeaponShot shot = fighter.Weapon.Spec.Shot;
            if (formation.Drill.Squad != true || shot == null || fighter.InFront != true || formation.VolleyAt != null) return false;
            return distance < shot.ReloadSeconds * d.Formation.Drill.RunIn;
        }

        // ---- ai.js:1609 keepElbowRoom -------------------------------------------------------------------------------------------------------

        /// <summary>He sidesteps off a comrade too close (AI.elbowRoom) and does not walk into one before him.</summary>
        public static void KeepElbowRoom(AiData d, World world, Fighter fighter)
        {
            if (fighter.State != "up" || fighter.Mount != null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.GoTo != null || fighter.Panicked == true || fighter.Crawling == true) return;
            if (fighter.Leaning == world.Time) return;
            var spec = d.Ai.Ai.ElbowRoom;
            double room = spec.Room * world.Tables.Config.Spacing.Foot;
            double x = HipX(fighter);
            double z = HipZ(fighter);
            double aheadX = JsMath.Cos(fighter.Yaw), aheadZ = -JsMath.Sin(fighter.Yaw);
            double leftX = JsMath.Sin(fighter.Yaw), leftZ = JsMath.Cos(fighter.Yaw);
            double strafe = 0;
            double hold = 0;
            // (In a think: the men the grid holds near, in index order as the grid gives them, kept only where not provably `room` or more away; the rest
            // would have been skipped after their Hypot. The grid's list is gathered sorted, as before: it is left so, in the grid.)
            List<double> near = MenAround(d, world, world.Engine.Ai.NearGrid, x, z, room);
            double[] picked = null;
            int count = world.Fighters.Count;
            if (near != null)
            {
                AiScratch scratch = world.Engine.Ai.Scratch;
                int most = near.Count;
                double[] from = scratch.KeptFrom;
                if (from == null || from.Length < most) from = scratch.KeptFrom = new double[most < 256 ? 256 : most * 2];
                double reachLimit = room > 0 && room < 1e9 ? room * (1 + 1e-9) : double.PositiveInfinity;
                reachLimit *= reachLimit;
                int kept = 0;
                for (int n = 0; n < most; n++)
                {
                    Fighter mate = world.Fighters[(int)near[n]];
                    double offX = HipX(mate) - x, offZ = HipZ(mate) - z;
                    if (offX * offX + offZ * offZ > reachLimit) continue;
                    from[kept++] = near[n];
                }
                picked = from;
                count = kept;
            }
            for (int n = 0; n < count; n++)
            {
                Fighter mate = world.Fighters[picked != null ? (int)picked[n] : n];
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State != "up" || mate.Mount != null || mate.Dormant == true || mate.Hidden == true) continue;
                double dx = HipX(mate) - x;
                double dz = HipZ(mate) - z;
                double apart = JsMath.Hypot(dx, dz);
                if (apart >= room) continue;
                double share = 1 - apart / room;
                double across = dx * leftX + dz * leftZ;
                double along = dx * aheadX + dz * aheadZ;
                double away = Math.Abs(across) > 0.05 ? -Js.Sign(across) : fighter.Id % 2 != 0 ? 1 : -1;
                strafe += away * share;
                if (along > Math.Abs(across)) hold = Js.Max(hold, share);
            }
            if (strafe == 0 && hold == 0) return;
            fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? 0) + spec.Push * strafe));
            if (fighter.WaitingAt == world.Time)
            {
                if (hold > 0) fighter.Move = Js.Min(fighter.Move, Js.Max(-1, 1 - spec.Queue * hold));
            }
            else if (fighter.Move > 0) fighter.Move *= 1 - spec.Hold * hold;
        }

        // ---- ai.js:1720 strayFromLeader, :1729 fromMyLeader --------------------------------------------------------------------------------

        /// <summary>How far past his leader's reach (AI.cohesion: more for more men standing) the point `at` is (m), 0 within it or with none.</summary>
        public static double StrayFromLeader(AiData d, World world, Fighter fighter, double[] at)
        {
            var spec = d.Ai.Ai.Cohesion;
            Leader side = null;
            if (world.Leaders != null) world.Leaders.TryGetValue(fighter.Corner, out side);
            if (side == null || (side.General ?? side.LeaderValue) == fighter) return 0;
            double distance = JsMath.Hypot(side.At[0] - at[0], side.At[1] - at[1]);
            return Js.Max(0, distance - spec.Radius - spec.RadiusPerSqrt * JsMath.Sqrt(side.Standing));
        }

        /// <summary>How far `other` is from his side's leader (m), 0 with none or if he leads.</summary>
        public static double FromMyLeader(World world, Fighter fighter, Fighter other)
        {
            Leader side = null;
            if (world.Leaders != null) world.Leaders.TryGetValue(fighter.Corner, out side);
            if (side == null || (side.General ?? side.LeaderValue) == fighter) return 0;
            return JsMath.Hypot(HipX(other) - side.At[0], HipZ(other) - side.At[1]);
        }

        // ---- ai.js:1822 pickDefence --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The defence he answers `incoming` with, by name, drawn from his style's weights (DEFENCES names: the S5 seam): a long point, a heavy
        /// blow, the zone and the blow's path and limb change the weights.
        /// </summary>
        public static string PickDefence(AiData d, StyleSpec style, Punch incoming, Rng random, double heavy = 0, bool longPoint = false, bool beats = false, double willing = 1)
        {
            var ai = d.Ai.Ai;
            var answers = new OrderedMap<string, double>(jsObjectKeys: true);
            if (style.Defences != null)
                for (int slot = 0; slot < style.Defences.Slots; slot++)
                    if (style.Defences.TryAt(slot, out string key, out double weight)) answers[key] = weight;
            if (Truthy(answers, "weaponBlock")) answers["weaponBlock"] *= willing;
            if (beats)
            {
                answers.Remove("guard");
                answers.Remove("weaponBlock");
                answers.Remove("parry");
                if (!answers.ContainsKey("stepBack")) answers["stepBack"] = 0.25;
            }
            MoveSpec spec = incoming.Spec;
            if (longPoint)
            {
                var offLine = ai.OffLine;
                answers["sidestep"] = offLine.Sidestep;
                if (Truthy(answers, "stepBack")) answers["stepBack"] *= offLine.StepBack;
                if (Truthy(answers, "guard")) answers["guard"] *= offLine.Guard;
                answers.Remove("slip");
                answers.Remove("roll");
                answers.Remove("leanBack");
                return PickWeighted(answers, random) ?? "sidestep";
            }
            if (heavy > 0)
            {
                var evade = ai.EvadeHeavy;
                answers["stepBack"] = (answers.TryGetValue("stepBack", out double stepBack) ? stepBack : 0.25) * (1 + (evade.Move - 1) * heavy);
                if (incoming.Zone == "head")
                {
                    answers["slip"] = (answers.TryGetValue("slip", out double slip) ? slip : 0.25) * (1 + (evade.Move - 1) * heavy);
                    answers["leanBack"] = (answers.TryGetValue("leanBack", out double leanBack) ? leanBack : 0.2) * (1 + (evade.Move - 1) * heavy);
                }
                if (Truthy(answers, "guard")) answers["guard"] *= 1 - (1 - evade.Block) * heavy;
                if (Truthy(answers, "weaponBlock")) answers["weaponBlock"] *= 1 - (1 - evade.Block) * heavy;
                if (Truthy(answers, "parry")) answers["parry"] *= 1 - (1 - evade.Block) * heavy;
            }
            if (incoming.Zone == "legs") return Truthy(answers, "check") ? "check" : Truthy(answers, "stepBack") ? "stepBack" : "guard";
            if (incoming.Zone != "head")
            {
                answers.Remove("slip");
                answers.Remove("roll");
            }
            else if (spec.Path == "hook" && Truthy(answers, "roll") && random.Next() < 0.8) return "roll";
            else if (spec.Path == "straight" || spec.Path == "upper")
            {
                answers.Remove("roll");
                if (Truthy(answers, "slip")) answers["slip"] *= ai.SlipPreference;
            }
            if (spec.Limb.EndsWith("Foot", StringComparison.Ordinal))
            {
                answers.Remove("slip");
                answers.Remove("roll");
                answers.Remove("parry");
                answers.Remove("check");
            }
            else
            {
                answers.Remove("check");
                if (!spec.Limb.EndsWith("Hand", StringComparison.Ordinal)) answers.Remove("parry");
            }
            return PickWeighted(answers, random) ?? "guard";
        }

        // ---- ai.js:2001 giveUpGuard, :2056 leavesHeld, :2279 shootsAt -----------------------------------------------------------------------

        /// <summary>He lets his held guard go.</summary>
        public static void GiveUpGuard(Fighter fighter)
        {
            fighter.GuardHeld = false;
            fighter.GuardUntil = null;
            fighter.JsSetUndefined("guardUntil");
            fighter.Defence = null;
            fighter.JsSet("defence");
        }

        /// <summary>A squad's short arm leaves a man held on his side's brush to its long arms (AI.squad.longFrom).</summary>
        public static bool LeavesHeld(AiData d, World world, Fighter fighter, Fighter other)
        {
            if (other.Caught == null || fighter.Slot == null || fighter.Holding.Kind != JsKind.Undefined || world.Fighters[(int)other.Caught.By].Corner != fighter.Corner) return false;
            Formation formation = null;
            if (world.Formations != null && fighter.Formation != null) world.Formations.TryGetValue(fighter.Formation, out formation);
            return formation != null && formation.Drill.Squad == true && Wounding.ReachOf(fighter) < d.Ai.Ai.Squad.LongFrom;
        }

        /// <summary>Whether he shoots: a shooting style with a ranged weapon in hand, not spent.</summary>
        public static bool ShootsAt(Tables t, Fighter man) =>
            man.Style != null && t.Moves.Styles.TryGetValue(man.Style, out StyleSpec style) && style.Ranged != null && Held(man) && man.Weapon.Spec.Ranged == true && man.Weapon.Spent != true;

        // ---- ai.js:2308 feel, :2365 outreached ---------------------------------------------------------------------------------------------

        /// <summary>A blow to a head felt and dealt (aiFelt, aiDealt): its jolt over the chin it met, summed and counted.</summary>
        public static void Feel(World world, Fighter fighter, SimEvent e)
        {
            if (e.Kind != "landed" || !IsText(e.Target, "head") || !(e.HeadDeltaV.HasValue && Truthy(e.HeadDeltaV.Value))) return;
            Tables t = world.Tables;
            if (e.Defender == fighter.Id)
            {
                AiFelt memory = fighter.AiFelt;
                fighter.AiFelt = new AiFelt { Sum = (memory?.Sum ?? 0) + e.HeadDeltaV.Value / Wounding.ChinNow(t, fighter), Count = (memory?.Count ?? 0) + 1 };
            }
            if (e.Attacker == fighter.Id)
            {
                AiDealt memory = fighter.AiDealt;
                fighter.AiDealt = new AiDealt { Sum = (memory?.Sum ?? 0) + e.HeadDeltaV.Value / Wounding.ChinNow(t, world.Fighters[(int)e.Defender.Value]), Count = (memory?.Count ?? 0) + 1 };
            }
        }

        private static bool IsText(JsValue value, string text) => value.Kind == JsKind.String && value.Text == text;

        /// <summary>Whether the man outreaches him: much the longer reach, or a sharp blade he has none as long against.</summary>
        public static bool Outreached(AiData d, Fighter fighter, Fighter opponent)
        {
            if (opponent.Caught != null) return false;
            WeaponSpec theirs = Held(opponent) ? Wounding.FullSpec(opponent.Weapon) : null;
            WeaponSpec mine = Held(fighter) ? Wounding.FullSpec(fighter.Weapon) : null;
            if (Wounding.ReachOf(opponent) - Wounding.ReachOf(fighter) > d.Ai.Ai.Blade.OutreachedBy) return true;
            bool sharp = theirs != null && SharpMix(theirs.Harm);
            return sharp && !(mine != null && N(mine.Length) >= N(theirs.Length) - 0.1);
        }

        /// <summary>`Object.values(harm).some((mix) => (mix.cut ?? 0) + (mix.pierce ?? 0) > 0.3)`: a harm with an edge or a point to it (no harm: a TypeError, as Object.values(undefined)).</summary>
        private static bool SharpMix(WeaponHarm harm)
        {
            if (harm == null) throw new InvalidOperationException("TypeError: Object.values of undefined (ai.js:2371 outreached: a weapon with no harm)");
            if (harm.Has("swing") && (harm.Swing.Cut ?? 0) + (harm.Swing.Pierce ?? 0) > 0.3) return true;
            return harm.Has("thrust") && (harm.Thrust.Cut ?? 0) + (harm.Thrust.Pierce ?? 0) > 0.3;
        }

        // ---- ai.js:2458 switchMix, :2482 cadenceOf, :2543 comradeWentIn ---------------------------------------------------------------------

        /// <summary>A mixed fighter (STYLES[mixed].mix) changes his style now and then (AI.mix), between blows.</summary>
        public static void SwitchMix(AiData d, World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            string[] mix = fighter.Mixed != null && t.Moves.Styles.TryGetValue(fighter.Mixed, out StyleSpec mixed) ? mixed.Mix : null;
            if (mix == null || fighter.Punch != null || fighter.Clinch != null || Held(fighter)) return;
            fighter.MixFor = (fighter.MixFor ?? d.Ai.Ai.Mix.Seconds * (0.5 + world.Rng.Next())) - dt;
            fighter.JsSet("mixFor");
            if (fighter.MixFor > 0) return;
            var others = new List<string>();
            for (int i = 0; i < mix.Length; i++) if (mix[i] != fighter.Style) others.Add(mix[i]);
            double at = Math.Floor(world.Rng.Next() * others.Count);
            string next = at < others.Count ? others[(int)at] : null;
            fighter.Style = next;
            fighter.MixFor = d.Ai.Ai.Mix.Seconds * (0.5 + world.Rng.Next());
            fighter.JsSet("mixFor");
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "styleSwitch", Fighter = fighter.Id, Style = next, Effects = new List<string> { "switches to " + t.Moves.Styles[next].Label } });
        }

        /// <summary>His rhythm (AI.cadence): his style's, tilted by his plan, his temperament (drawn once, kept) and his nerve.</summary>
        public static CadenceRates CadenceOf(AiData d, World world, Fighter fighter, StyleSpec style, StrategySpec plan, double nerve)
        {
            var ai = d.Ai.Ai;
            if (fighter.Temperament == null)
            {
                double work = Trait(d, world.Rng);
                double move = Trait(d, world.Rng);
                double burst = Trait(d, world.Rng);
                double mobility = Trait(d, world.Rng);
                fighter.Temperament = new Temperament { Work = work, Move = move, Burst = burst, Mobility = mobility };
            }
            Temperament own = fighter.Temperament;
            StyleCadence cadence = style.Cadence;
            double baseWork = cadence?.Work ?? 1;
            double baseMove = cadence?.Move ?? 1;
            double baseBurst = cadence?.Burst ?? 0.5;
            double baseMobility = cadence?.Mobility ?? 0.5;
            StrategyCadence tilt = plan.Cadence;
            return new CadenceRates
            {
                Work = ai.Cadence.WorkSeconds * baseWork * (tilt?.Work ?? 1) * own.Work * JsMath.Exp(ai.Confidence.Cadence * nerve),
                Move = ai.Cadence.MoveSeconds * baseMove * (tilt?.Move ?? 1) * own.Move * JsMath.Exp(-ai.Confidence.Cadence * nerve),
                Burst = Js.Min(1, baseBurst * (tilt?.Burst ?? 1) * own.Burst),
                Mobility = Js.Min(1, baseMobility * (tilt?.Mobility ?? 1) * own.Mobility),
                Opening = ai.Cadence.OpeningChance * (tilt?.Opening ?? 1),
                Nerve = nerve,
            };
        }

        /// <summary>Whether a comrade beside him (AI.hesitation.beside) went in just now (`followFresh` s).</summary>
        public static bool ComradeWentIn(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.Hesitation;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other != fighter && other.Corner == fighter.Corner && other.State == "up" && world.Time - (other.ContactAt ?? double.NegativeInfinity) <= spec.FollowFresh
                    && JsMath.Hypot(HipX(other) - HipX(fighter), HipZ(other) - HipZ(fighter)) <= spec.Beside) return true;
            }
            return false;
        }

        // ---- ai.js:2705 waitsOnPoint, :2785 headReach, :2804 wayBlocked, :2902 chokeUp ---------------------------------------------------

        /// <summary>
        /// Whether he waits on a longer man's point in line (AI.pointInLine), decided once a phase by his reading. The fallback style `mix` is
        /// named here as in the source (a content key in the engine: findings).
        /// </summary>
        public static bool WaitsOnPoint(AiData d, World world, Fighter fighter, Fighter opponent, AiCadence phase)
        {
            Tables t = world.Tables;
            var spec = d.Ai.Ai.PointInLine;
            if (fighter.Player == true || opponent.State != "up" || opponent.Clinch != null || !Held(opponent) || phase.T - phase.Length > spec.Most) return false;
            if (Wounding.ReachOf(opponent) - Wounding.ReachOf(fighter) <= d.Ai.Ai.Blade.OutreachedBy) return false;
            StyleSpec style = StyleOrMix(t, opponent.Style);
            bool thrusts = false;
            for (int slot = 0; slot < style.Attacks.Slots && !thrusts; slot++)
                if (style.Attacks.TryAt(slot, out string name, out double _) && t.Moves.All.TryGetValue(name, out MoveSpec move) && move.Mode == "thrust" && StrikesWithHead(t, name)) thrusts = true;
            if (!thrusts) return false;
            if (phase.OnPoint == null) phase.OnPoint = world.Rng.Next() < ReadingOf(d, fighter) * spec.Wait;
            return phase.OnPoint.Value;
        }

        /// <summary>STYLES[key] ?? STYLES.mix.</summary>
        private static StyleSpec StyleOrMix(Tables t, string key) => key != null && t.Moves.Styles.TryGetValue(key, out StyleSpec style) ? style : t.Moves.Styles["mix"];

        /// <summary>How far his blows with the weapon's head reach (m), to the man's head: the longest of his style's.</summary>
        public static double HeadReach(Tables t, Fighter fighter, Fighter opponent)
        {
            WeaponSpec weapon = Held(fighter) ? fighter.Weapon.Spec : null;
            StyleSpec style = StyleOrMix(t, fighter.Style);
            double most = 0;
            for (int slot = 0; slot < style.Attacks.Slots; slot++)
                if (style.Attacks.TryAt(slot, out string name, out double _) && StrikesWithHead(t, name)) most = Js.Max(most, Moves.MoveRange(t.Moves.All[name], fighter.Body, weapon != null ? new MoveWeaponOf(weapon) : null));
            return most + opponent.Body.Lengths.HeadRadius;
        }

        /// <summary>
        /// A WeaponSpec as moves.js's IMoveWeapon (the fields moveRange reads), read through: the seam's note says WeaponSpec implements it (C6a),
        /// which it does not yet (findings). One per headReach call with a weapon in hand.
        /// </summary>
        internal sealed class MoveWeaponOf : IMoveWeapon
        {
            private readonly WeaponSpec _spec;
            public MoveWeaponOf(WeaponSpec spec) { _spec = spec; }
            public bool Ranged => _spec.Ranged == true;
            public double? StrikeFrom => _spec.StrikeFrom;
            public double? Reach => _spec.Reach;
            public double? Length => _spec.Length;
            public bool HasHalfSword => _spec.HalfSword != null;
            public double? HalfSwordAlong => _spec.HalfSword?.Along;
        }

        /// <summary>Whether `far` m along (dx, dz) from `at` is blocked: the ground between, his pen, or the floor's edge.</summary>
        public static bool WayBlocked(World world, Fighter fighter, double[] at, double dx, double dz, double far)
        {
            double[] to = { at[0] + dx * far, at[2] + dz * far };
            TerrainData terrain = world.Arena.Terrain;
            if (terrain != null && Terrain.RayBlocked(terrain, new[] { at[0], at[2] }, to, (fighter.Lift ?? 0) + 0.6)) return true;
            Pen pen = fighter.Spawn?.Pen;
            if (pen != null && (Math.Abs(to[0] - pen.At[0]) > pen.Size[0] / 2 || Math.Abs(to[1] - pen.At[1]) > pen.Size[1] / 2)) return true;
            return world.Arena.Open != true && (Math.Abs(to[0]) > world.Arena.HalfX || Math.Abs(to[1]) > world.Arena.HalfZ);
        }

        /// <summary>He chokes up on a thrusting weapon close in, and lets it out again with room (AI.chokeUp; weapon.chokeLead).</summary>
        public static void ChokeUp(AiData d, Tables t, Fighter fighter, Fighter opponent, double distance)
        {
            var spec = d.Ai.Ai.ChokeUp;
            Weapon weapon = fighter.Weapon;
            if (weapon == null) return;
            WeaponSpec gripBase = weapon.GripBase ?? weapon.Spec;
            double? lead = null;
            if (weapon.Held && weapon.BraceLead == null && opponent.State == "up")
                lead = ChokedLead(d, t, gripBase, fighter.Style != null && t.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec style) ? style : null);
            if (lead == null)
            {
                weapon.ChokeLead = null;
                weapon.JsSetUndefined("chokeLead");
                return;
            }
            double line = N(fighter.Body.Reach) + N(gripBase.StrikeFrom) + opponent.Body.Lengths.HeadRadius;
            if (distance < line - spec.Inside) { weapon.ChokeLead = lead; weapon.JsSet("chokeLead"); }
            else if (distance > line + spec.Room) { weapon.ChokeLead = null; weapon.JsSetUndefined("chokeLead"); }
        }

        // ---- ai.js:2991 surge, :3239 grantsQuarter, :3280 fallenSeen, :3467 knotWeight, :3474 strangeness, :3622 volleyFear ----------------

        /// <summary>His adrenaline rises (AI.adrenaline) as he puts a man down, is hit hard, staggered or maimed.</summary>
        public static void Surge(AiData d, Tables t, Fighter fighter, SimEvent e)
        {
            var spec = d.Ai.Ai.Adrenaline;
            double rise = 0;
            bool putDown = e.Kind == "knockout" || ((e.Kind == "landed" || e.Kind == "blocked") && AnyKnockdown(e.Effects));
            if (putDown && e.Attacker == fighter.Id) rise = spec.Knockdown;
            if (e.Defender == fighter.Id && fighter.State == "up")
            {
                double severity = e.Kind == "shot" || e.Kind == "arrow" ? (e.Harm ?? 0) * 2 : e.Kind == "landed" && IsText(e.Target, "head") ? (e.HarmDeltaV ?? e.HeadDeltaV ?? 0) / Wounding.ChinNow(t, fighter) : 0;
                if (severity > spec.HardFrom) rise = Js.Max(rise, spec.HardHit * Js.Min(2, severity - spec.HardFrom + 0.5));
            }
            if (e.Kind == "staggered" && e.Fighter == fighter.Id) rise = Js.Max(rise, spec.HardHit);
            if ((e.Kind == "severed" || e.Kind == "broken") && e.Fighter == fighter.Id && e.Joint != "neck") rise = Js.Max(rise, t.LeafBody.Maiming.Adrenaline);
            if (rise > 0) fighter.Adrenaline = Js.Min(1, (fighter.Adrenaline ?? 0) + rise * AdrenalineGain(fighter));
        }

        private static bool AnyKnockdown(List<string> effects)
        {
            if (effects == null) return false;
            for (int i = 0; i < effects.Count; i++) if (effects[i].StartsWith("knockdown", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Whether `captorCorner` spares him, drawn once (quarterOf) and kept (man.spared).</summary>
        public static bool GrantsQuarter(AiData d, World world, string captorCorner, Fighter man)
        {
            // (`man.spared ??= ...`: the key is added, or given its value, only where it held none.)
            if (man.Spared == null)
            {
                man.Spared = world.Rng.Next() < QuarterOf(d, world, captorCorner);
            }
            return man.Spared.Value;
        }

        /// <summary>How many of his side's fallen he sees near `at` (AI.morale), each by its worth, nearness and freshness.</summary>
        public static double FallenSeen(AiData d, World world, List<double[]> fallen, double[] at)
        {
            var spec = d.Ai.Ai.Morale;
            double sum = 0;
            if (fallen == null) return sum;
            foreach (double[] one in fallen) // js-for-of
            {
                double x = one[0];
                double z = one[1];
                double worth = one.Length > 2 ? one[2] : 1;
                bool timed = one.Length > 3;
                double apart = JsMath.Hypot(x - at[0], z - at[1]);
                if (apart >= spec.FallenWithin) continue;
                double near = apart <= spec.FallenNear ? 1 : 1 - (apart - spec.FallenNear) / (spec.FallenWithin - spec.FallenNear);
                double fresh = !timed ? 1 : Js.Max(0, 1 - (world.Time - one[3]) / spec.FallenFor);
                sum += worth * near * fresh;
            }
            return sum;
        }

        /// <summary>How fully `other` counts in a knot round (x, z) (AI.standing: whole within `group`, fading over `groupFade`).</summary>
        public static double KnotWeight(AiData d, Fighter other, double x, double z)
        {
            var spec = d.Ai.Ai.Standing;
            double apart = JsMath.Hypot(HipX(other) - x, HipZ(other) - z);
            return Js.Max(0, Js.Min(1, 1 - (apart - spec.Group) / spec.GroupFade));
        }

        /// <summary>How strange `what` is to his people (FACTIONS[faction].strangers: AI.shock.strange, else 1). The AI reads a game's table here (findings).</summary>
        public static double Strangeness(AiData d, Tables t, MemoTables memo, Fighter fighter, string what)
        {
            string faction = Outfits.FactionOf(t, memo, fighter.Body.Inputs);
            if (faction != null && t.Outfits.Factions.TryGetValue(faction, out FactionSpec spec) && spec.Strangers != null)
                for (int i = 0; i < spec.Strangers.Length; i++) if (spec.Strangers[i] == what) return d.Ai.Ai.Shock.Strange;
            return 1;
        }

        /// <summary>The fear a volley's shock puts in him (VOLLEY_SHOCK.fear), less for a skilled man (NEAR_MISS.steady.skill).</summary>
        public static double VolleyFear(World world, Fighter fighter)
        {
            if (!(fighter.VolleyShock > 0)) return 0;
            Tables t = world.Tables;
            return t.Shot.VolleyShock.Fear * Suppression.VolleyShockFelt(world, fighter) * (1 - t.Shot.NearMiss.Steady.Skill * (fighter.Body.Skill ?? 0.5));
        }

        // ---- ai.js:3665 enrage, :3735 leaveField, :3761 comeBack, :3873 standStill ---------------------------------------------------------

        /// <summary>He flies at the man who cut his comrade down (AI.rage).</summary>
        public static void Enrage(AiData d, World world, Fighter fighter, Fighter killer)
        {
            fighter.Rage = new Rage { Until = world.Time + d.Ai.Ai.Rage.Seconds, Target = killer.Id };
            fighter.JsSet("rage");
            fighter.RecoilUntil = Js.Min(fighter.RecoilUntil ?? 0, world.Time);
            fighter.JsSet("recoilUntil");
            fighter.Hesitant = null;
            fighter.JsSet("hesitant");
            fighter.Fear = 0;
            fighter.JsSet("fear");
            fighter.Focus = killer.Id;
            fighter.JsSet("focus");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "rage", Fighter = fighter.Id, Target = JsValue.Of(killer.Id), Effects = new List<string> { "goes for the man who cut his comrade down" } });
        }

        /// <summary>He is off the field: fled and out of the fight.</summary>
        public static void LeaveField(World world, Fighter fighter, string how)
        {
            fighter.Fled = true;
            fighter.Dormant = true;
            fighter.JsSet("dormant");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.Running = false;
            fighter.JsSet("running");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "fled", Fighter = fighter.Id, Effects = new List<string> { how } });
        }

        /// <summary>He rallies (AI.rout.rally): no longer broken, steadied a while, shaky a while longer.</summary>
        public static void ComeBack(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.Rout.Rally;
            fighter.Panicked = false;
            fighter.JsSet("panicked");
            fighter.Rallies = (fighter.Rallies ?? 0) + 1;
            fighter.Fear = Js.Min(fighter.Fear ?? 0, spec.Nerve);
            fighter.JsSet("fear");
            fighter.CalmFor = 0;
            fighter.JsSet("calmFor");
            fighter.SteadyUntil = world.Time + spec.SteadyFor;
            fighter.JsSet("steadyUntil");
            fighter.ShakyUntil = world.Time + spec.Shaky;
            fighter.JsSet("shakyUntil");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "rally", Fighter = fighter.Id, Effects = new List<string> { "comes back to the fight" } });
        }

        /// <summary>He stands where he is.</summary>
        public static void StandStill(Fighter fighter)
        {
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
        }

        // ---- ai.js:4041 breaks, :4051 followRate, :4060 followsRunners -----------------------------------------------------------------------

        /// <summary>Whether his fear past `breakAt` breaks him this step (AI.panic.rate, by how far past).</summary>
        public static bool Breaks(AiData d, World world, Fighter fighter, double breakAt, double dt) =>
            fighter.Fear > breakAt && world.Rng.Next() < d.Ai.Ai.Panic.Rate * ((fighter.Fear.Value - breakAt) / (1 - breakAt)) * dt;

        /// <summary>How readily (per s) he runs after his side's runners (AI.rout.follow): his fear past `from`, the runners he sees, less drilled.</summary>
        public static double FollowRate(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.Rout.Follow;
            Side side = null;
            if (world.Sides != null) world.Sides.TryGetValue(fighter.Corner, out side);
            if ((side?.Men ?? 0) < d.Ai.Ai.Rout.MinSide || (fighter.Fear ?? 0) <= spec.From) return 0;
            // (world.RoutByShare: the share of the men beside him who run, all of them the most that counted before.)
            double runners = world.RoutByShare ? spec.FollowMost * RunningShare(d, world, fighter, spec.Beside) : Js.Min(spec.FollowMost, RunnersSeen(d, world, fighter, spec.Beside));
            double afraid = (fighter.Fear.Value - spec.From) / (1 - spec.From);
            return spec.Rate * runners * afraid * (1 - spec.Discipline * DisciplineOf(world, fighter));
        }

        /// <summary>Whether he runs after the runners this step (followRate per s).</summary>
        public static bool FollowsRunners(AiData d, World world, Fighter fighter, double dt)
        {
            double rate = FollowRate(d, world, fighter);
            return rate > 0 && world.Rng.Next() < rate * dt;
        }

        // ---- ai.js:4215 leanForLane, :4270 heldTooLong, :4410 room, :4478 crawlTarget, :4596 pushCost ---------------------------------------

        /// <summary>He leans out of his place for a clear lane (DRILL.lean, at DRILL.leanPace): `blockedSide` is the way the lane is blocked (clearLane's `side`).</summary>
        public static void LeanForLane(AiData d, Fighter fighter, double blockedSide, double dt)
        {
            var drill = d.Formation.Drill;
            double lean = (fighter.Lean ?? 0) - blockedSide * drill.LeanPace * dt;
            fighter.Lean = Js.Max(-drill.Lean, Js.Min(drill.Lean, lean));
        }

        /// <summary>Whether a shot held too long behind a crowd (AI.holdShot) is given up (the weapon spent): `fouled` is shotFouled's reason, null for clear.</summary>
        public static bool HeldTooLong(AiData d, World world, Fighter fighter, string fouled)
        {
            if (string.IsNullOrEmpty(fouled))
            {
                fighter.HoldingShot = null;
                fighter.JsSetUndefined("holdingShot");
                return false;
            }
            if (fighter.HoldingShot == null)
            {
                fighter.HoldingShot = world.Time;
                fighter.JsSet("holdingShot");
            }
            if (fouled != "crowd" || world.Time - fighter.HoldingShot.Value < d.Ai.Ai.HoldShot || fighter.Weapon.Spec.Mounted == true) return false;
            fighter.Weapon.Spent = true;
            fighter.Weapon.JsSet("spent");
            fighter.HoldingShot = null;
            fighter.JsSetUndefined("holdingShot");
            return true;
        }

        /// <summary>His room to the floor's nearest edge (m).</summary>
        public static double Room(World world, double[] at) => Js.Min(world.Arena.HalfX - Math.Abs(at[0]), world.Arena.HalfZ - Math.Abs(at[1]));

        /// <summary>Where a crawling man makes for (AI.crawl.away), straight away, else (pressed) along the wall with the more room, or null.</summary>
        public static double[] CrawlTarget(AiData d, World world, double[] at, double[] away, bool pressed)
        {
            double halfX = world.Arena.HalfX;
            double halfZ = world.Arena.HalfZ;
            double margin = d.Ai.Ai.GunKite.WallMargin;
            double crawl = d.Ai.Ai.Crawl.Away;
            double length = JsMath.Hypot(away[0], away[1]);
            if (!Truthy(length)) length = 1;
            double[] ahead = { away[0] / length, away[1] / length };
            Func<double[], double[]> clamp = (way) => new[] { Js.Max(-(halfX - margin), Js.Min(halfX - margin, at[0] + way[0] * crawl)), 0, Js.Max(-(halfZ - margin), Js.Min(halfZ - margin, at[2] + way[1] * crawl)) };
            Func<double[], double> room = (point) => JsMath.Hypot(point[0] - at[0], point[2] - at[2]);
            double[] straight = clamp(ahead);
            if (room(straight) > crawl * 0.5) return straight;
            if (!pressed) return null;
            double[] best = null;
            double[][] ways = { new[] { -ahead[1], ahead[0] }, new[] { ahead[1], -ahead[0] } };
            for (int w = 0; w < ways.Length; w++)
            {
                double[] way = ways[w];
                double[] along = clamp(new[] { way[0] * 0.8 + ahead[0] * 0.2, way[1] * 0.8 + ahead[1] * 0.2 });
                if (room(along) > crawl * 0.5 && (best == null || room(along) > room(best))) best = along;
            }
            return best;
        }

        /// <summary>What `metres` more through mire costs him (physics/fieldworks.js slogCost at his pace, per metre), 0 on firm ground.</summary>
        public static double PushCost(Tables t, Fighter fighter, double metres)
        {
            double sunk = fighter.Mired?.Sunk ?? 0;
            if (sunk <= 0 || metres <= 0) return 0;
            double pace = t.Config.World.FootSpeed * fighter.Body.Gear.Foot;
            return (FieldWorks.SlogCost(t.Config, fighter, sunk, pace) / pace) * metres;
        }

        // ---- ai.js:5254 timedBeat, :5463 breakOff, :5692 restAfterAttack -------------------------------------------------------------------

        /// <summary>His beat timed to a blow (aiBeat): his held guard raised fresh as it comes, or the beat let go if the moment has passed.</summary>
        public static void TimedBeat(World world, Fighter fighter)
        {
            AiBeat timed = fighter.AiBeat;
            if (timed == null) return;
            bool raised = fighter.Defence?.Name == "weaponBlock" || (fighter.GuardHeld == true && fighter.Defence == null);
            if (fighter.State != "up" || fighter.GuardUp != true || !raised || timed.Striker.Punch != timed.Punch)
            {
                fighter.AiBeat = null;
                fighter.JsSet("aiBeat");
                return;
            }
            if (world.Time < timed.At) return;
            fighter.AiBeat = null;
            fighter.JsSet("aiBeat");
            fighter.GuardSince = world.Time;
        }

        /// <summary>He breaks off his own blow to meet `incoming` (AI.breakOff) when it would land first.</summary>
        public static void BreakOff(AiData d, Fighter fighter, Punch incoming)
        {
            Punch own = fighter.Punch;
            if (own.Heavy || own.Spec.Path == "aim" || own.Spec.Kind != "strike") return;
            double meet = d.Ai.Ai.BreakOff.Meet;
            Func<Punch, double> home = (punch) => meet * N(punch.Spec.ExtendUntil) - punch.Age;
            bool back = own.Age >= N(own.Spec.ExtendUntil);
            if (!back && home(incoming) + fighter.WaitsFor.Misjudged >= home(own)) return;
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
        }

        /// <summary>His rest after an attack (AI.restMin, restRange): longer tired, his style's tempo, shorter in a clinch.</summary>
        public static double RestAfterAttack(AiData d, Fighter fighter, StyleSpec style, Rng random)
        {
            double tired = 1.6 - fighter.Stamina * 0.6;
            return (d.Ai.Ai.RestMin + random.Next() * d.Ai.Ai.RestRange) * tired * (style.Tempo ?? 1) * (fighter.Clinch != null ? 0.4 : 1);
        }
    }
}
