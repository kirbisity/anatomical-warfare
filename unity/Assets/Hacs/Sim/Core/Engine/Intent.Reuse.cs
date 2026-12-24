// An intent emptied to be made again in place (Physics/PoseRoom.cs). Every field of Intent is set here: StepAllocationTests holds the list to the class.
namespace Hacs.Sim.Engine
{
    public sealed partial class Intent
    {
        /// <summary>As <c>new Intent()</c> leaves it: no value, no key log.</summary>
        internal void Blank()
        {
            _keyLog = null;
            _jsKeyMask0 = _jsKeyMask1 = 0;
            StoredStance = null;
            StoredTwist = StoredLean = StoredDip = StoredShift = StoredWeaponReach = StoredBank = null;
            StoredSway = StoredHipRoll = StoredHipYaw = StoredKneeOut = StoredRunArms = StoredRoll = null;
            StoredHeadOffset = StoredBladeDir = StoredOffBladeDir = StoredRHand = StoredLHand = null;
            StoredLKnee = StoredLFoot = StoredRKnee = StoredRFoot = StoredLElbow = StoredRElbow = null;
            StoredGuardOffset = null;
            StoredGuardTight = StoredTwoHanded = StoredWindingUp = StoredSwinging = StoredOffWindingUp = StoredOffSwinging = StoredCheck = null;
            StoredWeaponArms = null;
            StoredOffArm = StoredPolearmRear = StoredShieldArm = null;
            StoredReachOut = null;
            LAgainst = RAgainst = null;
        }
    }
}
