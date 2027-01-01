// Slice C7.3b (intent): the blows and the defences begun (physics.js 2945-3305): throwPunch (a strike begun: its cost, its aim and scatter,
// its second blade), skillScatter, edgeTilt, manNear, nearestAnyone, BLOCKS and blockFor, holdGuard, undeflectable, assistedDeflect,
// tooHeavyToDeflect, overswing, beatenThrough, and perform (a defence, a rush, a shoot or a clinch begun). blockerOf and payForBlocks
// (:3221-3244) are in Intent.Detail.cs.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        /// <summary>
        /// physics.js:2945 throwPunch(world, fighter, type, zone = null, { heavy, at, riposte, coil, gap, man }): a strike begun at his man (or at
        /// a place, `at`; or at a man named, `man`), true if begun. A whole-body move (rush, clinch, shoot) is perform's.
        /// </summary>
        public static bool ThrowPunch(World world, Fighter fighter, string type, string zone = null, bool heavy = false, double[] at = null, bool riposte = false, double coil = 0, bool gap = false, Fighter man = null)
        {
            Tables t = world.Tables;
            CfgWorld w = Cw(world);
            MoveSpec spec = type != null && t.Moves.All.TryGetValue(type, out MoveSpec found) ? found : null;
            if (spec?.Kind == "rush" || spec?.Kind == "clinch" || spec?.Kind == "shoot") return Perform(world, fighter, type);
            // Set for horse: only a short jab (physics/setpoint.js).
            if (fighter.Brace != null && SetPoint.BraceForbids(world, fighter, spec)) return false;
            // Thrown at a place (`at`): at whoever stands there, or at the empty air; at a man named (`man`, the finisher's), at him.
            Fighter target = man ?? (at != null ? ManNear(world, fighter, at, w.AimedAtWithin) : Arms.OpponentFor(world, fighter));
            // The blade it is struck with (two blades: the one in the striking hand).
            Weapon blade = spec?.Path == "blade" ? BladeFor(fighter, spec) : null;
            // The weapon's own work in the stroke (physics/effort.js), and raising one heavier than heavyFrom (and the harder, the weaker he is).
            double lift = blade != null && blade.Held ? Js.Max(N(blade.Spec.Mass) / w.Weapons.HeavyFrom, Effort.SwingEffort(t, blade.Spec, N(fighter.Body.Reach), spec, fighter.Body.Load)) / (blade.Handling?.Speed ?? 1) : 1;
            // A bow's draw is what the bow stores at the draw he makes (physics/effort.js bowShotCost), not the move's one price.
            Weapon bow = spec?.Path == "aim" && fighter.Weapon != null && fighter.Weapon.Held && JsValueRead.Truthy(fighter.Weapon.Spec.DrawN) ? fighter.Weapon : null;
            // (A weapon art draws none: the surge it spends pays for it, weaponarts.js.)
            double cost = spec != null && spec.Art != true ? (bow != null ? Effort.BowShotCost(t, bow.Spec, bow.Handling?.DrawEnergy) : N(spec.Cost) * (heavy ? w.Heavy.CostFactor : 1) * lift) : 0;
            // An empty gun is not fired: the same button starts loading it (no mark needed).
            if (spec?.Path == "aim" && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Shot != null && !fighter.Weapon.Loaded)
            {
                if (fighter.State == FighterStates.Up && fighter.Punch == null)
                {
                    fighter.Reloading = true;
                    fighter.JsSet("reloading");
                }
                return false;
            }
            double drain = cost / N(fighter.Body.Aerobic);
            // On his knees by his own choice (the player's crawl), or fighting on from the ground with a leg gone: a blow of the hand, low and weak.
            bool fromKnees = fighter.Crawling == true && (fighter.Player == true || fighter.GroundFight == true) && spec?.Kind == "strike" && spec.Limb != null && spec.Limb.EndsWith("Hand", System.StringComparison.Ordinal) && spec.Path != "aim";
            // Nothing with a limb he has lost (maiming.js).
            if (spec?.Kind == "strike" && LimbGone(world, fighter, spec.Limb)) return false;
            // On a ladder his hands are on its rungs: he strikes only from its head (physics/ladders.js).
            if (fighter.Climbing != null && fighter.Climbing.Top != true) return false;
            // (Told to hold his fire, or the fight's first seconds: no arrow, bolt or ball loosed; the man played is his own master.)
            if (spec?.Path == "aim" && (fighter.HoldFire == true || world.Time < (world.OpeningHoldUntil ?? 0)) && fighter.Player != true) return false;
            // Flinching from a near miss (physics/suppression.js): no blow begun and no shot, until it passes.
            if (fighter.Flinch > 0 && fighter.Player != true) return false;
            if (spec == null || spec.Kind != "strike" || (target == null && at == null) || fighter.Punch != null || fighter.Committed > 0 || fighter.Throwing != null || fighter.Pistolling != null
                || fighter.State != FighterStates.Up || (fighter.Crawling == true && !fromKnees) || fighter.Netted != null || fighter.Pain != null || (fighter.Stamina < drain && !Overdraws(fighter))
                || (spec.Bash == true && fighter.Shield == null)) return false;
            // From the saddle only what is before him (WORLD.mount.arc: inRiderArc): nothing behind, nor square beside him.
            if (fighter.Mount != null && !RiderReach.InRiderArc(world.Tables, fighter, at ?? Fighters.Point(target.X, P.Pelvis), spec.Limb?.Substring(0, 1))) return false;
            // A blade caught in a wolf-brush's branches strikes nothing until it is free (physics/brush.js).
            if (blade != null && fighter.Caught != null && blade == Brush.CaughtBlade(fighter)) return false;
            string aimZone = fromKnees ? "legs" : System.Array.IndexOf(spec.Zones, zone) >= 0 ? zone : spec.Zones[0];
            // A heavy weapon is hard to steer: past heavyFrom its blows wander (couched, only `couched.wander` of that).
            double heft = blade != null && blade.Held ? Js.Max(0, N(blade.Spec.Mass) / w.Weapons.HeavyFrom - 1) * (spec.Couched != null ? N(spec.Couched.Wander) : 1) : 0;
            // His skill: how near the mark his blow goes (a point needs it most; a gun aims by its own spread).
            double laid = SkillScatter(world, fighter, spec, (Arms.StyleOf(t, fighter.Style)?.AimJitter ?? 0) + w.Weapons.HeavyAimJitter * heft) * (spec.Art == true ? w.Skill.ArtScatter : 1);
            // A point thrust by hand at a man on his feet goes `fightScatter` of a novice's way off however skilled the hand.
            double moving = blade != null && blade.Held && spec.Mode == "thrust" && spec.Couched == null && spec.Art != true && target?.State == FighterStates.Up ? w.Skill.AimError.Point * w.Skill.FightScatter : 0;
            double jitter = Js.Max(laid, moving);
            // The weapon's line set to within an angle, its point off by that angle times how far out of the hand it is (a move `placed`: none).
            double reach = blade != null && blade.Held && spec.Placed == null ? w.Skill.HoldAngle * N(blade.Spec.Length) * Js.Min(1, 2 * (1 - (fighter.Body.Skill ?? 0.5))) : 0;
            double wander = (heft > 0 ? SkillScatter(world, fighter, spec, w.Weapons.HeavyAimJitter * heft) : 0) + reach;
            // (`gap`: a point laid for where his armour parts at that zone, BLADES.gaps.aimFor: the armpit, the throat.)
            string gapMark = gap && spec.Mode == "thrust" ? GapAimFor(t, aimZone) : null;
            double[] mark = at ?? Arms.AimPoint(world.Tables, world.Memo, target, gapMark ?? aimZone, spec);
            double[] aimed = mark;
            if (jitter > 0)
            {
                double x = (world.Rng.Next() * 2 - 1) * jitter;
                double y = (world.Rng.Next() * 2 - 1) * jitter;
                double z = (world.Rng.Next() * 2 - 1) * jitter;
                aimed = V3.Add(mark, new[] { x, y, z });
            }
            var punch = new Punch
            {
                TypeValue = type, Spec = spec, Zone = aimZone, T = 0, Age = 0, Aim = Fighters.ToLocal(fighter, aimed), Target = target?.Id, Landed = false, PeakSpeed = 0,
                Limb = ParticleIndex(t, spec.Limb), Heavy = heavy, Load = heavy ? w.Heavy.LoadSeconds : 0,
                // Made without the lunge's step (ai.js AI.pointRoom: his man already about the point).
                Planted = false,
                // A place in the world: the strike follows it as he turns to it.
                At = at != null ? aimed : null,
                // How far off his mark it went (a couched point carried in keeps it as it follows him).
                Miss = V3.Sub(aimed, mark),
            };
            // How far an untrained hand turns the blade off true (rad); then the rest of the literal, in its order.
            punch.EdgeTilt = EdgeTilt(world, fighter, spec);
            punch.Wander = wander;
            // The share of its turn the trunk is wound back first (`coil`: a weapon art's, or the player's blow from a side, control.js).
            punch.Coil = JsValueRead.Truthy(coil) ? coil : JsValueRead.Truthy(spec.Coil) ? spec.Coil : null;
            punch.Drain = drain;
            // (physics.js:3015's literal: every key a stroke gains as it goes is named in it, holding undefined, "so that every stroke has one shape".)
            punch.JsKeysFrom("type", "spec", "zone", "t", "age", "aim", "target", "landed", "peakSpeed", "limb", "heavy", "load", "planted", "at", "miss", "edgeTilt", "wander",
                "riposte", "finisher", "with", "burst", "drove", "stopped", "through", "driven", "fired", "drawn", "hits", "line", "quick", "rideOffset", "low", "rangeOff",
                "weak", "beaten", "coil", "drain");
            for (int k = 0; k < StrokeKeysUnset; k += 1) punch.JsSetUndefined(StrokeKeyUnset(k));
            if (punch.Coil == null) punch.JsSetUndefined("coil");
            fighter.Punch = punch;
            // A riposte: struck as the other blade (or the guard) takes his.
            if (riposte) fighter.Punch.Riposte = true;
            if (fromKnees) fighter.Punch.Weak = w.Crawl.Strike;
            // Two blades at once (`with`: the other hand's move, `withDelay` s behind): its own stroke, its own zone, the same scatter off the mark.
            MoveSpec second = spec.With != null ? t.Moves.All[spec.With] : null;
            if (second != null && fighter.OffWeapon != null && fighter.OffWeapon.Held && BladeFor(fighter, second) != blade)
            {
                string secondZone = second.Zones[0];
                double[] secondMark = at ?? Arms.AimPoint(world.Tables, world.Memo, target, secondZone);
                double[] secondAim = V3.Add(secondMark, V3.Sub(aimed, mark));
                fighter.Punch.With = new Punch
                {
                    TypeValue = spec.With, Spec = second, Zone = secondZone, T = -(spec.WithDelay ?? 0), Age = 0, Aim = Fighters.ToLocal(fighter, secondAim), Target = target?.Id, Landed = false, Load = 0,
                    At = at != null ? secondAim : null, EdgeTilt = fighter.Punch.EdgeTilt, Heavy = false,
                };
                // (physics.js:3045's literal: type, spec, zone, t, age, aim, target, landed, load, at, edgeTilt, heavy, beaten: undefined.)
                fighter.Punch.With.JsKeysFrom("type", "spec", "zone", "t", "age", "aim", "target", "landed", "load", "at", "edgeTilt", "heavy", "beaten");
                fighter.Punch.With.JsSetUndefined("beaten");
                fighter.Punch.JsSet("with");
                fighter.Stats.Dual = (fighter.Stats.Dual ?? 0) + 1;
            }
            if (blade != null && blade == fighter.OffWeapon) fighter.Stats.OffStrikes = (fighter.Stats.OffStrikes ?? 0) + 1;
            DrawStamina(world, fighter, drain);
            fighter.Stats.Thrown += 1;
            if (heavy) world.Events.Add(new SimEvent { Time = world.Time, Kind = "heavy", Attacker = fighter.Id, Punch = type, Effects = new List<string>() });
            // Heard: a blow loaded with everything he has (a heavy one) comes with a grunt.
            if (heavy && world.Ear != null) SoundLog.SoundVoice(world, fighter, "effort", 1);
            return true;
        }

        // The keys physics.js:3015's literal names holding undefined (every key a stroke gains as it goes), the `at`th in its order: read by
        // index, not a list made at every stroke, nor a static array (ArchitectureTests.NoMutableStaticStateInHacsSim).
        private const int StrokeKeysUnset = 18;

        private static string StrokeKeyUnset(int at)
        {
            switch (at)
            {
                case 0: return "riposte";
                case 1: return "finisher";
                case 2: return "with";
                case 3: return "burst";
                case 4: return "drove";
                case 5: return "stopped";
                case 6: return "through";
                case 7: return "driven";
                case 8: return "fired";
                case 9: return "drawn";
                case 10: return "hits";
                case 11: return "line";
                case 12: return "quick";
                case 13: return "rideOffset";
                case 14: return "low";
                case 15: return "rangeOff";
                case 16: return "weak";
                default: return "beaten";
            }
        }

        /// <summary>`P[name]`: a particle's index by its name (BodyTables.Particles); undefined (NaN here) for a name that is none.</summary>
        private static double ParticleIndex(Tables t, string name)
        {
            int at = name == null ? -1 : System.Array.IndexOf(t.Body.Particles, name);
            return at < 0 ? double.NaN : at;
        }

        /// <summary>`BLADES.gaps.aimFor[zone]`: the gap a point is laid for at that zone (`body`, `head`), undefined (null) at any other.</summary>
        private static string GapAimFor(Tables t, string zone)
        {
            BladesGapsAimFor aimFor = t.Weapons.Blades.Gaps.AimFor;
            if (zone == "body") return aimFor.Body;
            if (zone == "head") return aimFor.Head;
            return null;
        }

        /// <summary>
        /// physics.js:3065 skillScatter(fighter, spec, scatter): how far off the mark (m, each way) a blow of this kind goes in his hands: the
        /// scatter it has anyway narrowed by his skill, and below 0.5 a novice's error added (WORLD.skill.aimError by the blow's kind).
        /// </summary>
        public static double SkillScatter(World world, Fighter fighter, MoveSpec spec, double scatter)
        {
            if (spec == null || spec.Path == "aim") return scatter;
            CfgWorldSkill rule = Cw(world).Skill;
            double skill = fighter.Body.Skill ?? 0.5;
            Weapon blade = spec.Path == "blade" ? BladeFor(fighter, spec) : null;
            WeaponSpec held = blade != null && blade.Held ? blade.Spec : null;
            double error = held == null ? rule.AimError.Hand : spec.Mode == "thrust" ? rule.AimError.Point : JsValueRead.Truthy(held.Harm?.Swing?.Cut) ? rule.AimError.Blade : rule.AimError.Blunt;
            return scatter * Js.Min(1, 2 * (1 - skill)) + error * Js.Max(0, 1 - 2 * skill);
        }

        /// <summary>physics.js:3081 edgeTilt(world, fighter, spec): how far an untrained hand turns the edge off true this blow (rad), drawn.</summary>
        private static double EdgeTilt(World world, Fighter fighter, MoveSpec spec)
        {
            double untrained = Js.Max(0, 1 - 2 * (fighter.Body.Skill ?? 0.5));
            if (!JsValueRead.Truthy(untrained) || spec?.Path != "blade" || fighter.Weapon == null || !fighter.Weapon.Held) return 0;
            double[] range = Cw(world).Skill.EdgeTilt;
            double least = range[0];
            double most = range[1];
            return untrained * (least + (most - least) * world.Rng.Next());
        }

        /// <summary>physics.js:3093 manNear(world, fighter, at, within): who stands nearest a place aimed at, within `within` m; an enemy in the fight first.</summary>
        public static Fighter ManNear(World world, Fighter fighter, double[] at, double within)
        {
            Fighter best = null;
            double bestScore = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other == fighter || other.Dormant == true || other.Fled == true) continue;
                double distance = JsMath.Hypot(other.X[P.Pelvis * 3] - at[0], other.X[P.Pelvis * 3 + 2] - at[2]);
                double score = distance + (Hostile(other, fighter) && InFight(other) ? 0 : Cw(world).AimedAtOthers);
                if (distance <= within && score < bestScore)
                {
                    best = other;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>physics.js:3109 nearestAnyone(world, fighter, range): the man nearest this one within `range` m, enemy or not, awake or lying.</summary>
        public static Fighter NearestAnyone(World world, Fighter fighter, double range)
        {
            Fighter best = null;
            double bestScore = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other == fighter || other.Dormant == true || other.Fled == true || other.State == FighterStates.Out) continue;
                double distance = JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
                double score = distance + (Hostile(other, fighter) ? 0 : Cw(world).AimedAtOthers);
                if (distance <= range && score < bestScore)
                {
                    best = other;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>physics.js:3126 BLOCKS: the blocks a guard is held with (content-as-data: DefenceSpec names, S5).</summary>
        public static bool IsBlock(string name) => name == "guard" || name == "weaponBlock" || name == "shieldBlock";

        /// <summary>physics.js:3129 blockFor(fighter): the block he holds: his shield, his weapon across, or his arms.</summary>
        public static string BlockFor(World world, Fighter fighter)
        {
            if (fighter.Shield != null) return "shieldBlock";
            if (fighter.Weapon != null && fighter.Weapon.Held && WeaponBlocks(Arms.StyleOf(world.Tables, fighter.Style))) return "weaponBlock";
            return "guard";
        }

        /// <summary>`STYLES[fighter.style]?.defences?.weaponBlock`, read for its truth.</summary>
        private static bool WeaponBlocks(StyleSpec style) => style?.Defences != null && style.Defences.TryGetValue("weaponBlock", out double weight) && JsValueRead.Truthy(weight);

        /// <summary>physics.js:3140 holdGuard(world, fighter, striker): the guard held, put back as each block runs out, set to meet `striker`'s blow.</summary>
        public static void HoldGuard(World world, Fighter fighter, Fighter striker)
        {
            if (Deflect.GuardHold(world, fighter, world.Time) <= 0)
            {
                if (IsBlock(fighter.Defence?.Name) || fighter.Defence?.Name == "parry") { fighter.Defence = null; fighter.JsSet("defence"); }
                return;
            }
            double? from = striker != null && fighter.Stamina >= Cw(world).GuardHeld.SpentBelow ? striker.Id : (double?)null;
            if (fighter.Punch == null && fighter.Defence == null) Perform(world, fighter, BlockFor(world, fighter), from: from, held: true);
            else if (IsBlock(fighter.Defence?.Name) && from.HasValue && fighter.Defence.From != from)
            {
                fighter.Defence.From = from;
                fighter.Defence.Cover = null;
            }
        }

        /// <summary>physics.js:3161 undeflectable(attacker, defender): the stroke he is making at the defender is too heavy for a deflect.</summary>
        public static bool Undeflectable(World world, Fighter attacker, Fighter defender)
        {
            Punch punch = attacker.Punch;
            if (punch == null || punch.Landed || punch.Target != defender.Id) return false;
            return TooHeavyToDeflect(world, attacker, punch, defender);
        }

        /// <summary>physics.js:3171 assistedDeflect(world, attacker, punch, defender): the man played's deflect, fresh, in its arc, and not beaten.</summary>
        public static bool AssistedDeflect(World world, Fighter attacker, Punch punch, Fighter defender)
        {
            if (defender.Player != true || !Deflect.Deflecting(world, defender, world.Time) || Feints.TakenIn(world, defender, punch) || TooHeavyToDeflect(world, attacker, punch, defender)) return false;
            double dx = attacker.X[P.Pelvis * 3] - defender.X[P.Pelvis * 3];
            double dz = attacker.X[P.Pelvis * 3 + 2] - defender.X[P.Pelvis * 3 + 2];
            double off = JsMath.Atan2(-dz, dx) - defender.Yaw;
            return System.Math.Abs(JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off))) <= Cw(world).Deflect.Arc;
        }

        /// <summary>physics.js:3180 tooHeavyToDeflect(attacker, punch, defender): the rule of undeflectable for a stroke, whatever its state.</summary>
        public static bool TooHeavyToDeflect(World world, Fighter attacker, Punch punch, Fighter defender)
        {
            Tables t = world.Tables;
            if (punch.Spec.Path != "blade" || !Deflect.DeflectsWith(defender)) return false;
            Weapon blade = BladeFor(attacker, punch.Spec);
            if (blade == null || !blade.Held) return false;
            if (punch.Spec.Couched != null && attacker.Mount != null) return true;
            double theirs = Weapons.EffectiveMassAt(t, world.Memo.Weapons, blade.Spec, ArmKg(attacker.Body, blade.Main) * 0.6, N(blade.Spec.Length) * Cw(world).Deflect.StrikeAt, ArmLength(attacker));
            double mine = Weapons.EffectiveMassAt(t, world.Memo.Weapons, defender.Weapon.Spec, ArmKg(defender.Body, defender.Weapon.Main) * 0.6, N(defender.Weapon.Spec.Length) * 0.5, ArmLength(defender));
            return BeatenThrough(world, theirs, mine) > 0;
        }

        /// <summary>`fighter.body.limbKg[`${side}Arm`]`.</summary>
        private static double ArmKg(BodyModel body, string side) => side == "l" ? body.LimbKg.LArm : side == "r" ? body.LimbKg.RArm : double.NaN;

        /// <summary>:3186 `arm(fighter)`: upper arm and forearm to the fist.</summary>
        private static double ArmLength(Fighter fighter) => fighter.Body.Lengths.UpperArm + fighter.Body.Lengths.ForearmToFist;

        /// <summary>physics.js:3195 overswing(fighter, punch): a weapon stroke that met nothing, braked by himself: committed, and out of breath for it.</summary>
        private static void Overswing(World world, Fighter fighter, Punch punch)
        {
            MoveSpec spec = punch.Spec;
            if (spec.Path != "blade" || punch.Landed || punch.Stopped == true || JsValueRead.Truthy(punch.Beaten) || spec.Couched != null) return;
            Weapon blade = BladeFor(fighter, spec);
            if (blade == null || !blade.Held) return;
            CfgWorldMiss rule = Cw(world).Miss;
            double heft = Js.Min(rule.Cap, Effort.StrokeHeft(world.Tables, blade.Spec, N(fighter.Body.Reach), ModeOnly(spec.Mode), fighter.Body.Load));
            double seconds = rule.Seconds * JsMath.Sqrt(Js.Max(0, heft)) * (spec.Mode == "thrust" ? rule.Thrust : 1);
            fighter.Committed = Js.Max(fighter.Committed ?? 0, seconds);
            fighter.JsSet("committed");
            DrawStamina(world, fighter, N(punch.Drain) * rule.Breath);
        }

        /// <summary>`{ mode: spec.mode }` (:3200): a move with its mode alone, as strokeHeft reads it (no refWeapon: WORLD's reference).</summary>
        private static MoveSpec ModeOnly(string mode) => new MoveSpec { Mode = mode };

        /// <summary>physics.js:3213 beatenThrough(mass, against): the share of its speed a blow keeps through a blade met across its line, or 0.</summary>
        public static double BeatenThrough(World world, double mass, double against)
        {
            BladesTable blades = world.Tables.Weapons.Blades;
            BladesBeatThrough rule = blades.BeatThrough;
            double braced = against * rule.Braced;
            double kept = (mass - blades.ClashRestitution * braced) / (mass + braced);
            return kept >= rule.From ? kept : 0;
        }

        /// <summary>
        /// physics.js:3246 perform(world, fighter, name, { side = random ±1, from = null, held = false }): a defence, a pin, a rush, a shoot or a
        /// clinch begun; true if begun. (`side`'s default is drawn as the call begins, before anything is asked: JS default parameters.)
        /// </summary>
        public static bool Perform(World world, Fighter fighter, string name, double? side = null, double? from = null, bool held = false)
        {
            Tables t = world.Tables;
            CfgWorld w = Cw(world);
            double sideOf = side ?? (world.Rng.Next() < 0.5 ? 1 : -1);
            // (Getting up, once he is on one knee, his arms are free to ward: Rising.OnHisKnee.)
            if (fighter.State != FighterStates.Up && !(IsBlock(name) && Rising.OnHisKnee(fighter)) || fighter.Netted != null) return false;
            if (fighter.Jump != null && fighter.Jump.Over.HasValue && fighter.Jump.Phase != "land") return false;
            if (name == "shieldBlock" && fighter.Shield == null) name = "guard";
            if (name == "shieldBlock" && fighter.ShieldOpen > world.Time) return false;
            if ((name == "weaponBlock" || name == "parry") && fighter.Caught != null) return false;
            DefenceSpec defenceSpec = name != null && t.Moves.Defences.TryGetValue(name, out DefenceSpec d) ? d : null;
            if (fighter.Brace != null && SetPoint.BraceForbids(world, fighter, MoveNamed(t, name), defenceSpec != null)) return false;
            if (defenceSpec != null)
            {
                if (fighter.Player == true && name != "guard" && !held) DrawStamina(world, fighter, w.Overdraft.DefenceCost / N(fighter.Body.Aerobic));
                fighter.Defence = new Defence { Name = name, T = 0, Seconds = N(defenceSpec.Seconds), Side = sideOf, From = from, Cover = null };
                if (name == "guard") fighter.GuardHigh = N(t.Moves.Defences["guard"].Seconds);
                if (name == "slip")
                {
                    fighter.Slip = N(t.Moves.Defences["slip"].Seconds);
                    fighter.SlipSide = fighter.Defence.Side;
                    fighter.JsSet("slipSide");
                }
                return true;
            }
            if (name == "pin") return Grappling.StartPin(world, fighter);
            MoveSpec spec = MoveNamed(t, name);
            Fighter target = Arms.OpponentFor(world, fighter);
            // On his hands and knees he has no feet under him to charge, shoot at the legs or clinch with (the web let him).
            if (fighter.Crawling == true) return false;
            if (spec == null || target == null || fighter.Punch != null || fighter.Rush != null || (fighter.Stamina < N(spec.Cost) / N(fighter.Body.Aerobic) && fighter.Player != true)) return false;
            if (spec.Kind == "rush")
            {
                fighter.Rush = new Rush { T = 0, Duration = N(spec.Duration), Hit = false };
                if (world.Ear != null) SoundLog.SoundVoice(world, fighter, "effort", 1);
            }
            else if (spec.Kind == "shoot")
            {
                if (!Grappling.Shootable(t, fighter, target)) return false;
                fighter.Rush = new Rush { T = 0, Duration = N(spec.Duration), Hit = false, Shoot = target.Id };
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "shoot", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string>() });
            }
            else if (spec.Kind == "clinch")
            {
                int heldAt = Grappling.ClinchGrip(t, fighter, target).Index;
                double distance = V3.Length(V3.Sub(Fighters.Point(target.X, heldAt), Fighters.Point(fighter.X, heldAt == P.Neck ? P.Neck : P.LShoulder)));
                if (distance > fighter.Body.Reach * w.Clinch.Range) return false;
                double share = Grip(t, fighter) / (Grip(t, fighter) + Grip(t, target));
                fighter.Clinch = new Clinch { Target = target.Id, T = 0, Duration = N(spec.Duration) * (0.5 + share), Hands = spec.Hands != null ? new List<string>(spec.Hands) : new List<string> { "l", "r" } };
                fighter.Clinch.JsKeysFrom("target", "t", "duration", "hands"); // physics.js:3294 the literal
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "clinch", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string>() });
            }
            else return false;
            if (spec.Art != true) DrawStamina(world, fighter, N(spec.Cost) / N(fighter.Body.Aerobic));
            return true;
        }

        /// <summary>`MOVES[name]`, or undefined (null).</summary>
        private static MoveSpec MoveNamed(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        /// <summary>:3294 `grip(who)`: both fists' strike force, by his grappling.</summary>
        private static double Grip(Tables t, Fighter who) => (who.Body.StrikeForce[P.LHand] + who.Body.StrikeForce[P.RHand]) * (0.5 + Grappling.GrapplingOf(t, who));
    }
}
