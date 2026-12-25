// src/physics/mounted.js:1344-1675 (slice C7.5b): blows on the horse: each blade in a stroke against the horses of the other side (and a point set
// for horse), its harm through the barding as through a man's armour, the wound (bleeding, the heart, a leg, the brain, the head, the blows summed),
// its health for the screen, its timers, and its going down. See Mounted.cs for the file's plan.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>mounted.js:1426 barded's result `{ cut, pierce, blunt }` (J).</summary>
    public sealed class BardedHarm
    {
        public readonly double Cut;
        public readonly double Pierce;
        public readonly double Blunt;

        public BardedHarm(double cut, double pierce, double blunt)
        {
            Cut = cut;
            Pierce = pierce;
            Blunt = blunt;
        }
    }

    /// <summary>mounted.js:1643 horseHealth's result `{ harm, bleeding, lame, down }`.</summary>
    public sealed class HorseHealth
    {
        public readonly double Harm;
        public readonly bool Bleeding;
        public readonly bool Lame;
        public readonly bool Down;

        public HorseHealth(double harm, bool bleeding, bool lame, bool down)
        {
            Harm = harm;
            Bleeding = bleeding;
            Lame = lame;
            Down = down;
        }
    }

    public static partial class Mounted
    {
        // :1391 SET_POINT_AGAIN, :1439 GROUND_MASS, :1640 HORSE_HEALTH: SetPointAgain, GroundMass, HorseHealthLame, HorseHealthFastBleed, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        // ---- blows on the horse (:1346-1413) ------------------------------------------------------------------------------------------------

        /// <summary>
        /// :1353 strikeHorses: each blade in a stroke against each horse of the other side: where it meets one of the horse's parts, a blow on it
        /// (hitHorse). A man not striking whose point is set for horse strikes what rides onto it (setPointOnHorses). `time` is unread, as in the source.
        /// </summary>
        public static void StrikeHorses(World world, double time)
        {
            List<Horse> horses = world.Horses;
            if (horses == null || horses.Count == 0) return;
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter attacker = fighters[i];
                if (attacker.State != "up") continue;
                if (attacker.Punch == null)
                {
                    // A point set for horse (physics/setpoint.js): what rides onto it is struck by it, the ground behind it.
                    if (attacker.Brace != null && attacker.Brace.Set) SetPointOnHorses(world, attacker, horses);
                    continue;
                }
                Arms.HeldPair(attacker, out Weapon first, out Weapon second);
                for (int w = 0; w < 2; w++)
                {
                    Weapon weapon = w == 0 ? first : second;
                    if (weapon == null) break;
                    if (weapon.Spec.Rope != null) continue;
                    Punch punch = Arms.StrokeOf(attacker, weapon);
                    if (punch == null || punch.Load > 0 || punch.T < (punch.Spec.Windup ?? double.NaN) || punch.T > Wounding.StrikeLiveUntil(punch.Spec)) continue;
                    if (punch.Hits == null) punch.Hits = new OrderedSet<JsValue>();
                    if (punch.Stopped == true || (punch.Landed && punch.Spec.Sweep != true)) continue;
                    double[] hand = Fighters.Point(attacker.X, HandOf(weapon.Main));
                    double[] from = V3.Add(hand, V3.Scale(weapon.Dir, weapon.Spec.StrikeFrom ?? double.NaN));
                    for (int k = 0; k < horses.Count; k++)
                    {
                        Horse horse = horses[k];
                        if (horse == attacker.Mount || horse.Corner == attacker.Corner || horse.State == "down" || (punch.Hits.Count != 0 && punch.Hits.Contains(JsValue.Of("horse" + Js.NumberToString(horse.Id))))) continue;
                        if (JsMath.Hypot(weapon.Tip[0] - horse.At[0], weapon.Tip[2] - horse.At[1]) > 2.2 * horse.Withers) continue;
                        Capsule bestCapsule = null;
                        Closest bestClosest = null;
                        double bestGap = 0;
                        for (int c = 0; c < horse.Capsules.Count; c++)
                        {
                            Capsule capsule = horse.Capsules[c];
                            Closest closest = Contacts.ClosestBetweenInto(world.Engine.Physics.LookClosest, from, weapon.Tip, capsule.A, capsule.B);
                            double gap = Apart(closest) - (weapon.Spec.Radius ?? double.NaN) - capsule.Radius;
                            if (gap < 0 && (bestCapsule == null || gap < bestGap))
                            {
                                bestCapsule = capsule;
                                bestClosest = Kept(closest);
                                bestGap = gap;
                            }
                        }
                        if (bestCapsule != null && HitHorse(world, attacker, weapon, punch, false, horse, bestCapsule, bestClosest)) break;
                    }
                }
            }
        }

        /// <summary>A look's closest points in an object of their own.</summary>
        private static Closest Kept(Closest c) =>
            new Closest { S = c.S, T = c.T, OnFirst = new[] { c.OnFirst[0], c.OnFirst[1], c.OnFirst[2] }, OnSecond = new[] { c.OnSecond[0], c.OnSecond[1], c.OnSecond[2] } };

        /// <summary>
        /// :1393 setPointOnHorses: a point set for horse (physics/setpoint.js `set`): a horse whose breast, neck or legs come onto it is struck by it
        /// as a thrust whose butt is grounded (hitHorse `grounded`). Once on each part of each horse for SET_POINT_AGAIN s.
        /// </summary>
        private static void SetPointOnHorses(World world, Fighter man, List<Horse> horses)
        {
            Weapon weapon = man.Weapon;
            if (weapon == null || !weapon.Held) return;
            Brace brace = man.Brace;
            double[] hand = Fighters.Point(man.X, HandOf(weapon.Main));
            double[] from = V3.Add(hand, V3.Scale(weapon.Dir, weapon.Spec.StrikeFrom ?? double.NaN));
            for (int k = 0; k < horses.Count; k++)
            {
                Horse horse = horses[k];
                if (horse.Corner == man.Corner || horse.State == "down") continue;
                if (JsMath.Hypot(weapon.Tip[0] - horse.At[0], weapon.Tip[2] - horse.At[1]) > 2.2 * horse.Withers) continue;
                Capsule bestCapsule = null;
                Closest bestClosest = null;
                double bestGap = 0;
                for (int c = 0; c < horse.Capsules.Count; c++)
                {
                    Capsule capsule = horse.Capsules[c];
                    double struckAt = double.NegativeInfinity;
                    if (brace.Struck != null && brace.Struck.TryGetValue(Js.NumberToString(horse.Id) + ":" + capsule.Key, out double at)) struckAt = at;
                    if (world.Time - struckAt < SetPointAgain) continue;
                    Closest closest = Contacts.ClosestBetween(from, weapon.Tip, capsule.A, capsule.B);
                    double gap = V3.Length(V3.Sub(closest.OnFirst, closest.OnSecond)) - (weapon.Spec.Radius ?? double.NaN) - capsule.Radius;
                    if (gap < 0 && (bestCapsule == null || gap < bestGap))
                    {
                        bestCapsule = capsule;
                        bestClosest = closest;
                        bestGap = gap;
                    }
                }
                if (bestCapsule == null) continue;
                MoveSpec move = SetPointMove(world);
                // `{ spec: SET_POINT_MOVE, type: 'set', t: SET_POINT_MOVE.windup, load: 0, hits: new Set(), grounded: true }`: a stroke of the
                // census' Punch for what hitHorse reads of it, `grounded` passed beside it.
                var set = new Punch { Spec = move, TypeValue = "set", T = move.Windup ?? double.NaN, Load = 0, Hits = new OrderedSet<JsValue>() };
                if (HitHorse(world, man, weapon, set, true, horse, bestCapsule, bestClosest))
                    (brace.Struck ?? (brace.Struck = new OrderedMap<string, double>()))[Js.NumberToString(horse.Id) + ":" + bestCapsule.Key] = world.Time;
            }
        }

        /// <summary>
        /// :1426 barded: what of a blow goes through a horse's armour: the same rules as through a man's. An edge cuts only with what it brings past the
        /// armour's proof against an edge, a point goes in only past its puncture; what the armour stops of either lands as a blow. `mix` the blow's
        /// shares as it lands; `pointShare` the point's before it (null: mix.pierce); `width` (null: PUNCTURE.width).
        /// </summary>
        public static BardedHarm Barded(Tables t, BardingPart protection, double energy, HarmMixResult mix, double? pointShare = null, double sharp = 1, double slice = 1,
            double? width = null, double edgeDraw = 0.5, double pointDraw = 0.5, double crush = 0)
        {
            double share = pointShare ?? mix.Pierce;
            double pointWidth = width ?? t.Weapons.Puncture.Width;
            double stopped = t.Weapons.Blades.Stopped;
            double edgeJoules = energy * mix.Cut;
            double edgeProof = edgeJoules > 0 ? Weapons.EdgeProofOf(t, protection.Cut, edgeDraw) : 0;
            double cut = Weapons.EdgeThrough(t, protection.Cut, Js.Max(0, edgeJoules - edgeProof)) * sharp * slice;
            double pointGoes = mix.Pierce > 0 ? Weapons.PointThrough(t, energy, protection.Pierce, pointDraw, pointWidth) : 0;
            double pierce = energy * mix.Pierce * sharp * pointGoes;
            double pointStopped = share * (1 - pointGoes) * stopped;
            double edgeStopped = protection.Deflects != true && edgeJoules > 0 ? mix.Cut * (Js.Min(edgeJoules, edgeProof) / edgeJoules) * stopped : 0;
            double blunt = energy * Weapons.StoppedBlunt(t, mix.Blunt, pointStopped + edgeStopped) * (1 - protection.Blunt * (1 - crush));
            return new BardedHarm(cut, pierce, blunt);
        }

        /// <summary>
        /// :1441 hitHorse: a blade's blow on a horse's part (`closest`: where it meets `capsule`): the blade's velocity against the horse's there, the
        /// mass behind it against the part's, its harm through the barding, the horse pushed back past what it shrugs off, the arm jarred. False if
        /// it does not close fast enough to be a blow. `grounded`: a point set for horse, the earth behind it (`punch.grounded`).
        /// </summary>
        private static bool HitHorse(World world, Fighter attacker, Weapon weapon, Punch punch, bool grounded, Horse horse, Capsule capsule, Closest closest)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            WeaponSpec wspec = weapon.Spec;
            MoveSpec spec = punch.Spec;
            int main = HandOf(weapon.Main);
            double length = wspec.Length ?? double.NaN;
            double strikeFrom = wspec.StrikeFrom ?? double.NaN;
            double distance = strikeFrom + closest.S * (length - strikeFrom);
            double[] bladeVelocity = V3.Lerp(WeaponPose.HandVelocityOf(attacker, main), weapon.TipVelocity, distance / length);
            double[] struckVelocity = HorseVelocityAt(horse, closest.OnSecond);
            double[] relative = V3.Sub(bladeVelocity, struckVelocity);
            double[] away = V3.Sub(closest.OnFirst, closest.OnSecond);
            double[] normal = V3.Length(away) > 1e-6 ? V3.Normalize(away) : V3.Normalize(V3.Scale(relative, -1));
            double closing = -V3.Dot(relative, normal);
            if (closing < cfg.MinImpactSpeed) return false;
            punch.Hits.Add(JsValue.Of("horse" + Js.NumberToString(horse.Id)));
            punch.Landed = true;
            attacker.Stats.StruckHorse += 1;
            BladeStrikeResult bladed = Wounding.BladeStrike(world, attacker, weapon, punch, relative, distance);
            double along = bladed.Along;
            // A long point set against the horse's charge, its butt to the ground and the man standing behind it: his weight is behind the point.
            CfgWorldMountBrace brace = cfg.Mount.Brace;
            bool set = attacker.Mount == null && spec.Mode == "thrust" && length >= brace.Length && JsMath.Hypot(attacker.RootVelocity[0], attacker.RootVelocity[1]) < brace.Still;
            // Set for horse, its butt grounded (physics/setpoint.js): the earth is behind the point, through the shaft.
            double struckMass = horse.Mass * capsule.Mass;
            double strikeMass = grounded ? GroundMass : bladed.StrikeMass + (set ? brace.Share * (attacker.Body.MassKg ?? double.NaN) : 0);
            double reducedMass = (strikeMass * struckMass) / (strikeMass + struckMass);
            double impulse = reducedMass * closing * (1 + cfg.Restitution);
            double blow = 0.5 * reducedMass * closing * closing;
            // (A dull edge parts less, the rest landing as the flat: physics/wear.js bluntEdge.)
            HarmMixResult mix = WearFns.BluntEdge(t, weapon, Weapons.HarmMix(t, wspec, spec.Mode, along, closest.S));
            double drawn = 1 + cfg.Skill.Draw * 2 * ((attacker.Body.Skill ?? 0.5) - 0.5);
            mix.Cut *= drawn;
            mix.Pierce *= drawn;
            // (Where the blow lands: below a part's armour, the bare horse: horses.js bardingAt.)
            double[] landsAt = V3.Add(closest.OnSecond, V3.Scale(normal, capsule.Radius));
            BardingPart protection = HorsesFns.BardingAt(t, horse.Barding, capsule.Part, landsAt[1] + (horse.Sunk ?? 0), horse.Withers, new BardingFacing(normal, horse.Yaw));
            double sharp = weapon.Edge ?? 1;
            // A point on plate barding bites only if it meets it near square (BLADES.bite): slanting, it skids off and goes in nowhere: a shove.
            double facing = Math.Abs(V3.Dot(weapon.Dir, normal));
            bool skids = protection.Deflects == true && spec.Mode == "thrust" && mix.Pierce > 0 && facing < t.Weapons.Blades.Bite;
            // (The point's share as it came: what of it the barding stops lands as a blow, as on a man: barded.)
            double pointShare = mix.Pierce;
            if (skids)
            {
                mix.Cut = 0;
                mix.Pierce = 0;
            }
            // A point driven home carries no more than its shaft bears before it gives (physics/wear.js drivePoint); one through the barding is not stopped on it.
            double pointDraw = mix.Pierce > 0 ? world.Rng.Next() : 0;
            double pointWidth = mix.Cut > 0 ? Weapons.CuttingWidth(t, Weapons.PointWidthOf(t, wspec), protection.Cut) ?? double.NaN : Weapons.PointWidthOf(t, wspec);
            bool throughBard = mix.Pierce > 0 && Weapons.PointThrough(t, blow, protection.Pierce, pointDraw, pointWidth) > 0;
            PointDrive driven = spec.Mode == "thrust" && mix.Pierce > 0 ? WearFns.DrivePoint(world, weapon, attacker, world.Time, blow, throughBard ? cfg.Wear.Stop.Flesh : WearFns.StopIn(t, protection?.Deflects, protection?.Pierce)) : null;
            double energy = driven != null ? driven.Carried : blow;
            // The edge dulls on barding harder than hide (physics/wear.js).
            WearFns.DullEdge(world, weapon, attacker, world.Time, energy * mix.Cut / Js.Max(1e-6, mix.Blunt + mix.Cut + mix.Pierce), WearFns.ArmourHardness(t, protection?.Cut));
            // Through the barding as through a man's armour of the same stuff; a curved edge's draw as on a man (weapons.js sliceGain).
            double edgeDraw = energy * mix.Cut > 0 ? world.Rng.Next() : 0;
            double slice = mix.Cut > 0 ? Weapons.SliceGain(t, wspec, relative, weapon.Dir, distance, protection) : 1;
            BardedHarm harm = Barded(t, protection, energy, mix, pointShare, sharp, slice, pointWidth, edgeDraw, pointDraw, wspec.Crush ?? 0);
            double cut = harm.Cut, pierce = harm.Pierce, blunt = harm.Blunt;
            // (An edge always glances off plate; a point that bites square does not.)
            bool glanced = protection.Deflects == true && (skids || (mix.Cut + mix.Pierce > 0.2 && !(spec.Mode == "thrust" && mix.Pierce > 0)));
            double[] contactPoint = landsAt;
            var evt = new SimEvent
            {
                Time = world.Time, Kind = "horseHit", Attacker = attacker.Id, Horse = horse.Id, Rider = horse.Rider, Weapon = weapon.Kind, Punch = punch.TypeValue,
                Target = JsValue.Of(capsule.Key), Speed = closing, Impulse = impulse, Energy = energy, StrikeMass = strikeMass, Harm = blunt, Cut = cut, Pierce = pierce,
                Point = contactPoint, Normal = normal, Effects = new List<string>(),
            };
            // (mounted.js:1508's literal, its keys in its order, `rider: horse.rider ?? undefined` (and a punch with no type); the keys harmHorse
            // and the push add log themselves: A5a-null-2b.)
            evt.JsKeysFrom("time", "kind", "attacker", "horse", "rider", "weapon", "punch", "target", "speed", "impulse", "energy", "strikeMass", "harm", "cut",
                "pierce", "point", "normal", "effects");
            if (evt.Rider == null) evt.JsSetUndefined("rider");
            if (evt.Punch == null) evt.JsSetUndefined("punch");
            if (glanced)
            {
                evt.Effects.Add("glanced off the barding");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "glance", Fighter = -1, Point = contactPoint, Normal = normal });
            }
            HarmHorse(world, horse, capsule, blunt, cut, pierce, evt, attacker, spec.Mode == "thrust" ? weapon.Dir : null, pointWidth);
            // The blow pushes the horse back, by its momentum over the laden horse's mass, past what a horse going on takes in its stride
            // unchecked (WORLD.mount.crash `shrug`).
            double knock = impulse / LadenMass(world, horse);
            double felt = Js.Max(0, knock - cfg.Mount.Crash.Shrug);
            evt.Pushed = felt > 0 ? Jolt(world, horse, V3.Scale(normal, -felt), "brought down by the blows") : 0;
            // The blade is jarred by what it met, and the arm takes the blow back. (Grounded: `recoil` of it reaches his hands.)
            double back = grounded ? cfg.Mount.SetPoint.Recoil : 1;
            if (grounded) evt.Effects.Add("onto the set point");
            if (driven != null && driven.Snapped) evt.Effects.Add("the " + wspec.Label.ToLowerInvariant() + "'s " + driven.Part + " " + driven.Reason);
            else if (wspec.HeldFast != true) Arms.StrainGrip(world, attacker, impulse * back * (glanced ? 0.3 : 0.15), new double[] { 0, 0, 0 }, weapon, weaponGiven: true);
            var recoil = new List<double[]> { new double[] { main, 1 }, new double[] { ElbowOf(weapon.Main), 0.7 }, new double[] { ShoulderOf(weapon.Main), 0.35 } };
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = attacker, Shares = recoil, Direction = normal, ImpulseValue = back * impulse * (1 + cfg.WeaponTransferRestitution.Edge) / (1 + cfg.Restitution),
            });
            world.Events.Add(evt);
            if (driven != null && driven.Snapped) Arms.BreakWeapon(world, attacker, weapon, driven.Part, driven.Reason, null);
            // Heard: the blow on the horse (on its barding, or its hide), and an edge or a point in it makes it scream.
            if (Ear(world))
            {
                string striker = mix.Cut + mix.Pierce <= mix.Blunt ? "blunt" : mix.Pierce > mix.Cut ? "point" : "blade";
                string covering = (double.IsNaN(protection.Blunt) ? 0 : protection.Blunt) > 0 ? JsObj.At(t.Horses.Barding, horse.Barding)?.Covering ?? horse.Barding : "flesh";
                SoundLog.SoundEvent(world, "hit", contactPoint, SoundLog.Data(new Sound
                {
                    Energy = energy, Impulse = impulse, Striker = striker, Covering = covering, Part = capsule.Key, Braced = false, Who = -1, By = attacker.Id, Horse = horse.Id,
                }, "at", "energy", "impulse", "striker", "covering", "part", "braced", "who", "by", "horse"));
                if (cut + pierce > 0.5) HorseCry(world, horse, "neigh");
            }
            return true;
        }

        // ---- the wound (:1544-1601) ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// :1551 harmHorse: harm to a horse (`blunt`, `cut`, `pierce` J on `capsule`): a deep edge or point bleeds it, a point opens what lies on its
        /// way through it (Mounted.Fright.cs), every hurt frightens it, a leg cut or broken cripples it, a point through the brain or a heavy blow to the
        /// head drops it, and blunt harm summed on its body kills it. Effects go on `evt`. (`{ ...WORLD.mount.horse, ...horse.spec?.harm }`: a robot
        /// dog's own limits (robotdogs.js `harm`: legBreak, legSever, headStun, trunkFatal) over the horse's, RobotHarm; a horse's breed has none,
        /// and WORLD.mount.horse no `legSever`.)
        /// </summary>
        public static void HarmHorse(World world, Horse horse, Capsule capsule, double blunt, double cut, double pierce, SimEvent evt, Fighter attacker = null, double[] into = null, double width = 0)
        {
            Tables t = world.Tables;
            CfgWorldMountHorse spec = t.Config.World.Mount.Horse;
            double toughness = t.Body.Body.Toughness;
            double lethalPierce = t.Weapons.Blades.LethalPierce;
            double share = SpecMachine(horse) ? 0 : (spec.ManBlood / horse.Mass) * spec.BleedShare;
            string zone = capsule.Part == "legs" ? "limb" : capsule.Part == "head" ? "head" : "trunk";
            double bleed = (Weapons.BleedRate(t, "cut", cut, zone) + Weapons.BleedRate(t, "pierce", pierce, zone)) * share;
            horse.Bleed += bleed;
            AddWound(horse.Wounds, capsule.Key, cut, pierce, blunt);
            if (attacker != null) horse.LastHitBy = attacker.Id;
            if (cut > 1) evt.Effects.Add(cut > 60 ? "a deep cut" : "cut");
            if (pierce > 1) evt.Effects.Add(pierce > 40 ? "run through" : "stabbed");
            // What the point opens on its way in, by where the horse's organs lie; and what it feels of it all (Mounted.Fright.cs).
            if (!SpecMachine(horse))
            {
                double[] way = into ?? (evt.Normal != null ? V3.Scale(evt.Normal, -1) : null);
                bool deep = pierce > 1 && Wound(world, horse, capsule, pierce, width > 0 ? width : t.Weapons.Puncture.Width, way, evt);
                double pain = Js.Min(Temper.Most, JsMath.Sqrt((cut + pierce) / Temper.Flesh) + blunt / Temper.Blow) + (deep ? Temper.Deep : 0);
                if (pain > 0.05) Hurt(world, horse, pain, way != null ? way[0] : 0, way != null ? way[2] : 0);
            }
            // A robot's leg link cut right through (robotdogs.js `legSever`): off at the hip; it shorts out, and down it goes.
            double? legSever = RobotHarm(horse, "legSever") ?? spec.Num("legSever");
            if (capsule.Part == "legs" && Truthy(legSever) && cut > legSever.Value && !Severed(horse, capsule.Key))
            {
                SeverMountLeg(world, horse, capsule.Key, evt, attacker);
                return;
            }
            if (capsule.Part == "legs" && blunt + cut > (RobotHarm(horse, "legBreak") ?? spec.LegBreak))
            {
                horse.Lame = true;
                evt.Effects.Add("its leg broken");
                BringDown(world, horse, "goes down on a broken leg");
            }
            // A point or a missile through the brain, deep enough to reach it through the skull (`brainDepth`): down dead at once.
            if (capsule.Part == "head" && pierce > lethalPierce * toughness * spec.BrainDepth && ThroughBrain(horse, evt, capsule.Radius))
            {
                evt.Effects.Add("through the brain");
                BringDown(world, horse, "killed through the brain");
            }
            if (capsule.Part == "head" && blunt > (RobotHarm(horse, "headStun") ?? spec.HeadStun))
            {
                evt.Effects.Add("stunned");
                BringDown(world, horse, "drops from a blow to the head");
            }
            horse.Trauma += blunt;
            if (horse.Trauma > (RobotHarm(horse, "trunkFatal") ?? spec.TrunkFatal) * toughness) BringDown(world, horse, "killed by the blows");
        }

        /// <summary>
        /// :1558 `horse.wounds[key] = (horse.wounds[key] ?? 0) + cut + pierce + blunt`, added left to right as the source does (((w + cut) +
        /// pierce) + blunt, not w + (cut + pierce + blunt)). A part struck first goes last (E4a: the wounds keyed in the order struck).
        /// </summary>
        private static void AddWound(OrderedMap<string, double> wounds, string key, double cut, double pierce, double blunt) =>
            wounds[key] = (wounds.TryGetValue(key, out double was) ? was : 0) + cut + pierce + blunt;

        /// <summary>:1594 throughBrain: whether a wound's line, in at `evt.point` along `-evt.normal` as deep as the head is across (2 `reach`), meets the brain.</summary>
        private static bool ThroughBrain(Horse horse, SimEvent evt, double reach)
        {
            Brain brain = horse.Brain;
            if (brain == null || SpecMachine(horse) || evt == null || evt.Point == null || evt.Normal == null) return false;
            double[] along = V3.Normalize(V3.Scale(evt.Normal, -1));
            double[] toBrain = V3.Sub(brain.At, evt.Point);
            double depth = Js.Max(0, Js.Min(2 * reach, V3.Dot(toBrain, along)));
            return V3.Length(V3.Sub(toBrain, V3.Scale(along, depth))) < brain.Radius;
        }

        // (:1607 severMountLeg, a robot's leg cut off at the hip, is in Mounted.Robot.cs with the robot's other mechanics.)

        // ---- health, timers, down (:1632-1675) ----------------------------------------------------------------------------------------------

        /// <summary>:1643 horseHealth: the horse's harm for the screen: `harm` 0 (sound) to 1 (down), `bleeding` fast, `lame`; null for no horse.</summary>
        public static HorseHealth HorseHealthOf(Tables t, Horse horse)
        {
            if (horse == null) return null;
            CfgWorldMountHorse spec = t.Config.World.Mount.Horse;
            double blood = horse.BloodLost / CollapseShare(t);
            double blows = horse.Trauma / ((RobotHarm(horse, "trunkFatal") ?? spec.TrunkFatal) * t.Body.Body.Toughness);
            bool down = horse.State != "up";
            double harm = down ? 1 : Js.Min(1, Js.Max(Js.Max(blood, blows), horse.Lame == true ? HorseHealthLame : 0));
            return new HorseHealth(harm, !down && horse.Bleed >= HorseHealthFastBleed, horse.Lame == true, down);
        }

        /// <summary>:1654 horseTimers: the horse's timers each step: it bleeds, and down it goes past what it can lose.</summary>
        public static void HorseTimers(World world, Horse horse, double dt)
        {
            Tables t = world.Tables;
            if (horse.Fright > 0) horse.Fright = horse.Fright.Value * JsMath.Exp(-dt / Temper.Fades);
            if (horse.Bleed > 0)
            {
                horse.BloodLost += horse.Bleed * dt;
                horse.Bleed *= JsMath.Exp(-dt / t.Weapons.Blades.ClotSeconds);
                if (horse.BloodLost >= CollapseShare(t)) BringDown(world, horse, "bled out");
            }
        }

        /// <summary>:1666 bringDown: down it goes (once): over onto a side (a draw), and its rider thrown (keepSeat).</summary>
        public static void BringDown(World world, Horse horse, string reason)
        {
            if (horse.State != "up") return;
            horse.State = "falling";
            horse.Fall = 0;
            horse.Side = world.Rng.Next() < 0.5 ? 1 : -1;
            // (A horse fallen in the mud is down floundering, not dead: it lies there as one on a broken leg does.)
            horse.Dead = reason != "falls in the mud" && (horse.Lame != true || reason != "goes down on a broken leg");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "horseDown", Horse = horse.Id, Rider = horse.Rider, Attacker = horse.LastHitBy, Effects = new List<string> { reason } });
            if (Ear(world)) HorseCry(world, horse, "neigh");
        }
    }
}
