// src/audio/surface.js (slice SURF, part of B9): what a foot, a body or an arrow comes down on, by name. Sim logic despite the source's folder:
// the flame reads it to know what burns and what puts a man out (flame.js:328, :526), the cold what he lies on (afflictions.js), a fallen
// arrow and a horse's hoof what they land on (ranged.js, mounted.js). The lookup is the engine's, beside FieldWorks (scratchpad
// engine-review/REVIEW-1.md 3.2); its two tables are a game's: STYLE_SURFACE and PLACE_SURFACE, generated (Tools~/gen-surface.mjs,
// SurfaceTables.g.cs) and read from world.Tables.Surface. Every function in the source's order, whole.
// Module state: `watersOf` (:55, by the stage's def) and `stylesOf` (:56, by the terrain), two WeakMaps: the world's memo.Surface
// (Engine/MemoTables.Surface.cs). The level's water (levelmode/water.js stageWaters, waterAt, waterDepth) is the stage's: it comes with IStage
// (ENGINE-ARCHITECTURE.md "A mode's hooks"), and until then those three throw, so surfaceUnder throws for a world on a stage (`world.stage.def`
// with a terrain, :105) and takes the source's other path for every other world. partTop, partStyles and floorPart are module-private in the
// source and public here for Tests/SurfaceGoldenTests (the stage's dry floor, read past the water).
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>surfaceUnder's `{ surface, depth }`: the ground's name (the step event's: stone, earth, grass, sand, wood, mud, water, tile, snow) and the m of standing water over it.</summary>
    public readonly struct SurfaceSpot
    {
        public readonly string Surface;
        public readonly double Depth;

        public SurfaceSpot(string surface, double depth)
        {
            Surface = surface;
            Depth = depth;
        }
    }

    /// <summary>
    /// surface.js's module memos (:43-44), the world's (ENGINE-DESIGN 1.4, D7): weak as the WeakMaps. Not dumped (a probe cannot reach a
    /// module's WeakMap), as MemoTables.CompiledWorks.
    /// </summary>
    public sealed class SurfaceMemo
    {
        /// <summary>`watersOf`: per stage, its bodies of water (made once): the stage branch's, with IStage.</summary>
        internal readonly ConditionalWeakTable<Def, List<Surface.StageWater>> WatersOf = new ConditionalWeakTable<Def, List<Surface.StageWater>>();

        /// <summary>`stylesOf`: per terrain (made again when a gate opens or a section wakes), each floor part's style.</summary>
        internal readonly ConditionalWeakTable<TerrainData, OrderedMap<Solid, string>> StylesOf = new ConditionalWeakTable<TerrainData, OrderedMap<Solid, string>>();
    }

    public static partial class Surface
    {
        // STYLE_SURFACE (:17) and PLACE_SURFACE (:28) are world.Tables.Surface's StyleSurface and PlaceSurface; WADE_FROM (:40) is WadeFrom
        // (SurfaceTables.g.cs, generated).

        /// <summary>partTop (:47): the top of a compiled floor part (physics/terrain.js) at its local u: flat, sloped or a tread's, as terrain.js has it.</summary>
        public static double PartTop(Solid part, double u)
        {
            if (part.Shape == SolidShape.Slab) return part.Top;
            double share = part.Hu > 0 ? Js.Max(0, Js.Min(1, (u + part.Hu) / (2 * part.Hu))) : 0;
            if (part.Shape == SolidShape.Ramp) return part.Lo + (part.Hi - part.Lo) * share;
            double tread = Js.Min(part.Steps - 1, System.Math.Floor(share * part.Steps));
            return part.Lo + (tread + 1) * part.Rise;
        }

        /// <summary>
        /// partStyles (:59): the styles of a stage terrain's parts. The terrain is compiled from the active sections' solids in order (stage.js
        /// activeSolids: each section's terrain, then its gates' and ladders' solids in their present states), so the part at an index is that
        /// solid. A part's style is null where its solid has none (the source's undefined).
        /// </summary>
        public static OrderedMap<Solid, string> PartStyles(World world)
        {
            TerrainData terrain = world.Arena.Terrain;
            if (world.Memo.Surface.StylesOf.TryGetValue(terrain, out OrderedMap<Solid, string> styles)) return styles;
            Stage run = world.Stage;
            // (Only each solid's `style` is read of the sources: the list holds those, in the sources' order.)
            var sources = new List<string>();
            List<Section> sections = run.Def.Sections;
            for (int s = 0; s < sections.Count; s++)
            {
                Section section = sections[s];
                if (!run.Active.Contains(section.Id)) continue;
                if (section.Terrain != null) for (int t = 0; t < section.Terrain.Count; t++) sources.Add(section.Terrain[t].Style);
                if (section.Gates != null) for (int g = 0; g < section.Gates.Count; g++) GateStyles(section.Gates[g], StateOf(run, section.Gates[g].Id), sources);
                if (section.Ladders != null) for (int l = 0; l < section.Ladders.Count; l++) LadderStyles(section.Ladders[l], StateOf(run, section.Ladders[l].Id), sources);
            }
            styles = new OrderedMap<Solid, string>();
            // (Made before the active set it was built from changed: no styles, and the floor is stone.)
            if (sources.Count == terrain.Solids.Count) for (int index = 0; index < terrain.Solids.Count; index++) styles[terrain.Solids[index]] = sources[index];
            world.Memo.Surface.StylesOf.AddOrUpdate(terrain, styles);
            return styles;
        }

        /// <summary>`run.mechanisms[mechanism.id]`: the mechanism's present state, null where the run names none.</summary>
        private static string StateOf(Stage run, string id) => id != null && run.Mechanisms.TryGetValue(id, out string state) ? state : null;

        /// <summary>
        /// `mechanism.states[state] ?? []` of a gate, each solid's style added to `into`. A gate's states, as the census typed them (States), are
        /// `closed` and `open`; any other name is none.
        /// </summary>
        private static void GateStyles(Gate gate, string state, List<string> into)
        {
            if (state == "closed")
            {
                if (gate.States.Closed != null) for (int k = 0; k < gate.States.Closed.Count; k++) into.Add(gate.States.Closed[k].Style);
            }
            else if (state == "open")
            {
                // (The census saw every gate's open state empty: a solid there has no type yet.)
                if (gate.States.Open != null && gate.States.Open.Count > 0) throw FieldJs.Census("world.stage.def.sections[].gates[].states.open[]");
            }
        }

        /// <summary>`mechanism.states[state] ?? []` of a ladder: its states (LadderStates) are `up` and `down`; any other name is none.</summary>
        private static void LadderStyles(Ladder ladder, string state, List<string> into)
        {
            if (state == "up")
            {
                if (ladder.States.Up != null) for (int k = 0; k < ladder.States.Up.Count; k++) into.Add(ladder.States.Up[k].Style);
            }
            else if (state == "down")
            {
                if (ladder.States.Down != null) for (int k = 0; k < ladder.States.Down.Count; k++) into.Add(ladder.States.Down[k].Style);
            }
        }

        /// <summary>floorPart (:78): the floor part of a terrain under (x, z): the highest top no more than a stride above y; null over the void.</summary>
        public static Solid FloorPart(TerrainData terrain, double x, double y, double z)
        {
            Solid best = null;
            double bestTop = double.NegativeInfinity;
            List<Solid> parts = terrain.Solids;
            for (int p = 0; p < parts.Count; p++)
            {
                Solid part = parts[p];
                if (part.Shape == SolidShape.Wall || part.Shape == SolidShape.Ceiling) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                if (u > part.Hu || u < -part.Hu) continue;
                double v = dx * part.Sin + dz * part.Cos;
                if (v > part.Hv || v < -part.Hv) continue;
                double top = PartTop(part, u);
                if (top <= y + 0.3 && top > bestTop)
                {
                    best = part;
                    bestTop = top;
                }
            }
            return best;
        }

        /// <summary>
        /// surfaceUnder (:102): the ground under a point [x, y, z] (world m, y up: a foot, or a body on the floor). Water is found for a point in
        /// it, so ask with the foot, not the hips. On a stage (`world.stage.def` and a terrain) the level's water is asked first: that throws
        /// until IStage brings levelmode/water.js.
        /// </summary>
        public static SurfaceSpot SurfaceUnder(World world, double x, double y, double z)
        {
            Stage run = world.Stage;
            TerrainData terrain = world.Arena?.Terrain;
            if (run?.Def != null && terrain != null)
            {
                if (!world.Memo.Surface.WatersOf.TryGetValue(run.Def, out List<StageWater> waters))
                {
                    waters = StageWaters(run.Def);
                    world.Memo.Surface.WatersOf.AddOrUpdate(run.Def, waters);
                }
                StageWater water = waters.Count > 0 ? WaterAt(waters, x, y, z) : null;
                if (water != null && WaterDepth(water) > WadeFrom) return new SurfaceSpot("water", WaterDepth(water));
                Solid part = FloorPart(terrain, x, y, z);
                return new SurfaceSpot(StyleOf(world, part) ?? "stone", 0);
            }
            // (Terrain with no stage to name it: a test's flight of stairs.)
            if (terrain != null) return new SurfaceSpot("stone", 0);
            Arena arena = world.Arena;
            // A battle's soft ground (physics/fieldworks.js): its mud, or a stream's water over its bed, as deep as it stands.
            SoftSpot soft = arena?.Works != null ? FieldWorks.SoftAt(FieldWorks.WorksOf(world.Memo, arena), x, z) : default;
            // (Water standing over mud is heard as it is stepped in, a splash with the squelch: step.js.)
            if (soft.Area != null) return new SurfaceSpot(soft.Area.Surface, FieldWorks.StandingWater(soft));
            // A ditch dug across a paved place (Qi Jiguang's trench in the water town's square) is earth, and so is its bank.
            if (arena?.Works != null && FieldWorks.ReliefAt(FieldWorks.WorksOf(world.Memo, arena), x, z) != 0) return new SurfaceSpot("earth", 0);
            string surface = (world.Place != null ? world.Tables.Surface.PlaceSurface[world.Place] : null) ?? (arena?.Ring == true ? "wood" : arena?.Drop != null ? "stone" : "earth");
            return new SurfaceSpot(surface, 0);
        }

        /// <summary>
        /// `STYLE_SURFACE[partStyles(world).get(part)]` (:114): the drawn style of a floor part (null over the void) as a ground, null where it
        /// names none. partStyles is asked whatever the part, as there (its memo is made on the first ask).
        /// </summary>
        public static string StyleOf(World world, Solid part)
        {
            OrderedMap<Solid, string> styles = PartStyles(world);
            string style = styles.TryGetValue(part, out string drawn) ? drawn : null;
            return style != null ? world.Tables.Surface.StyleSurface[style] : null;
        }

        /// <summary>surfaceAt (:130): the name of the ground under a point (surfaceUnder's `surface`).</summary>
        public static string SurfaceAt(World world, double x, double y, double z) => SurfaceUnder(world, x, y, z).Surface;

        // ---- levelmode/water.js: the level's water, the stage's (IStage, with level mode): placeholders that throw ----

        /// <summary>A body of water of a stage (levelmode/water.js stageWaters' item): no type until IStage.</summary>
        internal sealed class StageWater
        {
        }

        private const string StageHook = "the level's water, read under world.stage (surface.js:105): comes with IStage";

        /// <summary>levelmode/water.js:67 stageWaters.</summary>
        private static List<StageWater> StageWaters(Def stage) => throw new NotPortedException("levelmode/water.js:67 stageWaters (" + StageHook + ")");

        /// <summary>levelmode/water.js:84 waterAt.</summary>
        private static StageWater WaterAt(List<StageWater> waters, double x, double y, double z) => throw new NotPortedException("levelmode/water.js:84 waterAt (" + StageHook + ")");

        /// <summary>levelmode/water.js:128 waterDepth.</summary>
        private static double WaterDepth(StageWater water) => throw new NotPortedException("levelmode/water.js:128 waterDepth (" + StageHook + ")");
    }
}
