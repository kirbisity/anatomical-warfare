using System;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The stand-ins the tests of effort.js, hilt.js, polegrip.js and jump.js share (slice C3b): the seams' fakes, and the golden's spec names
    /// rebuilt ("w:", "m:", "h:<hands>:", "g:<key>:"; see Tools~/golden/physics-helpers.mjs) with one memo per instance, so a name is the same
    /// object each time it is read, as the source's specs are.
    /// </summary>
    internal sealed class HelperSpecs
    {
        public readonly OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>> PoleSpecs = new OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>>();
        public readonly GripSpecMaker Maker = new GripSpecMaker();
        private readonly OrderedMap<string, WeaponSpec> _byName = new OrderedMap<string, WeaponSpec>();
        private readonly OrderedMap<WeaponSpec, string> _names = new OrderedMap<WeaponSpec, string>();

        public HelperSpecs()
        {
            TableMap<WeaponSpec> table = WeaponsFixture.T.Weapons.Weapons;
            for (int i = 0; i < table.Count; i++) _names[table.ValueAt(i)] = "w:" + table.KeyAt(i);
        }

        /// <summary>The spec a golden names; "u" and null are null.</summary>
        public WeaponSpec Spec(string name)
        {
            if (name == null || name == "u") return null;
            if (_byName.TryGetValue(name, out WeaponSpec known)) return known;
            WeaponSpec spec;
            if (name.StartsWith("w:", StringComparison.Ordinal) || name.StartsWith("m:", StringComparison.Ordinal)) spec = WeaponsFixture.Spec(name);
            else if (name.StartsWith("h:", StringComparison.Ordinal))
            {
                int at = name.IndexOf(':', 2);
                spec = GripSpecMaker.WithHands(Spec(name.Substring(at + 1)), name.Substring(2, at - 2));
            }
            else if (name.StartsWith("g:", StringComparison.Ordinal))
            {
                int at = name.IndexOf(':', 2);
                string key = name.Substring(2, at - 2);
                double steps = Js.ToNumber(key.Substring(1));
                spec = PoleGrip.PoleGripSpec(PoleSpecs, Maker, Spec(name.Substring(at + 1)), steps * PoleGrip.Quantum, key[0] == 'b');
            }
            else throw new ArgumentException("no spec named " + name);
            _byName[name] = spec;
            if (!_names.ContainsKey(spec)) _names[spec] = name;
            return spec;
        }

        /// <summary>The golden's name of a spec: a table's, one this instance made by name, or a grip spec of its memo (by its key there).</summary>
        public string Name(WeaponSpec spec)
        {
            if (spec == null) return "u";
            if (_names.TryGetValue(spec, out string name)) return name;
            if (Maker.GripOf.TryGetValue(spec, out WeaponSpec baseSpec) && PoleSpecs.TryGetValue(baseSpec, out OrderedMap<string, WeaponSpec> byGrip))
                foreach (var entry in byGrip) // js-for-of
                    if (entry.Value == spec) return "g:" + entry.Key + ":" + Name(baseSpec);
            return "x";
        }
    }

    /// <summary>
    /// IGripSpecMaker for the tests: the spread made by reflection over the table type (its readonly fields set on a copy, its key list through
    /// TableRecord's own setter), `gripOf` kept beside it (the table type has no such field until E1).
    /// </summary>
    internal sealed class GripSpecMaker : IGripSpecMaker
    {
        public readonly OrderedMap<WeaponSpec, WeaponSpec> GripOf = new OrderedMap<WeaponSpec, WeaponSpec>();
        /// <summary>Each spec made, with the key list it was given (the spread's order).</summary>
        public readonly OrderedMap<WeaponSpec, string[]> KeysOf = new OrderedMap<WeaponSpec, string[]>();

        private static readonly MethodInfo SetKeys = typeof(TableRecord).GetMethod("SetKeys", BindingFlags.NonPublic | BindingFlags.Instance);

        private static void Set(WeaponSpec spec, string field, object value) => typeof(WeaponSpec).GetField(field).SetValue(spec, value);

        private static WeaponSpec Respread(WeaponSpec baseSpec, string[] added, string[] undefinedAdded, string[] defined)
        {
            WeaponSpec spec = WeaponSpec.JsSpread(baseSpec, baseSpec);
            var keys = new System.Collections.Generic.List<string>(baseSpec.Keys);
            for (int i = 0; i < added.Length; i++) if (!keys.Contains(added[i])) keys.Add(added[i]);
            var undefinedKeys = new System.Collections.Generic.List<string>();
            for (int i = 0; i < keys.Count; i++)
            {
                bool now = Array.IndexOf(undefinedAdded, keys[i]) >= 0 || (Array.IndexOf(defined, keys[i]) < 0 && baseSpec.Has(keys[i]) && baseSpec.IsUndefined(keys[i]));
                if (now) undefinedKeys.Add(keys[i]);
            }
            SetKeys.Invoke(spec, new object[] { keys.ToArray(), undefinedKeys.Count > 0 ? undefinedKeys.ToArray() : null });
            return spec;
        }

        /// <summary>physics.js gripSpec's `{ ...spec, hands }`.</summary>
        public static WeaponSpec WithHands(WeaponSpec baseSpec, string hands)
        {
            WeaponSpec spec = Respread(baseSpec, new[] { "hands" }, new string[0], new[] { "hands" });
            Set(spec, "Hands", hands);
            return spec;
        }

        public WeaponSpec GripSpec(WeaponSpec baseSpec, double length, double handle, double strikeFrom, double balance, bool hasPointFrom, double? pointFrom)
        {
            string[] added = hasPointFrom ? new[] { "length", "handle", "strikeFrom", "balance", "pointFrom", "gripOf" } : new[] { "length", "handle", "strikeFrom", "balance", "gripOf" };
            WeaponSpec spec = Respread(baseSpec, added, hasPointFrom && pointFrom == null ? new[] { "pointFrom" } : new string[0], added);
            Set(spec, "Length", (double?)length);
            Set(spec, "Handle", (double?)handle);
            Set(spec, "StrikeFrom", (double?)strikeFrom);
            Set(spec, "Balance", (double?)balance);
            if (hasPointFrom) Set(spec, "PointFrom", pointFrom);
            GripOf[spec] = baseSpec;
            var keys = new string[spec.Keys.Count];
            for (int i = 0; i < keys.Length; i++) keys[i] = spec.Keys[i];
            KeysOf[spec] = keys;
            return spec;
        }
    }

    /// <summary>A stroke: `{ t, spec }`.</summary>
    internal sealed class FakeStroke : IStroke
    {
        public FakeStroke(double t, MoveSpec spec)
        {
            T = t;
            Spec = spec;
        }

        public double T { get; set; }
        public MoveSpec Spec { get; }
    }

    internal sealed class FakePoleFighter : IPoleFighter
    {
        public double Yaw { get; set; }
    }

    internal sealed class FakePoleWeapon : IPoleWeapon
    {
        public WeaponSpec Spec { get; set; }
        public WeaponSpec GripBase { get; set; }
        public WeaponSpec GripSpec { get; set; }
        public Grip Grip { get; set; }
        public double[] Dir { get; set; }
        public double? OffSide { get; set; }
        public double? BraceLead { get; set; }
        public double? ChokeLead { get; set; }
        public IStroke GripStroke { get; set; }
    }

    internal sealed class FakeJumpBody : IJumpBody
    {
        public double[] MuscleForce { get; set; }
        public double[] MotorForce { get; set; }
        public double[] Masses { get; set; }
        public double[] TopSpeed { get; set; }
        public double Thigh { get; set; }
        public double Shank { get; set; }
        public double? Joints { get; set; }
        public double? GearFoot { get; set; }
        public double? Aerobic { get; set; }
        public double? BoneDensity { get; set; }
    }

    internal sealed class FakeWading : IJumpWading
    {
        public double? Jump { get; set; }
    }

    internal sealed class FakeJumpFighter : IJumpFighter
    {
        public IJumpBody Body { get; set; }
        public JumpBodyCache JumpBody { get; set; }
        public IJumpWading Wading { get; set; }
        public string State { get; set; }
        public bool Jump { get; set; }
        public bool Air { get; set; }
        public bool Crawling { get; set; }
        public bool Mount { get; set; }
        public bool Netted { get; set; }
        public bool Pain { get; set; }
        public bool Clinch { get; set; }
        public bool Pin { get; set; }
        public bool Pickup { get; set; }
        public bool Finisher { get; set; }
        public bool Kneel { get; set; }
        public bool Tending { get; set; }
        public bool Punch { get; set; }
        public double? Stagger { get; set; }
        public double? Dazed { get; set; }
        public double? JumpReadyAt { get; set; }
    }
}
