// The engine contract's view of a fight (ENGINE-ARCHITECTURE.md 9.2, slice K1; ENGINE-ROADMAP.md 4.3 item 1): a fighter's visible state, what he
// holds and wears, the horse he rides, the bout's clock and events, as presentation reads them (first reader: slice B2's frame producer,
// Core/Game/Frames). Presentation code reads these interfaces, never `Fighter`, `World` or `Horse`. This file is the contract alone: interfaces and
// plain types naming no engine type but `SimEvent` (K2's), so K1 moves it into the contract's own module (Core/Contract, Hacs.Sim.Contract: the
// map's D1) unchanged. RACE's implementations are Engine/Views.cs; the producer stays in Hacs.Game (it carries HACS's viewer format, its drama
// and its hit-feel constants, which the contract must not know).
//
// RACE's optional facts (9.2: bleeding, wounds, a broken bone, lost limbs, pain and shock) are members that may be absent: a nullable number,
// a null list. A second core gives what it has and null for the rest.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>A fight as presentation sees it: its men, its mounts, its clock and its event stream.</summary>
    public interface IBoutView
    {
        /// <summary>The bout's clock (s): world.time.</summary>
        double Time { get; }
        /// <summary>The men, in the fight's order (an index is a man's id where the source makes it so).</summary>
        IReadOnlyList<IFighterView> Men { get; }
        /// <summary>The mounts, in the fight's order.</summary>
        IReadOnlyList<IMountView> Mounts { get; }
        /// <summary>The event stream, in the order the engine logged it.</summary>
        IReadOnlyList<SimEvent> Events { get; }
        /// <summary>Where a man's shield is now, as the engine strikes it (physics.js shieldDisc); null if he has none.</summary>
        ShieldFace ShieldFaceOf(IFighterView man);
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
        /// <summary>The rig's 15 joints (body.js P's order), x y z each, in metres: fighter.x, live (not a copy).</summary>
        double[] Joints { get; }
        /// <summary>The weapon of his main hand, or null (fighter.weapon).</summary>
        IHeldView MainHeld { get; }
        /// <summary>The weapon of his off hand, or null (fighter.offWeapon).</summary>
        IHeldView OffHeld { get; }
        /// <summary>The shield on his arm, or null (fighter.shield).</summary>
        IShieldView ShieldWorn { get; }
        /// <summary>The mount he sits on now, or null (fighter.mount).</summary>
        IMountView Riding { get; }
        /// <summary>The move he is making, or null (fighter.punch.type: moves.js MOVES' key).</summary>
        string Move { get; }
        /// <summary>How far into the move (s), or null with none (fighter.punch.t).</summary>
        double? MoveTime { get; }
        /// <summary>The defence he holds, or null (fighter.defence.name).</summary>
        string Defence { get; }
        /// <summary>Stamina, 0 to 1 (fighter.stamina).</summary>
        double Stamina { get; }

        // ---- RACE's optional facts (absent: null) ----
        /// <summary>The share of his blood lost (fighter.bloodLost), or null.</summary>
        double? BloodLost { get; }
        /// <summary>The bones broken (fighter.broken), or null.</summary>
        IEnumerable<string> BrokenBones { get; }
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
        /// <summary>The unit vector along it, hand to tip, or null before it is first posed (weapon.dir).</summary>
        double[] Along { get; }
        /// <summary>The physics' tip (a flexing staff bends), or null (weapon.tip).</summary>
        double[] Tip { get; }
        /// <summary>Hand to tip (m), or null (weapon.spec.length).</summary>
        double? Length { get; }
        /// <summary>Its handle behind the hand (m), or null (weapon.spec.handle).</summary>
        double? Handle { get; }
        /// <summary>The blade's radius (m), or null (weapon.spec.radius).</summary>
        double? Radius { get; }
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

    /// <summary>A mount (world.horses[]): its body as the physics poses it, and the pose a view draws it from.</summary>
    public interface IMountView
    {
        /// <summary>Its id (horse.id), breed key, barding key ('' or null none) and coat (horse.coat, as the JS holds it).</summary>
        double MountId { get; }
        string Breed { get; }
        string Barding { get; }
        string Coat { get; }
        /// <summary>A legged machine, not a horse (horse.spec.robot).</summary>
        bool Robot { get; }
        /// <summary>Its gallop (m/s), or null (horse.paces.gallop).</summary>
        double? Gallop { get; }
        /// <summary>The side its cloth is dyed for, or null (horse.corner).</summary>
        string ClothSide { get; }
        /// <summary>A plate bard's finish (horse.finish): whether it has one, its style, and its parts' finishes ('steel', 'lace', 'cloth', 'gold'; null none).</summary>
        bool Finished { get; }
        string FinishStyle { get; }
        string FinishOf(string part);
        /// <summary>Its rider's id, or null (horse.rider).</summary>
        double? RiderId { get; }
        /// <summary>'up', 'down' or 'dead' (horse.state).</summary>
        string Condition { get; }
        /// <summary>Its body's capsules (horse.capsules: the first `BodyParts` are its body), each end a and b.</summary>
        int BodyParts { get; }
        double[] CapsuleEnd(int capsule, bool b);
        /// <summary>Its legs (horse.shape.legs' order): the leg's key, and its root, knee and hoof (joint 0, 1, 2).</summary>
        int LegCount { get; }
        string LegKey(int leg);
        double[] LegJoint(int leg, int joint);
        /// <summary>The pose's numbers (horserecord.mjs horsePose reads them): at (x, z), yaw, speed, stride, roll, fall, bank, bob, pitch, rock, sunk.</summary>
        double[] At { get; }
        double Yaw { get; }
        double Speed { get; }
        double Stride { get; }
        double Roll { get; }
        double Fall { get; }
        double? Bank { get; }
        double Bob { get; }
        double Pitch { get; }
        double Rock { get; }
        double? Sunk { get; }
        /// <summary>Lame (horse.lame), dead (horse.dead), and the harm on each leg by its key (horse.wounds).</summary>
        bool Lame { get; }
        bool Dead { get; }
        double? WoundOn(string leg);
    }
}
