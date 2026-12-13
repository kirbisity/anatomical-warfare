// The engine contract's view of a fight (ENGINE-ARCHITECTURE.md 9.2, slice K1; ENGINE-ROADMAP.md 4.3 item 1): a fighter's visible state, what he
// holds and wears, the horse he rides, the bout's clock and events, as presentation reads them (first reader: slice B2's frame producer,
// Core/Game/Frames). Presentation code reads these interfaces, never `Fighter`, `World` or `Horse`. This file is the contract alone: interfaces and
// plain types naming no engine type but `SimEvent` (K2's), so K1 moves it into the contract's own module (Core/Contract, Hacs.Sim.Contract: the
// map's D1) unchanged. RACE's implementations are Engine/Views.cs; the producer stays in Hacs.Game (it carries HACS's viewer format, its drama
// and its hit-feel constants, which the contract must not know). Tests/ContractArchitectureTests.cs holds both lines. The views a member here
// names may live in files of their own beside this one (ArmsViews.cs: how a weapon is held; OrderViews.cs: the orders): the contract is this file
// and the files of the views it reaches.
//
// The rules a member keeps (the engine director's review 1, F2 and F3):
// - one view per sub-object (the arena, the rig, what is worn), never its fields flattened onto IFighterView;
// - a look is the content's own record (a TableRecord: Foundation's records, section 1's map), read by the game by its keys, never a look field
//   named one by one here;
// - never the engine's state itself: a list of numbers is handed out read-only (IReadOnlyList), and a view is compared by its id, never as an object;
// - RACE's optional facts (9.2: bleeding, wounds, a broken bone, lost limbs, pain and shock) are members that may be absent: a nullable number,
//   a null list. A second core gives what it has and null for the rest.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>A fight as presentation sees it: its arena, its men, its mounts, its clock and its event stream.</summary>
    public interface IBoutView
    {
        /// <summary>The bout's clock (s): world.time.</summary>
        double Time { get; }
        /// <summary>The floor the bout is fought on (world.arena, world.place).</summary>
        IArenaView Arena { get; }
        /// <summary>The men, in the fight's order (an index is a man's id where the source makes it so).</summary>
        IReadOnlyList<IFighterView> Men { get; }
        /// <summary>The mounts, in the fight's order.</summary>
        IReadOnlyList<IMountView> Mounts { get; }
        /// <summary>The event stream, in the order the engine logged it.</summary>
        IReadOnlyList<SimEvent> Events { get; }
        /// <summary>Where a man's shield is now, as the engine strikes it (physics.js shieldDisc); null if he has none.</summary>
        ShieldFace ShieldFaceOf(IFighterView man);
        /// <summary>What a man wears, as the engine dresses him from his inputs (outfits.js outfitOf and its kin).</summary>
        IWornView WornBy(IFighterView man);
        /// <summary>What his face shows of what is happening to him: the facts it reads (his blood up, fear, a charge, blows and harm, his breath).</summary>
        IMoodView MoodOf(IFighterView man);
        /// <summary>The made face the man wears (the face customiser's: a plain object of the cast's choices), or null. Drawn only, never read by the fight; optional.</summary>
        Hacs.Sim.Foundation.OrderedMap<string, JsValue> MadeFaceOf(IFighterView man);

        /// <summary>The orders the sides are under (world.commands, world.groupCommands: OrderViews.cs).</summary>
        IOrdersView Orders { get; }
    }

    /// <summary>The floor: its half extents (m), whether it is a roped ring, and the place's key (world.place; null for none).</summary>
    public interface IArenaView
    {
        double HalfX { get; }
        double HalfZ { get; }
        bool Ring { get; }
        string Place { get; }
    }

    /// <summary>A fighter's visible state (9.2: side and identity, the rig's joints, what is held and worn, state, what he is doing, stamina).</summary>
    public interface IFighterView
    {
        /// <summary>His id (fighter.id).</summary>
        int Id { get; }
        /// <summary>His side: 'red' or 'blue' (fighter.corner).</summary>
        string Side { get; }
        /// <summary>'up', 'rising', 'down' or 'out' (fighter.state).</summary>
        string Condition { get; }
        /// <summary>The rig's 15 joints (body.js P's order), x y z each, in metres (fighter.x), read-only.</summary>
        IReadOnlyList<double> Joints { get; }
        /// <summary>The radius (m) of each joint's particle (fighter.radius, P's order), read-only.</summary>
        IReadOnlyList<double> Radii { get; }
        /// <summary>His body as it was built (body.js buildBody): the rig's proportions and the inputs it was built from.</summary>
        IRigView Rig { get; }
        /// <summary>The weapon of his main hand, or null (fighter.weapon).</summary>
        IHeldView MainHeld { get; }
        /// <summary>The weapon of his off hand, or null (fighter.offWeapon).</summary>
        IHeldView OffHeld { get; }
        /// <summary>The shield on his arm, or null (fighter.shield).</summary>
        IShieldView ShieldWorn { get; }
        /// <summary>The id of the mount he sits on now, or null (fighter.mount.id).</summary>
        int? RidingId { get; }
        /// <summary>The move he is making, or null (fighter.punch.type: moves.js MOVES' key).</summary>
        string Move { get; }
        /// <summary>How far into the move (s), or null with none (fighter.punch.t).</summary>
        double? MoveTime { get; }
        /// <summary>The defence he holds, or null (fighter.defence.name).</summary>
        string Defence { get; }
        /// <summary>Stamina, 0 to 1 (fighter.stamina).</summary>
        double Stamina { get; }
        /// <summary>His particles' velocities, three a particle in P's order (fighter.v), read-only.</summary>
        IReadOnlyList<double> Velocities { get; }
        /// <summary>When each particle was last hit, s (fighter.hitAt, P's order), read-only.</summary>
        IReadOnlyList<double> HitAt { get; }
        /// <summary>The arm of his side he is commanded in ('foot', 'shot', 'horse': fighter.commandArm, command.js groupOf), or null.</summary>
        string CommandArm { get; }

        // ---- RACE's optional facts (absent: null) ----
        /// <summary>The share of his blood lost (fighter.bloodLost), or null.</summary>
        double? BloodLost { get; }
        /// <summary>The bones broken (fighter.broken), or null.</summary>
        IEnumerable<string> BrokenBones { get; }
        /// <summary>When he died (fighter.diedAt: killed, drowned or bled out; null: not dead, however he is `out`).</summary>
        double? DiedAt { get; }
        /// <summary>The way he faces, radians about the vertical (fighter.yaw: 0 faces +x, a positive turn brings his left, +z, forward).</summary>
        double Yaw { get; }
    }

    /// <summary>A body as built (body.js buildBody; ENGINE-ARCHITECTURE.md 9.1's Rig): its proportions, and the inputs it was built from.</summary>
    public interface IRigView
    {
        /// <summary>The inputs the body was built from (body.inputs: the content's own record, whole, its keys in the order they were made).</summary>
        /// <remarks>Leaves the contract at K1, when Outfits moves to Hacs.Content: the game reads its own content's record (the engine director's
        /// review 4, C1). Not the contract's for a second reader to take.</remarks>
        TableRecord Inputs { get; }
        /// <summary>Height (m, body.heightM), stature (m, body.statureM), muscle (kg, body.muscleKg), body mass (kg, body.bodyMassKg).</summary>
        double HeightM { get; }
        double StatureM { get; }
        double MuscleKg { get; }
        double BodyMassKg { get; }
        /// <summary>Mass (kg, body.massKg), fat (kg, body.fatKg) and the fat-free mass index (body.ffmi): what the body's base shape reads
        /// (loftbody.js baseWasting, baseNeckGirth, baseFrame, baseFamilyWeights).</summary>
        double MassKg { get; }
        double FatKg { get; }
        double Ffmi { get; }
        /// <summary>How thick the neck is for the body (body.neckIndex) and the body mass index (body.composition.bmi).</summary>
        double NeckIndex { get; }
        double Bmi { get; }
        /// <summary>A length of the rig (m) by body.lengths' key ('trunk', 'headRadius', 'wristToFist' ...).</summary>
        double Length(string name);
        /// <summary>A segment by body.segments' key ('trunk', 'lUpperArm' ...), or null.</summary>
        IRigSegmentView Segment(string name);
    }

    /// <summary>A segment of the rig: its radii (m) to the muscle and to the skin, and its tissue's shares (segment.tissue).</summary>
    public interface IRigSegmentView
    {
        double MuscleRadius { get; }
        double SkinRadius { get; }
        double Muscle { get; }
        double Fat { get; }
    }

    /// <summary>What a man wears, as the engine dresses him (outfits.js outfitOf(inputs) and its kin): keys and the content's own records.</summary>
    public interface IWornView
    {
        /// <summary>The look he is drawn in (outfitOf(inputs).look: the design with its helmet, arms, finish and paint), the content's own record; or null.</summary>
        /// <remarks>Leaves the contract at K1, when Outfits moves to Hacs.Content: the game asks its pack, not the bout (review 4, C1).</remarks>
        TableRecord Look { get; }
        /// <summary>His fists are gloved (outfits.js glovedFists).</summary>
        bool Gloved { get; }
        /// <summary>His faction's key (outfits.js factionOf).</summary>
        /// <remarks>Content's, not the engine's: leaves the contract at K1, when Outfits moves to Hacs.Content and the game calls its own content
        /// with Rig.Inputs (review 4, C1). A second game has no factions.</remarks>
        string Faction { get; }
        /// <summary>The weapon at his belt, or null (loadout.js resolveArms(inputs).second).</summary>
        string Second { get; }
    }

    /// <summary>
    /// What a man's face shows of what is happening to him (faceexpr.js situationTargets and chargeShare; exprrecord.mjs rigTargets, face.js
    /// update's targets), each a fact of the fight. A view of its own (F2: one view per sub-object), got from the bout (IBoutView.MoodOf).
    /// </summary>
    public interface IMoodView
    {
        /// <summary>His blood up, 0..1 (fighter.adrenaline; null: not set).</summary>
        double? Adrenaline { get; }
        /// <summary>His fear (ai.js fighter.fear; null: not set).</summary>
        double? Fear { get; }
        /// <summary>He has broken (fighter.panicked).</summary>
        bool Panicked { get; }
        /// <summary>He is crawling (fighter.crawling).</summary>
        bool Crawling { get; }
        /// <summary>He is rushing (fighter.rush: a rush under way).</summary>
        bool Rushing { get; }
        /// <summary>The time his AI's charge runs until (fighter.aiCharge.until; null: no charge).</summary>
        double? ChargeUntil { get; }
        /// <summary>How far his nearest foe is, m (fighter.nearestFoe; null: not known).</summary>
        double? NearestFoe { get; }
        /// <summary>The time his rage runs until (fighter.rage.until; null: no rage).</summary>
        double? RageUntil { get; }
        /// <summary>What is left at `time` of the shock of a limb lost (maiming.js maimFear); null: a core without maiming (RACE's own).</summary>
        double? MaimFear(double time);
        /// <summary>His body's harm, 0..1 (physics.js bodyHarm: ai.js hurtShare's); null: a core without it (RACE's own).</summary>
        double? BodyHarm { get; }
        /// <summary>His knockdowns.</summary>
        int Knockdowns { get; }
        /// <summary>A scream in flight (fighter.screaming): when it began and when it ends, s; null: none.</summary>
        double? ScreamAt { get; }
        double? ScreamUntil { get; }
        /// <summary>His stun, s (fighter.stun).</summary>
        double Stun { get; }
        /// <summary>His concussion as a share of what he can take (fighter.concussion / physics.js concussionCapacity); null: a core without it (RACE's own).</summary>
        double? ConcussionShare { get; }
        /// <summary>His head's damage (fighter.damage.head; null: none recorded).</summary>
        double? HeadDamage { get; }
        /// <summary>How deep into his overdraft he is (overdraft.js overdraftDepth(stamina)); null: a core without an overdraft (RACE's own). How much
        /// quicker it makes his breath (WORLD.overdraft.breath.quicken) is the game's to read.</summary>
        double? OverdraftDepth { get; }
    }

    /// <summary>A weapon in a hand (fighter.weapon, fighter.offWeapon).</summary>
    public interface IHeldView
    {
        /// <summary>weapons.js WEAPONS' key (weapon.kind).</summary>
        string Kind { get; }
        /// <summary>The colour it is painted, or null (weapon.colour).</summary>
        string Colour { get; }
        /// <summary>In the hand now (weapon.held).</summary>
        bool InHand { get; }
        /// <summary>'l' or 'r': the hand that holds it (weapon.main).</summary>
        string Hand { get; }
        /// <summary>The unit vector along it, hand to tip, or null before it is first posed (weapon.dir), read-only.</summary>
        IReadOnlyList<double> Along { get; }
        /// <summary>The physics' tip (a flexing staff bends), or null (weapon.tip), read-only.</summary>
        IReadOnlyList<double> Tip { get; }
        /// <summary>Hand to tip (m), or null (weapon.spec.length).</summary>
        double? Length { get; }
        /// <summary>Its handle behind the hand (m), or null (weapon.spec.handle).</summary>
        double? Handle { get; }
        /// <summary>The blade's radius (m), or null (weapon.spec.radius).</summary>
        double? Radius { get; }
        /// <summary>How it is turned and gripped in the hand (ArmsViews.cs).</summary>
        IWieldView Wield { get; }
    }

    /// <summary>A shield on the arm (fighter.shield).</summary>
    public interface IShieldView
    {
        /// <summary>weapons.js SHIELDS' key.</summary>
        string Kind { get; }
        /// <summary>Its drawn look ('oval', 'germanic', ...), or null (spec.look).</summary>
        string Look { get; }
        /// <summary>Its outline when not a disc ('rect', ...), or null (spec.shape).</summary>
        string Shape { get; }
        /// <summary>A shaped shield's width and height (m), or null.</summary>
        double? Width { get; }
        double? Height { get; }
    }

    /// <summary>A shield's place now (physics.js shieldDisc): centre, the way it faces, its up, its reach.</summary>
    public sealed class ShieldFace
    {
        public double[] Centre;
        public double[] Normal;
        public double[] Up;
        public double Radius;
    }

    /// <summary>A mount's pose now (horserecord.mjs horsePose reads it): at (x, z), yaw, speed, stride, roll, fall, bank, bob, pitch, rock, sunk.</summary>
    public struct MountPose
    {
        public double AtX;
        public double AtZ;
        public double Yaw;
        public double Speed;
        public double Stride;
        public double Roll;
        public double Fall;
        public double? Bank;
        public double Bob;
        public double Pitch;
        public double Rock;
        public double? Sunk;
    }

    /// <summary>A mount (world.horses[]): its body as the physics poses it, and the pose a view draws it from.</summary>
    public interface IMountView
    {
        /// <summary>Its id (horse.id), breed key, barding key ('' or null none) and coat (horse.coat, as the JS holds it).</summary>
        int MountId { get; }
        string Breed { get; }
        string Barding { get; }
        string Coat { get; }
        /// <summary>A legged machine, not a horse (horse.spec.robot).</summary>
        bool Robot { get; }
        /// <summary>Its gallop (m/s), or null (horse.paces.gallop).</summary>
        double? Gallop { get; }
        /// <summary>Its height at the withers (m, horse.withers): its shape's parts are in withers.</summary>
        double Withers { get; }
        /// <summary>The side its cloth is dyed for, or null (horse.corner).</summary>
        string ClothSide { get; }
        /// <summary>A plate bard's finish (horse.finish): whether it has one, its style, and its parts' finishes ('steel', 'lace', 'cloth', 'gold'; null none).</summary>
        bool Finished { get; }
        string FinishStyle { get; }
        string FinishOf(string part);
        /// <summary>Its rider's id, or null (horse.rider).</summary>
        int? RiderId { get; }
        /// <summary>'up', 'down' or 'dead' (horse.state).</summary>
        string Condition { get; }
        /// <summary>Its body's capsules (horse.capsules: the first `BodyParts` are its body), each end a and b, read-only; each part's radius in withers (shape.parts[].radius).</summary>
        int BodyParts { get; }
        IReadOnlyList<double> CapsuleEnd(int capsule, bool b);
        double PartRadius(int part);
        /// <summary>Its legs (horse.shape.legs' order): the leg's key, and its root, knee and hoof (joint 0, 1, 2), read-only.</summary>
        int LegCount { get; }
        string LegKey(int leg);
        IReadOnlyList<double> LegJoint(int leg, int joint);
        /// <summary>The pose's numbers now.</summary>
        MountPose Pose { get; }
        /// <summary>Lame (horse.lame), dead (horse.dead), and the harm on each leg by its key (horse.wounds).</summary>
        bool Lame { get; }
        bool Dead { get; }
        double? WoundOn(string leg);
    }
}
