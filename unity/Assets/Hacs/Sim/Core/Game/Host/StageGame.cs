// THE SEAM FOR A STAGE'S OWN GAME (the story module's, Assets/Hacs/Story): a start that names a `stage` is made by the game the host was
// handed (LiveHostData.Stage), not by the entries. The host steps its world as any other, plays the man it names with the battle's own
// controls, calls its `Think` in every step before the fight AI (SimStep.ThinkStep, where level mode's own thinking stood unported) and its
// `Tick` after every tick; a tick that answers true begins the bout again from the same start (the tutorial's restart: a rest, a death),
// and the game says what that start is now. No battle reaches any of this: a battle's world has no stage and its start names none.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>A stage's bout as its game hands it to the host.</summary>
    public sealed class StageBout
    {
        public World World;
        /// <summary>The recording's title and key, and the place the viewer dresses.</summary>
        public string Title, Key, Place;
        /// <summary>The fighter played (his index among the world's fighters).</summary>
        public int Player;
        /// <summary>The floor the picture is drawn for (m, half its sides, about the world's middle): the stage's world has no edge of its own.</summary>
        public double? HalfX, HalfZ;
        /// <summary>Once a step, before the fight AI thinks: the stage kept up, the game's own minds.</summary>
        public Action<World, double> Think;
        /// <summary>Once a tick, after its steps (the seconds it covered): true to begin the bout again.</summary>
        public Func<double, bool> Tick;
    }

    /// <summary>A stage's own game. One instance the caller owns (no static registry), called on the host's thread only.</summary>
    public interface IStageGame
    {
        /// <summary>The bout a start's `stage` asks for (its own data: which stage, a save to load), or the one the game goes on with.</summary>
        StageBout Start(DataNode stage, double seed);
    }
}
