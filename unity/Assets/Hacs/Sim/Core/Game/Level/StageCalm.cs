// A stage's man who has noticed nothing: he stands at ease and walks with his weapon carried, as men on a long watch do, though the player is near (the simulation's own rest and march:
// IntentFns.EaseRest, WeaponIntentFns). A level tells it; in a battle a man is at ease only by how far his foe is.
using Hacs.Sim.Engine;

namespace Hacs.Game
{
    public static class StageCalm
    {
        public static void Set(Fighter fighter, bool calm)
        {
            if (fighter.Calm == calm) return;
            fighter.Calm = calm;
            fighter.MarchesAtEase = calm;
        }

        /// <summary>The played man with nobody after him: standing he stands as a man who waits, his hands down; how he walks and runs is his own still.</summary>
        public static void Stands(Fighter fighter, bool calm) => fighter.Calm = calm;

        /// <summary>He has stood there this long while, in a world just made or loaded: at ease from its first step (how far he has settled is no part of a world's save: a level keeps it, Resume).</summary>
        public static void Settled(Fighter fighter)
        {
            Set(fighter, true);
            if (fighter.State == FighterStates.Up && fighter.Move == 0) fighter.Rest = 1;
        }

        /// <summary>As far at ease as a save has him.</summary>
        public static void Resume(Fighter fighter, double ease) => fighter.Rest = ease;

        /// <summary>How far he stands at ease now, 0 (on his guard) to 1.</summary>
        public static double AtEase(Fighter fighter) => fighter.Rest;
    }
}
