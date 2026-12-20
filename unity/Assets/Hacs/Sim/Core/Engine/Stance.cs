// The census Stance (world.fighters[].intent.stance, Fighter.Fields.g.cs: gen-shape's) is the one C# class of the JS kind "a stance"
// (engine-review RULING-6 R6.1): STYLES[style].stance (gen-moves reads it into this class), WORLD.walk.stance and WORLD.runMode.stance
// (gen-config KINDS), and every stance code makes from one (stancefit.js fitStance's `{ ...stance }`, physics.js blendStance's
// `{ ...from }`). This file holds its hand-written members (unity/ENGINE-DESIGN.md 5.1: a generated class's own go in a file of their own).
//
// An absent core number (blade, crouch, width, lean, guardHeight: `double`) is NaN, the snapshot codec's convention for a census double
// (RULING-6 R6.3); a table stance holds all five (gen-moves' reader throws on one lacking any). Which keys a stance holds, and in which
// order, is its key log where it has one (JsKeyLog.cs).
namespace Hacs.Sim.Engine
{
    public sealed partial class Stance
    {
        /// <summary>
        /// JS <c>{ ...stance }</c>: a shallow copy, its own keys the original's in their order (the key log copied, never shared); <c>lunge</c>
        /// and <c>guard</c> are the original's objects (shared, as a spread shares them).
        /// </summary>
        public Stance Copy()
        {
            // (Every field, one by one: MemberwiseClone is a runtime call, and a man's stance is copied each step.)
            var copy = new Stance
            {
                Blade = Blade, Crouch = Crouch, Width = Width, Lean = Lean, GuardHeight = GuardHeight,
                StoredStagger = StoredStagger, StoredEven = StoredEven, StoredWeight = StoredWeight, StoredLunge = StoredLunge, StoredGuard = StoredGuard,
                _jsKeyMask0 = _jsKeyMask0, _keyLog = _keyLog,
            };
            if (_keyLog != null)
            {
                copy._keyLog = _keyLog.Copy();
            }
            return copy;
        }
    }
}
