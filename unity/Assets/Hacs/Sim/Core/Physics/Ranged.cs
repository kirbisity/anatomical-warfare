// src/physics/ranged.js (slice C7.5c): shooting. Guns (aim, fire, rounds and pellets, recoil, reload) and bows (draw, loose, arrows in
// flight); what a round or an arrow does to a body. In the source's order. Its module tables are world.Tables.Shot (ShotTables.cs); its
// memos (ARROW_PROJECTILES, referenceSegments, and the ballistics WeakMaps keyed by a table projectile) are world.Memo.Shot (ShotMemo,
// transparent: made from the tables alone). ARROW_PASSING, the module's scratch Map that firstHit fills and arrowPasses empties for each
// arrow, is ShotMemo's scratch too (empty between arrows in the source, so nothing lives across calls and a loaded world starts it empty).
// Other slices' functions it calls: the merged ones by their owners' ports (C7.2 GroundContact, Knocks, Solver, WeaponPose; C7.3a Capsules;
// C7.4a Contacts; C7.5b Mounted; C7.5e Flame; C7.5e's Tables.Moves for STYLES), the rest ShotPending placeholders (ShotShared.cs); the
// census' keys it read through CensusGap, CensusGap.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    public static partial class Ranged
    {
        private static double Smooth(double value) => value * value * (3 - 2 * value);

        // Math.hypot(...v) of a 2- or 3-vector (rootVelocity is [x, z]).
        private static double HypotOf(double[] v) => v.Length == 2 ? JsMath.Hypot(v[0], v[1]) : JsMath.Hypot(v[0], v[1], v[2]);

        /// <summary>moves.js `STYLES[key]` (ranged.js:962, :1161): the style, or null where the source's is undefined.</summary>
        private static StyleSpec StyleOf(World world, string key)
        {
            StyleSpec style = null;
            if (key != null) world.Tables.Moves.Styles.TryGetValue(key, out style);
            return style;
        }

        /// <summary>A shooter's skill on his spread: an ordinary 0.5 as the weapon's figures; a master halves it, a novice half again as wide.</summary>
        private static double SkillSpread(Tables t, Fighter fighter) => 1 + t.Config.World.Skill.GunSpread * (0.5 - (fighter.Body.Skill ?? 0.5));

        /// <summary>The gun arm for a shot: up from the guard and out along the line from the shoulder to the target, which it tracks until the shot; down after.</summary>
        public static HandDir AimTargets(World world, Fighter fighter, Punch punch, HandDir guard)
        {
            MoveSpec spec = punch.Spec;
            Fighter target = FighterAt(world, U(punch.Target));
            if (target != null && punch.Fired != true) punch.Aim = ShotPending.ToLocal(fighter, LeadFor(world, fighter, target, Arms.AimPoint(world.Tables, world.Memo, target, punch.Zone, null, fighter.Vec), fighter.Vec));
            HandDir raised = RaisedAim(world.Tables, fighter, punch.Aim, null, fighter.Vec);
            double up = Js.Min(1, punch.T / U(spec.Windup));
            double down = punch.T > U(spec.ExtendUntil) ? Js.Min(1, (punch.T - U(spec.ExtendUntil)) / (U(spec.Duration) - U(spec.ExtendUntil))) : 0;
            double share = Smooth(up) * (1 - Smooth(down));
            return new HandDir(fighter.Vec.Lerp(guard.Hand, raised.Hand, share), Weapons.SlerpDir(guard.Dir, raised.Dir, share, fighter.Vec));
        }

        /// <summary>OverGround's three numbers, no array made (a horse's velocity, else his own root's).</summary>
        private static void OverGroundNumbers(Fighter fighter, out double x, out double y, out double z)
        {
            if (fighter.Mount != null)
            {
                double[] velocity = fighter.Mount.Velocity;
                if (velocity != null)
                {
                    x = velocity[0];
                    y = velocity[1];
                    z = velocity[2];
                    return;
                }
                x = 0;
                y = 0;
                z = 0;
                return;
            }
            x = fighter.RootVelocity != null ? fighter.RootVelocity[0] : 0;
            y = 0;
            z = fighter.RootVelocity != null ? fighter.RootVelocity[1] : 0;
        }

        /// <summary>How fast a man goes over the ground (m/s, world): his horse's pace under him, or his own steps.</summary>
        public static double[] OverGround(Fighter fighter)
        {
            if (fighter.Mount != null) return fighter.Mount.Velocity ?? new double[] { 0, 0, 0 };
            return new[] { fighter.RootVelocity != null ? fighter.RootVelocity[0] : 0, 0, fighter.RootVelocity != null ? fighter.RootVelocity[1] : 0 };
        }

        /// <summary>Where to aim an arrow or a bolt so that it meets the man: ahead of where he is by how far he will have gone, against the shooter, in its flight.</summary>
        public static double[] LeadFor(World world, Fighter fighter, Fighter target, double[] mark, V3Pool v = null)
        {
            Weapon weapon = fighter.Weapon;
            WeaponShot bolt = weapon?.Spec.Shot?.Bolt == true ? weapon.Spec.Shot : null;
            if (weapon == null || !weapon.Held || (weapon.Spec.Bow != true && bolt == null)) return mark;
            double speed = bolt?.Speed ?? DrawnCast(world.Tables, fighter, weapon).Speed;
            OverGroundNumbers(target, out double tx, out double ty, out double tz);
            OverGroundNumbers(fighter, out double fx, out double fy, out double fz);
            double[] relative = V3In.Of(v, tx - fx, ty - fy, tz - fz);
            double[] from = V3In.Point(v, fighter.X, Hand(weapon.Main));
            double[] led = mark;
            for (int pass = 0; pass < 2; pass += 1) led = V3In.Add(v, mark, V3In.Scale(v, relative, V3.Length(V3In.Sub(v, led, from)) / speed));
            return led;
        }

        /// <summary>The gun arm up on a mark (local): out straight from the shoulder along the line to it, locked (`weapon`: the gun on that arm; null: his weapon).</summary>
        public static HandDir RaisedAim(Tables t, Fighter fighter, double[] mark, Weapon weapon = null, V3Pool v = null)
        {
            weapon = weapon ?? fighter.Weapon;
            string side = weapon.Main;
            double[] shoulder = v != null ? Fighters.ToLocal(v, fighter, v.Point(fighter.X, Shoulder(side))) : ShotPending.ToLocal(fighter, ShotPending.Point(fighter.X, Shoulder(side)));
            Lengths lengths = fighter.Body.Lengths;
            double[] along = V3In.Normalize(v, V3In.Sub(v, mark, shoulder));
            // A long gun: the stock at the cheek, the trigger hand just before the shoulder, the support hand out under the barrel.
            LongGunTable longGun = t.Shot.LongGun;
            if (weapon.Spec.LongGun == true) return new HandDir(V3In.Add(v, V3In.Add(v, shoulder, V3In.Scale(v, along, longGun.HandOut * lengths.UpperArm)), V3In.Of(v, 0, longGun.CheekRise * lengths.UpperArm, 0)), along);
            return new HandDir(V3In.Add(v, shoulder, V3In.Scale(v, along, (lengths.UpperArm + lengths.ForearmToFist) * 0.97)), along);
        }

        /// <summary>How a gun is loaded (`shot.reload`): 'muzzle', 'span', 'cylinder', 'magazine', 'tube'; null for no shot.</summary>
        public static string ReloadKind(WeaponShot shot)
        {
            if (shot == null) return null;
            return shot.Reload ?? (shot.Bolt == true ? "span" : shot.Cylinder == true ? "cylinder" : "muzzle");
        }

        /// <summary>Where the support hand is (local, m) at `phase` (0..1) of a staged load (MAGAZINE_CHANGE, TUBE_LOAD): between the stops either side, eased.</summary>
        public static double[] LoadStop(StagedLoad load, double phase, double[] hand, double[] dir, double side, double H)
        {
            double[] Where(LoadStop stop)
            {
                if (stop.Body != null)
                {
                    double[] place = load.BodyPlace(stop.Body);
                    return V3.Scale(new[] { place[0], place[1], place[2] * side }, H);
                }
                return V3.Add(V3.Add(hand, V3.Scale(dir, stop.Gun[0])), new[] { 0, stop.Gun[1], 0 });
            }
            LoadStop[] stops = load.Stops;
            int next = 1;
            while (next < stops.Length - 1 && stops[next].At <= phase) next += 1;
            LoadStop from = stops[next - 1];
            LoadStop to = stops[next];
            double share = Js.Max(0, Js.Min(1, (phase - from.At) / Js.Max(1e-6, to.At - from.At)));
            return V3.Lerp(Where(from), Where(to), share * share * (3 - 2 * share));
        }

        /// <summary>What a staged reload has in its hands now, for the view; null when he is not reloading a magazine or a tube.</summary>
        public static ReloadPropsResult ReloadProps(Tables t, Fighter fighter, Weapon weapon)
        {
            WeaponShot shot = weapon?.Spec.Shot;
            string kind = ReloadKind(shot);
            if (fighter.Reloading != true || weapon.Loaded || (kind != "magazine" && kind != "tube")) return null;
            double done = weapon.Reloaded;
            if (kind == "tube")
            {
                double tubePhase = (done / (shot.ReloadSeconds / (shot.Rounds ?? 1))) % 1;
                return new ReloadPropsResult { Kind = kind, Phase = tubePhase, OnGun = true, InHand = tubePhase < t.Shot.TubeLoad.Pushed, DropAge = null };
            }
            StagedLoad load = t.Shot.MagazineChange;
            double phase = Js.Min(1, done / shot.ReloadSeconds);
            return new ReloadPropsResult
            {
                Kind = kind, Phase = phase,
                OnGun = phase < load.Drop || phase >= load.Seat,
                InHand = phase >= load.Take && phase < load.Seat,
                DropAge = phase >= load.Drop ? (phase - load.Drop) * shot.ReloadSeconds : (double?)null,
            };
        }

        /// <summary>The body parts of the man the gun's numbers are for: 80 kg, average build (made once a world: referenceSegments).</summary>
        public static OrderedMap<string, Segment> BulletReference(World world)
        {
            ShotMemo memo = world.Memo.Shot;
            if (memo.ReferenceSegments != null) return memo.ReferenceSegments;
            Tables t = world.Tables;
            // normaliseInputs({ ...PRESETS.contender, sex: 'male', heightCm: 178, frame: 'medium', exercise: 0.4, outfit: null, accessories: [] })
            BodyInputs inputs = ShotPending.ReferenceInputs(t);
            inputs.Calories = Physiology.CaloriesForWeight(t, inputs, t.Weapons.Gun.ReferenceKg, t.Body.Frames["medium"].Lean);
            memo.ReferenceSegments = Bodies.BuildBody(t, t.Moves, world.Memo, inputs).Segments;
            return memo.ReferenceSegments;
        }

        /// <summary>
        /// The first thing a round from `from` to `to` meets: a body part or a shield; null if none. `passing` (optional): each enemy of the
        /// shooter's it goes near on the way is noted in it, by id (the nearest kept), for the near misses (Suppression.FeelPasses).
        /// </summary>
        public static PathHit FirstHit(World world, Fighter shooter, double[] from, double[] to, OrderedMap<double, NearPass> passing = null)
        {
            ShotTables shot = world.Tables.Shot;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double length = V3.Length(v.Sub(to, from));
            double[] along = v.Scale(v.Sub(to, from), 1 / length);
            PathHit best = null;
            List<Fighter> fighters = world.Fighters;
            for (int index = 0; index < fighters.Count; index += 1)
            {
                Fighter other = fighters[index];
                if (other == shooter) continue;
                // Far off the line (his hips more than a body's reach from it, a shield's included): nothing of him is on it.
                // (His hips' offsets from the line, by number: V3.Dot(V3.Sub(hips, from), along) and V3.Length(V3.Sub(hips, V3.Add(from, V3.Scale(along, along2)))), each in its order.)
                double hipX = other.X[P.Pelvis * 3], hipY = other.X[P.Pelvis * 3 + 1], hipZ = other.X[P.Pelvis * 3 + 2];
                double along2 = Js.Max(0, Js.Min(length, (hipX - from[0]) * along[0] + (hipY - from[1]) * along[1] + (hipZ - from[2]) * along[2]));
                double offX = hipX - (from[0] + along[0] * along2), offY = hipY - (from[1] + along[1] * along2), offZ = hipZ - (from[2] + along[2] * along2);
                double offLine = JsMath.Sqrt(offX * offX + offY * offY + offZ * offZ);
                if (passing != null && offLine < shot.NearOffLine && Suppression.NearMissable(shooter, other)) NotePass(passing, other, from, to);
                if (offLine > shot.FarOffLine) continue;
                if (other.Shield != null)
                {
                    ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, other, v);
                    double facing = V3.Dot(along, disc.Normal);
                    if (Math.Abs(facing) > 1e-6)
                    {
                        double s = V3.Dot(v.Sub(disc.Centre, from), disc.Normal) / facing / length;
                        double[] at = v.Lerp(from, to, s);
                        // On its face: within the disc, or a shaped shield's rectangle (its bend is small beside a round's flight).
                        double[] offset = v.Sub(at, disc.Centre);
                        bool onFace = !string.IsNullOrEmpty(disc.Spec?.Shape)
                            ? Math.Abs(V3.Dot(offset, disc.Up)) < U(disc.Spec.Height) / 2 && Math.Abs(V3.Dot(offset, disc.Across)) < U(disc.Spec.Width) / 2
                            : V3.Length(offset) < U(disc.Radius);
                        if (s > 0 && s < 1 && onFace && (best == null || s < best.S)) best = new PathHit { Fighter = other, Target = "shield", S = s, Point = new[] { at[0], at[1], at[2] } };
                    }
                }
                List<CapsuleCacheList> parts = Capsules.Of(world.Tables, other);
                for (int c = 0; c < parts.Count; c += 1)
                {
                    CapsuleCacheList capsule = parts[c];
                    Closest meet = Contacts.ClosestBetweenInto(world.Engine.Physics.LookClosest, from, to, v.Point(other.X, (int)capsule.A), v.Point(other.X, (int)capsule.B));
                    double miss = V3.Length(v.Sub(meet.OnFirst, meet.OnSecond));
                    if (miss > capsule.Radius) continue;
                    // The trunk's rounded top above the neck is the head's to take, not the chest's.
                    if (capsule.Key == "trunk" && meet.T > 0.98 && meet.OnFirst[1] > other.X[P.Neck * 3 + 1]) continue;
                    // Back along the line to where it enters the part.
                    double s = Js.Max(0, meet.S - JsMath.Sqrt(capsule.Radius * capsule.Radius - miss * miss) / length);
                    // Above the chest (past the trunk's top as a blow meets it) is the throat: no vest covers it.
                    bool throat = capsule.Key == "trunk" && Js.Or(capsule.BLength, 0) != 0 && meet.T > capsule.BLength.Value;
                    if (best == null || s < best.S)
                        best = new PathHit { Fighter = other, Capsule = capsule, Target = throat ? "throat" : capsule.Key, Throat = throat, S = s, Point = V3.Lerp(from, to, s), OffAxis = miss / capsule.Radius, Along = meet.T };
                }
            }
            v.Release(mark);
            return best;
        }

        /// <summary>A man a missile goes near on its way from `from` to `to`, kept in `passing` by id: the nearest it comes to his head and trunk, and where.</summary>
        private static void NotePass(OrderedMap<double, NearPass> passing, Fighter other, double[] from, double[] to)
        {
            PathMiss pass = Suppression.MissOf(other, from, to);
            if (passing.TryGetValue(other.Id, out NearPass kept) && kept.Miss <= pass.Miss) return;
            passing[other.Id] = new NearPass { Fighter = other, Miss = pass.Miss, S = pass.S, Point = pass.Point, On = pass.On };
        }

        /// <summary>The first horse on a missile's path from `from` to `to` (not the shooter's own, not one lying dead), or null.</summary>
        public static HorseHit HorseOnPath(World world, Fighter shooter, double[] from, double[] to)
        {
            if (world.Horses == null || world.Horses.Count == 0) return null;
            V3Pool v = world.Engine.Physics.Vec;
            int slots = v.Mark();
            double length = V3.Length(v.Sub(to, from));
            if (length < 1e-9) { v.Release(slots); return null; }
            double[] along = v.Scale(v.Sub(to, from), 1 / length);
            HorseHit best = null;
            for (int index = 0; index < world.Horses.Count; index += 1)
            {
                Horse horse = world.Horses[index];
                if (horse == shooter?.Mount || horse.State == "down") continue;
                double[] middle = v.Of(horse.At[0], horse.Withers * 0.7, horse.At[1]);
                double t = Js.Max(0, Js.Min(length, V3.Dot(v.Sub(middle, from), along)));
                if (V3.Length(v.Sub(middle, v.Add(from, v.Scale(along, t)))) > 1.6 * horse.Withers) continue;
                for (int c = 0; c < horse.Capsules.Count; c += 1)
                {
                    Capsule capsule = horse.Capsules[c];
                    Closest meet = Contacts.ClosestBetweenInto(world.Engine.Physics.LookClosest, from, to, capsule.A, capsule.B);
                    double miss = V3.Length(v.Sub(meet.OnFirst, meet.OnSecond));
                    if (miss > capsule.Radius) continue;
                    double s = Js.Max(0, meet.S - JsMath.Sqrt(capsule.Radius * capsule.Radius - miss * miss) / length);
                    if (best == null || s < best.S) best = new HorseHit { Horse = horse, Capsule = capsule, S = s, Point = V3.Lerp(from, to, s) };
                }
            }
            v.Release(slots);
            return best;
        }

        /// <summary>
        /// A missile in a horse: its energy (J) a point's, through the barding on that part: an arrow by the slope it meets it at (ArmourProof), as on a man, a ball leaves ARROW.horseShare of its energy in it less what the barding stops. mounted.js harmHorse's harm.
        /// </summary>
        public static void MissileInHorse(World world, Fighter shooter, HorseHit hit, double[] dir, double joules, bool arrow = true, double limbBreak = 0, double? width = null)
        {
            Tables t = world.Tables;
            Horse horse = hit.Horse;
            // (Where it lands: below a piece's reach or on a side it does not cover, the bare horse; the surface met faces back along the shot.)
            BardingPart barding = HorsesFns.BardingAt(t, horse.Barding, hit.Capsule.Part, hit.Point[1] + (horse.Sunk ?? 0), horse.Withers, new BardingFacing(V3.Scale(dir, -1), horse.Yaw));
            var @event = new SimEvent
            {
                Time = world.Time, Kind = "horseHit", Attacker = shooter != null ? shooter.Id : -1, Horse = horse.Id, Rider = horse.Rider, Weapon = arrow ? "arrow" : "ball",
                Target = JsValue.Of(hit.Capsule.Key), Energy = joules, Point = hit.Point, Normal = V3.Scale(dir, -1), Effects = new List<string>(),
            };
            // (ranged.js:338's literal, its keys in its order, `rider: horse.rider ?? undefined`; the keys harmHorse adds log themselves: A5a-null-2b.)
            @event.JsKeysFrom("time", "kind", "attacker", "horse", "rider", "weapon", "target", "energy", "point", "normal", "effects");
            if (@event.Rider == null) @event.JsSetUndefined("rider");
            world.Events.Add(@event);
            double square = 1;
            if (arrow && barding.Pierce > 0)
            {
                double[] bone = V3.Sub(hit.Capsule.B, hit.Capsule.A);
                double onBone = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(hit.Point, hit.Capsule.A), bone) / Js.Max(1e-9, V3.Dot(bone, bone))));
                square = -V3.Dot(dir, V3.Normalize(V3.Sub(hit.Point, V3.Add(hit.Capsule.A, V3.Scale(bone, onBone)))));
            }
            if (arrow && barding.Deflects == true && ArmourProof.Skids(square, false, 0.5))
            {
                @event.Effects.Add("glances off the barding");
                // (It feels the knock.)
                Mounted.Hurt(world, horse, Mounted.Temper.Knock, dir[0], dir[2]);
                return;
            }
            // (A ball through barding as through a man's armour: the barding's `bullet` share stopped, of a ball heavier than a pistol's only as
            // much as it is proof against. horses.js barding parts carry no `bulletRating`: undefined, as the source reads it.)
            double pierce = arrow ? joules * Weapons.PointThrough(t, joules * ArmourProof.Square(square), barding.Pierce, 0.5, width) : joules * t.Weapons.Arrow.HorseShare * (1 - (barding.Bullet ?? 0) * Weapons.BulletProof(t, null, joules));
            if (shooter != null) shooter.Stats.Landed += 1;
            if (!(pierce > 0)) Mounted.Hurt(world, horse, Mounted.Temper.Knock, dir[0], dir[2]);
            Mounted.HarmHorse(world, horse, hit.Capsule, 0, 0, pierce, @event, shooter, dir, width ?? (arrow ? 0 : 0.015));
            // Gone in, it falters (WORLD.mount.struck): checked to a canter a moment, as at the gunfire.
            var struck = t.Config.World.Mount.Struck;
            if (pierce > 0 && horse.State == "up" && !CensusGap.HorseMachine(horse))
                horse.StartledUntil = Js.Max(horse.StartledUntil ?? double.NegativeInfinity, world.Time + struck.Seconds * JsMath.Sqrt(Js.Min(1, pierce / struck.Joules)));
            // A heavy ball in a leg shatters the bone as it does a man's: the horse goes down on the broken leg.
            if (!arrow && hit.Capsule.Part == "legs" && horse.Lame != true && horse.State == "up" && world.Rng.Next() < limbBreak)
            {
                horse.Lame = true;
                @event.Effects.Add("its leg broken");
                Mounted.BringDown(world, horse, "goes down on a broken leg");
            }
        }

        /// <summary>Whether the barrel has come onto the line from the muzzle to the mark: then he fires.</summary>
        public static bool SightsOn(World world, Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || fighter.Punch?.Aim == null) return true;
            GunTable gun = world.Tables.Weapons.Gun;
            double[] hand = ShotPending.Point(fighter.X, Hand(weapon.Main));
            // A turret's fire control: the barrel laid on the mark and steady there (physics/mounted.js turretLaid).
            if (weapon.Spec.Turret != null && CensusGap.Turret(weapon)) return Mounted.TurretLaid(weapon, CensusGap.TurretMark(weapon) ?? ShotPending.ToWorld(fighter, fighter.Punch.Aim));
            double[] toMark = V3.Normalize(V3.Sub(ShotPending.ToWorld(fighter, fighter.Punch.Aim), hand));
            if (V3.Dot(toMark, weapon.Dir) <= JsMath.Cos(gun.Settled)) return false;
            // A shouldered gun is fired once it has stopped swinging onto the mark.
            if (weapon.Spec.LongGun != true) return true;
            double swinging = V3.Length(V3.Sub(ShotPending.Point(fighter.V, Hand(weapon.Main)), ShotPending.Point(fighter.V, Shoulder(weapon.Main))));
            return swinging < gun.SteadyBelow;
        }

        /// <summary>
        /// The bow up on the mark: the stave upright across the line of the arrow, the string hand drawing back to the cheek as the shot comes
        /// (`draw` 0..1, kept on the weapon for the drawing of the string).
        /// </summary>
        public static HandDir DrawBow(World world, Fighter fighter, Punch punch, HandDir target, Intent intent)
        {
            Weapon weapon = fighter.Weapon;
            V3Pool v = fighter.Vec;
            Fighter aimed = FighterAt(world, U(fighter.AimAt));
            double[] mark = punch?.Aim ?? (aimed != null ? Fighters.ToLocal(v, fighter, Arms.AimPoint(world.Tables, world.Memo, aimed, "body", null, v)) : null);
            if (mark == null) return target;
            double[] shoulderAt = v.Point(fighter.X, Shoulder(weapon.Main));
            double[] shoulder = Fighters.ToLocal(v, fighter, shoulderAt);
            double[] flat = v.Normalize(v.Sub(mark, shoulder));
            // Laid over the heads of his own men before him (overHeads), the bow arm goes up along the arc, the hand raised with it.
            LaidArrow laid = LaidArrowOf(world, fighter, Fighters.ToWorld(v, fighter, target.Hand), Fighters.ToWorld(v, fighter, mark), null, MissileSpread(world, fighter));
            double[] along = v.Normalize(v.Sub(Fighters.ToLocal(v, fighter, v.Add(shoulderAt, laid.Dir)), shoulder));
            double[] @out = v.Sub(target.Hand, shoulder);
            double[] hand = v.Add(v.Add(shoulder, v.Scale(along, V3.Dot(@out, flat))), v.Sub(@out, v.Scale(flat, V3.Dot(@out, flat))));
            double drawing = punch?.Spec.Path == "aim" ? (punch.Fired == true ? 0 : Smooth(Js.Min(1, punch.T / (punch.Quick == true ? U(punch.Spec.QuickFireAt) : U(punch.Spec.FireAt))))) : 0.12;
            weapon.Draw = drawing;
            weapon.Facing = V3Pool.Copy(v.YawRotate(along, fighter.Yaw), weapon.NextFacing());
            // The string hand: from beside the grip back along the arrow to the cheek.
            double[] head = Fighters.ToLocal(v, fighter, v.Point(fighter.X, P.Head));
            // (beside the cheek on the string hand's side, outside the head: the fist's middle a head's radius and half a fist from the head's)
            double beside = fighter.Body.Lengths.HeadRadius + 0.045;
            double[] anchor = v.Add(head, new[] { -0.02, -0.06, weapon.Off == "l" ? beside : -beside });
            double[] rest = v.Sub(hand, v.Scale(along, 0.12));
            SetHand(intent, weapon.Off, v.Lerp(rest, anchor, drawing));
            // The string hand pulls from the bow's grip: its forearm lies along the arrow, the elbow behind it (Intent.LAgainst).
            if (weapon.Off == "l") intent.LAgainst = hand; else intent.RAgainst = hand;
            // The stave across the line: upright, canted a little.
            double[] up = v.Normalize(v.Sub(v.Of(0.05, 1, 0), v.Scale(along, along[1])));
            return new HandDir(hand, up);
        }

        // intent[`${side}Hand`] = value.
        private static void SetHand(Intent intent, string side, double[] value)
        {
            if (side == "l") intent.LHand = value;
            else if (side == "r") intent.RHand = value;
            else throw new InvalidOperationException("intent." + (side ?? "undefined") + "Hand is no field of the intent");
            intent.JsSet(side + "Hand");
        }

        /// <summary>Loose: an arrow off the bow along the line to the mark, aimed high for the drop; or a crossbow's bolt (`bolt`: its shot).</summary>
        public static void Loose(World world, Fighter fighter, WeaponShot bolt = null)
        {
            Tables t = world.Tables;
            ArrowTable arrowSpec = t.Weapons.Arrow;
            Punch punch = fighter.Punch;
            // His quiver already empty (a bow taken up again off the floor): there is no arrow to nock.
            if (bolt == null && AmmoLeft(fighter) <= 0)
            {
                fighter.Weapon.Spent = true;
                return;
            }
            Weapon weapon = fighter.Weapon;
            double[] grip = ShotPending.Point(fighter.X, Hand(weapon.Main));
            double[] mark = punch.Aim != null ? ShotPending.ToWorld(fighter, punch.Aim) : V3.Add(grip, Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw));
            double spread = MissileSpread(world, fighter, bolt) * Suppression.UnderFireSpread(world, fighter);
            Rng random = world.Rng;
            double Gauss() => JsMath.Sqrt(-2 * JsMath.Log(1 - random.Next() * 0.999999)) * JsMath.Cos(2 * Math.PI * random.Next());
            // The distance to his mark as he judges it (ballistics.js judgedShare): his arc is laid for that.
            // (The arc is laid from the bow hand where it is, for a flight clear of his own men: nock to grip, grip to the ground.)
            LaidArrow laid = LaidArrowOf(world, fighter, grip, mark, bolt, spread, Ballistics.JudgedShare(t.Ballistics, fighter.Body.Skill ?? 0.5, Gauss()), bolt == null ? SightFrom(t, fighter, weapon) : null, true);
            // An arrow with no arc clear of his own men is not let go: he holds at the draw.
            if (bolt == null && laid.Over != null) return;
            // Arrows (and bolts) loosed this bout: a volley style counts them (ranged.volley).
            fighter.Loosed = (fighter.Loosed ?? 0) + 1;
            double speed = laid.Speed;
            double[] dir = laid.Dir;
            double[] across = V3.Normalize(V3.Cross(dir, new double[] { 0, 1, 0 }));
            double[] upward = V3.Cross(across, dir);
            dir = V3.Normalize(V3.Add(dir, V3.Add(V3.Scale(across, Gauss() * spread), V3.Scale(upward, Gauss() * spread))));
            // Its energy against the reference war arrow's (ARROW.joules): a bolt's the crossbow's own; an arrow's its kinetic energy at its cast.
            // (A bolt's shot with no `energy` would leave the arrow's energy undefined, which no world the census saw had: Arrow.Energy is a number.)
            double energy = bolt != null ? (bolt.Energy ?? throw CensusGap.Write("world.arrows[].energy undefined (a bolt's shot with no energy)", "ranged.js:439")) : (0.5 * laid.Projectile.Kg * speed * speed) / arrowSpec.Joules;
            // One arrow fewer from his quiver (ammoLeft); the last gone, the bow is spent until he is given more.
            if (bolt == null) SpendMissile(world, fighter, weapon);
            // The arrow leaves the bow with the bow's own way over the ground (a horse's gallop, a man's step) as well as its cast.
            double[] carried = OverGround(fighter);
            world.Arrows.Add(new Arrow
            {
                Id = world.Arrows.Count, Owner = fighter.Id, X = V3.Add(grip, V3.Scale(dir, bolt != null ? 0.3 : 0.08)), V = V3.Add(V3.Scale(dir, speed), carried), Speed = speed, Energy = energy,
                Kg = laid.Projectile.Kg, Projectile = laid.Projectile, Bolt = bolt != null, Thrown = bolt?.Thrown == true, Dart = bolt?.Dart == true, Length = bolt?.Length, Bounce = bolt?.Bounce,
                Age = 0, Landed = false, Done = false, Width = bolt == null ? PointFor(world, fighter) : null,
            });
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "loosed", Attacker = fighter.Id, Effects = new List<string>() });
            // Heard: the string let go; a dart or a javelin has no string, only the arm's whoosh and the shaft's.
            if (CensusGap.Ear(world))
            {
                if (bolt?.Dart == true || bolt?.Thrown == true) SoundLog.SoundEvent(world, "swing", grip, SoundLog.Data(new Sound { Speed = speed, Length = bolt.Length ?? 1.5, Mass = 0.6, Head = "blunt", Who = fighter.Id }, "at", "speed", "length", "mass", "head", "who"));
                else SoundLog.SoundEvent(world, "shot", grip, SoundLog.Data(new Sound { Kind = bolt != null ? "crossbow" : "bow", Who = fighter.Id }, "at", "kind", "who"));
            }
            // The bow kicks forward a little in the hand as the string goes.
            world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = new List<double[]> { new double[] { Hand(weapon.Main), 1 } }, Direction = dir, ImpulseValue = 0.6 });
        }

        /// <summary>The missiles a man carries for a weapon at the start: a bow's from his kit's `quiver` or the bow's `ammo`; a gun's or a crossbow's, its shot's `ammo`; none counted, Infinity.</summary>
        public static double AmmoCarried(Fighter fighter, Weapon weapon = null)
        {
            weapon = weapon ?? fighter.Weapon;
            WeaponSpec spec = weapon.Spec;
            if (fighter.Body.Gear.EndlessAmmo) return double.PositiveInfinity;
            return (spec.Bow == true ? fighter.Body.Gear.Quiver ?? spec.Ammo : spec.Shot?.Ammo) ?? double.PositiveInfinity;
        }

        /// <summary>What he has left for it (`arrows` for a bow, `rounds` for a gun or a crossbow: the loaded one counted).</summary>
        public static double AmmoLeft(Fighter fighter, Weapon weapon = null)
        {
            weapon = weapon ?? fighter.Weapon;
            return (weapon.Spec.Bow == true ? fighter.Arrows : fighter.Rounds) ?? AmmoCarried(fighter, weapon);
        }

        /// <summary>
        /// :476 spendMissile: one missile spent from what he carries. The last gone: in his side's formation on foot, a fresh load brought up to
        /// him; else the weapon is spent. (The module's own; public for its test: loose and fire, its callers, reach physics.js point, C7.1, first.)
        /// </summary>
        public static void SpendMissile(World world, Fighter fighter, Weapon weapon)
        {
            double carried = AmmoCarried(fighter, weapon);
            if (carried == double.PositiveInfinity) return;
            double left = AmmoLeft(fighter, weapon) - 1;
            if (weapon.Spec.Bow == true) fighter.Arrows = left;
            else fighter.Rounds = left;
            // (A gun loaded once for good, `firesOnce`: the spear-gun, its one shot given and nothing more brought up to it.)
            if (left > 0 || (weapon.Spec.FiresOnce != true && ResupplyInLine(world, fighter, weapon, carried))) return;
            weapon.Spent = true;
            string what = weapon.Spec.Bow == true ? "his quiver is empty" : weapon.Spec.Shot.Bolt == true ? "his bolts are spent" : weapon.Spec.Shot.Flame == true ? "his tanks are empty" : "his powder and shot are spent";
            world.Events.Add(new SimEvent { Time = world.Time, Kind = weapon.Spec.Bow == true ? "quiverEmpty" : "ammoEmpty", Fighter = fighter.Id, Weapon = weapon.Kind, Effects = new List<string> { what } });
        }

        /// <summary>His ammunition brought up to him where he stands in the line (SUPPLY): a man on foot in his side's formation, not yet given `loads` fresh loads.</summary>
        private static bool ResupplyInLine(World world, Fighter fighter, Weapon weapon, double carried)
        {
            SupplyTable supply = world.Tables.Weapons.Supply;
            if (fighter.Slot == null || fighter.Mount != null || (CensusGap.Supplied(fighter) ?? 0) >= supply.Loads) return false;
            fighter.Supplied = (fighter.Supplied ?? 0) + 1;
            if (weapon.Spec.Bow == true) fighter.Arrows = carried;
            else fighter.Rounds = carried;
            fighter.Cooldown = Js.Max(fighter.Cooldown, supply.Seconds);
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "resupplied", Fighter = fighter.Id,
                Effects = new List<string> { weapon.Spec.Bow == true ? "fresh sheaves brought up to the line" : "more brought up to him in the line" },
            });
            return true;
        }

        /// <summary>How wide (rad, one deviation) his arrow or bolt goes: on the move by his pace, in the saddle by the gait, reeling the more, and by his skill.</summary>
        private static double MissileSpread(World world, Fighter fighter, WeaponShot bolt = null)
        {
            Tables t = world.Tables;
            double unsteady = fighter.Mount != null ? ShotTables.SaddleSpread(Mounted.GaitAt(world.Tables, fighter.Mount.Speed).Name) ?? 0 : t.Weapons.Gun.MovingSpread * HypotOf(fighter.RootVelocity ?? new double[] { 0, 0 });
            double held = bolt == null && fighter.Weapon?.Handling?.HoldLoad is double load && load > 0 ? Unsteady(load / Overdraft.FatigueScale(t.Config, fighter.Stamina)) : 1;
            return ((bolt != null ? bolt.Spread : t.Weapons.Arrow.Spread * held) + unsteady) * (fighter.Stagger > 0 ? t.Weapons.Gun.ReelingSpread : 1) * SkillSpread(t, fighter);
        }

        /// <summary>
        /// An arrow (or a bolt) laid from `grip` on `mark`, before the shot's own error (of `spread` rad; null: ARROW.spread): its speed, the
        /// distance to the mark, its direction aimed above the mark by the drop; an arrow from behind his own men goes up over their heads
        /// (overHeads): `over`, the comrade it cannot be got over. `judged` null: judgedShare(his skill). `nock` given, the arc is one whose whole
        /// flight is clear of his men (ArcFouled), from `grip` itself (`fromGrip`: the bow hand as it is) or from where the arm raised to the arc
        /// holds it.
        /// </summary>
        private static LaidArrow LaidArrowOf(World world, Fighter fighter, double[] grip, double[] mark, WeaponShot bolt = null, double? spread = null, double? judged = null, double[] nock = null, bool fromGrip = false)
        {
            Tables t = world.Tables;
            double spreadOf = spread ?? t.Weapons.Arrow.Spread;
            double judgedOf = judged ?? Ballistics.JudgedShare(t.Ballistics, fighter.Body.Skill ?? 0.5);
            Weapon weapon = fighter.Weapon;
            V3Pool v = world.Engine.Physics.Vec;
            int slots = v.Mark();
            double[] line = v.Sub(mark, grip);
            double distance = V3.Length(line);
            double[] flat = v.Normalize(line);
            // A bolt goes at the crossbow's speed whoever looses it; an arrow at the bow's as he draws it.
            double speed = bolt != null ? U(bolt.Speed) : DrawnCast(t, fighter, weapon).Speed;
            // What it flies as, and the drop it is laid above the mark for: at the distance he judges, the flat-fire fall with the air's drag.
            ArrowProjectile projectile = ArrowProjectileOf(world, weapon, bolt);
            double k = Ballistics.DragRate(t.Ballistics, ArrowFlight(world.Memo.Shot, projectile), speed);
            double reckoned = distance * judgedOf;
            double effective = (2 * Ballistics.FlatFallOf(k, 0, reckoned).Fall) / Js.Max(1e-6, reckoned);
            double lift = Js.Min(0.3, 0.5 * JsMath.Asin(Js.Min(1, (t.Weapons.Arrow.Gravity * effective) / JsMath.Pow(speed, 2))));
            double[] dir = V3.Normalize(v.Add(flat, v.Of(0, JsMath.Tan(lift), 0)));
            v.Release(slots);
            if (bolt != null) return new LaidArrow { Speed = speed, Distance = distance, Dir = dir, Projectile = projectile, Over = null };
            // A lob over his own men's heads is cast for the mark where he judges it, over the heads he sees.
            return OverHeads(world, fighter, mark, dir, speed, spreadOf, k, judgedOf, distance, projectile, nock, fromGrip ? grip : null);
        }

        /// <summary>A bow's cast as this man draws it (weapons.js bowCast; handling.js drawEnergy: the share of its full draw's energy he stores).</summary>
        public static BowCastResult DrawnCast(Tables t, Weapon weapon) => Weapons.BowCast(t, weapon?.Spec, weapon?.Handling?.DrawEnergy ?? 1);

        /// <summary>The same as he is now: a tired back pulls less, as every muscle of his does (Overdraft.FatigueScale), so a bow near the most he can pull is drawn short.</summary>
        public static BowCastResult DrawnCast(Tables t, Fighter fighter, Weapon weapon)
        {
            Handling handling = weapon?.Handling;
            WeaponCast cast = weapon?.Spec?.Cast;
            if (cast == null || handling == null || !(handling.HoldLoad > 0)) return DrawnCast(t, weapon);
            double pulls = Overdraft.FatigueScale(t.Config, fighter.Stamina) / handling.HoldLoad;
            return Weapons.BowCast(t, weapon.Spec, HandlingFns.DrawEnergyAt(cast.Fullness, pulls));
        }

        /// <summary>
        /// How steady he holds a bow of this load (the draw weight over what he can pull): 1 at three quarters, where a trained man shoots (`HeldEasily`). The tremor of a held force grows in
        /// proportion to the force (its coefficient of variation is about constant: Jones, Hamilton and Wolpert, J. Neurophysiol. 88, 2002), and is taken as a third of an archer's spread at that
        /// load, the rest being the arrow, the loose and the aim (the third is an estimate).
        /// </summary>
        public static double Unsteady(double load) => JsMath.Sqrt(1 - TremorShare + TremorShare * JsMath.Pow(load / HeldEasily, 2));

        private const double HeldEasily = 0.75, TremorShare = 1.0 / 3;

        /// <summary>The head he lays on the string for this mark: the narrow one for a man in armour hard enough to turn an edge, the broad one for flesh and cloth. Null: no quiver known.</summary>
        private static double? PointFor(World world, Fighter fighter)
        {
            ArrowPoint[] points = fighter.Weapon?.Spec?.Cast?.Points;
            if (points == null) return null;
            Fighter mark = FighterAt(world, U(fighter.Punch?.Target)) ?? FighterAt(world, U(fighter.AimAt)) ?? Arms.OpponentFor(world, fighter);
            // (A man on a horse: the horse is the mark, five times the size of him and before him; broad heads for a bare one, as for deer.)
            if (mark?.Mount != null && !CensusGap.HorseMachine(mark.Mount))
                return points[(HorsesFns.BardingAt(world.Tables, mark.Mount.Barding, "chest").Cut) >= world.Tables.Weapons.Blades.Gaps.RigidFrom ? 0 : points.Length - 1].Width;
            bool hard = mark != null && (Arms.ProtectionAt(world.Tables, mark.Body.Gear, "trunk").Cut ?? 0) >= world.Tables.Weapons.Blades.Gaps.RigidFrom;
            return points[hard ? 0 : points.Length - 1].Width;
        }

        /// <summary>
        /// What an arrow (or a bolt) from `weapon` flies as: an arrow its bow's own (bowCast at full draw); a bolt of the mass of its `energy`
        /// (× ARROW.joules) at its `speed`; its drag on its shaft's section (ARROW.flight). One object for each speed, mass and kind (ARROW_PROJECTILES).
        /// </summary>
        public static ArrowProjectile ArrowProjectileOf(World world, Weapon weapon, WeaponShot bolt = null) => ArrowProjectileOf(world.Tables, world.Memo.Shot, weapon?.Spec, bolt);

        /// <summary>ArrowProjectileOf by the weapon's spec (`arrowProjectile({ spec })`), for a caller with no weapon object.</summary>
        public static ArrowProjectile ArrowProjectileOf(Tables t, ShotMemo memo, WeaponSpec spec, WeaponShot bolt = null)
        {
            ArrowTable arrow = t.Weapons.Arrow;
            BowCastResult full = bolt != null ? default : Weapons.BowCast(t, spec);
            double speed = bolt != null ? U(bolt.Speed) : full.Speed;
            double kg = bolt != null ? (2 * U(bolt.Energy) * arrow.Joules) / (speed * speed) : full.Kg;
            // (Seen before by these very numbers: the memo's own short list of its keys, so no key text is built. The list lives in the memo, so a
            // memo made anew starts empty with its map; a number that is NaN never matches, and goes by the key as before.)
            ArrowProjectile projectile = memo.ProjectileSeen(speed, kg, bolt != null);
            if (projectile != null) return projectile;
            string key = Js.NumberToString(speed) + ":" + Js.NumberToString(kg) + ":" + (bolt != null ? "true" : "false");
            if (!memo.ArrowProjectiles.TryGetValue(key, out projectile))
            {
                // (The air drags on the shaft's whole skin and its feathers, not its section: its Cd by the section goes with its length over its thickness. ARROW.flight.cd is a war arrow's
                // of 78 cm by 11.5 mm, by two shots of a 150 lb Mary Rose replica: 53.6 g to 328 m and 95.9 g to 250 m ask for 0.8-1.2; Park's 1.5-2.6 of thin modern shafts, twice as
                // slender, is the same by this rule, 0.8-1.35. It was 2.)
                WeaponCast cast = bolt != null ? null : spec?.Cast;
                double cd = cast != null ? arrow.Flight.Cd * (cast.ArrowLength / cast.ArrowShaft) / (0.78 / 0.0115) : arrow.Flight.Cd;
                projectile = new ArrowProjectile { Kg = kg, Velocity = speed, Curve = JsValue.Of(cd), Calibre = bolt != null ? arrow.Flight.BoltShaft : cast?.ArrowShaft ?? arrow.Flight.Shaft };
                memo.ArrowProjectiles[key] = projectile;
            }
            memo.ProjectileRemember(speed, kg, bolt != null, projectile);
            return projectile;
        }

        /// <summary>
        /// The ballistics Projectile an arrow's `projectile` flies as: the source hands that very object to ballistics.js (flightStep,
        /// dragRate), whose WeakMaps key its drag shape by it (PARITY D11: a Projectile's own fields here). One for each ArrowProjectile,
        /// kept in the memo by the object (`curve` a number: a constant drag coefficient, CurveCd).
        /// </summary>
        public static Projectile ArrowFlight(ShotMemo memo, ArrowProjectile projectile)
        {
            if (memo.Flights.TryGetValue(projectile, out Projectile made)) return made;
            made = new Projectile
            {
                Kg = projectile.Kg, Velocity = projectile.Velocity, Calibre = projectile.Calibre,
                Curve = projectile.Curve.Kind == JsKind.String ? projectile.Curve.Text : null, CurveCd = projectile.Curve.Kind == JsKind.Number ? projectile.Curve.Number : (double?)null,
            };
            memo.Flights[projectile] = made;
            return made;
        }

        /// <summary>
        /// The arc an arrow takes to come down on `mark` over the heads of his own men standing in its way: the flattest of them, from the drop's
        /// own `dir` upward by ARROW.over.step to ARROW.over.most, drawn to the speed that lands it on the mark, whose path is FIRE_LANE's room
        /// clear of each one's head. Returns { dir, speed, over }: `over` the comrade none of them gets over (the shot held), else null.
        ///
        /// The heads are the quick picture of his men, good for laying the bow arm as he draws. A man is more than his head (a drawing comrade's
        /// elbow stands out beside his ear), and the bow hand is where the body has it, not where the arc's sum puts it: so with `nock` given
        /// (the shot itself, and the choice to draw) an arc counts only if the arrow's whole flight along it is clear of every part of them
        /// (ArcFouled), from `grip` (the hand as it is) or else from the hand raised to that arc. One picture decides: an arc that clears the
        /// heads and meets an arm is passed over for the next one up, not held.
        /// </summary>
        private static LaidArrow OverHeads(World world, Fighter fighter, double[] mark, double[] dir, double speed, double spread, double k, double judged, double distance, ArrowProjectile projectile,
            double[] nock = null, double[] grip = null)
        {
            Tables t = world.Tables;
            ArrowOver spec = t.Weapons.Arrow.Over;
            FireLaneTable lane = t.Shot.FireLane;
            double g = t.Weapons.Arrow.Gravity;
            Lengths lengths = fighter.Body.Lengths;
            double[] shoulder = ShotPending.Point(fighter.X, Shoulder(fighter.Weapon.Main));
            double reach = (lengths.UpperArm + lengths.ForearmToFist) * 0.97;
            double range = Js.Or(JsMath.Hypot(mark[0] - shoulder[0], mark[2] - shoulder[2]), 1e-6);
            double[] way = { (mark[0] - shoulder[0]) / range, (mark[2] - shoulder[2]) / range };
            double Room(double radius, double across, double along)
            {
                double wide = radius + lane.Sway + lane.Deviations * spread * Js.Max(0, along);
                return Math.Abs(across) < wide ? JsMath.Sqrt(wide * wide - across * across) : double.NegativeInfinity;
            }
            // His men in the way: how far along the line from his shoulder each one's head is, how far off it, how high above it.
            List<HeadInWay> heads = world.Engine.Physics.HeadsInWay;
            heads.Clear();
            for (int index = 0; index < world.Fighters.Count; index += 1)
            {
                Fighter mate = world.Fighters[index];
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out" || mate.Mount != null) continue;
                double headX = mate.X[P.Head * 3], headY = mate.X[P.Head * 3 + 1], headZ = mate.X[P.Head * 3 + 2];
                double offsetX = headX - shoulder[0], offsetZ = headZ - shoulder[2];
                double along = offsetX * way[0] + offsetZ * way[1];
                if (along <= 0 || along >= range - 0.5) continue;
                double across = offsetX * way[1] - offsetZ * way[0];
                double radius = HeadCapsule(Capsules.Of(world.Tables, mate)).Radius;
                if (Room(radius, across, along + reach) > double.NegativeInfinity) heads.Add(new HeadInWay { Mate = mate, Along = along, Across = across, Radius = radius, Above = headY - shoulder[1] });
            }
            // Whether the arc at elevation `angle`, from the bow hand raised to it, cast at `cast` m/s, passes each head by its room.
            var fallen = new FlatFall();
            bool Clears(double angle, double cast)
            {
                if (heads.Count == 0) return true;
                // (The angle's cosine, sine and tangent, and the fall's drag term, are the same for every head: read once, as the functions give them each time.)
                double cosAngle = JsMath.Cos(angle), sinAngle = JsMath.Sin(angle), tanAngle = JsMath.Tan(angle);
                double fall = g / (cast * cast * JsMath.Pow(cosAngle, 2));
                for (int index = 0; index < heads.Count; index += 1)
                {
                    HeadInWay each = heads[index];
                    double ahead = each.Along - reach * cosAngle;
                    if (ahead <= 0) return false;
                    // (Its fall with the air's drag on it: ballistics.js flatFall; without drag, ahead²/2 and its slope ahead.)
                    FlatFall flown = Ballistics.FlatFallOf(k, angle, ahead, fallen);
                    double height = reach * sinAngle + ahead * tanAngle - fall * flown.Fall;
                    if (!((height - each.Above) * JsMath.Cos(JsMath.Atan(tanAngle - fall * flown.Slope)) >= Room(each.Radius, each.Across, reach + ahead / cosAngle))) return false;
                }
                return true;
            }
            LaneComrade inFlight = null;
            bool Flies(LaidArrow arc)
            {
                if (nock == null) return true;
                inFlight = ArcFouled(world, fighter, nock, grip ?? V3.Add(shoulder, V3.Scale(arc.Dir, reach)), arc, spread);
                return inFlight == null;
            }
            double low = JsMath.Atan2(dir[1], JsMath.Hypot(dir[0], dir[2]));
            if (Clears(low, speed))
            {
                var direct = new LaidArrow { Dir = dir, Speed = speed, Distance = distance, Projectile = projectile, Over = null };
                if (Flies(direct)) return direct;
            }
            for (double angle = low + spec.Step; angle <= spec.Most; angle += spec.Step)
            {
                // The cast that lands it on the mark from the bow hand at this elevation: v² = g·F(R) / cos²θ(R tanθ − rise).
                double @out = range * judged - reach * JsMath.Cos(angle);
                double lofted = @out * JsMath.Tan(angle) - (mark[1] - shoulder[1] - reach * JsMath.Sin(angle));
                if (@out <= 0 || lofted <= 0) continue;
                double cast = JsMath.Sqrt(g * Ballistics.FlatFallOf(k, angle, @out, fallen).Fall / (JsMath.Pow(JsMath.Cos(angle), 2) * lofted));
                if (cast > speed || !Clears(angle, cast)) continue;
                var raised = new LaidArrow { Dir = new[] { way[0] * JsMath.Cos(angle), JsMath.Sin(angle), way[1] * JsMath.Cos(angle) }, Speed = cast, Distance = distance, Projectile = projectile, Over = null };
                if (Flies(raised)) return raised;
            }
            HeadInWay nearest = default;
            for (int index = 0; index < heads.Count; index += 1) if (nearest.Mate == null || heads[index].Along < nearest.Along) nearest = heads[index];
            return new LaidArrow
            {
                Dir = dir, Speed = speed, Distance = distance, Projectile = projectile,
                Over = inFlight ?? new LaneComrade { Fighter = nearest.Mate, Along = nearest.Along, Side = nearest.Across >= 0 ? -1 : 1 },
            };
        }

        // capsules(mate).find((capsule) => capsule.key === 'head') (undefined when none: reading its radius throws, as the source's does).
        private static CapsuleCacheList HeadCapsule(List<CapsuleCacheList> list)
        {
            for (int index = 0; index < list.Count; index += 1) { CapsuleCacheList each = list[index]; if (Js.SameText(each.Key, "head")) return each; }
            throw new InvalidOperationException("Cannot read properties of undefined (reading 'radius'): no head capsule");
        }

        /// <summary>The comrade in the way of an arrow laid from the nock at `nock` through the bow hand at `grip` (`laid`), of `spread` rad, or null (ARROW_PATH).</summary>
        public static LaneComrade ArcFouled(World world, Fighter fighter, double[] nock, double[] grip, LaidArrow laid, double spread)
        {
            Tables t = world.Tables;
            LaneComrade shaft = ComradeInLane(world, fighter, nock, grip, spread);
            if (shaft != null) return shaft;
            double step = t.Shot.ArrowPathStep;
            double end = laid.Distance + t.Shot.FireLane.Beyond;
            double[] at = grip;
            V3Pool pool = world.Engine.Physics.Vec;
            int slots = pool.Mark();
            // (It leaves the bow with his own way over the ground as well as its cast, as loose() looses it.)
            double[] v = pool.Add(pool.Scale(laid.Dir, laid.Speed), OverGround(fighter));
            double flown = V3.Length(pool.Sub(grip, nock));
            double after = 0;
            while (at[1] > 0 && JsMath.Hypot(at[0] - grip[0], at[2] - grip[2]) < end)
            {
                double[] next = pool.Add(at, pool.Scale(v, step));
                LaneComrade mate = ComradeInLane(world, fighter, at, next, spread, false, flown, after);
                if (mate != null) { pool.Release(slots); return mate; }
                flown += V3.Length(pool.Sub(next, at));
                after += step;
                // (Drag and gravity, as it flies: flyArrows.)
                if (laid.Projectile != null) Ballistics.FlightStep(t.Ballistics, ArrowFlight(world.Memo.Shot, laid.Projectile), v, step);
                else v = pool.Of(v[0], v[1] - t.Weapons.Arrow.Gravity * step, v[2]);
                at = next;
            }
            pool.Release(slots);
            return null;
        }

        /// <summary>Whether a bow drawn now on `mark` (a world point) would put its arrow into his own men (overHeads, arcFouled). The comrade, or null.</summary>
        public static LaneComrade BowArcFouled(World world, Fighter fighter, double[] mark)
        {
            Tables t = world.Tables;
            Weapon weapon = fighter.Weapon;
            double spread = MissileSpread(world, fighter);
            // (An arc whose flight is clear, from the bow hand raised to it: the arm's reach along it from the shoulder.)
            return LaidArrowOf(world, fighter, ShotPending.ToWorld(fighter, RaisedAim(t, fighter, ShotPending.ToLocal(fighter, mark), weapon).Hand), mark, null, spread, null, SightFrom(t, fighter, weapon)).Over;
        }

        /// <summary>Arrows in the air: they fall, and the first thing on their path takes them (physics.js:5227, the step's `arrows` phase).</summary>
        public static void FlyArrows(World world, double dt)
        {
            Tables t = world.Tables;
            ArrowTable spec = t.Weapons.Arrow;
            // ARROW_PASSING: the men an arrow goes near in a step (firstHit's `passing`), filled and emptied for each arrow.
            OrderedMap<double, NearPass> passing = t.Shot.NearMiss.On ? world.Memo.Shot.ArrowPassing : null;
            List<Arrow> arrows = world.Arrows;
            for (int index = 0; index < arrows.Count; index += 1)
            {
                Arrow arrow = arrows[index];
                if (arrow.Done) continue;
                arrow.Age += dt;
                if (arrow.Landed)
                {
                    if (arrow.Age > spec.Stays) arrow.Done = true;
                    continue;
                }
                // Gravity and the air's drag: what the drag takes of its speed it takes of its energy, squared.
                if (arrow.Projectile != null)
                {
                    double kept = Ballistics.FlightStep(t.Ballistics, ArrowFlight(world.Memo.Shot, arrow.Projectile), arrow.V, dt);
                    // (`arrow.energy !== undefined`: the census saw a number on every arrow.)
                    arrow.Energy *= kept * kept;
                }
                else arrow.V[1] -= spec.Gravity * dt;
                double[] to = V3.Add(arrow.X, V3.Scale(arrow.V, dt));
                Fighter owner = FighterAt(world, arrow.Owner);
                PathHit hit = FirstHit(world, owner, arrow.X, to, passing);
                // A horse nearer on its path than any man takes it.
                HorseHit horseHit = HorseOnPath(world, owner, arrow.X, to);
                // A screen of the works before either: it stops in it, or goes on through with what the screen did not take.
                double share = arrow.Energy;
                ScreenHit screen = CoverFns.ScreenOnPath(world, arrow.X, to, CoverFns.ArrowMissile(t, share * spec.Joules));
                // The men it goes close by this step, short of what stops it: a whizz, felt once a man.
                if (passing != null && passing.Count > 0)
                    ArrowPasses(world, arrow, passing, Js.Min(Js.Min(hit?.S ?? 1, horseHit?.S ?? 1), screen != null && screen.Stops ? screen.S : 1), hit?.Fighter, share * spec.Joules);
                if (screen != null && (hit == null || screen.S < hit.S) && (horseHit == null || screen.S < horseHit.S))
                {
                    if (screen.Stops)
                    {
                        if (CensusGap.Ear(world)) SoundLog.SoundEvent(world, "arrowhit", screen.Point, SoundLog.Data(new Sound { Speed = V3.Length(arrow.V), Covering = screen.Wall.Cover.Material == "masonry" ? "stone" : "ground", Who = -1 }, "at", "speed", "covering", "who"));
                        arrow.X = screen.Point;
                        arrow.Landed = true;
                        arrow.Age = 0;
                        world.Screened += 1;
                        continue;
                    }
                    arrow.Energy = share * (screen.Left / (share * spec.Joules));
                }
                if (horseHit != null && (hit == null || horseHit.S < hit.S))
                {
                    if (CensusGap.Ear(world)) SoundLog.SoundEvent(world, "arrowhit", horseHit.Point, SoundLog.Data(new Sound { Speed = V3.Length(arrow.V), Covering = "flesh", Who = -1 }, "at", "speed", "covering", "who"));
                    double energy = arrow.Energy;
                    MissileInHorse(world, owner, horseHit, V3.Normalize(arrow.V), energy * spec.Joules, true, 0, arrow.Width);
                    arrow.Done = true;
                    arrow.X = horseHit.Point;
                    continue;
                }
                if (hit != null)
                {
                    // Heard: the arrow going in, at the speed it flew, on what it met.
                    if (CensusGap.Ear(world)) SoundLog.SoundEvent(world, "arrowhit", hit.Point, SoundLog.Data(new Sound { Speed = V3.Length(arrow.V), Covering = hit.Target == "shield" ? SoundLog.ShieldCovering(hit.Fighter.Shield) : SoundLog.CoveringAt(world.Tables, world.Memo, hit.Fighter, hit.Capsule.Key), Who = hit.Fighter.Id }, "at", "speed", "covering", "who"));
                    ArrowHit(world, owner, hit, V3.Normalize(arrow.V), arrow.Energy, arrow.Kg != 0 && !double.IsNaN(arrow.Kg) ? arrow.Kg * V3.Length(arrow.V) : t.Weapons.ArrowMomentum, arrow.Width);
                    arrow.Done = true;
                    arrow.X = hit.Point;
                    continue;
                }
                arrow.X = to;
                // (Into the ground where it is: the arena's floor under it, the lie of the land or a level's floors, 0 on a flat one.)
                double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, arrow.X[2], arrow.X[0], arrow.X[1], world.Memo) + 0.02;
                if (arrow.X[1] <= floor || Math.Abs(arrow.X[0]) > 60 || Math.Abs(arrow.X[2]) > 60)
                {
                    arrow.X[1] = Js.Max(floor, arrow.X[1]);
                    // Heard: into the ground (or on stone, or boards), at the speed it came down.
                    if (CensusGap.Ear(world))
                    {
                        string ground = Surface.SurfaceAt(world, arrow.X[0], arrow.X[1], arrow.X[2]);
                        SoundLog.SoundEvent(world, "arrowhit", arrow.X, SoundLog.Data(new Sound { Speed = V3.Length(arrow.V), Covering = ground == "stone" || ground == "tile" ? "stone" : ground == "wood" ? "wood" : "ground", Who = -1 }, "at", "speed", "covering", "who"));
                    }
                    arrow.Landed = true;
                    arrow.Age = 0;
                }
            }
            // Long gone arrows are dropped from the list now and then.
            if (world.Arrows.Count > 64 && AllDoneFrom(world.Arrows, 32))
            {
                var kept = new List<Arrow>();
                for (int index = 0; index < world.Arrows.Count; index += 1) if (!world.Arrows[index].Done) kept.Add(world.Arrows[index]);
                world.Arrows = kept;
            }
        }

        // world.arrows.every((arrow, index) => index > 32 || arrow.done)
        private static bool AllDoneFrom(List<Arrow> arrows, int upTo)
        {
            for (int index = 0; index < arrows.Count && index <= upTo; index += 1) if (!arrows[index].Done) return false;
            return true;
        }

        /// <summary>
        /// An arrow's near misses this step: each man noted in `passing` whose nearest to it comes within the step and short of `stopS`, not the
        /// man it hits, felt once (`arrow.passed`) at its speed and `joules`. Empties `passing`.
        /// </summary>
        private static void ArrowPasses(World world, Arrow arrow, OrderedMap<double, NearPass> passing, double stopS, Fighter hitMan, double joules)
        {
            double speed = V3.Length(arrow.V);
            var passed = new OrderedMap<double, NearPass>();
            foreach (KeyValuePair<double, NearPass> entry in passing) // js-for-of: ARROW_PASSING.values()
            {
                NearPass pass = entry.Value;
                if (pass.S <= 0 || pass.S >= 1 || pass.S >= stopS || pass.Fighter == hitMan || (arrow.Passed != null && arrow.Passed.Contains(pass.Fighter.Id))) continue;
                (arrow.Passed ?? (arrow.Passed = new List<double>())).Add(pass.Fighter.Id);
                passed[pass.Fighter.Id] = pass.With(speed, joules);
            }
            passing.Clear();
            if (passed.Count > 0) Suppression.FeelPasses(world, FighterAt(world, arrow.Owner), passed);
        }

        /// <summary>A broad head's edges open a wider track than a bodkin's: half of the bleeding by the width of the cut, half whatever the head (the half is an estimate).</summary>
        private static double BleedsBy(Tables t, double? width) => width == null ? 1 : 0.5 + 0.5 * width.Value / t.Weapons.Puncture.Width;

        /// <summary>How fast an arrow wound bleeds (ARROW.wound): by what its path went through. Returns { rate, what } (the vessel opened, if one was).</summary>
        private static VesselOpened ArrowBleed(Tables t, Fighter victim, PathHit hit, string key, double through, double scale)
        {
            ArrowWound spec = t.Weapons.Arrow.Wound;
            bool deep = (hit.OffAxis ?? 1) < spec.Deep && through >= spec.DeepFrom;
            // The rate that, easing as it clots, has lost what is left of his blood to collapse in `seconds` s.
            double ToCollapse(double seconds) => Weapons.BleedToLose(t, t.Weapons.Blades.CollapseAt * t.Body.Body.Toughness - (victim.BloodLost ?? 0), seconds);
            if (hit.Throat) return deep || through >= spec.DeepFrom ? new VesselOpened(ToCollapse(spec.Seconds.Chest), "the neck's vessels opened") : new VesselOpened(spec.Rate.Head * through * scale, null);
            if (key == "head") return new VesselOpened(spec.Rate.Head * through * scale, null);
            if (key == "trunk")
            {
                if (!deep) return new VesselOpened(spec.Rate.Torso * through * scale, null);
                if ((hit.Along ?? 0) > spec.ChestFrom) return new VesselOpened(ToCollapse(spec.Seconds.Chest), "through the heart's great vessels");
                return new VesselOpened(ToCollapse(spec.Seconds.Abdomen), "into the great vessels of the belly");
            }
            if (deep && (key.EndsWith("Thigh", StringComparison.Ordinal) || key.EndsWith("UpperArm", StringComparison.Ordinal)))
                return new VesselOpened(ToCollapse(spec.Seconds.Artery), key.EndsWith("Thigh", StringComparison.Ordinal) ? "the femoral artery opened" : "the brachial artery opened");
            return new VesselOpened(spec.Rate.Muscle * through * scale, null);
        }

        /// <summary>
        /// An arrow strikes: a shield, or what is on that part of him, at the slope it meets it (ArmourProof): it skids off bare plate met too aslant, is stopped, dents, or goes in with what the
        /// armour did not take: a piercing wound, scaled to the part's weight and hurt, bleeding, with a small knock; enough and he dies. No armour turns arrows by a chance of its own.
        /// `momentum` null: ARROW_MOMENTUM; `width` its head's (m), null a bodkin's.
        /// </summary>
        public static void ArrowHit(World world, Fighter shooter, PathHit hit, double[] dir, double energy = 1, double? momentum = null, double? width = null)
        {
            Tables t = world.Tables;
            ArrowTable arrowSpec = t.Weapons.Arrow;
            double momentumOf = momentum ?? t.Weapons.ArrowMomentum;
            Fighter victim = hit.Fighter;
            // (Shot at: his side is under the arrows, ai.js reads it, the will to close under them.)
            victim.UnderFireAt = world.Time;
            if (world.UnderFire == null)
            {
                world.UnderFire = new OrderedMap<string, double>(true);
            }
            world.UnderFire[victim.Corner] = world.Time;
            var @event = new SimEvent { Time = world.Time, Kind = "arrow", Attacker = shooter.Id, Defender = victim.Id, Point = hit.Point, Normal = V3.Scale(dir, -1), Target = JsValue.Of(hit.Target), Harm = 0, Effects = new List<string>() };
            // (ranged.js:803's literal, its keys in its order; the keys added below log themselves, a value through the setter: A5a-null-2b.)
            @event.JsKeysFrom("time", "kind", "attacker", "defender", "point", "normal", "target", "harm", "effects");
            world.Events.Add(@event);
            if (hit.Target == "shield")
            {
                @event.Bounced = true;
                @event.Effects.Add("in the shield");
                // (The shield jarred on his arm, and the thud of it: physics/suppression.js feelHit.)
                Suppression.FeelHit(world, victim, energy * arrowSpec.Joules, momentumOf, true, "l", @event);
                return;
            }
            GearTraits gear = victim.Body.Gear;
            string key = hit.Capsule.Key;
            // What it does to him wherever it ends, wounding or not: his flinch from its energy, his guard knocked out of line if it took him on a guarding arm.
            void Felt(bool spared) => Suppression.FeelHit(world, victim, energy * arrowSpec.Joules, momentumOf, spared, Arms.Blocking(key) ? key.Substring(0, 1) : null, @event);
            // The knock: the reference war arrow's, by this one's momentum against that one's.
            world.PendingImpulses.Add(new Impulse { Fighter = victim, Shares = new List<double[]> { new[] { hit.Capsule.A, 0.5 }, new[] { hit.Capsule.B, 0.5 } }, Direction = dir, ImpulseValue = arrowSpec.Impulse * (momentumOf / t.Weapons.ArrowMomentum) });
            // The struck surface's outward normal: off the part's axis at the point.
            double[][] ends = Capsules.CapsuleEnds(victim, hit.Capsule);
            double[] a = ends[0];
            double[] b = ends[1];
            double[] axis = V3.Sub(b, a);
            double along = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(hit.Point, a), axis) / Js.Max(1e-9, V3.Dot(axis, axis))));
            double[] normal = V3.Normalize(V3.Sub(hit.Point, V3.Add(a, V3.Scale(axis, along))));
            // What the arrow meets is what a blade's point meets there: the armour of that part, or in rigid armour a gap where the part has one,
            // the opening found as often as a thrust's, and then what is under it. The throat is the neck's gap.
            string region = hit.Throat ? "head" : Weapons.BulletRegion(key);
            // (Armour hung beside a raised arm, the sode, has swung off it: physics/gaps.js hungOff.)
            HungOffResult hung = hit.Throat ? null : ShotPending.HungOff(t, victim, key);
            PartGuard covered = hung != null && world.Rng.Next() < hung.Share ? ShotPending.GuardOf(hung.Under) : PartGuard.Of(hit.Throat ? Arms.ProtectionAt(t, gear, "trunk") : Arms.ProtectionAt(t, gear, key, Arms.AlongPart(t, victim, key, hit.Point), new StruckSide(t, victim, key, normal)));
            GapsView gaps = ShotPending.GapsOf(t, gear);
            bool rigid = ShotPending.RigidAt(t, covered, gear);
            string zone = !rigid ? null : hit.Throat ? (gaps.Closed != null && Array.IndexOf(gaps.Closed, "neck") >= 0 ? null : "neck") : ShotPending.GapZoneAt(world.Tables, victim, key, hit.Point, normal);
            // (A gap opened by his own raised arm is met, not found: physics/gaps.js gapExposure.)
            double opened = !string.IsNullOrEmpty(zone) && !hit.Throat ? ShotPending.GapExposure(world.Tables, victim, key, zone, hit.Point) : 0;
            bool intoGap = !string.IsNullOrEmpty(zone) && (hit.Throat || world.Rng.Next() < opened + (1 - opened) * ShotPending.GapChance(world.Tables, gear, zone, "thrust"));
            PartGuard meets = intoGap ? ShotPending.GapUnder(t, gear, zone, covered) : hit.Throat && !rigid ? new PartGuard { Pierce = 0 } : covered;
            // The slope it meets it at, on what is worn there: bare plate too far off square turns its point; short of that the way through is longer and asks more.
            // What does not glance goes in only past the armour's puncture for its head's width (weapons.js pointThrough); short of it he takes only the knock.
            bool plate = meets.Deflects == true && !intoGap;
            bool armoured = !intoGap && (meets.Pierce ?? 0) > 0;
            double square = armoured ? -V3.Dot(dir, plate ? Contacts.ArmourNormal(t, victim, key, along, normal, axis) : normal) : 1;
            if (plate && ArmourProof.Skids(square, gear.Metal == "hardenedSteel", world.Rng.Next()))
            {
                @event.Bounced = true;
                @event.Effects.Add(key == "head" ? "glances off the helmet" : key == "trunk" ? "glances off the breastplate" : "glances off the armour");
                Felt(true);
                return;
            }
            double brought = energy * arrowSpec.Joules * ArmourProof.Square(square);
            double? opens = width == null ? null : Weapons.CuttingWidth(t, width, meets.Cut);
            double through = energy * Weapons.PointThrough(t, brought, meets.Pierce, world.Rng.Next(), opens);
            if (!(through > 0))
            {
                @event.Effects.Add(region + (plate && brought >= ArmourProof.DentsFrom * Weapons.PunctureOf(t, meets.Pierce, opens) ? ": dents the armour" : ": stopped by the armour"));
                Felt(false);
                return;
            }
            Segment own = victim.Body.Segments.TryGetValue(key, out Segment ownSegment) ? ownSegment : null;
            Segment reference = BulletReference(world).TryGetValue(key, out Segment referenceSegment) ? referenceSegment : null;
            double scale = own != null && reference != null ? reference.Mass / own.Mass : 1;
            double damage = victim.Damage.TryGetValue(key, out double was) ? was : 0;
            // `through`: what of the arrow's energy got into him, against a war arrow's (ARROW.joules).
            double harm = ByRegion(region, arrowSpec.Lethal.Head, arrowSpec.Lethal.Torso, arrowSpec.Lethal.Limb) * through * scale * (1 + t.Weapons.Gun.HurtShare * damage);
            // The same pool of deadly wounds as a gun's.
            victim.Gunshot = (victim.Gunshot ?? 0) + harm;
            victim.Damage[key] = Js.Min(1, (victim.Damage.TryGetValue(key, out double now) ? now : 0) + harm);
            victim.DamageVersion += 1;
            VesselOpened vessel = ArrowBleed(t, victim, hit, key, through, scale * BleedsBy(t, width));
            victim.Bleed = (victim.Bleed ?? 0) + vessel.Rate;
            if (vessel.What != null) @event.Effects.Add(vessel.What);
            @event.Harm = harm;
            @event.Region = region;
            @event.JsSet("region");
            @event.Pierce = harm * 60;
            // Heard: the wound, as bad as its share of what kills.
            if (CensusGap.Ear(world) && harm > 0) SoundLog.SoundWound(world, victim, "stab", Js.Min(1, harm), hit.Point);
            @event.Effects.Add(intoGap ? region + ": through a gap" : meets.Pierce > 0 ? region + ": through the armour" : region);
            shooter.Stats.Landed += 1;
            if (victim.Weapon != null && victim.Weapon.Held && key.StartsWith(victim.Weapon.Main, StringComparison.Ordinal) && Arms.Blocking(key) && world.Rng.Next() < 0.3) Arms.DropWeapon(world, victim, "disarmed", dir);
            if (victim.Gunshot >= 1 && victim.State != "out") ShotPending.KnockOut(world, victim, @event, region == "head" ? "an arrow through the head" : "shot down by arrows", "killed");
            Felt(false);
        }

        /// <summary>A stage's damp powder (a stage may set `world.stage.damp`), else the world's. (Read only with a stage, as the source does.)</summary>
        private static CfgWorldDamp DampSpec(World world, Fighter fighter) => StageHooks.AskDamp(world, fighter) ?? world.Tables.Config.World.Damp;

        /// <summary>
        /// On a stage, one pull of a gun's trigger: what happens to the charge, or null when the shot is sound: 'click', 'reprime', 'puff', 'hang'.
        /// How often it fails is the stage's own powder (IStage.Damp) where it sets one; else the gun's own, as in any battle: dry (`misfire`), or in
        /// rain (`rules.rain`) with its match and pan wet (`rainMisfire`), unless the stage has him under cover (IStage.Covered). It hangs only on damp powder: the stage's, or a gun's the rain gets at,
        /// and there no oftener than the gun fails in rain. (The source drew every shot of every stage from WORLD.damp, wet or dry: the bad powder of
        /// its made-up lore.) What a failure is, and how long a hung shot smoulders, WORLD.damp's still.
        /// </summary>
        public static string DampShot(World world, Fighter fighter, Weapon weapon, WeaponShot shot)
        {
            CfgWorldDamp own = StageHooks.AskDamp(world, fighter), spec = own ?? world.Tables.Config.World.Damp;
            double? wet = StageHooks.RainedOn(world, fighter) ? shot.RainMisfire : null;
            double misfire = own?.Misfire ?? wet ?? shot.Misfire, hangs = own?.HangFire ?? (wet == null ? 0 : Js.Min(spec.HangFire, wet.Value));
            Rng random = world.Rng;
            if (random.Next() < misfire)
            {
                CfgWorldDampMisfireKinds kinds = spec.MisfireKinds;
                // Object.entries(spec.misfireKinds), in config.js's order: click, puff, reprime.
                double pick = random.Next() * (0 + kinds.Click + kinds.Puff + kinds.Reprime);
                string kind = "puff";
                pick -= kinds.Click;
                if (pick <= 0) kind = "click";
                else
                {
                    pick -= kinds.Puff;
                    if (pick <= 0) kind = "puff";
                    else
                    {
                        pick -= kinds.Reprime;
                        if (pick <= 0) kind = "reprime";
                    }
                }
                if (kind == "click") world.Events.Add(new SimEvent { Time = world.Time, Kind = "misfire", Fighter = fighter.Id, Effects = new List<string> { "the match drops and nothing happens" } });
                if (kind == "reprime")
                {
                    weapon.Loaded = false;
                    weapon.Reloaded = Js.Max(0, shot.ReloadSeconds - spec.PrimeSeconds);
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "misfire", Fighter = fighter.Id, Effects = new List<string> { "the pan is fouled and must be primed again" } });
                }
                return kind;
            }
            return random.Next() < hangs ? "hang" : null;
        }

        /// <summary>A shot that hung fire, going off now (if the man still holds the gun; else it spends itself on the floor).</summary>
        private static void GoOffHanging(World world, Fighter fighter)
        {
            List<HangFire> list = world.HangFires;
            for (int index = list.Count - 1; index >= 0; index -= 1)
            {
                HangFire entry = list[index];
                if (entry.Fighter != fighter.Id || world.Time < entry.At) continue;
                list.RemoveAt(index);
                // (A pistol of the belt is let fall a moment after its trigger is pulled, hung or not: BeltPistolFns.)
                bool held = entry.Weapon.Held && (entry.Weapon.Spec.Belt != true || fighter.Pistolling?.Dropped == false);
                if (fighter.State != "out" && held) Fire(world, fighter, entry.Weapon, entry.AimedAt, entry.AimedId, true);
            }
        }

        /// <summary>
        /// Reloading a fired gun (a matchlock): only while he means to (`reloading`), standing, and not in the middle of a move; stopped, the
        /// work done so far is kept. Done, the gun is loaded. (physics.js updateTimers calls it: C7.3a.)
        /// </summary>
        public static void Reload(World world, Fighter fighter, double dt)
        {
            if (world.HangFires != null && world.HangFires.Count > 0) GoOffHanging(world, fighter);
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || weapon.Spec.Shot == null || weapon.Loaded) return;
            if (fighter.Reloading != true || fighter.State != "up" || fighter.Punch != null) return;
            // Nothing left to load (ammoLeft): it is spent.
            if (AmmoLeft(fighter, weapon) <= 0)
            {
                weapon.Spent = true;
                fighter.Reloading = false;
                return;
            }
            // Loading takes both hands and a standing man: walking on, it waits.
            if (HypotOf(fighter.RootVelocity ?? new double[] { 0, 0 }) > world.Tables.Config.World.ReloadMaxSpeed) return;
            weapon.Reloaded = weapon.Reloaded + dt;
            // (A crossbow's, by his strength at the spanning: handling.js crossbowSpan.)
            if (weapon.Reloaded < (weapon.Handling?.ReloadSeconds ?? weapon.Spec.Shot.ReloadSeconds)) return;
            weapon.Loaded = true;
            weapon.Charges = Js.Min(weapon.Spec.Shot.Rounds ?? weapon.Spec.Shot.Barrels ?? 1, AmmoLeft(fighter, weapon));
            fighter.Reloading = false;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "reloaded", Fighter = fighter.Id, Effects = new List<string>() });
        }

        /// <summary>Fired out: a style that fights on with the empty gun (`emptyStyle`) takes it up as a club.</summary>
        public static void Emptied(World world, Fighter fighter)
        {
            string next = StyleOf(world, fighter.Style)?.EmptyStyle;
            if (string.IsNullOrEmpty(next)) return;
            fighter.Weapon.Spent = true;
            fighter.Style = next;
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.Weapon.Kind, Effects = new List<string> { "swings the empty gun as a club" } });
        }

        /// <summary>Where a shot is laid from as he sights along it: his gun shoulder, raised to the cheek (LONG_GUN). `weapon` null: his weapon.</summary>
        public static double[] SightFrom(Tables t, Fighter fighter, Weapon weapon = null)
        {
            weapon = weapon ?? fighter.Weapon;
            string side = weapon?.Main ?? "r";
            return V3.Add(ShotPending.Point(fighter.X, Shoulder(side)), new[] { 0, t.Shot.LongGun.CheekRise * fighter.Body.Lengths.UpperArm, 0 });
        }

        /// <summary>
        /// The comrade whose body is in a shot's lane from `lineFrom` toward `to` (and FIRE_LANE.beyond past it when `beyond`), the nearest along
        /// it, with `side` the way he stands off the line, or null when the lane is clear. `flown` (m): the way the missile has come before
        /// `lineFrom`; `after` (s): how long it takes to get there, each comrade weighed where his way over the ground will have taken him.
        /// </summary>
        public static LaneComrade ComradeInLane(World world, Fighter fighter, double[] lineFrom, double[] to, double spread, bool beyond = false, double flown = 0, double after = 0)
        {
            ShotTables shot = world.Tables.Shot;
            FireLaneTable lane = shot.FireLane;
            // (The lane's vectors are slots of the world's pool: it gives back a comrade and two numbers.)
            V3Pool pool = world.Engine.Physics.Vec;
            int mark = pool.Mark();
            double[] line = pool.Sub(to, lineFrom);
            double reach = V3.Length(line);
            if (reach < 1e-6) { pool.Release(mark); return null; }
            double[] along = pool.Scale(line, 1 / reach);
            double length = reach + (beyond ? lane.Beyond : 0);
            double Room(double distance) => lane.Sway + lane.Deviations * spread * Js.Max(0, distance + flown);
            LaneComrade best = null;
            for (int index = 0; index < world.Fighters.Count; index += 1)
            {
                Fighter mate = world.Fighters[index];
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out") continue;
                // Where he will be when it gets there (`after` s, on his way over the ground now): the lane taken back by as much against him.
                // (The test below is V3's own arithmetic term by term, in numbers: no array is made for a man the lane misses.)
                double fromX = lineFrom[0], fromY = lineFrom[1], fromZ = lineFrom[2];
                if (after > 0)
                {
                    OverGroundNumbers(mate, out double groundX, out double groundY, out double groundZ);
                    fromX = lineFrom[0] - groundX * after;
                    fromY = lineFrom[1] - groundY * after;
                    fromZ = lineFrom[2] - groundZ * after;
                }
                double hipsX = mate.X[P.Pelvis * 3], hipsY = mate.X[P.Pelvis * 3 + 1], hipsZ = mate.X[P.Pelvis * 3 + 2];
                double s = Js.Max(0, Js.Min(length, (hipsX - fromX) * along[0] + (hipsY - fromY) * along[1] + (hipsZ - fromZ) * along[2]));
                double offX = hipsX - (fromX + along[0] * s), offY = hipsY - (fromY + along[1] * s), offZ = hipsZ - (fromZ + along[2] * s);
                if (JsMath.Sqrt(offX * offX + offY * offY + offZ * offZ) > shot.FarOffLine + Room(length)) continue;
                int inner = pool.Mark();
                double[] from = after > 0 ? pool.Of(fromX, fromY, fromZ) : lineFrom;
                double[] end = pool.Add(from, pool.Scale(along, length));
                double nearest = double.PositiveInfinity;
                List<CapsuleCacheList> parts = Capsules.Of(world.Tables, mate);
                for (int c = 0; c < parts.Count; c += 1)
                {
                    CapsuleCacheList capsule = parts[c];
                    int part = pool.Mark();
                    Capsules.CapsuleEnds(pool, mate, capsule, out double[] endA, out double[] endB);
                    Closest meet = Contacts.ClosestBetweenInto(world.Engine.Physics.LookClosest, from, end, endA, endB);
                    pool.Release(part);
                    double at = meet.S * length;
                    if (at <= 0) continue;
                    double apart = V3.Length(pool.Sub(meet.OnFirst, meet.OnSecond));
                    pool.Release(part);
                    if (apart < capsule.Radius + Room(at)) nearest = Js.Min(nearest, at);
                }
                if (mate.Shield != null)
                {
                    ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, mate, pool);
                    double at = V3.Dot(pool.Sub(disc.Centre, from), along);
                    if (at > 0 && at < length && V3.Length(pool.Sub(disc.Centre, pool.Add(from, pool.Scale(along, at)))) < U(disc.Radius) + Room(at)) nearest = Js.Min(nearest, at);
                }
                if (nearest < (best?.Along ?? double.PositiveInfinity))
                {
                    double across = (hipsX - from[0]) * -along[2] + (hipsZ - from[2]) * along[0];
                    best = new LaneComrade { Fighter = mate, Along = nearest, Side = across >= 0 ? 1 : -1 };
                }
                pool.Release(inner);
            }
            pool.Release(mark);
            return best;
        }

        /// <summary>
        /// Whether the first man on the line the shot would take (through the sights to the mark, as fire() aims it, less its random error),
        /// or near it, is on his own side. `weapon` null: his weapon; `aimedAt` null: his punch's aim.
        /// </summary>
        public static bool ComradeInLine(World world, Fighter fighter, Weapon weapon = null, double[] aimedAt = null)
        {
            Tables t = world.Tables;
            GunTable gun = t.Weapons.Gun;
            weapon = weapon ?? fighter.Weapon;
            double[] muzzleAt = weapon.Spec.Muzzle ?? gun.Muzzle;
            double[] from = V3.Add(ShotPending.Point(fighter.X, Hand(weapon.Main)), V3.Scale(weapon.Dir, muzzleAt[0]));
            double[] mark = aimedAt ?? (fighter.Punch?.Aim != null ? ShotPending.ToWorld(fighter, fighter.Punch.Aim) : V3.Add(from, weapon.Dir));
            Projectile projectile = TableProjectile(world, weapon.Spec.Shot);
            // Laid as fire() lays it: held over for the drop at the distance he judges (without the judgement's chance error).
            double[] dir = Weapons.SlerpDir(HeldOver(t, V3.Normalize(V3.Sub(mark, from)), projectile, V3.Length(V3.Sub(mark, from)) * Ballistics.JudgedShare(t.Ballistics, fighter.Body.Skill ?? 0.5)), weapon.Dir, gun.BarrelShare);
            // The gun itself, cheek (or shoulder) to muzzle, past the head of the man before him.
            if (ComradeInLane(world, fighter, SightFrom(t, fighter, weapon), from, 0) != null) return true;
            // The first man on the ball's whole flight (ballistics.js traceFlight), wherever it comes down.
            PathHit hit = null;
            List<FlightChord> chords = GunFlight(world, projectile, from, dir);
            for (int index = 0; index < chords.Count; index += 1)
            {
                hit = FirstHit(world, fighter, chords[index].From, chords[index].To);
                if (hit != null) break;
            }
            if (hit != null && hit.Fighter.Corner == fighter.Corner && hit.Fighter.State != "out") return true;
            // The ball wanders: a comrade's body close beside its path, short of the mark and FIRE_LANE.beyond past it, is at risk too.
            double reach = hit != null ? V3.Length(V3.Sub(hit.Point, from)) : V3.Length(V3.Sub(mark, from)) + t.Shot.FireLane.Beyond;
            return ComradeInLane(world, fighter, from, V3.Add(from, V3.Scale(dir, reach + 0.5)), weapon.Spec.Shot != null ? weapon.Spec.Shot.Spread : gun.Spread) != null;
        }

        /// <summary>
        /// `shot?.projectile ?? GUN.projectile` as ballistics flies it: one ballistics Projectile for each table projectile, kept in
        /// world.Memo.Shot by the table object (the source's WeakMaps key their drag shape and range table by that object).
        /// </summary>
        public static Projectile TableProjectile(World world, WeaponShot shot) => TableProjectile(world.Tables, world.Memo.Shot, shot);

        /// <summary>TableProjectile by the tables and the memo.</summary>
        public static Projectile TableProjectile(Tables t, ShotMemo memo, WeaponShot shot)
        {
            WeaponShotProjectile own = shot?.Projectile;
            object key = own != null ? (object)own : t.Weapons.Gun.Projectile;
            if (memo.Flights.TryGetValue(key, out Projectile made)) return made;
            if (own != null) made = new Projectile { Kg = own.Kg, Velocity = own.Velocity, Curve = own.Curve, Bc = own.Bc, Calibre = own.Calibre };
            else
            {
                GunProjectile gun = t.Weapons.Gun.Projectile;
                made = new Projectile { Kg = gun.Kg, Velocity = gun.Velocity, Curve = gun.Curve, Bc = gun.Bc, Calibre = gun.Calibre };
            }
            memo.Flights[key] = made;
            return made;
        }

        /// <summary>The line `sighted` (unit) raised by the holdover (ballistics.js) for the drop of `projectile` over `distance` m.</summary>
        public static double[] HeldOver(Tables t, double[] sighted, Projectile projectile, double distance)
        {
            double[] up = V3.Sub(new double[] { 0, 1, 0 }, V3.Scale(sighted, sighted[1]));
            double length = V3.Length(up);
            if (length < 1e-6) return sighted;
            return V3.Normalize(V3.Add(sighted, V3.Scale(up, JsMath.Tan(Ballistics.Holdover(t.Ballistics, projectile, distance)) / length)));
        }

        /// <summary>
        /// A round's flight from the muzzle `from` along `dir` at its muzzle velocity (ballistics.js traceFlight): its chords, to where it comes
        /// down on the ground, leaves the field (BALLISTICS.cutoff.beyond past its edge) or is spent.
        /// </summary>
        public static List<FlightChord> GunFlight(World world, Projectile projectile, double[] from, double[] dir) => GunFlight(world.Tables, world.Arena, projectile, from, dir);

        /// <summary>GunFlight over an arena (`{ arena }` of the source's world; null: no bounds).</summary>
        public static List<FlightChord> GunFlight(Tables t, Arena arena, Projectile projectile, double[] from, double[] dir)
        {
            double beyond = t.Ballistics.CutoffBeyond;
            FlightBox within = arena != null && arena.HalfX != 0 && !double.IsNaN(arena.HalfX) ? new FlightBox { HalfX = arena.HalfX + beyond, HalfZ = arena.HalfZ + beyond } : null;
            return Ballistics.TraceFlight(t.Ballistics, projectile, from, V3.Scale(dir, projectile.Velocity), 0, within);
        }

        /// <summary>
        /// Fire: a round down the barrel's line as it is, give or take the aim's error. The gun in hand on its shot's mark, or another
        /// (`weapon`: a second forearm gun) at a world point (`aimedAt`) on a man (`aimedId`). `delayed`: a shot that hung fire, going off now.
        /// </summary>
        public static void Fire(World world, Fighter fighter, Weapon weapon = null, double[] aimedAt = null, double? aimedId = null, bool delayed = false)
        {
            Tables t = world.Tables;
            GunTable gun = t.Weapons.Gun;
            Punch punch = fighter.Punch;
            weapon = weapon ?? fighter.Weapon;
            bool own = weapon == fighter.Weapon;
            if (own && punch != null) punch.Fired = true;
            if (weapon == null || !weapon.Held || weapon.Spec.Ranged != true) return;
            if (weapon.Spec.Bow == true)
            {
                Loose(world, fighter);
                return;
            }
            // A gun with a charge to load (a matchlock) fires only loaded, and once.
            WeaponShot shot = weapon.Spec.Shot;
            Rng random = world.Rng;
            if (shot != null && !delayed)
            {
                if (!weapon.Loaded) return;
                // A comrade on the line: he holds the shot (and keeps the charge).
                if (ComradeInLine(world, fighter, weapon, aimedAt)) return;
                // Level mode, bad powder: the shot may only click or fail to prime, which spends nothing or little (dampShot).
                string damp = world.Stage != null && shot.Bolt != true ? DampShot(world, fighter, weapon, shot) : null;
                if (damp == "click" || damp == "reprime") return;
                // Several barrels (the three-eyed gun) or a magazine (`rounds`): each shot in turn, empty after the last.
                weapon.Charges = (weapon.Charges ?? shot.Rounds ?? shot.Barrels ?? 1) - 1;
                // And one fewer of all he carries (ammoLeft): the last spent, the weapon is (unless more is brought up to the line).
                if (own) SpendMissile(world, fighter, weapon);
                weapon.Charges = Js.Min(weapon.Charges.Value, AmmoLeft(fighter, weapon));
                weapon.Loaded = weapon.Charges > 0;
                weapon.Reloaded = 0;
                // (A gun reloaded in the fight with a point to fall back on, `keepsLoading`: the spear-gun, loaded again, not emptied for good.)
                if (!weapon.Loaded && own && weapon.Spec.KeepsLoading != true) Emptied(world, fighter);
                if (damp == "puff")
                {
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "misfire", Fighter = fighter.Id, Effects = new List<string> { "a puff of smoke from the pan, and no shot" } });
                    return;
                }
                if (damp == "hang")
                {
                    CfgWorldDamp spec = DampSpec(world, fighter);
                    double at = world.Time + spec.HangMin + random.Next() * (spec.HangMax - spec.HangMin);
                    if (world.HangFires == null) world.HangFires = new List<HangFire>();
                    world.HangFires.Add(new HangFire { Fighter = fighter.Id, Weapon = weapon, AimedAt = aimedAt, AimedId = aimedId, At = at });
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "hangfire", Fighter = fighter.Id, Effects = new List<string> { "the charge smoulders and does not go" } });
                    return;
                }
                // In rain (a level's `rules.rain`), a gun's wet powder: its own `rainMisfire`.
                if (world.Stage == null && random.Next() < (world.Rules?.Rain == true ? shot.RainMisfire ?? shot.Misfire : shot.Misfire))
                {
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "misfire", Fighter = fighter.Id, Effects = new List<string> { "flash in the pan" } });
                    return;
                }
            }
            // A crossbow looses its bolt; a flamethrower opens its valve a moment longer (flame.js).
            if (shot?.Bolt == true)
            {
                Loose(world, fighter, shot);
                // Thrown (a pilum): it is gone from his hand with the throw, and he draws what comes next (physics.js rearm: the gladius).
                if (shot.Thrown == true && own)
                {
                    weapon.Held = false;
                    fighter.Weapon = null;
                    fighter.JsSet("weapon");
                    Arms.Rearm(world, fighter, weapon);
                }
                return;
            }
            if (shot?.Flame == true)
            {
                Flame.FlamePulse(world, fighter, weapon);
                return;
            }
            // Heard: the powder going off, over the whole field.
            if (CensusGap.Ear(world)) ShotSound(world, ShotPending.Point(fighter.X, Hand(weapon.Main)), "matchlock", weapon.Kind, fighter.Id);
            // (And the horses near it start at it: physics/mounted.js startleHorses.)
            Mounted.StartleHorses(world, ShotPending.Point(fighter.X, Hand(weapon.Main)), 1, fighter);
            int handIndex = Hand(weapon.Main);
            double[] barrel = weapon.Dir;
            double[] up = V3.Normalize(V3.Sub(new double[] { 0, 1, 0 }, V3.Scale(barrel, barrel[1])));
            double[] across = V3.Normalize(V3.Cross(barrel, up));
            double[] muzzleAt = weapon.Spec.Muzzle ?? gun.Muzzle;
            double[] muzzle = V3.Add(V3.Add(ShotPending.Point(fighter.X, handIndex), V3.Scale(barrel, muzzleAt[0])), V3.Scale(up, muzzleAt[1]));
            double moving = HypotOf(fighter.RootVelocity ?? new double[] { 0, 0 });
            // The hand still moving from the last kick throws the shot. A long gun is braced in the shoulder: only its motion against the shoulder throws it.
            double[] handVelocity = ShotPending.Point(fighter.V, handIndex);
            // (A turret's own motion is in its barrel's line itself: its sight is on the gun, the round goes where the barrel lies.)
            bool turret = weapon.Spec.Turret != null && CensusGap.Turret(weapon);
            double shaking = turret ? 0 : V3.Length(weapon.Spec.LongGun == true ? V3.Sub(handVelocity, ShotPending.Point(fighter.V, Shoulder(weapon.Main))) : handVelocity);
            // A strong man holds a gun steady; a weak one shakes.
            double strength = fighter.Body.StrikeForce[handIndex];
            CfgWorldRecoil recoil = t.Config.World.Recoil;
            double steadiness = Js.Min(recoil.Shakiest, Js.Max(recoil.Steadiest, JsMath.Sqrt(recoil.Reference / Js.Max(1, strength))));
            StyleSpec style = StyleOf(world, fighter.Style);
            double spread = ((shot != null ? shot.Spread : gun.Spread) + (shot?.MovingSpread ?? gun.MovingSpread) * moving + gun.Unsettled * shaking) * steadiness * (fighter.Stagger > 0 ? gun.ReelingSpread : 1)
                * (Js.Or(style?.AimJitter, 0) != 0 ? 2 : 1) * SkillSpread(t, fighter) * Suppression.UnderFireSpread(world, fighter);
            double Gauss() => JsMath.Sqrt(-2 * JsMath.Log(1 - random.Next() * 0.999999)) * JsMath.Cos(2 * Math.PI * random.Next());
            // Aimed through the sights at the mark: off by the aim's error, and by part of however far the barrel itself is off that line.
            double[] mark = aimedAt ?? (punch?.Aim != null ? ShotPending.ToWorld(fighter, punch.Aim) : V3.Add(muzzle, barrel));
            // Held over the mark for the drop at the distance he judges it (ballistics.js holdover, judgedShare).
            Projectile projectile = TableProjectile(world, shot);
            double[] sighted = HeldOver(t, V3.Normalize(V3.Sub(mark, muzzle)), projectile, V3.Length(V3.Sub(mark, muzzle)) * Ballistics.JudgedShare(t.Ballistics, fighter.Body.Skill ?? 0.5, Gauss()));
            double[] aimed = turret ? barrel : Weapons.SlerpDir(sighted, barrel, gun.BarrelShare);
            double[] dir = V3.Normalize(V3.Add(aimed, V3.Add(V3.Scale(up, Gauss() * spread), V3.Scale(across, Gauss() * spread))));
            // A shotgun's pellets (`pellets`) open out round the aimed line (`pellet` rad); anything else is one round.
            for (double pellet = 0; pellet < (shot?.Pellets ?? 1); pellet += 1)
            {
                double[] flight = Js.Or(shot?.Pellets, 0) != 0 ? V3.Normalize(V3.Add(dir, V3.Add(V3.Scale(up, Gauss() * U(shot.Pellet)), V3.Scale(across, Gauss() * U(shot.Pellet))))) : dir;
                GunRound(world, fighter, weapon, shot, projectile, muzzle, flight, aimedId ?? punch?.Target);
            }
            // A turret's kick climbs its muzzle on the cradle and goes on through its mount into the robot (physics/mounted.js turretRecoil).
            if (turret)
            {
                Mounted.TurretRecoil(world, fighter, weapon, shot?.Recoil ?? gun.Recoil);
                return;
            }
            // The gun kicks up and back in the hand: into both hands, the arms and the shoulders; a long gun's stock into the shoulder and the cheek.
            bool supported = weapon.Spec.Mounted != true && (fighter.AimAt.HasValue || weapon.Spec.LongGun == true);
            double kick = shot?.Recoil ?? gun.Recoil;
            var shares = new List<double[]> { new double[] { handIndex, 1 }, new double[] { Elbow(weapon.Main), 0.5 } };
            if (weapon.Spec.LongGun == true)
            {
                shares.Add(new double[] { Shoulder(weapon.Main), 0.9 });
                shares.Add(new double[] { P.Neck, 0.4 });
                shares.Add(new double[] { P.Head, 0.25 });
            }
            else shares.Add(new double[] { Shoulder(weapon.Main), 0.25 });
            if (supported)
            {
                shares.Add(new double[] { Hand(weapon.Off), 0.6 });
                shares.Add(new double[] { Elbow(weapon.Off), 0.3 });
            }
            world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = shares, Direction = V3.Normalize(V3.Add(V3.Scale(barrel, -1), V3.Scale(up, weapon.Spec.LongGun == true ? 0.35 : 0.8))), ImpulseValue = kick });
            // More kick than the arm can take: it snaps at the elbow.
            double peak = kick / (shot?.RecoilSeconds ?? (weapon.Spec.LongGun == true ? recoil.LongGunSeconds : recoil.Seconds));
            double beyond = peak / (recoil.SnapOver * strength) - 1;
            if (beyond > 0 && world.Rng.Next() < beyond * recoil.SnapRise && !fighter.Broken.Contains(weapon.Main + "Elbow"))
            {
                Solver.BreakJoint(world, fighter, weapon.Main + "Elbow");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "recoil", Fighter = fighter.Id, Effects = new List<string> { "the recoil snapped his arm" } });
            }
            // A long gun kicks the whole man back through the shoulder: a light body takes more speed from the same kick, and past `rockedOver` it reels.
            double rocking = kick / U(fighter.Body.MassKg);
            if (weapon.Spec.LongGun == true && rocking > recoil.RockedOver)
            {
                var @event = new SimEvent { Time = world.Time, Kind = "recoil", Fighter = fighter.Id, Effects = new List<string> { "rocked back by the kick" } };
                world.Events.Add(@event);
                Knocks.Stagger(world, fighter, t.Config.World.Stagger.StartAt + recoil.Rocked * (rocking / recoil.RockedOver), @event, true);
                // What his weight could not soak up wrenches at his hands: shot after shot, he loses the gun.
                Arms.StrainGrip(world, fighter, kick * (rocking / recoil.RockedOver - 1));
            }
        }

        /// <summary>
        /// One round (or one pellet) on its way from `muzzle` along `flight` (unit): its flight traced (gunFlight), and on each chord of it the
        /// first thing it meets, a man, a horse or a screen of the works, nearest first, by the energy it still has there.
        /// </summary>
        private static void GunRound(World world, Fighter fighter, Weapon weapon, WeaponShot shot, Projectile projectile, double[] muzzle, double[] flight, double? aimedAt)
        {
            Tables t = world.Tables;
            GunTable gun = t.Weapons.Gun;
            double energy = (shot?.Energy ?? gun.Energy) / (shot?.Pellets ?? 1);
            RangeRow atWound = Ballistics.AtRange(t.Ballistics, projectile, gun.WoundAt);
            double woundAt = JsMath.Pow(atWound?.Speed ?? projectile.Velocity, 2) / JsMath.Pow(projectile.Velocity, 2);
            void ShotEvent(double[] to, JsValue target, double[] at, string effect) => world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "shot", Attacker = fighter.Id, Weapon = weapon.Kind, AimedAt = aimedAt, From = JsValue.OfObject(muzzle), Normal = V3.Scale(flight, -1), Harm = 0,
                To = to, Target = target, Point = at, Effects = new List<string> { effect },
            });
            // The share of its muzzle energy a screen it has come through left it.
            double screened = 1;
            double[] end = muzzle;
            // The men it went close by on its way, short of where it stopped (the near misses, felt at its end): each chord's kept where they are
            // before what stopped it there.
            var passed = new OrderedMap<double, NearPass>();
            var chordPassing = new OrderedMap<double, NearPass>();
            FlightChord chord = null;
            // The share of its muzzle energy it has `s` of the way along this chord (its speed there, squared).
            double Kept(double s) => JsMath.Pow((chord.Speeds[0] + (chord.Speeds[1] - chord.Speeds[0]) * s) / projectile.Velocity, 2) * screened;
            void PassBy(double stopS, Fighter hitMan)
            {
                foreach (KeyValuePair<double, NearPass> entry in chordPassing) // js-for-of: chordPassing.values()
                {
                    NearPass pass = entry.Value;
                    if (pass.S >= stopS || pass.Fighter == hitMan) continue;
                    if (passed.TryGetValue(pass.Fighter.Id, out NearPass before) && before.Miss <= pass.Miss) continue;
                    double speed = chord.Speeds[0] + (chord.Speeds[1] - chord.Speeds[0]) * pass.S;
                    passed[pass.Fighter.Id] = pass.With(speed, energy * Kept(pass.S));
                }
                chordPassing.Clear();
            }
            void Felt()
            {
                if (passed.Count > 0) Suppression.FeelPasses(world, fighter, passed);
            }
            List<FlightChord> chords = GunFlight(world, projectile, muzzle, flight);
            for (int index = 0; index < chords.Count; index += 1)
            {
                chord = chords[index];
                end = chord.To;
                PathHit manHit = FirstHit(world, fighter, chord.From, chord.To, t.Shot.NearMiss.On ? chordPassing : null);
                // A horse nearer on the ball's line than any man takes it.
                HorseHit horseHit = HorseOnPath(world, fighter, chord.From, chord.To);
                // A screen of the works before either (physics/cover.js): the ball stops in it, or comes out with what it did not take.
                ScreenHit screen = CoverFns.ScreenOnPath(world, chord.From, chord.To, CoverFns.MissileOf(t, weapon.Spec, energy * Kept(0)));
                if (screen != null && (manHit == null || screen.S < manHit.S) && (horseHit == null || screen.S < horseHit.S))
                {
                    if (screen.Stops)
                    {
                        PassBy(screen.S, null);
                        Felt();
                        ShotEvent(screen.Point, JsValue.Of("works"), screen.Point, "into the wall");
                        world.Screened += 1;
                        return;
                    }
                    double before = energy * Kept(screen.S);
                    if (screen.Left < before) screened *= screen.Left / before;
                }
                if (horseHit != null && (manHit == null || horseHit.S < manHit.S))
                {
                    PassBy(horseHit.S, null);
                    Felt();
                    ShotEvent(horseHit.Point, JsValue.Of("horse"), horseHit.Point, "into a horse");
                    MissileInHorse(world, fighter, horseHit, flight, energy * Kept(horseHit.S), false, shot?.LimbBreak ?? 0);
                    return;
                }
                PassBy(manHit != null ? manHit.S : 1, manHit?.Fighter);
                if (manHit == null) continue;
                Felt();
                double share = Js.Min(1, Kept(manHit.S));
                var @event = new SimEvent
                {
                    Time = world.Time, Kind = "shot", Attacker = fighter.Id, Defender = manHit.Fighter.Id, Weapon = weapon.Kind, AimedAt = aimedAt, From = JsValue.OfObject(muzzle), To = manHit.Point,
                    Target = JsValue.Of(manHit.Target), Point = manHit.Point, Normal = V3.Scale(flight, -1), Harm = 0, Effects = new List<string>(), Energy = energy * share,
                };
                // (ranged.js:1270's literal, its keys in its order; the keys bulletHit adds (Object.assign, :1293) log themselves: A5a-null-2b.)
                @event.JsKeysFrom("time", "kind", "attacker", "defender", "weapon", "aimedAt", "from", "to", "target", "point", "normal", "harm", "effects", "energy");
                world.Events.Add(@event);
                if (manHit.Target == "shield")
                {
                    @event.Effects.Add("stopped by the shield");
                    Suppression.FeelHit(world, manHit.Fighter, energy * share, (shot?.Impulse ?? gun.Impulse) * JsMath.Sqrt(share), true, "l", @event);
                }
                else BulletHit(world, fighter, manHit, flight, @event, shot != null ? SpentShot.Of(t, shot, share, share / woundAt) : null, share / woundAt);
                return;
            }
            Felt();
            ShotEvent(end, JsValue.Null, end, "missed");
        }

        /// <summary>
        /// A round in a body part: its harm (by region, through armour, scaled to the part's weight and how hurt it already is) towards what
        /// kills; it bleeds; to the head or body it staggers him at once; enough and he dies. `shot`: a spent shot (spentShot, or a grenade's
        /// fragment, throwable.js); null: a pistol round of GUN's figures, `share` of them.
        /// </summary>
        public static void BulletHit(World world, Fighter shooter, PathHit hit, double[] dir, SimEvent @event, SpentShot shot = null, double share = 1)
        {
            Tables t = world.Tables;
            GunTable gun = t.Weapons.Gun;
            Fighter victim = hit.Fighter;
            // (Shot at: his side is under fire, ai.js.)
            victim.UnderFireAt = world.Time;
            if (world.UnderFire == null)
            {
                world.UnderFire = new OrderedMap<string, double>(true);
            }
            world.UnderFire[victim.Corner] = world.Time;
            string key = hit.Capsule.Key;
            string region = hit.Throat ? "head" : Weapons.BulletRegion(key);
            // (His kit as worn: its set's proof where the set has its own, outfitsets.js.)
            OutfitWorn outfit = Outfits.OutfitOf(t, world.Memo, ShotPending.OutfitInputs(victim.Body.Inputs));
            string kind = outfit.Kind;
            OutfitSpec worn = outfit.Spec;
            // What it does to him wounding or not: his flinch from its energy, his guard knocked out of line if it took him on a guarding arm.
            void Felt() => Suppression.FeelHit(world, victim, shot != null ? shot.Energy : gun.Energy * share, shot?.Impulse ?? gun.Impulse * JsMath.Sqrt(Js.Min(1, share)), false, Arms.Blocking(key) ? key.Substring(0, 1) : null, @event);
            // Armour stops its share of a pistol round; of a heavier ball, only as much as it is proof against. The throat only under a gorget.
            OutfitProtectionBullet bullet = victim.Body.Gear.Protection.Bullet;
            GapsView gaps = hit.Throat ? ShotPending.GapsOf(t, victim.Body.Gear) : null;
            double covered = hit.Throat ? (gaps.Closed != null && Array.IndexOf(gaps.Closed, "neck") >= 0 ? (bullet != null ? bullet.Torso : 0) : 0) : (bullet != null ? ByRegion(region, bullet.Head, bullet.Torso, bullet.Limb) : 0);
            // (The throat under a gorget as the trunk: proved with the breast.)
            double? rating = Weapons.BulletRatingAt(t, worn, hit.Throat ? "torso" : region);
            double armour = covered * (shot != null ? Weapons.BulletProof(t, rating, shot.Energy) : 1);
            bool plated = t.Outfits.Outfits[kind].Plated == true;
            // Plate proof against the ball is not gone through: the ball dents it, staggers him, and on the helmet stuns him (GUN.plateKnock).
            if (shot != null && covered > 0 && plated && rating != null && rating.Value >= shot.Energy)
            {
                @event.Harm = 0;
                @event.Armour = 1;
                @event.Region = region;
                @event.JsSet("region");
                @event.Plate = kind;
                @event.JsSet("plate"); // (ranged.js:1318 Object.assign: region and plate added whatever they hold)
                @event.Effects.Add(region + ": the ball dents the plate");
                shooter.Stats.Landed += 1;
                world.PendingImpulses.Add(new Impulse { Fighter = victim, Shares = new List<double[]> { new[] { hit.Capsule.A, 0.5 }, new[] { hit.Capsule.B, 0.5 } }, Direction = dir, ImpulseValue = shot.Impulse ?? gun.Impulse });
                if (region == "head") victim.Stun = Js.Max(victim.Stun, gun.PlateKnock.Stun * shot.Energy / gun.Energy);
                Knocks.Stagger(world, victim, t.Config.World.Stagger.StartAt + gun.PlateKnock.Stagger * shot.Energy / gun.Energy, @event, true);
                Felt();
                return;
            }
            Segment own = victim.Body.Segments.TryGetValue(key, out Segment ownSegment) ? ownSegment : null;
            Segment reference = BulletReference(world).TryGetValue(key, out Segment referenceSegment) ? referenceSegment : null;
            double scale = own != null && reference != null ? reference.Mass / own.Mass : 1;
            double hurt = 1 + gun.HurtShare * (victim.Damage.TryGetValue(key, out double was) ? was : 0);
            // (`share`: of a pistol round's own figures, GUN's, the share of them it carries when it strikes; a `shot` comes scaled already.)
            double spent = shot != null ? 1 : share;
            double lethal = shot != null ? ByRegion(region, shot.Lethal) : ByRegion(region, gun.Lethal.Head, gun.Lethal.Torso, gun.Lethal.Limb);
            double harm = lethal * spent * (1 - armour) * scale * hurt;
            victim.Gunshot = (victim.Gunshot ?? 0) + harm;
            victim.Damage[key] = Js.Min(1, (victim.Damage.TryGetValue(key, out double now) ? now : 0) + harm);
            victim.DamageVersion += 1;
            double bleed = shot != null ? ByRegion(region, shot.Bleed) : ByRegion(region, gun.Bleed.Head, gun.Bleed.Torso, gun.Bleed.Limb);
            victim.Bleed = (victim.Bleed ?? 0) + bleed * spent * (1 - armour) * scale;
            // Hard armour over the part takes the round on its surface: no wound to see. A heavy ball mostly goes through.
            @event.Harm = harm;
            @event.Armour = armour;
            @event.Region = region;
            @event.JsSet("region");
            @event.Plate = armour > 0 && plated && (shot == null || armour >= gun.PlatedHolds) ? kind : null;
            @event.JsSet("plate"); // (ranged.js:1341 Object.assign: `plate: ... : null`, a key holding null where no plate held: the setter logs a plate, not the null)
            @event.Effects.Add(armour > 0 ? region + ": armour took " + Js.NumberToString(Js.Round(armour * 100)) + "%" : region);
            // Heard: the round's wound, as bad as its share of what kills.
            if (CensusGap.Ear(world) && harm > 0) SoundLog.SoundWound(world, victim, "stab", Js.Min(1, harm), hit.Point);
            shooter.Stats.Landed += 1;
            world.PendingImpulses.Add(new Impulse { Fighter = victim, Shares = new List<double[]> { new[] { hit.Capsule.A, 0.5 }, new[] { hit.Capsule.B, 0.5 } }, Direction = dir, ImpulseValue = shot?.Impulse ?? gun.Impulse * JsMath.Sqrt(Js.Min(1, spent)) });
            // A heavy ball in an arm or a leg shatters the bone, most of the time.
            string joint = region == "limb" ? ShotTables.BulletJoint(key.Substring(1)) : null;
            if (shot != null && joint != null && victim.State != "out" && !victim.Broken.Contains(key.Substring(0, 1) + joint) && world.Rng.Next() < shot.LimbBreak * (1 - armour))
            {
                Solver.BreakJoint(world, victim, key.Substring(0, 1) + joint);
                @event.Effects.Add("the bone shattered");
            }
            // A round through the gun arm takes the gun with it.
            if (victim.Weapon != null && victim.Weapon.Held && key.StartsWith(victim.Weapon.Main, StringComparison.Ordinal) && Arms.Blocking(key)) Arms.DropWeapon(world, victim, "disarmed", dir);
            if (victim.Gunshot >= 1 && victim.State != "out")
            {
                // (A grenade's fragment says so: `killedBy`, physics/throwable.js.)
                ShotPending.KnockOut(world, victim, @event, shot?.KilledBy ?? (region == "head" ? "shot through the head" : "shot dead"), "killed");
                return;
            }
            if (region != "limb") Knocks.Stagger(world, victim, t.Config.World.Stagger.StartAt + harm * 1.6, @event, true);
            Felt();
        }

        /// <summary>ranged.js:1140 soundEvent(world, 'shot', { at, kind: 'matchlock', weapon: weapon.kind, who }), under `world.ear` only (SoundLog.SoundEvent).</summary>
        private static void ShotSound(World world, double[] at, string kind, string weapon, double who) =>
            SoundLog.SoundEvent(world, "shot", at, SoundLog.Data(new Sound { Kind = kind, Weapon = weapon, Who = who }, "at", "kind", "weapon", "who"));
    }

    /// <summary>firstHit's result: `{ fighter, target: 'shield', s, point }` or `{ fighter, capsule, target, throat, s, point, offAxis, along }`.</summary>
    public sealed class PathHit
    {
        public Fighter Fighter;
        public CapsuleCacheList Capsule;
        public string Target;
        public bool Throat;
        public double S;
        public double[] Point;
        public double? OffAxis;
        public double? Along;
    }

    /// <summary>horseOnPath's result: `{ horse, capsule, s, point }`.</summary>
    public sealed class HorseHit
    {
        public Horse Horse;
        public Capsule Capsule;
        public double S;
        public double[] Point;
    }

    /// <summary>A comrade in a lane (comradeInLane, overHeads' `over`): `{ fighter, along, side }`.</summary>
    public sealed class LaneComrade
    {
        public Fighter Fighter;
        public double Along;
        public double Side;
    }

    /// <summary>laidArrow's result: `{ speed, distance, dir, projectile, over }` (overHeads' `{ dir, speed, over }` with the rest).</summary>
    public sealed class LaidArrow
    {
        public double Speed;
        public double Distance;
        public double[] Dir;
        public ArrowProjectile Projectile;
        public LaneComrade Over;
    }

    /// <summary>A comrade's head in the way of a lob (overHeads' `heads`): `{ mate, along, across, radius, above }`.</summary>
    internal struct HeadInWay
    {
        public Fighter Mate;
        public double Along;
        public double Across;
        public double Radius;
        public double Above;
    }

    /// <summary>arrowBleed's result: `{ rate, what }`.</summary>
    internal sealed class VesselOpened
    {
        public readonly double Rate;
        public readonly string What;

        public VesselOpened(double rate, string what)
        {
            Rate = rate;
            What = what;
        }
    }

    /// <summary>reloadProps's result: `{ kind, phase, onGun, inHand, dropAge }`.</summary>
    public sealed class ReloadPropsResult
    {
        public string Kind;
        public double Phase;
        public bool OnGun;
        public bool InHand;
        public double? DropAge;
    }

    /// <summary>A table by body region (`{ head, torso, limb }`: a shot's lethal and bleed, scaled).</summary>
    public sealed class RegionTable
    {
        public double Head;
        public double Torso;
        public double Limb;
    }

    /// <summary>
    /// What bulletHit reads of a shot that strikes (spentShot's `{ ...shot, energy, lethal, bleed, impulse }`, or a grenade fragment's own,
    /// throwable.js): its energy, its lethal and bleed by region, its knock, its `limbBreak` (NaN: undefined) and `killedBy`.
    /// </summary>
    public sealed class SpentShot
    {
        public double Energy;
        public RegionTable Lethal;
        public RegionTable Bleed;
        public double? Impulse;
        public double LimbBreak = double.NaN;
        public string KilledBy;

        /// <summary>
        /// spentShot(shot, share, wound): a shot that strikes with `share` of its muzzle energy: its `energy` that, its lethal and bleed `wound` ×
        /// its table's, its knock as its momentum.
        /// </summary>
        public static SpentShot Of(Tables t, WeaponShot shot, double share, double wound)
        {
            GunTable gun = t.Weapons.Gun;
            RegionTable lethal = shot.Lethal != null ? new RegionTable { Head = shot.Lethal.Head * wound, Torso = shot.Lethal.Torso * wound, Limb = shot.Lethal.Limb * wound }
                : new RegionTable { Head = gun.Lethal.Head * wound, Torso = gun.Lethal.Torso * wound, Limb = gun.Lethal.Limb * wound };
            RegionTable bleed = shot.Bleed != null ? new RegionTable { Head = shot.Bleed.Head * wound, Torso = shot.Bleed.Torso * wound, Limb = shot.Bleed.Limb * wound }
                : new RegionTable { Head = gun.Bleed.Head * wound, Torso = gun.Bleed.Torso * wound, Limb = gun.Bleed.Limb * wound };
            return new SpentShot { Energy = U(shot.Energy) * share, Lethal = lethal, Bleed = bleed, Impulse = (shot.Impulse ?? gun.Impulse) * JsMath.Sqrt(share), LimbBreak = U(shot.LimbBreak) };
        }
    }

    /// <summary>
    /// The shot modules' memos and scratch of a world (world.Memo.Shot, ENGINE-DESIGN 1.4), transparent: ranged.js:562 ARROW_PROJECTILES (one
    /// projectile object for each speed, mass and kind), :230 referenceSegments, the ballistics Projectile of each table projectile (by the
    /// table object, as the source's WeakMaps key it) and of each arrow's projectile (ArrowFlight, by that object), and :750 ARROW_PASSING
    /// (empty between arrows).
    /// </summary>
    public sealed class ShotMemo
    {
        internal readonly OrderedMap<string, ArrowProjectile> ArrowProjectiles = new OrderedMap<string, ArrowProjectile>();

        // ArrowProjectileOf's short list of (speed, kg, bolt) already looked up in ArrowProjectiles: a few kinds of bow and bolt in a battle.
        // An entry is only ever added after the map holds its projectile, and the map never drops one.
        private const int SeenMost = 16;
        private readonly double[] _seenSpeed = new double[SeenMost], _seenKg = new double[SeenMost];
        private readonly bool[] _seenBolt = new bool[SeenMost];
        private readonly ArrowProjectile[] _seenProjectile = new ArrowProjectile[SeenMost];
        private int _seen;

        internal ArrowProjectile ProjectileSeen(double speed, double kg, bool bolt)
        {
            for (int i = 0; i < _seen; i++)
                if (_seenSpeed[i] == speed && _seenKg[i] == kg && _seenBolt[i] == bolt) return _seenProjectile[i];
            return null;
        }

        internal void ProjectileRemember(double speed, double kg, bool bolt, ArrowProjectile projectile)
        {
            // (NaN is never equal to itself, so it would only fill the list. -0 matches 0 here as their key text, "0", does.)
            if (_seen == SeenMost || double.IsNaN(speed) || double.IsNaN(kg)) return;
            _seenSpeed[_seen] = speed; _seenKg[_seen] = kg; _seenBolt[_seen] = bolt; _seenProjectile[_seen] = projectile;
            _seen++;
        }
        internal OrderedMap<string, Segment> ReferenceSegments;
        internal readonly OrderedMap<object, Projectile> Flights = new OrderedMap<object, Projectile>(new ReferenceComparer());
        internal readonly OrderedMap<double, NearPass> ArrowPassing = new OrderedMap<double, NearPass>();
    }
}
