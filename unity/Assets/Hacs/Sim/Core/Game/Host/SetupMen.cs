// The men a setup screen puts on the ground (muster.js, musterview.js; custombattle.js), as plain data the menu can hold without naming a body:
// `MusterMan` is a unit, a place and the man himself, and `SetupMen` makes them (a unit's man, the level's own army drawn up), and writes what the
// screen hands back: a battle card's muster (GameMusters reads it) or a custom battle's file (SettleBattle settles it).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>One man put on a side's ground: the unit he is of (its id), where he stands (x, z in the arena's frame) and the man himself.</summary>
    public sealed class MusterMan
    {
        public string Unit;
        public double X, Z;
        /// <summary>Which man of his unit he is (the seed he is made from: a screen puts many and takes some away).</summary>
        public int Serial;
        /// <summary>The man himself: made when first wanted (a cost, a drawing up, the hand-back), unless the level gave him.</summary>
        public BodyInputs Inputs;
        /// <summary>What the player changed of him (ManBuild), laid over him as the battle makes him; null: nothing.</summary>
        public LevelPlain Build;
    }

    public static class SetupMen
    {
        /// <summary>One man of <paramref name="unit"/>: the number <paramref name="serial"/> picks his own seed (a battle's units make from a random, a custom battle's by index).</summary>
        public static BodyInputs Make(SetupUnit unit, int serial)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            return unit.MakeWith != null ? unit.MakeWith(Rng.Seeded(1000 + serial)) : unit.MakeAt(serial);
        }

        /// <summary>
        /// The level's own army of <paramref name="corner"/> as a muster starts from it (musterview.js: `cast[corner]` drawn up as the level has it): each man
        /// of a unit the side has, in the level's order; a man of no unit is left out.
        /// </summary>
        public static List<MusterMan> OwnArmy(GameContent content, ScenarioLevel level, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (level == null) throw new ArgumentNullException(nameof(level));
            var own = new List<BodyInputs>();
            if (level.Cast != null) own = level.Cast(Rng.Seeded(1))[corner] ?? own;
            else
                foreach ((BodyInputs inputs, string side) in content.Scenarios.ScenarioFighters(level)) if (side == corner) own.Add(inputs); // js-for-of
            List<SetupUnit> units = content.Muster.UnitsOf(level, corner);
            List<double[]> places = content.Muster.DrawUp(level, corner, own, "level");
            var men = new List<MusterMan>();
            for (int i = 0; i < own.Count; i++)
            {
                SetupUnit unit = content.Muster.UnitOf(units, own[i]);
                if (unit == null || places[i] == null) continue;
                men.Add(new MusterMan { Unit = unit.Id, X = places[i][0], Z = places[i][1], Inputs = own[i] });
            }
            return men;
        }

        /// <summary>A side's men as a custom battle's file holds them (`sides[corner].men`).</summary>
        public static List<MusterMan> FileArmy(LevelPlain battle, string corner)
        {
            var men = new List<MusterMan>();
            LevelPlain given = battle["sides"][corner]["men"];
            for (int i = 0; i < given.Count; i++)
            {
                LevelPlain man = given[i];
                if (man["unit"].Kind != LevelPlain.Kinds.String || man["at"].Count < 2) continue;
                men.Add(new MusterMan { Unit = man["unit"].Text(), X = man["at"][0].Number(), Z = man["at"][1].Number(), Serial = i, Build = ManBuild.Is(man[ManBuild.Key]) ? man[ManBuild.Key] : null });
            }
            return men;
        }

        /// <summary>The men's inputs, in order, for a cost or a drawing up; a man with none of his own is made of his unit (<paramref name="units"/>), once.</summary>
        public static List<BodyInputs> InputsOf(IReadOnlyList<SetupUnit> units, List<MusterMan> men)
        {
            var list = new List<BodyInputs>();
            for (int i = 0; i < men.Count; i++)
            {
                if (men[i].Inputs == null)
                {
                    SetupUnit unit = null;
                    for (int u = 0; u < units.Count && unit == null; u++) if (units[u].Id == men[i].Unit) unit = units[u];
                    if (unit == null) throw new ArgumentException("no unit '" + men[i].Unit + "' on this side");
                    men[i].Inputs = Make(unit, men[i].Serial);
                }
                list.Add(men[i].Inputs);
            }
            return list;
        }

        /// <summary>
        /// musterview.js onStart's hand-back for a battle card: `{ cast: { red, blue }, places: { red, blue }, lead? }` as JSON, every man of both sides
        /// with his own inputs and the place he stands; <paramref name="leadCorner"/> (red or blue, or null for none) names the man played, the first of that side.
        /// </summary>
        public static string MusterJson(IReadOnlyList<SetupUnit> redUnits, List<MusterMan> red, IReadOnlyList<SetupUnit> blueUnits, List<MusterMan> blue, string leadCorner = null)
        {
            var json = new JsJson().Open();
            json.Object("cast");
            WriteSide(json, "red", InputsOf(redUnits, red), null);
            WriteSide(json, "blue", InputsOf(blueUnits, blue), null);
            json.Close();
            json.Object("places");
            WriteSide(json, "red", null, red);
            WriteSide(json, "blue", null, blue);
            json.Close();
            if (leadCorner != null) json.Object("lead").Value("corner", leadCorner).Value("index", 0).Close();
            return json.Close().Text;
        }

        private static void WriteSide(JsJson json, string corner, List<BodyInputs> inputs, List<MusterMan> places)
        {
            json.Key(corner).OpenArray();
            if (inputs != null) for (int i = 0; i < inputs.Count; i++) BodyInputsJson.Write(json, inputs[i]);
            else for (int i = 0; i < places.Count; i++) json.OpenArray().Number(places[i].X).Number(places[i].Z).CloseArray();
            json.CloseArray();
        }

        /// <summary>
        /// A custom battle's file with each side's men as the screen has them (custombattle.js: `sides[corner] = { men: [{ unit, at }], formation: 'hand' }`), the
        /// man played the <paramref name="leadIndex"/>th of <paramref name="leadCorner"/> (null: none named), the whole settled (kept inside the ground and the caps).
        /// <paramref name="redGeneral"/> and <paramref name="blueGeneral"/> are the sides' chosen generals (the index of the man who `leads` his side, bearing its
        /// standard and commanding it, custombattle.js; -1: none chosen, the side's own).
        /// </summary>
        public static LevelPlain CustomFile(GameContent content, LevelPlain battle, List<MusterMan> red, List<MusterMan> blue, string leadCorner = null,
            int leadIndex = 0, int redGeneral = -1, int blueGeneral = -1, LevelPlain redEdits = null, LevelPlain blueEdits = null, bool redGenerated = false, bool blueGenerated = false)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            LevelPlain lead = leadCorner == null ? LevelPlain.Null : LevelPlain.Object(("corner", LevelPlain.Of(leadCorner)), ("index", LevelPlain.Of(leadIndex)));
            LevelPlain made = battle.With(("sides", LevelPlain.Object(("red", FileSide(red, redGeneral, redEdits, redGenerated)), ("blue", FileSide(blue, blueGeneral, blueEdits, blueGenerated)))), ("lead", lead));
            return content.Custom.SettleBattle(made);
        }

        private static LevelPlain FileSide(List<MusterMan> men, int general, LevelPlain edits, bool generated)
        {
            var list = new List<LevelPlain>();
            for (int i = 0; i < men.Count; i++)
            {
                var at = LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(men[i].X), LevelPlain.Of(men[i].Z) });
                var man = new List<(string, LevelPlain)> { ("unit", LevelPlain.Of(men[i].Unit)), ("at", at) };
                if (i == general) man.Add(("leads", LevelPlain.Of(true)));
                if (men[i].Build != null) man.Add((ManBuild.Key, men[i].Build));
                list.Add(LevelPlain.Object(man.ToArray()));
            }
            // (the side's unit edits, `{ unit: { fed?, armour?, women? } }`, and whether the game rolled it: settleBattle keeps both)
            var side = new List<(string, LevelPlain)> { ("men", LevelPlain.Array(list)), ("formation", LevelPlain.Of("hand")) };
            if (generated) side.Add(("generated", LevelPlain.Of(true)));
            if (edits != null && edits.Kind == LevelPlain.Kinds.Object && edits.Keys.Count > 0) side.Add(("edits", edits));
            return LevelPlain.Object(side.ToArray());
        }
    }
}
