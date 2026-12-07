// RACE's implementation of the engine contract's views (Engine/BoutViews.cs, ENGINE-ARCHITECTURE.md 9.2): World, Fighter, Weapon, Shield and
// Horse implement them by explicit members over the census's own fields, in partial classes (no copy, no new state, nothing a golden or a
// snapshot reads; a view is the object itself, one for the bout's life). The contract names no engine type; this file is the engine's side.
using System.Collections.Generic;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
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
