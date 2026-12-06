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
        /// <summary>A battle (slice P1): more than one man a side; the HUD shows each side's strength, and the proof runs to <see cref="ProofStep"/>.</summary>
        public bool Battle;
        /// <summary>The step the player's proof lets the bout run past, so its recording holds the world's hash there (the duels' replays end by 1200).</summary>
        public int ProofStep = 1200;
    }

    public static class Duels
    {
        /// <summary>The bouts in the order the screen shows them: the forest flagship, the Colosseum flagship, Pyongyang (the third flagship, a battle), then Sekigahara, which is not offered yet.</summary>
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
            // (Slice P1, the third flagship: Pyongyang as Battle Mode sets it up, its cast drawn from seed 1593: Tools~/live/battles.mjs; the world's hash at step
            // 3600 is 27d7e71f, battle-check.mjs.)
            new Duel
            {
                Key = "battle-pyongyang", Fight = "battle-pyongyang", Seed = 1593, Battle = true, ProofStep = 3600,
                Title = "Pyongyang, 1593", Kicker = "BATTLE · 74 MEN",
                Note = "The Ming army storms the city held by Konishi: thirty-seven a side, horse on the flank, guns and bows behind.",
                Red = "Ming", Blue = "Japanese",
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

        public static void Request(Duel duel, int playAs)
        {
            Duel = duel;
            PlayAs = playAs;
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
