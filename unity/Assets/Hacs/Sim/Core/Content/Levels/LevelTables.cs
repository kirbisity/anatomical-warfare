// The level tables (slice B3-T): the holders of the level modules' exported data (StagesTables.g.cs, gen-stages.mjs), made from one
// LevelObjects so that what the modules share is one object here too, which HacsPack registers as the identity modules they are (a record's
// row listed at `levelmode/stages/dunnottar.js:DUNNOTTAR` binds to Dunnottar's own Def); and what the level code asks of them: a stage by
// its key (levelmode/stages.js STAGES), AWARE, LEVEL_PRESETS and presets.js:259 levelPreset.
using System;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>The level modules' holders over one <see cref="LevelObjects"/>, in probe/identity.mjs TABLE_MODULES' order (stages.js last).</summary>
    public sealed class LevelTables
    {
        public readonly LevelObjects Objects;
        public readonly AwarenessModule Awareness;
        public readonly PresetsModule Presets;
        public readonly DnbuildModule Dnbuild;
        public readonly DunnottarSewerModule DunnottarSewer;
        public readonly DunnottarChapelModule DunnottarChapel;
        public readonly DunnottarVaultModule DunnottarVault;
        public readonly DunnottarLightModule DunnottarLight;
        public readonly DunnottarModule Dunnottar;
        public readonly PyongyangNightModule PyongyangNight;
        public readonly TestyardVaultModule TestyardVault;
        public readonly TestyardModule Testyard;
        /// <summary>levelmode/stages.js: no identity module (a world never lists STAGES; its stages are the modules' own objects).</summary>
        public readonly StagesModule Stages;

        public LevelTables(LevelObjects objects)
        {
            Objects = objects;
            Awareness = new AwarenessModule(objects);
            Presets = new PresetsModule(objects);
            Dnbuild = new DnbuildModule(objects);
            DunnottarSewer = new DunnottarSewerModule(objects);
            DunnottarChapel = new DunnottarChapelModule(objects);
            DunnottarVault = new DunnottarVaultModule(objects);
            DunnottarLight = new DunnottarLightModule(objects);
            Dunnottar = new DunnottarModule(objects);
            PyongyangNight = new PyongyangNightModule(objects);
            TestyardVault = new TestyardVaultModule(objects);
            Testyard = new TestyardModule(objects);
            Stages = new StagesModule(objects);
        }

        /// <summary>The level modules' holders from the generated data (once per Tables: HacsPack makes one at Load).</summary>
        public static LevelTables Load() => new LevelTables(LevelObjects.Load());

        /// <summary>
        /// stages.js STAGES[key] as <paramref name="t"/> hold it: with HACS's pack, the pack's own Def (the object a loaded level world holds at
        /// world.stage.def), at the identity path gen-stages.mjs found for it (StagesTables.Stages); without it, one of a load of its own. Null for
        /// a key STAGES lacks.
        /// </summary>
        public static Def Stage(Tables t, string key)
        {
            foreach (string line in StagesTables.Stages.Split('\n')) // js-for-of
            {
                int tab = line.IndexOf('\t');
                if (line.Substring(0, tab) != key) continue;
                string path = line.Substring(tab + 1);
                return (Def)(At(t, path) ?? LevelObjects.Load().Export(path.Substring(0, path.IndexOf(':')), path.Substring(path.IndexOf(':') + 1)));
            }
            return null;
        }

        /// <summary>awareness.js:65 AWARE as <paramref name="t"/> hold it (a config: StagesTables.TypedAs), as <see cref="Stage"/>.</summary>
        public static AwareConfig Aware(Tables t) => (AwareConfig)(At(t, "levelmode/awareness.js:AWARE") ?? LevelObjects.Load().Export("levelmode/awareness.js", "AWARE"));

        /// <summary>presets.js:17 LEVEL_PRESETS as <paramref name="t"/> hold it, as <see cref="Stage"/>: each preset by its key, in the module's order.</summary>
        public static OrderedMap<string, JsValue> PresetsOf(Tables t) =>
            (OrderedMap<string, JsValue>)(At(t, "levelmode/presets.js:LEVEL_PRESETS") ?? LevelObjects.Load().Export("levelmode/presets.js", "LEVEL_PRESETS"));

        private static object At(Tables t, string path) => t == null ? null : new SnapshotCodec(t).TableObjectAt(path);
    }

    /// <summary>levelmode/presets.js: Level Mode's cast, apart from body.js PRESETS.</summary>
    public static class LevelPresets
    {
        /// <summary>presets.js's data (StagesTables.Presets: LEVEL_PRESETS and LEVEL_PRESET_KEYS, a few KB), parsed each call (no static: see LevelObjects.Load).</summary>
        private static DataNode Parsed() => Data.ParseJson(StagesTables.Presets, "presets.js");

        /// <summary>
        /// presets.js:259 levelPreset(key): `normaliseInputs(structuredClone(LEVEL_PRESETS[key]))`, a character of the stage completed and safe
        /// to change (a copy). The preset is read from the module's data as body inputs (BodyInputs.Read: the class body.js PRESETS are read as),
        /// never from the pack's objects, which a level world may hold (they are its places' classes). Throws, as the source does, for a key
        /// LEVEL_PRESETS lacks.
        /// </summary>
        public static BodyInputs Preset(Tables t, string key)
        {
            DataNode presets = Parsed()["LEVEL_PRESETS"];
            if (!presets.Has(key)) throw new ArgumentException("no level preset named " + key);
            BodyInputs preset = Dressed(key, BodyInputs.Read(presets[key], new TableLinks()));
            return Bodies.NormaliseInputs(t, BodyInputsClone.Of(preset));
        }

        /// <summary>
        /// `structuredClone(LEVEL_PRESETS[key])`: the preset as the module writes it, not completed (a test's man, test/runstance.test.js:25),
        /// a copy each call. Throws for a key LEVEL_PRESETS lacks.
        /// </summary>
        public static BodyInputs Inputs(string key)
        {
            DataNode presets = Parsed()["LEVEL_PRESETS"];
            if (!presets.Has(key)) throw new ArgumentException("no level preset named " + key);
            return Dressed(key, BodyInputs.Read(presets[key], new TableLinks()));
        }

        /// <summary>
        /// (Unity's own) The story's Rodelero in the brigandine the story was made with, footman design 11, her own: design 4, which the source gives her, is a common soldier's, and since
        /// the European foot was remade (12-25) heavier and quilted to the wrist.
        /// </summary>
        private static BodyInputs Dressed(string key, BodyInputs preset)
        {
            if (key == "forger") preset.Outfit = BodyOutfit.JsWith(preset.Outfit, ("design", 11.0));
            return preset;
        }

        /// <summary>presets.js:256 LEVEL_PRESET_KEYS: the ids of the cast, in the module's order.</summary>
        public static string[] Keys()
        {
            DataNode keys = Parsed()["LEVEL_PRESET_KEYS"];
            var list = new string[keys.Count];
            for (int i = 0; i < list.Length; i++) list[i] = keys[i].Text();
            return list;
        }
    }
}
