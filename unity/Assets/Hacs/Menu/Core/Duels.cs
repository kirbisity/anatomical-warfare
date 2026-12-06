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
        /// <summary>
        /// The proof's camera for a large battle (slice P1b): such a battle fights in full what the camera sees (sim.js newCommand `view`), so the proof's camera
        /// stands at fixed stations and its view is the same in every run. The same literals as Tools~/live/battles.mjs BATTLES proof (a test pins them).
        /// </summary>
        public ProofStation[] ProofStations = System.Array.Empty<ProofStation>();
    }

    /// <summary>From step <see cref="From"/> on the proof's camera stands at Eye and looks at At (JS axes, metres: Unity's z negated), its view <see cref="Half"/> rad wide on the floor.</summary>
    public sealed class ProofStation
    {
        public int From;
        public double[] Eye, At;
        public double Half;
        /// <summary>The picture's vertical field of view (degrees) whose half-width at 16:9 is <see cref="Half"/> (atan(tan(fov / 2) × 16 / 9)).</summary>
        public float Fov = 40f;

        /// <summary>The station of the step about to be made (from 0): the last begun; null with none.</summary>
        public static ProofStation For(ProofStation[] stations, int step)
        {
            ProofStation found = null;
            if (stations != null) foreach (ProofStation station in stations) if (step >= station.From) found = station;
            return found;
        }

        /// <summary>The tick's `watch` field as the sidecar reads it (livesim.mjs): the eye and what it looks at on the floor, and the half-width.</summary>
        public string WatchJson() => Duels.WatchJson(Eye[0], Eye[2], At[0], At[2], Half);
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
            // 3600 is aa5fdf00 with the proof's camera view, battle-check.mjs; 74 men is a large battle to the sim, so the view is read.)
            new Duel
            {
                Key = "battle-pyongyang", Fight = "battle-pyongyang", Seed = 1593, Battle = true, ProofStep = 3600,
                Title = "Pyongyang, 1593", Kicker = "BATTLE · 74 MEN",
                Note = "The Ming army storms the city held by Konishi: thirty-seven a side, horse on the flank, guns and bows behind.",
                Red = "Ming", Blue = "Japanese",
                ProofStations = new[]
                {
                    new ProofStation { From = 0, Eye = new double[] { -6, 12, 26 }, At = new double[] { -4, 1, 0 }, Half = 0.5743 },
                    new ProofStation { From = 1200, Eye = new double[] { -22, 5, -8 }, At = new double[] { -2, 1, 0 }, Half = 0.5743 },
                    new ProofStation { From = 2400, Eye = new double[] { 14, 6, 10 }, At = new double[] { -2, 1, 0 }, Half = 0.5743 },
                },
            },
            // (Slice P1b, the flagship's bout: the custom battle on the Walls of Pyongyang, Ming against Japanese, 510 men under snow: battles.mjs
            // 'battle-pyongyang-walls'. The page's simulation steps it at about a sixth of real time on this machine, so it is watched slowly until it is played from a run made ahead.)
            new Duel
            {
                Key = "battle-pyongyang-walls", Fight = "battle-pyongyang-walls", Seed = 1593, Battle = true, ProofStep = 3600,
                Title = "The Walls of Pyongyang", Kicker = "BATTLE · 510 MEN",
                Note = "The Ming army against Konishi's men before the city wall, under snow: two hundred and fifty-five a side.",
                Red = "Ming", Blue = "Japanese",
                ProofStations = new[]
                {
                    new ProofStation { From = 0, Eye = new double[] { -33, 9, -24 }, At = new double[] { -33, 1, 0 }, Half = 0.5743 },
                    new ProofStation { From = 1200, Eye = new double[] { -52, 6, -14 }, At = new double[] { -36, 1, 0 }, Half = 0.5743 },
                    new ProofStation { From = 2400, Eye = new double[] { -12, 7, 13 }, At = new double[] { -30, 1, 0 }, Half = 0.5743 },
                },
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

        /// <summary>A tick's `watch` field (livesim.mjs: `{ eye: [x, z], at: [x, z], half }`, JS axes), each number written so that it reads back the same double.</summary>
        public static string WatchJson(double eyeX, double eyeZ, double atX, double atZ, double half)
        {
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return "\"watch\":{\"eye\":[" + eyeX.ToString("R", c) + "," + eyeZ.ToString("R", c) + "],\"at\":[" + atX.ToString("R", c) + "," + atZ.ToString("R", c) + "],\"half\":" + half.ToString("R", c) + "}";
        }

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
