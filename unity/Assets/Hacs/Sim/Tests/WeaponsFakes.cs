using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    /// <summary>The tables, the moves and the stand-ins the weapons.js and loadout.js tests share (slice C6b.1).</summary>
    internal static class WeaponsFixture
    {
        public static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        public static readonly Moves M = Moves.Load(Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"]);

        private static readonly Dictionary<string, WeaponSpec> Made = new Dictionary<string, WeaponSpec>();

        /// <summary>A golden's spec name: "w:kind" (WEAPONS[kind]) or "m:kind:make" (physics.js madeSpec's `{ ...spec, ...spec.makes[make] }`, made once per name); "u" and "null" are null.</summary>
        public static WeaponSpec Spec(string name)
        {
            if (name == "u" || name == "null") return null;
            string[] parts = name.Split(':');
            WeaponSpec spec = T.Weapons.Weapons[parts[1]];
            if (parts[0] == "w") return spec;
            lock (Made)
            {
                if (!Made.TryGetValue(name, out WeaponSpec made)) Made[name] = made = WeaponSpec.JsSpread(spec, spec.Makes[parts[2]]);
                return made;
            }
        }

        /// <summary>A golden's move name: "k:key" (MOVES[key]); "u" and "null" are null.</summary>
        public static MoveSpec Move(string name) => name == "u" || name == "null" ? null : M.All[name.Substring(2)];
    }

    /// <summary>A body as bladeTargets and guardTargets read it.</summary>
    internal sealed class BladeBody : IBladeBody
    {
        public double HeightM { get; set; }
        public double Ankle { get; set; }
        public double Shank { get; set; }
        public double Thigh { get; set; }
        public double Trunk { get; set; }
    }

    /// <summary>An armour's protection as sliceGain reads it.</summary>
    internal sealed class CutProtection : ICutProtection
    {
        public CutProtection(double? cut) { Cut = cut; }
        public double? Cut { get; }
    }

    /// <summary>A man's inputs as loadout.js reads them; Riding makes the new object ridingInputs spreads.</summary>
    internal sealed class LoadoutInputs : ILoadoutInputs
    {
        public string Style { get; set; }
        public string OutfitKind { get; set; }
        public string RideWith { get; set; }
        public bool Mounted { get; set; }
        public string ArmsSecond { get; set; }
        public string ArmsThird { get; set; }
        public string Sidearm { get; set; }
        public string FootStyle { get; set; }

        public ILoadoutInputs Riding(string style, string footStyle)
        {
            var riding = (LoadoutInputs)MemberwiseClone();
            riding.Style = style;
            riding.FootStyle = footStyle;
            return riding;
        }

        /// <summary>From a golden's inputs (weapons-fns.mjs inputOut): "u" is undefined.</summary>
        public static LoadoutInputs From(DataNode n)
        {
            if (n.IsString && n.Text() == "u") return null;
            string Str(DataNode v) => v.IsNull || v.Text() == "u" ? null : v.Text();
            var arms = n["arms"];
            bool noArms = arms.IsString;
            return new LoadoutInputs
            {
                Style = Str(n["style"]), OutfitKind = Str(n["outfitKind"]), RideWith = Str(n["rideWith"]), Mounted = n["mounted"].IsBool && n["mounted"].Bool(),
                ArmsSecond = noArms ? null : Str(arms["second"]), ArmsThird = noArms ? null : Str(arms["third"]), Sidearm = Str(n["sidearm"]),
            };
        }
    }
}
