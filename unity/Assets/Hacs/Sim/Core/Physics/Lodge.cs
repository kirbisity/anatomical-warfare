// physics/lodge.js whole (slice C7.4b): a blade stopped in a body is held by it, and its wielder loses it. How deep (lodgeDepth), what
// holds it (lodgeHold), whether it is held at all (lodgeBlade), and the loose weapons left in bodies riding the part they are in
// (carryStuck: the step's Lodged phase, physics.js:5235). LODGE is Tables.Lodge (Tables.Wounds.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>lodge.js:127 lodgeDepth's `{ depth, bone, thrust }` (lodgeBlade writes `depth` of an execution's point).</summary>
    public sealed class LodgeDepthResult
    {
        public double Depth;
        public double Bone;
        public bool Thrust;
    }

    /// <summary>lodgeBlade's `hit`: `{ left, cleaving, pierce, distance, travel, event, force }` (physics.js:10760 and :10836 make it).</summary>
    public sealed class LodgeHit
    {
        /// <summary>The section before this blow, `{ flesh, bone }` J (limbResistance, trunkResistance, skullLeft).</summary>
        public SectionLeft Left;
        public double Cleaving;
        public double Pierce;
        public double Distance;
        public double[] Travel;
        public SimEvent Event;
        public bool Force;
    }

    /// <summary>lodge.js:107 lodgeFrame's `{ origin, x, y, z }`: a struck part's own frame now.</summary>
    public sealed class LodgeFrame
    {
        public double[] Origin;
        public double[] X;
        public double[] Y;
        public double[] Z;
    }

    public static class Lodge
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>lodge.js:92 executionLodges(attacker, punch, weapon, capsule, pierce, cleaving): an execution's point home in him, to be left there.</summary>
        public static bool ExecutionLodges(Fighter attacker, Punch punch, Weapon weapon, string capsuleKey, double pierce, double cleaving)
        {
            Finisher state = attacker.Finisher;
            if (state == null || !state.Execution || !ReferenceEquals(state.Punch, punch) || punch.Finisher == null || WoundsPending.FinisherMode(state) != "thrust") return false;
            if (capsuleKey != "head" && capsuleKey != "trunk") return false;
            if (pierce <= 0.5 || pierce <= cleaving) return false;
            return N(weapon.Spec.StrikeFrom) < N(weapon.Spec.Length) / 2;
        }

        /// <summary>`Boolean(weapon.spec.barbed)`: no weapon of weapons.js has the key (its table type has none), so undefined: false.</summary>
        private static bool Barbed(WeaponSpec spec) => false;

        /// <summary>lodge.js:101 LODGE_REF: the particle that fixes each part's turn about its own length.</summary>
        public static int LodgeRef(string key)
        {
            switch (key)
            {
                case "head": return P.LShoulder;
                case "trunk": return P.LShoulder;
                case "lUpperArm": return P.RShoulder;
                case "rUpperArm": return P.LShoulder;
                case "lForearm": return P.LShoulder;
                case "rForearm": return P.RShoulder;
                case "lThigh": return P.RHip;
                case "rThigh": return P.LHip;
                case "lShank": return P.LHip;
                case "rShank": return P.RHip;
                // (`P[undefined]`: undefined, and point() of it NaN.)
                default: return -1;
            }
        }

        private static double[] PointOf(Fighter fighter, double index) =>
            index >= 0 && index == System.Math.Floor(index) ? RootsFeetPlaceholders.Point(fighter.X, (int)index) : new[] { double.NaN, double.NaN, double.NaN };

        /// <summary>lodge.js:107 lodgeFrame(fighter, hold): a struck part's own frame now (`hold`: a, b, t, ref).</summary>
        public static LodgeFrame Frame(Fighter fighter, double holdA, double holdB, double holdT, double holdRef)
        {
            double[] a = PointOf(fighter, holdA);
            double[] b = PointOf(fighter, holdB);
            // (The head is one particle: its line is the neck's.)
            double[] span = holdA == holdB ? V3.Sub(a, RootsFeetPlaceholders.Point(fighter.X, P.Neck)) : V3.Sub(b, a);
            double[] y = V3.Length(span) > 1e-6 ? V3.Normalize(span) : new double[] { 0, 1, 0 };
            double[] origin = holdA == holdB ? a : V3.Add(a, V3.Scale(V3.Sub(b, a), holdT));
            double[] toward = V3.Sub(PointOf(fighter, holdRef), origin);
            double[] z = V3.Sub(toward, V3.Scale(y, V3.Dot(toward, y)));
            z = V3.Length(z) > 1e-6 ? V3.Normalize(z) : V3.Normalize(V3.Cross(y, System.Math.Abs(y[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 }));
            return new LodgeFrame { Origin = origin, X = V3.Cross(y, z), Y = y, Z = z };
        }

        private static double[] Into(LodgeFrame frame, double[] v) => new[] { V3.Dot(v, frame.X), V3.Dot(v, frame.Y), V3.Dot(v, frame.Z) };

        private static double[] OutOf(LodgeFrame frame, double[] v) => V3.Add(V3.Add(V3.Scale(frame.X, v[0]), V3.Scale(frame.Y, v[1])), V3.Scale(frame.Z, v[2]));

        /// <summary>lodge.js:127 lodgeDepth(left, radius, boneRadius, cleaving, pierce, reach = Infinity): how deep (m) an edge or a point went in.</summary>
        public static LodgeDepthResult LodgeDepth(Tables t, SectionLeft left, double radius, double boneRadius, double cleaving, double pierce, double reach = double.PositiveInfinity)
        {
            if (pierce > cleaving) return new LodgeDepthResult { Depth = Js.Min(Js.Min(pierce / t.Lodge.ThrustN, radius * 1.9), reach), Bone = 0, Thrust = true };
            double fleshWidth = 1 - Js.Min(0.9, boneRadius / radius);
            double near = left.Flesh / 2;
            if (cleaving <= near || left.Bone <= 0)
            {
                double share = left.Bone <= 0 ? Js.Min(1, cleaving / Js.Max(1e-6, left.Flesh)) : (fleshWidth / 2) * (cleaving / Js.Max(1e-6, near));
                return new LodgeDepthResult { Depth = share * 2 * radius, Bone = 0, Thrust = false };
            }
            double inBone = Js.Min(1, (cleaving - near) / left.Bone) * (1 - fleshWidth) * 2 * radius;
            return new LodgeDepthResult { Depth = (fleshWidth / 2) * 2 * radius + inBone, Bone = inBone, Thrust = false };
        }



        /// <summary>
        /// A point (or, `vector`, a direction) of the world in a part's own measure: along the part's line (a to b; the head's, the neck's),
        /// toward the particle that fixes its turn, and across both. It goes where the part goes and turns as it turns. False where the
        /// three are in one line (no measure). Nothing is made: it runs in the solver's contact.
        /// </summary>
        public static bool PartMeasure(Fighter fighter, int a, int b, int reference, double x, double y, double z, bool vector, out double along, out double toward, out double across)
        {
            along = toward = across = 0;
            if (reference < 0) return false;
            double[] at = fighter.X;
            int from = a == b ? P.Neck * 3 : a * 3, to = a == b ? a * 3 : b * 3, origin = a * 3, turn = reference * 3;
            double ux = at[to] - at[from], uy = at[to + 1] - at[from + 1], uz = at[to + 2] - at[from + 2];
            double vx = at[turn] - at[origin], vy = at[turn + 1] - at[origin + 1], vz = at[turn + 2] - at[origin + 2];
            double wx = uy * vz - uz * vy, wy = uz * vx - ux * vz, wz = ux * vy - uy * vx;
            double uu = ux * ux + uy * uy + uz * uz, uv = ux * vx + uy * vy + uz * vz, vv = vx * vx + vy * vy + vz * vz, ww = wx * wx + wy * wy + wz * wz;
            double det = uu * vv - uv * uv;
            if (!(det > 1e-9) || !(ww > 1e-12)) return false;
            double px = vector ? x : x - at[origin], py = vector ? y : y - at[origin + 1], pz = vector ? z : z - at[origin + 2];
            double pu = px * ux + py * uy + pz * uz, pv = px * vx + py * vy + pz * vz;
            along = (pu * vv - pv * uv) / det;
            toward = (pv * uu - pu * uv) / det;
            across = (px * wx + py * wy + pz * wz) / ww;
            return true;
        }

        /// <summary>PartMeasure's other way: where in the world a point (or a direction) told in the part's own measure now is.</summary>
        public static bool PartPlace(Fighter fighter, int a, int b, int reference, double along, double toward, double across, bool vector, out double x, out double y, out double z)
        {
            x = y = z = 0;
            if (reference < 0) return false;
            double[] at = fighter.X;
            int from = a == b ? P.Neck * 3 : a * 3, to = a == b ? a * 3 : b * 3, origin = a * 3, turn = reference * 3;
            double ux = at[to] - at[from], uy = at[to + 1] - at[from + 1], uz = at[to + 2] - at[from + 2];
            double vx = at[turn] - at[origin], vy = at[turn + 1] - at[origin + 1], vz = at[turn + 2] - at[origin + 2];
            double wx = uy * vz - uz * vy, wy = uz * vx - ux * vz, wz = ux * vy - uy * vx;
            x = along * ux + toward * vx + across * wx + (vector ? 0 : at[origin]);
            y = along * uy + toward * vy + across * wy + (vector ? 0 : at[origin + 1]);
            z = along * uz + toward * vz + across * wz + (vector ? 0 : at[origin + 2]);
            return !double.IsNaN(x + y + z);
        }

        /// <summary>
        /// How deep this blow went into this part, as lodgeBlade reckons it (the part's own radius and bone; a point no further than the blade,
        /// an edge no further than what of it is past the touch and the part's width).
        /// </summary>
        public static LodgeDepthResult WentIn(Tables tables, Fighter defender, WeaponSpec spec, CapsuleCacheList capsule, SectionLeft left, double cleaving, double pierce, double distance)
        {
            string key = capsule.Key;
            double radius = capsule.Radius;
            double boneRadius = key == "head" ? radius * 0.85 : defender.Body.Segments[key].BoneRadius;
            double length = N(spec.Length);
            double reach = Js.Max(0.05, length - distance + 0.05);
            return LodgeDepth(tables, left, radius, boneRadius, cleaving, pierce, pierce > cleaving ? length : reach + radius * 2);
        }

        /// <summary>
        /// How fast (m/s) the hands draw a blade that is in a man `went` deep and not held there: what he pulls with over what holds it
        /// (lodgeBlade's own sum, LODGE.pullSpeed), and never slower than out within LODGE.atOnce, which is what not being held means.
        /// </summary>
        public static double DrawSpeed(World world, Fighter attacker, Fighter defender, Weapon weapon, CapsuleCacheList capsule, double t, LodgeDepthResult went)
        {
            Tables tables = world.Tables;
            LodgeTable rule = tables.Lodge;
            WeaponSpec spec = weapon.Spec;
            string key = capsule.Key;
            double radius = capsule.Radius;
            bool pinched = went.Thrust && (key == "head" || (key == "trunk" && t > 0.45));
            double engaged = went.Thrust
                ? spec.PointWidth ?? Js.Max(0.025, N(spec.Radius) * 2)
                : Js.Min(N(spec.Length), 2 * JsMath.Sqrt(Js.Max(0, went.Depth * (2 * radius - went.Depth))));
            double hold = LodgeHold(tables, went.Depth, went.Bone, engaged, pinched, Barbed(spec), key == "head" ? rule.SkullWall : double.PositiveInfinity,
                key == "trunk" ? tables.Weapons.Blades.TrunkCut.Cortical : 1);
            double over = RecoveryPull(world, attacker, weapon) / Js.Max(1, hold) - rule.Stick;
            return Js.Max(rule.PullSpeed * Js.Min(2, Js.Max(0, over)), went.Depth / rule.AtOnce);
        }

        /// <summary>lodge.js:145 lodgeHold({ depth, bone }, engaged, pinched = false, barbed = false, wall = Infinity, firm = 1): N to draw a blade out.</summary>
        public static double LodgeHold(Tables t, double depth, double bone, double engaged, bool pinched = false, bool barbed = false, double wall = double.PositiveInfinity, double firm = 1)
        {
            LodgeTable rule = t.Lodge;
            double hold = rule.Flesh * 2 * depth * engaged + Js.Min(rule.BoneMost, rule.BoneGrip * firm * Js.Min(bone, rule.Bevel) * Js.Min(bone, wall)) + (pinched ? rule.Pinch : 0);
            return hold * (barbed ? rule.Barbs : 1);
        }

        /// <summary>
        /// lodge.js:156 lodgeBlade(world, attacker, defender, weapon, capsule, t, contact, hit): a blade that went into `defender` and did not go
        /// through, held there if it is deep enough or in bone, and then lost. Returns whether it is held.
        /// </summary>
        public static bool LodgeBlade(World world, Fighter attacker, Fighter defender, Weapon weapon, CapsuleCacheList capsule, double t, double[] contact, LodgeHit hit)
        {
            Tables tables = world.Tables;
            LodgeTable rule = tables.Lodge;
            WeaponSpec spec = weapon.Spec;
            if (!weapon.Held || spec.Rope != null || spec.Mounted == true || attacker.Mount != null) return false;
            // (An edge still sliding along itself runs on out of its cut: LODGE.slip. An execution's point is left in him: executionLodges.)
            bool force = hit.Force;
            if (!force && hit.Cleaving >= hit.Pierce && V3.Length(hit.Travel) > 1e-6)
            {
                EdgeSlideResult slid = Weapons.EdgeSlide(spec, hit.Travel, weapon.Dir, hit.Distance);
                if (slid.Slide > rule.Slip * Js.Max(1e-6, slid.Press)) return false;
            }
            string key = capsule.Key;
            double radius = capsule.Radius;
            double boneRadius = key == "head" ? radius * 0.85 : defender.Body.Segments[key].BoneRadius;
            double length = N(spec.Length);
            double reach = Js.Max(0.05, length - hit.Distance + 0.05);
            LodgeDepthResult went = LodgeDepth(tables, hit.Left, radius, boneRadius, hit.Cleaving, hit.Pierce, hit.Pierce > hit.Cleaving ? length : reach + radius * 2);
            if (force) went.Depth = Js.Min(length - N(spec.Handle), Js.Max(went.Depth, rule.Executed));
            // (A point in a limb is in its bone only if it came square onto it; in the chest it is between ribs, in the head through the skull.)
            bool chest = key == "trunk" && t > 0.45;
            bool pinched = went.Thrust && (key == "head" || chest);
            if (!force && (went.Thrust ? went.Depth < rule.LeastThrust : went.Bone <= 0 && went.Depth < rule.LeastCut)) return false;
            double engaged = went.Thrust
                ? spec.PointWidth ?? Js.Max(0.025, N(spec.Radius) * 2)
                : Js.Min(length, 2 * JsMath.Sqrt(Js.Max(0, went.Depth * (2 * radius - went.Depth))));
            // (The trunk's bones grip as they part, cancellous cores in thin shells pressing back far less than a long bone's wall: BLADES.trunkCut cortical.)
            double hold = LodgeHold(tables, went.Depth, went.Bone, engaged, pinched, Barbed(spec), key == "head" ? rule.SkullWall : double.PositiveInfinity,
                key == "trunk" ? tables.Weapons.Blades.TrunkCut.Cortical : 1);
            int refIndex = LodgeRef(key);
            LodgeFrame frame = Frame(defender, capsule.A, capsule.B, t, refIndex);
            double[] way = V3.Length(hit.Travel) > 1e-6 ? V3.Normalize(hit.Travel) : weapon.Dir;
            // (Drawn in the stroke's recovery: what he pulls with over what holds it, LODGE.atOnce.)
            double over = RecoveryPull(world, attacker, weapon) / Js.Max(1, hold) - rule.Stick;
            if (!force && over > 0 && went.Depth / (rule.PullSpeed * Js.Min(2, over)) < rule.AtOnce) return false;
            hit.Event.Lodged = new Lodged { Depth = went.Depth, Bone = went.Bone > 0 || pinched, Hold = hold };
            hit.Event.Effects.Add(went.Bone > 0 ? "the blade held in the bone" : pinched ? "the point held between the bones" : "the blade held in the wound");
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "lodged", Fighter = attacker.Id, Defender = defender.Id, Weapon = weapon.Kind, Target = JsValue.Of(key), Point = contact,
                Depth = went.Depth, Hold = JsValue.Of(hold), Effects = new List<string> { "his " + spec.Label.ToLowerInvariant() + " is held in the wound" },
            });
            // Lost: his hands come off it, and it stays in the wound as it went in (out the way it went in: a point back along the
            // blade, an edge back against its travel), riding the part (carryStuck).
            double[] exit = V3.Scale(went.Thrust ? weapon.Dir : way, -1);
            var stuck = new Stuck
            {
                In = defender.Id, A = capsule.A, B = capsule.B, T = t, Ref = refIndex >= 0 ? refIndex : double.NaN,
                At = Into(frame, V3.Sub(contact, frame.Origin)), Dir = Into(frame, weapon.Dir), Exit = Into(frame, exit),
                Sunk = went.Depth, Back = hit.Distance - (length - N(spec.Handle)) / 2,
            };
            bool off = ReferenceEquals(weapon, attacker.OffWeapon);
            // (dropOffWeapon and dropWeapon return nothing (physics.js:519, :544; Arms'), so the source's `debris ?? world.debris.at(-1)` is the last.)
            if (off) Arms.DropOffWeapon(world, attacker, "lodged");
            else Arms.DropWeapon(world, attacker, "lodged");
            Debris piece = world.Debris.Count > 0 ? world.Debris[world.Debris.Count - 1] : null;
            if (piece != null && piece.Weapon == weapon.Kind)
            {
                piece.Stuck = stuck;
                piece.JsSet("stuck"); // lodge.js:199 (a first write on the dropped piece: the key goes last)
                piece.V = new double[] { 0, 0, 0 };
                piece.Spin = new double[] { 0, 0, 0 };
            }
            world.Lodging = true;
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "abandoned", Fighter = attacker.Id, Defender = defender.Id, Effects = new List<string> { "his blade is held in the wound: he loses it" },
            });
            CarryStuck(world);
            return true;
        }

        /// <summary>lodge.js:210 recoveryPull(fighter, weapon): N his stroke's recovery draws a held blade back with.</summary>
        private static double RecoveryPull(World world, Fighter fighter, Weapon weapon)
        {
            Shares shares = Motors.LimbShares(world, fighter);
            double force = fighter.Body.MotorForce[weapon.Main == "l" ? P.LHand : P.RHand] * (weapon.Main == "l" ? shares.Arm.L : shares.Arm.R);
            if (weapon.Spec.Hands != "one") force += fighter.Body.MotorForce[weapon.Off == "l" ? P.LHand : P.RHand] * (weapon.Off == "l" ? shares.Arm.L : shares.Arm.R);
            return force * Js.Max(0, fighter.MotorScale);
        }

        /// <summary>lodge.js:218 carryStuck(world): loose weapons left in bodies go where the part they are in goes (the step's Lodged phase).</summary>
        public static void CarryStuck(World world)
        {
            List<Debris> all = world.Debris;
            for (int i = 0; i < all.Count; i++)
            {
                Debris piece = all[i];
                Stuck stuck = piece.Stuck;
                if (stuck == null || piece.Taken == true) continue;
                Fighter victim = world.Fighters[(int)stuck.In];
                LodgeFrame frame = Frame(victim, stuck.A, stuck.B, stuck.T, stuck.Ref);
                double[] dir = OutOf(frame, stuck.Dir);
                double[] wound = V3.Add(frame.Origin, OutOf(frame, stuck.At));
                piece.X = V3.Sub(V3.Sub(wound, V3.Scale(dir, stuck.Back)), V3.Scale(OutOf(frame, stuck.Exit), stuck.Sunk));
                piece.Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, dir);
                piece.V = new double[] { 0, 0, 0 };
                piece.Resting = victim.State != "up" && victim.State != "rising";
            }
        }

        /// <summary>lodge.js:234 skullLeft(toughness): the section a blow to the head is measured against, the scalp and the skull.</summary>
        public static SectionLeft SkullLeft(Tables t, double toughness)
        {
            double whole = N(t.Weapons.Blades.Sever.Neck[0]) * toughness * t.Lodge.Skull;
            return new SectionLeft { Flesh = whole * 0.05, Bone = whole * 0.95 };
        }
    }

    public static partial class Wounding
    {
        /// <summary>
        /// A man whose point is in another draws it: once the stroke that put it there has done driving, the hands on that weapon are aimed
        /// back along the line it is held on (Contacts.HoldPoint), as far as it is sunk and DrawPast more. His arms' own strength does the
        /// drawing, against the wound's hold (Weapon.WoundDraw). Only while the hold is being kept (`time` against Weapon.WoundTime).
        /// </summary>
        public static void DrawAim(Fighter fighter, int index, double[] target, double time)
        {
            if (index != P.LHand && index != P.RHand) return;
            Arms.HeldPair(fighter, out Weapon first, out Weapon second);
            for (int which = 0; which < 2; which += 1)
            {
                Weapon weapon = which == 0 ? first : second;
                if (weapon == null) break;
                if (!weapon.WoundThrust || weapon.WoundIn < 0 || !(weapon.WoundSunk > 0) || weapon.Dir == null || time - weapon.WoundTime > DrawKept) continue;
                bool main = (weapon.Main == "l") == (index == P.LHand);
                if (!main && !weapon.TwoHanded) continue;
                Punch stroke = Arms.StrokeOf(fighter, weapon);
                if (stroke != null && stroke.T <= N(stroke.Spec.ExtendUntil)) continue;
                double back = weapon.WoundSunk + DrawPast;
                for (int axis = 0; axis < 3; axis += 1) target[axis] = fighter.X[index * 3 + axis] - weapon.Dir[axis] * back;
                return;
            }
        }

        /// <summary>How far past the skin (m) the hands aim a point they are drawing.</summary>
        private const double DrawPast = 0.1;
        /// <summary>How long since the hold was last kept (s) the hands still draw: past it the point is no longer held.</summary>
        private const double DrawKept = 0.05;
    }
}
