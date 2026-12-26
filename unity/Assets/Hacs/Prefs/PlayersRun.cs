using System;

namespace Hacs.Prefs
{
    /// <summary>
    /// Whether a person sits at this run. An automated one (a proof, a walk, a filming, a muted or a batch run) often stands behind other windows and must go on there; a person's
    /// fight waits for him. Read from the arguments the program was started with.
    /// </summary>
    public static class PlayersRun
    {
        private static bool? _now;

        /// <summary>This run is a person's (the walk that proves the pause sets it for itself).</summary>
        public static bool Now { get => _now ??= Of(EditorArgs.Get()); set => _now = value; }

        public static bool Of(string[] args)
        {
            foreach (string arg in args ?? Array.Empty<string>())
                if (arg == "-mute" || arg == "-batchmode" || arg == "-hacsPlay" || arg.StartsWith("-hacsProof", StringComparison.Ordinal) || arg.StartsWith("-hacsWalk", StringComparison.Ordinal)
                    || arg.StartsWith("-hacsShots", StringComparison.Ordinal)) return false;
            return true;
        }

        /// <summary>The fight is paused for a player who has gone to another window: his own run, a fight under way, and nothing paused yet.</summary>
        public static bool PausesAway(bool focused, bool players, bool fighting, bool paused) => !focused && players && fighting && !paused;
    }
}
