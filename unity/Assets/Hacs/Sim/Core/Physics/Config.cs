// src/physics/config.js (slice C1): WORLD and SPACING, the fight world's tuning, as typed classes (ConfigTypes.g.cs, generated from the JS).
// WORLD's values are loaded from Sim/Data/physics-config.json; SPACING's are generated; `Math.PI / n` leaves are computed.
using System;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// One node of the config tree: the generated classes' common face. The typed fields are the normal way in (`config.World.Fists.Bare.Radius`);
    /// these members are for the source's lookups by a runtime key (`WORLD.limbTwist[kind]`, `WORLD.tiers.stride[tier]`, `Object.keys`) and for the
    /// perturbation. An absent key is null, as `undefined` is.
    /// </summary>
    public abstract class ConfigObject
    {
        /// <summary>Object.keys order of this node (the source's key order).</summary>
        public abstract string[] Keys();

        /// <summary>The number under <paramref name="key"/>, or null if the key is absent or holds something else.</summary>
        public abstract double? Num(string key);

        /// <summary>The array of numbers under <paramref name="key"/> (the table's own array, not a copy: do not write into it), or null.</summary>
        public abstract double[] Arr(string key);

        public abstract string Str(string key);

        public abstract ConfigObject Obj(string key);

        /// <summary>
        /// The object or array under <paramref name="key"/>, or null: a ConfigObject, an array of numbers, or (engine-review RULING-6) a node
        /// read into the census class of its JS kind (WORLD.heat.climates' Climate, WORLD.walk.stance's Stance: gen-config KINDS), which Obj
        /// does not give (it is not a ConfigObject). The generated class of a parent of such nodes overrides it to give them too.
        /// </summary>
        public virtual object Held(string key) => (object)Obj(key) ?? Arr(key);

        /// <summary>Multiplies the number at <c>path[at..]</c> of this node in place (an array element is <c>key.index</c>); throws ArgumentException if the path is not a number.</summary>
        public abstract void Scale(string[] path, int at, double k);

        protected static double[] ReadNumbers(DataNode n)
        {
            var a = new double[n.Count];
            for (int i = 0; i < a.Length; i++) a[i] = n[i].Number();
            return a;
        }

        // `at` is the array's key in the path: the element's index follows it, and ends the path.
        protected static void ScaleElement(double[] a, string[] path, int at, double k)
        {
            // a canonical array index: digits only, no leading zero unless "0", below the length (as JS's `array["01"]`, `array["1.0"]`, `array["-0"]`, `array[" 1"]` are undefined)
            string s = at + 2 == path.Length ? path[at + 1] : "";
            bool canonical = s.Length > 0 && s.Length < 10 && (s.Length == 1 || s[0] != '0');
            int i = 0;
            for (int c = 0; canonical && c < s.Length; c++)
            {
                canonical = s[c] >= '0' && s[c] <= '9';
                i = i * 10 + (s[c] - '0');
            }
            if (!canonical || i >= a.Length) throw new ArgumentException(string.Join(".", path) + " is not a number of the table");
            a[i] *= k;
        }
    }

    /// <summary>
    /// The fight world's tuning: `WORLD` and `SPACING` of src/physics/config.js, and (as later slices add them, in other partial files) the per-fight
    /// switches of other modules (`TABLE_DUEL.enabled`, `CROWD_GRID.enabled`). Reached as `tables.Config`. The two references are fixed; the tables
    /// they hold are written only on a Clone made for the purpose (a test's or the oracle's change), before it goes into a Tables: never during a fight.
    /// </summary>
    public sealed partial class Config
    {
        public readonly CfgWorld World;
        public readonly CfgSpacing Spacing;

        public Config(CfgWorld world, CfgSpacing spacing)
        {
            World = world;
            Spacing = spacing;
        }

        /// <summary>From the parsed physics-config.json (its `tables.WORLD`); SPACING is the source's own.</summary>
        public static Config Read(DataNode file) => new Config(CfgWorld.Read(file["tables"]["WORLD"]), CfgSpacing.Source());

        /// <summary>A deep copy: nothing is shared with this one, so the copy can be changed.</summary>
        public Config Clone() => new Config(World.Clone(), Spacing.Clone()).CloneSwitches(this);

        /// <summary>
        /// Multiplies one number: <c>WORLD.fists.bare.radius</c>, <c>SPACING.foot</c>, an array element as <c>WORLD.skill.edgeTilt.0</c>
        /// (the oracle's --perturb path, tools/oracle.js:107). Changes this config in place: call it on a Clone.
        /// </summary>
        public void Scale(string path, double factor)
        {
            string[] keys = path.Split('.');
            if (keys.Length < 2) throw new ArgumentException(path + " is not a number of the table");
            if (keys[0] == "WORLD") World.Scale(keys, 1, factor);
            else if (keys[0] == "SPACING") Spacing.Scale(keys, 1, factor);
            else throw new ArgumentException(path + ": config.js exports WORLD and SPACING");
        }
    }
}
