// A battle's muster as an entry carries it (main.js chooseLevel's `setup`, muster.js musterLevel's: musterview.js onStart hands back
// `{ cast: { red, blue }, places: { red, blue }, lead }`): plain data, read as the MusterSetup the engine takes (BoutSetup.Muster).
//   cast    each side's men, their inputs as a roster's (BodyInputs.Read), in order;
//   places  a side's men's [x, z] in that side's own frame (a side set up by hand), or null / missing for a side drawn up by its level;
//   lead    the man played, `{ corner, index }`, or null / missing.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    public static class GameMusters
    {
        /// <summary>A muster from its JSON object; a side the cast lacks, or a shape that is no muster, is thrown naming where.</summary>
        public static MusterSetup Read(DataNode node)
        {
            if (node == null || !node.IsObject) throw new ArgumentException("a muster is an object { cast, places?, lead? }");
            if (!node.Has("cast") || !node["cast"].IsObject) throw new ArgumentException("a muster's `cast` is an object { red: [men], blue: [men] }");
            var cast = new CastSides();
            var places = new OrderedMap<string, List<double[]>>();
            string[] corners = { "red", "blue" };
            for (int c = 0; c < corners.Length; c++)
            {
                string corner = corners[c];
                DataNode men = node["cast"].Has(corner) ? node["cast"][corner] : null;
                if (men == null || !men.IsArray) throw new ArgumentException("a muster's cast has no list of men for " + corner);
                var side = new List<BodyInputs>();
                foreach (DataNode man in men.Items) side.Add(BodyInputs.Read(man, new TableLinks())); // js-for-of (a read)
                cast[corner] = side;
                places[corner] = Places(node, corner, side.Count);
            }
            LevelPlain lead = LevelPlain.Undefined;
            if (node.Has("lead") && !node["lead"].IsNull)
            {
                DataNode led = node["lead"];
                if (!led.IsObject || !led.Has("corner") || !led["corner"].IsString || !led.Has("index") || !led["index"].IsNumber)
                    throw new ArgumentException("a muster's `lead` is { corner, index }");
                lead = LevelPlain.From(led);
            }
            return new MusterSetup { Cast = cast, Places = places, Lead = lead, Battle = null };
        }

        private static List<double[]> Places(DataNode node, string corner, int men)
        {
            if (!node.Has("places") || node["places"].IsNull || !node["places"].Has(corner) || node["places"][corner].IsNull) return null;
            DataNode given = node["places"][corner];
            if (!given.IsArray) throw new ArgumentException("a muster's places for " + corner + " are a list of [x, z]");
            if (given.Count != men) throw new ArgumentException("a muster's " + corner + " has " + men + " men but " + given.Count + " places");
            var list = new List<double[]>();
            foreach (DataNode at in given.Items) // js-for-of (a read)
            {
                if (!at.IsArray || at.Count != 2 || !at[0].IsNumber || !at[1].IsNumber) throw new ArgumentException("a muster's place is [x, z]");
                list.Add(new[] { at[0].Number(), at[1].Number() });
            }
            return list;
        }
    }
}
