// Slice B3-S: the IStage seam (new; PLAN-B3 row B3-S). Level mode's stage (levelmode/awareness.js, stage.js, water.js) reaches into the
// engine's turn at five places, each a function or a value the source keeps on the world:
// - `world.stage.rout(world, fighter, opponent)` (awareness.js:330, read at ai.js:3809): whether a man on an open arena breaks and runs;
// - `world.stage.escape(world, fighter, opponent)` (awareness.js:331, read at ai.js:4504): the point he runs for, or none;
// - `fighter.mayTarget(other)` (awareness.js:1874, :1903, read at ai.js:1898 and :1978): whom a follower may fight;
// - `world.stage.damp` (ranged.js:891): the stage's damp powder, else the world's (no stage of the source sets it);
// - the stage's water under a foot (surface.js:103-112: water.js stageWaters, waterAt, waterDepth over `world.stage.def`).
// The engine may not name Game's code (rule 2: the level is Game's), so it reads them through this interface, which Game's level stage
// implements (B3-A3's LevelStage). The source's functions are closures the codec holds as JsFunction.Held (no record can carry one), so a
// stage's hooks are bound to it at its making and again after every load (Stage.Hooks.cs); a stage with no hooks bound is refused by every
// read the same way (NotPortedException, naming StageHooks.BindHooks) rather than run without them (PLAN-B3 risk 3). A bound stage is asked
// for rout and escape only where it holds them (`?.`), so the level's maker sets Stage.Rout and Stage.Escape (JsFunction.Held).
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>A level's stage as the engine asks it (see the file's head). Implemented by Game's level stage; bound with <see cref="StageHooks.BindHooks"/>.</summary>
    public interface IStage
    {
        /// <summary>`world.stage.rout(world, fighter, opponent)` (awareness.js:330): whether <paramref name="fighter"/> breaks and runs.</summary>
        bool Rout(World world, Fighter fighter, Fighter opponent);

        /// <summary>`world.stage.escape(world, fighter, opponent)` (awareness.js:331): the point [x, 0, z] he runs for; null for none.</summary>
        double[] Escape(World world, Fighter fighter, Fighter opponent);

        /// <summary>Whether <paramref name="fighter"/> holds a `mayTarget` (awareness.js:1874, :1903 set one on a follower): `Boolean(fighter.mayTarget)`.</summary>
        bool HasMayTarget(World world, Fighter fighter);

        /// <summary>`fighter.mayTarget(other)` (awareness.js mayFight): whether he may fight <paramref name="other"/>. Asked only where he holds one.</summary>
        bool MayTarget(World world, Fighter fighter, Fighter other);

        /// <summary>`world.stage.damp` (ranged.js:891), by the man: the stage's own powder in <paramref name="fighter"/>'s gun; null where it sets none (the gun's own then).</summary>
        CfgWorldDamp Damp(World world, Fighter fighter);

        /// <summary>Unity's own: whether <paramref name="fighter"/> stands where the rain does not reach (under a roof): his powder is dry then. Asked only in rain, as he pulls.</summary>
        bool Covered(World world, Fighter fighter);

        /// <summary>
        /// The stage's water at a point (surface.js:105-106: `waterAt(stageWaters(world.stage.def), x, y, z)`, then `waterDepth(water)`): the
        /// depth of the water the point [x, y, z] is in; null where it is in none.
        /// </summary>
        double? WaterUnder(World world, double x, double y, double z);
    }
}
