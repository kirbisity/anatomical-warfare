// A man taken by the neck from behind (Unity's own): one arm across his throat, the other hand on his mouth; or, a dagger in the hand, the mouth alone and the point for him. Nothing here is drawn by
// lot or ended by a clock. The arm is set or slips by two men's strength, weight, footing and breath, asked each step; what it does is done to the blood in his neck; and who has no breath or no free
// mouth gives no cry. The hold is the clinch's record (Fighter.Clinch), with a grip of its own on it (Clinch.Neck). No fighter of the computer's begins it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>The grip of a hold on the neck: how well the arm is set, and what the hands are at.</summary>
    public sealed class NeckGrip
    {
        /// <summary>How well the arm lies across the throat, 0 (it has slipped off him) to 1.</summary>
        public double Set;
        /// <summary>His hands have come to where they hold: till then the man can still cry.</summary>
        public bool Hands;
        /// <summary>How far the man has been let down to the floor, 0 to 1.</summary>
        public double Low;
        /// <summary>The dagger's blow under way: since when (world's time; NaN: none), and whether it goes under the ribs, not in the throat.</summary>
        public double StabAt = double.NaN;
        public bool Ribs, Struck;
    }

    public static class NeckHold
    {
        // ---- what it is reckoned by ---------------------------------------------------------------------------------------------------------

        /// <summary>Touched without having looked for it, a man does nothing yet for so long (s: a start and the first movement after it).</summary>
        public const double Startle = 0.4;
        /// <summary>How long his hands have to come to where they hold (s); not there by then, the man has turned out of them.</summary>
        private const double Reaches = 1;
        /// <summary>His own fingers under a forearm that lies on his skin, his elbows up before his face: the share of his arms' force that comes on it (an estimate).</summary>
        private const double Pry = 0.4;
        /// <summary>How much of his weight a man on his feet can throw into it, back or forward (an estimate).</summary>
        private const double Weight = 0.25;
        /// <summary>The force (N) over the other's that brings the arm home, or off him, in one second (an estimate).</summary>
        private const double Shift = 200;
        /// <summary>The force on the sides of the neck (N) that shuts the great vessels of it (chokes measured: some 50 to 150).</summary>
        private const double Shuts = 150;
        /// <summary>The share of the head's blood that comes up the neck in front, and is stopped; the rest goes through the bones behind.</summary>
        private const double InFront = 0.9;
        /// <summary>The share of its blood a brain wakes by (about 45 in the hundred), and the seconds its own store lasts for each share it goes short: all of it stopped at once, a man is gone in 6.8 s
        /// (Rossen 1943), with a forearm about his neck in about nine.</summary>
        private const double Needs = 0.45, Store = 3.06;
        /// <summary>Gone as long again after he is senseless, he does not come to himself while the fight lasts; let go before it, he wakes with so much of his blood back.</summary>
        private const double Gone = -1.3, Wakes = 0.9;
        /// <summary>The breath it costs, each second: to hold with all his arm, to fight the hold with all his body (shares of a man's full breath, over his wind).</summary>
        private const double HoldBreath = 0.03, StruggleBreath = 0.06;
        /// <summary>What lies over a throat takes of the arm's force: plates that stand of themselves, mail over its lining.</summary>
        private const double Plate = 0.95, Mail = 0.75;
        /// <summary>A stab with a dagger held so, by a man of ordinary arm (J: 24 to 46 measured under and over arm), and how long it takes to come home, and to be drawn for another (s).</summary>
        private const double StabJoules = 40, StabHome = 0.25, StabAgain = 0.8;
        /// <summary>He goes down on his knees with the limp man once he has him so far to the floor.</summary>
        internal const double KneelsFrom = 0.7;
        /// <summary>How fast his hands go to where they hold (m/s: a hand flung out, half a punch's pace).</summary>
        private const double HandSpeed = 4;
        /// <summary>From how near he can take him (m, hips to hips), and from how near he is offered it and steps in.</summary>
        private const double From = 0.75, StepsIn = 1.7;
        /// <summary>How long between two kicks of a man who fights for his breath (s).</summary>
        private const double KickEvery = 0.45;

        // ---- who can cry --------------------------------------------------------------------------------------------------------------------

        /// <summary>The man who has him by the neck now; null: nobody.</summary>
        public static Fighter Holder(Fighter man)
        {
            Fighter by = man.NeckHeldBy;
            if (by == null) return null;
            if (by.Clinch?.Neck != null && by.Clinch.Target == man.Id) return by;
            return man.NeckHeldBy = null;
        }

        /// <summary>Out, in a faint, or without blood in his head.</summary>
        public static bool Senseless(Fighter man) => man.State == FighterStates.Out || man.Choked || JsValueRead.Truthy(man.Fainted);

        /// <summary>Whether any sound comes out of him: his throat whole, no arm on it and no hand on his mouth, himself awake.</summary>
        public static bool Voiced(Fighter man) => !man.ThroatOpen && !man.Choked && !(Holder(man) is Fighter by && by.Clinch.Neck.Hands);

        /// <summary>Whether he can cry out now: awake, his mouth and his throat free, and breath in him (a blow that has knocked it out of him is owed back first).</summary>
        public static bool CanCry(Fighter man) => !Senseless(man) && Voiced(man) && !(man.WindDebt > 0.2);

        /// <summary>Whether he has felt it: somebody has hold of him, and he is past his start.</summary>
        public static bool Felt(Fighter man) => Holder(man) is Fighter by && by.Clinch.T >= by.Clinch.Duration;

        // ---- taking hold --------------------------------------------------------------------------------------------------------------------

        private static double X(Fighter f) => f.X[P.Pelvis * 3];
        private static double Z(Fighter f) => f.X[P.Pelvis * 3 + 2];

        private static bool Free(Fighter f) => f.State == FighterStates.Up && f.Mount == null && f.Crawling != true && f.Netted == null && f.Climbing == null && f.Jump == null;

        /// <summary>Whether his hands can do it: empty, with a dagger in the one, or with a blade he can sheathe first. (A shield on the arm or a long weapon in both: no.)</summary>
        private static bool HandsFree(Fighter f) => f.Shield == null && f.OffWeapon?.Held != true && Flame.LitTorch(f) == null
            && (f.Weapon == null || !f.Weapon.Held || Dagger(f) || f.Weapon.Spec.Hands == "one" && f.Weapon.Spec.Mounted != true && f.Weapon.Spec.Ranged != true && f.Stowed.IsNullish);

        /// <summary>Whether he has a dagger or a knife in his hand.</summary>
        public static bool Dagger(Fighter f) => f.Weapon != null && f.Weapon.Held && f.Weapon.Spec.Mounted != true && f.Weapon.Spec.Hands == "one" && f.Weapon.Spec.Length <= 0.4 && f.Weapon.Spec.Ranged != true && f.Weapon.Spec.Harm.Thrust?.Pierce > 0.5;

        // (Behind him: within 60 degrees of the line of his back.)
        private static bool Behind(Fighter fighter, Fighter man, out double apart)
        {
            double dx = X(fighter) - X(man), dz = Z(fighter) - Z(man);
            apart = JsMath.Hypot(dx, dz);
            return apart > 1e-6 && (dx * JsMath.Cos(man.Yaw) - dz * JsMath.Sin(man.Yaw)) / apart < -0.5;
        }

        /// <summary>The man he could take by the neck from where he stands, or from a step nearer: an enemy on his feet with his back to him; null: none.</summary>
        public static Fighter Offered(World world, Fighter fighter)
        {
            if (!Free(fighter) || !HandsFree(fighter) || fighter.Body.Gear.Machine || fighter.Clinch != null || fighter.Punch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Pain != null) return null;
            Fighter best = null;
            double least = StepsIn;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man == fighter || Math.Abs(X(man) - X(fighter)) > least || Math.Abs(Z(man) - Z(fighter)) > least || man.Dormant == true || man.Hidden == true || !Free(man) || !IntentFns.Hostile(man, fighter)) continue;
                if (man.Body.Gear.Machine || man.Body.Inputs.Build?.Bite != null || Math.Abs((man.Lift ?? 0) - (fighter.Lift ?? 0)) > 0.35 || Holder(man) != null) continue;
                if (!Behind(fighter, man, out double apart) || apart >= least) continue;
                least = apart;
                best = man;
            }
            return best;
        }

        /// <summary>Whether a man has nothing of him in his mind: at peace, sent somewhere, or busy with another.</summary>
        public static bool Unaware(World world, Fighter man, Fighter of) => man.Calm || man.Driven == true || Arms.OpponentFor(world, man) != of;

        /// <summary>He takes him: one step nearer is the caller's to make. False while he is not near enough.</summary>
        public static bool Take(World world, Fighter fighter, Fighter man)
        {
            if (!Behind(fighter, man, out double apart) || apart > From) return false;
            // (A man who was not at peace has his chin down and his hands up already.)
            bool unaware = Unaware(world, man, fighter);
            fighter.Clinch = new Clinch { Target = man.Id, T = 0, Duration = unaware ? Startle : 0, Hands = new List<string> { "l", "r" }, Neck = new NeckGrip { Set = unaware ? 0.3 : 0.1 } };
            if (fighter.Weapon?.Held == true && !Dagger(fighter))
            {
                Hands.PutBy(world, fighter);
                fighter.PutBy = true;
            }
            fighter.Clinch.JsKeysFrom("target", "t", "duration", "hands");
            man.NeckHeldBy = fighter;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "clinch", Attacker = fighter.Id, Defender = man.Id, Effects = new List<string> { "takes him by the neck from behind" } });
            return true;
        }

        /// <summary>He lets him go; `how`: the man has torn himself loose.</summary>
        public static void LetGo(World world, Fighter fighter, string how = null)
        {
            Fighter man = world.Fighters[(int)fighter.Clinch.Target];
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            man.NeckHeldBy = null;
            // (What the man let fall he has no more: his sidearm, if he has one, or his hands.)
            if (man.State != FighterStates.Out && man.Weapon != null && !man.Weapon.Held) Arms.Rearm(world, man, man.Weapon);
            if (how != null) world.Events.Add(new SimEvent { Time = world.Time, Kind = "pinBroken", Fighter = man.Id, Attacker = fighter.Id, Effects = new List<string> { how } });
            // (The first thing he does with his breath.)
            if (man.State == FighterStates.Up) SoundLog.SoundVoice(world, man, "wound", 1);
        }

        // ---- the struggle -------------------------------------------------------------------------------------------------------------------

        private static double ArmsOf(Fighter f) => f.Body.StrikeForce[P.LHand] + f.Body.StrikeForce[P.RHand];

        /// <summary>How hard what he wears at his throat is: 0 bare or cloth, mail, plate nearly 1: the neck's own cover, as a point finds it (Gaps).</summary>
        public static double Hard(Tables t, Fighter man)
        {
            GearTraits gear = man.Body.Gear;
            GapsView gaps = Gaps.GapsOf(t, gear);
            bool Has(string[] list) => list != null && Array.IndexOf(list, "neck") >= 0;
            if (Has(gaps.Wide)) return 0;
            WoundGuard trunk = WoundGuard.Of(Arms.ProtectionAt(t, gear, "trunk"));
            bool rigid = Gaps.RigidAt(t, trunk, gear);
            if (Has(gaps.Closed)) return rigid ? Plate : 0;
            WoundGuard under = rigid ? Gaps.GapUnder(t, gear, "neck", trunk) : null;
            // (Mail at the neck turns an edge as mail does; cloth does not.)
            return under != null && under.Cut >= t.Weapons.Blades.Gaps.Layers["mail"].Cut ? Mail : 0;
        }

        /// <summary>The force his hold bears on the man with (N): the arm about him, by his skill in a hold and his wind, and his own weight hung back on it.</summary>
        public static double Pull(World world, Fighter fighter, Fighter man)
        {
            Tables t = world.Tables;
            double wind = Overdraft.FatigueScale(t.Config, fighter.Stamina) * Js.Max(0.3, fighter.MotorScale), footing = fighter.Mired?.Footing ?? 1;
            return ArmsOf(fighter) / 2 * wind * Grappling.GrappleEdge(t, fighter, man) + Weight * fighter.Body.MassKg.Value * t.Config.World.Gravity * footing;
        }

        /// <summary>The force the man has against it (N): his hands at the arm, and his weight thrown about; less of both as his breath and the blood in his head go.</summary>
        public static double Struggle(World world, Fighter man)
        {
            if (man.State != FighterStates.Up || Senseless(man) || !Felt(man)) return 0;
            Tables t = world.Tables;
            double left = Overdraft.FatigueScale(t.Config, man.Stamina) * Js.Max(0.3, man.MotorScale);
            return left * Pry * ArmsOf(man) + Vigour(man) * Weight * man.Body.MassKg.Value * t.Config.World.Gravity * (man.Mired?.Footing ?? 1);
        }

        /// <summary>The share of his strength the blood in his head leaves him.</summary>
        public static double Vigour(Fighter man) => man.BrainBlood >= 1 ? 1 : 0.3 + 0.7 * Js.Max(0, man.BrainBlood);

        /// <summary>How much of the blood of his neck the hold stops now, 0 to 1.</summary>
        private static double Stops(World world, Fighter by, Fighter man) =>
            man.NeckCut ? 1 : by == null || !by.Clinch.Neck.Hands || Dagger(by) ? 0 : Js.Min(1, by.Clinch.Neck.Set * Pull(world, by, man) * (1 - Hard(world.Tables, man)) / Shuts);

        /// <summary>The blood in a man's head, each step (UpdateTimers), while it is short or he is held: he faints for want of it, and wakes with it.</summary>
        public static void Blood(World world, Fighter man, double dt)
        {
            Fighter by = Holder(man);
            double supply = 1 - InFront * Stops(world, by, man);
            man.BrainBlood = Js.Min(1, man.BrainBlood + (supply - Needs) / Store * dt);
            if (man.State == FighterStates.Out) return;
            if (!man.Choked && man.BrainBlood <= 0)
            {
                man.Choked = true;
                if (man.State == FighterStates.Up) Balance.Fall(world, man, by != null ? "goes limp in his arms" : "fainted");
            }
            if (!man.Choked) return;
            if (man.BrainBlood <= Gone)
            {
                var gone = new SimEvent { Time = world.Time, Kind = "choked", Attacker = by?.Id ?? -1, Effects = new List<string>() };
                Wounding.KnockOut(world, man, gone, "choked senseless");
                return;
            }
            if (man.BrainBlood >= Wakes) man.Choked = false;
            else if (man.State == FighterStates.Down) man.DownTimer = Js.Max(man.DownTimer, 0.3);
        }

        /// <summary>The hold, each step (UpdateTimers, for him who holds): the arm set or slipping, the breath it costs them both, the man drawn in against him and let down when he is limp.</summary>
        public static void Step(World world, Fighter fighter, double dt)
        {
            Clinch hold = fighter.Clinch;
            NeckGrip grip = hold.Neck;
            Fighter man = world.Fighters[(int)hold.Target];
            hold.T += dt;
            if (!Free(fighter) || fighter.Stagger > 0 || fighter.Dazed > 0 || fighter.Pain != null || man.Mount != null || man.Dormant == true) { LetGo(world, fighter, "tears loose"); return; }
            bool limp = man.State != FighterStates.Up;
            if (limp && !Senseless(man)) { LetGo(world, fighter); return; }
            if (!grip.Hands)
            {
                string mouth = MouthSide(fighter);
                bool over = Off(fighter, mouth, MouthAt(man)) < 0.2, round = Dagger(fighter) || Off(fighter, mouth == "l" ? "r" : "l", ArmAt(man, mouth == "l" ? -1 : 1)) < 0.25;
                if (over && round) grip.Hands = true;
                else if (hold.T > Reaches) { LetGo(world, fighter, "turns out of his hands"); return; }
            }
            double pull = Pull(world, fighter, man), struggle = Struggle(world, man), wind = Js.Max(0.2, fighter.Body.Aerobic.Value);
            if (grip.Hands) grip.Set = Js.Min(1, grip.Set + (pull - struggle) / Shift * dt);
            if (grip.Set <= 0) { LetGo(world, fighter, "tears his arm away"); return; }
            IntentFns.DrawStamina(world, fighter, HoldBreath * Js.Min(1.5, (limp ? 0.3 : 0.5) + struggle / pull) / wind * dt);
            if (struggle > 0)
            {
                IntentFns.DrawStamina(world, man, StruggleBreath / Js.Max(0.2, man.Body.Aerobic.Value) * dt);
                // (Both his hands go to his throat.)
                if (man.Weapon != null && man.Weapon.Held && man.Weapon.Spec.Mounted != true) Hands.ReleaseWeapon(world, man, "dropped", new double[] { 0, 0, 0 }, man.Weapon);
                if (world.Time >= man.KickedAt + KickEvery) Kicks(world, man);
            }
            Stab(world, fighter, man, grip);
            if (limp)
            {
                grip.Low = Js.Min(1, grip.Low + dt / 1.2);
                // (Out for good and on the floor: he lets him lie.)
                if (man.State == FighterStates.Out && grip.Low >= 1) LetGo(world, fighter);
                return;
            }
            Draw(fighter, man, dt);
        }

        private static double Off(Fighter fighter, string side, double[] at) => V3.Length(V3.Sub(Fighters.Point(fighter.X, Rising.Hand(side)), at));

        private static void Kicks(World world, Fighter man)
        {
            man.KickedAt = world.Time;
            man.KicksLeft = !man.KicksLeft;
            SoundLog.SoundStep(world, man, man.KicksLeft ? "l" : "r", Fighters.Point(man.X, man.KicksLeft ? P.LFoot : P.RFoot), 2);
        }

        // Back to breast: his stance is drawn to the other's, each giving way by his weight, and he faces the way he is held.
        private static void Draw(Fighter fighter, Fighter man, double dt)
        {
            double off = fighter.Body.Segments["trunk"].SkinRadius + man.Body.Segments["trunk"].SkinRadius + 0.03;
            double share = Js.Min(1, dt * 8), his = fighter.Body.MassKg.Value / (fighter.Body.MassKg.Value + man.Body.MassKg.Value);
            double ex = fighter.Root[0] + JsMath.Cos(fighter.Yaw) * off - man.Root[0], ez = fighter.Root[1] - JsMath.Sin(fighter.Yaw) * off - man.Root[1];
            man.Root[0] += ex * share * his;
            man.Root[1] += ez * share * his;
            fighter.Root[0] -= ex * share * (1 - his);
            fighter.Root[1] -= ez * share * (1 - his);
            double turn = fighter.Yaw - man.Yaw;
            man.Yaw += JsMath.Atan2(JsMath.Sin(turn), JsMath.Cos(turn)) * share;
        }

        /// <summary>A held man does nothing but this (the thinking's first question): his feet are not his own, nothing is guarded, no blow begun.</summary>
        public static bool Held(Fighter man)
        {
            if (Holder(man) == null) return false;
            man.Move = 0;
            man.Strafe = 0;
            man.Running = false;
            man.RunMode = false;
            man.GoTo = null;
            man.FaceFoe = false;
            man.GuardHeld = false;
            man.Defence = null;
            man.JsSet("defence");
            if (man.Punch != null) { man.Punch = null; man.JsSet("punch"); }
            return true;
        }

        // ---- the dagger ---------------------------------------------------------------------------------------------------------------------

        /// <summary>He puts the dagger in, while he has him: into the throat, or under the ribs.</summary>
        public static bool StabAsked(World world, Fighter fighter, bool ribs)
        {
            NeckGrip grip = fighter.Clinch?.Neck;
            if (grip == null || !grip.Hands || !Dagger(fighter) || !(double.IsNaN(grip.StabAt) || world.Time - grip.StabAt > StabAgain)) return false;
            grip.StabAt = world.Time;
            grip.Ribs = ribs;
            grip.Struck = false;
            return true;
        }

        private static void Stab(World world, Fighter fighter, Fighter man, NeckGrip grip)
        {
            if (grip.Struck || double.IsNaN(grip.StabAt) || world.Time - grip.StabAt < StabHome) return;
            grip.Struck = true;
            Tables t = world.Tables;
            double joules = StabJoules * fighter.Body.StrikeForce[P.RHand] / t.Config.World.Recoil.Reference * Overdraft.FatigueScale(t.Config, fighter.Stamina);
            WoundGuard trunk = WoundGuard.Of(Arms.ProtectionAt(t, man.Body.Gear, "trunk"));
            double hard = Hard(t, man);
            // (A plate at the throat is the breast's: nothing for a dagger to find. Under mail the mail's own; bare, nothing.)
            double cover = grip.Ribs || hard >= Plate ? trunk.Pierce ?? 0 : hard > 0 ? Gaps.GapUnder(t, man.Body.Gear, "neck", trunk).Pierce ?? 0 : 0;
            double through = joules * Weapons.PointThrough(t, joules, cover, world.Rng.Next());
            var stab = new SimEvent
            {
                Time = world.Time, Kind = "stabbed", Attacker = fighter.Id, Defender = man.Id, Pierce = through, Energy = joules, Point = Fighters.Point(man.X, grip.Ribs ? P.Pelvis : P.Neck), Effects = new List<string>(),
            };
            if (through > 5)
            {
                Wounding.Wound(t, man, "pierce", through, "trunk", fighter);
                ArrowWoundSeconds seconds = t.Weapons.Arrow.Wound.Seconds;
                // (Up under the ribs it finds the great vessels of the breast; across the throat both those of the neck, and no blood comes to his head by them any more.)
                Wounding.OpenVessel(t, man, seconds.Chest, fighter);
                if (!grip.Ribs) man.ThroatOpen = man.NeckCut = true;
                stab.Effects.Add(grip.Ribs ? "stabbed under the ribs" : "his throat cut");
            }
            else stab.Effects.Add("turned by what he wears");
            world.Events.Add(stab);
            SoundLog.SoundWound(world, man, "stab", through > 5 ? 1 : 0.2, stab.Point);
        }

        // ---- the bodies ---------------------------------------------------------------------------------------------------------------------

        /// <summary>The side of the hand that goes over the mouth: the one without the dagger, else the left.</summary>
        private static string MouthSide(Fighter fighter) => Dagger(fighter) && fighter.Weapon.Main == "l" ? "r" : "l";

        // A point by the held man's own frame: so far before, to the left of and over a particle of his.
        private static double[] By(Fighter man, int particle, double before, double left, double up)
        {
            double c = JsMath.Cos(man.Yaw), s = JsMath.Sin(man.Yaw);
            return new[] { man.X[particle * 3] + c * before + s * left, man.X[particle * 3 + 1] + up, man.X[particle * 3 + 2] - s * before + c * left };
        }

        // Where the hand of the arm about his throat comes to lie, past the far side of his neck (`side`: the arm's, 1 left); and the hand over his mouth.
        private static double[] ArmAt(Fighter man, double side) => By(man, P.Neck, 0.06, -side * 0.1, 0.04);
        private static double[] MouthAt(Fighter man) => By(man, P.Head, man.Body.Lengths.HeadRadius * 0.9, 0, -man.Body.Lengths.HeadRadius * 0.35);

        /// <summary>The constraints phase (Stepping.Clinches), in the clinch's place: his hands on him, and a limp man's weight borne as he goes down.</summary>
        public static void Hold(World world, Fighter fighter)
        {
            NeckGrip grip = fighter.Clinch.Neck;
            Fighter man = world.Fighters[(int)fighter.Clinch.Target];
            bool limp = man.State != FighterStates.Up, dagger = Dagger(fighter);
            string mouth = MouthSide(fighter);
            for (int h = 0; h < 2; h++)
            {
                string side = h == 0 ? "l" : "r";
                if (side != mouth && dagger) continue;
                int hand = Rising.Hand(side), to = side == mouth && !limp ? P.Head : P.Neck;
                double[] at = limp ? By(man, P.Neck, 0, 0, 0.04) : side == mouth ? MouthAt(man) : ArmAt(man, side == "l" ? 1 : -1);
                double[] off = V3.Sub(Fighters.Point(fighter.X, hand), at);
                double distance = V3.Length(off), loose = limp ? 0.14 : 0.05;
                if (distance <= loose) continue;
                if (!grip.Hands)
                {
                    // (On their way: his hands alone, as fast as he throws them.)
                    double way = Js.Min(distance - loose, HandSpeed * world.LastDt / world.Tables.Config.World.Substeps) / distance;
                    for (int axis = 0; axis < 3; axis++) fighter.X[hand * 3 + axis] -= off[axis] * way;
                    continue;
                }
                double share = (distance - loose) / distance, total = fighter.InvMass[hand] + man.InvMass[to];
                for (int axis = 0; axis < 3; axis++)
                {
                    fighter.X[hand * 3 + axis] -= off[axis] * share * (fighter.InvMass[hand] / total);
                    man.X[to * 3 + axis] += off[axis] * share * (man.InvMass[to] / total);
                }
            }
            if (!limp) return;
            // (Let down, not dropped: as slowly as the strength that had him holds his weight.)
            CfgWorld w = world.Tables.Config.World;
            double weight = man.Body.MassKg.Value * w.Gravity, falls = 0.5 * Js.Max(1, weight / (2 * Pull(world, fighter, man))) * world.LastDt / w.Substeps;
            Bear(man, P.Neck, falls);
            Bear(man, P.LShoulder, falls);
            Bear(man, P.RShoulder, falls);
            Bear(man, P.Pelvis, falls * 1.6);
        }

        private static void Bear(Fighter man, int at, double falls) => man.X[at * 3 + 1] = Js.Max(man.X[at * 3 + 1], man.Prev[at * 3 + 1] - falls);

        /// <summary>How he who holds stands, and his hands (IntentFns.StatesPose, last).</summary>
        internal static void HolderPose(World world, Fighter fighter, Intent intent)
        {
            NeckGrip grip = fighter.Clinch.Neck;
            Fighter man = world.Fighters[(int)fighter.Clinch.Target];
            bool limp = man.State != FighterStates.Up, dagger = Dagger(fighter);
            string mouth = MouthSide(fighter);
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "l" : "r";
                double sign = k == 0 ? 1 : -1;
                if (side != mouth && dagger && !limp)
                {
                    // The dagger's hand: low by his flank till it is asked for; then under the ribs, or round to the throat.
                    bool going = !double.IsNaN(grip.StabAt) && world.Time - grip.StabAt < StabHome * 1.8;
                    double[] goal = !going ? By(man, P.Pelvis, -0.12, sign * 0.3, 0.12) : grip.Ribs ? By(man, P.Pelvis, 0.02, sign * 0.17, 0.16) : By(man, P.Neck, 0.16, sign * 0.1, -0.02);
                    double[] point = grip.Ribs || !going ? By(man, P.Neck, 0, 0, -0.2) : By(man, P.Neck, 0.02, 0, 0.03);
                    Hand(fighter, intent, side, goal);
                    IntentFns.SetHand(intent, "bladeDir", V3.Normalize(V3.Sub(Fighters.ToLocal(fighter, point), Fighters.ToLocal(fighter, goal))));
                    continue;
                }
                Hand(fighter, intent, side, limp ? By(man, P.Neck, 0, sign * 0.06, 0.05) : side == mouth ? MouthAt(man) : ArmAt(man, sign));
                // (The elbow under his chin; the other one out beside his ear.)
                if (!limp) IntentFns.SetHand(intent, side + "Elbow", Fighters.ToLocal(fighter, side == mouth ? By(man, P.Head, -0.02, sign * 0.26, -0.06) : By(man, P.Neck, 0.1, sign * 0.15, -0.05)));
            }
            intent.Twist = 0;
            if (!limp) { intent.Lean = -0.06; return; }
            CfgWorldPin down = world.Tables.Config.World.Pin;
            intent.Dip += down.Dip * grip.Low;
            intent.Lean += down.Lean * grip.Low;
            if (grip.Low > KneelsFrom) IntentFns.KneelDown(fighter, intent);
        }

        /// <summary>How a held man stands: bent back over the arm, both hands at it, a foot off the floor as he kicks.</summary>
        internal static void HeldPose(World world, Fighter man, Intent intent)
        {
            if (!Felt(man) || Senseless(man)) return;
            double H = man.Body.HeightM.Value, since = world.Time - man.KickedAt;
            Hand(man, intent, "l", By(man, P.Neck, 0.12, 0.05, 0.01));
            Hand(man, intent, "r", By(man, P.Neck, 0.12, -0.05, 0.01));
            intent.TwoHanded = false;
            intent.Lean = -0.14;
            intent.Twist = 0.18 * JsMath.Sin(world.Time * 9) * Vigour(man);
            intent.Dip += 0.03 * (1 - JsMath.Cos(world.Time * 7));
            if (since < 0 || since > KickEvery * 0.8) return;
            double up = JsMath.Sin(Math.PI * since / (KickEvery * 0.8)) * Vigour(man), sign = man.KicksLeft ? 1 : -1;
            IntentFns.SetHand(intent, man.KicksLeft ? "lFoot" : "rFoot", new[] { (0.02 + 0.2 * up) * H, man.Body.Lengths.Ankle + 0.1 * H * up, sign * 0.08 * H });
        }

        private static void Hand(Fighter of, Intent intent, string side, double[] at) => IntentFns.SetHand(intent, Fighters.HandKey(side), Fighters.ToLocal(of, at));
    }
}
