// src/peoples.js peopleBuilds (slice C4c), line for line: every people's ranks as builds (mean height, weight and training; cast.js builtLike).
// Port, don't improve: what the source does on an input the tables never give is kept (below).
//   - `of` naming a people that is not in the table: JS reads `undefined.heightCm` (a TypeError) when the first rank of that people is built;
//     here an InvalidOperationException at the same point (a people with no rank never reads it). `of` naming an Object.prototype key
//     ('constructor', 'toString': JS reads the function, whose heightCm is undefined, and every figure of that people is NaN) throws as an
//     unknown key does (the port reads the table only, as i18n's t() and armourkinds do).
//   - a base without `heightCm`/`weightKg`/`exercise` (a people that is itself `of` another: qi, qing1841) gives NaN, as undefined + 0 does.
//   - a people with no `ranks` (JS: Object.entries(undefined) throws a TypeError) throws an InvalidOperationException.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>
    /// One build of peopleBuilds, an object made in code: `{ ...rest, heightCm, weightKg, exercise }` (rest: the difference's other keys as it has them,
    /// in its key order), plus `mix` last for a rank that has one. <see cref="Keys"/> is the object's key order. The arrays are the table's own (a spread copies
    /// the reference: `ages` is the one array of the table, never a copy).
    /// </summary>
    public sealed class PeopleBuild
    {
        /// <summary>The object's keys in order (Object.keys).</summary>
        public readonly string[] Keys;
        public readonly double HeightCm;
        public readonly double WeightKg;
        public readonly double Exercise;
        /// <summary>`skill`, null where the object has none.</summary>
        public readonly double? Skill;
        /// <summary>`spread`, null where the object has none.</summary>
        public readonly double? Spread;
        /// <summary>`ages`: [[share, low, high]...], the table's own array; null where the object has none.</summary>
        public readonly double[][] Ages;
        /// <summary>`mix`: [share, a build that is a difference from this rank's] each; null where the object has none.</summary>
        public readonly PeopleMix[] Mix;

        internal PeopleBuild(string[] keys, double heightCm, double weightKg, double exercise, double? skill, double? spread, double[][] ages, PeopleMix[] mix)
        {
            Keys = keys;
            HeightCm = heightCm;
            WeightKg = weightKg;
            Exercise = exercise;
            Skill = skill;
            Spread = spread;
            Ages = ages;
            Mix = mix;
        }
    }

    /// <summary>A `mix` entry: `[share, build]`.</summary>
    public sealed class PeopleMix
    {
        public readonly double Share;
        public readonly PeopleBuild Build;

        internal PeopleMix(double share, PeopleBuild build)
        {
            Share = share;
            Build = build;
        }
    }

    public static class PeopleBuilds
    {
        /// <summary>peoples.js sumOf: `Math.round((base + (difference ?? 0)) * 10 ** places) / 10 ** places`.</summary>
        private static double SumOf(double baseValue, double? difference, double places) =>
            Js.Round((baseValue + Js.Coalesce(difference, 0.0)) * JsMath.Pow(10, places)) / JsMath.Pow(10, places);

        /// <summary>peoples.js withDifference(base, { heightCm, weightKg, exercise, ...rest }): <paramref name="dropMix"/> is the caller's `const { mix, ...own } = difference`.</summary>
        private static PeopleBuild WithDifference(double baseHeight, double baseWeight, double baseExercise, PeopleRank difference, bool dropMix)
        {
            int count = difference.Keys.Count;
            var keys = new string[count + 3];
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                string key = difference.Keys[i];
                if (key == "heightCm" || key == "weightKg" || key == "exercise") continue;
                if (dropMix && key == "mix") continue;
                keys[n++] = key;
            }
            keys[n++] = "heightCm";
            keys[n++] = "weightKg";
            keys[n++] = "exercise";
            Array.Resize(ref keys, n);
            // A mix kind that itself has a `mix` would keep it in `rest` as the raw pairs (the tables have none): not ported, loud.
            if (!dropMix && difference.Has("mix")) throw new InvalidOperationException("a mix kind with a mix of its own is not ported (no table has one)");
            return new PeopleBuild(keys, SumOf(baseHeight, difference.HeightCm, 0), SumOf(baseWeight, difference.WeightKg, 1), SumOf(baseExercise, difference.Exercise, 3),
                difference.Skill, difference.Spread, difference.Ages, null);
        }

        /// <summary>
        /// peoples.js peopleBuilds(peoples = PEOPLES): `{ people: { rank: build } }`. <paramref name="peoples"/> null is JS's undefined (the table
        /// <paramref name="tables"/> holds).
        /// </summary>
        public static OrderedMap<string, OrderedMap<string, PeopleBuild>> Of(PeoplesTables tables, TableMap<PeopleSpec> peoples = null)
        {
            peoples = peoples ?? tables.Peoples;
            var builds = new OrderedMap<string, OrderedMap<string, PeopleBuild>>(true);
            for (int p = 0; p < peoples.Count; p++)
            {
                string name = peoples.KeyAt(p);
                PeopleSpec people = peoples.ValueAt(p);
                bool hasBase = string.IsNullOrEmpty(people.Of) || peoples[people.Of] != null;
                PeopleSpec baseSpec = string.IsNullOrEmpty(people.Of) ? people : peoples[people.Of];
                var ranksBuilt = new OrderedMap<string, PeopleBuild>(true);
                builds[name] = ranksBuilt;
                if (people.Ranks == null) throw new InvalidOperationException(name + ": no ranks (JS: Object.entries(undefined) throws a TypeError)");
                for (int r = 0; r < people.Ranks.Count; r++)
                {
                    string rank = people.Ranks.KeyAt(r);
                    PeopleRank difference = people.Ranks.ValueAt(r);
                    if (difference == null) throw new InvalidOperationException(name + "." + rank + ": a null difference (JS: destructuring null throws a TypeError)");
                    if (!hasBase) throw new InvalidOperationException(name + ": `of` " + people.Of + " is not a people (JS: reading heightCm of undefined throws a TypeError)");
                    PeopleBuild build = WithDifference(Js.Coalesce(baseSpec.HeightCm, double.NaN), Js.Coalesce(baseSpec.WeightKg, double.NaN), Js.Coalesce(baseSpec.Exercise, double.NaN), difference, true);
                    if (difference.Mix != null)
                    {
                        var mix = new PeopleMix[difference.Mix.Length];
                        for (int m = 0; m < mix.Length; m++)
                        {
                            JsValue[] pair = difference.Mix[m];
                            var kind = (PeopleRank)pair[1].Object;
                            mix[m] = new PeopleMix(pair[0].Number, WithDifference(build.HeightCm, build.WeightKg, build.Exercise, kind, false));
                        }
                        // `{ ...build, mix: ... }`: the build's keys, then mix.
                        var keys = new string[build.Keys.Length + 1];
                        Array.Copy(build.Keys, keys, build.Keys.Length);
                        keys[build.Keys.Length] = "mix";
                        build = new PeopleBuild(keys, build.HeightCm, build.WeightKg, build.Exercise, build.Skill, build.Spread, build.Ages, mix);
                    }
                    ranksBuilt[rank] = build;
                }
            }
            return builds;
        }
    }
}
