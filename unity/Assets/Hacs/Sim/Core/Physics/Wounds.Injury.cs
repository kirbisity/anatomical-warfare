// physics.js:11534-11929 (slice C7.4b): what the blows add up to. The deflect's reel and its big form (throwDownOpen, reel, reelBy), the
// stagger an armoured man takes instead of a fall (staggerInstead), a fighter's judgement of a blow and a foe (guardOverrun, strikeThreat,
// reachOf, fullSpec), the chin (concussionCapacity, chinNow), damage and injury (addDamage, injure, injuryOf, drainInjury, boneShare,
// reachesArtery, sufferInjuries), the legs and the blood (legCapacity, legShare, collapseAt, deathAt), health (injuryMark, partHealth,
// limbLoss, bodyHarm), the end of a bout for one man (knockOut, knockDown) and the hand's speed (trackHandSpeed). Not :11408-11533
// (hitParticle .. stagger: C7.2's Knocks.cs, called from here).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Wounding
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>`key.replace(/^[lr](?=[A-Z])/, '')`: a side's part without its side.</summary>
        internal static string Unsided(string key) => key.Length >= 2 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z' ? key.Substring(1) : key;

        /// <summary>physics.js:11543 throwDownOpen(world, fighter, event): a big deflect's striker broken open, his to be executed.</summary>
        internal static void ThrowDownOpen(World world, Fighter fighter, SimEvent simEvent)
        {
            WoundsPending.BreakOpen(world, fighter, simEvent);
            // On his feet, his head up and his face to the man before him: thrown down, he lay on his face and the point had nowhere to go.
            if (fighter.State == "up" && fighter.Mount == null)
            {
                fighter.ExecutableUntil = world.Time + world.Tables.Config.World.Deflect.Big.Open;
            }
        }

        /// <summary>physics.js:11550 reel(world, fighter, energy, event).</summary>
        internal static void Reel(World world, Fighter fighter, double energy, SimEvent simEvent) =>
            ReelBy(world, fighter, Js.Min(1, energy / world.Tables.Config.World.Deflect.ReelJoules), simEvent);

        /// <summary>physics.js:11559 reelBy(world, fighter, share, event): his arm jarred out of line, `share` of the way from the reel's fewest seconds to its most.</summary>
        public static void ReelBy(World world, Fighter fighter, double share, SimEvent simEvent)
        {
            var spec = world.Tables.Config.World.Deflect;
            if (fighter.State != "up") return;
            double seconds = spec.Reel[0] + (spec.Reel[1] - spec.Reel[0]) * share;
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            if (seconds > fighter.Stagger)
            {
                fighter.Stagger = seconds;
                fighter.StaggerFor = seconds;
            }
            simEvent.Effects.Add("reels (" + Js.ToFixed(seconds, 1) + " s)");
        }

        /// <summary>physics.js:11573 staggerInstead(world, fighter, severity, event): a blow that would drop an armoured man staggers him instead.</summary>
        public static bool StaggerInstead(World world, Fighter fighter, double severity, SimEvent simEvent)
        {
            if (!Knocks.Armoured(world.Tables, fighter) || fighter.Stagger > 0 || severity >= world.Tables.Config.World.Stagger.Overwhelm) return false;
            return Knocks.Stagger(world, fighter, severity, simEvent);
        }

        private static double ArmLength(Fighter fighter) => fighter.Body.Lengths.UpperArm + fighter.Body.Lengths.ForearmToFist;

        /// <summary>physics.js:11585 guardOverrun(attacker, defender): how much of the blow `attacker` is throwing would come through `defender`'s block.</summary>
        public static double GuardOverrun(World world, Fighter attacker, Fighter defender)
        {
            Tables t = world.Tables;
            var cfg = t.Config.World;
            Punch punch = attacker.Punch;
            if (punch == null) return 0;
            MoveSpec spec = punch.Spec;
            BodyModel body = attacker.Body;
            BodyModel mine = defender.Body;
            string side = spec.Limb.Substring(0, 1);
            Weapon blade = spec.Path == "blade" ? SolverPending.BladeFor(attacker, spec) : null;
            double heavy = punch.Heavy == true ? cfg.Heavy.MassFactor : 1;
            bool leg = spec.Limb.Contains("Foot") || spec.Limb.Contains("Knee");
            double limbKg = LimbKg(body, side + (leg ? "Leg" : "Arm"));
            int limb = ArmourWearFns.Particle(t, spec.Limb);
            double mass;
            double speed;
            string block = WoundsPending.BlockFor(world, defender);
            if (blade != null && blade.Held)
            {
                if (spec.Couched != null && attacker.Mount != null) return 1;
                double along = N(blade.Spec.Length) * cfg.Deflect.StrikeAt;
                mass = Weapons.EffectiveMassAt(t, world.Memo.Weapons, blade.Spec, LimbKg(body, blade.Main + "Arm") * 0.6, along, ArmLength(attacker)) * heavy;
                // (The head of a swung weapon goes faster than the hand by its lever; a thrust comes at the hand's speed.)
                speed = Driven(cfg, body, limb, leg, limbKg, ArmLength(attacker), blade.Spec.Mass ?? 0) * (spec.Mode == "thrust" ? 1 : (ArmLength(attacker) + along) / ArmLength(attacker));
            }
            else
            {
                // (A fist or a foot on a blade held across is fended off by it, whoever throws it: registerBladeBlock.)
                if (block == "weaponBlock") return 0;
                mass = ((spec.Mass.Arm ?? 0) * LimbKg(body, side + "Arm") + (spec.Mass.Leg ?? 0) * LimbKg(body, side + "Leg") + (spec.Mass.Body ?? 0) * N(body.MassKg)) * N(body.Technique) * heavy * (leg ? body.Gear.Kick : 1);
                speed = Driven(cfg, body, limb, leg, limbKg, ArmLength(attacker), 0);
            }
            if (block == "shieldBlock")
            {
                double braced = defender.Shield.Spec.Mass + mine.Segments["lForearm"].Mass + mine.Segments["lUpperArm"].Mass + N(mine.MassKg) * 0.3;
                double shieldImpulse = ((mass * braced) / (mass + braced)) * speed * (1 + cfg.Restitution);
                // (Met at the board's middle, an arm's bend out from the shoulder: half the arm's length of lever.)
                double moment = shieldImpulse * 0.5 * ArmLength(defender);
                double held = mine.StrikeForce[P.LHand] * ArmLength(defender) * cfg.Shield.HoldSeconds * Js.Max(0.2, defender.MotorScale);
                return moment > held ? 1 - held / moment : 0;
            }
            if (block == "weaponBlock")
            {
                Weapon weapon = defender.Weapon;
                double against = Weapons.EffectiveMassAt(t, world.Memo.Weapons, weapon.Spec, LimbKg(mine, weapon.Main + "Arm") * 0.6, N(weapon.Spec.Length) * 0.5, ArmLength(defender));
                if (WoundsPending.BeatenThrough(world, mass, against) > 0) return 1;
                double bladeImpulse = ((mass * against) / (mass + against)) * speed * (1 + t.Weapons.Blades.ClashRestitution);
                double[] at = V3.Add(RootsFeetPlaceholders.Point(defender.X, P.Neck), V3.Scale(Yaw.Rotate(new double[] { 1, 0, 0 }, defender.Yaw), cfg.GuardCover.Out * N(mine.HeightM) + mine.Segments["trunk"].SkinRadius));
                return Contacts.ParryGives(world, defender, weapon, bladeImpulse, at, against);
            }
            // His arms: the sounder one, put up WORLD.guardCover.out of his height before what the blow is aimed at.
            string key = PartHealth(world.Tables, defender, "lForearm") >= PartHealth(world.Tables, defender, "rForearm") ? "lForearm" : "rForearm";
            double struck = mine.Segments[key].Mass + mine.Segments["trunk"].Mass * 0.25;
            double impulse = ((mass * struck) / (mass + struck)) * speed * (1 + cfg.Restitution);
            BluntTable rule = t.Blunt;
            double armMass = mine.Segments[key].Mass + t.Body.Body.GloveKg + rule.GuardUpperArm * mine.Segments[key.Substring(0, 1) + "UpperArm"].Mass;
            // (As a block put up would hold it: he is judging whether to put one up.)
            double force = rule.GuardHold * mine.StrikeForce[key[0] == 'l' ? P.LHand : P.RHand] * Js.Max(0.2, defender.MotorScale) * Overdraft.FatigueScale(t.Config, defender.Stamina) * PartHealth(t, defender, key);
            return Blunt.GuardGives(t, impulse, armMass, force, cfg.GuardCover.Out * N(mine.HeightM)).Through;
        }

        // guardOverrun's `driven(carried)`: WORLD.threatSpeedShare of the speed his limb's striking force gives its mass and what it carries.
        private static double Driven(CfgWorld cfg, BodyModel body, int limb, bool leg, double limbKg, double armLength, double carried) =>
            cfg.ThreatSpeedShare * Js.Min(At(body.TopSpeed, limb), JsMath.Sqrt((2 * At(body.StrikeForce, limb) * (leg ? body.Lengths.Thigh + body.Lengths.Shank : armLength)) / (limbKg + carried)));

        /// <summary>`array[P[name]]`: undefined (NaN) for no particle.</summary>
        private static double At(double[] array, int index) => index >= 0 && index < array.Length ? array[index] : double.NaN;

        /// <summary>`body.limbKg[name]` ('lArm', 'rLeg', ...).</summary>
        private static double LimbKg(BodyModel body, string name)
        {
            switch (name)
            {
                case "lArm": return body.LimbKg.LArm;
                case "rArm": return body.LimbKg.RArm;
                case "lLeg": return body.LimbKg.LLeg;
                case "rLeg": return body.LimbKg.RLeg;
                default: return double.NaN;
            }
        }

        /// <summary>physics.js:11646 strikeThreat(attacker, defender): how hard one fighter can hurt another, over the defender's chin.</summary>
        public static double StrikeThreat(World world, Fighter attacker, Fighter defender)
        {
            var cfg = world.Tables.Config.World;
            BodyModel body = attacker.Body;
            double head = N(defender.Body.HeadEffectiveMass);
            StyleSpec style = attacker.Style != null && world.Tables.Moves.Styles.TryGetValue(attacker.Style, out StyleSpec own) ? own : null;
            double technique = N(body.Technique) * (style != null ? style.Technique ?? 1 : 1);
            double cross = Landing(cfg, (0.6 * body.LimbKg.RArm + 0.012 * N(body.MassKg)) * technique, cfg.ThreatSpeedShare * body.TopSpeed[P.RHand], 1, head);
            bool kicks = (style != null && style.Attacks != null && style.Attacks.TryGetValue("roundhouse", out double roundhouse) ? roundhouse : 0) > 0.1;
            double kick = kicks ? 0.45 * Landing(cfg, (0.55 * body.LimbKg.RLeg + 0.025 * N(body.MassKg)) * technique, cfg.ThreatSpeedShare * body.TopSpeed[P.RFoot], 1.45, head) : 0;
            // A weapon in hand is a threat of another order: a cut or a stab ends it.
            double weapon = attacker.Weapon != null && attacker.Weapon.Held ? N(attacker.Weapon.Spec.Threat) : 1;
            return (Js.Max(cross, kick) * weapon) / ChinNow(world.Tables, defender);
        }

        private static double Landing(CfgWorld cfg, double mass, double speed, double rotation, double head)
        {
            double reduced = (mass * head) / (mass + head);
            return ((reduced * speed * (1 + cfg.Restitution)) / head) * rotation;
        }

        /// <summary>physics.js:11663 reachOf(fighter): how far a fighter's attacks reach, the arm and whatever is in the hand.</summary>
        public static double ReachOf(Fighter fighter)
        {
            if (fighter.Weapon == null || !fighter.Weapon.Held) return N(fighter.Body.Reach);
            // A whip reaches with its thong.
            WeaponSpec spec = FullSpec(fighter.Weapon);
            return N(fighter.Body.Reach) + (spec.Reach ?? N(spec.Length) * 0.75);
        }

        /// <summary>physics.js:11674 fullSpec(weapon): a weapon's spec at its own grip.</summary>
        public static WeaponSpec FullSpec(Weapon weapon) =>
            weapon.GripBase != null && weapon.GripBase.Slides != true && !weapon.BraceLead.HasValue ? weapon.GripBase : weapon.Spec;

        /// <summary>physics.js:11679 concussionCapacity(fighter): total brain strain that puts this fighter down, given knockdowns so far.</summary>
        public static double ConcussionCapacity(Tables t, Fighter fighter) =>
            t.Config.World.ConcussionCapacity * N(fighter.Body.Chin) * (1 + t.Config.World.ConcussionAfterKnockdown * fighter.Knockdowns);

        /// <summary>physics.js:11684 chinNow(fighter): the head speed change (m/s) that drops this fighter now.</summary>
        public static double ChinNow(Tables t, Fighter fighter)
        {
            var hurt = t.Config.World.Hurt;
            double headDamage = fighter.Damage.TryGetValue("head", out double head) ? head : 0;
            return N(fighter.Body.Chin) * (1 - hurt.ChinPerHeadDamage * headDamage) * Js.Max(0.5, 1 - hurt.ChinPerKnockdown * fighter.Knockdowns);
        }

        /// <summary>physics.js:11694 addDamage(fighter, key, deltaV, blocked, toBone = 1): damage to a body segment, 0 to 1, and its injury.</summary>
        public static void AddDamage(Tables t, Fighter fighter, string key, double deltaV, bool blocked, double toBone = 1)
        {
            var cfg = t.Config.World;
            double capacity = (cfg.DamageCapacity.Num(Unsided(key)) ?? 20) * t.Body.Body.Toughness;
            double share = (deltaV * (blocked ? cfg.BlockedDamageShare : 1)) / capacity;
            fighter.Damage[key] = Js.Min(1, (fighter.Damage.TryGetValue(key, out double had) ? had : 0) + share);
            fighter.DamageVersion += 1;
            // The injury itself, uncapped (in the part's capacities). `toBone`: of a cut or a stab in a limb, the share that counts.
            if (toBone <= 0) return;
            Injure(fighter, key, share * toBone);
        }

        /// <summary>physics.js:11711 injure(fighter, key, amount): a part's injury from a blow; the head's and the trunk's come due.</summary>
        public static void Injure(Fighter fighter, string key, double amount)
        {
            if (!(amount > 0)) return;
            if (key == "head" || key == "trunk")
            {
                if (fighter.TraumaDue == null) fighter.TraumaDue = new OrderedMap<string, double>(true);
                fighter.TraumaDue[key] = (fighter.TraumaDue.TryGetValue(key, out double due) ? due : 0) + amount;
                return;
            }
            if (fighter.Trauma == null) fighter.Trauma = new OrderedMap<string, double>(true);
            fighter.Trauma[key] = (fighter.Trauma.TryGetValue(key, out double had) ? had : 0) + amount;
        }

        private static double Of(OrderedMap<string, double> map, string key) => map != null && map.TryGetValue(key, out double value) ? value : 0;

        /// <summary>physics.js:11723 injuryOf(fighter, key): a part's whole injury, felt and still to be.</summary>
        public static double InjuryOf(Fighter fighter, string key) => Of(fighter.Trauma, key) + Of(fighter.TraumaDue, key);

        /// <summary>physics.js:11732 drainInjury(fighter, dt): the injury come due to the head and the trunk felt over `dt`.</summary>
        public static void DrainInjury(Tables t, Fighter fighter, double dt)
        {
            OrderedMap<string, double> due = fighter.TraumaDue;
            if (due == null) return;
            if (fighter.Trauma == null) fighter.Trauma = new OrderedMap<string, double>(true);
            List<string> keys = null;
            for (int slot = 0; slot < due.Slots; slot++)
                if (due.TryAt(slot, out string _, out double left) && !(left <= 0)) { keys = new List<string>(); due.KeysInto(keys); break; }
            // (Nothing left to feel in any part: nothing below would write.)
            if (keys == null) return;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                double felt = Js.Min(due[key], (Js.Max(due[key], InjuryMark(t, key)) / t.Config.World.Injury.DrainSeconds) * dt);
                if (!(felt > 0)) continue;
                due[key] -= felt;
                fighter.Trauma[key] = Of(fighter.Trauma, key) + felt;
            }
        }

        /// <summary>physics.js:11745 boneShare(joules, square, near = null): of a limb wound, the share that reaches the bone.</summary>
        public static double BoneShare(Tables t, double joules, double square, double? near = null)
        {
            var spec = t.Weapons.Blades.Bone;
            double reach = spec.GrazeShare + (1 - spec.GrazeShare) * square;
            // (On a man's limb, by the flesh it has to go through to the bone there, `near` J; without it, BLADES.bone's fleshJ and fullJ.)
            if (near.HasValue) return Js.Max(0, Js.Min(1, (joules * reach) / Js.Max(1e-6, near.Value)));
            return Js.Max(0, Js.Min(1, (joules - spec.FleshJ) / (spec.FullJ - spec.FleshJ))) * reach;
        }

        /// <summary>
        /// physics.js:11762 reachesArtery(defender, capsule, closest, contactPoint, normal, dir, left, edge, point0): whether an edge or a point in
        /// a thigh or an upper arm has opened its artery.
        /// </summary>
        public static bool ReachesArtery(World world, Fighter defender, CapsuleCacheList capsule, Closest closest, double[] contactPoint, double[] normal, double[] dir,
            SectionLeft left, double edge, double point0)
        {
            Tables t = world.Tables;
            var spec = t.Weapons.Blades.Bleed.Artery;
            Segment segment = defender.Body.Segments[capsule.Key];
            string side = capsule.Key.Substring(0, 1);
            string other = side == "l" ? "r" : "l";
            double[][] ends = Capsules.CapsuleEnds(defender, capsule);
            double[] from = ends[0], to = ends[1];
            double[] axis = V3.Normalize(V3.Sub(to, from));
            double[] centre = V3.Add(from, V3.Scale(V3.Sub(to, from), Js.Max(0, Js.Min(1, closest.T))));
            double[] toward = V3.Sub(RootsFeetPlaceholders.Point(defender.X, ArmourWearFns.Particle(t, capsule.Key.EndsWith("Thigh", System.StringComparison.Ordinal) ? other + "Hip" : other + "Shoulder")), centre);
            double[] inward = V3.Sub(toward, V3.Scale(axis, V3.Dot(toward, axis)));
            if (V3.Length(inward) < 1e-6) return false;
            double[] vessel = V3.Add(centre, V3.Scale(V3.Normalize(inward), segment.BoneRadius + spec.Vessel * Js.Max(0, segment.MuscleRadius - segment.BoneRadius)));
            double radius = capsule.Radius;
            LodgeDepthResult went = Lodge.LodgeDepth(t, left, radius, segment.BoneRadius, edge, point0);
            if (went.Thrust)
            {
                double[] off = V3.Sub(vessel, contactPoint);
                double along = V3.Dot(off, dir);
                return along > 0 && along <= went.Depth && V3.Length(V3.Sub(off, V3.Scale(dir, along))) <= spec.Channel;
            }
            // (Its depth from the skin where the edge came in; deeper than the part's middle, the bone is between.)
            double below = V3.Dot(V3.Sub(contactPoint, vessel), normal);
            return went.Depth >= below && (below <= radius || went.Bone >= 1.8 * segment.BoneRadius);
        }

        /// <summary>physics.js:11788 BREAKS_AT: the joint that goes when a segment is broken.</summary>
        internal static string BreaksAt(string segment)
        {
            switch (segment)
            {
                case "Forearm": return "Elbow";
                case "UpperArm": return "Elbow";
                case "Shank": return "Knee";
                case "Thigh": return "Hip";
                default: return null;
            }
        }

        /// <summary>physics.js:11794 sufferInjuries(world, fighter): injury piled up past what a part can take; a limb breaks, the trunk or skull kills.</summary>
        public static void SufferInjuries(World world, Fighter fighter)
        {
            var spec = world.Tables.Config.World.Injury;
            OrderedMap<string, double> trauma = fighter.Trauma;
            // (Whose they are said to be, made only for a man they kill: most steps they do not.)
            SimEvent Credit() => new SimEvent { Time = world.Time, Kind = "injuries", Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id, Effects = new List<string>() };
            // (Heard: the chest or the skull stove in. world.ear: never on a world the census saw.)
            if (Of(trauma, "trunk") >= spec.TrunkFatal)
            {
                if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundWound(world, fighter, "crush", 1, SoundLog.ParticleAt(fighter, P.Neck));
                KnockOut(world, fighter, Credit(), "died of his injuries", "killed");
                return;
            }
            if (Of(trauma, "head") >= spec.HeadFatal)
            {
                if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundWound(world, fighter, "crush", 1, SoundLog.ParticleAt(fighter, P.Head));
                KnockOut(world, fighter, Credit(), "skull broken", "killed");
                return;
            }
            // (`Object.entries(trauma)`: a plain object's pairs, keys and values taken as the loop starts, the integer-like keys first and
            // the rest in insertion order. breakJoint writes no trauma; a write would not be seen.)
            // (A part under the breaking amount breaks nothing: with none over it, there is no pair to look at.)
            bool any = false;
            for (int slot = 0; slot < trauma.Slots && !any; slot++) any = trauma.TryAt(slot, out string _, out double held) && held >= spec.LimbBreak;
            if (!any) return;
            var entries = new List<KeyValuePair<string, double>>();
            trauma.EntriesInto(entries);
            for (int i = 0; i < entries.Count; i++)
            {
                string key = entries[i].Key;
                double amount = entries[i].Value;
                string breaks = BreaksAt(Unsided(key));
                string joint = breaks != null ? key.Substring(0, 1) + breaks : null;
                if (joint != null && amount >= spec.LimbBreak && !fighter.Broken.Contains(joint)) Solver.BreakJoint(world, fighter, joint, key);
            }
        }

        /// <summary>physics.js:11815 legCapacity(): leg damage (summed m/s) that makes a leg give way.</summary>
        public static double LegCapacity(Tables t) => t.Config.World.LegCapacity * t.Body.Body.Toughness;

        /// <summary>physics.js:11820 legShare(fighter): how far gone his legs are, 0..1. (`world` for its tables: legBroken reads LEG_CUTS.)</summary>
        public static double LegShare(World world, Fighter fighter)
        {
            if (WoundsPending.LegBroken(world, fighter)) return 1;
            return Js.Min(1, Js.Max(fighter.LegDamage.L, fighter.LegDamage.R) / LegCapacity(world.Tables));
        }

        /// <summary>physics.js:11826 collapseAt(): share of blood lost that collapses a man.</summary>
        public static double CollapseAt(Tables t) => t.Weapons.Blades.CollapseAt * t.Body.Body.Toughness;

        /// <summary>physics.js:11831 deathAt(): share of blood lost that kills him.</summary>
        public static double DeathAt(Tables t) => CollapseAt(t) * t.LeafBody.Maiming.DeathOver;

        /// <summary>physics.js:11839 injuryMark(key): the injury a part takes before it is gone.</summary>
        internal static double InjuryMark(Tables t, string key)
        {
            var spec = t.Config.World.Injury;
            return key == "head" ? spec.HeadFatal : key == "trunk" ? spec.TrunkFatal : spec.LimbBreak;
        }

        /// <summary>physics.js:11845 partHealth(fighter, key, due = false): a body part's health, 1 (whole) to 0.</summary>
        public static double PartHealth(Tables t, Fighter fighter, string key, bool due = false)
        {
            if (fighter.SeveredCapsules != null && fighter.SeveredCapsules.Contains(key)) return 0;
            if (fighter.Broken != null)
                for (int slot = 0; slot < fighter.Broken.Slots; slot++)
                {
                    if (!fighter.Broken.TryAt(slot, out string joint)) continue;
                    if (joint != "neck" && t.JointSegments.TryGetValue(joint, out string[] segments) && System.Array.IndexOf(segments, key) >= 0) return 0;
                }
            // (`due`: with the injury still to be felt counted: where his health is falling to.)
            double coming = due ? Of(fighter.TraumaDue, key) : 0;
            return Js.Max(0, 1 - (Of(fighter.Trauma, key) + coming) / InjuryMark(t, key));
        }

        /// <summary>physics.js:11863 ARM_CUT_JOINTS and :11864 LEG_CUT_JOINTS: the joints a limb is cut off at.</summary>
        private static bool CutJointOf(bool arm, string joint) => arm ? joint == "wrist" || joint == "elbow" || joint == "shoulder" : joint == "ankle" || joint == "knee" || joint == "hip";

        /// <summary>physics.js:11854 limbLoss(fighter, segments): one limb's weight on his health (`segments`: its upper and its lower, LIMBS).</summary>
        private static double LimbLoss(Tables t, Fighter fighter, string upper, string lower, bool arm)
        {
            // (`upper.slice(0, 1)` is its first letter: l or r; read in place, no string made. `arm`: the upper ends in "Arm", as the four callers' do.)
            char side = upper[0];
            var spec = t.Config.World.Injury.Severed;
            double lost = 0;
            if (fighter.Severed != null)
                for (int i = 0; i < fighter.Severed.Count; i++)
                {
                    Severed cut = fighter.Severed[i];
                    if (cut.Side != null && cut.Side.Length == 1 && cut.Side[0] == side && CutJointOf(arm, cut.Joint)) lost = Js.Max(lost, N(spec.Share.Num(cut.Joint)));
                }
            if (lost > 0) return spec.Base + spec.PerMass * lost;
            return t.Config.World.Injury.LimbWeight * (1 - Js.Min(PartHealth(t, fighter, upper), PartHealth(t, fighter, lower)));
        }

        /// <summary>physics.js:11873 bodyHarm(fighter, due = false): how hurt the body is, 0 (fresh) to 1 (spent).</summary>
        public static double BodyHarm(Tables t, Fighter fighter, bool due = false)
        {
            double vital = PartHealth(t, fighter, "head", due) * PartHealth(t, fighter, "trunk", due);
            double limbs = 0;
            // (physics.js:11836 LIMBS, in its order.)
            limbs = limbs + LimbLoss(t, fighter, "lUpperArm", "lForearm", true);
            limbs = limbs + LimbLoss(t, fighter, "rUpperArm", "rForearm", true);
            limbs = limbs + LimbLoss(t, fighter, "lThigh", "lShank", false);
            limbs = limbs + LimbLoss(t, fighter, "rThigh", "rShank", false);
            double blood = Js.Min(1, (fighter.BloodLost ?? 0) / CollapseAt(t));
            // (And frostbite, unannounced: physics/afflictions.js. fighter.coldHarm: census never saw it, absent.)
            double injured = 1 - vital * (1 - Js.Min(1, limbs)) * (1 - blood) * (1 - Js.Min(1, fighter.Gunshot ?? 0)) * (1 - WoundsPending.ColdHarm(fighter));
            return Js.Min(1, Js.Max(fighter.Concussion / ConcussionCapacity(t, fighter), injured));
        }

        /// <summary>physics.js:11885 knockOut(world, defender, event, reason, kind = 'knockout'): out on the spot, the bout over for him.</summary>
        public static void KnockOut(World world, Fighter defender, SimEvent simEvent, string reason, string kind = "knockout")
        {
            bool standing = defender.State == "up" || defender.State == "rising";
            defender.State = "out";
            // (Dead of it: no later death of the blood lost to log, bleedOn.)
            if ((kind == "killed" || kind == "drowned") && !defender.DiedAt.HasValue) defender.DiedAt = world.Time;
            Arms.DropWeapon(world, defender, "dropped");
            Arms.DropShield(world, defender, "dropped");
            // Finished off where he lay, he was already counted down.
            if (standing) defender.Knockdowns += 1;
            defender.Punch = null;
            defender.JsSet("punch");
            defender.Rush = null;
            defender.JsSet("rush");
            defender.Clinch = null;
            defender.JsSet("clinch");
            simEvent.Effects.Add(reason);
            simEvent.Knockout = true;
            Fighter by = FighterAt(world, simEvent.Attacker);
            if (standing && by != null) by.Stats.KnockdownsScored += 1;
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = kind, Fighter = defender.Id, Attacker = simEvent.Attacker, Punch = simEvent.Punch, Point = simEvent.Point, Effects = new List<string> { reason },
            });
            // Heard: a man killed dies aloud (world.ear: never on a world the census saw).
            if (RootsFeetPlaceholders.Ear(world) && kind != "knockout") SoundLog.SoundVoice(world, defender, "death", 1);
        }

        /// <summary>`world.fighters[id]`: undefined (null) for no such fighter.</summary>
        internal static Fighter FighterAt(World world, double? id)
        {
            if (!id.HasValue || id.Value < 0 || id.Value != System.Math.Floor(id.Value) || id.Value >= world.Fighters.Count) return null;
            return world.Fighters[(int)id.Value];
        }

        /// <summary>physics.js:11906 knockDown(world, defender, event, reason): down, counted.</summary>
        public static void KnockDown(World world, Fighter defender, SimEvent simEvent, string reason)
        {
            var cfg = world.Tables.Config.World;
            defender.State = "down";
            defender.Stagger = 0;
            Arms.ShakenLoose(world, defender);
            defender.Knockdowns += 1;
            defender.Punch = null;
            defender.JsSet("punch");
            defender.Rush = null;
            defender.JsSet("rush");
            defender.Clinch = null;
            defender.JsSet("clinch");
            // A man little hurt is up sooner (WORLD.rise.freshDown of the count when fresh).
            double harmed = cfg.Rise.FreshDown + (1 - cfg.Rise.FreshDown) * BodyHarm(world.Tables, defender);
            defender.DownTimer = (cfg.DownSecondsMin + world.Rng.Next() * cfg.DownSecondsRange) * harmed + defender.Knockdowns;
            simEvent.Effects.Add(reason);
            Fighter by = FighterAt(world, simEvent.Attacker);
            if (by != null) by.Stats.KnockdownsScored += 1;
        }

        /// <summary>physics.js:11921 trackHandSpeed(fighter): the punch's peak speed on its way in.</summary>
        public static void TrackHandSpeed(Fighter fighter)
        {
            // Only the punch on its way in: after contact the glove's speed is rebound.
            Punch punch = fighter.Punch;
            if (punch == null || punch.Landed || punch.T > N(punch.Spec.ExtendUntil)) return;
            int limb = (int)(punch.Limb ?? double.NaN) * 3;
            double speed = JsMath.Sqrt(fighter.V[limb] * fighter.V[limb] + fighter.V[limb + 1] * fighter.V[limb + 1] + fighter.V[limb + 2] * fighter.V[limb + 2]);
            punch.PeakSpeed = Js.Max(punch.PeakSpeed ?? double.NaN, speed);
            fighter.Stats.LastHandSpeed = punch.PeakSpeed.Value;
            fighter.Stats.MaxHandSpeed = Js.Max(fighter.Stats.MaxHandSpeed, speed);
        }
    }
}
