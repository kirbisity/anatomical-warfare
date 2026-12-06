// Slice C7.3b (intent): src/physics/setpoint.js, a spear or a pike set for horse (WORLD.mount.setPoint): whether he can, asking for it, the
// stance's lines in his own frame, its easing in and out each step, what it forbids, his turn braced, the thrust it lands as and its pose.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class SetPoint
    {
        /// <summary>setpoint.js:7 BRACE_SWING (rad): how far the shaft swings off his line to a horse he aims at.</summary>
        private const double BraceSwing = 0.4;

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>setpoint.js:10 listed(weapon): the weapon as listed (not as its grip now holds it, physics/polegrip.js).</summary>
        private static WeaponSpec Listed(Weapon weapon) => weapon.GripBase ?? weapon.Spec;

        /// <summary>setpoint.js:15 canSetForHorse(fighter): on his feet, not riding, a weapon marked for it in his hands.</summary>
        public static bool CanSetForHorse(Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || (JsTruth.Of(weapon.Spec.Ranged) && JsTruth.Of(weapon.Spec.FiresOnce) && weapon.Spent != true) || !JsTruth.Of(Listed(weapon).SetsForHorse)) return false;
            return fighter.State == FighterStates.Up && fighter.Mount == null && fighter.Crawling != true && fighter.Netted == null && fighter.Climbing == null && fighter.Jump == null && fighter.Clinch == null;
        }

        /// <summary>setpoint.js:22 askBrace(fighter, on): ask to set the weapon for horse or to come out of it; false if he cannot set it.</summary>
        public static bool AskBrace(Fighter fighter, bool on)
        {
            if (on && !CanSetForHorse(fighter)) return false;
            if (!on && fighter.Brace == null) return false;
            if (fighter.Brace == null)
            {
                fighter.Brace = new Brace { Share = 0, Want = false, Set = false };
                fighter.JsSet("brace");
            }
            fighter.Brace.Want = on;
            return true;
        }

        /// <summary>setpoint.js:31 braceShare(fighter): how far into the stance he is (0..1).</summary>
        public static double BraceShare(Fighter fighter) => fighter.Brace?.Share ?? 0;

        /// <summary>setpoint.js:36 braceWanted(fighter): whether he means to be set.</summary>
        public static bool BraceWanted(Fighter fighter) => fighter.Brace != null && fighter.Brace.Want;

        /// <summary>setpoint.js:46 braceLines' answer: the butt, the shaft's pointing, the hands, the feet, and the grip (`lead`).</summary>
        public sealed class BraceLines
        {
            public double[] Butt;
            public double[] Dir;
            public double[] Main;
            public double[] Off;
            public double[] LeadFoot;
            public double[] RearFoot;
            public double Lead;
        }

        /// <summary>setpoint.js:46 braceLines(fighter): the stance's lines in his own frame (m; x ahead, y up, z to his left).</summary>
        public static BraceLines LinesOf(World world, Fighter fighter)
        {
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            WeaponSpec spec = Listed(fighter.Weapon);
            double whole = N(spec.Length) + N(spec.Handle);
            double[] leadFoot = { 0.27 * H, L.Ankle, 0.07 * H };
            double[] rearFoot = { -0.4 * H, L.Ankle, -0.1 * H };
            double[] butt = { rearFoot[0] + 0.06 * H, 0.03, rearFoot[2] + 0.05 * H };
            double rise = Js.Min(0.8, Js.Max(0.25, JsMath.Asin(Js.Min(1, (world.Tables.Config.World.Mount.SetPoint.Aim - butt[1]) / whole))));
            double[] aim = fighter.BraceAim != null ? Yaw.Rotate(new[] { fighter.BraceAim[0] - fighter.Root[0], 0, fighter.BraceAim[2] - fighter.Root[1] }, -fighter.Yaw) : null;
            double ahead = aim != null && aim[0] > 0.5 ? Js.Max(-BraceSwing, Js.Min(BraceSwing, JsMath.Atan2(aim[2] - butt[2], aim[0] - butt[0]))) : JsMath.Atan2(-butt[2], whole);
            double[] dir = V3.Normalize(new[] { JsMath.Cos(rise) * JsMath.Cos(ahead), JsMath.Sin(rise), JsMath.Cos(rise) * JsMath.Sin(ahead) });
            double most = whole - (N(spec.Length) - N(spec.StrikeFrom)) - 0.15;
            double behind = Js.Min(most, Js.Max(0.3, (0.17 * H - butt[0]) / Js.Max(0.2, dir[0])));
            double[] main = V3.Add(butt, V3.Scale(dir, behind));
            double[] off = V3.Add(main, V3.Scale(dir, spec.Spacing ?? 0.5));
            return new BraceLines { Butt = butt, Dir = dir, Main = main, Off = off, LeadFoot = leadFoot, RearFoot = rearFoot, Lead = whole - behind };
        }

        /// <summary>
        /// setpoint.js:76 stepBrace(fighter, dt): each step the stance eased in or out, the grip slid to it; all of it gone at once if he can no
        /// longer hold it.
        /// </summary>
        public static void StepBrace(World world, Fighter fighter, double dt)
        {
            Brace brace = fighter.Brace;
            if (brace == null) return;
            Weapon weapon = fighter.Weapon;
            if (!CanSetForHorse(fighter))
            {
                if (weapon != null) SetBraceLead(weapon, null);
                fighter.Brace = null;
                fighter.JsSetUndefined("brace");
                return;
            }
            CfgWorldMountSetPoint spec = world.Tables.Config.World.Mount.SetPoint;
            brace.Share = Js.Max(0, Js.Min(1, brace.Share + (brace.Want ? dt / spec.Into : -dt / spec.Out)));
            brace.Set = brace.Want && brace.Share >= 1 && fighter.Punch == null;
            SetBraceLead(weapon, brace.Want ? LinesOf(world, fighter).Lead : (double?)null);
            if (!brace.Want && brace.Share == 0)
            {
                fighter.Brace = null;
                fighter.JsSetUndefined("brace");
            }
        }

        /// <summary>`weapon.braceLead = value` (undefined for null).</summary>
        private static void SetBraceLead(Weapon weapon, double? value)
        {
            weapon.BraceLead = value;
            if (value.HasValue) weapon.JsSet("braceLead");
            else weapon.JsSetUndefined("braceLead");
        }

        /// <summary>setpoint.js:98 braceForbids(fighter, spec, defence = false): whether the stance forbids this (every defence, every move but a short jab).</summary>
        public static bool BraceForbids(World world, Fighter fighter, MoveSpec spec, bool defence = false)
        {
            if (fighter.Brace == null) return false;
            if (defence) return true;
            if (fighter.Player != true && fighter.BraceCharged == true) return true;
            return !(spec?.Kind == "strike" && spec.Mode == "thrust" && spec.Path == "blade" && (spec.Depth ?? 1) <= world.Tables.Config.World.Mount.SetPoint.Jab);
        }

        /// <summary>setpoint.js:106 braceTurn(fighter, change): his heading's turn this step, braced: `turn` as fast.</summary>
        public static double BraceTurn(World world, Fighter fighter, double change)
        {
            double share = BraceShare(fighter);
            return share > 0 ? change * (1 - share * (1 - world.Tables.Config.World.Mount.SetPoint.Turn)) : change;
        }

        /// <summary>
        /// setpoint.js:112 SET_POINT_MOVE = { ...MOVES.spearThrust, set: true }: the thrust the set point lands as (mounted.js setPointsOnHorses). A
        /// copy of the move made each call (the source makes one at load); its `set` key has no MoveSpec field (needs/c7-3b.md), which nothing reads.
        /// </summary>
        public static MoveSpec SetPointMove(Tables t) => t.Moves.All["spearThrust"].Copy();

        /// <summary>setpoint.js:118 bracePose(fighter, intent): the stance blended in by how far in he is (the lunge's feet, the hips down, the hands low on the shaft).</summary>
        public static void BracePose(World world, Fighter fighter, Intent intent)
        {
            double share = BraceShare(fighter);
            if (share <= 0 || fighter.Weapon == null || !fighter.Weapon.Held) return;
            double s = share * share * (3 - 2 * share);
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            BraceLines lines = LinesOf(world, fighter);
            PoseTable pose = world.Tables.Pose.Pose;
            Stance stance = intent.Stance;
            double width = stance != null ? stance.Width : 1;
            intent.LFoot = V3.Lerp(intent.LFoot ?? new[] { pose.LeadFoot[0] * H * width, L.Ankle, pose.LeadFoot[1] * H * width }, lines.LeadFoot, s);
            IntentFns.Key(intent, "lFoot");
            intent.RFoot = V3.Lerp(intent.RFoot ?? new[] { pose.RearFoot[0] * H * width, L.Ankle, pose.RearFoot[1] * H * width }, lines.RearFoot, s);
            IntentFns.Key(intent, "rFoot");
            intent.Stance = IntentFns.StanceWith(stance, Lerp(stance != null ? stance.Crouch : pose.Crouch, 0.19, s), Lerp(stance != null ? stance.Lean : pose.ForwardLean, 0.5, s),
                Lerp(stance != null ? stance.Blade : pose.BladeAngle, 0.55, s), Lerp(stance != null ? stance.GuardHeight : 0, 0, s), Lerp(stance?.Weight ?? 0, 0, s));
            IntentFns.Key(intent, "stance");
            intent.Shift = Lerp(intent.Shift ?? 0, 0.05, s);
            IntentFns.Key(intent, "shift");
            intent.Twist = Lerp(intent.Twist ?? 0, 0, s);
            IntentFns.Key(intent, "twist");
            intent.Dip = Lerp(intent.Dip ?? 0, 0, s);
            IntentFns.Key(intent, "dip");
            if (fighter.Punch != null) return;
            Weapon weapon = fighter.Weapon;
            string main = weapon.Main + "Hand";
            string off = weapon.Off + "Hand";
            double[] mainAt = IntentFns.Hand(intent, main);
            if (mainAt != null) IntentFns.SetHand(intent, main, V3.Lerp(mainAt, lines.Main, s));
            double[] offAt = IntentFns.Hand(intent, off);
            if (offAt != null && intent.TwoHanded == true) IntentFns.SetHand(intent, off, V3.Lerp(offAt, lines.Off, s));
            if (intent.BladeDir != null)
            {
                intent.BladeDir = V3.Normalize(V3.Lerp(intent.BladeDir, lines.Dir, s));
                IntentFns.Key(intent, "bladeDir");
            }
            intent.WeaponReach = null;
            IntentFns.KeyNull(intent, "weaponReach");
        }

        private static double Lerp(double a, double b, double s) => a * (1 - s) + b * s;
    }
}
