// Slice C7.3b (intent): the intent's keys as the source adds them (E4b: the intent is a fresh literal each updateIntent, physics.js:3359, and
// every pose adds its keys after; JSON.stringify writes them in that order), its hands and feet by name, and the stances it holds.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        /// <summary>`intent.key = value` (the caller sets the field): the key logged, last where it is new.</summary>
        internal static void Key(Intent intent, string key) => intent.JsSet(key);

        /// <summary>`intent.key = null` (a JS null, not undefined: the key stays and is written as null).</summary>
        internal static void KeyNull(Intent intent, string key) => intent.JsSet(key);

        /// <summary>`intent[key]` for a point or a direction of the pose.</summary>
        internal static double[] Hand(Intent intent, string key)
        {
            switch (key)
            {
                case "lHand": return intent.LHand;
                case "rHand": return intent.RHand;
                case "lFoot": return intent.LFoot;
                case "rFoot": return intent.RFoot;
                case "lKnee": return intent.LKnee;
                case "rKnee": return intent.RKnee;
                case "lElbow": return intent.LElbow;
                case "rElbow": return intent.RElbow;
                case "bladeDir": return intent.BladeDir;
                case "offBladeDir": return intent.OffBladeDir;
                case "headOffset": return intent.HeadOffset;
                default: throw new NotPortedException("intent." + key + " (no Intent field for it)");
            }
        }

        /// <summary>`intent[key] = value` for a point of the pose, the key logged.</summary>
        internal static void SetHand(Intent intent, string key, double[] value)
        {
            switch (key)
            {
                case "lHand": intent.LHand = value; break;
                case "rHand": intent.RHand = value; break;
                case "lFoot": intent.LFoot = value; break;
                case "rFoot": intent.RFoot = value; break;
                case "lKnee": intent.LKnee = value; break;
                case "rKnee": intent.RKnee = value; break;
                case "lElbow": intent.LElbow = value; break;
                case "rElbow": intent.RElbow = value; break;
                case "bladeDir": intent.BladeDir = value; break;
                case "offBladeDir": intent.OffBladeDir = value; break;
                case "headOffset": intent.HeadOffset = value; break;
                default: throw new NotPortedException("intent." + key + " (no Intent field for it)");
            }
            intent.JsSet(key);
        }

        /// <summary>`{ ...stance, crouch, lean, blade, guardHeight, weight }` (setpoint.js:129 bracePose): a copy, those five set (a spread keeps the key order, the new ones after).</summary>
        internal static Stance StanceWith(Stance stance, double crouch, double lean, double blade, double guardHeight, double weight)
        {
            // (A5a-null-2b: the spread copies the stance's own keys in their order, its key log copied (Stance.Copy), then sets the five, a new
            // one last; `{ ...undefined }` has no keys. A stance with no log, made by code not yet logged, gives a copy with none, as before.)
            Stance copy;
            if (stance != null) copy = stance.Copy();
            else
            {
                copy = new Stance();
                copy.JsKeysFrom();
            }
            copy.Crouch = crouch;
            copy.JsSet("crouch");
            copy.Lean = lean;
            copy.JsSet("lean");
            copy.Blade = blade;
            copy.JsSet("blade");
            copy.GuardHeight = guardHeight;
            copy.JsSet("guardHeight");
            copy.Weight = weight;
            return copy;
        }

        /// <summary>stancefit.js STANCE_FIT: the source's numbers (StanceFitTable's defaults). No Tables slot holds the instance yet (D17), so one per call.</summary>
        internal static StanceFitTable StanceFit(World world) => new StanceFitTable();
    }
}
