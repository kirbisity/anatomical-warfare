// Slice B6d: random armies made by the C# port equal by value to the JS's (unity/Tools~/probes-b6d-setups.mjs -> Probes~/b6d-setups/setups.json):
// eight rolls at seeds 1 to 8, each man (his own keys in order, JsPlain), the places (-0 as -0), lead, units, grades, era, core and the
// general's first three guards; gradeShares over tiers and sets of grades; pyramidCounts of ARMIES.optimal's pyramids by men and by budget; unitedit.js applyUnitEdit's women (womanRank's queue) over twelve legionaries.
// Kirbisity's Order's pyramid rolls (randomarmy.js pyramidArmy) the same way, against the probe's recorded rolls as they stand (its men carry
// `doctrine`, BodyInputs' since B-CEN);
// armythemes.js factionThemes over every pair of factions, the old keys and sides of several.
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class SetupsRollTests
    {
        /// <summary>The probe's plain(): numbers as String writes them, -0 as -0.</summary>
        internal static string Num(double v) => v == 0 && double.IsNegative(v) ? "-0" : Js.NumberToString(v);

        /// <summary>plain(places): each `[x, z]`, a place not given `undefined`.</summary>
        internal static string Places(List<double[]> places)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < places.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (places[i] == null) { sb.Append("undefined"); continue; }
                sb.Append('[');
                for (int k = 0; k < places[i].Length; k++) sb.Append(k > 0 ? "," : "").Append(Num(places[i][k]));
                sb.Append(']');
            }
            return sb.Append(']').ToString();
        }
    }
}
