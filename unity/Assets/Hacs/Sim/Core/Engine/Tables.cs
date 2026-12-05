// The immutable tables of a run (ENGINE-DESIGN 1.2): one instance shared by every world of it, reached as `world.Tables`.
// Partial: each slice that ports a module with tables adds its members in its own file and its load step to Load, in the module chain's order (design 3.3).
using System;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>physics/config.js: WORLD, SPACING and the per-fight switches.</summary>
        public readonly Config Config;

        private Tables(Config config)
        {
            Config = config;
        }

        /// <summary>Builds the tables from the data files: <paramref name="readData"/> returns the text of a file of Sim/Data by its name.</summary>
        public static Tables Load(Func<string, string> readData) => new Tables(Config.Read(Data.Parse(readData("physics-config.json"), "physics-config.json")));

        /// <summary>A Tables with <paramref name="config"/> (a Clone with a fight's switches) in place of this one's and every other table shared.</summary>
        public Tables With(Config config) => new Tables(config);

        /// <summary>
        /// The oracle's `--perturb 'module.js:PATH*k'` (tools/oracle.js:107): a new Tables with one number of one table scaled; this one is untouched.
        /// Only physics/config.js so far; another module's spec throws until its slice adds it.
        /// </summary>
        public Tables Perturbed(string spec)
        {
            int colon = spec.IndexOf(':');
            int star = spec.LastIndexOf('*');
            if (colon < 1 || star < colon + 2 || star == spec.Length - 1) throw new ArgumentException("--perturb " + spec + ": expected module.js:TABLE.key.key*factor");
            string module = spec.Substring(0, colon);
            if (module != "physics/config.js") throw new ArgumentException("--perturb " + spec + ": " + module + " is not ported yet");
            double factor = Js.ParseNumber(spec.Substring(star + 1));
            Config scaled = Config.Clone();
            scaled.Scale(spec.Substring(colon + 1, star - colon - 1), factor);
            return With(scaled);
        }
    }
}
