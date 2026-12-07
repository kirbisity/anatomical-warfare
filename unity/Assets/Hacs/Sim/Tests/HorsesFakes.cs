using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A man's inputs as horses.js reads them (outfit, faction, mounted), from a golden's plain object (horses-robotdogs.mjs inputs).</summary>
    internal sealed class HorseInputs : IHorseInputs
    {
        public Hacs.Sim.Body.BodyOutfit Outfit { get; set; }
        public string Faction { get; set; }
        public string Sex { get; set; }
        public double? HeightCm { get; set; }
        public string Sidearm { get; set; }
        public JsValue Throwable { get; set; } = JsValue.Undefined;
        public JsValue Pistol { get; set; } = JsValue.Undefined;
        public bool EndlessAmmo { get; set; }
        public JsValue Gloves { get; set; } = JsValue.Undefined;
        public JsValue Mounted { get; set; } = JsValue.Undefined;

        public ILoadoutInputs WithOutfitKind(string kind) => throw new NotSupportedException("horses.js never reaches loadout (gearTraits)");

        /// <summary>`{ ...inputs }`: the same keys, the same values (the outfit object is shared, as a spread shares it).</summary>
        public IHorseInputs Spread() => (HorseInputs)MemberwiseClone();

        /// <summary>The inputs a golden writes (null for undefined or null).</summary>
        public static HorseInputs From(DataNode n)
        {
            if (n.IsNull || OutfitsFixture.IsUndefined(n)) return null;
            DataNode o = n["o"];
            JsValue At(string key) => o.Has(key) ? OutfitsFixture.ValueOf(o[key]) : JsValue.Undefined;
            string Text(string key) => At(key).Kind == JsKind.String ? At(key).Text : null;
            return new HorseInputs
            {
                Outfit = o.Has("outfit") ? OutfitsFixture.OutfitOf(o["outfit"]) : null,
                Faction = Text("faction"),
                Sex = Text("sex"),
                HeightCm = At("heightCm").Kind == JsKind.Number ? At("heightCm").Number : (double?)null,
                Sidearm = Text("sidearm"),
                Mounted = At("mounted"),
            };
        }
    }

    /// <summary>A setup file as mountedTeams reads it: its side-level keys and, per corner, its entries (the golden's team sets).</summary>
    internal sealed class MountedFile : IMountedFile
    {
        public JsValue Mounted { get; set; } = JsValue.Undefined;
        public JsValue MountedSides { get; set; } = JsValue.Undefined;
        public JsValue TeamsMounted { get; set; } = JsValue.Undefined;
        public JsValue TeamsMountedSides { get; set; } = JsValue.Undefined;
        public readonly Dictionary<string, List<HorseInputs>> Teams = new Dictionary<string, List<HorseInputs>>();

        public IReadOnlyList<IHorseInputs> Team(string corner)
        {
            if (!Teams.TryGetValue(corner, out List<HorseInputs> list)) return null;
            var all = new List<IHorseInputs>();
            for (int i = 0; i < list.Count; i++) all.Add(list[i]);
            return all;
        }
    }

    internal static class HorsesFixture
    {
        public static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        public static readonly MemoTables Memo = new MemoTables();

        /// <summary>A golden value as a JsValue: a number, string, bool, null, undefined; an array a List, an object an OrderedMap (the codec's untyped forms).</summary>
        public static JsValue ToJs(DataNode n)
        {
            if (n.IsNull) return JsValue.Null;
            if (OutfitsFixture.IsUndefined(n)) return JsValue.Undefined;
            if (n.IsBool) return JsValue.Of(n.Bool());
            if (OutfitsFixture.IsNumber(n)) return JsValue.Of(SimFiles.Double(n));
            if (n.IsString) return JsValue.Of(n.Text());
            if (n.IsArray)
            {
                var list = new List<JsValue>();
                for (int i = 0; i < n.Count; i++) list.Add(ToJs(n[i]));
                return JsValue.OfObject(list);
            }
            var map = new OrderedMap<string, JsValue>(true);
            foreach (KeyValuePair<string, DataNode> member in n["o"].Members) map[member.Key] = ToJs(member.Value); // js-for-of
            return JsValue.OfObject(map);
        }

        /// <summary>Whether a JsValue is the golden's value (undefined {"u":0}, null, bool, number by bits, string).</summary>
        public static void AssertSame(JsValue actual, DataNode expected, string where)
        {
            if (OutfitsFixture.IsUndefined(expected)) { Assert.That(actual.Kind, Is.EqualTo(JsKind.Undefined), where); return; }
            if (expected.IsNull) { Assert.That(actual.Kind, Is.EqualTo(JsKind.Null), where); return; }
            if (expected.IsBool) { Assert.That(actual.Kind, Is.EqualTo(JsKind.Bool), where); Assert.That(actual.Bool, Is.EqualTo(expected.Bool()), where); return; }
            if (OutfitsFixture.IsNumber(expected)) { Assert.That(actual.Kind, Is.EqualTo(JsKind.Number), where); Assert.That(SimFiles.Canonical(actual.Number), Is.EqualTo(SimFiles.Bits(expected)), where); return; }
            Assert.That(actual.Kind, Is.EqualTo(JsKind.String), where);
            Assert.That(actual.Text, Is.EqualTo(expected.Text()), where);
        }

        /// <summary>The table object a golden name stands for ("HORSES/destrier", "ROBOT_DOGS/go2", "BARDING/plate/parts/head").</summary>
        public static object Resolve(string name)
        {
            string[] parts = name.Split('/');
            switch (parts[0])
            {
                case "HORSES": return T.Horses.Horses[parts[1]];
                case "ROBOT_DOGS": return T.RobotDogs.RobotDogs[parts[1]];
                case "BARDING":
                    BardingKit kit = T.Horses.Barding[parts[1]];
                    if (parts.Length == 2) return kit;
                    Assert.That(parts[2], Is.EqualTo("parts"), name);
                    return kit.Parts[parts[3]];
                default: throw new ArgumentException("no root " + name);
            }
        }
    }
}
