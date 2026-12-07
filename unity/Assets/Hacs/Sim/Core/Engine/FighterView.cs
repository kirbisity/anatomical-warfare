// The engine contract's view of a fight (ENGINE-ARCHITECTURE.md 9.2, slice K1; ENGINE-ROADMAP.md 4.3 item 1), as slice B2's frame producer
// (Core/Game/Frames) reads it: a fighter's visible state, what he holds and wears, the horse he rides, the bout's clock and events. Presentation
// code reads these interfaces, never `Fighter`, `World` or `Horse`, so K1 moves this file into the contract's assembly and the producer with it,
// unchanged. RACE implements each below, by explicit members over the census's own fields (no copy, no new state, nothing a golden reads).
//
// RACE's optional facts (9.2: bleeding, wounds, a broken bone, lost limbs, pain and shock) are members that may be absent: a nullable number,
// a null list. A second core gives what it has and null for the rest.
using System.Collections.Generic;
using Hacs.Sim.Physics;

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

    public sealed partial class World : IBoutView
    {
        double IBoutView.Time => Time;
        IReadOnlyList<IFighterView> IBoutView.Men => Fighters;
        IReadOnlyList<IMountView> IBoutView.Mounts => Horses;
        IReadOnlyList<SimEvent> IBoutView.Events => Events;

        ShieldFace IBoutView.ShieldFaceOf(IFighterView man)
        {
            var fighter = (Fighter)man;
            if (fighter.Shield == null) return null;
            ShieldDisc disc = WeaponPose.ShieldDisc(Tables, fighter);
            return new ShieldFace { Centre = disc.Centre, Normal = disc.Normal, Up = disc.Up, Radius = disc.Radius ?? double.NaN };
        }
    }

    public sealed partial class Fighter : IFighterView
    {
        int IFighterView.Id => Id;
        string IFighterView.Side => Corner;
        string IFighterView.Condition => State;
        double[] IFighterView.Joints => X;
        IHeldView IFighterView.MainHeld => Weapon;
        IHeldView IFighterView.OffHeld => OffWeapon;
        IShieldView IFighterView.ShieldWorn => Shield;
        IMountView IFighterView.Riding => Mount;
        string IFighterView.Move => Punch?.TypeValue;
        double? IFighterView.MoveTime => Punch == null ? (double?)null : Punch.T;
        string IFighterView.Defence => Defence?.Name;
        double IFighterView.Stamina => Stamina;
        double? IFighterView.BloodLost => BloodLost;
        IEnumerable<string> IFighterView.BrokenBones => Broken;
    }

    public sealed partial class Weapon : IHeldView
    {
        string IHeldView.Kind => Kind;
        string IHeldView.Colour => Colour;
        bool IHeldView.InHand => Held;
        string IHeldView.Hand => Main;
        double[] IHeldView.Along => Dir;
        double[] IHeldView.Tip => Tip;
        double? IHeldView.Length => Spec?.Length;
        double? IHeldView.Handle => Spec?.Handle;
        double? IHeldView.Radius => Spec?.Radius;
    }

    public sealed partial class Shield : IShieldView
    {
        string IShieldView.Kind => Kind;
        string IShieldView.Look => Spec?.Look;
        string IShieldView.Shape => Spec?.Shape;
        double? IShieldView.Width => Spec?.Width;
        double? IShieldView.Height => Spec?.Height;
    }

    public sealed partial class Horse : IMountView
    {
        double IMountView.MountId => Id;
        string IMountView.Breed => Breed;
        string IMountView.Barding => Barding;
        string IMountView.Coat => Coat;
        bool IMountView.Robot => Spec is RobotDog dog && dog.Robot;
        double? IMountView.Gallop => Paces?.Gallop;
        string IMountView.ClothSide => Corner;
        bool IMountView.Finished => Finish != null;
        string IMountView.FinishStyle => Finish?.Style;

        string IMountView.FinishOf(string part)
        {
            if (Finish == null) return null;
            switch (part)
            {
                case "steel": return Finish.Steel;
                case "lace": return Finish.Lace;
                case "cloth": return Finish.Cloth;
                case "gold": return Finish.Gold;
                default: return null;
            }
        }
        double? IMountView.RiderId => Rider;
        string IMountView.Condition => State;
        int IMountView.BodyParts => Shape.Parts.Length;
        double[] IMountView.CapsuleEnd(int capsule, bool b) => b ? Capsules[capsule].B : Capsules[capsule].A;
        int IMountView.LegCount => Shape.Legs.Length;
        string IMountView.LegKey(int leg) => Shape.Legs[leg].Key;

        double[] IMountView.LegJoint(int leg, int joint)
        {
            HorseLeg at = Legs[Shape.Legs[leg].Key];
            return joint == 0 ? at.Root : joint == 1 ? at.Knee : at.Hoof;
        }

        double[] IMountView.At => At;
        double IMountView.Yaw => Yaw;
        double IMountView.Speed => Speed;
        double IMountView.Stride => Stride;
        double IMountView.Roll => Roll;
        double IMountView.Fall => Fall;
        double? IMountView.Bank => Bank;
        double IMountView.Bob => Bob;
        double IMountView.Pitch => Pitch;
        double IMountView.Rock => Rock;
        double? IMountView.Sunk => Sunk;
        bool IMountView.Lame => Lame == true;
        bool IMountView.Dead => Dead == true;
        double? IMountView.WoundOn(string leg) => Wounds != null && Wounds.TryGetValue(leg, out double harm) ? harm : (double?)null;
    }
}
