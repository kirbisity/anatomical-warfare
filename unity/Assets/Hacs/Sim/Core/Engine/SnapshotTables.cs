// The snapshot codec's view of the Tables (slices E1, E2): a row that IS a table object (WEAPONS.longsword, OUTFITS.plate.gaps ...) loads as that
// object, by reference, so the identity the source compares (`weapon.spec === WEAPONS[kind]`, polegrip.js:34 `weapon.spec !== weapon.gripSpec`, the
// identity memos' keys) holds after a load; a row that is not one (a derived spec, `{ ...spec, ...own }`, gearTraits' `{ ...NO_PROTECTION,
// ...spec.protection }`, an animal's copied build) loads as a new object of its class, even where it equals a table object key for key.
//
// Which rows are table objects is the live run's answer, recorded (E2): a probe record's root carries `tables`, `[row, path, row, path ...]`
// (unity/Tools~/probe/identity.mjs), every row that is (===) an object of the modules' exported tables, with its path, `<module>.js:<EXPORT>`
// then `.key` and `[index]` (the first path a walk of the tables meets it at). The codec binds exactly those rows, by path: the path is resolved
// in these Tables, the object checked to fit the place and to equal the row through every row below it (a table the run changed would fail
// loudly), and every row below it must be listed as the object at its own path. The record says nothing of a row it does not list: that row is
// a new object. A save of a probe record lists the table objects it writes again (the path each was loaded at; one C# put there since, the
// path a walk of these Tables meets it at first, which resolves to it: JS's choice among two paths to one object can differ).
//
// DATA NODES (E4a): a module the Tables hold as its data file's nodes (armourkinds.js: ArmourKinds.Node, read by armPieceOf as it is) is walked
// node by node, an object or array node a table object at its path. The data file has no sharing where the JS module does (ARMOR_KINDS'
// pieces share MAIL, SPLINTED_STEEL ...: one JS object at many paths, a node at each), so TableAliases.g.cs (gen-tablealiases.mjs, from
// identity.mjs tableAliases) groups the paths of one JS object: every node of a group is the group's first (Canonical), which the writer
// keys its row by, so the rows JS shares are shared in a save as well. A loaded node is the node at its path, read by content (a C#
// DataNode tree is never compared by reference).
//
// MODULES (E4b part 2): the engine's own (EngineModules: E2's seven, armourkinds, and a mount's robotdogs, horses and physics/mounted), then a
// game's pack's, which the pack registers with the Tables at Load (Tables.Pack.cs ITablesPack: HACS's registers scenarios.js), walked in that
// order as probe/identity.mjs TABLE_MODULES walks the JS; the engine names no module of the pack.
//
// A4 (E4b part 2, PARITY D34: every module of A4c's by-reference census, unity/Tools~/census-byref.json): the engine's own add moves.js
// (MOVES, STYLES), physics/config.js (WORLD), finisher.js and physics/artillery.js (ARTILLERY); a module with no table on these Tables yet
// has a NoTableYet as its holder, and its listed rows load unfit, reported. The walk by path reaches, besides table records, arrays and data
// nodes, what those modules' C# tables are made of: a ConfigObject by its keys, an OrderedMap keyed by string as an object, and a plain class
// (gen-moves' MoveSpec, the census' GunPieceSpec) by the key each public field binds in a snapshot ([Js] or the field's name, first letter
// small). A listed row binds where the Tables' object fits the place and equals the row with its sharing; where it equals the row but the C#
// table lacks the source's sharing (a table whose generator has not taken the source's sharing; A5a-null: gen-moves does now, SHARING:
// MovesRead.ShareAsTheSource), it loads unfit, reported, as a row of another class does; any other difference throws.
//
// FALLBACK, only for a record without the list (the source's own world.json, simsnapshot.js format, which has no room for one): a row is bound
// where it is the table object key for key and value for value through every row below it, with the sharing the same, the first such in the
// tables' order that no other row holds, and never a mutable record's (body inputs). That is a guess, wrong where a derived row equals a table
// object (PARITY E1's known limit: it can take a table object from the row that really is it), and O(rows x candidates of the row's type).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>The Tables' objects: by path (both ways) for the recorded list, by C# type for the fallback (built once per codec, when first needed).</summary>
    internal sealed class TableObjects
    {
        private readonly Tables _tables;
        private OrderedMap<Type, List<object>> _byType;
        private OrderedMap<object, string> _pathOf;
        private readonly OrderedMap<string, object> _resolved = new OrderedMap<string, object>();

        public TableObjects(Tables tables) { _tables = tables; }

        /// <summary>
        /// The engine's own modules of probe/identity.mjs TABLE_MODULES, in its order: the source file and the Tables member holding its tables.
        /// TABLE_MODULES lists them first, then the pack's (E4b part 2: Tables.PackModules, as the pack registered them).
        /// </summary>
        private object[] EngineModules() => new object[]
        {
            "weapons.js", _tables.Weapons, "loadout.js", _tables.Loadout, "outfits.js", _tables.Outfits, "body.js", _tables.Body,
            "pose.js", _tables.Pose, "outfitsets.js", _tables.OutfitSets, "peoples.js", _tables.Peoples,
            "armourkinds.js", _tables.LeafBody?.ArmorKinds == null ? null : new ArmourKindsModule(_tables.LeafBody.ArmorKinds.Node),
            "robotdogs.js", _tables.RobotDogs, "horses.js", _tables.Horses, "physics/mounted.js", new MountedModule(_tables.HorseShape),
            "moves.js", _tables.Moves == null ? null : new MovesModule(_tables.Moves),
            "physics/config.js", _tables.Config == null ? null : new ConfigModule(_tables.Config),
            "finisher.js", _tables.Finisher,
            "physics/artillery.js", _tables.Artillery == null ? null : new ArtilleryModule(_tables.Artillery),
        };

        // A5a-null: finisher.js FINISHER is Tables.Finisher (gen-ai.mjs's FinisherTables; a punch's `finisher` is FINISHER.profile itself, finisher.js:759,
        // read into the census PunchFinisher by the generator's `kinds`), so its listed rows bind by reference and a save lists the object again.

        /// <summary>
        /// A4: moves.js's exported tables the Tables hold (Moves.cs, gen-moves' classes), in the module's order: MOVES (Moves.All), DEFENCES,
        /// STYLES, STRATEGIES. A world holds MOVES entries (punch.spec, seenPunch.spec ...) and STYLES' stances (intent.stance; A4f, engine-review
        /// RULING-6: gen-moves reads them into the census Stance, so they bind by reference). Its other plain exports (STYLE_KEYS,
        /// CUSTOM_STYLE_KEYS, POINT_ROOM, TAP_SIDES, TAP_MOVES) no world holds, and the C# keeps them in other shapes.
        /// </summary>
        private sealed class MovesModule
        {
            public readonly OrderedMap<string, MoveSpec> Moves;
            public readonly OrderedMap<string, DefenceSpec> Defences;
            public readonly OrderedMap<string, StyleSpec> Styles;
            public readonly OrderedMap<string, StrategySpec> Strategies;

            public MovesModule(Moves moves)
            {
                Moves = moves.All;
                Defences = moves.Defences;
                Styles = moves.Styles;
                Strategies = moves.Strategies;
            }
        }

        /// <summary>
        /// A4: physics/config.js's exports, WORLD and SPACING (Config.World, Config.Spacing: ConfigObjects). A world holds WORLD.heat.climates'
        /// (world.climate) and WORLD.walk.stance (intent.stance); A4f (engine-review RULING-6): gen-config reads those nodes into the census
        /// classes the places declare (Climate, Stance: gen-config KINDS), reached by ConfigObject.Held, so they bind by reference.
        /// </summary>
        private sealed class ConfigModule
        {
            public readonly CfgWorld World;
            public readonly CfgSpacing Spacing;

            public ConfigModule(Config config)
            {
                World = config.World;
                Spacing = config.Spacing;
            }
        }

        /// <summary>A4: physics/artillery.js's one plain export, ARTILLERY (Tables.Artillery); a world holds its pieces (world.artillery.pieces[].spec).</summary>
        private sealed class ArtilleryModule
        {
            public readonly ArtilleryTable Artillery;

            public ArtilleryModule(ArtilleryTable artillery) { Artillery = artillery; }
        }

        /// <summary>A4: the files of the modules registered with no table yet (NoTableYet), in the walk's order.</summary>
        internal List<string> NoTableYetFiles()
        {
            object[] modules = Modules();
            var files = new List<string>();
            for (int m = 0; m < modules.Length; m += 2) if (modules[m + 1] is NoTableYet) files.Add((string)modules[m]);
            return files;
        }

        /// <summary>A4: why the rows a record lists at <paramref name="path"/> load unfit, where its module has no table yet (NoTableYet); else null.</summary>
        public string NoTableYetFor(string path)
        {
            int colon = path.IndexOf(':');
            if (colon <= 0) return null;
            string file = path.Substring(0, colon);
            object[] modules = Modules();
            for (int m = 0; m < modules.Length; m += 2)
                if ((string)modules[m] == file && modules[m + 1] is NoTableYet none) return none.Why;
            return null;
        }

        private object[] _modules;

        /// <summary>Every module the walk takes, in its order: the engine's own (EngineModules), then the pack's (file, holder, file, holder ...).</summary>
        private object[] Modules()
        {
            if (_modules != null) return _modules;
            object[] engine = EngineModules();
            object[] pack = _tables.PackModules;
            var all = new object[engine.Length + pack.Length];
            Array.Copy(engine, all, engine.Length);
            Array.Copy(pack, 0, all, engine.Length, pack.Length);
            return _modules = all;
        }

        /// <summary>The files of every module the walk takes, in its order (the test that keeps it in step with identity.mjs TABLE_MODULES reads it).</summary>
        internal List<string> ModuleFiles()
        {
            object[] modules = Modules();
            var files = new List<string>(modules.Length / 2);
            for (int m = 0; m < modules.Length; m += 2) files.Add((string)modules[m]);
            return files;
        }

        /// <summary>Whether <paramref name="file"/> is one of the engine's own modules (a pack may not register it again).</summary>
        internal static bool IsEngineModule(Tables tables, string file)
        {
            object[] engine = new TableObjects(tables).EngineModules();
            for (int m = 0; m < engine.Length; m += 2) if ((string)engine[m] == file) return true;
            return false;
        }

        /// <summary>
        /// E4b: physics/mounted.js's exported table the Tables hold, HORSE_SHAPE (Tables.HorseShape, a horse's `shape`: mounted.js:136
        /// `breed.shape ?? HORSE_SHAPE`). Its other plain export, HORSE_HEALTH (:1640), no world holds; GAITS (:67) is not exported, so the walk
        /// never meets it.
        /// </summary>
        private sealed class MountedModule
        {
            public readonly DogShape HorseShape;

            public MountedModule(DogShape horseShape) { HorseShape = horseShape; }
        }

        /// <summary>
        /// E4a: armourkinds.js's export the Tables hold, ARMOR_KINDS, as the data nodes of its JSON (Armour.ArmourKindTable). Its other
        /// exports (MAIL, SPLINTED_SHIN, SPLINTED_SLEEVE) are not in the data: each is reached at a path under ARMOR_KINDS (TableAliases).
        /// </summary>
        private sealed class ArmourKindsModule
        {
            public readonly DataNode ArmorKinds;

            public ArmourKindsModule(DataNode armorKinds) { ArmorKinds = armorKinds; }
        }

        // ---- data nodes (E4a) -------------------------------------------------------------------------------------------------

        /// <summary>Each path of TableAliases.Groups -> its group (the paths of one JS object; the first the one a record lists).</summary>
        private OrderedMap<string, string[]> _groupOf;

        private string[] GroupOf(string path)
        {
            if (_groupOf == null)
            {
                _groupOf = new OrderedMap<string, string[]>();
                string[] lines = TableAliases.Groups.Split('\n');
                for (int g = 0; g < lines.Length; g++)
                {
                    if (lines[g].Length == 0) continue;
                    string[] paths = lines[g].Split('\t');
                    for (int p = 0; p < paths.Length; p++) _groupOf[paths[p]] = paths;
                }
            }
            return _groupOf.TryGetValue(path, out string[] group) ? group : null;
        }

        /// <summary>
        /// The node a snapshot takes for <paramref name="node"/>: where the JS table holds one object at several paths (TableAliases), the C#
        /// tree a node at each, the one at the first of them that resolves; any other node itself (a node made in code too).
        /// </summary>
        public DataNode Canonical(DataNode node)
        {
            if (PathOf(node) == null) return node;
            string[] group = GroupOf(_ownPath[node]);
            if (group == null) return node;
            // (A4: the group's first path can lie in a module the Tables hold as records, scenarios.js's SCENARIOS.subway.arena being
            // props/arenasize.js SUBWAY_ARENA; the node taken is then the one at the first path that is a node.)
            for (int g = 0; g < group.Length; g++) if (Resolve(group[g]) is DataNode first) return first;
            return node;
        }

        /// <summary>A data node's own path in the C# tree (PathOf gives a shared one its group's first).</summary>
        private readonly OrderedMap<object, string> _ownPath = new OrderedMap<object, string>(new ReferenceComparer());

        // ---- by path --------------------------------------------------------------------------------------------------------

        /// <summary>The table object at <paramref name="path"/>, or null where these Tables hold none there (cached; each step from its parent's).</summary>
        public object Resolve(string path)
        {
            if (_resolved.TryGetValue(path, out object found)) return found;
            object value = null;
            int dot = path.LastIndexOf('.');
            int bracket = path.LastIndexOf('[');
            int cut = dot > bracket ? dot : bracket;
            int colon = path.IndexOf(':');
            if (colon > 0 && cut < colon)
            {
                // `<module>.js:<EXPORT>`: the export's field (gen-tables-lib.mjs names it camel(EXPORT)).
                string file = path.Substring(0, colon);
                object[] modules = Modules();
                for (int m = 0; m < modules.Length; m += 2)
                {
                    if ((string)modules[m] != file || modules[m + 1] == null || modules[m + 1] is NoTableYet) continue;
                    FieldInfo field = modules[m + 1].GetType().GetField(FieldOfExport(path.Substring(colon + 1)), BindingFlags.Public | BindingFlags.Instance);
                    if (field != null) value = Unwrap(field.GetValue(modules[m + 1]));
                }
            }
            else if (cut > colon)
            {
                object parent = Resolve(path.Substring(0, cut));
                if (parent != null && path[cut] == '.') value = Member(parent, path.Substring(cut + 1));
                else if (parent != null && path[path.Length - 1] == ']')
                {
                    string digits = path.Substring(cut + 1, path.Length - cut - 2);
                    int index = 0;
                    bool ok = digits.Length > 0;
                    for (int i = 0; i < digits.Length && ok; i++)
                    {
                        if (digits[i] < '0' || digits[i] > '9') ok = false;
                        else index = index * 10 + (digits[i] - '0');
                    }
                    if (ok && parent is Array array && index < array.Length) value = Unwrap(array.GetValue(index));
                    else if (ok && parent is DataNode list && list.IsArray && index < list.Count) value = list[index];
                    else if (ok && parent is IList items && !(parent is Array) && index < items.Count) value = Unwrap(items[index]);
                }
            }
            // Only objects are table objects (a number or a string at a path is not a row; nor a data file's Set, which the JS walk passes by).
            if (!IsObjectValue(value)) value = null;
            // E4a: a JS object at several paths of a data-node table, listed at one the C# tree has no node at (an export the data leaves out,
            // armourkinds.js MAIL): the node at the first of its other paths that resolves.
            string[] group = value == null ? GroupOf(path) : null;
            if (group != null && group[0] == path)
                for (int g = 1; g < group.Length && value == null; g++) value = Resolve(group[g]);
            _resolved[path] = value;
            return value;
        }

        /// <summary>A path that resolves to <paramref name="table"/> (the first a walk of the Tables meets it at, as identity.mjs walks the JS), or null.</summary>
        public string PathOf(object table)
        {
            if (_pathOf == null)
            {
                _pathOf = new OrderedMap<object, string>(new ReferenceComparer());
                object[] modules = Modules();
                for (int m = 0; m < modules.Length; m += 2)
                {
                    object module = modules[m + 1];
                    if (module == null || module is NoTableYet) continue;
                    var fields = new List<FieldInfo>(module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance));
                    Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
                    for (int f = 0; f < fields.Count; f++)
                    {
                        string root = (string)modules[m] + ":" + ExportOfField(fields[f].Name);
                        object value = Unwrap(fields[f].GetValue(module));
                        // A field whose name does not give back its export (a hand-written member) is not walked from.
                        if (value != null && ReferenceEquals(Resolve(root), value)) WalkPaths(value, root);
                    }
                }
            }
            return _pathOf.TryGetValue(table, out string path) ? path : null;
        }

        private void WalkPaths(object value, string path)
        {
            value = Unwrap(value);
            if (value is DataNode node)
            {
                // E4a: a data node is at one path of its tree (it has no sharing); listed at its JS object's first (TableAliases).
                if (!(node.IsObject || node.IsArray) || _ownPath.ContainsKey(node)) return;
                _ownPath[node] = path;
                string[] group = GroupOf(path);
                _pathOf[node] = group == null ? path : group[0];
                if (node.IsArray) for (int i = 0; i < node.Count; i++) WalkPaths(node[i], path + "[" + i + "]");
                else foreach (KeyValuePair<string, DataNode> member in node.Members) WalkPaths(member.Value, path + "." + member.Key); // js-for-of
                return;
            }
            if (!IsObjectValue(value) || _pathOf.ContainsKey(value)) return;
            // B7: a JS Map (an OrderedMap not keyed by string: a JS object's keys are strings) has no path, nor does what only it reaches:
            // identity.mjs walks plain objects and arrays alone (isPlain), so a record lists neither (pyongyangTownTerrain's `grid`).
            if (value.GetType().IsGenericType && value.GetType().GetGenericTypeDefinition() == typeof(OrderedMap<,>) && !IsStringMap(value.GetType())) return;
            _pathOf[value] = path;
            if (value is Array array)
            {
                if (array.GetType().GetElementType().IsValueType && array.GetType().GetElementType() != typeof(JsValue)) return;
                for (int i = 0; i < array.Length; i++) WalkPaths(array.GetValue(i), path + "[" + i + "]");
                return;
            }
            if (value is TableRecord record)
            {
                for (int k = 0; k < record.Keys.Count; k++) WalkPaths(record.Get(record.Keys[k]), path + "." + record.Keys[k]);
                return;
            }
            // A4: the shapes moves.js's, physics/config.js's and physics/artillery.js's C# tables are made of.
            if (value is ConfigObject config)
            {
                string[] keys = config.Keys();
                for (int k = 0; k < keys.Length; k++) WalkPaths(config.Held(keys[k]), path + "." + keys[k]);
                return;
            }
            if (value is IList list)
            {
                for (int i = 0; i < list.Count; i++) WalkPaths(list[i], path + "[" + i + "]");
                return;
            }
            if (IsStringMap(value.GetType()))
            {
                foreach (object entry in (IEnumerable)value) // js-for-of
                {
                    Type pair = entry.GetType();
                    WalkPaths(pair.GetProperty("Value").GetValue(entry), path + "." + (string)pair.GetProperty("Key").GetValue(entry));
                }
                return;
            }
            if (value is IEnumerable) return;
            List<KeyValuePair<string, FieldInfo>> fields = KeyFields(value.GetType());
            for (int f = 0; f < fields.Count; f++) WalkPaths(fields[f].Value.GetValue(value), path + "." + fields[f].Key);
        }

        private static object Unwrap(object value) => value is JsValue any ? (any.Kind == JsKind.Object ? any.Object : null) : value;

        /// <summary>
        /// Whether <paramref name="value"/> can be a table object (a row: a JS object or array): not null, a string, a number or other value, a
        /// function, a data file's leaf or Set, nor an OrderedSet (a JS Set, which the JS walk passes by: identity.mjs isPlain).
        /// </summary>
        private static bool IsObjectValue(object value)
        {
            if (value == null || value is string || value.GetType().IsValueType || value is JsFunction || value is Delegate || value is NoTableYet) return false;
            if (value is DataNode node) return node.IsObject || node.IsArray;
            Type type = value.GetType();
            return !(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OrderedSet<>));
        }

        private static bool IsStringMap(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OrderedMap<,>) && type.GetGenericArguments()[0] == typeof(string);

        /// <summary>
        /// A4: the object at <paramref name="key"/> of <paramref name="parent"/>: a table record's key, a data node's member, a ConfigObject's
        /// object or array (Held: a node of a census kind too, A4f), an OrderedMap's entry (keyed by string: a JS object), or a plain class's
        /// field that binds the key in a snapshot.
        /// </summary>
        private object Member(object parent, string key)
        {
            if (parent is TableRecord record) return record.Has(key) ? Unwrap(record.Get(key)) : null;
            if (parent is DataNode node) return node.IsObject && node.Has(key) ? node[key] : null;
            if (parent is ConfigObject config) return config.Held(key);
            Type type = parent.GetType();
            if (IsStringMap(type))
            {
                var args = new object[] { key, null };
                return (bool)type.GetMethod("TryGetValue").Invoke(parent, args) ? Unwrap(args[1]) : null;
            }
            if (parent is IEnumerable) return null;
            List<KeyValuePair<string, FieldInfo>> fields = KeyFields(type);
            for (int f = 0; f < fields.Count; f++) if (fields[f].Key == key) return Unwrap(fields[f].Value.GetValue(parent));
            return null;
        }

        private readonly OrderedMap<Type, List<KeyValuePair<string, FieldInfo>>> _keyFields = new OrderedMap<Type, List<KeyValuePair<string, FieldInfo>>>();

        /// <summary>
        /// A4: a plain class's fields by the JS key each binds in a snapshot (SnapshotCodec.Bind's rule: [Js]'s key, else the field's name with
        /// its first letter small; [NotInSnapshot] left out), in the census' key order ([JsKeys]) and then the declaration order.
        /// </summary>
        private List<KeyValuePair<string, FieldInfo>> KeyFields(Type type)
        {
            if (_keyFields.TryGetValue(type, out List<KeyValuePair<string, FieldInfo>> known)) return known;
            var fields = new List<FieldInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
            Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
            var byKey = new List<KeyValuePair<string, FieldInfo>>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
            {
                if (fields[i].IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)fields[i].GetCustomAttribute(typeof(JsAttribute), false);
                byKey.Add(new KeyValuePair<string, FieldInfo>(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1), fields[i]));
            }
            var order = (JsKeysAttribute)type.GetCustomAttribute(typeof(JsKeysAttribute), false);
            if (order != null)
            {
                string[] keys = order.Keys.Split(',');
                var ordered = new List<KeyValuePair<string, FieldInfo>>(byKey.Count);
                for (int k = 0; k < keys.Length; k++)
                    for (int i = 0; i < byKey.Count; i++)
                        if (byKey[i].Key == keys[k]) ordered.Add(byKey[i]);
                for (int i = 0; i < byKey.Count; i++) if (!ordered.Contains(byKey[i])) ordered.Add(byKey[i]);
                byKey = ordered;
            }
            _keyFields[type] = byKey;
            return byKey;
        }

        /// <summary>gen-tables-lib.mjs `camel`: PLUMB_ARQUEBUS -> PlumbArquebus.</summary>
        internal static string FieldOfExport(string export)
        {
            var sink = new TextSink(export.Length);
            string lower = export.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                if (lower[i] == '_' && i + 1 < lower.Length)
                {
                    sink.Append(char.ToUpperInvariant(lower[i + 1]));
                    i++;
                }
                else sink.Append(i == 0 ? char.ToUpperInvariant(lower[i]) : lower[i]);
            }
            return sink.Text();
        }

        /// <summary>The export a module field is named after (PlumbArquebus -> PLUMB_ARQUEBUS); checked by resolving it back.</summary>
        internal static string ExportOfField(string field)
        {
            var sink = new TextSink(field.Length + 8);
            for (int i = 0; i < field.Length; i++)
            {
                if (i > 0 && char.IsUpper(field[i])) sink.Append('_');
                sink.Append(char.ToUpperInvariant(field[i]));
            }
            return sink.Text();
        }

        // ---- by type (the fallback) -----------------------------------------------------------------------------------------

        public List<object> Of(Type type)
        {
            if (_byType == null)
            {
                _byType = new OrderedMap<Type, List<object>>();
                var seen = new OrderedMap<object, bool>(new ReferenceComparer());
                FieldInfo[] modules = typeof(Tables).GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < modules.Length; i++)
                {
                    object module = modules[i].GetValue(_tables);
                    // The cycle's and the peoples' generated tables (TableRecord kinds); Config, the leaf tables and ballistics hold none.
                    if (module == null || !modules[i].FieldType.Name.EndsWith("Tables", StringComparison.Ordinal)) continue;
                    FieldInfo[] fields = module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                    for (int f = 0; f < fields.Length; f++) WalkTypes(fields[f].GetValue(module), seen);
                }
            }
            return _byType.TryGetValue(type, out List<object> list) ? list : null;
        }

        private void WalkTypes(object value, OrderedMap<object, bool> seen)
        {
            if (value is JsValue any)
            {
                if (any.Kind == JsKind.Object) WalkTypes(any.Object, seen);
                return;
            }
            if (value == null || value is string || value.GetType().IsValueType) return;
            if (seen.ContainsKey(value)) return;
            seen[value] = true;
            if (value is Array array)
            {
                if (array.GetType().GetElementType().IsValueType && array.GetType().GetElementType() != typeof(JsValue)) return;
                for (int i = 0; i < array.Length; i++) WalkTypes(array.GetValue(i), seen);
                return;
            }
            if (!(value is TableRecord record)) return;
            Type type = value.GetType();
            if (!_byType.TryGetValue(type, out List<object> list)) _byType[type] = list = new List<object>();
            list.Add(value);
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TableMap<>))
            {
                MethodInfo valueAt = type.GetMethod("ValueAt");
                var args = new object[1];
                for (int i = 0; i < record.Keys.Count; i++)
                {
                    args[0] = i;
                    WalkTypes(valueAt.Invoke(value, args), seen);
                }
                return;
            }
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++) WalkTypes(fields[f].GetValue(value), seen);
        }
    }

    /// <summary>A trial pairing of rows with table objects, kept only if the whole of it matches.</summary>
    internal sealed class TablePairing
    {
        public readonly OrderedMap<int, object> ObjectOf = new OrderedMap<int, object>();
        public readonly OrderedMap<object, int> RowOf = new OrderedMap<object, int>(new ReferenceComparer());
        public readonly List<int> Rows = new List<int>();

        /// <summary>
        /// A4: a comparison by content alone (the codec's SameContent): a row and an object equal key for key and value for value, the sharing
        /// and what is loaded already set aside; Seen holds each pair met, so a cycle ends.
        /// </summary>
        public bool ContentOnly;

        public readonly OrderedMap<object, OrderedSet<int>> Seen = new OrderedMap<object, OrderedSet<int>>(new ReferenceComparer());

        /// <summary>B7: inside a Map row (the codec's MatchMap), how deep: a row paired there is a Map's part, which no record lists.</summary>
        public int InMap;

        /// <summary>B7: the rows a record does not list: each Map row and the rows paired below one (probe/identity.mjs walks no Map).</summary>
        public readonly OrderedSet<int> Unlisted = new OrderedSet<int>();

        public void Add(int row, object table)
        {
            ObjectOf[row] = table;
            RowOf[table] = row;
            Rows.Add(row);
            if (InMap > 0) Unlisted.Add(row);
        }
    }
}
