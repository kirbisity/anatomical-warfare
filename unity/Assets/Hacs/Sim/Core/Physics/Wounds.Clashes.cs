// physics.js:11129-11340 (slice C7.4b): blades meeting blades. Every blade of one man against every blade of the other (clashBlades), a
// blade come onto a forearm sheltered by the guard of the sword in that hand (hiltShelters), a blade caught on a guard (hiltMeeting), and the
// meeting itself (clashWeapons): banged apart, each stroke stopped, a parry, a deflect or a blow beaten through, both blades worn. And
// physics.js:11932 boutWinner. Called from C7.4a's contact code (Contacts.Pending.cs's placeholders: I1 swaps them for these).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Wounding
    {
        /// <summary>A stroke as hilt.js reads it (T, Spec): the Punch itself once C7.1 makes Punch an IStroke (the seam hilt.js names).</summary>
        private sealed class PunchStroke : IStroke
        {
            private readonly Punch _punch;

            internal PunchStroke(Punch punch) => _punch = punch;

            public double T => _punch.T;

            public MoveSpec Spec => _punch.Spec;
        }

        private static IStroke StrokeView(Punch punch) => punch == null ? null : new PunchStroke(punch);

        /// <summary>hiltMeeting's `{ closest, offset, distance, reach, of }`.</summary>
        private sealed class HiltMet
        {
            public Closest Closest;
            public double[] Offset;
            public double Distance;
            public double Reach;
            public double Of;
        }

        /// <summary>clashWeapons' `parried`: `[parrier, blade, striker, stroke]`.</summary>
        private sealed class ParriedBlow
        {
            public Fighter Parrier;
            public Weapon Blade;
            public Fighter Striker;
            public Punch Stroke;
        }

        /// <summary>clashWeapons' `at(fighter, weapon, s)`: how far along the blade it met, m from the hand, and its speed there.</summary>
        private sealed class StrikePoint
        {
            public double Along;
            public double[] Velocity;
        }

        /// <summary>A weapon broken at the clash: `[owner, blade, part, reason]`.</summary>
        private sealed class BrokenWeapon
        {
            public Fighter Owner;
            public Weapon Blade;
            public string Part;
            public string Reason;
        }

        /// <summary>physics.js:11130 clashBlades(world, first, second): every blade of one man against every blade of the other.</summary>
        public static void ClashBlades(World world, Fighter first, Fighter second)
        {
            // (An execution: the blade of the man broken open is knocked wide and meets nothing of the man putting the point in: finisher.js.)
            if ((RootsFeetPlaceholders.BrokenOpen(first) > 0 && second.Finisher != null && second.Finisher.Execution)
                || (RootsFeetPlaceholders.BrokenOpen(second) > 0 && first.Finisher != null && first.Finisher.Execution)) return;
            if (first.Weapon?.Held != true && first.OffWeapon?.Held != true) return;
            if (second.Weapon?.Held != true && second.OffWeapon?.Held != true) return;
            // (heldBlades of each, without the lists: the weapon, then the off hand's, each if held; his is asked again for each of mine, as the loop did.)
            Weapon mineMain = Arms.HeldMain(first);
            Weapon mineOff = Arms.HeldOff(first);
            for (int i = 0; i < (mineMain != null ? 1 : 0) + (mineOff != null ? 1 : 0); i++)
            {
                Weapon mine = i == 0 && mineMain != null ? mineMain : mineOff;
                Weapon theirMain = Arms.HeldMain(second);
                Weapon theirOff = Arms.HeldOff(second);
                int theirCount = (theirMain != null ? 1 : 0) + (theirOff != null ? 1 : 0);
                for (int j = 0; j < theirCount; j++)
                {
                    Weapon theirs = j == 0 && theirMain != null ? theirMain : theirOff;
                    // A blade lost in an earlier clash this substep meets nothing more.
                    if (mine.Held && theirs.Held) ClashWeapons(world, first, second, mine, theirs);
                }
            }
        }

        /// <summary>
        /// physics.js:11148 hiltShelters(fighter, capsule, along, from, to, radius): whether a blade come onto a man's forearm at `along` meets the
        /// guard of the sword in that hand first (physics/hilt.js guardShelters).
        /// </summary>
        public static bool HiltShelters(Tables t, Fighter fighter, CapsuleCacheList capsule, double along, double[] from, double[] to, double radius)
        {
            if (along < t.LeafBody.ArmourCover.HandFrom || !capsule.Key.EndsWith("Forearm", StringComparison.Ordinal)) return false;
            Arms.HeldPair(fighter, out Weapon heldFirst, out Weapon heldSecond);
            for (int i = 0; i < 2; i++)
            {
                Weapon weapon = i == 0 ? heldFirst : heldSecond;
                if (weapon == null) break;
                if (weapon.Spec.CrossGuard == null || !capsule.Key.StartsWith(weapon.Main, StringComparison.Ordinal)) continue;
                if (Hilt.GuardShelters(weapon.Spec, RootsFeetPlaceholders.Point(fighter.X, Part(t, weapon.Main + "Hand")), weapon.Dir, from, to, radius)) return true;
            }
            return false;
        }

        /// <summary>
        /// physics.js:11163 hiltMeeting(fighter, weapon, from, to, radius, second): a blade caught on a weapon's guard (physics/hilt.js guardCatch),
        /// as the meeting clashWeapons would have found along the lines; `second`: the guarded weapon is the clash's second blade.
        /// </summary>
        private static HiltMet HiltMeeting(Tables t, Fighter fighter, Weapon weapon, double[] from, double[] to, double radius, bool second)
        {
            if (weapon.Spec.CrossGuard == null) return null;
            GuardCatchResult caught = Hilt.GuardCatch(weapon.Spec, RootsFeetPlaceholders.Point(fighter.X, Part(t, weapon.Main + "Hand")), weapon.Dir, from, to, radius);
            if (caught == null) return null;
            double start = N(weapon.Spec.StrikeFrom) * 0.5;
            double s = (caught.Along - start) / Js.Max(1e-6, N(weapon.Spec.Length) - start);
            Closest closest = second
                ? new Closest { OnFirst = caught.OnSecond, OnSecond = caught.OnFirst, S = caught.T, T = s }
                : new Closest { OnFirst = caught.OnFirst, OnSecond = caught.OnSecond, S = s, T = caught.T };
            return new HiltMet { Closest = closest, Offset = V3.Sub(closest.OnFirst, closest.OnSecond), Distance = caught.Distance, Reach = caught.Reach, Of = fighter.Id };
        }

        /// <summary>
        /// Whether Hilt.GuardCatch(spec, hand, dir, from, to, radius) would find a bar of the guard within reach of the segment (`pair` at `seg`: from, then
        /// the segment's far end 3 on), in the same arithmetic and unallocated. False for a weapon with no guard.
        /// </summary>
        private static bool GuardCatchesIn(WeaponSpec spec, double[] x, int hand, double[] dir, double[] pair, int seg, double radius)
        {
            TableMap<WeaponGuardPart> guard = spec.CrossGuard;
            if (guard == null || guard.Count == 0) return false;
            double fx = pair[seg], fy = pair[seg + 1], fz = pair[seg + 2];
            double sx = pair[seg + 3] - fx, sy = pair[seg + 4] - fy, sz = pair[seg + 5] - fz;
            double lengthSq = Js.Max(1e-12, sx * sx + sy * sy + sz * sz);
            for (int i = 0; i < guard.Count; i++)
            {
                WeaponGuardPart part = guard.ValueAt(i);
                double at = part.At;
                double cx = x[hand] + dir[0] * at, cy = x[hand + 1] + dir[1] * at, cz = x[hand + 2] + dir[2] * at;
                double t = Js.Min(1, Js.Max(0, ((cx - fx) * sx + (cy - fy) * sy + (cz - fz) * sz) / lengthSq));
                double ox = cx - (fx + sx * t), oy = cy - (fy + sy * t), oz = cz - (fz + sz * t);
                double distance = JsMath.Sqrt(ox * ox + oy * oy + oz * oz);
                double reach = N(Hilt.GuardPartReach(part)) + N(spec.Radius) + radius;
                if (distance < reach && distance > 1e-9) return true;
            }
            return false;
        }

        /// <summary>clashWeapons' `ends(fighter, weapon)`: from half the blade's striking start to its tip.</summary>
        private static double[] BladeFrom(Tables t, Fighter fighter, Weapon weapon)
        {
            // (V3.Add(Point(hand), V3.Scale(dir, along)) term by term: the one array that is kept.)
            int at = Part(t, weapon.Main + "Hand") * 3;
            double along = N(weapon.Spec.StrikeFrom) * 0.5;
            return new[] { fighter.X[at] + weapon.Dir[0] * along, fighter.X[at + 1] + weapon.Dir[1] * along, fighter.X[at + 2] + weapon.Dir[2] * along };
        }

        private static StrikePoint At(Tables t, Fighter fighter, Weapon weapon, double s)
        {
            double along = N(weapon.Spec.StrikeFrom) * 0.5 + s * (N(weapon.Spec.Length) - N(weapon.Spec.StrikeFrom) * 0.5);
            return new StrikePoint { Along = along, Velocity = V3.Lerp(WeaponPose.HandVelocityOf(fighter, Part(t, weapon.Main + "Hand")), weapon.TipVelocity, along / N(weapon.Spec.Length)) };
        }

        /// <summary>clashWeapons' `cutting(stroke)`: a stroke live in its blow.</summary>
        private static bool Cutting(Punch stroke) => stroke != null && !stroke.Landed && stroke.T >= N(stroke.Spec.Windup) && stroke.T <= StrikeLiveUntil(stroke.Spec);

        /// <summary>clashWeapons' `warding(fighter, stroke, other)`: a thrust met by a blade brought across to meet it (weaponBlock).</summary>
        private static bool Warding(Punch stroke, Fighter other, Weapon otherBlade) =>
            Cutting(stroke) && stroke.Spec.Mode == "thrust" && SolverPending.StrokeOf(other, otherBlade) == null && other.Defence?.Name == "weaponBlock";

        /// <summary>
        /// physics.js:11179 clashWeapons(world, first, second, a = first.weapon, b = second.weapon): two weapons meet; met hard enough they bang
        /// apart, each strike stopped, each grip jarred; a blade not striking stopping one that was has parried it.
        /// </summary>
        public static void ClashWeapons(World world, Fighter first, Fighter second, Weapon a = null, Weapon b = null)
        {
            Tables t = world.Tables;
            var blades = t.Weapons.Blades;
            if (a == null) a = first.Weapon;
            if (b == null) b = second.Weapon;
            // Two blades with no guard to be caught on and no branches, clear of each other along their lines (the common case in a crowd):
            // told in numbers (the arithmetic of BladeFrom, ClosestBetween and the offset's length, unallocated), and the same as the full path
            // does on the same inputs: no hilt meeting to find, the clash forgotten, nothing else touched.
            if (a.Spec.Brush == null && b.Spec.Brush == null
                && (a.Main == "l" || a.Main == "r") && (b.Main == "l" || b.Main == "r"))
            {
                double[] pair = world.Engine.Physics.SegmentPair;
                double[] handA = first.X;
                double[] handB = second.X;
                int atA = (a.Main == "l" ? P.LHand : P.RHand) * 3;
                int atB = (b.Main == "l" ? P.LHand : P.RHand) * 3;
                double alongA = N(a.Spec.StrikeFrom) * 0.5;
                double alongB = N(b.Spec.StrikeFrom) * 0.5;
                double[] dirA = a.Dir;
                double[] dirB = b.Dir;
                double[] tipA = a.Tip;
                double[] tipB = b.Tip;
                pair[0] = handA[atA] + dirA[0] * alongA;
                pair[1] = handA[atA + 1] + dirA[1] * alongA;
                pair[2] = handA[atA + 2] + dirA[2] * alongA;
                pair[3] = tipA[0];
                pair[4] = tipA[1];
                pair[5] = tipA[2];
                pair[6] = handB[atB] + dirB[0] * alongB;
                pair[7] = handB[atB + 1] + dirB[1] * alongB;
                pair[8] = handB[atB + 2] + dirB[2] * alongB;
                pair[9] = tipB[0];
                pair[10] = tipB[1];
                pair[11] = tipB[2];
                // (A guard that catches nothing of the other blade, in the arithmetic of Hilt.GuardCatch: the hilt meeting would be null.)
                if (Contacts.SegmentsGap(pair) >= N(a.Spec.Radius) + N(b.Spec.Radius)
                    && !GuardCatchesIn(a.Spec, handA, atA, a.Dir, pair, 6, N(b.Spec.Radius)) && !GuardCatchesIn(b.Spec, handB, atB, b.Dir, pair, 0, N(a.Spec.Radius)))
                {
                    if (world.Clashing.Count != 0) world.Clashing.Remove(world.Engine.Ai.Scratch.IdTexts.Of(first.Id) + (a == first.OffWeapon ? "o" : "") + ":" + world.Engine.Ai.Scratch.IdTexts.Of(second.Id) + (b == second.OffWeapon ? "o" : ""));
                    return;
                }
            }
            double[] a1 = BladeFrom(t, first, a), a2 = a.Tip;
            double[] b1 = BladeFrom(t, second, b), b2 = b.Tip;
            Closest closest = Contacts.ClosestBetween(a1, a2, b1, b2);
            // (The offset between the closest points as numbers: V3.Sub, then V3.Length.)
            double offsetX = closest.OnFirst[0] - closest.OnSecond[0], offsetY = closest.OnFirst[1] - closest.OnSecond[1], offsetZ = closest.OnFirst[2] - closest.OnSecond[2];
            double distance = JsMath.Sqrt(offsetX * offsetX + offsetY * offsetY + offsetZ * offsetZ);
            double reach = N(a.Spec.Radius) + N(b.Spec.Radius);
            HiltMet caught = null;
            // Missed along their lines, one may still be caught on the other's cross or hooks near the hands (physics/hilt.js).
            if (distance >= reach)
            {
                // (A sword being gathered for its blow or brought back after it is steered round the other man's: physics/hilt.js gatheredPast.)
                bool steered = Hilt.GatheredPast(StrokeView(SolverPending.StrokeOf(first, a)), StrikeLiveUntil) || Hilt.GatheredPast(StrokeView(SolverPending.StrokeOf(second, b)), StrikeLiveUntil);
                if (!steered) caught = HiltMeeting(t, first, a, b1, b2, N(b.Spec.Radius), false) ?? HiltMeeting(t, second, b, a1, a2, N(a.Spec.Radius), true);
                if (caught != null)
                {
                    closest = caught.Closest;
                    offsetX = caught.Offset[0];
                    offsetY = caught.Offset[1];
                    offsetZ = caught.Offset[2];
                    distance = caught.Distance;
                    reach = caught.Reach;
                }
            }
            string Key() => world.Engine.Ai.Scratch.IdTexts.Of(first.Id) + (a == first.OffWeapon ? "o" : "") + ":" + world.Engine.Ai.Scratch.IdTexts.Of(second.Id) + (b == second.OffWeapon ? "o" : "");
            // (A wolf-brush's branches against a blade: apart, a touch to come is a new one; physics/brush.js.)
            bool brush = a.Spec.Brush != null || b.Spec.Brush != null;
            if (distance >= reach || distance < 1e-9)
            {
                if (world.Clashing.Count != 0) world.Clashing.Remove(Key());
                if (brush) Brush.BrushTouch(world, first, second, a, b, 0, 0, false);
                return;
            }
            double[] normal = { offsetX * (1 / distance), offsetY * (1 / distance), offsetZ * (1 / distance) };
            StrikePoint one = At(t, first, a, closest.S);
            StrikePoint two = At(t, second, b, closest.T);
            // A blade in among a wolf-brush's branches may be caught there; caught, the two are tangled and move together (physics/brush.js).
            if (brush)
            {
                Brush.BrushTouch(world, first, second, a, b, one.Along, two.Along, true, one.Velocity, two.Velocity);
                if (Brush.Tangled(first, second, a, b)) return;
            }
            // Apart, shared by the hands' inverse masses.
            int mainA = Part(t, a.Main + "Hand");
            int mainB = Part(t, b.Main + "Hand");
            double wA = first.InvMass[mainA];
            double wB = second.InvMass[mainB];
            double penetration = Js.Min(reach - distance, t.Config.World.ContactStep);
            for (int axis = 0; axis < 3; axis += 1)
            {
                first.X[mainA * 3 + axis] += normal[axis] * penetration * (wA / (wA + wB));
                second.X[mainB * 3 + axis] -= normal[axis] * penetration * (wB / (wA + wB));
            }
            double closing = -V3.Dot(V3.Sub(one.Velocity, two.Velocity), normal);
            // Each blade's own stroke is stopped where it met the other.
            Punch strokeA = SolverPending.StrokeOf(first, a);
            Punch strokeB = SolverPending.StrokeOf(second, b);
            // A thrust runs along its own shaft: a blade brought across to meet it (weaponBlock) wards it off, turned aside along the blade (a bind).
            bool bind = Warding(strokeA, second, b) || Warding(strokeB, first, a);
            if (closing < blades.ClashSpeed && !bind) return;
            string key = Key();
            if (world.Clashing.Contains(key)) return;
            world.Clashing.Add(key);
            double massA = Weapons.EffectiveMassAt(t, world.Memo.Weapons, a.Spec, LimbKg(first.Body, a.Main + "Arm") * 0.6, one.Along, first.Body.Lengths.UpperArm + first.Body.Lengths.ForearmToFist);
            double massB = Weapons.EffectiveMassAt(t, world.Memo.Weapons, b.Spec, LimbKg(second.Body, b.Main + "Arm") * 0.6, two.Along, second.Body.Lengths.UpperArm + second.Body.Lengths.ForearmToFist);
            double impulse = ((massA * massB) / (massA + massB)) * Js.Max(0, closing) * (1 + blades.ClashRestitution);
            world.PendingImpulses.Add(new Impulse { Fighter = first, Shares = new List<double[]> { new double[] { mainA, 1 }, Share(t, a.Main + "Elbow", 0.5) }, Direction = normal, ImpulseValue = impulse });
            world.PendingImpulses.Add(new Impulse { Fighter = second, Shares = new List<double[]> { new double[] { mainB, 1 }, Share(t, b.Main + "Elbow", 0.5) }, Direction = V3.Scale(normal, -1), ImpulseValue = impulse });
            ParriedBlow parried = Cutting(strokeA) && strokeB == null ? new ParriedBlow { Parrier = second, Blade = b, Striker = first, Stroke = strokeA }
                : Cutting(strokeB) && strokeA == null ? new ParriedBlow { Parrier = first, Blade = a, Striker = second, Stroke = strokeB } : null;
            // (Both blades met in their strokes, one of them live and the other's under way too: a clash of two blows, not a parry.)
            bool struck = strokeA != null && strokeB != null && (Cutting(strokeA) || Cutting(strokeB));
            // A blow met by a much lighter blade is not stopped by it: what speed the meeting leaves it, it goes on with (BLADES.beatThrough).
            double beaten = parried != null ? WoundsPending.BeatenThrough(world, parried.Striker == first ? massA : massB, parried.Striker == first ? massB : massA) : 0;
            // Or met by a blade heavy enough whose owner's arms cannot hold it there (parryGives). Not a deflect: met on time the blow is turned.
            if (parried != null && !(beaten != 0 && !double.IsNaN(beaten)) && !WoundsPending.Deflecting(world, parried.Parrier, world.Time))
            {
                double theirs = parried.Striker == first ? massA : massB;
                double mine = parried.Striker == first ? massB : massA;
                double kept = (Contacts.ParryGives(world, parried.Parrier, parried.Blade, impulse, V3.Lerp(closest.OnFirst, closest.OnSecond, 0.5), mine) * theirs) / (theirs + mine);
                if (kept >= t.Blunt.GuardBeaten) beaten = kept;
            }
            bool beats = parried != null && beaten != 0 && !double.IsNaN(beaten);
            StrokeMet(strokeA, beats ? parried : null, beaten);
            StrokeMet(strokeB, beats ? parried : null, beaten);
            double[] met = V3.Lerp(closest.OnFirst, closest.OnSecond, 0.5);
            // Met on time by a blade put up fresh (WORLD.deflect): a deflect. (Not a stroke too heavy to deflect: undeflectable.)
            bool deflected = parried != null && !beats && WoundsPending.Deflecting(world, parried.Parrier, world.Time) && !WoundsPending.TooHeavyToDeflect(world, parried.Striker, parried.Stroke, parried.Parrier);
            // (For the picture, main.js: what of each met (`parts`), and how the faster was moving across the other (`slide`, m/s).)
            var parts = new List<string> { SoundLog.WeaponPart(world.Tables, world.Memo, a, one.Along), SoundLog.WeaponPart(world.Tables, world.Memo, b, two.Along) };
            double[] slide = V3.Length(one.Velocity) >= V3.Length(two.Velocity) ? V3.Sub(one.Velocity, two.Velocity) : V3.Sub(two.Velocity, one.Velocity);
            double energy = 0.5 * ((massA * massB) / (massA + massB)) * JsMath.Pow(Js.Max(0, closing), 2);
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "clash", Fighter = first.Id, Other = second.Id, Point = met, Normal = normal, Impulse = impulse, Parts = parts, Slide = slide, Deflect = deflected ? true : (bool?)null,
                Hilt = caught != null ? true : (bool?)null, HiltOf = caught?.Of, Struck = struck ? true : (bool?)null, Along = JsValue.OfObject(new List<JsValue> { JsValue.Of(one.Along), JsValue.Of(two.Along) }), Energy = energy,
                Effects = new List<string> { "blades meet" },
            });
            // Heard: how fast they met, what of each, and whether a point was turned along the blade (a scrape). (The man played's deflect.)
            Fighter deflectedBy = deflected ? parried.Parrier : null;
            bool big = deflectedBy != null && WoundsPending.BigDeflect(world, deflectedBy, world.Time);
            if (RootsFeetPlaceholders.Ear(world))
            {
                bool byPlayer = deflectedBy?.Player == true;
                SoundLog.SoundEvent(world, "clash", met, SoundLog.Data(new Sound
                {
                    Speed = System.Math.Abs(closing), A = SoundLog.WeaponPart(world.Tables, world.Memo, a, one.Along), B = SoundLog.WeaponPart(world.Tables, world.Memo, b, two.Along),
                    Slide = bind && closing < blades.ClashSpeed, Mass = Js.Max(a.Spec.Mass ?? 1, b.Spec.Mass ?? 1), Deflect = deflected ? true : (bool?)null,
                    ByPlayer = byPlayer ? JsValue.True : JsValue.Undefined, Big = big ? JsValue.True : JsValue.Undefined, Energy = energy,
                }, "at", "speed", "a", "b", "slide", "mass", deflected ? "deflect" : "deflect:u", byPlayer ? "byPlayer" : "byPlayer:u", big ? "big" : "big:u", "energy"));
            }
            if (beats)
            {
                if (parried.Parrier.Defence != null && (Blocks(parried.Parrier.Defence.Name) || parried.Parrier.Defence.Name == "parry")) { parried.Parrier.Defence = null; parried.Parrier.JsSet("defence"); }
                world.Events.Add(new SimEvent
                {
                    Time = world.Time, Kind = "beatenThrough", Fighter = parried.Parrier.Id, Attacker = parried.Striker.Id, Punch = parried.Stroke.TypeValue, Weapon = parried.Blade.Kind, Point = met, Impulse = impulse,
                    Energy = energy, Kept = beaten, Effects = new List<string> { "beats through the " + parried.Blade.Spec.Label.ToLowerInvariant() },
                });
            }
            else if (deflected)
            {
                // (As a parry's: which of his blades, and whether his other was cutting as it did.)
                var deflect = new SimEvent
                {
                    Time = world.Time, Kind = "deflect", Fighter = parried.Parrier.Id, ByPlayer = parried.Parrier.Player == true, Attacker = parried.Striker.Id, Punch = parried.Stroke.TypeValue,
                    Weapon = parried.Blade.Kind, Off = parried.Blade == parried.Parrier.OffWeapon ? true : (bool?)null, Answering = Answering(parried.Parrier, parried.Blade), Point = met, Normal = normal,
                    Impulse = impulse, Energy = energy, Parts = parts, Slide = slide, Effects = new List<string> { "deflected with the " + parried.Blade.Spec.Label.ToLowerInvariant() },
                };
                // The literal's keys: `off` and `answering` are there holding undefined when they are not true (`... || undefined`).
                deflect.JsKeysFrom("time", "kind", "fighter", "byPlayer", "attacker", "punch", "weapon", "off", "answering", "point", "normal", "impulse", "energy", "parts", "slide", "effects");
                if (deflect.Off == null) deflect.JsSetUndefined("off");
                if (deflect.Answering == null) deflect.JsSetUndefined("answering");
                Reel(world, parried.Striker, energy, deflect);
                if (big) ThrowDownOpen(world, parried.Striker, deflect);
                world.Events.Add(deflect);
            }
            else if (parried != null)
            {
                // Parried while his other blade is on its way in: the parry and the cut together. (`energy`: what the parrier's arms soaked.)
                var parry = new SimEvent
                {
                    Time = world.Time, Kind = "parry", Fighter = parried.Parrier.Id, Attacker = parried.Striker.Id, Punch = parried.Stroke.TypeValue, Weapon = parried.Blade.Kind,
                    Off = parried.Blade == parried.Parrier.OffWeapon ? true : (bool?)null, Answering = Answering(parried.Parrier, parried.Blade), Point = met, Impulse = impulse, Energy = energy,
                    Effects = new List<string> { "parried with the " + parried.Blade.Spec.Label.ToLowerInvariant() },
                };
                // The literal's keys: `off` and `answering` are there holding undefined when they are not true (`... || undefined`).
                parry.JsKeysFrom("time", "kind", "fighter", "attacker", "punch", "weapon", "off", "answering", "point", "impulse", "energy", "effects");
                if (parry.Off == null) parry.JsSetUndefined("off");
                if (parry.Answering == null) parry.JsSetUndefined("answering");
                world.Events.Add(parry);
            }
            // Glass against steel: the brittle one chips at each clash.
            if (Brittle(a.Spec) && !Brittle(b.Spec)) Arms.Chip(world, first, a);   // (FIX-1 Q5: the blade that struck)
            if (Brittle(b.Spec) && !Brittle(a.Spec)) Arms.Chip(world, second, b);
            // Each weapon is worn by the other (physics/wear.js): an edge dulls on what it met; a metal blade takes the blow across it; a shaft
            // is bent by it and, met on the wood by an edge, hacked.
            double taken = energy;
            var broken = new List<BrokenWeapon>();
            if (taken > 0)
            {
                WornBy(world, first, a, one.Along, strokeA, second, b, two.Along, strokeB, taken, broken);
                WornBy(world, second, b, two.Along, strokeB, first, a, one.Along, strokeA, taken, broken);
            }
            // (Each grip jarred by the meeting where it came on that blade: at its cross, beside the hands, it hardly twists them.)
            if (!BrokeOf(broken, first)) Arms.StrainGrip(world, first, impulse, normal, a, one.Along, weaponGiven: true);
            if (!BrokeOf(broken, second)) Arms.StrainGrip(world, second, impulse, V3.Scale(normal, -1), b, two.Along, weaponGiven: true);
            for (int i = 0; i < broken.Count; i++) Arms.BreakWeapon(world, broken[i].Owner, broken[i].Blade, broken[i].Part, broken[i].Reason, met);
        }

        /// <summary>clashWeapons' `for (const stroke of [strokeA, strokeB])`: beaten through (`stroke.beaten`), or stopped where it met.</summary>
        private static void StrokeMet(Punch stroke, ParriedBlow beatenBy, double beaten)
        {
            if (stroke == null) return;
            if (beatenBy != null && stroke == beatenBy.Stroke)
            {
                stroke.Beaten = Js.Min(stroke.Beaten ?? 1, beaten);
                return;
            }
            stroke.Landed = true;
            stroke.Stopped = true;
        }

        /// <summary>`parrier.punch && strokeOf(parrier, blade) === null && parrier.punch.t &lt;= parrier.punch.spec.extendUntil`, then `|| undefined`.</summary>
        private static bool? Answering(Fighter parrier, Weapon blade) =>
            parrier.Punch != null && SolverPending.StrokeOf(parrier, blade) == null && parrier.Punch.T <= N(parrier.Punch.Spec.ExtendUntil) ? true : (bool?)null;

        private static bool BrokeOf(List<BrokenWeapon> broken, Fighter owner)
        {
            for (int i = 0; i < broken.Count; i++) if (broken[i].Owner == owner) return true;
            return false;
        }

        /// <summary>One side of clashWeapons' wear: `owner`'s `blade`, met at `along`, by `other`'s `against` at `otherAlong`.</summary>
        private static void WornBy(World world, Fighter owner, Weapon blade, double along, Punch stroke, Fighter other, Weapon against, double otherAlong, Punch otherStroke, double taken, List<BrokenWeapon> broken)
        {
            string part = SoundLog.WeaponPart(world.Tables, world.Memo, blade, along);
            string otherPart = SoundLog.WeaponPart(world.Tables, world.Memo, against, otherAlong);
            if (part == "blade") WearFns.DullEdge(world, blade, owner, world.Time, taken, WearFns.PartHardness(world, against, otherPart, other, world.Time));
            string bent = part == "haft" ? null : WearFns.StrainBlade(world, blade, owner, world.Time, taken);
            // An edge's share of the other's blow (its stroke's harm, or its swing's held still) hacks into the wood.
            HarmFigures table = HarmOf(against.Spec, otherStroke?.Spec.Mode ?? "swing");
            bool onWood = part == "haft" || blade.Spec.StrikeFrom < 0;
            double edgeOn = otherPart == "blade" && onWood ? (table.Cut ?? 0) / Js.Max(1e-6, (table.Cut ?? 0) + (table.Blunt ?? 0) + (table.Pierce ?? 0)) : 0;
            string snapped = WearFns.StrikeShaft(world, blade, owner, world.Time, taken, taken * edgeOn);
            if (bent != null) broken.Add(new BrokenWeapon { Owner = owner, Blade = blade, Part = "blade", Reason = bent });
            else if (snapped != null) broken.Add(new BrokenWeapon { Owner = owner, Blade = blade, Part = "shaft", Reason = snapped });
        }

        /// <summary>A harm table's figures (`{}`: all undefined).</summary>
        private struct HarmFigures
        {
            public double? Blunt;
            public double? Cut;
            public double? Pierce;
        }

        /// <summary>`spec.harm?.[mode] ?? spec.harm?.swing ?? {}`.</summary>
        private static HarmFigures HarmOf(WeaponSpec spec, string mode)
        {
            WeaponHarm harm = spec.Harm;
            if (harm == null) return default(HarmFigures);
            if (mode == "thrust" && harm.Thrust != null) return new HarmFigures { Blunt = harm.Thrust.IsUndefined("blunt") ? (double?)null : harm.Thrust.Blunt, Cut = harm.Thrust.Cut, Pierce = harm.Thrust.Pierce };
            if (harm.Swing != null) return new HarmFigures { Blunt = harm.Swing.IsUndefined("blunt") ? (double?)null : harm.Swing.Blunt, Cut = harm.Swing.Cut, Pierce = harm.Swing.Pierce };
            return default(HarmFigures);
        }

        /// <summary>physics.js:11932 boutWinner(world): the winning corner once the other has no fighter able to continue; else null.</summary>
        public static string BoutWinner(World world)
        {
            if (!Alive(world, "red")) return "blue";
            if (!Alive(world, "blue")) return "red";
            return null;
        }

        private static bool Alive(World world, string corner)
        {
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner && WoundsPending.InFight(world.Fighters[i])) return true;
            return false;
        }
    }
}
