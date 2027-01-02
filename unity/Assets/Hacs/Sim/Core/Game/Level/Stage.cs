// src/levelmode/stage.js (slice B3-L2): a walkable world of sections, as data, and what runs it (the source's header, :1-86, describes the data).
// Line for line on the census' types (World.Fields.g.cs: Def, Section, Gate, Ladder, Stage, Seal, Held; Fighter.Fields.g.cs: Spawn). The regions
// are StageRegions.cs. What another lane ports is reached through StagePending.cs: the awareness (B3-A1..A3), the level cast's presets (B3-T,
// ILevelPresets, passed in). A mechanism's `states[state]` is read through the census' classes: a gate's states are `closed` and `open`, a ladder's
// `up` and `down` (as Physics/Surface.cs reads them); a solid in a gate's open state has no type yet (the census saw none) and stops by name.
// Not here: cameraTerrain (:248, the camera's arm, camerarig.js; it keeps its cache at world.stage.cameraTerrain, a key no census saw): the viewer's.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>
    /// mechanismsOf's entry (stage.js:152): `{ id, section, state, states, heldBy? }`, with the gate or ladder it was made from (its `states`).
    /// </summary>
    public sealed class StageMechanism
    {
        public string Id;
        public string Section;
        public string State;
        /// <summary>The gate it is (its `states`: closed, open), or null.</summary>
        public Gate Gate;
        /// <summary>The ladder it is (its `states`: up, down), or null.</summary>
        public Ladder Ladder;
        /// <summary>`heldBy`: the spawn ids of the men who are the gate, or null.</summary>
        public List<string> HeldBy;

        /// <summary>`state in mechanism.states`.</summary>
        public bool HasState(string state) => StageFns.HasState(Gate, Ladder, state);
    }

    /// <summary>createStageWorld's options (stage.js:262): `seed` (1), `awareness` (true), and the level cast's presets (B3-T's table).</summary>
    public sealed class StageWorldOptions
    {
        public uint Seed = 1;
        public bool Awareness = true;
        public ILevelPresets Presets;
        /// <summary>WorldOptions.HelmetHigh, for the men who go under something low; null: bare heads.</summary>
        public System.Func<BodyInputs, double[]> HelmetHigh;
    }

    public static partial class StageFns
    {
        /// <summary>stage.js:105 ROLE_CORNER: a role's corner; null for a role it has no entry for.</summary>
        public static string RoleCorner(string role)
        {
            switch (role)
            {
                case "enemy": return "blue";
                case "boss": return "blue";
                case "civilian": return "grey";
                case "prisoner": return "grey";
                case "ally": return "red";
                default: return null;
            }
        }

        /// <summary>stage.js:108 FAR: how far out the walls of the arena box stand (a limit only, `arena.open`).</summary>
        public const double Far = 5000;

        /// <summary>stage.js:111 REHOME_EVERY: steps between a fighter's section being worked out afresh.</summary>
        public const double RehomeEvery = 15;

        private static string U(string text) => text ?? "undefined";

        // ---- the data (:96-103) ---------------------------------------------------------------------------------------------------------------

        /// <summary>stage.js:96 knownPreset: the game's own (body.js PRESETS) or the level cast's (LEVEL_PRESETS).</summary>
        public static bool KnownPreset(Tables t, ILevelPresets presets, string key) =>
            (key != null && t.Body.Presets.TryGetValue(key, out BodyInputs found) && found != null) || (presets ?? StagePending.None).Has(key);

        /// <summary>
        /// stage.js:99 spawnInputs: its preset (the level cast's, normalised, or the game's, cloned), `inputs` laid over it. Of a spawn's inputs the
        /// scalars are laid here; an outfit, a look or accessories are BodyInputs' own types, which the level cast's table (B3-T) brings.
        /// </summary>
        public static BodyInputs SpawnInputs(Tables t, ILevelPresets presets, LevelSpawnDef spawn)
        {
            presets ??= StagePending.None;
            string key = spawn.Preset ?? "contender";
            BodyInputs based = presets.Has(key) ? presets.Preset(key) : t.Body.Presets.TryGetValue(key, out BodyInputs preset) && preset != null ? BodyInputsClone.Of(preset) : new BodyInputs();
            LevelSpawnDefInputs inputs = spawn.Inputs;
            if (inputs == null) return BodyInputs.JsWith(based);
            if (inputs.Outfit != null || inputs.Look != null || inputs.Accessories != null)
                throw new NotPortedException("levelmode/stage.js:102 spawnInputs: a spawn's outfit, look or accessories as BodyInputs (B3-T, with LEVEL_PRESETS)");
            var changes = new List<(string Key, object Value)>();
            // (In the source's key order of the spawn's literal: the census' order of LevelSpawnDefInputs, which is the stages' own.)
            if (inputs.Name != null) changes.Add(("name", inputs.Name));
            if (inputs.Style != null) changes.Add(("style", inputs.Style));
            if (inputs.Sex != null) changes.Add(("sex", inputs.Sex));
            if (inputs.HeightCm.HasValue) changes.Add(("heightCm", inputs.HeightCm.Value));
            if (inputs.Frame != null) changes.Add(("frame", inputs.Frame));
            if (inputs.Age.HasValue) changes.Add(("age", inputs.Age));
            if (inputs.Exercise.HasValue) changes.Add(("exercise", inputs.Exercise));
            if (inputs.Calories.HasValue) changes.Add(("calories", inputs.Calories));
            if (inputs.Skill.HasValue) changes.Add(("skill", inputs.Skill));
            if (inputs.Relentless.HasValue) changes.Add(("relentless", inputs.Relentless));
            if (inputs.Aerobic.HasValue) changes.Add(("aerobic", inputs.Aerobic));
            return BodyInputs.JsWith(based, changes.ToArray());
        }

        /// <summary>stage.js:146 sectionById: a section by id, or null.</summary>
        public static Section SectionById(Def stage, string id)
        {
            for (int i = 0; i < stage.Sections.Count; i++) if (stage.Sections[i].Id == id) return stage.Sections[i];
            return null;
        }

        /// <summary>`mechanism.states` holds `state` (`state in mechanism.states`), through the census' classes.</summary>
        internal static bool HasState(Gate gate, Ladder ladder, string state)
        {
            if (gate != null) return gate.States != null && ((state == "closed" && gate.States.Closed != null) || (state == "open" && gate.States.Open != null));
            if (ladder != null) return ladder.States != null && ((state == "up" && ladder.States.Up != null) || (state == "down" && ladder.States.Down != null));
            return false;
        }

        /// <summary>`Object.keys(mechanism.states)[0]`: the first state the census' class holds.</summary>
        private static string FirstState(Gate gate, Ladder ladder)
        {
            if (gate != null) return gate.States?.Closed != null ? "closed" : gate.States?.Open != null ? "open" : null;
            return ladder.States?.Up != null ? "up" : ladder.States?.Down != null ? "down" : null;
        }

        /// <summary>stage.js:151 mechanismsOf: every gate and ladder of a stage (gates then ladders, section by section).</summary>
        public static List<StageMechanism> MechanismsOf(Def stage) => MechanismsOf(stage.Sections);

        /// <summary>mechanismsOf over some sections (`mechanismsOf({ sections })`, as checkStage calls it).</summary>
        public static List<StageMechanism> MechanismsOf(IList<Section> sections)
        {
            var out_ = new List<StageMechanism>();
            for (int s = 0; s < sections.Count; s++)
            {
                Section section = sections[s];
                if (section.Gates != null)
                    for (int i = 0; i < section.Gates.Count; i++)
                    {
                        Gate gate = section.Gates[i];
                        out_.Add(new StageMechanism { Id = gate.Id, Section = section.Id, State = gate.State ?? FirstState(gate, null), Gate = gate, HeldBy = gate.HeldBy });
                    }
                if (section.Ladders != null)
                    for (int i = 0; i < section.Ladders.Count; i++)
                    {
                        Ladder ladder = section.Ladders[i];
                        out_.Add(new StageMechanism { Id = ladder.Id, Section = section.Id, State = ladder.State ?? FirstState(null, ladder), Ladder = ladder });
                    }
            }
            return out_;
        }

        /// <summary>stage.js:156 checkStage: what is wrong with a stage's data, as sentences (empty if it is sound).</summary>
        public static List<string> CheckStage(Tables t, Def stage, ILevelPresets presets = null)
        {
            var problems = new List<string>();
            var sections = new OrderedSet<string>();
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (sections.Contains(section.Id)) problems.Add("two sections are called " + U(section.Id));
                sections.Add(section.Id);
            }
            string start = stage.Start?.Section;
            if (start == null || !sections.Contains(start)) problems.Add("the start is in section " + U(start) + ", which is not there");
            var mechanisms = new OrderedSet<string>();
            var spawns = new OrderedSet<string>();
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (section.Bounds.IsNullish) problems.Add("section " + U(section.Id) + " has no bounds");
                if (section.Portals != null)
                    for (int p = 0; p < section.Portals.Count; p++)
                        if (section.Portals[p].To == null || !sections.Contains(section.Portals[p].To)) problems.Add("section " + U(section.Id) + " has a portal to " + U(section.Portals[p].To) + ", which is not there");
                List<StageMechanism> own = MechanismsOf(new[] { section });
                for (int m = 0; m < own.Count; m++)
                {
                    StageMechanism mechanism = own[m];
                    if (mechanisms.Contains(mechanism.Id)) problems.Add("two gates or ladders are called " + U(mechanism.Id));
                    mechanisms.Add(mechanism.Id);
                    if (!mechanism.HasState(mechanism.State)) problems.Add(U(mechanism.Id) + " starts in state " + U(mechanism.State) + ", which it has no solids for");
                }
                if (section.Spawns != null)
                    for (int s = 0; s < section.Spawns.Count; s++)
                    {
                        LevelSpawnDef spawn = section.Spawns[s];
                        if (spawns.Contains(spawn.Id)) problems.Add("two spawns are called " + U(spawn.Id));
                        spawns.Add(spawn.Id);
                        if (RoleCorner(spawn.Role) == null) problems.Add("spawn " + U(spawn.Id) + " has the role " + U(spawn.Role));
                        if (!string.IsNullOrEmpty(spawn.Preset) && !KnownPreset(t, presets, spawn.Preset)) problems.Add("spawn " + U(spawn.Id) + " has the preset " + spawn.Preset + ", which is not there");
                        if (spawn.Post == null || spawn.Post.Length != 3) problems.Add("spawn " + U(spawn.Id) + " needs a post [x, y, z]");
                    }
            }
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (section.Levers != null)
                    for (int l = 0; l < section.Levers.Count; l++)
                        if (section.Levers[l].Target == null || !mechanisms.Contains(section.Levers[l].Target)) problems.Add("lever " + U(section.Levers[l].Id) + " works " + U(section.Levers[l].Target) + ", which is not there");
                if (section.Seals != null)
                    for (int s = 0; s < section.Seals.Count; s++)
                    {
                        SectionSeal seal = section.Seals[s];
                        if (seal.Boss == null || !spawns.Contains(seal.Boss)) problems.Add("seal " + U(seal.Id) + " waits on " + U(seal.Boss) + ", who is not there");
                        if (seal.Room.IsNullish) problems.Add("seal " + U(seal.Id) + " has no room");
                        if (seal.Gates != null)
                            for (int g = 0; g < seal.Gates.Count; g++)
                                if (seal.Gates[g] == null || !mechanisms.Contains(seal.Gates[g])) problems.Add("seal " + U(seal.Id) + " shuts " + U(seal.Gates[g]) + ", which is not there");
                    }
            }
            Ending ending = stage.Ending;
            if (ending != null)
            {
                if (ending.Door == null || !mechanisms.Contains(ending.Door)) problems.Add("the ending opens " + U(ending.Door) + ", which is not there");
                if (!string.IsNullOrEmpty(ending.Noname) && !spawns.Contains(ending.Noname)) problems.Add("the ending is with " + ending.Noname + ", who is not there");
                var holds = new OrderedSet<string>();
                for (int i = 0; i < stage.Sections.Count; i++)
                {
                    List<LevelSpawnDef> list = stage.Sections[i].Spawns;
                    if (list != null) for (int s = 0; s < list.Count; s++) if (!string.IsNullOrEmpty(list[s].Hold)) holds.Add(list[s].Hold);
                }
                var names = new List<string>();
                if (!string.IsNullOrEmpty(ending.Horde)) names.Add(ending.Horde);
                if (!string.IsNullOrEmpty(ending.Epilogue?.Hold)) names.Add(ending.Epilogue.Hold);
                for (int n = 0; n < names.Count; n++) if (!holds.Contains(names[n])) problems.Add("the ending lets go the " + names[n] + ", which nobody is held for");
            }
            return problems;
        }

        /// <summary>
        /// stage.js:204 activeSections: the sections active for a player at `position` ([x, y, z], or [x, z] for any height): those whose bounds hold
        /// it, and any section whose portal area, in one of those, holds it too. Ids, in the stage's order; none if he is in no section.
        /// </summary>
        public static List<string> ActiveSections(Def stage, double[] position)
        {
            double x = position[0];
            double? y = position.Length == 3 ? position[1] : (double?)null;
            double z = position.Length == 3 ? position[2] : position[1];
            var ids = new OrderedSet<string>();
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (!RegionContains(section.Bounds, x, z, y)) continue;
                ids.Add(section.Id);
                if (section.Portals != null)
                    for (int p = 0; p < section.Portals.Count; p++)
                        if (RegionContains(section.Portals[p].Area, x, z, y)) ids.Add(section.Portals[p].To);
            }
            var out_ = new List<string>();
            for (int i = 0; i < stage.Sections.Count; i++) if (ids.Contains(stage.Sections[i].Id)) out_.Add(stage.Sections[i].Id);
            return out_;
        }

        /// <summary>
        /// stage.js:221 interiorAt: the `interior` of the room or section a man stands in at [x, y, z] (a stage's own `interiors` looked at first, their
        /// `spec`), or null in the open. A Spec or a SectionInterior, as the source returns either object.
        /// </summary>
        public static object InteriorAt(Def stage, double x, double y, double z)
        {
            if (stage.Interiors != null)
                for (int i = 0; i < stage.Interiors.Count; i++) if (RegionContains(stage.Interiors[i].Area, x, z, y)) return stage.Interiors[i].Spec;
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (section.Interior != null && RegionContains(section.Bounds, x, z, y)) return section.Interior;
            }
            return null;
        }

        // ---- the solids (:228-241) ------------------------------------------------------------------------------------------------------------

        private static SolidSpec Spec(string kind, double[] at, double[] size, double? yaw, double? top, double? bottom, double? from, double? to, double? steps, double? rise, double[] cells, double[] heights, string id, string style) =>
            new SolidSpec { Kind = kind, At = at, Size = size, Yaw = yaw, Top = top, Bottom = bottom, From = from, To = to, Steps = steps, Rise = rise, Cells = cells, Heights = heights, Id = id, Style = style };

        /// <summary>A section's solid as createTerrain reads it.</summary>
        public static SolidSpec SolidOf(SectionTerrain s) => Spec(s.Kind, s.At, s.Size, s.Yaw, s.Top, s.Bottom, s.From, s.To, s.Steps, s.Rise, s.Cells, s.Heights, s.Id, s.Style);

        private static SolidSpec SolidOf(Closed s) => Spec(s.Kind, s.At, s.Size, s.Yaw, s.Top, s.Bottom, null, null, null, null, null, null, s.Id, s.Style);

        private static SolidSpec SolidOf(Up s) => Spec(s.Kind, s.At, s.Size, s.Yaw, s.Top, s.Bottom, null, null, null, null, null, null, s.Id, s.Style);

        private static SolidSpec SolidOf(Down s) => Spec(s.Kind, s.At, s.Size, s.Yaw, null, s.Bottom, s.From, s.To, s.Steps, s.Rise, null, null, s.Id, s.Style);

        /// <summary>`mechanism.states[state] ?? []` of a gate or a ladder, added to <paramref name="into"/>.</summary>
        internal static void StateSolids(Gate gate, Ladder ladder, string state, List<SolidSpec> into)
        {
            if (gate != null && gate.States != null)
            {
                if (state == "closed" && gate.States.Closed != null) for (int k = 0; k < gate.States.Closed.Count; k++) into.Add(SolidOf(gate.States.Closed[k]));
                // (The census saw every gate's open state empty: a solid there has no type yet.)
                if (state == "open" && gate.States.Open != null && gate.States.Open.Count > 0) throw FieldJs.Census("world.stage.def.sections[].gates[].states.open[]");
            }
            if (ladder != null && ladder.States != null)
            {
                if (state == "up" && ladder.States.Up != null) for (int k = 0; k < ladder.States.Up.Count; k++) into.Add(SolidOf(ladder.States.Up[k]));
                if (state == "down" && ladder.States.Down != null) for (int k = 0; k < ladder.States.Down.Count; k++) into.Add(SolidOf(ladder.States.Down[k]));
            }
        }

        private static string StateIn(OrderedMap<string, string> states, string id) => id != null && states.TryGetValue(id, out string state) ? state : null;

        /// <summary>stage.js:228 activeSolids: the solids in force for some active sections: their terrain, then each gate and ladder in its state.</summary>
        public static List<SolidSpec> ActiveSolids(Def stage, IList<string> ids, OrderedMap<string, string> states)
        {
            var solids = new List<SolidSpec>();
            for (int i = 0; i < stage.Sections.Count; i++)
            {
                Section section = stage.Sections[i];
                if (!ids.Contains(section.Id)) continue;
                if (section.Terrain != null) for (int k = 0; k < section.Terrain.Count; k++) solids.Add(SolidOf(section.Terrain[k]));
                if (section.Gates != null) for (int g = 0; g < section.Gates.Count; g++) StateSolids(section.Gates[g], null, StateIn(states, section.Gates[g].Id), solids);
                if (section.Ladders != null) for (int l = 0; l < section.Ladders.Count; l++) StateSolids(null, section.Ladders[l], StateIn(states, section.Ladders[l].Id), solids);
            }
            return solids;
        }

        /// <summary>stage.js:239 stageTerrain: the terrain (physics/terrain.js) of the active sections, with the stage's sea (-Infinity for none).</summary>
        public static TerrainData StageTerrain(Config config, Def stage, IList<string> ids, OrderedMap<string, string> states) =>
            Terrain.CreateTerrain(config, ActiveSolids(stage, ids, states), stage.Sea ?? double.NegativeInfinity);

        // ---- the world (:262-305) -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// stage.js:262 createStageWorld: the player (fighter 0, corner 'red', walking) and every spawn of every section on his post; the sections
        /// round the player's start active, the rest of the men dormant. Throws, naming the stage, if its data is not sound (checkStage).
        /// </summary>
        public static World CreateStageWorld(Tables t, Def stage, BodyInputs playerInputs, StageWorldOptions options = null)
        {
            options ??= new StageWorldOptions();
            List<string> problems = CheckStage(t, stage, options.Presets);
            if (problems.Count > 0) throw new InvalidOperationException("stage " + U(stage.Id) + ": " + string.Join("; ", problems));
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = playerInputs, Corner = "red" } };
            var posts = new List<(double[] At, double Facing, Spawn Spawn)> { (stage.Start.At, stage.Start.Facing, null) };
            for (int s = 0; s < stage.Sections.Count; s++)
            {
                Section section = stage.Sections[s];
                if (section.Spawns == null) continue;
                for (int i = 0; i < section.Spawns.Count; i++)
                {
                    LevelSpawnDef spawn = section.Spawns[i];
                    entries.Add(new WorldEntry { Inputs = SpawnInputs(t, options.Presets, spawn), Corner = RoleCorner(spawn.Role) });
                    var made = new Spawn { Id = spawn.Id, Role = spawn.Role, Tier = spawn.Tier ?? 1, Patrol = spawn.Patrol, Section = section.Id, Home = section.Id, Held = spawn.Hold };
                    if (spawn.Perch == true) made.Perch = true;
                    if (spawn.Pen != null) made.Pen = spawn.Pen;
                    posts.Add((spawn.Post, spawn.Facing, made));
                }
            }
            // An open arena: the box is a far limit, the terrain the floor.
            var arena = new Arena { HalfX = Far, HalfZ = Far, Open = true };
            arena.JsKeysFrom("halfX", "halfZ", "open", "terrain");
            // (Its air, `climate`: a key of WORLD.heat.climates; temperate where it names none.)
            World world = Sim.Engine.Sim.CreateWorld(t, entries, new WorldOptions { Seed = options.Seed, Arena = arena, Rules = new Rules { NoStandards = true }, Climate = stage.Climate,
                // (a stage's men keep their hands and weapons outside their helmets as a battle's do: Body/HeadPiece.cs)
                HelmetHigh = options.HelmetHigh ?? Hacs.Content.HelmetHeights.Load().Of });
            // (Its ground chills a man crawling or lying on it, `groundChill`: a stage that asks.)
            world.GroundChill = stage.GroundChill == true;
            for (int index = 0; index < world.Fighters.Count; index++)
            {
                Fighter fighter = world.Fighters[index];
                (double[] at, double facing, Spawn spawn) = posts[index];
                fighter.Spawn = spawn;
                fighter.Dormant = null;
                fighter.Arena = arena;
                // (Placed first on the flat so the stance exists; then on its floor.)
                Fighters.PlaceOnFloor(fighter, at[0], at[2], at[1], facing);
            }
            world.Fighters[0].Walking = true;
            // The sides on their own ground (a garrison in its castle: ai.js knowsNoFear).
            var home = new OrderedMap<string, bool>(true);
            if (stage.HomeGround != null) for (int i = 0; i < stage.HomeGround.Count; i++) home[stage.HomeGround[i]] = true;
            world.HomeGround = home;
            world.JsSet("homeGround");
            var mechanisms = new OrderedMap<string, string>(true);
            List<StageMechanism> all = MechanismsOf(stage);
            for (int i = 0; i < all.Count; i++) mechanisms[all[i].Id] = all[i].State;
            world.Stage = new Stage { Def = stage, Active = new List<string>(), Mechanisms = mechanisms, Steps = 0 };
            arena.Terrain = StageTerrain(t.Config, stage, new List<string>(), world.Stage.Mechanisms);
            arena.JsSet("terrain");
            // Who has noticed whom, and what the unaware do (levelmode/awareness.js); `awareness: false` leaves every man to the fight AI.
            if (options.Awareness) StagePending.CreateAwareness(world);
            UpdateStage(world, true);
            return world;
        }

        /// <summary>stage.js:299 stagePlayer: the player of a stage world, fighter 0.</summary>
        public static Fighter StagePlayer(World world) => world.Fighters[0];

        /// <summary>stage.js:302 playerAt: the middle of his hips, [x, y, z].</summary>
        private static double[] PlayerAt(World world)
        {
            Fighter me = StagePlayer(world);
            return new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 1], me.X[P.Pelvis * 3 + 2] };
        }

        /// <summary>
        /// stage.js:312 updateStage: the active sections for where the player is now; if they have changed, the terrain swapped, the dormant
        /// asleep and the woken awake. Every REHOME_EVERY steps the men rehomed; then the held gates, the awareness and the seals. True if the
        /// active set changed (`force`: done even if it looks the same).
        /// </summary>
        public static bool UpdateStage(World world, bool force = false)
        {
            Stage run = world.Stage;
            run.Steps += 1;
            List<string> ids = ActiveSections(run.Def, PlayerAt(world));
            bool changed = false;
            if (ids.Count > 0 && (force || string.Join(",", ids) != string.Join(",", run.Active)))
            {
                // The followers go with him: none is left behind asleep.
                StagePending.RehomeFollowers(world, ids);
                Apply(world, ids);
                changed = true;
            }
            if (run.Steps % RehomeEvery == 0) Rehome(world);
            KeepHeld(world);
            StagePending.UpdateAwareness(world);
            KeepSeals(world);
            return changed;
        }

        /// <summary>
        /// stage.js:334 keepHeld: a mechanism held by men (a gate's `heldBy`): closed while any of them is awake and not out, open once all are out
        /// (or against the ghost walk).
        /// </summary>
        private static void KeepHeld(World world)
        {
            Stage run = world.Stage;
            if (run.Held == null)
            {
                var held = new List<Held>();
                List<StageMechanism> all = MechanismsOf(run.Def);
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].HeldBy == null) continue;
                    var men = new List<Fighter>();
                    for (int f = 0; f < world.Fighters.Count; f++) if (world.Fighters[f].Spawn != null && all[i].HeldBy.Contains(world.Fighters[f].Spawn.Id)) men.Add(world.Fighters[f]);
                    held.Add(new Held { Id = all[i].Id, Men = men });
                }
                run.Held = held;
            }
            for (int i = 0; i < run.Held.Count; i++)
            {
                Held entry = run.Held[i];
                bool standing = false;
                for (int f = 0; f < entry.Men.Count && !standing; f++) standing = entry.Men[f].State != "out" && entry.Men[f].Dormant != true;
                // (Men asleep hold nothing; nor does anyone against the ghost walk, the designer's debug.)
                string state = run.Ghost != true && standing ? "closed" : "open";
                if (StateIn(run.Mechanisms, entry.Id) != state) SetMechanism(world, entry.Id, state);
            }
        }

        // ---- a boss room's seals (:347-420) ---------------------------------------------------------------------------------------------------

        /// <summary>stage.js:347 SEAL: how far (m) round a gate's leaf a man of the player's side keeps it from shutting, and what is said.</summary>
        public const double SealClear = 0.6;
        public const string SealText = "The way out is shut.";
        public const string SealOpenText = "The way out is open.";

        /// <summary>stage.js:353 ROUSED: the awareness states of a boss who has the player.</summary>
        private static bool Roused(string state) => state == "aggro" || state == "search" || state == "charge" || state == "rise";

        /// <summary>stage.js:350 sealsOf: every seal of a stage with its section, `when` 'enter' and `clear` SEAL.clear where it names none.</summary>
        public static List<Seal> SealsOf(Def stage)
        {
            var seals = new List<Seal>();
            for (int s = 0; s < stage.Sections.Count; s++)
            {
                Section section = stage.Sections[s];
                if (section.Seals == null) continue;
                for (int i = 0; i < section.Seals.Count; i++)
                {
                    SectionSeal seal = section.Seals[i];
                    // (`{ when: 'enter', clear: SEAL.clear, ...seal, section }`: the census' SectionSeal has no `clear`, so the default holds.)
                    seals.Add(new Seal { When = seal.When ?? "enter", Clear = SealClear, Id = seal.Id, Gates = seal.Gates, Text = seal.Text, Room = seal.Room, Section = section.Id });
                }
            }
            return seals;
        }

        /// <summary>stage.js:356 inDoorway: whether a man of the player's side stands within `clear` m of a gate's closed leaf.</summary>
        private static bool InDoorway(World world, Leave gate, double clear)
        {
            Closed leaf = gate?.States?.Closed != null && gate.States.Closed.Count > 0 ? gate.States.Closed[0] : null;
            if (leaf?.Size == null) return false;
            double yaw = leaf.Yaw;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != "red" || fighter.State == "out" || fighter.Dormant == true) continue;
                double dx = fighter.X[P.Pelvis * 3] - leaf.At[0];
                double dz = fighter.X[P.Pelvis * 3 + 2] - leaf.At[1];
                double u = dx * JsMath.Cos(yaw) - dz * JsMath.Sin(yaw);
                double v = dx * JsMath.Sin(yaw) + dz * JsMath.Cos(yaw);
                if (Math.Abs(u) <= leaf.Size[0] / 2 + clear && Math.Abs(v) <= leaf.Size[1] / 2 + clear) return true;
            }
            return false;
        }

        private static bool InRoom(Fighter fighter, Seal seal) => RegionContains(seal.Room, fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], fighter.X[P.Pelvis * 3 + 1]);

        /// <summary>
        /// stage.js:376 keepSeals: every step, a seal shuts once the player is in the room, clear of every gate, and the fight is on; it stays shut
        /// while the boss stands; it opens once he is out (or the ghost walks). `world.stage.seals` holds each seal's state.
        /// </summary>
        private static void KeepSeals(World world)
        {
            Stage run = world.Stage;
            if (run.Seals == null)
            {
                List<StageMechanism> gates = MechanismsOf(run.Def);
                List<Seal> seals = SealsOf(run.Def);
                List<SectionSeal> defs = AllSectionSeals(run.Def);
                for (int i = 0; i < seals.Count; i++)
                {
                    Seal seal = seals[i];
                    seal.Sealed = false;
                    seal.Outside = new List<JsValue>();
                    string boss = defs[i].Boss;
                    seal.Boss = null;
                    for (int f = 0; f < world.Fighters.Count; f++)
                        if (world.Fighters[f].Spawn?.Id == boss) { seal.Boss = world.Fighters[f]; break; }
                    seal.Leaves = new List<Leave>();
                    if (seal.Gates != null)
                        for (int g = 0; g < seal.Gates.Count; g++)
                        {
                            StageMechanism found = null;
                            for (int m = 0; m < gates.Count && found == null; m++) if (gates[m].Id == seal.Gates[g]) found = gates[m];
                            seal.Leaves.Add(LeaveOf(found));
                        }
                }
                run.Seals = seals;
            }
            if (run.Seals.Count == 0) return;
            Fighter me = world.Fighters[0];
            for (int i = 0; i < run.Seals.Count; i++)
            {
                Seal seal = run.Seals[i];
                Fighter boss = seal.Boss;
                bool meIn = InRoom(me, seal);
                bool sealedNow = seal.Sealed;
                if (boss == null || boss.State == "out" || run.Ghost == true) sealedNow = false;
                else if (!seal.Sealed)
                {
                    bool on = boss.Dormant != true && (seal.When == "enter" || (run.Aware != null ? Roused(StagePending.MindState(world, boss.Id)) : true));
                    bool clear = true;
                    for (int g = 0; g < seal.Leaves.Count && clear; g++) clear = !InDoorway(world, seal.Leaves[g], seal.Clear);
                    sealedNow = on && meIn && me.State != "out" && clear;
                }
                // (Shut, it stays shut while the boss stands, wherever the player stands.)
                if (sealedNow != seal.Sealed) SetSeal(world, seal, sealedNow);
            }
        }

        private static List<SectionSeal> AllSectionSeals(Def stage)
        {
            var all = new List<SectionSeal>();
            for (int s = 0; s < stage.Sections.Count; s++) if (stage.Sections[s].Seals != null) all.AddRange(stage.Sections[s].Seals);
            return all;
        }

        /// <summary>A seal's gate (`gates.find(...)`) as the census' Leave: `{ id, section, state, states }`; undefined (null) where there is none.</summary>
        private static Leave LeaveOf(StageMechanism mechanism)
        {
            if (mechanism == null) return null;
            if (mechanism.Gate == null) throw FieldJs.Census("world.stage.seals[].leaves[] (a ladder a seal shuts: its states are no States)");
            if (mechanism.HeldBy != null) throw FieldJs.Census("world.stage.seals[].leaves[].heldBy");
            return new Leave { Id = mechanism.Id, Section = mechanism.Section, State = mechanism.State, States = mechanism.Gate.States };
        }

        /// <summary>stage.js:400 setSeal: shut or open a seal: the men left outside, its gates (forced past the lock), the event.</summary>
        private static void SetSeal(World world, Seal seal, bool sealedNow)
        {
            seal.Sealed = sealedNow;
            var outside = new List<JsValue>();
            if (sealedNow)
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Id != 0 && fighter.Corner == "red" && fighter.State != "out" && !InRoom(fighter, seal)) outside.Add(JsValue.Of(fighter.Id));
                }
            seal.Outside = outside;
            for (int i = 0; i < seal.Leaves.Count; i++) SetMechanism(world, seal.Leaves[i].Id, sealedNow ? "closed" : "open", force: true);
            // `{ time, kind: 'sealed' | 'unsealed', seal: seal.id, effects }`: the census saw no seal shut, so the event has no `seal` key yet.
            throw FieldJs.Census("world.events[].seal (stage.js:405, kind " + (sealedNow ? "sealed" : "unsealed") + ")");
        }

        /// <summary>stage.js:409 resetSeals: the encounter begins again; every shut seal opens.</summary>
        public static void ResetSeals(World world)
        {
            List<Seal> seals = world.Stage?.Seals;
            if (seals == null) return;
            for (int i = 0; i < seals.Count; i++) if (seals[i].Sealed) SetSeal(world, seals[i], false);
        }

        /// <summary>stage.js:414 sealLocks: whether a gate is held shut by a boss room's seal.</summary>
        public static bool SealLocks(World world, string id)
        {
            List<Seal> seals = world.Stage?.Seals;
            if (seals == null) return false;
            for (int i = 0; i < seals.Count; i++) if (seals[i].Sealed && seals[i].Gates != null && seals[i].Gates.Contains(id)) return true;
            return false;
        }

        /// <summary>stage.js:417 sealedFight: whether a seal is shut on the player.</summary>
        public static bool SealedFight(World world)
        {
            List<Seal> seals = world.Stage?.Seals;
            if (seals == null) return false;
            for (int i = 0; i < seals.Count; i++) if (seals[i].Sealed) return true;
            return false;
        }

        /// <summary>stage.js:420 sealedOut: whether a fighter of the player's side was left outside a sealed room.</summary>
        public static bool SealedOut(World world, Fighter fighter)
        {
            List<Seal> seals = world.Stage?.Seals;
            if (seals == null) return false;
            for (int i = 0; i < seals.Count; i++) if (seals[i].Sealed && seals[i].Outside.Contains(JsValue.Of(fighter.Id))) return true;
            return false;
        }

        /// <summary>stage.js:423 stageThink: a think function for `advance`: the stage keeps up, then `then` (the fight AI) thinks.</summary>
        public static void StageThink(World world, double dt, Think then = null)
        {
            UpdateStage(world);
            then?.Invoke(world, dt);
        }

        /// <summary>stage.js:429 rehome: the section a man now stands in (among the active ones), if any: he belongs to it from here.</summary>
        private static void Rehome(World world)
        {
            Stage run = world.Stage;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Spawn == null || fighter.Dormant == true) continue;
                double x = fighter.X[P.Pelvis * 3];
                double y = fighter.X[P.Pelvis * 3 + 1];
                double z = fighter.X[P.Pelvis * 3 + 2];
                if (RegionContains(SectionById(run.Def, fighter.Spawn.Section).Bounds, x, z, y)) continue;
                for (int a = 0; a < run.Active.Count; a++)
                {
                    if (!RegionContains(SectionById(run.Def, run.Active[a]).Bounds, x, z, y)) continue;
                    fighter.Spawn.Section = run.Active[a];
                    break;
                }
            }
        }

        /// <summary>Whether a section has solids of its own (terrain, gates or ladders): apply's `solidKey`.</summary>
        private static bool HasSolids(Section section) => (section.Terrain?.Count ?? 0) > 0 || (section.Gates?.Count ?? 0) > 0 || (section.Ladders?.Count ?? 0) > 0;

        /// <summary>stage.js:443 apply: make `ids` the active sections: the terrain, who sleeps, who wakes, and what lies about.</summary>
        private static void Apply(World world, List<string> ids)
        {
            Stage run = world.Stage;
            var before = new OrderedSet<string>();
            for (int i = 0; i < run.Active.Count; i++) before.Add(run.Active[i]);
            run.Active = ids;
            // (The terrain made again only when the solids change.)
            var keyed = new List<string>();
            for (int i = 0; i < ids.Count; i++) if (HasSolids(SectionById(run.Def, ids[i]))) keyed.Add(ids[i]);
            string solidKey = string.Join(",", keyed);
            if (solidKey != run.SolidKey || world.Arena.Terrain == null)
            {
                world.Arena.Terrain = StageTerrain(world.Tables.Config, run.Def, ids, run.Mechanisms);
                world.Arena.JsSet("terrain");
            }
            run.SolidKey = solidKey;
            double awake = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Spawn != null && (!string.IsNullOrEmpty(fighter.Spawn.Held) || !ids.Contains(fighter.Spawn.Section)))
                {
                    if (fighter.Dormant != true) fighter.Dormant = true;
                    continue;
                }
                awake += 1;
                if (fighter.Dormant == true) Wake(fighter);
            }
            world.Awake = awake;
            // Weapons and heads lying in a section that has gone quiet stay where they lie, and fall on when it wakes.
            var gone = new List<Section>();
            var woken = new List<Section>();
            for (int i = 0; i < run.Def.Sections.Count; i++)
            {
                Section section = run.Def.Sections[i];
                bool was = before.Contains(section.Id);
                bool now = ids.Contains(section.Id);
                if (was && !now) gone.Add(section);
                if (!was && now) woken.Add(section);
            }
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris piece = world.Debris[i];
                if (piece.X == null || piece.Taken == true) continue;
                if (piece.Sleeping != null)
                {
                    if (AnyHolds(woken, piece.X))
                    {
                        piece.Resting = piece.Sleeping.Resting;
                        piece.Sleeping = null;
                        piece.JsSetUndefined("sleeping");
                    }
                }
                else if (AnyHolds(gone, piece.X) && !AnyActiveHolds(run, ids, piece.X))
                {
                    piece.Sleeping = new DebrisSleeping { Resting = piece.Resting };
                    piece.Resting = true;
                }
            }
            if (world.Props != null)
                for (int i = 0; i < world.Props.Count; i++)
                {
                    Prop piece = world.Props[i];
                    // (A prop has no `taken` the census saw: never taken.)
                    if (piece.X == null) continue;
                    if (piece.Sleeping != null)
                    {
                        if (AnyHolds(woken, piece.X))
                        {
                            piece.Resting = piece.Sleeping.Resting;
                            piece.Sleeping = null;
                        }
                    }
                    else if (AnyHolds(gone, piece.X) && !AnyActiveHolds(run, ids, piece.X))
                    {
                        piece.Sleeping = new Sleeping { Resting = piece.Resting };
                        piece.Resting = true;
                    }
                }
        }

        private static bool AnyHolds(List<Section> sections, double[] x)
        {
            for (int i = 0; i < sections.Count; i++) if (RegionContains(sections[i].Bounds, x[0], x[2], x[1])) return true;
            return false;
        }

        private static bool AnyActiveHolds(Stage run, List<string> ids, double[] x)
        {
            for (int i = 0; i < ids.Count; i++) if (RegionContains(SectionById(run.Def, ids[i]).Bounds, x[0], x[2], x[1])) return true;
            return false;
        }

        /// <summary>
        /// stage.js:485 releaseHeld: let a held man go: put him at `at` ([x, y, z], facing `yaw`, default his own) in `section` (default his own),
        /// awake at once if it is active. False if he is not held.
        /// </summary>
        public static bool ReleaseHeld(World world, Fighter fighter, double[] at = null, double? yaw = null, string section = null)
        {
            double facing = yaw ?? fighter.Yaw;
            string to = section ?? fighter.Spawn?.Section;
            if (string.IsNullOrEmpty(fighter.Spawn?.Held)) return false;
            fighter.Spawn.Held = null;
            fighter.Spawn.Section = to;
            if (at != null) Fighters.PlaceOnFloor(fighter, at[0], at[2], at[1], facing);
            if (world.Stage.Active.Contains(to))
            {
                if (fighter.Dormant == true) Wake(fighter);
                world.Awake = (world.Awake ?? 0) + 1;
            }
            return true;
        }

        /// <summary>stage.js:498 heldMen: the men held under a name, in the stage's order.</summary>
        public static List<Fighter> HeldMen(World world, string name)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Spawn != null && world.Fighters[i].Spawn.Held == name) men.Add(world.Fighters[i]);
            return men;
        }

        /// <summary>stage.js:501 wake: a dormant man wakes as he was left: still, his feet where they are.</summary>
        private static void Wake(Fighter fighter)
        {
            fighter.Dormant = null;
            Array.Copy(fighter.X, fighter.Prev, fighter.X.Length);
            Array.Clear(fighter.V, 0, fighter.V.Length);
            fighter.RootVelocity = new double[] { 0, 0 };
            fighter.Detail = "full";
            fighter.StillFor = null;
        }

        // ---- mechanisms (:513-561) ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// stage.js:513 setMechanism: a gate or ladder put in a state; the terrain follows at once. False if there is no such mechanism or state, or a
        /// seal locks it (`force`: the seal's own hand).
        /// </summary>
        public static bool SetMechanism(World world, string id, string state, bool force = false)
        {
            Stage run = world.Stage;
            List<StageMechanism> all = MechanismsOf(run.Def);
            StageMechanism mechanism = null;
            for (int i = 0; i < all.Count && mechanism == null; i++) if (all[i].Id == id) mechanism = all[i];
            if (mechanism == null || !mechanism.HasState(state)) return false;
            if (StateIn(run.Mechanisms, id) == state) return true;
            // (A gate a boss room's seal holds shut is locked: only the seal itself opens it.)
            if (!force && SealLocks(world, id)) return false;
            run.Mechanisms[id] = state;
            world.Arena.Terrain = StageTerrain(world.Tables.Config, run.Def, run.Active, run.Mechanisms);
            world.Arena.JsSet("terrain");
            var moved = new SimEvent { Time = world.Time, Kind = "mechanism", Mechanism = id, State = state, Effects = new List<string> { id + " " + state } };
            moved.JsKeysFrom("time", "kind", "mechanism", "state", "effects");
            world.Events.Add(moved);
            if (world.Ear != null) MechanismSound(world, id, state);
            return true;
        }

        /// <summary>stage.js:529 GATE_SOUND: a gate's sound by its look's kind; null for a kind it has none for.</summary>
        private static string GateSound(string kind)
        {
            switch (kind)
            {
                case "door": return "door";
                case "doubledoor": return "door";
                case "bars": return "gate";
                case "portcullis": return "portcullis";
                case "sluice": return "portcullis";
                default: return null;
            }
        }

        /// <summary>stage.js:531 STATE_SOUND: a new state as the sound of it starting to move (the state itself where it has none).</summary>
        private static string StateSound(string state)
        {
            switch (state)
            {
                case "open": return "opening";
                case "closed": return "closing";
                case "down": return "opening";
                case "up": return "closing";
                default: return state;
            }
        }

        /// <summary>stage.js:534 mechanismSound: heard, a gate, a door or a ladder going over, from the point it is worked from.</summary>
        private static void MechanismSound(World world, string id, string state)
        {
            List<Section> sections = world.Stage.Def.Sections;
            for (int s = 0; s < sections.Count; s++)
            {
                Section section = sections[s];
                Gate gate = null;
                if (section.Gates != null) for (int i = 0; i < section.Gates.Count && gate == null; i++) if (section.Gates[i].Id == id) gate = section.Gates[i];
                Ladder ladder = null;
                if (gate == null && section.Ladders != null) for (int i = 0; i < section.Ladders.Count && ladder == null; i++) if (section.Ladders[i].Id == id) ladder = section.Ladders[i];
                if (gate == null && ladder == null) continue;
                // (A gate that is only the men who hold a gap, undrawn, makes no sound of its own.)
                if (gate?.HeldBy != null && gate.Look?.Kind == null) return;
                string kind = ladder != null ? "ladder" : GateSound(gate.Look?.Kind) ?? "gate";
                SoundLog.SoundEvent(world, "mech", gate != null ? gate.At : ladder.At, SoundLog.Data(new Sound { Kind = kind, State = StateSound(state), Id = id }, "at", "kind", "state", "id"));
                return;
            }
        }

        /// <summary>stage.js:548 pullLever: a lever pulled: its mechanism goes to the state it sets (heard first). False if there is no such lever.</summary>
        public static bool PullLever(World world, string id)
        {
            List<Section> sections = world.Stage.Def.Sections;
            for (int s = 0; s < sections.Count; s++)
            {
                Lever lever = null;
                if (sections[s].Levers != null) for (int i = 0; i < sections[s].Levers.Count && lever == null; i++) if (sections[s].Levers[i].Id == id) lever = sections[s].Levers[i];
                // (Heard: the lever thrown, before what it works.)
                if (lever != null && world.Ear != null)
                    SoundLog.SoundEvent(world, "mech", lever.At, SoundLog.Data(new Sound { Kind = "lever", State = lever.State == "closed" ? "closing" : "opening", Id = id }, "at", "kind", "state", "id"));
                if (lever != null) return SetMechanism(world, lever.Target, lever.State);
            }
            return false;
        }

        /// <summary>stage.js:559 stageFloor: the floor under a point of the stage now (the highest within a stride of y; -Infinity over the void).</summary>
        public static double StageFloor(World world, double x, double z, double y) => Terrain.FloorAt(world.Arena.Terrain, x, z, y + 0.3);
    }
}
