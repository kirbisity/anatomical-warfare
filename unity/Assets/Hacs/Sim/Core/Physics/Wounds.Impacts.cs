// physics.js:10412-11127 (slice C7.4b): a weapon lands (registerWeaponImpact), a limb meets a blade (BLADE_MEETS, registerBladeBlock), a
// blow meets a shield (registerShieldImpact, strikerVelocity, shieldArmGives), a weapon art's hook (towardHips, hookLeg, hookShield), and a
// strike pressed on a shield (pressOnShield). Called from C7.4a's contact code (Contacts.Pending.cs's placeholders: I1 swaps them for these).
//
// Not verifiable alone: every path runs into calls of unmerged slices (strokeOf aside: protectionAt, strainGrip, heldBlades, C7.1; the
// deflect and the arts, C7.3b) or of C7.4a's private helpers (helmetGlance, struckMassOf, bluntAt, pushBack, shieldArmTakes,
// shieldArmBreaks: WoundsPending names them). Its parity is the Contacts phase's at I1.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Wounding
    {
        // (physics.js:111 BLOCKING is Arms.Blocking since A8b-2: its copy here is dropped.)

        /// <summary>physics.js:3126 BLOCKS: the blocks he holds (Contacts.Blocks, the one table).</summary>
        private static bool Blocks(string name) => Contacts.Blocks(name);

        /// <summary>physics.js:113 RECOIL[limb] for a side, `RECOIL.Hand` for any other limb (the callers' `?? RECOIL.Hand`).</summary>
        private static List<double[]> Recoil(Tables t, string limb, string side)
        {
            switch (limb)
            {
                case "Elbow": return new List<double[]> { Share(t, side + "Elbow", 1), Share(t, side + "Shoulder", 0.5) };
                case "Knee": return new List<double[]> { Share(t, side + "Knee", 1), Share(t, side + "Hip", 0.6) };
                case "Foot": return new List<double[]> { Share(t, side + "Foot", 1), Share(t, side + "Knee", 0.7), Share(t, side + "Hip", 0.35) };
                default: return new List<double[]> { Share(t, side + "Hand", 1), Share(t, side + "Elbow", 0.7), Share(t, side + "Shoulder", 0.35) };
            }
        }

        /// <summary>`[P[name], share]`: one link of a push's chain.</summary>
        private static double[] Share(Tables t, string name, double share) => new double[] { ArmourWearFns.Particle(t, name), share };

        private static int Part(Tables t, string name) => ArmourWearFns.Particle(t, name);

        /// <summary>`{ ...guard }` of an outfit's figures (hungOff's `under`), as the guard a blow meets.</summary>
        private static WoundGuard GuardOf(OutfitGuard guard) =>
            new WoundGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = guard.Deflects, Worn = guard.Worn, Bites = guard.Bites };

        /// <summary>`{ ...guard, deflects: false }`.</summary>
        private static WoundGuard Undeflecting(WoundGuard guard) =>
            new WoundGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = false, Worn = guard.Worn, Bites = guard.Bites, Stuff = guard.Stuff };

        /// <summary>`weapon.spec.brittle` as JS truth.</summary>
        private static bool Brittle(WeaponSpec spec) => spec.Brittle.HasValue && spec.Brittle.Value != 0 && !double.IsNaN(spec.Brittle.Value);

        private static bool IsCross(JsValue hilt) => hilt.Kind == JsKind.String && hilt.Text == "cross";

        /// <summary>What broke as a weapon struck: its `part`, the `reason`, and whether on its point (`driven`: breakWeapon's `at` null).</summary>
        private sealed class BrokeWith
        {
            public string Part;
            public string Reason;
            public bool Driven;
        }

        /// <summary>
        /// physics.js:10422 registerWeaponImpact(world, attacker, defender, striker, closest, capsule, normal, time): a weapon lands. True if it
        /// cut through (the blade carries on); null if it did not strike yet (before the drive, or touching too slowly), to be tried again.
        /// </summary>
        /// <summary>How near its point (m) a blade's touch is the point's own, to be kept on its line in the wound.</summary>
        private const double PointWithin = 0.15;

        public static bool? RegisterWeaponImpact(World world, Fighter attacker, Fighter defender, Striker striker, Closest closest, CapsuleCacheList capsule, double[] normal, double time)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            var blades = t.Weapons.Blades;
            // The blade that met him, and the stroke it is making (with two blades, each its own).
            Weapon weapon = striker.Weapon;
            Punch punch = SolverPending.StrokeOf(attacker, weapon);
            if (punch == null) return false;
            MoveSpec spec = punch.Spec;
            if (punch.T > StrikeLiveUntil(spec)) return false;
            if (punch.Load > 0 || punch.T < N(spec.Windup)) return null;
            if (punch.Hits == null) punch.Hits = new OrderedSet<JsValue>();
            // The haft's blows are its own (`haftHits`): a shaft driven along its length that knocks against him slides on past.
            bool haft = striker.Haft;
            if (haft && punch.HaftHits == null) punch.HaftHits = new OrderedSet<double>();
            // A sweep carries on through what it cuts, but not through a shield or a blade that stopped it.
            bool onThrough = !haft && punch.Through != null && (punch.Through.Id == defender.Id || (punch.Through.Clear && !Struck(punch, haft, defender.Id)));
            if (punch.Stopped == true || (!onThrough && (Struck(punch, haft, defender.Id) || (punch.Landed && spec.Sweep != true)))) return false;
            // (The stump of the limb it parted, its cut end on the blade's own plane, is passed, not met again: STUMP_OF.)
            if (onThrough && capsule.Key == punch.Through.Past) return true;
            WeaponSpec wspec = weapon.Spec;
            int main = Part(t, weapon.Main + "Hand");
            double distance = Contacts.StrikerDistance(t.Config, striker, closest.S);
            double[] bladeVelocity = V3.Lerp(WeaponPose.HandVelocityOf(attacker, main), weapon.TipVelocity, distance / N(wspec.Length));
            double[] struckVelocity = V3.Lerp(RootsFeetPlaceholders.Point(defender.V, (int)capsule.A), RootsFeetPlaceholders.Point(defender.V, (int)capsule.B), closest.T);
            double[] relative = V3.Sub(bladeVelocity, struckVelocity);
            double closing = -V3.Dot(relative, normal);
            if (closing < cfg.MinImpactSpeed) return null;
            // Low earth between the hand and him (a breastwork, a man's legs behind it): the blade is in the earth.
            if (FieldWorks.EarthBetween(world, RootsFeetPlaceholders.Point(attacker.X, main), closest.OnSecond))
            {
                punch.Stopped = true;
                if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundEvent(world, "arrowhit", closest.OnSecond, SoundLog.Data(new Sound { Speed = closing, Covering = "ground", Who = attacker.Id }, "at", "speed", "covering", "who"));
                return false;
            }
            // A blade running down along his neck, steeper than a cut that parts it, slides down it onto his shoulder: the blow is the shoulder's.
            if (capsule.Neck == true && !haft && EdgeSlant(defender, capsule, relative, weapon.Dir, normal) > 1 / JsMath.Pow(blades.TrunkCut.Steepest, 2)) return null;
            if (haft) punch.HaftHits.Add(defender.Id);
            else punch.Hits.Add(JsValue.Of(defender.Id));
            // On a curved helmet a blow not square to it skids. (An execution's point put to the sights; his neck is under the helmet's rim.)
            bool zoned = !string.IsNullOrEmpty(WoundsPending.FinisherZone(punch.Finisher)) && capsule.Key == "head";
            (double Share, double Twist) glance = zoned || capsule.Neck == true ? (1.0, 1.0) : Contacts.HelmetGlance(world, defender, capsule, relative, closing, closest.T, normal);
            // (A finisher's point is driven down with his weight: never slower than `finisher.drive` m/s.)
            double goingIn = Js.Max(closing, punch.Finisher?.Drive ?? 0) * glance.Share * (onThrough ? punch.Through.Keep : 1);

            BodyModel body = defender.Body;
            BladeStrikeResult strike = BladeStrike(world, attacker, weapon, punch, relative, distance, haft ? (double?)null : closest.S);
            double strikeMass = strike.StrikeMass, rigidMass = strike.RigidMass, along = strike.Along;
            // Met across, the weapon is stopped there, head and all; a haft running along its length (a thrust) slides on.
            if (!haft || along < cfg.Haft.Slides) punch.Landed = true;
            // (A man lying on the floor: it is behind the part, backedMass.)
            double partMass = Contacts.StruckMassOf(defender, capsule, closest.T);
            double struckMass = Contacts.BackedMass(t.Config, world.Memo, defender, capsule, normal, partMass);
            double reducedMass = (strikeMass * struckMass) / (strikeMass + struckMass);
            double impulse = reducedMass * goingIn * (1 + cfg.Restitution);
            // The energy the collision takes up: what an edge or a point spends going in.
            double energy = 0.5 * reducedMass * goingIn * goingIn;
            // The man played, his deflect fresh and in its window: deflected (physics/deflect.js). Not the AI's.
            if (WoundsPending.AssistedDeflect(world, attacker, punch, defender))
            {
                punch.Stopped = true;
                bool big = WoundsPending.BigDeflect(world, defender, world.Time);
                var deflect = new SimEvent
                {
                    Time = world.Time, Kind = "deflect", Fighter = defender.Id, ByPlayer = defender.Player == true, Attacker = attacker.Id, Punch = punch.TypeValue, Weapon = defender.Weapon.Kind,
                    Point = closest.OnFirst, Normal = normal, Impulse = impulse, Energy = energy, Parts = new List<string> { "blade", SoundLog.WeaponPart(world.Tables, world.Memo, weapon, distance) }, Slide = relative,
                    Assisted = true, Effects = new List<string> { "deflected with the " + defender.Weapon.Spec.Label.ToLowerInvariant() },
                };
                world.PendingImpulses.Add(new Impulse { Fighter = attacker, Shares = new List<double[]> { new double[] { main, 1 }, Share(t, weapon.Main + "Elbow", 0.5) }, Direction = normal, ImpulseValue = impulse });
                Reel(world, attacker, energy, deflect);
                if (big) ThrowDownOpen(world, attacker, deflect);
                world.Events.Add(deflect);
                if (RootsFeetPlaceholders.Ear(world))
                    SoundLog.SoundEvent(world, "clash", closest.OnFirst, SoundLog.Data(new Sound
                    {
                        Speed = goingIn, A = "blade", B = SoundLog.WeaponPart(world.Tables, world.Memo, weapon, distance), Mass = Js.Max(wspec.Mass ?? 1, defender.Weapon.Spec.Mass ?? 1),
                        Deflect = true, ByPlayer = JsValue.Of(defender.Player == true), Big = JsValue.Of(big), Energy = energy,
                    }, "at", "speed", "a", "b", "mass", "deflect", "byPlayer", "big", "energy"));
                return false;
            }
            // The haft: round wood, no edge and no point; the pommel: all blunt. (A war hammer swung beak first: the weapon's `beak` mix.)
            HarmMixResult beak = !haft && spec.Beak == true && wspec.Beak != null ? WoundsPending.BeakMix(wspec) : null;
            HarmMixResult mix = haft ? new HarmMixResult(cfg.Haft.Blunt, 0, 0) : Truthy(spec.Hilt) ? WoundsPending.HiltMix() : beak ?? Weapons.HarmMix(t, wspec, spec.Mode, along, closest.S);
            double contactSeconds = haft ? cfg.Haft.ContactSeconds : N(wspec.ContactSeconds);
            // A dagger driven into a man lying helpless: all point, little blunt (finisher.js).
            if (punch.Finisher != null) mix.Blunt *= punch.Finisher.Blunt;
            // An edge or point turned off true bites as much as it is square: the rest lands as the flat. A trained hand draws the edge.
            double drawn = 1 + cfg.Skill.Draw * 2 * ((attacker.Body.Skill ?? 0.5) - 0.5);
            mix.Cut *= drawn;
            mix.Pierce *= drawn;
            double trueEdge = JsMath.Pow(JsMath.Cos(punch.EdgeTilt), 2);
            if (trueEdge < 1)
            {
                double lost = (mix.Cut + mix.Pierce) * (1 - trueEdge);
                mix.Cut *= trueEdge;
                mix.Pierce *= trueEdge;
                mix.Blunt = Weapons.StoppedBlunt(t, mix.Blunt, lost * cfg.Skill.FlatBlunt);
            }
            // A dull edge is a wider one (physics/wear.js bluntEdge).
            if (!haft) WearFns.BluntEdge(t, weapon, mix);
            // (Armour hung beside a raised arm, the sode, has swung off it: physics/gaps.js hungOff.)
            HungOffResult hung = Gaps.HungOff(t, defender, capsule.Key);
            bool swungOff = hung != null && world.Rng.Next() < hung.Share;
            double[] contactPoint = V3.Add(closest.OnSecond, V3.Scale(normal, capsule.Radius));
            // What the armour there has left from the blows it has taken at that spot (physics/armourwear.js).
            ArmourSpot wornSpot = null;
            var struck = new StruckSide(t, defender, capsule.Key, normal);
            if (!swungOff)
            {
                Armour.CoverPiece piece = Arms.ArmourPieceAt(t, body.Gear, capsule.Key, closest.T, struck);
                wornSpot = ArmourWearFns.ArmourSpotAt(t, defender, capsule.Key, closest.T, normal, piece != null, piece?.Slot, piece?.Material, capsule.Radius);
            }
            ArmourLeft worn = ArmourWearFns.ArmourWornAt(t, defender, wornSpot);
            WoundGuard covered = swungOff ? GuardOf(hung.Under) : WoundGuard.Of(Arms.WornProtection(t, body.Gear, capsule.Key, Arms.ProtectionAt(t, body.Gear, capsule.Key, closest.T, struck), worn));
            // Into a gap in rigid armour (BLADES.gaps): only where there is one (physics/gaps.js gapZoneAt), then only what is under it.
            bool rigid = Gaps.RigidAt(t, covered, body.Gear) && mix.Cut + mix.Pierce > 0.2;
            string neckGap = capsule.Neck == true && !Contains(Gaps.GapsOf(t, body.Gear).Closed, "neck") ? "neck" : null;
            string gapZone = rigid ? (capsule.Neck == true ? neckGap : zoned ? WoundsPending.FinisherZone(punch.Finisher) : Gaps.GapZoneAt(t, defender, capsule.Key, contactPoint, normal)) : null;
            // A heavy point that wanders (punch.wander, m) is put into a gap the less often: a gap is a hand's breadth (`size`).
            double placed = blades.Gaps.Size / (blades.Gaps.Size + (punch.Wander ?? double.NaN));
            // (An open face is not found but met: as often as it is bare: BLADES.gaps.zones `open`.)
            BladesGapZone zoneSpec = gapZone != null ? blades.Gaps.Zones[gapZone] : null;
            bool bareFace = gapZone != null && zoneSpec != null && zoneSpec.Open.HasValue && zoneSpec.Open.Value != 0 && !double.IsNaN(zoneSpec.Open.Value);
            // (Where no plate covers the zone at all, the opening is met as the open face is: BLADES.gaps' chances are for a chink between plates.)
            bareFace = bareFace || Gaps.IsWide(t, body.Gear, gapZone);
            double gapFound = gapZone == null ? 0 : bareFace ? Gaps.GapChance(t, body.Gear, gapZone, spec.Mode)
                : (punch.Finisher != null ? punch.Finisher.Gap : spec.Placed ?? Gaps.GapChance(t, body.Gear, gapZone, spec.Mode)) * placed;
            // (A gap his own raised arm has opened is met, not found: physics/gaps.js gapExposure. An edge only where an edge goes.)
            double opened = gapZone != null && !bareFace && (spec.Mode == "thrust" || zoneSpec?.Edge == true) ? Gaps.GapExposure(t, defender, capsule.Key, gapZone, contactPoint) : 0;
            double found = gapFound > 0 ? (bareFace ? gapFound : gapFound * N(attacker.Body.Technique) * (0.5 + (attacker.Body.Skill ?? 0.5))) : 0;
            bool intoGap = (found > 0 || opened > 0) && world.Rng.Next() < opened + (1 - opened) * found;
            // (A row gaping where its laces are cut, or plates shifted: an opening there, met as often as it gapes.)
            bool intoGape = !intoGap && worn.Gape > 0 && mix.Cut + mix.Pierce > 0.2 && world.Rng.Next() < worn.Gape;
            WoundGuard protection = intoGap ? Undeflecting(Gaps.GapUnder(t, body.Gear, gapZone, covered)) : intoGape ? Undeflecting(Gaps.GapUnder(t, body.Gear, "lacing", covered)) : covered;
            bool blocked = Arms.Blocking(capsule.Key);
            // A brittle edge (obsidian) cuts only as well as it is still sharp.
            double sharp = weapon.Edge ?? 1;
            // A point on plate bites only if it meets it near square (BLADES.bite); slanting, it skids off. (A beak leads square to the haft.)
            bool pointLed = spec.Mode == "thrust" || beak != null;
            double facing = beak != null ? System.Math.Abs(V3.Dot(V3.Normalize(relative), normal)) : System.Math.Abs(V3.Dot(weapon.Dir, normal));
            // (A finisher's point is driven square down onto him: it does not skid.)
            double? bites = protection.Deflects == true ? blades.Bite : protection.Bites;
            bool skids = bites > 0 && pointLed && mix.Pierce > 0 && facing < bites && punch.Finisher == null;
            // (The point's share as it came: what of it the armour stops lands as a blow, BLADES.stopped, below.)
            double pointShare = mix.Pierce;
            if (skids)
            {
                mix.Cut = 0;
                mix.Pierce = 0;
            }
            // (The armour's draws, as they come below: the edge's proof, then the point's puncture.)
            double edgeDraw = energy * mix.Cut > 0 ? world.Rng.Next() : 0;
            double pointDraw = mix.Pierce > 0 ? world.Rng.Next() : 0;
            double? pointWidth = mix.Cut > 0 ? Weapons.CuttingWidth(t, Weapons.PointWidthOf(t, wspec), protection.Cut) : Weapons.PointWidthOf(t, wspec);
            // Met aslant, the way through hard armour is longer and asks the more of it (ArmourProof.Square, as of an arrow). A curved helmet's and breastplate's slope is in the blow already (glance).
            double square = pointLed && punch.Finisher == null && glance.Share >= 1 && (protection.Cut ?? 0) >= blades.Gaps.RigidFrom ? ArmourProof.Square(facing) : 1;
            // A finisher's point is leaned on as it goes in (finisherPress): the work of that push, as well as the blow's.
            double press = punch.Finisher != null && mix.Pierce > 0 ? FinisherPress(t, attacker, weapon, punch.Finisher.Lean, punch.Finisher.Depth) : 0;
            // A point thrust home loads what carries it along its length (physics/wear.js drivePoint); past the plate it may meet a bone.
            bool throughPlate = mix.Pierce > 0 && Weapons.PointThrough(t, energy * square + press, protection.Pierce, pointDraw, pointWidth) > 0;
            BoneMet onBone = throughPlate ? PointOnBone(world, defender, capsule, contactPoint, normal, weapon.Dir) : null;
            double stop = throughPlate ? cfg.Wear.Stop.Flesh : WearFns.StopIn(t, protection.Deflects, protection.Pierce);
            PointDrive driven = !haft && spec.Mode == "thrust" && mix.Pierce > 0 ? WearFns.DrivePoint(world, weapon, attacker, world.Time, energy, stop, onBone?.Stop, onBone?.Holds) : null;
            double goes = driven != null ? driven.Carried : energy;
            // A curved edge slides as it goes in and draws a longer cut through flesh and cloth (weapons.js sliceGain).
            double slice = mix.Cut > 0 && !haft ? Weapons.SliceGain(t, wspec, relative, weapon.Dir, distance, protection) : 1;
            // An edge cuts only with what it brings past the armour's proof against it (weapons.js EDGE_PROOF), and of that its share.
            double edgeJoules = goes * mix.Cut * (driven != null || haft ? 1 : EdgeAlongPart(t, defender, capsule, relative, weapon.Dir, normal));
            double edgeProof = edgeJoules > 0 ? Weapons.EdgeProofOf(t, protection.Cut, edgeDraw) : 0;
            double edgePast = Js.Max(0, edgeJoules - edgeProof);
            double cut = Weapons.EdgeThrough(t, protection.Cut, edgePast) * sharp * slice;
            // The point goes through only what it brings past the armour's puncture (weapons.js PUNCTURE, pointThrough).
            double pointJoules = mix.Pierce > 0 ? goes + press : 0;
            double pointGoes = Weapons.PointThrough(t, goes * square + press, protection.Pierce, pointDraw, pointWidth);
            // (The press is a push, not a blow: once the point is through he drives it on with all of it, only the armour's hold taken.)
            double pressGoes = pointGoes > 0 ? 1 - t.Weapons.Puncture.After * Js.Min(t.Weapons.Puncture.Most, protection.Pierce ?? 0) : 0;
            // A shaft or a blade that broke on its point carries into him as a blow only what it bore before it went.
            double borne = driven != null && driven.Snapped ? Js.Min(1, driven.Carried / energy) : 1;
            double blowJoules = energy * borne;
            double blowImpulse = impulse * JsMath.Sqrt(borne);
            // (The weapon's knock and the push behind it, blowPeak; drawn out by a helmet's padding or a rigid shell's, shellStretch; and by
            // what it meets there on this body: physics/blunt.js guardMeets.)
            BluntMeets meets = Contacts.BluntAt(world, defender, capsule, contactPoint, normal);
            double knockSeconds = contactSeconds * meets.Stretch * Contacts.ShellStretch(t.Config, body.Gear, capsule.Key, protection.Part());
            double peakForce = Contacts.BlowPeak(t.Config, blowImpulse, goingIn * JsMath.Sqrt(borne), knockSeconds, rigidMass, strikeMass, struckMass);
            double pierce = (goes * mix.Pierce * pointGoes + press * pressGoes) * sharp;
            // A heavy hard head drives part of its blow through armour (`crush`). (And the point stopped on the armour: BLADES.stopped.)
            double pointStopped = pointShare * (1 - pointGoes) * blades.Stopped;
            // (And an edge stopped on armour that does not turn it lands as a blow; plate turns it, and so does a rigid helmet.)
            bool turnsEdge = protection.Deflects == true || (capsule.Key == "head" && capsule.Neck != true && !intoGap && !intoGape && Contacts.RigidHelmet(world, body.Gear, protection.Part()));
            double edgeStopped = !turnsEdge && edgeJoules > 0 ? mix.Cut * (Js.Min(edgeJoules, edgeProof) / edgeJoules) * blades.Stopped : 0;
            // (Together no more than a bar's blow, BLADES.stoppedMost: weapons.js stoppedBlunt.)
            double landsBlunt = Weapons.StoppedBlunt(t, mix.Blunt, pointStopped + edgeStopped);
            double bluntShare = landsBlunt * (1 - (protection.Blunt ?? 0) * (1 - (haft ? 0 : IsCross(spec.Hilt) ? WoundsPending.HiltCrush() : wspec.Crush ?? 0)));
            // (An edge always glances off plate; a point that bites square does not.)
            bool glanced = skids || (turnsEdge && mix.Cut + mix.Pierce > 0.2 && !(pointLed && mix.Pierce > 0));
            // Glass on steel or hard armour chips.
            if (Brittle(wspec) && (protection.Cut ?? 0) >= blades.ChipsOn && mix.Cut + mix.Pierce > 0.2) Arms.Chip(world, attacker, weapon);   // (FIX-1 Q5: the blade that struck)
            // An edge dulls on what is harder than flesh, and the blade takes the jar of a blow on armour across it (physics/wear.js).
            BrokeWith broke = driven != null && driven.Snapped ? new BrokeWith { Part = driven.Part, Reason = driven.Reason, Driven = true } : null;
            if (!haft)
            {
                double hardness = WearFns.ArmourHardness(t, protection.Cut);
                double edgeShare = mix.Cut / Js.Max(1e-6, mix.Blunt + mix.Cut + mix.Pierce);
                WearFns.DullEdge(world, weapon, attacker, world.Time, energy * edgeShare, hardness);
                // (A point that skids off the plate is bent across at the point, as a lance that glanced off a breastplate.)
                string bent = pointLed && !skids ? null : WearFns.StrainBlade(world, weapon, attacker, world.Time, energy * hardness);
                if (bent != null && broke == null) broke = new BrokeWith { Part = "blade", Reason = bent };
                string bowed = skids && broke == null ? WearFns.StrikeShaft(world, weapon, attacker, world.Time, energy) : null;
                if (bowed != null) broke = new BrokeWith { Part = "shaft", Reason = bowed };
            }
            // Whether he was already out when it came (a man lying dead is not cut apart): before this blow's own consequences.
            bool wasOut = defender.State == "out";
            var simEvent = new SimEvent
            {
                Time = world.Time, Kind = blocked ? "blocked" : "landed", Attacker = attacker.Id, Defender = defender.Id, Weapon = weapon.Kind, Mode = spec.Mode,
                Off = weapon == attacker.OffWeapon ? true : (bool?)null, Riposte = attacker.Punch != null && attacker.Punch.Riposte == true ? true : (bool?)null,
                Punch = punch.TypeValue, Target = JsValue.Of(capsule.Key), Neck = capsule.Neck == true ? true : (bool?)null, Speed = closing, Impulse = impulse, Force = peakForce, HeadDeltaV = 0, Effects = new List<string>(),
                Point = contactPoint, Normal = normal, Edge = new[] { weapon.Dir[0], weapon.Dir[1], weapon.Dir[2] }, Travel = relative, Harm = bluntShare, Cut = cut, Pierce = pierce, PointJoules = pointJoules,
                PointGoes = pointGoes, Energy = energy, Along = JsValue.Of(along), At = closest.S, StrikeMass = strikeMass, BluntMix = mix.Blunt, Slice = slice == 1 ? (double?)null : slice,
                EdgeShare = (mix.Cut + mix.Pierce) / Js.Max(1e-6, mix.Blunt + mix.Cut + mix.Pierce), Haft = haft ? true : (bool?)null,
                GapZone = gapZone,
                // (How far along the part it met him: past coverage.js ARMOUR_COVER.handFrom of a forearm, his hand.)
                StruckAt = closest.T,
            };
            // (physics.js:10722's literal, its keys in its order, the `|| undefined` and `?? undefined` keys (and a punch with no type) holding
            // undefined; the keys added after log themselves: A5a-null-2b.)
            simEvent.JsKeysFrom("time", "kind", "attacker", "defender", "weapon", "mode", "off", "riposte", "punch", "target", "neck", "speed", "impulse",
                "force", "headDeltaV", "effects", "point", "normal", "edge", "travel", "harm", "cut", "pierce", "pointJoules", "pointGoes", "energy", "along",
                "at", "strikeMass", "bluntMix", "slice", "edgeShare", "haft", "gapZone", "struckAt");
            if (simEvent.Off == null) simEvent.JsSetUndefined("off");
            if (simEvent.Riposte == null) simEvent.JsSetUndefined("riposte");
            if (simEvent.Punch == null) simEvent.JsSetUndefined("punch");
            if (simEvent.Neck == null) simEvent.JsSetUndefined("neck");
            if (simEvent.Slice == null) simEvent.JsSetUndefined("slice");
            if (simEvent.Haft == null) simEvent.JsSetUndefined("haft");
            if (simEvent.GapZone == null) simEvent.JsSetUndefined("gapZone");
            if (intoGape) simEvent.GapZone = "lacing";
            // Where the last blow met him (drawing: the hung armour near it is knocked swinging, armourwearview.js).
            defender.BlowAt = new BlowAt { Time = world.Time, Point = contactPoint, Travel = relative, Impulse = impulse };
            // physics.js:10656 (a first write: the key goes last)
            // What the blow did to the armour at that spot (not where it went into a gap past it; into the lacing it went through the laces).
            if (wornSpot != null && !(intoGap && gapZone != "lacing") && !worn.Gone)
            {
                double[] up = V3.Normalize(V3.Sub(RootsFeetPlaceholders.Point(defender.X, P.Neck), RootsFeetPlaceholders.Point(defender.X, P.Pelvis)));
                double work = ArmourWearFns.WearWork(t, wornSpot.Construction, edgeJoules, pointJoules, blowJoules * mix.Blunt, relative, up);
                ArmourWearFns.WearArmour(world, defender, wornSpot, work, new WearPlace { Point = contactPoint, Velocity = struckVelocity, Along = relative });
            }
            // A cut on the helmet takes what is fixed on it (a crest) away, whatever the helmet turns.
            if (capsule.Key == "head") Props.CutOffHeadgear(world, defender, simEvent, energy * mix.Cut, contactPoint);
            double concentration = JsMath.Sqrt(cfg.ContactSeconds / contactSeconds);
            // (A blunt head's face; on the head under a rigid shell, none: the helmet meets the face and spreads it, rigidHelmet.)
            bool shelled = capsule.Key == "head" && Contacts.RigidHelmet(world, body.Gear, protection.Part());
            double? face = !haft && !shelled && mix.Blunt >= mix.Cut + mix.Pierce ? wspec.Face ?? wspec.Radius : null;
            // What its head crushes under it (BLADES.crushTrauma), by how its face presses in against the pendulum's (BLADES.crushFace).
            double crushing = blowJoules * bluntShare * blades.CrushTrauma * (Contacts.BluntHeaded(wspec) ? Contacts.ContactStress(t.Config, face, blades.CrushFace) : 1);
            double brainHarm = capsule.Key == "head"
                ? Contacts.BrainShare(t.Config, landsBlunt, shelled, haft ? 0 : IsCross(spec.Hilt) ? WoundsPending.HiltCrush() : wspec.Crush ?? 0, body.Gear.Helmet != null ? body.Gear.Helmet.Padding : 0)
                : bluntShare;
            Contacts.BluntConsequences(world, attacker, defender, capsule.Key, capsule.Neck == true, simEvent, blowImpulse, partMass, peakForce, bluntShare, blocked, N(wspec.Rotation) * glance.Twist, weapon.Main,
                joules: blowJoules * bluntShare, brainHarm: brainHarm, concentration: concentration, crushing: crushing, face: face, meets: meets);
            if (glanced)
            {
                // Off the plate: the blade is turned along it.
                double[] slid = V3.Sub(relative, V3.Scale(normal, V3.Dot(relative, normal)));
                if (V3.Length(slid) > 1e-6) world.PendingImpulses.Add(new Impulse { Fighter = attacker, Shares = new List<double[]> { new double[] { main, 1 } }, Direction = V3.Normalize(slid), ImpulseValue = impulse * blades.GlanceShare });
                simEvent.Effects.Add("glanced off the plate");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "glance", Fighter = defender.Id, Point = contactPoint, Normal = normal });
            }
            if (intoGap) simEvent.Effects.Add("into a gap in the armour");
            // (Which gap, and whether his own raised arm opened it: physics/gaps.js gapExposure.)
            if (intoGap)
            {
                simEvent.Gap = gapZone;
                simEvent.Opened = opened > 0;
            }
            if (glance.Share < cfg.Helmet.GlancedBelow) simEvent.Effects.Add("glanced off the helmet");
            // An edge or a point that gets through the armour injures the part it is in; on a limb the flesh it cuts weakens it and the bone,
            // as far as it reaches it, breaks it. How squarely it came, one measure for every rule that asks.
            bool limb = capsule.Key != "head" && capsule.Key != "trunk";
            double[][] ends = Capsules.CapsuleEnds(defender, capsule);
            double[] axis = V3.Length(V3.Sub(ends[1], ends[0])) > 1e-6 ? V3.Normalize(V3.Sub(ends[1], ends[0])) : new double[] { 0, 1, 0 };
            double speed = V3.Length(relative);
            double into = speed > 1e-6 ? Js.Max(0, -V3.Dot(relative, normal) / speed) : 0;
            double[] sweep = V3.Cross(weapon.Dir, relative);
            double crossing = V3.Length(sweep) > 1e-9 ? System.Math.Abs(V3.Dot(V3.Normalize(sweep), axis)) : 0;
            double squarely = into * crossing;
            double pointSquarely = Js.Max(0, -V3.Dot(weapon.Dir, normal));
            simEvent.Square = squarely;
            // (What of the limb's flesh lies between the skin and the bone where it went in: half its section's, physics/lodge.js lodgeDepth.)
            SectionLeft limbLeft = limb && !Has(defender.SeveredCapsules, capsule.Key) ? LimbResistance(t, defender, LimbSection(capsule, closest.T), capsule.Key) : null;
            double? near = limbLeft != null ? limbLeft.Flesh / 2 : (double?)null;
            // An edge that cannot bite deep (`cleave`: obsidian flakes in a wooden groove) opens the flesh but takes less of the bone.
            double cleaving = cut * (wspec.Cleave ?? 1);
            double bleeds = 0;
            // (A limb an edge or a point has gone into: broken later, its vessel is torn, not cut clean: breakJoint.)
            if (limb && (cut > 0.5 || pierce > 0.5))
            {
                if (defender.CutParts == null) defender.CutParts = new OrderedSet<string>();
                defender.CutParts.Add(capsule.Key);
            }
            if (cut > 0.5)
            {
                bleeds += Wound(t, defender, "cut", cut, capsule.Key, attacker);
                AddDamage(t, defender, capsule.Key, cut / 6, false, ToBone(t, limb, cleaving, squarely, near));
                simEvent.Effects.Add(cut > 40 ? "deep cut" : "cut");
            }
            if (pierce > 0.5)
            {
                bleeds += Wound(t, defender, "pierce", pierce, capsule.Key, attacker);
                AddDamage(t, defender, capsule.Key, pierce * (limb ? 0.25 : blades.PierceTrauma), false, ToBone(t, limb, pierce, pointSquarely, near));
                simEvent.Effects.Add(pierce > 25 ? "run through" : "stabbed");
            }
            // (Deep in the neck it is his windpipe too: he cries no more. NeckHold.CanCry.)
            if ((capsule.Neck == true || (intoGap && gapZone == "neck")) && (cut > 20 || pierce > 20)) defender.ThroatOpen = true;
            bool through = false;
            // (The trunk: the section the blade's sweep takes through it, trunkSection; a limb or the neck: the joint it is at.)
            CutWhere joint = !wasOut && cut > 0 ? (capsule.Key == "trunk" ? TrunkSection(t, defender, contactPoint, weapon.Dir, relative, N(wspec.Length)) : JointAt(t, defender, capsule, closest.T, contactPoint)) : null;
            // (Through a limb's or the neck's bone only as much of the edge's energy as came square across it. The trunk by its own section.)
            double across = (limb || joint?.Joint == "neck") && joint != null ? blades.Bone.GrazeShare + (1 - blades.Bone.GrazeShare) * squarely : 1;
            double needs = joint != null ? SeverThreshold(t, defender, joint, limb ? capsule.Key : null, across) : double.PositiveInfinity;
            bool severs = joint != null && cleaving > needs && !AlreadySevered(defender, joint);
            // (What parting it there took, J, and the section it was: for the log and the tools.)
            if (joint != null)
            {
                simEvent.SectionJ = needs;
                simEvent.Section = joint.Along.HasValue ? Js.ToFixed(joint.Along.Value, 2) + "/" + Js.ToFixed(joint.Cos, 2) : joint.Joint;
            }
            // (A limb cut off opens its vessel as the stump: sever, maiming.js.)
            if (!severs && limbLeft != null && ArterySegment(capsule.Key.Substring(1))
                && ReachesArtery(world, defender, capsule, closest, contactPoint, normal, weapon.Dir, limbLeft, cleaving * (blades.Bone.GrazeShare + (1 - blades.Bone.GrazeShare) * squarely), pierce * pointSquarely))
            {
                OpenVessel(t, defender, blades.Bleed.Artery.Seconds, attacker);
                bleeds += 1;
                simEvent.Effects.Add(capsule.Key.EndsWith("Thigh", System.StringComparison.Ordinal) ? "the femoral artery opened" : "the brachial artery opened");
            }
            // (Whether this blow opened a wound that bleeds: most do not.)
            simEvent.Bleeds = bleeds > 0 || severs;
            // What the section it went into had left to give, before this blow: how deep it is in if it stops there (physics/lodge.js).
            SectionLeft sectionLeft = severs || glanced || blocked || haft || wasOut || defender.Halves != null || (cut <= 0.5 && pierce <= 0.5) ? null
                : capsule.Key == "trunk" ? TrunkResistance(t, defender, joint != null && joint.Along.HasValue ? joint : TrunkLevelAt(t, defender, contactPoint))
                : limb ? (Has(defender.SeveredCapsules, capsule.Key) ? null : LimbResistance(t, defender, LimbSection(capsule, closest.T), capsule.Key)) : Lodge.SkullLeft(t, t.Body.Body.Toughness);
            // The wound, told to the weapon that made it: the solver keeps the blade no deeper in him than this (Weapon.WoundDepth).
            if (!haft)
            {
                LodgeDepthResult wentIn = sectionLeft != null ? Lodge.WentIn(t, defender, wspec, capsule, sectionLeft, cleaving, pierce, distance) : null;
                weapon.WoundIn = defender.Id;
                weapon.WoundStroke = punch;
                weapon.WoundPart = capsule.Contact ?? capsule.Key;
                weapon.WoundDepth = severs ? double.PositiveInfinity : wentIn != null ? wentIn.Depth : 0;
                weapon.WoundThrust = wentIn != null && wentIn.Thrust;
                weapon.WoundDraw = wentIn != null ? Lodge.DrawSpeed(world, attacker, defender, weapon, capsule, closest.T, wentIn) : 0;
                weapon.WoundRef = -1;
                weapon.WoundSeen = time;
                if (weapon.WoundThrust)
                {
                    // A point that went in is kept in the part it is in, through the place it went in at, and drawn back out through it (Contacts.HoldPoint): its point,
                    // not its edge laid on him in a thrust; and not a rider's or a roped weapon's, which are not held in a wound either
                    // (lodgeBlade): those pass as they did.
                    bool kept = weapon.Held && wspec.Rope == null && wspec.Mounted != true && attacker.Mount == null;
                    if (!kept) weapon.WoundIn = -1;
                    else if (weapon.Tip != null && distance > N(wspec.Length) - PointWithin)
                    {
                        int turn = Lodge.LodgeRef(capsule.Key);
                        int partA = (int)capsule.A, partB = (int)capsule.B;
                        if (Lodge.PartMeasure(defender, partA, partB, turn, weapon.Tip[0], weapon.Tip[1], weapon.Tip[2], false, out weapon.WoundAtA, out weapon.WoundAtB, out weapon.WoundAtC))
                        {
                            weapon.WoundA = partA; weapon.WoundB = partB; weapon.WoundRef = turn;
                            weapon.WoundT = closest.T; weapon.WoundSunk = 0; weapon.WoundTime = time;
                        }
                    }
                    // (Not kept on a line: in him as an edge is, no deeper than it went.)
                    if (kept && weapon.WoundRef < 0) weapon.WoundThrust = false;
                }
            }
            if (!wasOut)
            {
                // An edge in a limb that does not take it off: into the flesh, and the bone as far as it reaches (cutIntoLimb).
                if (!severs && limb && cleaving > 0.5 && !Has(defender.SeveredCapsules, capsule.Key)) CutIntoLimb(world, defender, capsule, closest.T, cleaving, squarely, simEvent);
                // (And in the trunk: what it parted of the section stays, cutIntoTrunk.)
                if (!severs && joint != null && joint.Along.HasValue && cleaving > 0.5) CutIntoTrunk(t, defender, joint, cleaving);
                if (!severs && capsule.Key == "trunk" && cleaving > 0.5)
                {
                    // Short of parting him, it is in him as deep as it went: into the spine, it has passed the great vessels along it.
                    if (sectionLeft != null)
                    {
                        Segment trunk = defender.Body.Segments["trunk"];
                        LodgeDepthResult went = Lodge.LodgeDepth(t, sectionLeft, trunk.SkinRadius * 0.78, trunk.BoneRadius, cleaving, 0);
                        simEvent.Depth = went.Depth;
                        if (went.Bone > 0)
                        {
                            simEvent.Effects.Add("the bone cut into");
                            if (!defender.Body.Gear.Machine)
                            {
                                OpenVessel(t, defender, blades.Vital.Seconds, attacker);
                                simEvent.Bleeds = true;
                            }
                        }
                    }
                }
                if (severs)
                {
                    if (joint.Along.HasValue) SeverTrunk(world, defender, joint, simEvent, bladeVelocity);
                    else Sever(world, defender, joint, simEvent, bladeVelocity);
                    through = true;
                }
                else if (pierce > blades.LethalPierce * t.Body.Body.Toughness && Vital(defender, capsule, contactPoint))
                {
                    if (capsule.Key == "head")
                    {
                        // Through the brain: the head's fatal injury (its health with it, as the skull broken is: sufferInjuries).
                        if (defender.Trauma == null) defender.Trauma = new OrderedMap<string, double>(true);   // (`defender.trauma ??= {}`: a plain object)
                        defender.Trauma["head"] = Js.Max(defender.Trauma.TryGetValue("head", out double had) ? had : 0, cfg.Injury.HeadFatal);
                        defender.Damage["head"] = 1;
                        defender.DamageVersion += 1;
                        KnockOut(world, defender, simEvent, "stabbed through the head", "killed");
                    }
                    else
                    {
                        // Through the heart or the great vessels: most of the chest's health gone at once, and the vessels bleed him.
                        Injure(defender, "trunk", blades.Vital.Organ * cfg.Injury.TrunkFatal);
                        defender.Damage["trunk"] = 1;
                        defender.DamageVersion += 1;
                        OpenVessel(t, defender, blades.Vital.Seconds, attacker);
                        simEvent.Bleeds = true;
                        simEvent.Effects.Add("stabbed through the chest");
                    }
                }
            }
            if (Arms.Blocking(capsule.Key))
            {
                Arms.HeldPair(defender, out Weapon heldFirst, out Weapon heldSecond);
                for (int i = 0; i < 2; i++)
                {
                    Weapon held = i == 0 ? heldFirst : heldSecond;
                    if (held == null) break;
                    if (capsule.Key.StartsWith(held.Main, System.StringComparison.Ordinal)) Arms.StrainGrip(world, defender, impulse * blades.ArmHitShare, V3.Scale(normal, -1), held, weaponGiven: true);
                }
            }
            // A weapon is jarred by what it hit (least when it cut straight through); one held fast, a couched lance, takes it along its shaft.
            if (wspec.HeldFast != true && broke == null) Arms.StrainGrip(world, attacker, impulse * (through ? 0.05 : glanced ? 0.3 : 0.15), new double[] { 0, 0, 0 }, weapon, weaponGiven: true);
            var recoil = new List<double[]> { new double[] { main, 1 }, Share(t, weapon.Main + "Elbow", 0.7), Share(t, weapon.Main + "Shoulder", 0.35) };
            if (weapon.TwoHanded) recoil.Add(Share(t, weapon.Off + "Hand", 0.8));
            Contacts.PushBack(world, attacker, defender, capsule, closest, contactPoint, normal, blowImpulse, bluntShare, blocked, spec, recoil, time, simEvent, through ? 0.4 : 1);
            // A weapon art's hook or reap (`hook`) caught on his leg: drawn on with the arms (physics/arts.js hookPull).
            if (!string.IsNullOrEmpty(spec.Hook) && (!haft || spec.Hook == "reap") && (capsule.Key.Contains("Thigh") || capsule.Key.Contains("Shank")))
                HookLeg(world, attacker, defender, capsule.Key.Substring(0, 1), spec.Hook == "reap" ? relative : null, simEvent);
            if (broke != null) simEvent.Effects.Add("the " + wspec.Label.ToLowerInvariant() + "'s " + broke.Part + " " + broke.Reason);
            world.Events.Add(simEvent);
            // An edge or a point that went in and stopped is held in the wound (physics/lodge.js): the stroke ends with it.
            bool executed = Lodge.ExecutionLodges(attacker, punch, weapon, capsule.Key, pierce, cleaving);
            if (sectionLeft != null && broke == null && Lodge.LodgeBlade(world, attacker, defender, weapon, capsule, closest.T, contactPoint,
                new LodgeHit { Left = sectionLeft, Cleaving = cleaving, Pierce = pierce, Distance = distance, Travel = relative, Event = simEvent, Force = executed }))
                punch.Stopped = true;
            // (Broken on its point, it went where it bowed: breakWeapon's `at` null.)
            if (broke != null) Arms.BreakWeapon(world, attacker, weapon, broke.Part, broke.Reason, broke.Driven ? null : contactPoint);
            // Cut through, the blade goes on into him at the speed its energy less the work of the parting and of the armour leaves it;
            // through the trunk or the neck it is out of him on the far side (`clear`), into whatever is next there.
            if (!haft)
            {
                double edgeFull = edgeJoules * sharp * slice * (wspec.Cleave ?? 1);
                punch.Through = through ? new Through
                {
                    Id = defender.Id, Keep = JsMath.Sqrt(Js.Min(1, Js.Max(0, cleaving - needs) / Js.Max(1e-6, edgeFull))) * (onThrough ? punch.Through.Keep : 1),
                    Past = StumpOf(joint.Joint) != null ? joint.Side + StumpOf(joint.Joint) : null,
                    Clear = joint.Along.HasValue || joint.Joint == "neck",
                } : null;
                // (physics.js:10904 `: undefined`: the key holds undefined, not null. A stroke's literal names it, physics.js:3015; the `with`
                // stroke's, :3045, does not, and gains it here, last, either way.)
                if (!through) punch.JsSetUndefined("through");
            }
            if (RootsFeetPlaceholders.Ear(world))
            {
                SoundLog.SoundHit(world, defender, attacker, capsule.Key, contactPoint, energy, impulse, SoundLog.WeaponStriker(mix), deltaV: blocked ? 0 : impulse / partMass);
                // (A cut through at a joint is logged by sever; a point's severity is how near it came to running him through.)
                if (cut > 0.5 && !through) SoundLog.SoundWound(world, defender, "cut", SoundLog.CutSeverity(cut), contactPoint);
                if (pierce > 0.5) SoundLog.SoundWound(world, defender, "stab", Js.Min(1, pierce / (blades.LethalPierce * t.Body.Body.Toughness)), contactPoint);
            }
            return through;
        }

        /// <summary>`struck.has(defender.id)`: the stroke's `hits`, or its haft's `haftHits`.</summary>
        private static bool Struck(Punch punch, bool haft, double id) => haft ? punch.HaftHits.Contains(id) : punch.Hits.Contains(JsValue.Of(id));

        private static bool Has(OrderedSet<string> set, string key) => set != null && set.Contains(key);

        private static bool Contains(string[] list, string value)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Length; i++) if (list[i] == value) return true;
            return false;
        }

        /// <summary>`defender.severed?.some((done) => done.side === joint.side && done.joint === joint.joint)`.</summary>
        private static bool AlreadySevered(Fighter defender, CutWhere joint)
        {
            if (defender.Severed == null) return false;
            for (int i = 0; i < defender.Severed.Count; i++) if (defender.Severed[i].Side == joint.Side && defender.Severed[i].Joint == joint.Joint) return true;
            return false;
        }

        /// <summary>registerWeaponImpact's `toBone(joules, square)`: on a limb, the flesh's share and the bone's as far as the blow reaches it.</summary>
        private static double ToBone(Tables t, bool limb, double joules, double square, double? near)
        {
            double flesh = t.Weapons.Blades.Bone.Flesh;
            return limb ? flesh + (1 - flesh) * BoneShare(t, joules, square, near) : 1;
        }

        /// <summary>physics.js:10843 BLADE_MEETS[striker]: the segment a blade meets on a striking hand, elbow or knee, and the joint it can take off.</summary>
        private static string BladeMeetsSegment(string striker) => striker == "Hand" || striker == "Elbow" ? "Forearm" : striker == "Knee" ? "Thigh" : null;

        private static string BladeMeetsJoint(string striker) => striker == "Hand" ? "wrist" : striker == "Elbow" ? "elbow" : striker == "Knee" ? "knee" : null;

        /// <summary>
        /// physics.js:10855 registerBladeBlock(world, attacker, defender, striker, closest, away, weapon = defender.weapon): a fist, foot, elbow or
        /// knee runs into a blade held in its way: stopped, and cut as deep as it drove in.
        /// </summary>
        public static void RegisterBladeBlock(World world, Fighter attacker, Fighter defender, Striker striker, Closest closest, double[] away, Weapon weapon)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            if (weapon == null) weapon = defender.Weapon;
            Punch punch = attacker.Punch;
            bool striking = punch != null && punch.Spec.Path != "blade" && punch.Spec.Limb == striker.Key && !punch.Landed && punch.T <= N(punch.Spec.ExtendUntil) + 0.06;
            WeaponSpec wspec = weapon.Spec;
            double along = N(wspec.StrikeFrom) + closest.T * (N(wspec.Length) - N(wspec.StrikeFrom));
            double[] strikeVelocity = V3.Lerp(RootsFeetPlaceholders.Point(attacker.V, striker.A), RootsFeetPlaceholders.Point(attacker.V, striker.B), closest.S);
            double[] bladeVelocity = V3.Lerp(WeaponPose.HandVelocityOf(defender, Part(t, weapon.Main + "Hand")), weapon.TipVelocity, along / N(wspec.Length));
            double[] relative = V3.Sub(strikeVelocity, bladeVelocity);
            double closing = -V3.Dot(relative, away);
            if (closing < cfg.MinImpactSpeed) return;
            // Both fists, a forearm and a weapon can touch one blade in the same instant: that is one meeting, not several.
            string pairKey = Js.NumberToString(defender.Id);
            if (attacker.BladeMet == null) attacker.BladeMet = new OrderedMap<string, double>(true);   // (`attacker.bladeMet ??= {}`: a plain object, its keys the men's ids)
            if (world.Time - (attacker.BladeMet.TryGetValue(pairKey, out double metAt) ? metAt : double.NegativeInfinity) < 0.15) return;
            attacker.BladeMet[pairKey] = world.Time;
            string side = striker.Side;
            MoveSpec move = punch?.Spec;
            double strikeMass = striking
                ? (move.Mass.Arm ?? 0) * LimbKg(attacker.Body, side + "Arm") + (move.Mass.Leg ?? 0) * LimbKg(attacker.Body, side + "Leg") + (move.Mass.Body ?? 0) * N(attacker.Body.MassKg)
                : striker.Shin ? LimbKg(attacker.Body, side + "Leg") * 0.4 : LimbKg(attacker.Body, side + "Arm") * 0.4;
            double armLength = defender.Body.Lengths.UpperArm + defender.Body.Lengths.ForearmToFist;
            double bladeMass = Weapons.EffectiveMassAt(t, world.Memo.Weapons, wspec, LimbKg(defender.Body, weapon.Main + "Arm") * 0.6, along, armLength);
            double reduced = (strikeMass * bladeMass) / (strikeMass + bladeMass);
            double impulse = reduced * closing * (1 + cfg.Restitution);
            double energy = 0.5 * reduced * closing * closing;
            double speed = V3.Length(relative);
            // (A dull edge parts less: physics/wear.js bluntEdge.)
            HarmMixResult mix = WearFns.BluntEdge(t, weapon, Weapons.HarmMix(t, wspec, "swing", speed > 1e-6 ? System.Math.Abs(V3.Dot(relative, weapon.Dir)) / speed : 0, closest.T));
            // A padded glove takes some of an edge.
            double padded = striker.Key.EndsWith("Hand", System.StringComparison.Ordinal) && WoundsPending.GlovedFists(world, attacker.Body) ? 0.6 : 1;
            string limbPart = striker.Key.Substring(1);
            string segment = striker.Shin ? "Shank" : BladeMeetsSegment(limbPart);
            string meetsJoint = striker.Shin ? (closest.S > 0.6 ? "ankle" : "knee") : BladeMeetsJoint(limbPart);
            string limbKey = side + segment;
            double cut = energy * mix.Cut * padded * (1 - (Arms.ProtectionAt(t, attacker.Body.Gear, limbKey).Cut ?? 0));
            double[] contactPoint = closest.OnSecond;
            var simEvent = new SimEvent
            {
                Time = world.Time, Kind = "bladeBlock", Attacker = defender.Id, Defender = attacker.Id, Punch = punch?.TypeValue, Target = JsValue.Of(limbKey), Weapon = weapon.Kind,
                Speed = closing, Impulse = impulse, Force = 0, HeadDeltaV = 0, Cut = cut, Pierce = 0, Energy = energy, Effects = new List<string>(), Point = contactPoint, Normal = V3.Scale(away, -1),
            };
            // (physics.js:10966's literal, its keys in its order, `punch: punch?.type` undefined with no punch; the keys Sever adds log themselves:
            // A5a-null-2b.)
            simEvent.JsKeysFrom("time", "kind", "attacker", "defender", "punch", "target", "weapon", "speed", "impulse", "force", "headDeltaV", "cut", "pierce",
                "energy", "effects", "point", "normal");
            if (simEvent.Punch == null) simEvent.JsSetUndefined("punch");
            if (striking)
            {
                punch.Landed = true;
                punch.Stopped = true;
                simEvent.Effects.Add("fended off");
            }
            if (cut > 0.5)
            {
                Wound(t, attacker, "cut", cut, limbKey, defender);
                AddDamage(t, attacker, limbKey, cut / 6, false);
                simEvent.Effects.Add(cut > 25 ? "deep cut" : "cut");
                if (attacker.State != "out" && cut * (wspec.Cleave ?? 1) > SeverThreshold(t, attacker, new CutWhere { Joint = meetsJoint, Side = side }))
                    Sever(world, attacker, new CutWhere { Joint = meetsJoint, Side = side }, simEvent, V3.Scale(relative, -1));
            }
            List<double[]> chain = striker.Shin ? new List<double[]> { Share(t, side + "Foot", 1), Share(t, side + "Knee", 0.7) } : Recoil(t, limbPart, side);
            world.PendingImpulses.Add(new Impulse { Fighter = attacker, Shares = chain, Direction = away, ImpulseValue = impulse });
            world.PendingImpulses.Add(new Impulse { Fighter = defender, Shares = new List<double[]> { Share(t, weapon.Main + "Hand", 1), Share(t, weapon.Main + "Elbow", 0.6) }, Direction = V3.Scale(away, -1), ImpulseValue = impulse });
            Arms.StrainGrip(world, defender, impulse * 0.3, new double[] { 0, 0, 0 }, weapon, along, weaponGiven: true);
            world.Events.Add(simEvent);
            // Heard: the limb driven onto the blade (the blade is what strikes it), and the cut it took.
            if (RootsFeetPlaceholders.Ear(world))
            {
                SoundLog.SoundHit(world, attacker, defender, limbKey, contactPoint, energy, impulse, "blade");
                if (cut > 0.5) SoundLog.SoundWound(world, attacker, "cut", SoundLog.CutSeverity(cut), contactPoint);
            }
        }

        /// <summary>
        /// physics.js:10919 registerShieldImpact(world, attacker, defender, striker, disc, hit, away): a strike meets a shield and is stopped there;
        /// the momentum goes into the shield arm and the body braced behind it.
        /// </summary>
        public static void RegisterShieldImpact(World world, Fighter attacker, Fighter defender, Striker striker, ShieldDisc disc, ShieldContactResult hit, double[] away)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            // A blade's own stroke (with two blades, each its own); a limb's, the strike if it is that limb's.
            Punch punch = striker.Weapon != null ? SolverPending.StrokeOf(attacker, striker.Weapon) : attacker.Punch;
            bool weaponStrike = striker.Weapon != null && punch != null;
            if (punch == null || punch.Landed || (striker.Weapon == null && punch.Spec.Path == "blade") || (!weaponStrike && punch.Spec.Limb != striker.Key)
                || (weaponStrike ? punch.T > StrikeLiveUntil(punch.Spec) : punch.T > N(punch.Spec.ExtendUntil) + 0.06) || (weaponStrike && punch.T < N(punch.Spec.Windup))) return;
            // (One stroke is one blow on the board: having driven the shield aside and gone on, neither its blade again nor its haft
            // counts on it a second time.)
            if (punch.Drove == true) return;
            // Obsidian on a steel shield chips.
            if (weaponStrike && defender.Shield?.Spec.Look == "steel") Arms.Chip(world, attacker, striker.Weapon);   // (FIX-1 Q5: the blade that struck)
            MoveSpec spec = punch.Spec;
            double strikeMass;
            double[] strikeVelocity = StrikerVelocity(t, attacker, striker, hit.Along);
            if (striker.Weapon != null)
            {
                Weapon weapon = striker.Weapon;
                double distance = Contacts.StrikerDistance(t.Config, striker, hit.Along);
                double arms = LimbKg(attacker.Body, weapon.Main + "Arm") + (weapon.TwoHanded ? LimbKg(attacker.Body, weapon.Off + "Arm") : 0);
                double armMass = ((spec.Mass.Arm ?? 0) * arms + ThrustBodyShare(t, attacker, weapon, spec) * BodyPace(attacker, spec, V3.Sub(strikeVelocity, RootsFeetPlaceholders.Point(defender.V, P.LHand))) * N(attacker.Body.MassKg))
                    * N(attacker.Body.Technique) * (punch.Heavy ? cfg.Heavy.MassFactor : 1) * Knocks.StaggerShare(attacker, cfg.Stagger.Harm) * (punch.Weak ?? 1);
                double[] moving = V3.Sub(strikeVelocity, RootsFeetPlaceholders.Point(defender.V, P.LHand));
                double movingSpeed = V3.Length(moving);
                double along = movingSpeed > 1e-6 ? System.Math.Abs(V3.Dot(moving, weapon.Dir)) / movingSpeed : 0;
                strikeMass = Weapons.EffectiveMassAt(t, world.Memo.Weapons, weapon.Spec, armMass, distance, attacker.Body.Lengths.UpperArm + attacker.Body.Lengths.ForearmToFist, along);
            }
            else
            {
                string limbSide = striker.Side;
                strikeMass = (spec.Mass.Arm ?? 0) * LimbKg(attacker.Body, limbSide + "Arm") + (spec.Mass.Leg ?? 0) * LimbKg(attacker.Body, limbSide + "Leg") + (spec.Mass.Body ?? 0) * N(attacker.Body.MassKg);
            }
            double[] relative = V3.Sub(strikeVelocity, RootsFeetPlaceholders.Point(defender.V, P.LHand));
            double closing = -V3.Dot(relative, away);
            // Too slow to count, or meeting the face at a slant: it glances along it and goes on.
            if (closing < cfg.MinImpactSpeed || closing < cfg.Shield.Glance * V3.Length(relative)) return;
            BodyModel body = defender.Body;
            double braced = defender.Shield.Spec.Mass + body.Segments["lForearm"].Mass + body.Segments["lUpperArm"].Mass + N(body.MassKg) * 0.3;
            double reduced = (strikeMass * braced) / (strikeMass + braced);
            double impulse = reduced * closing * (1 + cfg.Restitution);
            // (What the meeting takes up, J: what the board and the arm behind it soak.)
            double energy = 0.5 * reduced * closing * closing;
            Contacts.ShieldArmTakes(world, defender, impulse, braced);
            attacker.Stats.Blocked += 1;
            var simEvent = new SimEvent
            {
                Time = world.Time, Kind = "blocked", Attacker = attacker.Id, Defender = defender.Id, Punch = punch.TypeValue, Target = JsValue.Of("shield"), Speed = closing, Impulse = impulse, Force = 0, HeadDeltaV = 0,
                Effects = new List<string> { "taken on the shield" }, Point = hit.Point, Normal = away, Weapon = striker.Weapon != null ? striker.Weapon.Kind : null, Energy = energy,
            };
            // (physics.js:11032's literal, its keys in its order, `weapon: ... : undefined` with no weapon (and a punch with no type); the keys the
            // shield's arm adds log themselves: A5a-null-2b.)
            simEvent.JsKeysFrom("time", "kind", "attacker", "defender", "punch", "target", "speed", "impulse", "force", "headDeltaV", "effects", "point",
                "normal", "weapon", "energy");
            if (simEvent.Punch == null) simEvent.JsSetUndefined("punch");
            if (simEvent.Weapon == null) simEvent.JsSetUndefined("weapon");
            // The blow wears both (physics/wear.js): the edge dulls on the face, a point driven into the board loads its shaft, the board is hacked.
            HarmMixResult blowMix = weaponStrike ? Weapons.HarmMix(t, striker.Weapon.Spec, spec.Mode, System.Math.Abs(V3.Dot(V3.Normalize(relative), striker.Weapon.Dir)), hit.Along) : new HarmMixResult(1, 0, 0);
            BrokeWith broke = null;
            if (weaponStrike)
            {
                Weapon weapon = striker.Weapon;
                WearFns.DullEdge(world, weapon, attacker, world.Time, energy * blowMix.Cut / Js.Max(1e-6, blowMix.Blunt + blowMix.Cut + blowMix.Pierce), WearFns.ShieldHardness(t, defender.Shield));
                PointDrive driven = spec.Mode == "thrust" && blowMix.Pierce > 0 ? WearFns.DrivePoint(world, weapon, attacker, world.Time, energy, cfg.Wear.Stop.Shield) : null;
                if (driven != null && driven.Snapped) broke = new BrokeWith { Part = driven.Part, Reason = driven.Reason };
            }
            bool split = WearFns.HackShield(t, defender.Shield, defender, world.Time, energy, blowMix);
            if (broke != null) simEvent.Effects.Add("the " + striker.Weapon.Spec.Label.ToLowerInvariant() + "'s " + broke.Part + " " + broke.Reason);
            if (split) simEvent.Effects.Add("the " + defender.Shield.Spec.Label.ToLowerInvariant() + " split");
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = defender, Shares = new List<double[]> { new double[] { P.LHand, 1 }, new double[] { P.LElbow, 0.8 }, new double[] { P.LShoulder, 0.5 }, new double[] { P.Neck, 0.3 }, new double[] { P.Pelvis, 0.2 } },
                Direction = V3.Scale(away, -1), ImpulseValue = impulse,
            });
            // Held in line, the shield stops the blow and the stroke ends there. If the shield arm gives, the blow drives it aside and goes on.
            double gives = ShieldArmGives(world, defender, hit.Point, V3.Scale(away, -1), impulse, simEvent);
            // A weapon art's hook (`hook`) caught on the rim: the shield drawn aside to him with his arms (physics/arts.js hookPull).
            if (weaponStrike && spec.Hook == "pull") gives = Js.Max(gives, HookShield(world, attacker, defender, hit.Point, simEvent));
            // A couched point met square on the board does not go through it: if the arm gives, the point goes aside with the shield.
            if (gives == 0 || (weaponStrike && spec.Couched != null))
            {
                punch.Landed = true;
                punch.Stopped = true;
                if (punch.T < N(spec.ExtendUntil)) punch.T = N(spec.ExtendUntil);
            }
            else punch.Drove = true;
            // A block that has met its blow is done: the shield is drawn back to the guard, not pressed after the blade.
            if (defender.Defence?.Name == "shieldBlock") { defender.Defence = null; defender.JsSet("defence"); }
            List<double[]> recoil = striker.Weapon != null
                ? new List<double[]> { Share(t, striker.Weapon.Main + "Hand", 1), Share(t, striker.Weapon.Main + "Elbow", 0.6) }
                : Recoil(t, spec.Limb.Substring(1), striker.Side);
            world.PendingImpulses.Add(new Impulse { Fighter = attacker, Shares = recoil, Direction = away, ImpulseValue = impulse * (1 - gives) });
            // (A weapon held fast, a couched lance, takes the jar along its shaft.)
            if (striker.Weapon != null && striker.Weapon.Spec.HeldFast != true && broke == null) Arms.StrainGrip(world, attacker, impulse * 0.25, new double[] { 0, 0, 0 }, striker.Weapon, weaponGiven: true);
            world.Events.Add(simEvent);
            // (`parts`, `slide`: as the weapons' clash, for the picture: a steel edge on a board throws no sparks.)
            if (striker.Weapon != null)
                world.Events.Add(new SimEvent
                {
                    Time = world.Time, Kind = "clash", Fighter = defender.Id, Point = hit.Point, Normal = away, Impulse = impulse,
                    Parts = new List<string> { SoundLog.WeaponPart(world.Tables, world.Memo, striker.Weapon, double.PositiveInfinity), SoundLog.ShieldCovering(defender.Shield) }, Slide = relative,
                });
            if (broke != null) Arms.BreakWeapon(world, attacker, striker.Weapon, broke.Part, broke.Reason, null);
            // Heard: the blow on the shield's face, braced behind it when he meant the block.
            if (RootsFeetPlaceholders.Ear(world))
            {
                string strikerKind = striker.Weapon != null
                    ? (spec.Mode == "thrust" && (striker.Weapon.Spec.Harm?.Thrust?.Pierce ?? 0) > 0 ? "point" : SoundLog.WeaponPart(world.Tables, world.Memo, striker.Weapon, double.PositiveInfinity))
                    : striker.Bash ? "shield" : SoundLog.LimbStriker(spec.Limb);
                SoundLog.SoundHit(world, defender, attacker, "shield", hit.Point, energy, impulse, strikerKind, SoundLog.ShieldCovering(defender.Shield), defender.Defence?.Name == "shieldBlock");
            }
            // Hacked apart, the board is gone from his arm.
            if (split)
            {
                Arms.BreakShield(world, defender);
                return;
            }
            // Each blow strains the shield's hold on his arm, the more the further from the grip it lands; past it, it is torn off.
            Shield shield = defender.Shield;
            double offCentre = V3.Length(V3.Sub(hit.Point, disc.Centre)) / N(disc.Radius);
            double hold = cfg.Shield.Wrench * shield.Spec.Hold * (body.MotorForce[P.LHand] / cfg.Recoil.Reference);
            shield.Strain = (shield.Strain ?? 0) + (impulse * (1 + offCentre)) / hold;
            double armHarm = shield.Spec.ArmHarm;
            if (shield.Strain >= 1) Arms.DropShield(world, defender, "wrenched", V3.Scale(away, (-impulse * 0.3) / shield.Spec.Mass));
            // (The arm behind the board, by the bone rule of any forearm: shieldArmBreaks.)
            Contacts.ShieldArmBreaks(world, defender, impulse, armHarm, striker.Weapon != null ? striker.Weapon.Spec.ContactSeconds ?? cfg.ContactSeconds : cfg.ContactSeconds, simEvent);
        }

        /// <summary>physics.js:11017 strikerVelocity(attacker, striker, along): the speed of a striking limb or blade at `along` (0-1 of its striking length).</summary>
        public static double[] StrikerVelocity(Tables t, Fighter attacker, Striker striker, double along)
        {
            if (striker.Weapon == null) return V3.Lerp(RootsFeetPlaceholders.Point(attacker.V, striker.A), RootsFeetPlaceholders.Point(attacker.V, striker.B), along);
            Weapon weapon = striker.Weapon;
            double distance = Contacts.StrikerDistance(t.Config, striker, along);
            return V3.Lerp(WeaponPose.HandVelocityOf(attacker, Part(t, weapon.Main + "Hand")), weapon.TipVelocity, distance / N(weapon.Spec.Length));
        }

        /// <summary>
        /// physics.js:11031 shieldArmGives(world, defender, at, direction, impulse, event): a blow on the shield turns the shield arm about the
        /// shoulder; the share of the blow the arm could not hold (0 if it held).
        /// </summary>
        public static double ShieldArmGives(World world, Fighter defender, double[] at, double[] direction, double impulse, SimEvent simEvent)
        {
            CfgWorld cfg = world.Tables.Config.World;
            BodyModel body = defender.Body;
            double lever = V3.Length(V3.Cross(V3.Sub(at, RootsFeetPlaceholders.Point(defender.X, P.LShoulder)), direction));
            double moment = impulse * lever;
            // Braced for it (a block he means), the arm holds with its full strength; in his guard, with what he has ready.
            double braced = defender.Defence?.Name == "shieldBlock" ? 1 : cfg.Shield.Unbraced;
            double held = body.StrikeForce[P.LHand] * (body.Lengths.UpperArm + body.Lengths.ForearmToFist) * cfg.Shield.HoldSeconds * braced * Js.Max(0.2, defender.MotorScale);
            if (moment <= held) return 0;
            double gives = 1 - held / moment;
            world.PendingImpulses.Add(new Impulse { Fighter = defender, Shares = new List<double[]> { new double[] { P.LHand, 1 }, new double[] { P.LElbow, 0.5 } }, Direction = direction, ImpulseValue = impulse * gives });
            defender.ShieldOpen = world.Time + cfg.Shield.Open * Js.Min(1, 2 * gives);
            simEvent.Effects.Add("shield knocked aside");
            return gives;
        }

        /// <summary>physics.js:11047 towardHips(from, to): the way (flat, unit) from a man to another's hips.</summary>
        private static double[] TowardHips(Fighter from, Fighter to)
        {
            int pelvis = P.Pelvis * 3;
            double[] flat = { to.X[pelvis] - from.X[pelvis], 0, to.X[pelvis + 2] - from.X[pelvis + 2] };
            return V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : Yaw.Rotate(new double[] { -1, 0, 0 }, from.Yaw);
        }

        /// <summary>physics.js:11057 hookLeg(world, attacker, defender, side, along, event): a weapon art's hook on his leg, the foot taken from under him.</summary>
        private static void HookLeg(World world, Fighter attacker, Fighter defender, string side, double[] along, SimEvent simEvent)
        {
            Tables t = world.Tables;
            double pull = WoundsPending.HookPull(attacker);
            double[] flat = along != null ? new double[] { along[0], 0, along[2] } : null;
            double[] direction = flat != null && V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : TowardHips(defender, attacker);
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = defender, Shares = new List<double[]> { Share(t, side + "Foot", 1), Share(t, side + "Knee", 0.6) }, Direction = direction, ImpulseValue = pull, MassShare = t.Config.World.Balance.MassShare,
            });
            simEvent.Effects.Add(along != null ? "legs swept" : "leg hooked");
        }

        /// <summary>physics.js:11066 hookShield(world, attacker, defender, at, event): a weapon art's hook on his shield's rim; what the arm could not hold.</summary>
        private static double HookShield(World world, Fighter attacker, Fighter defender, double[] at, SimEvent simEvent)
        {
            double gives = ShieldArmGives(world, defender, at, TowardHips(defender, attacker), WoundsPending.HookPull(attacker), simEvent);
            simEvent.Effects.Add("shield hooked");
            return gives;
        }

        /// <summary>
        /// physics.js:11084 pressOnShield(attacker, defender, striker, hit, away, depth): a strike pressed on a shield is pushed back off its face,
        /// a little each substep, shared between the striking limb (a blade turning about its hand) and the shield arm by their inverse masses.
        /// </summary>
        public static void PressOnShield(Tables t, Fighter attacker, Fighter defender, Striker striker, ShieldContactResult hit, double[] away, double depth)
        {
            CfgWorld cfg = t.Config.World;
            if (depth <= 0) return;
            double push = Js.Min(depth, cfg.ContactStep);
            int[] parts = striker.A == striker.B ? new[] { striker.A } : new[] { striker.A, striker.B };
            double own = 0;
            for (int i = 0; i < parts.Length; i++) own += attacker.InvMass[parts[i]] / parts.Length;
            Weapon weapon = striker.Weapon;
            double turn = 0;
            double lever = 0;
            double[] pivot = null;
            if (weapon != null)
            {
                WeaponSpec spec = weapon.Spec;
                lever = N(spec.StrikeFrom) + hit.Along * (N(spec.Length) - N(spec.StrikeFrom));
                pivot = V3.Cross(weapon.Dir, away);
                double reach = N(spec.Length) + N(spec.Handle);
                double inertia = N(spec.Mass) * ((reach * reach) / 12 + N(spec.Balance) * N(spec.Balance));
                // Only the part of the push across the blade can turn it.
                turn = ((lever * lever) / inertia) * V3.Dot(pivot, pivot);
            }
            double shieldArm = defender.InvMass[P.LHand];
            double total = own + turn + shieldArm;
            for (int i = 0; i < parts.Length; i++) Shift(attacker, parts[i], away, (push * own) / total);
            double[] back = V3.Scale(away, -1);
            Shift(defender, P.LHand, back, (push * shieldArm) / total);
            Shift(defender, P.LElbow, back, (push * shieldArm) / total / 2);
            if (turn > 0)
            {
                double across = V3.Dot(pivot, pivot);
                double[] axis = V3.Scale(pivot, 1 / JsMath.Sqrt(across));
                weapon.Dir = WeaponPose.RotateAbout(weapon.Dir, axis, Js.Min(cfg.Shield.TurnStep, (depth * turn) / total / lever));
                // The blade's own turning into the face stops there; along it, it slides on.
                double into = lever * V3.Dot(weapon.Spin, pivot);
                if (into < 0) weapon.Spin = V3.Sub(weapon.Spin, V3.Scale(pivot, into / (lever * across)));
                weapon.Tip = V3.Add(RootsFeetPlaceholders.Point(attacker.X, Part(t, weapon.Main + "Hand")), V3.Scale(weapon.Dir, N(weapon.Spec.Length)));
            }
        }

        /// <summary>pressOnShield's `shift(fighter, index, normal, amount)`: moved, not flung; any speed into the contact taken out.</summary>
        private static void Shift(Fighter fighter, int index, double[] normal, double amount)
        {
            double into = 0;
            for (int axis = 0; axis < 3; axis += 1)
            {
                fighter.X[index * 3 + axis] += normal[axis] * amount;
                fighter.Prev[index * 3 + axis] += normal[axis] * amount;
                into += normal[axis] * (fighter.X[index * 3 + axis] - fighter.Prev[index * 3 + axis]);
            }
            if (into < 0) for (int axis = 0; axis < 3; axis += 1) fighter.Prev[index * 3 + axis] += normal[axis] * into;
        }

        /// <summary>physics.js:11408 hitParticle(world, fighter, index, direction, impulse): strike one particle as a landed blow would.</summary>
        public static void HitParticle(World world, Fighter fighter, int index, double[] direction, double impulse)
        {
            Knocks.DeliverImpulse(world.Tables, new Impulse { Fighter = fighter, Shares = new List<double[]> { new double[] { index, 1 } }, Direction = V3.Normalize(direction), ImpulseValue = impulse });
            fighter.HitAt[index] = world.Time;
        }
    }
}
