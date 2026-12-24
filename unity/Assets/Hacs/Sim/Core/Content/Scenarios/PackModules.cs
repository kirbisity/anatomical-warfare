// The table objects of HACS's modules a world holds by reference (slice B6a, its first commit; PLAN-b2 section 8 item 1), as the snapshot
// codec resolves a probe record's rows listed at their paths (Engine/SnapshotTables.cs, HacsPack registers them):
// - armythemes.js:ARMY_THEMES: a theme's `every.crest` and `every.badge`, which themedMan puts on a man's outfit as they are (armythemes.js:408-409,
//   `crest: every.crest`, `badge: every.badge`), so the record lists them at `ARMY_THEMES.<theme>.every.crest`: the Body's BodyOutfitCrest and
//   BodyOutfitBadge, read from the module's data (ArmyThemesTables, gen-armythemes.mjs).
// - scenarios.js:SCENARIOS: a level's `arena` (scenarioWorld, scenarios.js:2790, `arena: scenario.arena`; battleOf keeps a level's `works` when it
//   draws the floor apart: :1206 `{ ...AGINCOURT.arena, works: agincourtWorks() }` is the level's own object), its `rules` (the same line), and its
//   `fighters`' outfits and accessories (scenarioFighters, :2767, spreads each man: his outfit and accessories are the level's own objects). The
//   engine's Arena (with its Works, Drop and ArenaRide), Rules, the Body's BodyOutfit and a string[], read from the module's data
//   (ScenariosTables, gen-scenarios.mjs).
// What the reader does not hold yet (an arena's `terrain`: pyongyang's, a getter the data does not call, B7) is left as the data node it is, so
// a row listed there loads unfit, reported, as before this commit (SnapshotCodec.UnfitTableRows); never a guess. A key no field holds is the
// same: the node, unfit. A value the reader reads wrong is caught where a record lists it: the codec checks each bound object against its row.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>armythemes.js's exported table a world holds objects of: ARMY_THEMES, each theme's `every` crest and badge.</summary>
    public sealed class ArmyThemesModule
    {
        /// <summary>ARMY_THEMES, in the module's order (a theme with no `every` holds none).</summary>
        public readonly OrderedMap<string, ArmyThemeObjects> ArmyThemes = new OrderedMap<string, ArmyThemeObjects>();

        public ArmyThemesModule(ArmyThemesTables tables)
        {
            var links = new TableLinks();
            foreach (KeyValuePair<string, DataNode> theme in tables.Tables["ARMY_THEMES"].Members) // js-for-of
            {
                DataNode every = theme.Value.IsObject && theme.Value.Has("every") ? theme.Value["every"] : null;
                string at = "ARMY_THEMES." + theme.Key + ".every";
                ArmyThemes[theme.Key] = new ArmyThemeObjects(every == null || !every.IsObject ? null : new ArmyThemeEvery(
                    every.Has("crest") && every["crest"].IsObject && !Foreign(tables, at + ".crest") ? BodyOutfitCrest.Read(every["crest"], links) : null,
                    every.Has("badge") && every["badge"].IsObject && !Foreign(tables, at + ".badge") ? BodyOutfitBadge.Read(every["badge"], links) : null));
            }
        }

        /// <summary>Whether gen-armythemes.mjs lists the object at <paramref name="path"/> (or one above it) as another module's.</summary>
        private static bool Foreign(ArmyThemesTables tables, string path)
        {
            for (int i = 0; i < tables.Foreign.Count; i++)
            {
                string at = tables.Foreign[i][0].Text();
                if (at == path || path.StartsWith(at + ".", StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }

    /// <summary>A theme of ARMY_THEMES, as far as a world holds it: its `every`.</summary>
    public sealed class ArmyThemeObjects
    {
        [Js("every")] public readonly ArmyThemeEvery Every;

        public ArmyThemeObjects(ArmyThemeEvery every) { Every = every; }
    }

    /// <summary>A theme's `every`, as far as a world holds it: the crest and the badge every man of it wears.</summary>
    public sealed class ArmyThemeEvery
    {
        [Js("crest")] public readonly BodyOutfitCrest Crest;
        [Js("badge")] public readonly BodyOutfitBadge Badge;

        public ArmyThemeEvery(BodyOutfitCrest crest, BodyOutfitBadge badge)
        {
            Crest = crest;
            Badge = badge;
        }
    }

    /// <summary>scenarios.js's exported table a world holds objects of: SCENARIOS, each level's arena, rules and fighters' kit.</summary>
    public sealed class ScenariosModule
    {
        /// <summary>SCENARIOS, in the module's order.</summary>
        public readonly OrderedMap<string, ScenarioObjects> Scenarios = new OrderedMap<string, ScenarioObjects>();

        public ScenariosModule(ScenariosTables tables)
        {
            var links = new TableLinks();
            foreach (KeyValuePair<string, DataNode> level in tables.Tables["SCENARIOS"].Members) // js-for-of
            {
                DataNode n = level.Value;
                string at = "scenarios.js SCENARIOS." + level.Key;
                // An object the data holds a getter in (not called: its value is not in the data) is not whole: it stays the node.
                object arena = !n.Has("arena") ? null
                    : HoldsGetter(tables, "SCENARIOS." + level.Key + ".arena") ? n["arena"]
                    : Typed(n["arena"], node => PackReaders.ArenaOf(node, at + ".arena"));
                object rules = !n.Has("rules") ? null
                    : HoldsGetter(tables, "SCENARIOS." + level.Key + ".rules") ? n["rules"]
                    : Typed(n["rules"], node => PackReaders.RulesOf(node, at + ".rules"));
                List<ScenarioFighterObjects> fighters = null;
                if (n.Has("fighters") && n["fighters"].IsArray)
                {
                    fighters = new List<ScenarioFighterObjects>();
                    for (int i = 0; i < n["fighters"].Count; i++)
                    {
                        DataNode man = n["fighters"][i];
                        string fighter = "SCENARIOS." + level.Key + ".fighters[" + i + "]";
                        fighters.Add(new ScenarioFighterObjects(
                            man.Has("outfit") && man["outfit"].IsObject && !HoldsGetter(tables, fighter + ".outfit") ? BodyOutfit.Read(man["outfit"], links) : null,
                            man.Has("accessories") && man["accessories"].IsArray && !HoldsGetter(tables, fighter + ".accessories") ? PackReaders.Strings(man["accessories"]) : null));
                    }
                }
                Scenarios[level.Key] = new ScenarioObjects(arena, rules, fighters);
            }
        }

        /// <summary>
        /// Whether the object at <paramref name="path"/> is not the module's own whole: the data lists a getter at or below it (not called), or
        /// an object at or below it is another module's (gen-scenarios.mjs `foreign`: SCENARIOS.subway.arena is props/arenasize.js
        /// SUBWAY_ARENA, which a record lists there and the content never claims at its own path).
        /// </summary>
        private static bool HoldsGetter(ScenariosTables tables, string path)
        {
            for (int i = 0; i < tables.Getters.Count; i++)
                if (AtOrBelow(tables.Getters[i].Text(), path)) return true;
            for (int i = 0; i < tables.Foreign.Count; i++)
                if (AtOrBelow(tables.Foreign[i][0].Text(), path)) return true;
            return false;
        }

        private static bool AtOrBelow(string at, string path) => at == path || at.StartsWith(path + ".", StringComparison.Ordinal) || at.StartsWith(path + "[", StringComparison.Ordinal);

        /// <summary>The engine's object a node reads as; the node itself where the reader holds no field for a key of it (NotPorted).</summary>
        private static object Typed(DataNode node, Func<DataNode, object> read)
        {
            if (node == null || !node.IsObject) return null;
            try
            {
                return read(node);
            }
            catch (NotPortedException)
            {
                return node;
            }
        }
    }

    /// <summary>A level of SCENARIOS, as far as a world holds it.</summary>
    public sealed class ScenarioObjects
    {
        /// <summary>The engine's Arena, or the data node where the reader cannot read it whole (see the file's head).</summary>
        [Js("arena")] public readonly object Arena;
        /// <summary>The engine's Rules, or the data node (as Arena).</summary>
        [Js("rules")] public readonly object Rules;
        [Js("fighters")] public readonly List<ScenarioFighterObjects> Fighters;

        public ScenarioObjects(object arena, object rules, List<ScenarioFighterObjects> fighters)
        {
            Arena = arena;
            Rules = rules;
            Fighters = fighters;
        }
    }

    /// <summary>A man of a level's `fighters`, as far as a world holds him: his outfit and accessories.</summary>
    public sealed class ScenarioFighterObjects
    {
        [Js("outfit")] public readonly BodyOutfit Outfit;
        [Js("accessories")] public readonly string[] Accessories;

        public ScenarioFighterObjects(BodyOutfit outfit, string[] accessories)
        {
            Outfit = outfit;
            Accessories = accessories;
        }
    }

    /// <summary>A level's plain `arena` and `rules` (data nodes) as the engine's objects, each key in the node's order; a key no field holds is thrown.</summary>
    public static class PackReaders
    {
        private static NotPortedException Unread(string at, string key) => new NotPortedException(at + "." + key + " (B6a: the pack's reader holds no " + key + ")");

        private static bool? Flag(DataNode v) => v.IsNull ? (bool?)null : v.Bool();

        private static double? Num(DataNode v) => v.IsNull ? (double?)null : v.Number();

        public static string[] Strings(DataNode list)
        {
            var items = new string[list.Count];
            for (int i = 0; i < items.Length; i++) items[i] = list[i].Text();
            return items;
        }

        public static double[] Numbers(DataNode list)
        {
            var items = new double[list.Count];
            for (int i = 0; i < items.Length; i++) items[i] = list[i].Number();
            return items;
        }

        private static List<double[]> Points(DataNode list)
        {
            var items = new List<double[]>(list.Count);
            for (int i = 0; i < list.Count; i++) items.Add(Numbers(list[i]));
            return items;
        }

        private static string[] KeysOf(DataNode n)
        {
            var keys = new List<string>(n.Count);
            foreach (KeyValuePair<string, DataNode> member in n.Members) keys.Add(member.Key); // js-for-of
            return keys.ToArray();
        }

        /// <summary>
        /// An `arena` as the engine's Arena, its keys logged in the node's order: an empty log, then each key logged where it is written (a
        /// null too, as JS holds the key), through the properties (keylog-scan: no storage field outside the codec).
        /// </summary>
        public static Arena ArenaOf(DataNode n, string at)
        {
            var arena = new Arena();
            arena.JsKeysFrom();
            string[] keys = KeysOf(n);
            for (int i = 0; i < keys.Length; i++)
            {
                DataNode v = n[keys[i]];
                switch (keys[i])
                {
                    case "halfX": arena.HalfX = v.Number(); arena.JsSet("halfX"); break;
                    case "halfZ": arena.HalfZ = v.Number(); arena.JsSet("halfZ"); break;
                    case "ring": arena.Ring = Flag(v); arena.JsSet("ring"); break;
                    case "camps": arena.Camps = Flag(v); arena.JsSet("camps"); break;
                    case "forts": arena.Forts = Flag(v); arena.JsSet("forts"); break;
                    case "paddies": arena.Paddies = Flag(v); arena.JsSet("paddies"); break;
                    case "storm": arena.Storm = Flag(v); arena.JsSet("storm"); break;
                    case "open": arena.Open = Flag(v); arena.JsSet("open"); break;
                    case "drop": arena.Drop = DropOf(v, at + ".drop"); arena.JsSet("drop"); break;
                    case "ride": arena.Ride = RideOf(v, at + ".ride"); arena.JsSet("ride"); break;
                    case "works": arena.Works = WorksOf(v, at + ".works"); arena.JsSet("works"); break;
                    default: throw Unread(at, keys[i]);
                }
            }
            return arena;
        }

        private static Drop DropOf(DataNode n, string at)
        {
            var drop = new Drop();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "at": drop.At = member.Value.Number(); break;
                    case "floor": drop.Floor = member.Value.Number(); break;
                    case "to": drop.To = member.Value.Number(); break;
                    case "reason": drop.Reason = member.Value.Text(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return drop;
        }

        private static ArenaRide RideOf(DataNode n, string at)
        {
            var ride = new ArenaRide();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "x": ride.X = Numbers(member.Value); break;
                    case "z": ride.Z = Numbers(member.Value); break;
                    case "edge": ride.Edge = member.Value.Number(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return ride;
        }

        /// <summary>An arena's `works` (the works builders' output, scenarios.js:1122-2256, as the module holds it once loaded).</summary>
        public static Works WorksOf(DataNode n, string at)
        {
            var works = new Works();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                string here = at + "." + member.Key;
                switch (member.Key)
                {
                    case "ground": works.Ground = ListOf(v, here, GroundOf); break;
                    case "soft": works.Soft = ListOf(v, here, SoftOf); break;
                    case "walls": works.Walls = ListOf(v, here, WallOf); break;
                    case "stakes": works.Stakes = ListOf(v, here, StakeOf); break;
                    case "ditches": works.Ditches = ListOf(v, here, DitchOf); break;
                    case "placeDraws": works.PlaceDraws = Flag(v); break;
                    case "breach": works.Breach = BreachOf(v, here); break;
                    case "ladders": works.Ladders = ListOf(v, here, LadderOf); break;
                    case "gatehouse": works.Gatehouse = GatehouseOf(v, here); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return works;
        }

        private static List<T> ListOf<T>(DataNode list, string at, Func<DataNode, string, T> read)
        {
            var items = new List<T>(list.Count);
            for (int i = 0; i < list.Count; i++) items.Add(read(list[i], at + "[" + i + "]"));
            return items;
        }

        private static Ground GroundOf(DataNode n, string at)
        {
            var ground = new Ground();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "at": ground.At = Numbers(member.Value); break;
                    case "size": ground.Size = Numbers(member.Value); break;
                    case "cells": ground.Cells = Numbers(member.Value); break;
                    case "heights": ground.Heights = Numbers(member.Value); break;
                    case "base": ground.Base = Num(member.Value); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return ground;
        }

        private static Soft SoftOf(DataNode n, string at)
        {
            var soft = new Soft();
            soft.JsKeysFrom();
            string[] keys = KeysOf(n);
            for (int i = 0; i < keys.Length; i++)
            {
                DataNode v = n[keys[i]];
                switch (keys[i])
                {
                    case "x": soft.X = Numbers(v); soft.JsSet("x"); break;
                    case "z": soft.Z = Numbers(v); soft.JsSet("z"); break;
                    case "depth": soft.Depth = v.Number(); soft.JsSet("depth"); break;
                    case "firm": soft.Firm = v.Number(); soft.JsSet("firm"); break;
                    case "viscosity": soft.Viscosity = v.Number(); soft.JsSet("viscosity"); break;
                    case "footing": soft.Footing = v.Number(); soft.JsSet("footing"); break;
                    case "surface": soft.Surface = v.Text(); soft.JsSet("surface"); break;
                    case "edge": soft.Edge = v.Number(); soft.JsSet("edge"); break;
                    case "water": soft.Water = v.Number(); soft.JsSet("water"); break;
                    case "shape": soft.Shape = v.IsNull ? null : v.Text(); soft.JsSet("shape"); break;
                    case "murk": soft.Murk = v.IsNull ? null : v.Text(); soft.JsSet("murk"); break;
                    case "bare": soft.Bare = Flag(v); soft.JsSet("bare"); break;
                    case "worked": soft.Worked = v.Number(); soft.JsSet("worked"); break;
                    default: throw Unread(at, keys[i]);
                }
            }
            return soft;
        }

        private static WorksWall WallOf(DataNode n, string at)
        {
            var wall = new WorksWall();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "points": wall.Points = Points(v); break;
                    case "height": wall.Height = v.Number(); break;
                    case "kind": wall.Kind = v.Text(); break;
                    case "gaps": wall.Gaps = Points(v); break;
                    case "cover": wall.Cover = CoverOf(v, at + ".cover"); break;
                    case "solid": wall.Solid = Num(v); break;
                    case "screenHeight": wall.ScreenHeight = Num(v); break;
                    case "screen": wall.Screen = Flag(v); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return wall;
        }

        private static WallCover CoverOf(DataNode n, string at)
        {
            var cover = new WallCover();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "material": cover.Material = member.Value.Text(); break;
                    case "thick": cover.Thick = member.Value.Number(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return cover;
        }

        private static Stake StakeOf(DataNode n, string at)
        {
            var stake = new Stake();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "from": stake.From = Numbers(v); break;
                    case "to": stake.To = Numbers(v); break;
                    case "rows": stake.Rows = v.Number(); break;
                    case "every": stake.Every = v.Number(); break;
                    case "rowGap": stake.RowGap = v.Number(); break;
                    case "toward": stake.Toward = v.Number(); break;
                    case "height": stake.Height = v.Number(); break;
                    case "reach": stake.Reach = v.Number(); break;
                    case "stagger": stake.Stagger = v.Number(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return stake;
        }

        private static Ditch DitchOf(DataNode n, string at)
        {
            var ditch = new Ditch();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "from": ditch.From = Numbers(v); break;
                    case "to": ditch.To = Numbers(v); break;
                    case "points": ditch.Points = Points(v); break;
                    case "profile": ditch.Profile = Points(v); break;
                    case "apron": ditch.Apron = Num(v); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return ditch;
        }

        private static Breach BreachOf(DataNode n, string at)
        {
            var breach = new Breach();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "x": breach.X = member.Value.Number(); break;
                    case "gap": breach.Gap = member.Value.Number(); break;
                    case "height": breach.Height = member.Value.Number(); break;
                    case "thick": breach.Thick = member.Value.Number(); break;
                    case "out": breach.Out = member.Value.Number(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return breach;
        }

        private static WorksLadder LadderOf(DataNode n, string at)
        {
            var ladder = new WorksLadder();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "x": ladder.X = member.Value.Number(); break;
                    case "z": ladder.Z = member.Value.Number(); break;
                    case "height": ladder.Height = member.Value.Number(); break;
                    case "base": ladder.Base = Num(member.Value); break;
                    case "run": ladder.Run = Num(member.Value); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return ladder;
        }

        private static Gatehouse GatehouseOf(DataNode n, string at)
        {
            var gatehouse = new Gatehouse();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "x": gatehouse.X = member.Value.Number(); break;
                    case "halfWidth": gatehouse.HalfWidth = member.Value.Number(); break;
                    case "height": gatehouse.Height = member.Value.Number(); break;
                    case "wall": gatehouse.Wall = member.Value.Number(); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return gatehouse;
        }

        /// <summary>A level's `rules` as the engine's Rules.</summary>
        public static Rules RulesOf(DataNode n, string at)
        {
            var rules = new Rules();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                switch (member.Key)
                {
                    case "rain": rules.Rain = Flag(member.Value); break;
                    case "noPins": rules.NoPins = Flag(member.Value); break;
                    case "noStandards": rules.NoStandards = Flag(member.Value); break;
                    default: throw Unread(at, member.Key);
                }
            }
            return rules;
        }
    }
}
