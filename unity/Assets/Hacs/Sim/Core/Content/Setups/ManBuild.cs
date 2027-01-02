using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>
    /// What the player changed of a man on the setup screen, and only that: `{ set: { path: value }, drop: { path: true } }` over his inputs, a path a member ("style",
    /// "outfit") or a member of his outfit or look ("outfit.helm"). So one change is put on many men, each else as he was made, and the preset itself is never touched.
    /// A custom battle's file holds one for a unit (`edits[unit].build`) and one for a man (`men[i].build`), laid over him in that order as the battle makes him.
    /// </summary>
    public static class ManBuild
    {
        public const string Key = "build";
        private const string Set = "set", Drop = "drop";

        /// <summary>The face shaped for one man (the face customiser's record): kept with his build and read beside him (<see cref="FaceOf"/>), as his own inputs hold none.</summary>
        private const string Face = "look.faceCustom";

        /// <summary>The face a man's build holds, or null.</summary>
        public static LevelPlain FaceOf(LevelPlain build)
        {
            if (!Is(build)) return null;
            LevelPlain face = build[Set][Face];
            return face.Kind == LevelPlain.Kinds.Object && face["faceId"].Kind == LevelPlain.Kinds.String ? face : null;
        }

        /// <summary>The change with a face put on him, or (null) his shaped one given up. The change may be null.</summary>
        public static LevelPlain WithFace(LevelPlain change, LevelPlain face)
        {
            var one = new List<(string, LevelPlain)> { (Face, face ?? LevelPlain.Of(true)) };
            var none = new List<(string, LevelPlain)>();
            return Then(change, face != null ? Of(one, none) : Of(none, one));
        }

        private static bool Parted(string key) => key == "outfit" || key == "look";

        /// <summary>What was changed between the two, or null for nothing; <paramref name="said"/>: members set by the player, taken whole whether or not they moved.</summary>
        public static LevelPlain Between(SetupValue was, SetupValue now, IEnumerable<string> said = null)
        {
            was = was.Clone();
            if (said != null) foreach (string key in said) if (now.Get(key) != null) was.Members.Remove(key); // js-for-of
            var set = new List<(string, LevelPlain)>();
            var drop = new List<(string, LevelPlain)>();
            Compare("", was, now, set, drop);
            return Of(set, drop);
        }

        private static void Compare(string under, SetupValue was, SetupValue now, List<(string, LevelPlain)> set, List<(string, LevelPlain)> drop)
        {
            foreach (KeyValuePair<string, SetupValue> each in now.Members) // js-for-of
            {
                SetupValue old = was.Get(each.Key);
                if (old != null && old.Stringify() == each.Value.Stringify()) continue;
                // (another kit is another outfit: whole, or a helm of the old one's would stay on it)
                bool parts = under.Length == 0 && Parted(each.Key) && old != null && old.IsPlain && each.Value.IsPlain && Same(old, each.Value, "kind") && Same(old, each.Value, "design");
                if (parts) Compare(each.Key + ".", old, each.Value, set, drop);
                else set.Add((under + each.Key, Plain(each.Value)));
            }
            foreach (KeyValuePair<string, SetupValue> each in was.Members) if (now.Get(each.Key) == null) drop.Add((under + each.Key, LevelPlain.Of(true))); // js-for-of
        }

        private static bool Same(SetupValue a, SetupValue b, string key) => (a.Get(key)?.Stringify() ?? "") == (b.Get(key)?.Stringify() ?? "");

        private static LevelPlain Plain(SetupValue value) => LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson("{\"v\":" + value.Stringify() + "}", "a man's build")["v"]);

        private static LevelPlain Of(List<(string, LevelPlain)> set, List<(string, LevelPlain)> drop) =>
            set.Count + drop.Count == 0 ? null : LevelPlain.Object((Set, LevelPlain.Object(set.ToArray())), (Drop, LevelPlain.Object(drop.ToArray())));

        /// <summary>One build and then another: the later's say where both have one. Either may be null.</summary>
        public static LevelPlain Then(LevelPlain first, LevelPlain then)
        {
            if (first == null || then == null) return then ?? first;
            var set = new List<(string, LevelPlain)>();
            var drop = new List<(string, LevelPlain)>();
            bool Over(string path)
            {
                foreach (string part in new[] { Set, Drop }) // js-for-of
                    foreach (string later in then[part].Keys) if (path == later || path.StartsWith(later + ".", StringComparison.Ordinal)) return true; // js-for-of
                return false;
            }
            foreach (string path in first[Set].Keys) if (!Over(path)) set.Add((path, first[Set][path])); // js-for-of
            foreach (string path in first[Drop].Keys) if (!Over(path)) drop.Add((path, first[Drop][path])); // js-for-of
            foreach (string path in then[Set].Keys) set.Add((path, then[Set][path])); // js-for-of
            foreach (string path in then[Drop].Keys) drop.Add((path, then[Drop][path])); // js-for-of
            return Of(set, drop);
        }

        /// <summary>The man with the build laid over him: a new one (he himself where there is none).</summary>
        public static BodyInputs Over(BodyInputs man, LevelPlain build)
        {
            if (!Is(build)) return man;
            SetupValue value = SetupValue.Parse(BodyInputsJson.Of(man));
            foreach (string path in build[Drop].Keys) if (path != Face) Holder(value, path, out string key).Members.Remove(key); // js-for-of
            // (a whole outfit before its parts)
            for (int dots = 0; dots < 2; dots++)
                foreach (string path in build[Set].Keys) // js-for-of
                    if (path != Face && path.IndexOf('.') >= 0 == (dots == 1)) Holder(value, path, out string key).Set(key, SetupValue.Parse(build[Set][path].Json()));
            return BodyInputs.Read(Hacs.Sim.Foundation.Data.ParseJson(value.Stringify(), "a man's build"), new TableLinks());
        }

        private static SetupValue Holder(SetupValue man, string path, out string key)
        {
            int dot = path.IndexOf('.');
            key = path.Substring(dot + 1);
            if (dot < 0) return man;
            SetupValue part = man.Get(path.Substring(0, dot));
            if (part != null && part.IsPlain) return part;
            part = SetupValue.NewObject();
            man.Set(path.Substring(0, dot), part);
            return part;
        }

        /// <summary>Whether a value read from a file or a code is a build at all.</summary>
        public static bool Is(LevelPlain value) =>
            value != null && value.Kind == LevelPlain.Kinds.Object && value[Set].Kind == LevelPlain.Kinds.Object && value[Drop].Kind == LevelPlain.Kinds.Object && value[Set].Keys.Count + value[Drop].Keys.Count > 0;

        /// <summary>The build of a file or a code as kept: null for what is none, or names a way to fight or a kit this game has not.</summary>
        internal static LevelPlain Settled(LevelPlain value, Func<string, bool> style, Func<string, bool> kit)
        {
            if (!Is(value)) return null;
            foreach (string path in value[Drop].Keys) if (path == "style" || path == "outfit") return null; // js-for-of
            LevelPlain fights = value[Set]["style"], wears = value[Set]["outfit"];
            if (value[Set].Has("style") && !(fights.Kind == LevelPlain.Kinds.String && style(fights.Text()))) return null;
            if (value[Set].Has("outfit") && !(wears["kind"].Kind == LevelPlain.Kinds.String && kit(wears["kind"].Text()))) return null;
            return value;
        }
    }
}
