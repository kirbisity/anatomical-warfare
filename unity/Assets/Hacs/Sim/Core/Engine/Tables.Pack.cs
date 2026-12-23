// The content seam's data source (ENGINE-ARCHITECTURE.md section 3; slice E4b part 2): what a game's pack adds to the engine's Tables at Load.
// So far one thing: the pack's modules whose table objects a world holds by reference (HACS: scenarios.js, `arena: scenario.arena`,
// scenarios.js:2790), registered by file and holder, so the snapshot codec resolves a probe record's rows listed at their paths (SnapshotTables.cs)
// without the engine naming the module, its tables or its types (rule 2). The pack's modules come after the engine's own, in the order the
// probe's identity walk takes them (probe/identity.mjs TABLE_MODULES: the engine's modules, then the pack's).
//
// A4 (E4b part 2, PARITY D34): a module a world holds by reference that has no C# table yet is registered all the same, with a NoTableYet as
// its holder. A record lists its rows (identity.mjs TABLE_MODULES lists every module of the by-reference census), and the codec loads each as
// a new object of its place's class, listed again when saved, and reports it (SnapshotCodec.UnfitTableRows): never bound to a copy, never
// passed over. The day the module gains a table its holder replaces the NoTableYet; no fixture changes, since a record's list is the JS's.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>A game's content pack, as <see cref="Tables.Load(Func{string, string}, ITablesPack)"/> reads it.</summary>
    public interface ITablesPack
    {
        /// <summary>
        /// Registers each of the pack's modules whose table objects a world holds by reference: <paramref name="register"/>(file, holder), the file
        /// as probe/identity.mjs TABLE_MODULES names the module with ".js" after it, the holder a public field per exported table it holds, named
        /// as gen-tables-lib.mjs names the export (SCENARIOS: Scenarios) and declared in the exports' order; in the order TABLE_MODULES lists the
        /// modules after the engine's own. <paramref name="readData"/> is the Tables' own data source.
        /// </summary>
        void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData);
    }

    /// <summary>
    /// A4: the holder of an identity module with no C# table yet (registered by the engine's TableObjects or by a pack): the codec loads the rows
    /// a record lists in it unfit (a new object, listed again on save) and reports each with <see cref="Why"/>.
    /// </summary>
    public sealed class NoTableYet
    {
        /// <summary>What the module's tables are and which slice ports them.</summary>
        public readonly string Why;

        public NoTableYet(string why)
        {
            if (string.IsNullOrEmpty(why)) throw new ArgumentException("say which slice ports the module's tables");
            Why = why;
        }
    }

    public sealed partial class Tables
    {
        /// <summary>The pack's identity modules as registered at Load: file, holder, file, holder ... (empty without a pack); With shares them.</summary>
        private readonly object[] _packModules;

        /// <summary>The pack's identity modules (file, holder, ...), after the engine's own in the walk SnapshotTables.cs makes.</summary>
        internal object[] PackModules => _packModules;

        /// <summary>
        /// The tables from the data files with a game's pack: as <see cref="Load(Func{string, string})"/>, and the modules the pack registers
        /// (<see cref="ITablesPack.RegisterIdentityModules"/>). A file registered twice, or one of the engine's own, is refused.
        /// </summary>
        public static Tables Load(Func<string, string> readData, ITablesPack pack) => Load(readData, DataFolder.Content(), pack);

        /// <summary>As <see cref="Load(Func{string, string}, ITablesPack)"/>, the item tables' own data from <paramref name="items"/> (<see cref="Load(Func{string, string}, DataFolder)"/>).</summary>
        public static Tables Load(Func<string, string> readData, DataFolder items, ITablesPack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            Tables tables = Load(readData, items);
            var modules = new List<object>();
            pack.RegisterIdentityModules((file, holder) =>
            {
                if (file == null || !file.EndsWith(".js", StringComparison.Ordinal)) throw new ArgumentException("a pack's identity module is a source file, `<module>.js`: " + file);
                if (holder == null) throw new ArgumentNullException(nameof(holder), file + ": no holder");
                for (int m = 0; m < modules.Count; m += 2)
                    if ((string)modules[m] == file) throw new ArgumentException(file + " is registered twice");
                if (TableObjects.IsEngineModule(tables, file)) throw new ArgumentException(file + " is one of the engine's own modules");
                modules.Add(file);
                modules.Add(holder);
            }, readData);
            return new Tables(tables.Config, tables._leafBody, tables.Ballistics, tables.BallGun, tables.Weapons, tables.Loadout, tables.Outfits, tables.ArmourBuild, tables.Body, tables.Pose,
                tables.OutfitSets, tables.Peoples, tables.RobotDogs, tables.Horses, tables.Moves, tables.Flame, tables.Artillery, tables.TableStrengths, tables.Formation, tables.Finisher, modules.ToArray());
        }
    }
}
