// RACE's implementation of the engine contract's views (Engine/BoutViews.cs, ArmsViews.cs, OrderViews.cs; ENGINE-ARCHITECTURE.md 9.2): World,
// Fighter, Segment, Weapon, Command, Shield and Horse implement them by explicit members over the census's own fields, in partial classes (no copy, no new state, nothing a
// golden or a snapshot reads; BodyModel's is Core/Body/BodyModel.Views.cs, where BodyModel is declared). The two adapters are what a man wears
// (WornView: the outfit functions' answer) and his mood (MoodView: the facts his face reads), made when asked, from the world's tables. The
// contract names no engine type; this file is the engine's side.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class World : IBoutView, IArenaView, IOrdersView
    {
        double IBoutView.Time => Time;
        IArenaView IBoutView.Arena => this;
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

        IWornView IBoutView.WornBy(IFighterView man) => new WornView(Tables, Memo, ((Fighter)man).Body.Inputs);

        double IArenaView.HalfX => Arena.HalfX;
        double IArenaView.HalfZ => Arena.HalfZ;
        bool IArenaView.Ring => Arena.Ring == true;
        string IArenaView.Place => Place;

        /// <summary>What a man wears: outfits.js outfitOf(inputs).look, glovedFists, factionOf, and loadout.js resolveArms' second, asked of his inputs.</summary>
        private sealed class WornView : IWornView
        {
            private readonly Tables _t;
            private readonly MemoTables _memo;
            private readonly BodyInputs _inputs;

            public WornView(Tables t, MemoTables memo, BodyInputs inputs)
            {
                _t = t;
                _memo = memo;
                _inputs = inputs;
            }

            public TableRecord Look => Outfits.OutfitOf(_t, _memo, _inputs).Look;
            public bool Gloved => Outfits.GlovedFists(_t, _memo, _inputs);
            public string Faction => Outfits.FactionOf(_t, _memo, _inputs);
            public string Second => Loadout.ResolveArms(_t, _t.Moves, _inputs).Second;
        }

        IMoodView IBoutView.MoodOf(IFighterView man) => new MoodView(Tables, (Fighter)man);
        OrderedMap<string, JsValue> IBoutView.MadeFaceOf(IFighterView man)
        {
            string name = (man.Rig.Inputs as BodyInputs)?.Name;
            OrderedMap<string, JsValue> made = null;
            if (name != null && MadeFaces != null) MadeFaces.TryGetValue(name, out made);
            return made;
        }

        IOrdersView IBoutView.Orders => this;

        IOrderView IOrdersView.OfSide(string side) => Commands != null && Commands.TryGetValue(side, out Command order) ? order : null;

        IOrderView IOrdersView.OfArm(string side, string arm)
        {
            if (GroupCommands == null || !GroupCommands.TryGetValue(side, out GroupCommand arms) || arms == null) return null;
            return arm == "foot" ? arms.Foot : arm == "shot" ? arms.Shot : arm == "horse" ? arms.Horse : null;
        }

        /// <summary>
        /// A side's arms' orders in the census's key order (foot, shot, horse: GroupCommand's fields; the source walks the object's own, the order
        /// the arms were first ordered in). orderGiven, the one reader, keeps the one of highest serial, and serials are the world's count, one an
        /// order (command.js giveOrder, becomeCharge): the order walked does not change what it finds.
        /// </summary>
        IReadOnlyList<IOrderView> IOrdersView.OfArms(string side)
        {
            var orders = new List<IOrderView>(3);
            if (GroupCommands == null || !GroupCommands.TryGetValue(side, out GroupCommand arms) || arms == null) return orders;
            if (arms.Foot != null) orders.Add(arms.Foot);
            if (arms.Shot != null) orders.Add(arms.Shot);
            if (arms.Horse != null) orders.Add(arms.Horse);
            return orders;
        }

        /// <summary>A man's mood (the facts his face reads: IMoodView), read from him and the world's tables when asked.</summary>
        private sealed class MoodView : IMoodView
        {
            private readonly Tables _t;
            private readonly Fighter _f;

            public MoodView(Tables t, Fighter f)
            {
                _t = t;
                _f = f;
            }

            public double? Adrenaline => _f.Adrenaline;
            public double? Fear => _f.Fear;
            public bool Panicked => _f.Panicked == true;
            public bool Crawling => _f.Crawling == true;
            public bool Rushing => _f.Rush != null;
            public double? ChargeUntil => _f.AiCharge?.Until;
            public double? NearestFoe => _f.NearestFoe;
            public double? RageUntil => _f.Rage?.Until;
            public double? BodyHarm => Wounding.BodyHarm(_t, _f);
            public int Knockdowns => (int)_f.Knockdowns; // (a count the census holds as a number: whole)
            public double? ScreamAt => Screaming();
            public double? ScreamUntil => Screaming();
            public double Stun => _f.Stun;
            public double? ConcussionShare => _f.Concussion / Wounding.ConcussionCapacity(_t, _f);
            public double? HeadDamage => _f.Damage != null && _f.Damage.TryGetValue("head", out double head) ? head : (double?)null;
            public double? OverdraftDepth => Overdraft.OverdraftDepth(_t.Config, _f.Stamina);

            /// <summary>
            /// maiming.js maimFear, as Maiming.MaimFear has it: that one takes the IMaimFighter seam, which Fighter does not implement yet (C7.1), so
            /// its two lines are read here over the fighter's own fields.
            /// </summary>
            public double? MaimFear(double time)
            {
                double? shock = _f.MaimShock;
                if (!shock.HasValue || shock.Value == 0 || double.IsNaN(shock.Value)) return 0;
                return shock.Value * JsMath.Pow(0.5, (time - Js.Coalesce(_f.MaimShockAt, double.NaN)) / _t.LeafBody.Maiming.ShockHalfLife);
            }

            /// <summary>fighter.screaming (levelmode/awareness.js's { at, until }): the census holds it untyped and never set, so a set one is not read.</summary>
            private double? Screaming() =>
                _f.Screaming.IsNullish ? (double?)null : throw new System.InvalidOperationException("views: fighter.screaming is set, which the census holds untyped");
        }
    }

    public sealed partial class Fighter : IFighterView
    {
        int IFighterView.Id => Id;
        string IFighterView.Side => Corner;
        string IFighterView.Condition => State;
        IReadOnlyList<double> IFighterView.Joints => HandDrawn > 0 && DrawnJoints != null ? DrawnJoints : X;
        IReadOnlyList<double> IFighterView.Radii => Radius;
        IRigView IFighterView.Rig => Body;
        IHeldView IFighterView.MainHeld => Weapon;
        IHeldView IFighterView.OffHeld => OffWeapon;
        IShieldView IFighterView.ShieldWorn => Shield;
        int? IFighterView.RidingId => Mount == null ? (int?)null : (int)Mount.Id;
        string IFighterView.Move => Punch?.TypeValue;
        double? IFighterView.MoveTime => Punch == null ? (double?)null : Punch.T;
        string IFighterView.Defence => Defence?.Name;
        double IFighterView.Stamina => Stamina;
        IReadOnlyList<double> IFighterView.Velocities => V;
        IReadOnlyList<double> IFighterView.HitAt => HitAt;
        string IFighterView.CommandArm => CommandArm;
        double? IFighterView.BloodLost => BloodLost;
        IEnumerable<string> IFighterView.BrokenBones => Broken;
        double? IFighterView.DiedAt => DiedAt;
        double IFighterView.Yaw => Yaw;
    }

    public sealed partial class Segment : IRigSegmentView
    {
        double IRigSegmentView.MuscleRadius => MuscleRadius;
        double IRigSegmentView.SkinRadius => SkinRadius;
        double IRigSegmentView.Muscle => Tissue.Muscle;
        double IRigSegmentView.Fat => Tissue.Fat;
    }

    public sealed partial class Weapon : IHeldView, IWieldView
    {
        string IHeldView.Kind => Kind;
        string IHeldView.Colour => Colour;
        bool IHeldView.InHand => Held;
        string IHeldView.Hand => Main;
        IReadOnlyList<double> IHeldView.Along => Dir;
        IReadOnlyList<double> IHeldView.Tip => Tip;
        double? IHeldView.Length => Spec?.Length;
        double? IHeldView.Handle => Spec?.Handle;
        double? IHeldView.Radius => Spec?.Radius;
        IWieldView IHeldView.Wield => this;

        IReadOnlyList<double> IWieldView.Spin => Spin;
        IReadOnlyList<double> IWieldView.Facing => Facing;
        bool IWieldView.Bow => Spec?.Bow == true;
        bool IWieldView.EdgeUp => Spec?.EdgeUp == true;
        bool IWieldView.EdgeLeads => Spec?.EdgeLeads == true;

        HeldGrip? IWieldView.Grip
        {
            get
            {
                GripDrawingResult grip = PoleGrip.GripDrawing(this);
                return grip == null ? (HeldGrip?)null : new HeldGrip { Flipped = grip.Flipped, Shift = grip.Shift };
            }
        }
    }

    public sealed partial class Command : IOrderView
    {
        string IOrderView.Kind => Kind;
        int? IOrderView.By => By.HasValue ? (int)By.Value : (int?)null; // (an id the census holds as a number: whole)
        double IOrderView.Serial => Serial;
        double IOrderView.Since => Since;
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
        int IMountView.MountId => (int)Id;
        string IMountView.Breed => Breed;
        string IMountView.Barding => Barding;
        string IMountView.Coat => Coat;
        bool IMountView.Robot => Spec is RobotDog dog && dog.Robot;
        double? IMountView.Gallop => Paces?.Gallop;
        double IMountView.Withers => Withers;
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
        int? IMountView.RiderId => Rider == null ? (int?)null : (int)Rider.Value;
        string IMountView.Condition => State;
        int IMountView.BodyParts => Shape.Parts.Length;
        IReadOnlyList<double> IMountView.CapsuleEnd(int capsule, bool b) => b ? Capsules[capsule].B : Capsules[capsule].A;
        double IMountView.PartRadius(int part) => Shape.Parts[part].Radius;
        int IMountView.LegCount => Shape.Legs.Length;
        string IMountView.LegKey(int leg) => Shape.Legs[leg].Key;

        IReadOnlyList<double> IMountView.LegJoint(int leg, int joint)
        {
            HorseLeg at = Legs[Shape.Legs[leg].Key];
            return joint == 0 ? at.Root : joint == 1 ? at.Knee : at.Hoof;
        }

        MountPose IMountView.Pose => new MountPose
        {
            AtX = At[0], AtZ = At[1], Yaw = Yaw, Speed = Speed, Stride = Stride, Roll = Roll, Fall = Fall, Bank = Bank, Bob = Bob, Pitch = Pitch, Rock = Rock, Sunk = Sunk,
        };

        bool IMountView.Lame => Lame == true;
        bool IMountView.Dead => Dead == true;
        double? IMountView.WoundOn(string leg) => Wounds != null && Wounds.TryGetValue(leg, out double harm) ? harm : (double?)null;
    }
}
