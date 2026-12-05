using System;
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
                // physics.js gripSpec's `{ ...spec, hands: grip }`.
                int at = name.IndexOf(':', 2);
                spec = WeaponSpec.JsWith(Spec(name.Substring(at + 1)), ("hands", name.Substring(2, at - 2)));
            }
            else if (name.StartsWith("g:", StringComparison.Ordinal))
            {
                int at = name.IndexOf(':', 2);
                string key = name.Substring(2, at - 2);
                double steps = Js.ToNumber(key.Substring(1));
                spec = PoleGrip.PoleGripSpec(PoleSpecs, Spec(name.Substring(at + 1)), steps * PoleGrip.Quantum, key[0] == 'b');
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
            if (spec.GripOf != null && PoleSpecs.TryGetValue(spec.GripOf, out OrderedMap<string, WeaponSpec> byGrip))
                foreach (var entry in byGrip) // js-for-of
                    if (entry.Value == spec) return "g:" + entry.Key + ":" + Name(spec.GripOf);
            return "x";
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

    internal sealed class FakeWading : IJumpWading
    {
        public double? Jump { get; set; }
    }

    internal sealed class FakeJumpFighter : IJumpFighter
    {
        public BodyModel Body { get; set; }
        public JumpBody JumpBody { get; set; }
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
