// The live sidecar in C# (slice B4, the swap): unity/Tools~/live/livesim.mjs's bout, its packets in and out (PROTOCOL.md), over the C# simulation:
// the tick and the pad of B4a (SimHost.cs, HostPad.cs), the frame records of B2-3, B2b and CUES (Game/Frames), made into the packets livesim.mjs
// writes by the encoder hrpl.mjs createEncoder is (LiveEncoder.cs). Given the same input packets it sends the same output packets, byte for
// byte, but for what LivePackets.cs names as the machine's (the hello's runtime and load time, the status' measured numbers) and the recording's
// encoding (D41). The viewer applies them as it applies the sidecar's (Viewer/Live/LiveReceiver.cs), so the C# fight is drawn by the reader
// the JS fight is drawn by.
using System;
using Hacs.Content;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Game.Host
{
    /// <summary>What every bout is made from, loaded once: the tables, the AI's and control's data, the faces' manifest.</summary>
    public sealed class LiveHostData
    {
        public readonly Tables T;
        public readonly AiData Ai;
        public readonly ControlPlay Play;
        public readonly Func<string, string> ReadData;
        public readonly HrplFaceManifest Faces;
        /// <summary>(slice S5) The battle HUD's latest reading of the bout being stepped (BattleReading.cs), swapped in whole by the host's thread after each tick; null before any. The HUD reads it on the frame thread.</summary>
        public volatile BattleReading Battle;
        /// <summary>The era of a rider's kit (the pack's tables/horses.json RIDER_ERA, K-ERA), read the first time a bout speaks HRPL 13.</summary>
        public RiderEra Era => _era.Value;
        /// <summary>The sim-owned soft-ground presets (tables/softground.json), read the first time a bout's place fx is asked.</summary>
        public SoftPresets SoftGround => _soft.Value;
        private readonly Lazy<SoftPresets> _soft = new Lazy<SoftPresets>(() => SoftPresets.Load());
        private readonly Lazy<RiderEra> _era = new Lazy<RiderEra>(() => RiderEra.Load());
        // (slice B5s: the content's levels, made the first time a start's setup names one, scenarios.js battleOf)
        private readonly Lazy<Scenarios> _levels;

        /// <summary>The content's levels (scenarios.js), made once when a start's setup first names one.</summary>
        public Scenarios Levels => _levels.Value;

        // (lane B4c: the modes' content, made the first time a start's entry needs it)
        private readonly Lazy<GameContent> _game;

        /// <summary>The content the game's entries are made from (GameEntries), made once when a start first gives an `entry`.</summary>
        public GameContent Game => _game.Value;

        /// <summary>The modes' own rules (Game/Modes: the tutorial's, the bench's), by mode, registered on making (Modes.ModeRules.Register).</summary>
        public readonly GameModeRules Modes = Hacs.Game.Modes.ModeRules.Register(new GameModeRules());

        /// <summary>(slice S10) The tutorial's card, published by the bout's host each tick and read by the player's screen (a thread to another).</summary>
        public readonly Hacs.Game.Tutorial.TutorialLink Tutorial = new Hacs.Game.Tutorial.TutorialLink();

        /// <summary>A stage's own game (Host/StageGame.cs: the story module's), set by whoever puts the game together; null: a start that names a stage is refused.</summary>
        public volatile IStageGame Stage;

        /// <summary><paramref name="readData"/>: a file of the sim's Data by its name (Tables.Load's reader); <paramref name="readPack"/>: a file of the game's pack by its path (faces/manifest.json).</summary>
        public LiveHostData(Func<string, string> readData, Func<string, string> readPack)
        {
            ReadData = readData ?? throw new ArgumentNullException(nameof(readData));
            T = HacsPack.LoadTables(readData);
            Ai = AiData.Load(readData);
            Play = ControlPlay.Load(readData, Ai);
            Faces = HrplFaceManifest.Read(readPack ?? throw new ArgumentNullException(nameof(readPack)));
            Tables t = T;
            _levels = new Lazy<Scenarios>(() => new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load())));
            AiData ai = Ai;
            _game = new Lazy<GameContent>(() => new GameContent(t, ai, readData, _levels.Value));
        }
    }

    /// <summary>
    /// livesim.mjs: the hello on making, then each input packet answered (<see cref="Receive"/>) with its output packets, handed to
    /// <c>send(kind, payload, length)</c> in the order the sidecar writes them (each payload a fresh array). One bout at a time; a start ends the
    /// one before. The clock (ms) is the budget's, as SimHost's: the caller's.
    /// </summary>
    public sealed partial class LiveHost
    {
        private readonly LiveHostData _data;
        private readonly Func<double> _clock;
        private readonly Action<byte, byte[], int> _send;
        private readonly int _wireVersion;

        /// <summary>
        /// (lane pace) Each bout made from now keeps real time in a large battle by the pace levels (SimHost.Pacing: PaceController), picked from
        /// this host's clock. Off by default (a test, a bench, the warm-up: the simulation as it is); the player's C# producer turns it on unless it
        /// runs clock-free (CSharpSim), and a clock that reads 0 never adapts anyway.
        /// </summary>
        public bool Adapt;
        /// <summary>(lane pace) A paced bout's encoder holds far poses' channels off their frame beat (LiveEncoder.HoldFar); false, never (a bench's A/B).</summary>
        public bool HoldFarFrames = true;

        /// <summary>The runtime the hello names (livesim's: Node's version, V8's).</summary>
        public const string Runtime = "hacs-csharp";

        /// <summary>
        /// <paramref name="wireVersion"/>: the HRPL version the host speaks: the page's (12, the default: every record byte-equal to the sidecar's) or
        /// K-ERA's (13, <see cref="HrplEra"/>: the same records with the era and face extras a viewer that reads 13 draws from).
        /// </summary>
        public LiveHost(LiveHostData data, Func<double> clock, Action<byte, byte[], int> send, int wireVersion = HrplHeaderRecords.Version)
        {
            _wireVersion = wireVersion;
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _send = send ?? throw new ArgumentNullException(nameof(send));
            SendHello();
        }
    }
}
