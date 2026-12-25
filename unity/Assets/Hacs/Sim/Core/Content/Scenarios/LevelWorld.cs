// What createWorld takes of a level (slice B6a): its plain `arena`, `rules` and `formation` (LevelPlain, as scenarios.js made them) as the engine's
// Arena, Rules and formation orders (WorldOptions.Formation), each key in the JS object's order (the Arena's and a Drill's key logs). A key the
// engine's types do not hold is thrown (NotPortedException naming it), never dropped: a level that has one waits on it (unity/Docs~/lead/needs).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>A level's `formation` as createWorld takes it: the plain object (the call's record) and the engine's orders by corner.</summary>
    public sealed class LevelFormation
    {
        public LevelPlain LevelPlain;
        public OrderedMap<string, SideOrder> Orders;
    }

    public static class LevelWorld
    {
        private static double? Num(LevelPlain v) => v.NumberOrNull;

        /// <summary>
        /// A level's `arena` as the engine's Arena (null for undefined), its keys logged in the object's order (an empty log, then each key
        /// logged where it is written, so keylog-scan sees each); its `works` the object given (the level's own, by reference:
        /// Scenarios.ArenaOf), thrown where none is.
        /// </summary>
        public static Arena ArenaOf(LevelPlain plain, string level, Works works = null)
        {
            if (plain == null || plain.IsUndefined) return null;
            var arena = new Arena();
            arena.JsKeysFrom();
            for (int i = 0; i < plain.Keys.Count; i++)
            {
                string key = plain.Keys[i];
                LevelPlain v = plain[key];
                switch (key)
                {
                    case "halfX": arena.HalfX = v.Number(); arena.JsSet("halfX"); break;
                    case "halfZ": arena.HalfZ = v.Number(); arena.JsSet("halfZ"); break;
                    case "ring": arena.Ring = v.Bool(); arena.JsSet("ring"); break;
                    case "camps": arena.Camps = v.Bool(); arena.JsSet("camps"); break;
                    case "forts": arena.Forts = v.Bool(); arena.JsSet("forts"); break;
                    case "paddies": arena.Paddies = v.Bool(); arena.JsSet("paddies"); break;
                    case "storm": arena.Storm = v.Bool(); arena.JsSet("storm"); break;
                    case "open": arena.Open = v.Bool(); arena.JsSet("open"); break;
                    case "drop":
                        arena.Drop = new Drop { At = v["at"].Number(), Floor = v["floor"].Number(), To = v["to"].Number(), Reason = v["reason"].Text() };
                        arena.JsSet("drop");
                        Strict(v, "drop", "at", "floor", "to", "reason");
                        break;
                    case "works":
                        // (The given works, the level's own; else works made in code and held in the plain: custombattle.js customPyongyang's.)
                        arena.Works = works ?? v.HeldWorks ?? throw new NotPortedException("scenarios.js SCENARIOS." + level + ".arena.works (B6a: no works object given)");
                        arena.JsSet("works");
                        break;
                    default: throw new NotPortedException("scenarios.js SCENARIOS." + level + ".arena." + key + " (B6a: the level's arena reader has no " + key + " yet)");
                }
            }
            return arena;
        }

        /// <summary>A level's `rules` (null for undefined).</summary>
        public static Rules RulesOf(LevelPlain plain, string level)
        {
            if (plain == null || plain.IsUndefined) return null;
            var rules = new Rules();
            for (int i = 0; i < plain.Keys.Count; i++)
            {
                string key = plain.Keys[i];
                LevelPlain v = plain[key];
                switch (key)
                {
                    case "rain": rules.Rain = v.Bool(); break;
                    case "noPins": rules.NoPins = v.Bool(); break;
                    case "noStandards": rules.NoStandards = v.Bool(); break;
                    case "holds": rules.Holds = v.Text(); break;
                    default: throw new NotPortedException("scenarios.js SCENARIOS." + level + ".rules." + key + " (the engine's Rules has no " + key + ")");
                }
            }
            return rules;
        }

        /// <summary>A level's `formation` (null for undefined): each corner's order (a corner holding undefined left out, as createWorld reads none).</summary>
        public static LevelFormation FormationOf(LevelPlain plain, string level)
        {
            if (plain == null || plain.IsUndefined) return null;
            var orders = new OrderedMap<string, SideOrder>();
            for (int i = 0; i < plain.Keys.Count; i++)
            {
                string corner = plain.Keys[i];
                LevelPlain n = plain[corner];
                if (n.IsNullish) continue;
                string at = "scenarios.js SCENARIOS." + level + ".formation." + corner;
                var order = new SideOrder();
                for (int k = 0; k < n.Keys.Count; k++)
                {
                    string key = n.Keys[k];
                    LevelPlain v = n[key];
                    if (v.IsUndefined) continue;
                    switch (key)
                    {
                        case "front": order.Front = Num(v); break;
                        case "spacing": order.Spacing = Num(v); break;
                        case "rowSpacing": order.RowSpacing = Num(v); break;
                        case "perRow": order.PerRow = Num(v); break;
                        case "loose": order.Loose = Num(v); break;
                        case "shootersFront": order.ShootersFront = Num(v); break;
                        case "placed": order.Placed = v.IsNull ? (bool?)null : v.Bool(); break;
                        case "facing": order.Facing = v.IsNull ? null : v.Text(); break;
                        case "discipline": order.Discipline = Num(v); break;
                        case "quarter": order.Quarter = Num(v); break;
                        case "worn": order.Worn = Num(v); break;
                        case "surprised": order.Surprised = Num(v); break;
                        case "layout": order.Layout = LayoutOf(v); break;
                        case "wings": order.Wings = WingsOf(v, at); break;
                        case "drill": order.Drill = DrillOf(v, at); break;
                        case "train":
                            Strict(v, at + ".train", "back", "across");
                            order.Train = new TrainOrder { Back = Num(v["back"]), Across = Num(v["across"]) };
                            break;
                        case "ambush":
                            Strict(v, at + ".ambush", "signal");
                            order.Ambush = new AmbushOrder { Signal = Num(v["signal"]) };
                            break;
                        case "marched":
                            order.Marched = MarchOf(v, at + ".marched");
                            break;
                        default: throw new NotPortedException(at + "." + key + " (WorldOptions' SideOrder has no " + key + ")");
                    }
                }
                orders[corner] = order;
            }
            return new LevelFormation { LevelPlain = plain, Orders = orders };
        }

        private static MarchOrder MarchOf(LevelPlain v, string at)
        {
            Strict(v, at, "metres", "pace", "ground", "restHours", "fed", "drank", "then", "note"); // (`note`: where the numbers are from, read by no one here)
            return new MarchOrder
            {
                Metres = Num(v["metres"]), Pace = Num(v["pace"]), Ground = Num(v["ground"]), RestHours = Num(v["restHours"]), Fed = Num(v["fed"]), Drank = Num(v["drank"]),
                Then = v["then"].IsUndefined || v["then"].IsNull ? null : MarchOf(v["then"], at + ".then"),
            };
        }

        private static void Strict(LevelPlain v, string at, params string[] keys)
        {
            for (int i = 0; i < v.Keys.Count; i++)
                if (Array.IndexOf(keys, v.Keys[i]) < 0) throw new NotPortedException(at + "." + v.Keys[i] + " (no field holds it)");
        }

        private static double[][] LayoutOf(LevelPlain v)
        {
            if (v.IsNull) return null;
            var layout = new double[v.Count][];
            for (int i = 0; i < layout.Length; i++)
            {
                LevelPlain spot = v[i];
                if (spot.IsNullish) continue;
                layout[i] = new double[spot.Count];
                for (int k = 0; k < layout[i].Length; k++) layout[i][k] = spot[k].Number();
            }
            return layout;
        }

        private static WingsOrder WingsOf(LevelPlain v, string at)
        {
            if (v.IsNull) return null;
            Strict(v, at + ".wings", "side", "out", "back", "abreast", "spacing", "rankBack", "release", "by", "styles");
            var wings = new WingsOrder
            {
                Side = Num(v["side"]), Out = Num(v["out"]), Back = Num(v["back"]), Abreast = Num(v["abreast"]), Spacing = Num(v["spacing"]),
                RankBack = Num(v["rankBack"]), Release = Num(v["release"]), By = Num(v["by"]),
            };
            LevelPlain styles = v["styles"];
            if (!styles.IsNullish)
            {
                wings.Styles = new string[styles.Count];
                for (int i = 0; i < wings.Styles.Length; i++) wings.Styles[i] = styles[i].Text();
            }
            return wings;
        }

        private static Drill DrillOf(LevelPlain v, string at)
        {
            if (v.IsNull) return null;
            var drill = new Drill();
            drill.JsKeysFrom();
            for (int i = 0; i < v.Keys.Count; i++)
            {
                string key = v.Keys[i];
                LevelPlain x = v[key];
                switch (key)
                {
                    case "advance": drill.Advance = x.Bool(); drill.JsSet("advance"); break;
                    case "charge": drill.Charge = x.Number(); drill.JsSet("charge"); break;
                    case "testudo": drill.Testudo = x.Bool(); drill.JsSet("testudo"); break;
                    case "square": drill.Square = x.Bool(); drill.JsSet("square"); break;
                    case "squad": drill.Squad = x.Bool(); drill.JsSet("squad"); break;
                    case "holdFire": drill.HoldFire = x.Bool(); drill.JsSet("holdFire"); break;
                    case "atWill": drill.AtWill = x.Bool(); drill.JsSet("atWill"); break;
                    default: throw new NotPortedException(at + ".drill." + key + " (the engine's Drill has no " + key + ")");
                }
            }
            return drill;
        }
    }
}
