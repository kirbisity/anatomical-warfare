// Objects a man makes again and again, one of each kept by what holds them (allocation lane, Unity's own). All private: no snapshot, probe or copy of a man
// reads them, and AsHalf gives a man's part none of his.
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        /// <summary>
        /// He marches at ease under an Advance (CommandFns.MarchAtEase: no enemy near), and carries a long weapon upright. Said anew each time he thinks of his order, so nothing keeps it.
        /// </summary>
        internal bool MarchesAtEase;

        /// <summary>The man he means to close with and wrestle, by id; NaN: none (AiFns.GoesToGrips).</summary>
        internal double ClosesOn = double.NaN;

        /// <summary>A shooter with nothing left to shoot has left his place in the ranks for the fight beside it, and when he looks again whether to (AiFns.JoinsTheFight).</summary>
        internal bool Joins;
        internal double JoinsLookAt = double.NegativeInfinity;

        /// <summary>
        /// The place ([x, z]) an order sends him to while his think fights the enemy who is on him: his feet go there, his hands are the fight's (CommandFns.KeepWay). Said by ObeyOrder, taken by
        /// KeepPlace after the same think.
        /// </summary>
        internal double[] WayTo;

        /// <summary>The serial of the order whose place he has come to and not left since (CommandFns.HasCome); NaN: none.</summary>
        internal double CameUnder = double.NaN;

        /// <summary>
        /// How far he stands at ease, 0 (his guard's stance) to 1: a man on his feet with nothing to do and no foe near (IntentFns.EaseRest); and how far off the nearest foe is as
        /// his guard has it (m: from where that man will be by the time a guard is up; 0: he is not to let it down), noted by IntentFns.RunCarry each step.
        /// </summary>
        internal double Rest, ClearFor;
        /// <summary>Whether he is settling to his ease this step (<see cref="Rest"/> rising), not waking from it: IntentFns.EaseRest.</summary>
        internal bool Settling;

        /// <summary>How far his other hand is drawn onto the weapon both hold, 0 to 1 (-1: not yet drawn at all), and his body's points as they are drawn then: Physics/HandsDrawn.cs. Nothing in the fight reads them.</summary>
        internal double HandDrawn = -1;
        internal double[] DrawnJoints;
        /// <summary>Which hand that is, and how far from where it is (m).</summary>
        internal bool HandDrawnLeft;
        internal double[] HandDrawnBy;

        /// <summary>The last stroke shown to him and given up, when, and where it was coming from (world): Physics/Feints.cs.</summary>
        internal Punch Shown;
        /// <summary>The move his own feint showed, till his next blow is chosen (ai.js decide).</summary>
        internal string AiFeintMove;
        internal double ShownAt, ShownPress = double.NaN;
        internal double[] ShownPoint;

        /// <summary>How far he has settled on one leg, 0 to 1: at ease and going nowhere (IntentFns.EaseRest). A man held on his way stands upright with his weapon carried, on both feet.</summary>
        internal double RestsLeg;

        /// <summary>A man begins as he has been standing: with no foe near, at ease from his first step, not coming down from a guard nobody asked of him. 0: no step yet; 1: his hands have begun (IntentFns.RunCarry); 2: his stance too (IntentFns.EaseRest).</summary>
        internal byte Began;

        /// <summary>How far he runs with his long weapon sloped in the one hand, 0 (in both, as a charge has it) to 1: a run with no foe near (IntentFns.EaseSlope).</summary>
        internal double Slopes;
        /// <summary>Which of the two he is at (<see cref="Slopes"/> goes there).</summary>
        internal bool Sloping;

        /// <summary>What his own muscles pushed each elbow and hand with this substep, over what holds it up (kg m/s, by particle: Motors.Integrate); none while they are limp. Read by Solver.MoveApart.</summary>
        internal readonly double[] ArmPush = new double[P.Count * 3];

        // How far under his standing height his hips were last asked to be (m), and how far his trunk to lean over them (rad): IntentFns.HipsAtLegSpeed moves
        // both at his legs' speed. NaN: not yet asked.
        // (How flat a man on hands and knees has gone under what hangs over him: 0 on his knees, 1 on his belly. Physics/Roots.cs CrawlUnder.)
        internal double CrawlLow;
        /// <summary>How far he lies down of his own will while he creeps and does not go anywhere (0: on hands and knees, 1: flat on his belly): a story's (StoryMinds.LiesStill). Nothing else sets it.</summary>
        public double CrawlRest;
        /// <summary>Where his head turns as he lies so (-1 right to 1 left).</summary>
        public double CrawlLooks;
        // (Creeping: how high the lowest thing over him or close before him hangs over his floor, m.)
        internal double CrawlClear = double.PositiveInfinity;
        /// <summary>How far he stoops under a low lintel, beam or ceiling: 0 as he walks, 1 as low as a man goes on his feet (Physics/Intent.LowOver.cs); and how high that hangs over his floor (m; Infinity: nothing).</summary>
        public double Stoops { get; internal set; }
        public double LowOver { get; internal set; } = double.PositiveInfinity;
        /// <summary>How far his helmet's bowl stands over his crown, and the highest thing on it (m): what he reckons with under a lintel, and what he forgets. NaN: not yet asked; 0: bare, or it is off.</summary>
        public double HelmetHigh { get; internal set; } = double.NaN;
        public double CrestHigh { get; internal set; } = double.NaN;
        // (When he next looks up.)
        internal double LooksUp;
        internal double HipsDrop = double.NaN, HipsLean = double.NaN;
        // (How high his floor was when the stage of getting up he is in began, m: its points are heights over that floor, Physics/Rising.cs Fallen. NaN: none.)
        internal double RiseFloor = double.NaN;

        // (Getting up in a fight with weapons, AiFns.LooksToHimselfRising: the enemy whose blow is coming at him, -1 none, and when he has seen it. And how far round he rolls away from him, rad about his
        // trunk, 0: he does not, and the way over the floor it takes him, [x, z] m: Rising.RollAway.)
        internal double RisingFoe = -1, RisingFoeAt;
        internal double RollsRound, RollsX, RollsZ;

        /// <summary>He has no footing and swims (a stage's water, Game/Level/StageWade.cs, sets it each step; nobody in a battle): his arms stroke (IntentFns.SwimPose).</summary>
        internal bool Swims;

        /// <summary>A stage's man with nothing on his mind (Game/Level/StageCalm.cs sets it; nobody in a battle): standing he stands at ease however near the man he has not noticed is (IntentFns.EaseRest).</summary>
        internal bool Calm;

        // (Physics/NeckHold.cs.) Who has him by the neck; the blood in his head, 1 (enough) down to 0 (he faints) and under it; that he has fainted for want of it; that his throat is cut: no sound comes
        // out of him. And when he last kicked out under the hold, and with which foot.
        internal Fighter NeckHeldBy;
        public double BrainBlood { get; internal set; } = 1;
        public bool Choked { get; internal set; }
        public bool ThroatOpen { get; internal set; }
        public double KickedAt { get; internal set; } = double.NegativeInfinity;
        internal bool KicksLeft;
        /// <summary>The great vessels at the front of his neck are cut through: none of their blood comes to his head.</summary>
        internal bool NeckCut;
        /// <summary>He has put his blade by to take a man by the neck (it is in Stowed).</summary>
        internal bool PutBy;

        // The bodies a limp man lay on in his last step awake (Contacts.PushApart: another's trunk, shoulders or head under his), two at most,
        // and how long he has been awake since he was woken out of being gone (Solver.Rouse; s, NaN: never woken): asleep, he is held still
        // only while what holds him up is.
        internal Fighter RestsOnA, RestsOnB;
        internal double RousedFor = double.NaN;

        internal void RestOn(Fighter other)
        {
            if (ReferenceEquals(RestsOnA, other) || ReferenceEquals(RestsOnB, other)) return;
            if (RestsOnA == null) RestsOnA = other;
            else RestsOnB = other;
        }

        private List<JointAtLimit> _limitSlots;

        /// <summary>
        /// The object for the joint noted next in atLimits (correctJoint), by its place there: the list is emptied every substep (stopAtLimits), so a place's
        /// object is free again by the time the place is.
        /// </summary>
        internal JointAtLimit LimitSlot()
        {
            _limitSlots ??= new List<JointAtLimit>();
            int at = AtLimits.Count;
            while (_limitSlots.Count <= at) _limitSlots.Add(new JointAtLimit { Normal = new double[3] });
            return _limitSlots[at];
        }

        // In the saddle, what carries him, how fast his root goes and where it is, made at every substep (Mounted.SeatRider): one of two of each, never the one he holds.
        private double[] _carrierA, _carrierB, _seatedVelocityA, _seatedVelocityB, _seatedRootA, _seatedRootB;

        internal double[] NextCarrier()
        {
            if (_carrierA == null) { _carrierA = new double[3]; _carrierB = new double[3]; }
            return ReferenceEquals(Carrier, _carrierA) ? _carrierB : _carrierA;
        }

        internal double[] NextSeatedVelocity(double x, double z) => Two(ref _seatedVelocityA, ref _seatedVelocityB, RootVelocity, x, z);
        internal double[] NextSeatedRoot(double x, double z) => Two(ref _seatedRootA, ref _seatedRootB, Root, x, z);

        private static double[] Two(ref double[] a, ref double[] b, double[] held, double x, double z)
        {
            if (a == null) { a = new double[2]; b = new double[2]; }
            double[] into = ReferenceEquals(held, a) ? b : a;
            into[0] = x;
            into[1] = z;
            return into;
        }

        // What his steps sound of (SoundLog.ArmourOf), and the kit it was read of: read again when any of it is another object.
        private bool _armourHeard;
        private string _armourSound;
        private object _armourGear, _armourInputs, _armourOutfit, _armourAccessories;

        internal string ArmourSound(Tables t, MemoTables memo)
        {
            object gear = Body.Gear, inputs = Body.Inputs, outfit = Body.Inputs?.Outfit, accessories = Body.Inputs?.Accessories;
            if (!_armourHeard || _armourGear != gear || _armourInputs != inputs || _armourOutfit != outfit || _armourAccessories != accessories)
            {
                _armourSound = SoundLog.ArmourOf(t, memo, this);
                _armourGear = gear;
                _armourInputs = inputs;
                _armourOutfit = outfit;
                _armourAccessories = accessories;
                _armourHeard = true;
            }
            return _armourSound;
        }
    }

    public sealed partial class Clinch
    {
        /// <summary>A hold on the neck from behind, not a clinch (Physics/NeckHold.cs); null: a clinch.</summary>
        public Hacs.Sim.Physics.NeckGrip Neck { get; internal set; }
    }

    public sealed partial class Prop
    {
        private double[] _worn;

        /// <summary>The array for where it is while it is on his head: its own, written over every step.</summary>
        internal double[] Worn => _worn ??= new double[3];
    }

    public sealed partial class Foot
    {
        private Step _step;
        private double[] _stepFrom, _stepRel, _landA, _landB;

        /// <summary>This foot's step object, emptied: asked for only when the foot has no step (its last one is over).</summary>
        internal Step NextStep()
        {
            Step step = _step ??= new Step();
            step.From = step.To = step.Rel = null;
            step.T = step.Seconds = 0;
            step.FloorFrom = step.FloorTo = step.Lift = null;
            step.Retarget = step.Early = false;
            step.Clear = null;
            return step;
        }

        internal double[] StepFrom => _stepFrom ??= new double[3];
        internal double[] StepRel => _stepRel ??= new double[2];

        /// <summary>The array to lay a landing in: one of two of its own, never the one it is planted at (which was the last landing).</summary>
        internal double[] NextLanding()
        {
            if (_landA == null) { _landA = new double[3]; _landB = new double[3]; }
            return ReferenceEquals(Planted, _landA) ? _landB : _landA;
        }
    }
}
