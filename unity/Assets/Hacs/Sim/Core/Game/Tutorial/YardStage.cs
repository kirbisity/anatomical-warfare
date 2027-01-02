// The training yard's staging (src/main.js:4612-4852, lane E-MODES), headless: the player, bareheaded, with a katana, in the Colosseum's sand,
// against Sir Edric in full plate with a training staff. He stands still to be struck, swings at the guard, evade and brawl steps every
// TUTORIAL.swingEvery s (stepping in if the player is out of reach), and at the brawl lets his staff fall and swings his fists. A bow is laid out
// for the bow's steps, a samurai harness on its frame for the armour's. Last, Edric takes up his sword and fights for real (the AI's own mind):
// the player can die, and the yard starts again at the knight's first step (TUTORIAL.restartFrom).
// What is the page's stays the page's, as hooks: a man's model built again (`Rebuilt`), the step's name on the page (`StepShown`), the card
// (the menu's). The bout's own hooks (sim.js thinkStep's yardPartner and yardStep) are `Hooks()`.
using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Tutorial
{
    /// <summary>main.js:4620 YARD: who is in the yard, where everything stands, and Edric's blows.</summary>
    public static class YardSpec
    {
        public const string Place = "colosseum";
        /// <summary>Where each stands at the start ([x, z] m), facing the other; where the bow is laid and the harness stands; where the knight comes on from.</summary>
        public static double[] TraineeAt => new double[] { -2.6, 0.6 };
        public static double[] PartnerAt => new double[] { 1.4, 0 };
        public static double[] BowAt => new double[] { -1.6, 2.6 };
        public static double[] StandAt => new double[] { -4.2, -1.6 };
        public static double[] KnightAt => new double[] { 2.6, 0 };
        /// <summary>His swing: the staff's overhead blow at the head; he steps in from beyond `reach` m. At the brawl, his fists' blow.</summary>
        public const string Swing = "naginataCut";
        public const string Fist = "cross";
        public const double Reach = 1.9;
        // (This port's, 1-2: the web's Edric strikes the bareheaded pupil's skull with all he has, and heals nothing: a beginner was left crippled and without his sword in the lesson.)
        /// <summary>His lesson's blows are pulled: this share of the staff's and his own weight let through (Punch.Pulled; his fists, Punch.Weak), and laid on the body, not the bare head. They bruise.</summary>
        public static double Pulled = 0.04;
        public static string LessonZone = "body";
        /// <summary>The pupil is set up again, whole and armed, when he is this hurt (Wounding.BodyHarm, 0 to 1) in a lesson, or in the knight's own fight; or down, or without the weapon the step needs, this long (s).</summary>
        public const double HurtMost = 0.45, HurtMostKnight = 0.8, DownMost = 8, UnarmedMost = 6;
        /// <summary>The kit the harness puts on him: a tōsei gusoku and its kabuto, the katana in his hands.</summary>
        public const string ArmouredKind = "samuraiTosei";

        /// <summary>The trainee: a ronin with a katana, bareheaded (the sakayaki), middling skill, no hero.</summary>
        public static BodyInputs Trainee(Tables t)
        {
            BodyInputs ronin = BodyInputsClone.Of(t.Body.Presets["ronin"]);
            return BodyInputs.JsWith(ronin, ("style", "katana"), ("name", "Trainee"), ("skill", 0.5), ("hero", false), ("accessories", new string[0]),
                ("look", BodyLook.JsWith(ronin.Look, ("hairStyle", "sakayaki"))));
        }

        /// <summary>His partner: a knight with a training staff.</summary>
        public static BodyInputs Partner(Tables t) => BodyInputs.JsWith(BodyInputsClone.Of(t.Body.Presets["knight"]), ("style", "staff"));

        /// <summary>The knight of the last steps: Edric with his longsword, trained but no master.</summary>
        public static BodyInputs Knight(Tables t) => BodyInputs.JsWith(BodyInputsClone.Of(t.Body.Presets["knight"]), ("style", "longsword"), ("skill", 0.45));

        /// <summary>`{ ...inputs, ...YARD.armoured }`: the trainee once the harness is on him (its crest, the katana in his hands).</summary>
        public static BodyInputs Armoured(BodyInputs inputs) =>
            BodyInputs.JsWith(inputs, ("outfit", BodyOutfit.JsLiteral(("kind", ArmouredKind), ("design", 0.0))), ("accessories", new[] { "crest" }), ("style", "katana"));
    }

    /// <summary>The yard under way (main.js:4640 `yard`, with the page's state it reads): its world, the player's orders, the run, and the rosters it remakes men from.</summary>
    public sealed class YardStage
    {
        private readonly Tables _t;
        public World World;
        public ControlOrders Orders;
        public TutorialRun Run;
        /// <summary>`state.rosters[corner][0]`: the man the yard makes again on a restart (the trainee as he now is: armoured, with his bow).</summary>
        public BodyInputs RedRoster, BlueRoster;

        /// <summary>The page's: a man made over (rebuildFighterView), and the step shown (document.body.dataset.tutorialStep). Null: nothing.</summary>
        public Action<int> Rebuilt;
        public Action<string> StepShown;

        public bool Swinging, Restart, Disarm, Knight, Executed;
        public int EventCursor;
        public double[] LastAt;
        public double? SwingAt;
        public KnightWatch Watch = new KnightWatch();

        public YardStage(Tables t, World world, ControlOrders orders, TutorialRun run)
        {
            _t = t;
            World = world;
            Orders = orders;
            Run = run;
            RedRoster = YardSpec.Trainee(t);
            BlueRoster = YardSpec.Partner(t);
        }

        private Fighter Corner(string corner)
        {
            if (World == null) return null;
            for (int i = 0; i < World.Fighters.Count; i++) if (World.Fighters[i].Corner == corner) return World.Fighters[i];
            return null;
        }

        public Fighter Partner() => Corner("blue");
        public Fighter Trainee() => Corner("red");

        private static int StepAt(string key) => key == null ? -1 : TutorialSteps.IndexOf(TutorialSteps.All, key);

        /// <summary>main.js:4646 yardFrom(key, from): whether the step of `key` comes at or after the step of `from`.</summary>
        private static bool From(string key, string from) => StepAt(key) >= 0 && StepAt(key) >= StepAt(from);

        /// <summary>sim.js thinkStep's `hooks` for the yard (main.js:1094 BOUT_HOOKS): the partner while he is the yard's (not the knight), and his step.</summary>
        public SimHooks Hooks(Action moved = null) => new SimHooks { YardPartner = world => Knight ? null : Partner(), YardStep = (world, partner) => Step(world, partner), Moved = moved };

        /// <summary>main.js:4649 placeYard(): both in their places, facing each other; what the yard watches, from now; the step under way staged again.</summary>
        public void Place()
        {
            Fighter trainee = Trainee(), partner = Partner();
            if (trainee == null || partner == null) return;
            Fighters.PlaceFighter(trainee, YardSpec.TraineeAt[0], YardSpec.TraineeAt[1]);
            Fighters.PlaceFighter(partner, YardSpec.PartnerAt[0], YardSpec.PartnerAt[1]);
            trainee.Yaw = 0;
            partner.Yaw = Math.PI;
            EventCursor = 0;
            LastAt = null;
            Restart = false;
            Knight = false;
            Executed = false;
            Watch = new KnightWatch();
            string step = Run?.Step?.Key;
            if (step == null) return;
            // Dead (or the knight dead other than by the execution) in the knight's steps: back to his first, and he comes on again.
            if (From(step, TutorialSpec.RestartFrom))
            {
                Run.RestartAt(TutorialSpec.RestartFrom);
                return;
            }
            // The lock as it was, from the lock to the let go.
            if (StepAt(step) > StepAt("lock") && StepAt(step) < StepAt("unlock")) Orders.Lock = partner.Id;
            // The step's own staging, again.
            Stage("step:" + step);
            string staged = TutorialSteps.All[StepAt(step)].Stage;
            if (staged != null) Stage(staged);
            // Begun again after the bow was his: the bow given back into his hands, his sword left as the bow's step left it.
            if (step == "shoot" || step == "sidearm") Remake(trainee, BodyInputs.JsWith(RedRoster, ("style", "yumi")), keep: false);
        }

        /// <summary>main.js:4677 yardStep(world, partner): at the guard, evade and brawl steps he closes in and swings; otherwise he stands. A man out starts the yard again.</summary>
        public void Step(World world, Fighter partner)
        {
            Fighter trainee = Trainee();
            if (partner.State == "out" || trainee.State == "out") Restart = true;
            if (Disarm)
            {
                // His sword knocked to the sand at his feet; no sidearm drawn in its place: he must pick it up.
                Disarm = false;
                if (trainee.Weapon?.Held == true)
                {
                    trainee.SidearmDrawn = true;
                    Arms.DropWeapon(world, trainee, "disarmed", new[] { 0, 0.3, 0.6 });
                }
            }
            if (!Swinging || partner.State != "up")
            {
                // Between his swinging lessons he walks back to his mark and stands there.
                double[] home = { YardSpec.PartnerAt[0], partner.X[P.Pelvis * 3 + 1], YardSpec.PartnerAt[1] };
                double away = JsMath.Hypot(home[0] - partner.X[P.Pelvis * 3], home[2] - partner.X[P.Pelvis * 3 + 2]);
                bool going = partner.State == "up" && away > 0.4;
                partner.GoTo = going ? home : null;
                partner.Move = going ? 0.5 : 0;
                return;
            }
            double apart = JsMath.Hypot(trainee.X[P.Pelvis * 3] - partner.X[P.Pelvis * 3], trainee.X[P.Pelvis * 3 + 2] - partner.X[P.Pelvis * 3 + 2]);
            partner.Focus = trainee.Id;
            if (apart > YardSpec.Reach)
            {
                partner.GoTo = Fighters.Point(trainee.X, P.Pelvis);
                partner.Move = 0.7;
                return;
            }
            partner.Move = 0;
            partner.GoTo = null;
            if (partner.Punch == null && world.Time >= (SwingAt ?? 0) && trainee.State == "up")
            {
                IntentFns.ThrowPunch(world, partner, partner.Weapon?.Held == true ? YardSpec.Swing : YardSpec.Fist, YardSpec.LessonZone);
                if (partner.Punch != null) { if (partner.Weapon?.Held == true) partner.Punch.Pulled = YardSpec.Pulled; else partner.Punch.Weak = YardSpec.Pulled; }
                SwingAt = world.Time + TutorialSpec.SwingEvery;
            }
        }

        /// <summary>levelmode/items.js feetFloor(me): the height of the floor under his feet (m).</summary>
        private static double FeetFloor(Fighter me) => Js.Min(me.X[P.LFoot * 3 + 1], me.X[P.RFoot * 3 + 1]) - me.Body.Lengths.Ankle;

        /// <summary>main.js:4713 yardLayBow: the bow laid on the sand, offered (none if laid already, or in his hands or on his back).</summary>
        private void LayBow(World world, Fighter trainee)
        {
            if (trainee.Weapon?.Spec?.Bow == true || (trainee.Stowed.Object as Keep)?.Weapon?.Spec?.Bow == true) return;
            for (int i = 0; world.Debris != null && i < world.Debris.Count; i++) if (world.Debris[i].Offered == true && world.Debris[i].Taken != true) return;
            RiderReach.LayWeapon(world, "yumi", YardSpec.BowAt, offered: true, yaw: 0.4);
        }

        /// <summary>main.js:4720 yardStandKit: the harness stood on its frame (once a world), on the floor his feet are on.</summary>
        private void StandKit(World world, Fighter trainee)
        {
            if (world.KitStands != null && world.KitStands.Count > 0) return;
            // (Its yaw, 0.6, is the view's: the frame's turn on the sand.)
            world.KitStands = new List<KitStand> { new KitStand { Id = 0, X = new[] { YardSpec.StandAt[0], FeetFloor(trainee), YardSpec.StandAt[1] }, Taken = false } };
        }

        /// <summary>main.js:4727 yardRemake(fighter, inputs, { keep }): a man of the yard made over where he stands; kept as the roster's unless `keep` is false.</summary>
        public void Remake(Fighter fighter, BodyInputs inputs, bool keep = true)
        {
            BodyInputs made = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs));
            Revive.ReviveFighter(World, fighter, made, new[] { fighter.X[P.Pelvis * 3], FeetFloor(fighter), fighter.X[P.Pelvis * 3 + 2] }, fighter.Yaw, Revive.ShieldChoice.AsStyled);
            Rebuilt?.Invoke(fighter.Id);
            if (!keep) return;
            if (fighter.Corner == "red") RedRoster = made;
            else BlueRoster = made;
        }

        /// <summary>main.js:4737 yardPutOn(): the trainee in the tōsei gusoku, helmet and all, his swords with it; the stand left empty.</summary>
        public void PutOn()
        {
            Fighter trainee = Trainee();
            Remake(trainee, YardSpec.Armoured(RedRoster));
            trainee.OfferWrestle = false;
            for (int i = 0; World.KitStands != null && i < World.KitStands.Count; i++) World.KitStands[i].Taken = true;
        }

        /// <summary>main.js:4784 isYardArmoured: whether the trainee wears the yard's harness.</summary>
        public static bool IsArmoured(Fighter trainee) => trainee?.Body.Inputs.Outfit?.Kind == YardSpec.ArmouredKind;

        /// <summary>main.js:4746 yardStage(what): what a step needs of the yard as it begins ('step:key', 'finished', or a step's `stage`).</summary>
        public void Stage(string what)
        {
            World world = World;
            Fighter trainee = Trainee(), partner = Partner();
            if (what.StartsWith("step:", StringComparison.Ordinal))
            {
                string key = what.Substring(5);
                StepShown?.Invoke(key);
                Swinging = key == "guard" || key == "evade" || key == "brawl";
                SwingAt = (world?.Time ?? 0) + 1;
                if (trainee != null) trainee.OfferWrestle = key == "brawl";
            }
            else if (what == "finished")
            {
                StepShown?.Invoke("finished");
                Swinging = false;
            }
            else if (what == "disarm") Disarm = true;
            else if (world == null || trainee == null || partner == null) return;
            else if (what == "bow") LayBow(world, trainee);
            else if (what == "brawl")
            {
                // His staff let fall; his fists up (STYLES.ringen).
                if (partner.Weapon?.Held == true) Hands.GoToGrips(world, partner);
            }
            else if (what == "armour")
            {
                StandKit(world, trainee);
                // (Begun again at the armour, after the brawl: he is bare-handed as he left it.)
                if (trainee.Weapon?.Held == true && !IsArmoured(trainee)) Hands.GoToGrips(world, trainee);
            }
            else if (what == "knight")
            {
                if (!IsArmoured(trainee)) PutOn();
                // Edric with his sword, a few strides off, coming on: his own mind from now (Hooks' YardPartner: none to hold him).
                Remake(partner, YardSpec.Knight(_t));
                Fighters.PlaceFighter(partner, YardSpec.KnightAt[0], YardSpec.KnightAt[1]);
                partner.Yaw = Math.PI;
                Knight = true;
                Swinging = false;
                Executed = false;
                Watch = new KnightWatch();
                Orders.Lock = partner.Id;
            }
        }

        private double? _downAt, _unarmedAt;

        /// <summary>
        /// (This port's) Whether the pupil can no longer do his step: crippled, lying there, or without the weapon it needs. Then the yard begins again at the step (Restart),
        /// both men whole and armed, and the card says so. In the steps before "pickUp" and in the knight's he needs a weapon in hand, at the shooting his bow, in hand or slung.
        /// </summary>
        private bool PupilSpent(Fighter trainee)
        {
            string step = Run?.Step?.Key;
            if (step == null || Run.Done || World == null) return false;
            bool knight = From(step, TutorialSpec.RestartFrom);
            bool held = trainee.Weapon?.Held == true;
            bool lacks = step == "shoot" ? !(held && trainee.Weapon.Spec?.Bow == true) && (trainee.Stowed.Object as Keep)?.Weapon?.Spec?.Bow != true
                : (knight || !From(step, TutorialSteps.SecondFrom)) && !held;
            _downAt = trainee.State == "up" ? null : _downAt ?? World.Time;
            _unarmedAt = lacks ? _unarmedAt ?? World.Time : null;
            return Wounding.BodyHarm(_t, trainee) >= (knight ? YardSpec.HurtMostKnight : YardSpec.HurtMost)
                || World.Time - _downAt >= YardSpec.DownMost || World.Time - _unarmedAt >= YardSpec.UnarmedMost;
        }

        /// <summary>main.js:4789 observeYard(): what the tutorial sees of the yard, each frame (the events since the last look read once).</summary>
        public YardSeen Observe()
        {
            World world = World;
            Fighter trainee = Trainee(), partner = Partner();
            double[] at = Fighters.Point(trainee.X, P.Pelvis);
            // Walked: his hips' way over the floor, not their sway (a step's worth a frame at most).
            double walked = LastAt != null && trainee.State == "up" ? Js.Min(0.2, JsMath.Hypot(at[0] - LastAt[0], at[2] - LastAt[2])) : 0;
            LastAt = at;
            var seen = new YardSeen();
            bool putOn = false;
            var blows = new List<double>();
            for (; EventCursor < world.Events.Count; EventCursor += 1)
            {
                SimEvent e = world.Events[EventCursor];
                bool his = e.Fighter == trainee.Id;
                bool byHim = e.Attacker == trainee.Id;
                double? partnerId = partner?.Id;
                // A jump of his own, come down on his feet.
                if (e.Kind == "land" && his) seen.Landed += 1;
                // Met on his guard, his shield, or his blade (a limb on it, or blade on blade).
                if ((e.Kind == "blocked" && e.Defender == trainee.Id) || (e.Kind == "bladeBlock" && byHim) || (e.Kind == "clash" && his && e.Other == null)) seen.Blocked += 1;
                // Out of a blow's way: a step out, or the dive into a roll.
                if (e.Kind == "evade" && his) seen.Evaded += 1;
                if (e.Kind == "diveRoll" && his) seen.Rolled += 1;
                if (e.Kind == "loosed" && byHim) seen.Loosed += 1;
                if (e.Kind == "arrow" && byHim && e.Defender == partnerId) seen.ArrowHits += 1;
                // Bare-handed: a blow landed on him, or a hold taken.
                if ((e.Kind == "landed" || e.Kind == "clinch") && byHim && e.Defender == partnerId) seen.Hits += 1;
                // The knight's blow turned by the trainee's blade; the big one throws him open.
                if (e.Kind == "deflect" && his && e.Attacker == partnerId)
                {
                    seen.Deflected += 1;
                    if (e.Big == true) seen.BigDeflected += 1;
                }
                if (e.Kind == "executionBlow" && byHim && e.Fighter == partnerId) blows.Add(e.Time);
                if (e.Kind == "putOn" && his) putOn = true;
            }
            if (putOn) PutOn();
            if (!Executed && PupilSpent(trainee)) Restart = true;
            // The knight's steps: he is not the yard's to watch for a man out (Step), so here (KnightWatch): the player dead, or the knight dead but
            // not of the execution, and the yard begins again at the knight; dead of it, the finale is done.
            if (Knight && !Executed)
            {
                string verdict = Watch.See(world.Time, blows, partner?.State == "out", partner?.State == "up", trainee.State == "out");
                if (verdict == "executed") Executed = true;
                else if (verdict == "restart") Restart = true;
            }
            double apart = partner != null ? JsMath.Hypot(partner.X[P.Pelvis * 3] - at[0], partner.X[P.Pelvis * 3 + 2] - at[2]) : double.PositiveInfinity;
            Weapon weapon = trainee.Weapon?.Held == true ? trainee.Weapon : null;
            seen.Walked = walked > 0.004 ? walked : 0;
            // (Run: his own run held, on his feet, a stride's worth of ground covered.)
            seen.Ran = trainee.Running == true && trainee.State == "up" && walked > 0.004 ? walked : 0;
            seen.Near = apart < TutorialSpec.NearFrom;
            seen.Locked = Orders.Lock != null;
            seen.Guarding = Orders.Guard;
            // (his sword is knocked away at the next step of the world: until then he has it only by the clock)
            seen.Armed = weapon != null && !Disarm;
            seen.Bow = weapon?.Spec?.Bow == true;
            seen.Sidearm = !trainee.Stowed.IsNullish && weapon != null && weapon.Spec?.Ranged != true;
            seen.Unarmed = weapon == null;
            seen.Armoured = IsArmoured(trainee);
            seen.Executed = Executed;
            // (Out of the execution only: a death of something else is the restart's, not the finale's.)
            seen.FoeOut = Knight && Executed && partner?.State == "out";
            return seen;
        }
    }
}
