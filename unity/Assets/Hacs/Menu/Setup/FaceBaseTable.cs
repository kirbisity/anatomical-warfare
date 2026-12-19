using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The base heads and who is how much of each (src/facebases.js, its data src/facebases-data.js): the five bases, each of the 29 reference face sets' shares
    /// of them for a man and a woman, and the arithmetic over them. Plain numbers, so the face solver's mix of the heads is testable without the head's lattices.
    /// </summary>
    public static class FaceBaseTable
    {
        /// <summary>The base heads' ids.</summary>
        public static readonly IReadOnlyList<string> Bases = new[] { "westEurasian", "eastAsian", "african", "southeastAsian", "amerindian" };

        private static readonly Dictionary<string, double[][]> Sets = BuildSets();

        private static void Add(Dictionary<string, double[][]> d, string id, double[] male, double[] female) => d[id] = new[] { male, female };

        private static Dictionary<string, double[][]> BuildSets()
        {
            var d = new Dictionary<string, double[][]>();
            void Set(string id, double[] male, double[] female) => Add(d, id, male, female);
            Set("afghan", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("africanAmerican", new double[] { 0, 0, 0.567, 0.433, 0 }, new double[] { 0, 0, 0.425, 0.575, 0 });
            Set("blackSouthAfrican", new double[] { 0, 0, 1, 0, 0 }, new double[] { 0, 0, 1, 0, 0 });
            Set("british", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("chinese", new double[] { 0, 1, 0, 0, 0 }, new double[] { 0, 1, 0, 0, 0 });
            Set("dutch", new double[] { 0.856, 0, 0, 0, 0.144 }, new double[] { 0.84, 0, 0, 0, 0.16 });
            Set("ethiopian", new double[] { 0.29, 0.103, 0.226, 0.381, 0 }, new double[] { 0.204, 0, 0.205, 0.591, 0 });
            Set("filipino", new double[] { 0, 0, 0, 1, 0 }, new double[] { 0, 0, 0, 1, 0 });
            Set("finnish", new double[] { 0.861, 0, 0, 0.139, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("french", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("german", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("graecoRoman", new double[] { 0.413, 0.115, 0, 0, 0.472 }, new double[] { 0.485, 0.159, 0, 0, 0.356 });
            Set("iranian", new double[] { 0.771, 0.229, 0, 0, 0 }, new double[] { 0.848, 0.152, 0, 0, 0 });
            Set("irish", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("japanese", new double[] { 0, 1, 0, 0, 0 }, new double[] { 0, 1, 0, 0, 0 });
            Set("jurchen", new double[] { 0, 0.868, 0, 0.132, 0 }, new double[] { 0, 0.866, 0, 0.134, 0 });
            Set("korean", new double[] { 0, 1, 0, 0, 0 }, new double[] { 0, 1, 0, 0, 0 });
            Set("mexican", new double[] { 0.555, 0, 0.151, 0.134, 0.16 }, new double[] { 0.518, 0, 0, 0.23, 0.251 });
            Set("mongolian", new double[] { 0, 1, 0, 0, 0 }, new double[] { 0, 1, 0, 0, 0 });
            Set("preColonialAndean", new double[] { 0, 0, 0, 0, 1 }, new double[] { 0, 0, 0, 0, 1 });
            Set("puertoRican", new double[] { 0.651, 0, 0.349, 0, 0 }, new double[] { 0.756, 0, 0.244, 0, 0 });
            Set("russian", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("spanish", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("swedish", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("swiss", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            Set("thai", new double[] { 0.167, 0, 0, 0.833, 0 }, new double[] { 0.11, 0, 0, 0.89, 0 });
            Set("uzbek", new double[] { 0.206, 0.534, 0, 0.128, 0.132 }, new double[] { 0.39, 0.391, 0, 0, 0.219 });
            Set("westAfrican", new double[] { 0, 0, 1, 0, 0 }, new double[] { 0, 0, 1, 0, 0 });
            Set("whiteAmerican", new double[] { 1, 0, 0, 0, 0 }, new double[] { 1, 0, 0, 0, 0 });
            return d;
        }


        private static readonly Dictionary<string, string[]> Picks = BuildPicks();

        private static Dictionary<string, string[]> BuildPicks()
        {
            var d = new Dictionary<string, string[]>();
            void P(string set, string male, string female) => d[set] = new[] { male, female };
            P("british", "british-m2", "british-w3");
            P("dutch", "dutch-m2", "dutch-w3");
            P("finnish", "finnish-m1", "finnish-w1");
            P("french", "french-m3", "french-w1");
            P("german", "german-m2", "german-w4");
            P("irish", "irish-m2", "irish-w4");
            P("russian", "russian-m1", "russian-w4");
            P("spanish", "spanish-m3", "spanish-w2");
            P("swedish", "swedish-m1", "swedish-w1");
            P("swiss", "swiss-m1", "swiss-w4");
            P("afghan", "afghan-m3", "afghan-w1");
            P("iranian", "iranian-m3", "iranian-w4");
            P("uzbek", "uzbek-m2", "uzbek-w2");
            P("chinese", "chinese-m2", "chinese-w2");
            P("japanese", "japanese-m2", "japanese-w4");
            P("korean", "korean-m4", "korean-w1");
            P("mongolian", "mongolian-m1", "mongolian-w4");
            P("filipino", "filipino-m3", "filipino-w3");
            P("thai", "thai-m4", "thai-w1");
            P("blackSouthAfrican", "blackSouthAfrican-m4", "blackSouthAfrican-w3");
            P("ethiopian", "ethiopian-m4", "ethiopian-w1");
            P("westAfrican", "westAfrican-m1", "westAfrican-w4");
            P("africanAmerican", "africanAmerican-m4", "africanAmerican-w1");
            P("mexican", "mexican-m4", "mexican-w4");
            P("puertoRican", "puertoRican-m1", "puertoRican-w4");
            P("whiteAmerican", "whiteAmerican-m4", "whiteAmerican-w4");
            P("graecoRoman", "graecoRoman-m2", "graecoRoman-w1");
            P("jurchen", "jurchen-m4", "jurchen-w3");
            P("preColonialAndean", "preColonialAndean-m3", "preColonialAndean-w1");
            return d;
        }

        /// <summary>The face a set is shown by (facecatalog.js picks): its master sheets' man or woman. A set that is none gives "set-m1" / "set-w1".</summary>
        public static string PickOf(string setId, bool female) =>
            setId != null && Picks.TryGetValue(setId, out string[] p) ? p[female ? 1 : 0] : (setId ?? "british") + (female ? "-w1" : "-m1");

        /// <summary>The reference sets there are (in the table's order).</summary>
        public static IEnumerable<string> SetIds => Sets.Keys;

        /// <summary>The set a face id is of ("british-m2" is british), or null for an id that is none of the 232's.</summary>
        public static string SetOf(string faceId)
        {
            if (faceId == null || faceId.Length < 4) return null;
            int at = faceId.Length - 3;
            if (faceId[at] != '-' || (faceId[at + 1] != 'm' && faceId[at + 1] != 'w') || faceId[at + 2] < '1' || faceId[at + 2] > '4') return null;
            string set = faceId.Substring(0, at);
            return Sets.ContainsKey(set) ? set : null;
        }

        /// <summary>The sex of a face id's face (faceIdSex).</summary>
        public static string SexOfFace(string faceId) => faceId != null && faceId.Length >= 3 && faceId.Substring(faceId.Length - 3, 2) == "-w" ? "female" : "male";

        /// <summary>Shares of the bases made whole (wholeBaseWeights): none below zero, summing to one; an even share of every base for none that count.</summary>
        public static double[] Whole(double[] given)
        {
            int n = Bases.Count;
            var shares = new double[n];
            double total = 0;
            for (int i = 0; i < n; i++)
            {
                double v = given != null && i < given.Length ? given[i] : 0;
                shares[i] = double.IsNaN(v) ? 0 : Math.Max(0, v);
                total += shares[i];
            }
            var result = new double[n];
            for (int i = 0; i < n; i++) result[i] = total > 1e-9 ? shares[i] / total : 1.0 / n;
            return result;
        }

        /// <summary>A set's shares of the bases for a sex (baseWeightsFor); an even share of every base for a set there is not.</summary>
        public static double[] WeightsFor(string setId, bool female) =>
            Whole(setId != null && Sets.TryGetValue(setId, out double[][] w) ? w[female ? 1 : 0] : null);

        /// <summary>Several shares mixed (mixBaseWeights): each [weights, how much of it].</summary>
        public static double[] Mix(IReadOnlyList<KeyValuePair<double[], double>> parts)
        {
            var mixed = new double[Bases.Count];
            foreach (KeyValuePair<double[], double> part in parts)
                for (int i = 0; i < mixed.Length; i++) mixed[i] += part.Key[i] * part.Value;
            return Whole(mixed);
        }

        /// <summary>The shares of a head that stands for several sets (regionBaseWeights): the first's, with <paramref name="blend"/> of the second's.</summary>
        public static double[] RegionWeights(IReadOnlyList<string> regions, bool female, double blend)
        {
            var sets = new List<string>();
            foreach (string r in regions) if (r != null && Sets.ContainsKey(r)) sets.Add(r);
            if (sets.Count == 0) return Whole(null);
            string second = sets.Count > 1 ? sets[1] : sets[0];
            return Mix(new[]
            {
                new KeyValuePair<double[], double>(WeightsFor(sets[0], female), 1 - blend),
                new KeyValuePair<double[], double>(WeightsFor(second, female), blend),
            });
        }

        /// <summary>The base a mix is most of (leadingBase): the first of equals.</summary>
        public static string Leading(double[] weights)
        {
            int best = 0;
            for (int i = 0; i < Bases.Count; i++) if (weights[i] > weights[best]) best = i;
            return Bases[best];
        }
    }
}
