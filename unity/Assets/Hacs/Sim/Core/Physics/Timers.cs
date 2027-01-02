// src/physics.js:6196-6589 (slice C7.3a): the nearest foe each man has (in a grid in a big fight), the floor grids the step's looks
// use, the blood a man loses, and every man's timers each step (updateTimers: strain, bleeding, cooldowns, stamina and its breath, the
// fall and the rise). Also the step's Begin phase (:5079-5081). Calls into other slices' code go through RootsFeetPlaceholders until
// the lead joins them. The source's module-level `foeGrid` (:6238) is the engine's PhysicsState.FoeGrid.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>spatialGrid's result (physics.js:6244-6268): its `near(index)`, over the cells its points were binned into.</summary>
    public sealed class SpatialGrid
    {
        private readonly List<double[]> _points;
        private readonly double _cell;
        private readonly OrderedMap<double, List<double>> _cells = new OrderedMap<double, List<double>>();

        private static double KeyOf(double cx, double cz) => cx * 4096 + cz;

        public SpatialGrid(List<double[]> points, double cell)
        {
            _points = points;
            _cell = cell;
            for (int index = 0; index < points.Count; index += 1)
            {
                double key = KeyOf(Math.Floor(points[index][0] / cell), Math.Floor(points[index][1] / cell));
                if (!_cells.ContainsKey(key)) _cells[key] = new List<double>();
                _cells[key].Add(index);
            }
        }

        /// <summary>`near(index)`: every other point within `cell` of point `index`, in index order (a new list).</summary>
        public List<double> Near(int index)
        {
            double x = _points[index][0], z = _points[index][1];
            double cx = Math.Floor(x / _cell);
            double cz = Math.Floor(z / _cell);
            var found = new List<double>();
            for (int dx = -1; dx <= 1; dx += 1)
            {
                for (int dz = -1; dz <= 1; dz += 1)
                {
                    if (!_cells.TryGetValue(KeyOf(cx + dx, cz + dz), out List<double> list)) continue;
                    for (int k = 0; k < list.Count; k += 1)
                    {
                        int other = (int)list[k];
                        if (other != index && JsMath.Pow(_points[other][0] - x, 2) + JsMath.Pow(_points[other][1] - z, 2) < _cell * _cell) found.Add(other);
                    }
                }
            }
            Js.StableSort(found, (a, b) => a - b);
            return found;
        }
    }

    public static class Timers
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>The Begin phase (physics.js:5079-5081): the step's stamp, each man's nearest foe, the world's step count.</summary>
        public static void Begin(World world)
        {
            world.Engine.Physics.StepStamp += 1;
            MeasureNearestFoes(world);
            world.Steps = (world.Steps ?? 0) + 1;
            // physics.js:5081, the key's first write
        }

        /// <summary>
        /// measureNearestFoes(world) (:6204): each man's nearest foe's distance (`nearestFoe`, m), as far as WORLD.runCarry.relaxFrom; beyond it,
        /// or not running, Infinity. A grid, not every pair, in a big fight.
        /// </summary>
        public static void MeasureNearestFoes(World world)
        {
            CfgWorld w = world.Tables.Config.World;
            List<Fighter> fighters = world.Fighters;
            double reach = w.RunCarry.RelaxFrom;
            int pelvis = P.Pelvis * 3;
            if (fighters.Count <= w.Tiers.Full)
            {
                for (int i = 0; i < fighters.Count; i += 1)
                {
                    Fighter fighter = fighters[i];
                    double nearest = double.PositiveInfinity;
                    for (int j = 0; j < fighters.Count; j += 1)
                    {
                        Fighter other = fighters[j];
                        if (!RootsFeetPlaceholders.Hostile(other, fighter) || other.State == FighterStates.Out || other.Dormant == true) continue;
                        nearest = Js.Min(nearest, JsMath.Hypot(other.X[pelvis] - fighter.X[pelvis], other.X[pelvis + 2] - fighter.X[pelvis + 2]));
                    }
                    fighter.NearestFoe = nearest;
                }
                return;
            }
            FloorGrid grid = FillGrid(world.Engine.Physics.FoeGrid, fighters, reach);
            for (int index = 0; index < fighters.Count; index += 1)
            {
                Fighter fighter = fighters[index];
                double nearest = double.PositiveInfinity;
                // Only a running or walking man's arms ask (see runCarry, walksFree).
                double[] rootVelocity = fighter.RootVelocity;
                if (fighter.Running != true && (rootVelocity != null ? JsMath.Hypot(rootVelocity[0], rootVelocity[1]) : 0) <= w.Gait.Walk.Slowest * w.RunCarry.WalkFrom)
                {
                    fighter.NearestFoe = double.PositiveInfinity;
                    continue;
                }
                List<double> near = GridNear(grid, index);
                for (int k = 0; k < near.Count; k += 1)
                {
                    Fighter foe = fighters[(int)near[k]];
                    if (!RootsFeetPlaceholders.Hostile(foe, fighter) || foe.State == FighterStates.Out || foe.Dormant == true) continue;
                    nearest = Js.Min(nearest, JsMath.Hypot(foe.X[pelvis] - fighter.X[pelvis], foe.X[pelvis + 2] - fighter.X[pelvis + 2]));
                }
                fighter.NearestFoe = nearest;
            }
        }

        /// <summary>spatialGrid(points, cell) (:6244): points on the floor binned into square cells of `cell` m (a new grid; floorGrid is the kept one).</summary>
        public static SpatialGrid NewSpatialGrid(List<double[]> points, double cell) => new SpatialGrid(points, cell);

        /// <summary>floorGrid() (:6274): an empty grid of hips, kept and refilled each step.</summary>
        public static FloorGrid NewFloorGrid() =>
            new FloorGrid { Cell = 1, Count = 0, X = new double[0], Z = new double[0], Cells = new OrderedMap<double, List<double>>(), Found = new List<double>() };

        private static double KeyOf(double x, double z, double cell) => Math.Floor(x / cell) * 4096 + Math.Floor(z / cell);

        /// <summary>fillGrid(grid, fighters, cell) (:6279): a floorGrid filled with the fighters' hips (x, z), in cells of `cell` m.</summary>
        public static FloorGrid FillGrid(FloorGrid grid, List<Fighter> fighters, double cell)
        {
            int count = fighters.Count;
            if (grid.X.Length < count)
            {
                grid.X = new double[count * 2];
                grid.Z = new double[count * 2];
            }
            grid.Cell = cell;
            grid.Count = count;
            // `for (const list of grid.cells.values()) list.length = 0`: the map's slots in its order, no enumerator (every step).
            OrderedMap<double, List<double>> cells = grid.Cells;
            for (int slot = 0; slot < cells.Slots; slot++)
                if (cells.TryAt(slot, out double _, out List<double> held)) held.Clear();
            for (int index = 0; index < count; index += 1)
            {
                double x = fighters[index].X[P.Pelvis * 3];
                double z = fighters[index].X[P.Pelvis * 3 + 2];
                grid.X[index] = x;
                grid.Z[index] = z;
                double key = KeyOf(x, z, cell);
                if (!grid.Cells.TryGetValue(key, out List<double> list))
                {
                    list = new List<double>();
                    grid.Cells[key] = list;
                }
                list.Add(index);
            }
            return grid;
        }

        /// <summary>`byIndex` (:6301): ascending.</summary>
        private static double ByIndex(double a, double b) => a - b;

        /// <summary>
        /// gridAround(grid, x, z, radius, sorted = true, found = grid.found) (:6308): every fighter (index) in the cells that a square `radius` m
        /// each way round (x, z) touches, in index order unless `sorted` is false, into the grid's own list unless given one.
        /// </summary>
        public static List<double> GridAround(FloorGrid grid, double x, double z, double radius, bool sorted = true, List<double> found = null)
        {
            if (found == null) found = grid.Found;
            double cell = grid.Cell;
            found.Clear();
            double fromX = Math.Floor((x - radius) / cell);
            double toX = Math.Floor((x + radius) / cell);
            double fromZ = Math.Floor((z - radius) / cell);
            double toZ = Math.Floor((z + radius) / cell);
            if (!sorted)
            {
                for (double cx = fromX; cx <= toX; cx += 1)
                {
                    for (double cz = fromZ; cz <= toZ; cz += 1)
                    {
                        if (!grid.Cells.TryGetValue(cx * 4096 + cz, out List<double> list) || list == null) continue;
                        for (int k = 0; k < list.Count; k += 1) found.Add(list[k]);
                    }
                }
                return found;
            }
            // (Sorted: gathered into the grid's sort array and put into the list once, sorted, not added, read back and written again.)
            double[] gathered = grid.SortFrom ?? (grid.SortFrom = new double[64]);
            int n = 0;
            for (double cx = fromX; cx <= toX; cx += 1)
            {
                for (double cz = fromZ; cz <= toZ; cz += 1)
                {
                    if (!grid.Cells.TryGetValue(cx * 4096 + cz, out List<double> list) || list == null) continue;
                    int inCell = list.Count;
                    if (n + inCell > gathered.Length) System.Array.Resize(ref gathered, (gathered.Length * 2 > n + inCell ? gathered.Length * 2 : n + inCell));
                    for (int k = 0; k < inCell; k += 1) gathered[n++] = list[k];
                }
            }
            grid.SortFrom = gathered;
            return SortedInto(grid, found, n);
        }

        /// <summary>The first <paramref name="n"/> numbers of the grid's sort array, sorted ascending (stable), put into <paramref name="found"/> (cleared already).</summary>
        private static List<double> SortedInto(FloorGrid grid, List<double> found, int n)
        {
            if (grid.SortTo == null || grid.SortTo.Length < grid.SortFrom.Length) grid.SortTo = new double[grid.SortFrom.Length];
            double[] sorted = Js.SortedInPlace(grid.SortFrom, grid.SortTo, n);
            for (int i = 0; i < n; i++) found.Add(sorted[i]);
            return found;
        }

        /// <summary>gridNear(grid, index, found = grid.found) (:6326): every other fighter within the grid's cell of fighter `index`, in index order.</summary>
        public static List<double> GridNear(FloorGrid grid, int index, List<double> found = null)
        {
            if (found == null) found = grid.Found;
            double cell = grid.Cell;
            double x = grid.X[index];
            double z = grid.Z[index];
            double cx = Math.Floor(x / cell);
            double cz = Math.Floor(z / cell);
            found.Clear();
            double[] gathered = grid.SortFrom ?? (grid.SortFrom = new double[64]);
            int n = 0;
            for (int dx = -1; dx <= 1; dx += 1)
            {
                for (int dz = -1; dz <= 1; dz += 1)
                {
                    if (!grid.Cells.TryGetValue((cx + dx) * 4096 + (cz + dz), out List<double> list) || list == null) continue;
                    int inCell = list.Count;
                    if (n + inCell > gathered.Length) System.Array.Resize(ref gathered, (gathered.Length * 2 > n + inCell ? gathered.Length * 2 : n + inCell));
                    for (int k = 0; k < inCell; k += 1)
                    {
                        double other = list[k];
                        if (other != index && JsMath.Pow(grid.X[(int)other] - x, 2) + JsMath.Pow(grid.Z[(int)other] - z, 2) < cell * cell) gathered[n++] = other;
                    }
                }
            }
            grid.SortFrom = gathered;
            return SortedInto(grid, found, n);
        }

        /// <summary>
        /// bleedOn(world, fighter, dt) (:6351): blood lost over `dt`: wounds bleed, easing as they clot, and a great vessel opened bleeds as it
        /// closes. Lose enough and you go down (bledOut); lose more and you die of it, down or not.
        /// </summary>
        public static void BleedOn(World world, Fighter fighter, double dt)
        {
            // A machine (gear.machine: a robot) has no blood.
            if (fighter.Body.Gear.Machine) fighter.Bleed = 0;
            if (fighter.Bleed > 0 || fighter.Vessels != null)
            {
                fighter.BloodLost = (fighter.BloodLost ?? 0) + Js.Max(0, fighter.Bleed ?? 0) * dt + Hacs.Sim.Body.Maiming.StepVessels(world.Tables, fighter, dt);
                if (fighter.Bleed > 0) fighter.Bleed *= JsMath.Exp(-dt / world.Tables.Weapons.Blades.ClotSeconds);
                if (fighter.State != FighterStates.Out && fighter.BloodLost >= RootsFeetPlaceholders.CollapseAt(world.Tables))
                {
                    var bled = new SimEvent { Time = world.Time, Kind = "bled", Attacker = fighter.LastWoundedBy ?? fighter.Id, Effects = new List<string>() };
                    RootsFeetPlaceholders.KnockOut(world, fighter, bled, "collapsed from blood loss", "bledOut");
                }
                if (fighter.DiedAt == null && fighter.BloodLost >= RootsFeetPlaceholders.DeathAt(world.Tables))
                {
                    fighter.DiedAt = world.Time;
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "died", Fighter = fighter.Id, Attacker = fighter.LastWoundedBy ?? fighter.Id, Effects = new List<string> { "dies of blood loss" } });
                }
            }
        }

        /// <summary>updateTimers(world, fighter, dt) (:6369): every man's timers each step, his stamina, and his fall and rise.</summary>
        public static void UpdateTimers(World world, Fighter fighter, double dt)
        {
            Config config = world.Tables.Config;
            CfgWorld w = config.World;
            BladesTable blades = world.Tables.Weapons.Blades;
            if (fighter.LandBruise != null) Feet.HealLandBruise(config, fighter, dt);
            if (fighter.Weapon != null && fighter.Weapon.Held) fighter.Weapon.Strain = Js.Max(0, fighter.Weapon.Strain - blades.GripLeak * dt);
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held) fighter.OffWeapon.Strain = Js.Max(0, fighter.OffWeapon.Strain - blades.GripLeak * dt);
            if (fighter.Shield != null && JsValueRead.Truthy(fighter.Shield.Strain)) fighter.Shield.Strain = Js.Max(0, fighter.Shield.Strain.Value - w.Shield.StrainLeak * dt);
            // On his knees with the pain (physics/whip.js): until he is up again.
            if (fighter.Pain != null)
            {
                fighter.Pain.T += dt;
                if (fighter.State != FighterStates.Up || Whip.PainShare(world.Tables, fighter) <= 0 && fighter.Pain.T > 0.3) { fighter.Pain = null; fighter.JsSet("pain"); }
            }
            Ranged.Reload(world, fighter, dt);
            // A grenade on its way out of his hand (physics/throwable.js).
            if (fighter.Throwing != null) ThrowableFns.StepThrow(world, fighter, dt);
            // A belt pistol drawn (physics/beltpistol.js).
            if (fighter.Pistolling != null) BeltPistolFns.StepPistol(world, fighter, dt);
            BleedOn(world, fighter, dt);
            RootsFeetPlaceholders.DrainInjury(world.Tables, fighter, dt);
            if (fighter.Trauma != null && fighter.State != FighterStates.Out) RootsFeetPlaceholders.SufferInjuries(world, fighter);
            GroundContact.OverTheEdge(world, fighter);
            fighter.Cooldown = Js.Max(0, fighter.Cooldown - dt);
            fighter.GuardHigh = Js.Max(0, fighter.GuardHigh - dt);
            fighter.Slip = Js.Max(0, fighter.Slip - dt);
            fighter.Committed = Js.Max(0, (fighter.Committed ?? 0) - dt);
            fighter.Stun = Js.Max(0, fighter.Stun - dt);
            fighter.Stagger = Js.Max(0, fighter.Stagger - dt);
            if (fighter.Flinch > 0) fighter.Flinch = Js.Max(0, fighter.Flinch.Value - dt);
            // Broken open by a big deflect (physics/deflect.js breakOpen): no guard held, no stroke begun, while it lasts.
            if (fighter.BrokenOpen > 0)
            {
                Deflect.HoldOpen(world, fighter);
                fighter.BrokenOpen = Js.Max(0, fighter.BrokenOpen.Value - dt);
                fighter.GuardHeld = false;
                if (fighter.Punch != null && fighter.Player != true) { fighter.Punch = null; fighter.JsSet("punch"); }
            }
            fighter.Dazed = Js.Max(0, fighter.Dazed - dt);
            if (fighter.NeckHeldBy != null || fighter.BrainBlood < 1 || fighter.NeckCut) NeckHold.Blood(world, fighter, dt);
            if (fighter.Clinch?.Neck != null) NeckHold.Step(world, fighter, dt);
            // (The hold over, however it ended, and he on his feet: the blade he put by for it is in his hand again.)
            else if (fighter.PutBy && fighter.State == FighterStates.Up)
            {
                fighter.PutBy = false;
                Hands.TakeBack(world, fighter);
            }
            else if (fighter.Clinch != null)
            {
                fighter.Clinch.T += dt;
                Fighter target = world.Fighters[(int)fighter.Clinch.Target];
                if (fighter.Clinch.T >= fighter.Clinch.Duration || fighter.State != FighterStates.Up || target.State != FighterStates.Up) { fighter.Clinch = null; fighter.JsSet("clinch"); }
            }
            if (fighter.Pin != null)
            {
                Fighter target = world.Fighters[(int)fighter.Pin.Target];
                if (fighter.State != FighterStates.Up || target.State == FighterStates.Out || target.State == FighterStates.Up) { fighter.Pin = null; fighter.JsSet("pin"); }
            }
            RootsFeetPlaceholders.CountPin(world, fighter, dt);
            Arms.UpdatePickup(world, fighter, dt);
            double winded = 1 - w.Hurt.StaminaPerTrunkDamage * (fighter.Damage.TryGetValue("trunk", out double trunkDamage) ? trunkDamage : 0);
            // (Anyone in the overdraft or fainted from it: the man played, or a man who drove himself past his breath, ai.js.)
            if (fighter.Player == true || fighter.Stamina < 0 || JsValueRead.Truthy(fighter.FaintDue) || JsValueRead.Truthy(fighter.Fainted)) Balance.OverdraftStep(world, fighter, dt);
            // His heat: what he has drawn warms him, his armour costs breath to move in (physics/heat.js).
            HeatFns.StepHeat(world, fighter, dt);
            // Frozen to death: lying or crawling in the snow, the cold's harm at its fatal mark (physics/afflictions.js). (No one's blow.)
            if (fighter.State != FighterStates.Out && RootsFeetPlaceholders.FrozenToDeath(fighter))
                RootsFeetPlaceholders.KnockOut(world, fighter, new SimEvent { Time = world.Time, Kind = "cold", Attacker = -1, Effects = new List<string>() }, "froze to death", "killed");
            // Filth smelt and stood in (physics/afflictions.js: its ceiling on his stamina, a heave now and then).
            RootsFeetPlaceholders.StepNausea(world, fighter, dt);
            // A machine (gear.machine: a robot) does not tire.
            if (fighter.Body.Gear.Machine) fighter.Stamina = 1;
            else
            {
                double aerobic = N(fighter.Body.Aerobic);
                // His guard held up: a steady draw (WORLD.guardHeld), never past empty.
                if (fighter.GuardHeld == true) fighter.Stamina = Js.Max(Js.Min(0, fighter.Stamina), fighter.Stamina - (w.GuardHeld.StaminaPerSecond * Effort.GuardWork(fighter) * dt) / aerobic);
                // He breathes through a blow of his own too, only less; hot or behind a visor slower; sick; ribs broken.
                bool rib = false;
                for (int i = 0; i < fighter.Injuries.Count && !rib; i += 1) rib = fighter.Injuries[i].Kind == "rib";
                double ribs = rib ? w.Injury.RibBreath : 1;
                // (With an arm across his throat no breath comes.)
                if (fighter.NeckHeldBy == null || NeckHold.Voiced(fighter)) fighter.Stamina = RootsFeetPlaceholders.RecoverUnder(fighter, w.StaminaRecovery * aerobic * winded * ribs * HeatFns.HeatRecovery(config, fighter) * (fighter.Punch != null ? w.StrikeRecovery : 1)
                    * (fighter.RunMode == true ? w.RunMode.Recovery : 1) * (fighter.GuardHeld == true ? w.GuardHeld.Recovery : 1) * Overdraft.RecoveryShare(config, fighter.Stamina) * dt);
                // The wind a blow knocked out of him comes back on its own in a few seconds (WORLD.wind.returnSeconds).
                if (fighter.WindDebt > 0)
                {
                    double back = fighter.WindDebt * (1 - JsMath.Exp(-dt / w.Wind.ReturnSeconds));
                    fighter.WindDebt -= back;
                    fighter.Stamina = Js.Min(1, fighter.Stamina + back);
                }
            }
            HeatFns.HeatMark(fighter);
            fighter.Hurt = Js.Max(0, (fighter.Hurt ?? 0) - dt);
            // When his guard went up, and whether fresh (the deflect's window: physics/deflect.js).
            RootsFeetPlaceholders.NoteGuard(world, fighter);
            // Put down or out by anything while in a roll, the roll is over.
            if (fighter.DiveRoll != null && fighter.State != FighterStates.Rising)
            {
                fighter.DiveRoll = null;
                fighter.JsSet("diveRoll"); // physics.js:6446 `fighter.diveRoll = null` (E4b key log)
            }
            if (fighter.State == FighterStates.Out) fighter.MotorScale = 0;
            else if (fighter.State == FighterStates.Down)
            {
                fighter.MotorScale = 0;
                fighter.DownTimer -= dt;
                // Up only once he has come to rest: a man still tumbling does not try.
                if (fighter.DownTimer <= 0 && RootsFeetPlaceholders.RestedToRise(world.Tables, fighter, dt))
                {
                    // A leg broken or cut off will not stand him up: he fights on from the ground, or a broken one drags himself off on his knees.
                    if (RootsFeetPlaceholders.LegBroken(world, fighter) && !fighter.Broken.Contains("neck") && fighter.Crawling != true)
                    {
                        if (fighter.Panicked == true) RootsFeetPlaceholders.StartCrawl(world, fighter, "drags himself away on his knees");
                        else Solver.FightFromGround(world, fighter);
                    }
                    if (fighter.Knockdowns >= w.KnockdownsToStop && fighter.Crawling != true)
                    {
                        fighter.State = FighterStates.Out;
                        world.Events.Add(new SimEvent { Time = world.Time, Kind = "stopped", Fighter = fighter.Id });
                    }
                    else
                    {
                        fighter.State = FighterStates.Rising;
                        if (JsValueRead.Truthy(fighter.Fainted)) Balance.WakeFromFaint(config, fighter);
                        // Crawling, his hands are on the floor: nothing drawn.
                        if (!string.IsNullOrEmpty(fighter.PendingArm) && fighter.Crawling != true)
                        {
                            RootsFeetPlaceholders.ArmFighter(world, fighter, fighter.PendingArm);
                            Arms.FitToHands(world, fighter);
                            if (fighter.Weapon != null)
                                world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.Weapon.Kind, Effects = new List<string> { "draws the " + fighter.Weapon.Spec.Label.ToLowerInvariant() } });
                            fighter.PendingArm = null;
                            fighter.JsSet("pendingArm");
                        }
                        // Get up the way he lies, in stages (physics/rising.js).
                        RootsFeetPlaceholders.BeginRise(world, fighter, false);
                        // Hurt by the fall, coming back from the first try on.
                        if (fighter.TriedRise != true)
                        {
                            fighter.Hurt = w.Hurt.HurtSeconds + w.Hurt.HurtPerKnockdown * fighter.Knockdowns;
                            fighter.HurtFor = fighter.Hurt;
                        }
                        fighter.TriedRise = false;
                        Feet.PlantFeet(fighter);
                    }
                }
            }
            else if (fighter.State == FighterStates.Rising && RootsFeetPlaceholders.DiveRolling(fighter))
            {
                // In a forward roll (physics/diveroll.js): it runs on until his feet are under him or it is lost.
                RootsFeetPlaceholders.UpdateDiveRoll(world, fighter, dt);
            }
            else if (fighter.State == FighterStates.Rising)
            {
                string stage = fighter.Rise?.Stage;
                string result = fighter.Rise != null ? RootsFeetPlaceholders.UpdateRise(world, fighter, dt) : "stood";
                if (fighter.Rise?.Stage == "stand" && stage != "stand")
                {
                    // Standing up from his knees, his feet are where the kneel put them.
                    Feet.PlantFeet(fighter);
                    // Held, he stands only if his legs drive up harder than the weight the men on him bear down with.
                    List<Fighter> holders = RootsFeetPlaceholders.PinnedBy(world, fighter);
                    double bearing = 0;
                    for (int i = 0; i < holders.Count; i += 1)
                        bearing = bearing + RootsFeetPlaceholders.GrappleEdge(world.Tables, holders[i], fighter) * w.Pin.WeightShare * N(holders[i].Body.MassKg) * w.Gravity;
                    if (holders.Count > 0 && fighter.Body.MotorForce[P.Pelvis] * fighter.MotorScale < bearing) result = "beaten";
                    else for (int i = 0; i < holders.Count; i += 1) { holders[i].Pin = null; holders[i].JsSet("pin"); }
                }
                // Held down, if the hold kept his trunk low he did not get up; nor did he if his limbs could not lift him.
                bool held = (result == "beaten" || result == "stood") && RootsFeetPlaceholders.PinnedBy(world, fighter).Count > 0;
                if (result == "beaten" || (result == "stood" && held && RootsFeetPlaceholders.NeckLow(world.Tables, fighter)))
                {
                    bool? pushed = fighter.Rise?.Pushed;
                    fighter.State = FighterStates.Down;
                    fighter.MotorScale = 0;
                    fighter.RestFor = 0;
                    fighter.Rise = null;
                    fighter.JsSet("rise"); // physics.js:6510 `fighter.rise = null` (E4b key log)
                    fighter.TriedRise = true;
                    // Held, he struggles again at once; beaten by his own weight, he lies and gets his breath first, longer each time.
                    fighter.DownTimer = w.Pin.Retry;
                    if (!held) FailedRise(world, fighter, pushed == true);
                }
                else if (result == "stood")
                {
                    // On his feet: any hold on him is broken, and he starts square, unsteady for a moment.
                    fighter.Wobble = fighter.Crawling == true ? null : RootsFeetPlaceholders.StandWobble(world.Tables, fighter);
                    fighter.JsSet("wobble");
                    fighter.State = FighterStates.Up;
                    fighter.Rise = null;
                    fighter.JsSet("rise"); // physics.js:6519 `fighter.rise = null` (E4b key log)
                    fighter.Knock = new double[] { 0, 0, 0 };
                    if (fighter.Crawling != true)
                    {
                        fighter.RiseTries = 0;
                        fighter.Floored = false;
                        fighter.CrawlWeak = false;
                    }
                    List<Fighter> fighters = world.Fighters;
                    for (int i = 0; i < fighters.Count; i += 1) if (fighters[i].Pin != null && fighters[i].Pin.Target == fighter.Id) { fighters[i].Pin = null; fighters[i].JsSet("pin"); }
                }
            }
            else if (fighter.State == FighterStates.Up)
            {
                // Crawling because he could not stand: when his strength is back enough, he tries again from his knees.
                if (fighter.CrawlWeak == true && fighter.Crawling == true && world.Time >= N(JsValueRead.Number(fighter.CrawlRetryAt))) RetryFromKnees(world, fighter);
                // Hurt after a knockdown: the legs and arms come back over seconds.
                double recovering = fighter.Hurt > 0 ? 1 - (1 - w.Hurt.HurtStrength) * (fighter.Hurt.Value / N(fighter.HurtFor)) : 1;
                // Blood loss: weaker the more is gone.
                double shock = 1 - (1 - blades.ShockStrength) * JsMath.Pow(Js.Min(1, (fighter.BloodLost ?? 0) / RootsFeetPlaceholders.CollapseAt(world.Tables)), 2);
                // A battered trunk saps him as blood loss does.
                double trunk = fighter.Trauma != null && fighter.Trauma.TryGetValue("trunk", out double trauma) ? trauma : 0;
                double battered = 1 - (1 - w.Injury.ShockStrength) * JsMath.Pow(Js.Min(1, trunk / w.Injury.TrunkFatal), 2);
                fighter.MotorScale = (fighter.Stun > 0 ? 0.55 : 1) * recovering * shock * battered * Knocks.StaggerShare(fighter, w.Stagger.Strength) * (1 - w.Daze.Strength * Knocks.DazedShare(fighter)) * NeckHold.Vigour(fighter);
            }
        }

        /// <summary>
        /// failedRise(world, fighter, pushed) (:6543): he could not get up (his own weight beat him): he lies and gets his breath back first; after
        /// `crawlAfter` tries he crawls if he got to his hands and knees, else lies (`floored`).
        /// </summary>
        private static void FailedRise(World world, Fighter fighter, bool pushed)
        {
            CfgWorldRiseRest spec = world.Tables.Config.World.Rise.Rest;
            fighter.RiseTries = (fighter.RiseTries ?? 0) + 1;
            double tries = fighter.RiseTries.Value;
            fighter.DownTimer = Js.Min(spec.Most, (spec.Seconds * (1 + spec.PerTry * (tries - 1))) / Js.Max(0.3, N(fighter.Body.Aerobic)));
            if (tries < spec.CrawlAfter) return;
            if (pushed && !fighter.Broken.Contains("neck"))
            {
                fighter.CrawlWeak = true;
                fighter.CrawlRetryAt = JsValue.Of(world.Time + spec.Most);
                RootsFeetPlaceholders.StartCrawl(world, fighter, "cannot get up: crawls");
            }
            else if (fighter.Floored != true)
            {
                fighter.Floored = true;
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "floored", Fighter = fighter.Id, Effects = new List<string> { "cannot get up" } });
            }
        }

        /// <summary>
        /// retryFromKnees(world, fighter) (:6564): crawling because he could not stand: if his legs could stand him now, he tries, from his knees.
        /// Returns whether he tries.
        /// </summary>
        public static bool RetryFromKnees(World world, Fighter fighter)
        {
            CfgWorld w = world.Tables.Config.World;
            fighter.CrawlRetryAt = JsValue.Of(world.Time + w.Rise.Rest.Most);
            if (RootsFeetPlaceholders.LegBroken(world, fighter) || fighter.Netted != null || fighter.Mount != null || fighter.State != FighterStates.Up || fighter.Crawling != true) return false;
            double recovering = fighter.Hurt > 0 && JsValueRead.Truthy(fighter.HurtFor) ? 1 - (1 - w.Hurt.HurtStrength) * (fighter.Hurt.Value / fighter.HurtFor.Value) : 1;
            if (RootsFeetPlaceholders.RiseMarginStand(world, fighter, recovering) < w.Rise.RetryMargin) return false;
            fighter.Crawling = false;
            fighter.CrawlWeak = false;
            fighter.CrawlChosen = false;
            fighter.State = FighterStates.Rising;
            fighter.Move = 0;
            fighter.Strafe = 0;
            RootsFeetPlaceholders.BeginRise(world, fighter, true);
            fighter.TriedRise = true;
            return true;
        }

        /// <summary>reflexShare(fighter, elapsed) (:6581): share of a muscle's force available `elapsed` seconds after its part was hit.</summary>
        public static double ReflexShare(Config config, Fighter fighter, double elapsed)
        {
            CfgWorldReflex reflex = config.World.Reflex;
            bool braced = fighter.GuardHigh > 0 || fighter.Slip > 0;
            double latency = reflex.Latency - reflex.TrainedSaving * N(fighter.Body.Inputs.Training) -(braced ? reflex.BracedSaving : 0);
            if (elapsed < latency) return reflex.Floor;
            if (elapsed < latency + reflex.Ramp) return reflex.Floor + (1 - reflex.Floor) * ((elapsed - latency) / reflex.Ramp);
            return 1;
        }
    }
}
