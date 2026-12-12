// Slice B3-S: a stage's hooks (IStage.cs), bound to it, and the engine's reads of them as the source reads its functions and values.
//
// The binding (delegated 2026-12-11, the cheapest generic option): explicit. Whoever makes a level's stage, or loads a world that has one
// (a save, a probe record, a checkpoint's world), binds its hooks: StageHooks.BindHooks(world, hooks). Nothing binds them by itself, because the
// engine cannot name the level's code and the codec makes a stage with no knowledge of the mode. So a stage that holds the source's functions
// (`rout`, `escape`: JsFunction.Held after a load) and has no hooks bound refuses every read that needs them, naming what to do; it never
// runs as if it had none. With no stage every read is the source's own with no stage (none of these reads changes a world that has none).
//
// The hooks are not a key of the source's stage: a private field, which the codec does not bind (it binds public instance fields only).
using System;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Stage
    {
        /// <summary>This stage's hooks into the engine; null until bound (StageHooks.BindHooks). Not a key of the source's stage.</summary>
        private IStage _hooks;

        /// <summary>This stage's hooks (null: none bound).</summary>
        public IStage Hooks => _hooks;

        /// <summary>Binds this stage's hooks (at its making, and again after every load). A stage's hooks are bound once a load: binding again replaces them.</summary>
        public void BindHooks(IStage hooks) => _hooks = hooks ?? throw new ArgumentNullException(nameof(hooks));
    }

    /// <summary>
    /// The engine's reads of a level's stage (IStage.cs), each as the source reads the function or value on the world. Named Ask* (and
    /// BindHooks, HooksBound), never a source function's name: unity/Tools~/decide-calls.mjs finds a callee's C# by its name among the
    /// static methods under Core, and ai.js's `rout` is AiFns.Rout.
    /// </summary>
    public static class StageHooks
    {
        /// <summary>Binds the hooks of <paramref name="world"/>'s stage: after the stage is made, and after every load of a world that has one.</summary>
        public static void BindHooks(World world, IStage hooks)
        {
            if (world.Stage == null) throw new InvalidOperationException("StageHooks.BindHooks: the world has no stage (world.stage) to bind hooks to");
            world.Stage.BindHooks(hooks);
        }

        /// <summary>Whether the world's stage has its hooks bound (false with no stage).</summary>
        public static bool HooksBound(World world) => world.Stage?.Hooks != null;

        /// <summary>ai.js:3809 `world.stage?.rout?.(world, fighter, opponent) ?? false`.</summary>
        public static bool AskRout(World world, Fighter fighter, Fighter opponent)
        {
            Stage stage = world.Stage;
            if (stage?.Rout == null) return false;
            return HooksOf(stage, "world.stage.rout").Rout(world, fighter, opponent);
        }

        /// <summary>ai.js:4504 `world.stage?.escape?.(world, fighter, opponent)`: the point he runs for, null for none.</summary>
        public static double[] AskEscape(World world, Fighter fighter, Fighter opponent)
        {
            Stage stage = world.Stage;
            if (stage?.Escape == null) return null;
            return HooksOf(stage, "world.stage.escape").Escape(world, fighter, opponent);
        }

        /// <summary>ai.js:1978 `fighter.mayTarget ? ...`: whether he holds one (only level mode's awareness sets one, so never with no stage).</summary>
        public static bool AskHasMayTarget(World world, Fighter fighter)
        {
            Stage stage = world.Stage;
            if (stage == null) return false;
            return HooksOf(stage, "fighter.mayTarget").HasMayTarget(world, fighter);
        }

        /// <summary>ai.js:1898 `(!fighter.mayTarget || fighter.mayTarget(other))`: whether his awareness lets him fight <paramref name="other"/>.</summary>
        public static bool AskMayTarget(World world, Fighter fighter, Fighter other)
        {
            Stage stage = world.Stage;
            if (stage == null) return true;
            IStage hooks = HooksOf(stage, "fighter.mayTarget");
            return !hooks.HasMayTarget(world, fighter) || hooks.MayTarget(world, fighter, other);
        }

        /// <summary>
        /// ranged.js:891 `world.stage.damp ?? WORLD.damp`'s first half: the stage's damp, null where it sets none. Read on a stage only (the
        /// source reads `world.stage.damp` with no `?.`). No stage of the source sets one and no record holds one, so a stage with no hooks
        /// bound has none; a bound stage says.
        /// </summary>
        public static CfgWorldDamp AskDamp(World world)
        {
            Stage stage = world.Stage ?? throw new InvalidOperationException("ranged.js:891 reads world.stage.damp only on a stage");
            return stage.Hooks?.Damp(world);
        }

        /// <summary>
        /// surface.js:105-106: the depth of the stage's water at [x, y, z], null where the point is in none. Asked where the source asks it,
        /// a world with a stage's def and a terrain; with no stage there is no stage water.
        /// </summary>
        public static double? AskWaterUnder(World world, double x, double y, double z)
        {
            Stage stage = world.Stage;
            if (stage == null) return null;
            return HooksOf(stage, "the stage's water (water.js)").WaterUnder(world, x, y, z);
        }

        /// <summary>The stage's hooks, or a refusal naming the read: a stage with none bound would run without its level's code.</summary>
        private static IStage HooksOf(Stage stage, string read) =>
            stage.Hooks ?? throw new InvalidOperationException(read + " is asked of a stage with no hooks bound: bind the level's IStage when the stage is made and after every load (StageHooks.BindHooks)");
    }
}
