// Slice C8m (the ranged block, A10): src/ai.js:4120-4409, a bow or a gun in the AI's hands, line for line in the source's order: switchArms
// (ai.js:4120), castAside (:4133), shotFouled (:4150), laneFouled (:4191), clearLane (:4197), clearMark (:4226), findClearMark (:4248),
// gunfight (:4282), spareTheBurning (:4399). The range's other three were ported before it: effectiveRange (:4182, AiFns.Readers.cs),
// leanForLane (:4215) and heldTooLong (:4270, AiFns.World.cs). The draws are the world's generator (world.Rng; world.random).
// - A write to the man (or the world) of a key the census has as optional or as able to hold undefined is logged where it is made
//   (JsKeyLogs: `JsSet`, `JsSetUndefined`), in the source's order, as AiFns.Decide.cs does; a key createFighter's literal always holds
//   (move, cooldown, goTo) needs none.
// - `options` (clearMark's, findClearMark's, shotFouled's `{ overHeads }`) is the bool it is read for: shotFouled destructures
//   `{ overHeads = false } = {}`, and clearMark reads `options?.overHeads`, so an absent options object and `{ overHeads: false }` read alike.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // Math.SQRT2 (gunfight's walk field margin, ai.js:4297).
        private const double Sqrt2 = 1.4142135623730951;

        // ---- ai.js:4120 switchArms ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4120 switchArms: a style of forearm weapons (`switches`) takes up the one the first rule calls for (within / beyond the distance,
        /// or after so many blows thrown with this one: physics.js useMounted). Whether he changed.
        /// </summary>
        public static bool SwitchArms(AiData d, World world, Fighter fighter, StyleSpec style, double distance)
        {
            if (style.Switches == null || fighter.Punch != null) return false;
            double thrown = fighter.Stats.Thrown - (fighter.MountedSince ?? 0);
            StyleSwitches rule = null;
            // (Array.prototype.find: the first that passes.)
            for (int i = 0; i < style.Switches.Length; i++)
            {
                StyleSwitches each = style.Switches[i];
                if ((each.Within == null || distance < each.Within.Value) && (each.Beyond == null || distance > each.Beyond.Value) && (each.Strikes == null || thrown >= each.Strikes.Value))
                {
                    rule = each;
                    break;
                }
            }
            return rule != null && Hands.UseMounted(world, fighter, rule.To);
        }

        // ---- ai.js:4133 castAside ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4133 castAside: a bow or a gun that is spent is let fall (physics.js dropWeapon) and his kit's sidearm drawn, or, a gun that is
        /// also a club (`emptyStyle`), kept and swung (physics/ranged.js emptied); a forearm gun is never let go. The style he fights in after.
        /// `style` is STYLES[fighter.style] (null for undefined: `style.ranged` throws there, as the source's does).
        /// </summary>
        public static StyleSpec CastAside(AiData d, World world, Fighter fighter, StyleSpec style)
        {
            Weapon weapon = fighter.Weapon;
            if (style.Ranged == null || !(weapon != null && weapon.Held) || weapon.Spent != true || weapon.Spec.Ranged != true || weapon.Spec.Mounted == true) return style;
            if (!string.IsNullOrEmpty(style.EmptyStyle)) Ranged.Emptied(world, fighter);
            else Arms.DropWeapon(world, fighter, "dropped");
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            fighter.Reloading = false;
            fighter.JsSet("reloading");
            return StyleOrMix(world.Tables, fighter.Style);
        }

        // ---- ai.js:4150 shotFouled ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4150 shotFouled: whether a shot at his man now would find his own men, and so is held: 'line' (a comrade on a flat shot's line,
        /// AI.lineOfFire; over the heads, one too near to rise over, a rider, or the arrow's own arc meeting one: physics/ranged.js
        /// bowArcFouled), 'crowd' (a comrade within AI.gunCrowd / arrowCrowd of the man), or null.
        /// </summary>
        public static string ShotFouled(AiData d, World world, Fighter fighter, Fighter opponent, bool overHeads = false)
        {
            AiTable ai = d.Ai.Ai;
            double lineOfFire = world.Stage != null ? ai.ShotLineOfFire : ai.LineOfFire;
            if (!overHeads && LineBlocked(d, world, fighter, opponent, lineOfFire)) return "line";
            // (The two hips as numbers, and the men round the mark in the world's own list when no segment is asked: the same men in the same order.)
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            double markX = opponent.X[P.Pelvis * 3], markZ = opponent.X[P.Pelvis * 3 + 2];
            double length = JsMath.Hypot(markX - atX, markZ - atZ);
            if (Falsy(length)) length = 1e-6;   // (`|| 1e-6`)
            double aheadX = (markX - atX) / length, aheadZ = (markZ - atZ) / length;
            bool bow = fighter.Weapon?.Spec.Bow == true;
            double crowd = bow ? ai.ArrowCrowd : ai.GunCrowd;
            string fouled = null;
            List<ICrowdFighter> near;
            if (overHeads) near = CrowdGridFns.CrowdNear(world, new[] { new[] { markX, markZ, crowd } }, new[] { new[] { atX, atZ, markX, markZ, lineOfFire + 0.5 } });
            else
            {
                List<ICrowdFighter> into = world.Engine.Ai.Scratch.ShotNear;
                near = CrowdGridFns.CrowdNearPointInto(world, markX, markZ, crowd, into) ? into : null;
            }
            int count = near != null ? near.Count : world.Fighters.Count;
            for (int i = 0; i < count; i++)
            {
                Fighter mate = At(near, world, i);
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out") continue;
                double thereX = mate.X[P.Pelvis * 3], thereZ = mate.X[P.Pelvis * 3 + 2];
                if (JsMath.Hypot(thereX - markX, thereZ - markZ) < crowd) return "crowd";
                // Over the heads: not one too near to rise over, nor a rider.
                if (!overHeads) continue;
                double offsetX = thereX - atX, offsetZ = thereZ - atZ;
                double along = offsetX * aheadX + offsetZ * aheadZ;
                double across = Math.Abs(offsetX * aheadZ - offsetZ * aheadX);
                if (along > 0.1 && along < length && across < lineOfFire + (mate.Mount != null ? 0.5 : 0) && (mate.Mount != null || along < ai.OverHeadsFrom)) fouled = "line";
            }
            // Shot over the heads, the arrow's own path traced as it would fly: through the head of the man before him, or down among his own
            // men, it is held (physics/ranged.js bowArcFouled).
            if (string.IsNullOrEmpty(fouled) && overHeads && bow && Ranged.BowArcFouled(world, fighter, Arms.AimPoint(world.Tables, world.Memo, opponent, "body")) != null) fouled = "line";
            return fouled;
        }

        // ---- ai.js:4191 laneFouled, :4197 clearLane ----------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4191 laneFouled: the comrade whose body is in the lane of a flat shot at his man, from his cheek to the man's chest and on past
        /// him (physics/ranged.js comradeInLane, FIRE_LANE), or null: the lane clear.
        /// </summary>
        public static LaneComrade LaneFouled(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            Weapon weapon = fighter.Weapon;
            double[] lineFrom = Ranged.SightFrom(world.Tables, fighter, weapon);
            double[] to = Arms.AimPoint(world.Tables, world.Memo, opponent, "body");
            WeaponShot shot = weapon.Spec.Shot;
            // (shot?.spread ?? GUN.spread)
            double spread = shot != null && !shot.IsUndefined("spread") ? shot.Spread : world.Tables.Weapons.Gun.Spread;
            return Ranged.ComradeInLane(world, fighter, lineFrom, to, spread, beyond: true);
        }

        /// <summary>ai.js:4197 clearLane: another enemy standing within `within` m to lay on, the nearest of them whose lane is clear (laneFouled), or null.</summary>
        public static Fighter ClearLane(AiData d, World world, Fighter fighter, double within)
        {
            Tables t = world.Tables;
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            // (In a think, nearest first: the lane asked of the few nearest, not of every enemy in range.)
            if (CrowdGridFns.CrowdFirst(world, atX, atZ, within,
                    (man) => { var other = (Fighter)man; return FoeOf(d, world, fighter, other) && other.State == "up" && other.Fled != true && other.Hidden != true; },
                    (man) => LaneFouled(d, world, fighter, (Fighter)man) == null, out ICrowdFighter gridded))
                return (Fighter)gridded;
            Fighter best = null;
            double nearest = within;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (!FoeOf(d, world, fighter, other) || other.State != "up" || other.Fled == true || other.Hidden == true) continue;
                double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - atX, other.X[P.Pelvis * 3 + 2] - atZ);
                if (apart >= nearest || LaneFouled(d, world, fighter, other) != null) continue;
                best = other;
                nearest = apart;
            }
            return best;
        }

        // ---- ai.js:4226 clearMark, :4248 findClearMark -------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4226 clearMark: another man to shoot at when his own is fouled (shotFouled): the nearest enemy standing within AI.markWithin m
        /// with no comrade in the way, or null. Not perceived (the table on: TABLE_DUEL.markFor), the clear mark he or his company found last,
        /// while it is fresh and still clear, before the lines to the rest are traced (`world.companyMarks`, `fighter.clearMarkKept`).
        /// </summary>
        public static Fighter ClearMark(AiData d, World world, Fighter fighter, bool overHeads = false)
        {
            Tables t = world.Tables;
            double markFor = t.Config.TableDuel.MarkFor;
            if (!TableDuelFns.TableOn(world) || fighter.Unperceived != true || !(markFor > 0)) return FindClearMark(d, world, fighter, overHeads);
            if (world.CompanyMarks == null)
            {
                world.CompanyMarks = new OrderedMap<string, CompanyMark>();
            }
            OrderedMap<string, CompanyMark> marks = world.CompanyMarks;
            string company = fighter.Corner + "|" + (fighter.Formation ?? "") + "|" + (overHeads ? "over" : "level");
            marks.TryGetValue(company, out CompanyMark ofCompany);
            CompanyMark[] keptList = { fighter.ClearMarkKept, ofCompany };
            for (int k = 0; k < keptList.Length; k++)
            {
                CompanyMark kept = keptList[k];
                if (kept == null || world.Time - kept.At >= markFor) continue;
                Fighter other = FighterAt(world, kept.Who);
                if (other == null || other == fighter || !FoeOf(d, world, fighter, other) || other.State != "up" || other.Fled == true || other.Hidden == true) continue;
                if (JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) >= d.Ai.Ai.MarkWithin) continue;
                if (string.IsNullOrEmpty(ShotFouled(d, world, fighter, other, overHeads))) return other;
            }
            Fighter found = FindClearMark(d, world, fighter, overHeads);
            if (found != null)
            {
                fighter.ClearMarkKept = new CompanyMark { Who = found.Id, At = world.Time };
                marks[company] = fighter.ClearMarkKept;
            }
            return found;
        }

        /// <summary>ai.js:4248 findClearMark: clearMark's look along the lines: the nearest enemy standing within AI.markWithin m with his line clear, or null.</summary>
        public static Fighter FindClearMark(AiData d, World world, Fighter fighter, bool overHeads)
        {
            Tables t = world.Tables;
            double markWithin = d.Ai.Ai.MarkWithin;
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            Fighter best = null;
            // (In a think, nearest first: the line of fire traced to the few nearest, not to every enemy in range.)
            if (CrowdGridFns.CrowdFirst(world, atX, atZ, markWithin,
                    (man) => { var other = (Fighter)man; return FoeOf(d, world, fighter, other) && other.State == "up" && other.Fled != true && other.Hidden != true; },
                    (man) => string.IsNullOrEmpty(ShotFouled(d, world, fighter, (Fighter)man, overHeads)), out ICrowdFighter gridded))
                return (Fighter)gridded;
            double nearest = markWithin;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (!FoeOf(d, world, fighter, other) || other.State != "up" || other.Fled == true || other.Hidden == true) continue;
                double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - atX, other.X[P.Pelvis * 3 + 2] - atZ);
                if (apart >= nearest || !string.IsNullOrEmpty(ShotFouled(d, world, fighter, other, overHeads))) continue;
                best = other;
                nearest = apart;
            }
            return best;
        }

        // ---- ai.js:4282 gunfight -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4282 gunfight: a man with a bow or a gun keeps his distance and shoots (`gun` is his style's `ranged`): a fired matchlock
        /// reloaded with nobody near (gun.reloadSafe, walked round the works), else run from them to load; a shot taken while there is time for
        /// it, run when there is not (AI.gunKite), stood off with the gun on him; a shot held while his own men are in the way (shotFouled,
        /// clearMark, heldTooLong); a turret laid before it fires.
        /// </summary>
        public static void Gunfight(AiData d, World world, Fighter fighter, Fighter opponent, double distance, StyleRanged gun, double dt)
        {
            Tables t = world.Tables;
            AiTable ai = d.Ai.Ai;
            // A fired matchlock: loaded only with nobody near; with someone coming, away from him for room to load.
            Weapon weapon = fighter.Weapon;
            if (weapon.Spec.Shot != null && !weapon.Loaded)
            {
                fighter.AimAt = null;
                fighter.JsSetUndefined("aimAt");
                // (Behind a palisade, how far the enemy would have to walk round it: physics/fieldworks.js walkingDistance.)
                double[] me = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
                // (Only whether one is within reloadSafe counts, and a walk is never shorter than the straight line. Nor any, when the enemy's
                // walk field has none of them within reloadSafe of him: physics/walkfield.js.)
                bool clear = false;
                if (world.Arena.Works != null && world.Engine.Ai.FieldSeen == world)
                {
                    // (fieldCorners.every(...))
                    clear = true;
                    List<string> corners = world.Engine.Ai.FieldCorners;
                    for (int c = 0; c < corners.Count; c++)
                    {
                        string corner = corners[c];
                        if (corner == fighter.Corner || corner == "grey") continue;
                        WalkNearest walk = WalkFieldFns.NearestWalk(world, corner, me[0], me[1]);
                        if (walk != null && walk.Walk - WalkFieldSpec.Cell * Sqrt2 - WalkFieldSpec.Sprint * walk.Age > N(gun.ReloadSafe)) continue;
                        clear = false;
                        break;
                    }
                }
                List<Fighter> foes = world.Engine.Ai.Scratch.GunFoes;
                foes.Clear();
                if (!clear)
                {
                    for (int i = 0; i < world.Fighters.Count; i++)
                    {
                        Fighter other = world.Fighters[i];
                        if (FoeOf(d, world, fighter, other) && other.State == "up") foes.Add(other);
                    }
                }
                // (Math.min(...walkable.map(...)): Infinity for none, NaN if any is. `walkable`: with works, those within reloadSafe on the straight line.)
                double nearest = double.PositiveInfinity;
                for (int i = 0; i < foes.Count; i++)
                {
                    Fighter other = foes[i];
                    double walk;
                    if (world.Arena.Works != null)
                    {
                        if (!(JsMath.Hypot(other.X[P.Pelvis * 3] - me[0], other.X[P.Pelvis * 3 + 2] - me[1]) <= N(gun.ReloadSafe))) continue;
                        walk = FieldWorks.WalkingDistance(world, new[] { other.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] }, me);
                    }
                    else
                    {
                        // (V3.Length(V3.Sub(his hips, mine)), in numbers.)
                        double awayX = other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], awayY = other.X[P.Pelvis * 3 + 1] - fighter.X[P.Pelvis * 3 + 1], awayZ = other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
                        walk = JsMath.Sqrt(awayX * awayX + awayY * awayY + awayZ * awayZ);
                    }
                    nearest = Js.Min(nearest, walk);
                }
                if (nearest > N(gun.ReloadSafe))
                {
                    fighter.Reloading = true;
                    fighter.JsSet("reloading");
                    fighter.GoTo = null;
                    fighter.JsSet("goTo");
                    fighter.Move = 0;
                    fighter.Strafe = 0;
                    fighter.JsSet("strafe");
                    fighter.Running = false;
                    fighter.JsSet("running");
                    return;
                }
                fighter.Reloading = false;
                fighter.JsSet("reloading");
                fighter.AiEscapeAge = (fighter.AiEscapeAge ?? double.PositiveInfinity) + dt;
                fighter.JsSet("aiEscapeAge");
                if (fighter.AiEscape == null || fighter.AiEscapeAge.Value > ai.GunKite.Rethink)
                {
                    fighter.AiEscape = EscapePoint(d, world, fighter, opponent);
                    fighter.JsSet("aiEscape");
                    fighter.AiEscapeAge = 0;
                    fighter.JsSet("aiEscapeAge");
                }
                fighter.GoTo = fighter.AiEscape;
                fighter.Move = 1;
                fighter.Running = true;
                fighter.JsSet("running");
                return;
            }
            fighter.Reloading = false;
            fighter.JsSet("reloading");
            // Shoot while there is time for a shot before he arrives; run when there is not. Not for ever: a man as fast as you is never
            // outrun, so after a spell of running, turn and shoot.
            double[] mine3 = Fighters.Point(fighter.X, P.Pelvis);
            double[] toMe = V3.Normalize(new[] { mine3[0] - opponent.X[P.Pelvis * 3], 0, mine3[2] - opponent.X[P.Pelvis * 3 + 2] });
            double[] theirs = { opponent.RootVelocity[0], 0, opponent.RootVelocity[1] };
            double[] mine = { fighter.RootVelocity[0], 0, fighter.RootVelocity[1] };
            double closing = Js.Max(0.3, V3.Dot(V3.Sub(theirs, mine), toMe));
            double timeLeft = (distance - N(gun.Close)) / closing;
            bool standing = world.Time < (fighter.AiStandUntil ?? -1);
            // A style that holds its ground (`ranged.holdGround`): shoots where he stands, never runs or backs off.
            if (gun.HoldGround == true)
            {
                fighter.AiFleeing = false;
                fighter.JsSet("aiFleeing");
            }
            else if (distance < N(gun.Flee) && timeLeft < N(gun.ShotSeconds) && !standing && fighter.AiFleeing != true)
            {
                fighter.AiFleeing = true;
                fighter.JsSet("aiFleeing");
                fighter.AiFleeSince = world.Time;
                fighter.JsSet("aiFleeSince");
            }
            else if (fighter.AiFleeing == true && (distance > N(gun.Flee) + N(gun.Rest) || world.Time - N(fighter.AiFleeSince) > N(gun.RunFor)))
            {
                fighter.AiFleeing = false;
                fighter.JsSet("aiFleeing");
                fighter.AiStandUntil = world.Time + N(gun.StandFor);
            }
            if (fighter.AiFleeing == true && fighter.Punch == null)
            {
                fighter.AimAt = null;
                fighter.JsSetUndefined("aimAt");
                fighter.AiEscapeAge = (fighter.AiEscapeAge ?? double.PositiveInfinity) + dt;
                fighter.JsSet("aiEscapeAge");
                if (fighter.AiEscape == null || fighter.AiEscapeAge.Value > ai.GunKite.Rethink)
                {
                    fighter.AiEscape = EscapePoint(d, world, fighter, opponent);
                    fighter.JsSet("aiEscape");
                    fighter.AiEscapeAge = 0;
                    fighter.JsSet("aiEscapeAge");
                }
                fighter.GoTo = fighter.AiEscape;
                fighter.Move = 1;
                fighter.Running = true;
                fighter.JsSet("running");
                return;
            }
            // Stood off: the stance, the gun on him, backing away while he can.
            fighter.AimAt = opponent.Id;
            fighter.JsSet("aimAt");
            // A weapon that does not carry far (`ranged.reach`, m: the flamethrower's stream): beyond it he walks in on him.
            if (gun.Reach.HasValue && Truthy(gun.Reach.Value) && distance > gun.Reach.Value)
            {
                fighter.Move = 1;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return;
            }
            double[] back = Fighters.Point(fighter.X, P.Pelvis);
            double[] away = { back[0] - opponent.X[P.Pelvis * 3], back[2] - opponent.X[P.Pelvis * 3 + 2] };
            double roomBehind = Room(world, new[] { back[0] + away[0] / distance, back[2] + away[1] / distance });
            // A style that walks on as it shoots (`ranged.advance`, of a full step) closes the range instead.
            fighter.Move = gun.Advance ?? (gun.HoldGround != true && roomBehind > ai.GunKite.WallMargin ? -0.6 : 0);
            fighter.Strafe = JsMath.Sin(world.Time * 0.8 + fighter.Id * 1.7) * 0.4;
            fighter.JsSet("strafe");
            // A weapon that sets men alight (`ranged.spareAlight`, heat 0..1): his man burning that hot, more fuel on him is fuel wasted.
            if (gun.SpareAlight.HasValue && SpareTheBurning(d, world, fighter, opponent, distance, gun))
            {
                if (fighter.Punch?.Burst != null) fighter.Punch.Burst.Left = 0;
                return;
            }
            // A drilled line (`ranged.holdFire`: the flintlock's line infantry) holds his fire until his man is within the gun's effective
            // range (effectiveRange), walking on to it with the gun levelled.
            if (gun.HoldFire == true && fighter.Punch == null && distance > EffectiveRange(d, t, weapon))
            {
                fighter.Move = ai.HoldFireWalk;
                return;
            }
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            // His own men in the way: no shot (shotFouled). One on the line, he steps off it for a clear one; his man at grips with ours, he
            // looks for another, and in the end puts the weapon by and goes to them (heldTooLong).
            string fouled = ShotFouled(d, world, fighter, opponent);
            Fighter mark = !string.IsNullOrEmpty(fouled) ? ClearMark(d, world, fighter) : null;
            if (mark == null && HeldTooLong(d, world, fighter, fouled)) return;
            if (mark != null)
            {
                fighter.Focus = mark.Id;
                fighter.JsSet("focus");
            }
            if (fouled == "line")
            {
                double strafe = TeamSpacingOf(d, world, fighter, opponent).Strafe;
                fighter.Strafe = Truthy(strafe) ? strafe : fighter.Strafe;   // (`.strafe || fighter.strafe`)
                fighter.JsSet("strafe");
            }
            if (!string.IsNullOrEmpty(fouled)) return;
            // A turret (physics/mounted.js) still being laid onto him, well off its line: not yet.
            if (weapon.Spec.Turret != null && !Mounted.TurretLaid(weapon, weapon.TurretMark, weapon.Spec.Turret.IsUndefined("ready") ? (double?)null : weapon.Spec.Turret.Ready)) return;
            string zone = world.Rng.Next() < N(gun.HeadShare) ? "head" : "body";
            if (IntentFns.ThrowPunch(world, fighter, gun.Move ?? "shoot", zone))
            {
                // From the stance the gun is already up: the shot goes as soon as the sights settle.
                fighter.Punch.Quick = true;
                fighter.Cooldown = gun.Between[0] + world.Rng.Next() * gun.Between[1];
            }
        }

        // ---- ai.js:4399 spareTheBurning ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4399 spareTheBurning: whether he holds his fire on a man already alight (gunfight's `spareAlight`), unless that man is near and
        /// still coming on; another of them in reach and not alight put in his sights if there is one.
        /// </summary>
        public static bool SpareTheBurning(AiData d, World world, Fighter fighter, Fighter opponent, double distance, StyleRanged gun)
        {
            Tables t = world.Tables;
            double spareAlight = N(gun.SpareAlight);
            Func<Fighter, bool> alight = (man) => (man.Burning != null ? man.Burning.Heat : 0) >= spareAlight;
            if (!alight(opponent)) return false;
            if (distance < N(gun.Flee) + N(gun.Rest) + 1 && opponent.State == "up" && opponent.Panicked != true) return false;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            double reach = gun.Reach ?? double.PositiveInfinity;
            Fighter other = null;
            // (Array.prototype.find: the first that passes.)
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (FoeOf(d, world, fighter, man) && man.State == "up" && man.Fled != true && man.Hidden != true && !alight(man) && JsMath.Hypot(man.X[P.Pelvis * 3] - at[0], man.X[P.Pelvis * 3 + 2] - at[2]) < reach)
                {
                    other = man;
                    break;
                }
            }
            if (other != null)
            {
                fighter.Focus = other.Id;
                fighter.JsSet("focus");
            }
            return true;
        }
    }
}
