using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// A bout the live game can run from the menu (slice LS5): a named fight of the sidecar (livesim.mjs NAMED) with the words its card and its
    /// start screen show. `Fight` is what the sidecar is asked to start; `Seed` is the bout's first, and Again runs the next (main.js newBoutSteps
    /// bumps state.seed). A setup the live path cannot run yet (a whole battle) has `Live` false and a `Why` the card says.
    /// </summary>
    public sealed class Duel
    {
        public string Key, Fight, Title, Kicker, Note, Red, Blue, Why;
        public int Seed;
        public bool Live = true;
    }

    public static class Duels
    {
        /// <summary>The duels in the order the screen shows them: the forest flagship, the Colosseum flagship, then Sekigahara, the battle, which the live path cannot run yet.</summary>
        public static readonly IReadOnlyList<Duel> All = new[]
        {
            new Duel
            {
                Key = "duel-sengoku", Fight = "duel-sengoku", Seed = 7,
                Title = "Duel in Sekigahara's wood", Kicker = "DUEL · 2 MEN",
                Note = "A plate knight against a Tosei samurai, in the mist among the trees.",
                Red = "Noble Knight", Blue = "One-Eyed Dragon",
            },
            new Duel
            {
                Key = "duel-colosseum", Fight = "duel-colosseum", Seed = 152,
                Title = "Duel in the Colosseum", Kicker = "DUEL · 2 MEN",
                Note = "A murmillo against a retiarius, on the sand under the awning.",
                Red = "Murmillo", Blue = "Retiarius",
            },
            new Duel
            {
                Key = "sekigahara", Fight = null, Seed = 0, Live = false,
                Title = "Sekigahara", Kicker = "BATTLE · 69 MEN",
                Note = "The whole battle.",
                Why = "Not live yet: the live game runs duels, and a battle of 69 men is a later slice.",
                Red = "East", Blue = "West",
            },
        };

        public static Duel Find(string key)
        {
            foreach (Duel duel in All) if (duel.Key == key) return duel;
            return null;
        }
    }

    /// <summary>
    /// The hand-over from the menu to the live game (slice LS5): the menu says which duel and who is played, then loads the live scene, whose
    /// LiveGame takes it. A plain static: the two scenes share no object. PlayAs is the fighter's id (0 red, 1 blue) or -1 to watch.
    /// </summary>
    public static class LiveLaunch
    {
        public const string MenuScene = "Menu", LiveScene = "Showcase";

        public static Duel Duel { get; private set; }
        public static int PlayAs { get; private set; } = -1;
        public static bool Pending => Duel != null;

        /// <summary>The last request of any mode handed over (kept after the live scene takes it): what a rematch re-sends. Null before any.</summary>
        public static GameRequest Last { get; private set; }

        /// <summary>
        /// A rematch (the end-of-fight banner's Again, for a game started from the menu): the last request again with the next seed, handed over as
        /// a new request for the live scene to take (the same picks, place and side). Returns it, or null when nothing was started from the menu.
        /// </summary>
        public static GameRequest Rematch()
        {
            if (Last == null) return null;
            GameRequest again = Last.Rematch(Last.Seed + 1);
            Request(again);
            return again;
        }

        public static void Request(Duel duel, int playAs)
        {
            Duel = duel;
            PlayAs = playAs;
        }

        /// <summary>
        /// (lane B4c) A run of any mode handed over as the live scene takes a duel: its <see cref="Duel.Fight"/> is the request's fight or entry
        /// (<see cref="GameRequest.FightOrEntry"/>: the live watch starts an entry by the host's one path), its seed and title the request's, and
        /// PlayAs the side played (0 red, 1 blue, -1 watched). Returns the duel handed over.
        /// </summary>
        public static Duel Request(GameRequest request)
        {
            if (request == null) throw new System.ArgumentNullException(nameof(request));
            Last = request;
            var duel = new Duel { Key = request.Key ?? request.Mode, Fight = request.FightOrEntry, Seed = request.Seed, Title = request.Title ?? request.Mode };
            Request(duel, request.PlayAs);
            return duel;
        }

        /// <summary>The request, taken (the live scene starts the bout once); null when there is none.</summary>
        public static Duel Take(out int playAs)
        {
            Duel taken = Duel;
            playAs = PlayAs;
            Duel = null;
            PlayAs = -1;
            return taken;
        }
    }
}
