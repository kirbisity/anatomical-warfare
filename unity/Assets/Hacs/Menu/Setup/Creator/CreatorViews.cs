using System;
using System.Collections.Generic;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A choice of one of the creator's pickers: what is kept, its name in English (for the screen to put in the language in force) and its weight where it has one (a helm), else NaN.</summary>
    public sealed class CreatorChoice
    {
        public readonly string Key, Name, People;
        public readonly double Kg;

        public CreatorChoice(string key, string name, double kg = double.NaN, string people = null)
        {
            People = people;
            Key = key;
            Name = name;
            Kg = kg;
        }

        internal static List<CreatorChoice> Of(IReadOnlyList<MakerChoice> from)
        {
            var list = new List<CreatorChoice>();
            for (int i = 0; i < from.Count; i++) list.Add(new CreatorChoice(from[i].Key, from[i].Name, from[i].Kg, from[i].People));
            return list;
        }
    }

    /// <summary>Choices under a heading (a faction's styles, a tier's helms, a part of the world's origins).</summary>
    public sealed class CreatorGroup
    {
        public readonly string Key, Name;
        public readonly List<CreatorChoice> Choices;

        public CreatorGroup(string key, string name, List<CreatorChoice> choices)
        {
            Key = key;
            Name = name;
            Choices = choices;
        }

        internal static List<CreatorGroup> Of(IReadOnlyList<MakerGroup> from)
        {
            var list = new List<CreatorGroup>();
            for (int i = 0; i < from.Count; i++) list.Add(new CreatorGroup(from[i].Key, from[i].Name, CreatorChoice.Of(from[i].Choices)));
            return list;
        }
    }

    /// <summary>The body's stat sheet (the Body step's readout).</summary>
    public sealed class CreatorStats
    {
        public readonly double Weight, BodyFat, Bench, Sprint;

        public CreatorStats(double weight, double bodyFat, double bench, double sprint)
        {
            Weight = weight;
            BodyFat = bodyFat;
            Bench = bench;
            Sprint = sprint;
        }
    }

    /// <summary>One point of the training curve: bench and body fat at a level of training (0 to 1) on this diet.</summary>
    public readonly struct CurvePoint
    {
        public readonly double Exercise, Bench, BodyFat;

        public CurvePoint(double exercise, double bench, double bodyFat)
        {
            Exercise = exercise;
            Bench = bench;
            BodyFat = bodyFat;
        }
    }

    /// <summary>His weapons by slot (the Arms step).</summary>
    public sealed class CreatorArms
    {
        public string Style, FirstWeapon, Second, Third;
        public List<CreatorChoice> FirstStyles, Seconds, Thirds;
        public List<string> FirstWeapons;
        public bool CanRide;

        internal static CreatorArms Of(MakerArms a) => new CreatorArms
        {
            Style = a.Style, FirstWeapon = a.FirstWeapon, Second = a.Second, Third = a.Third, CanRide = a.CanRide, FirstWeapons = new List<string>(a.FirstWeapons),
            FirstStyles = CreatorChoice.Of(a.FirstStyles), Seconds = CreatorChoice.Of(a.Seconds), Thirds = CreatorChoice.Of(a.Thirds),
        };
    }

    /// <summary>His armour and what goes with it (the Gear step).</summary>
    public sealed class CreatorGear
    {
        public string Kind, Set, SetName, Finish, Steel, Decor, Helm, Arms, Headgear, Top, Bottom;
        public bool ArmSlotOpen, Cloth;
        public List<CreatorChoice> Finishes, Steels, Decors, Headgears;
        public List<CreatorGroup> Helms, ArmGuards;

        internal static CreatorGear Of(MakerGear g) => new CreatorGear
        {
            Kind = g.Kind, Set = g.Set, SetName = g.SetName, Finish = g.Finish, Steel = g.Steel, Decor = g.Decor, Helm = g.Helm, Arms = g.Arms, Headgear = g.Headgear,
            Top = g.Top, Bottom = g.Bottom, ArmSlotOpen = g.ArmSlotOpen, Cloth = g.Cloth,
            Finishes = CreatorChoice.Of(g.Finishes), Steels = CreatorChoice.Of(g.Steels), Decors = CreatorChoice.Of(g.Decors), Headgears = CreatorChoice.Of(g.Headgears),
            Helms = CreatorGroup.Of(g.Helms), ArmGuards = CreatorGroup.Of(g.ArmGuards),
        };
    }

    /// <summary>His look: his sex, origin and skin, his eyes, his hair (the Look and Hair steps).</summary>
    public sealed class CreatorLook
    {
        public string Sex, Origin, Eyes, HairStyle, HairColour, FacialHair;
        public bool HasOrigin, FaceShaped;
        public double Shade, ShadeLeast, ShadeMost;

        internal static CreatorLook Of(MakerLook l) => new CreatorLook
        {
            Sex = l.Sex, Origin = l.Origin, Eyes = l.Eyes, HairStyle = l.HairStyle, HairColour = l.HairColour, FacialHair = l.FacialHair, HasOrigin = l.HasOrigin,
            FaceShaped = l.FaceShaped, Shade = l.Shade, ShadeLeast = l.ShadeLeast, ShadeMost = l.ShadeMost,
        };
    }

    /// <summary>
    /// The Eating slider's travel (menu.js eatingScale), geometric between the ends of the body's calorie range (the user's call, 2026-11-24: finer on the left):
    /// each step of travel is the same share more food, so the everyday 1,500 to 3,500 kcal take half the bar, not a third.
    /// </summary>
    public sealed class EatingScale
    {
        /// <summary>The travel's steps (the slider runs 0 to this).</summary>
        public const int Positions = 400;

        private readonly double _from, _to, _ratio;

        public EatingScale(double low, double high)
        {
            _from = Math.Floor(low / 10) * 10;
            _to = Math.Ceiling(high / 10) * 10;
            _ratio = Math.Log(_to / _from);
        }

        public double Least => _from;
        public double Most => _to;

        /// <summary>The kcal a day at a step of travel, to the nearest ten.</summary>
        public double ToValue(double position) => Math.Floor(_from * Math.Exp(_ratio * position / Positions) / 10 + 0.5) * 10;

        /// <summary>The step of travel a kcal a day is at (held to the ends).</summary>
        public int ToPosition(double kcal)
        {
            double held = Math.Max(_from, Math.Min(_to, kcal));
            return (int)Math.Floor(Positions * Math.Log(held / _from) / _ratio + 0.5);
        }
    }
}
