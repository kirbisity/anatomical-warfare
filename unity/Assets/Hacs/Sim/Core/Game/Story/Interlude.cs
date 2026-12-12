// src/story/interlude.js (slice B3-S3): an interlude of the story played as someone else, on a stage of level mode (chapters/index.js INTERLUDES: "The Last
// Night", the civilian's escape from Pyongyang before chapter 3). It runs the interlude's cards round the stage: opening, choice, entered, dark, playing,
// ending. Nothing here decides anything in the world: the decoy is a held man of the stage (spawn.hold) let out into the dark (level.js startFlight, run in
// the world's own step), and this only starts it and lifts the dark when it is over. Who is played, and who runs out, are the interlude's data (`cast`).
// The page's cards (levelmode/story.js showOpening, showChoice, showDark, showEnding) and main.js's hooks (enter, world) are interfaces here (IInterludeScreens,
// IInterludeHooks), the language of the shown text a function (`say`, language.js storyPick: the sim reads 'en'). What it reads of the stages (stages.js STAGES:
// B3-T, pyongyang-night: B7), of level mode (level.js startFlight: B3-L4a) and of the level cast (presets.js: B3-T) go through InterludePending.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A stage's `decoy` (the interlude's other one, let out into the dark): `{ hold, path, speed, breath, silence, lift?, ... }`.</summary>
    public sealed class InterludeDecoy
    {
        /// <summary>`hold`: the name the held men of the stage are held under.</summary>
        public string Hold;
        public double Breath, Silence;
        /// <summary>`lift`: seconds into the flight the dark lifts; null: at the flight's end.</summary>
        public double? Lift;
    }

    /// <summary>level.js:181 startFlight's flight: `{ id, spec, startAt, along, nextAt, endAt, done }`, as the interlude reads it.</summary>
    public sealed class InterludeFlight
    {
        public int Id;
        public InterludeDecoy Spec;
        public double StartAt, Along;
        /// <summary>`done`: null while it runs.</summary>
        public double? Done;
    }

    /// <summary>What interlude.js reads of the stages and of level mode that other lanes port.</summary>
    public interface IInterludeLevel
    {
        /// <summary>`STAGES[stageId]?.decoy`, or null (stages.js: B3-T; the Pyongyang night: B7).</summary>
        InterludeDecoy DecoyOf(string stageId);

        /// <summary>`LEVEL_PRESETS[key]` is truthy, and `levelPreset(key)` (presets.js: B3-T).</summary>
        ILevelPresets Presets { get; }

        /// <summary>level.js:181 startFlight(world, fighter, spec, startAt) (B3-L4a).</summary>
        InterludeFlight StartFlight(World world, Fighter fighter, InterludeDecoy spec, double startAt);
    }

    /// <summary>The placeholder for IInterludeLevel: every call throws, naming its source and lane.</summary>
    public sealed class InterludePending : IInterludeLevel
    {
        public InterludeDecoy DecoyOf(string stageId) => throw new NotPortedException("levelmode/stages.js STAGES[" + stageId + "].decoy (B3-T; the Pyongyang night: B7)");

        public ILevelPresets Presets => StagePending.None;

        public InterludeFlight StartFlight(World world, Fighter fighter, InterludeDecoy spec, double startAt) => throw new NotPortedException("levelmode/level.js:181 startFlight (B3-L4a)");
    }

    /// <summary>The page's dark (levelmode/story.js showDark's handle): `lift()` lets the dark up, `close()` takes it away.</summary>
    public interface IInterludeDark
    {
        void Lift();
        void Close();
    }

    /// <summary>The page's cards (levelmode/story.js).</summary>
    public interface IInterludeScreens
    {
        /// <summary>showOpening: the title card and its lore, over whatever was on the screen; `done` when it is answered.</summary>
        void ShowOpening(Action done, string chapter, string title, IReadOnlyList<string> lore, string prompt);

        /// <summary>showChoice: who is played, each with what it costs; `picked(index)`.</summary>
        void ShowChoice(string chapter, string title, IReadOnlyList<string> text, IReadOnlyList<(string Label, string Note)> choices, Action<int> picked);

        /// <summary>showDark: the screen black with the lines said; `done` when it is lifted.</summary>
        IInterludeDark ShowDark(IReadOnlyList<string> lines, Action done);

        /// <summary>showEnding: the far bank's lines and the closing card; `done` when it is answered.</summary>
        void ShowEnding(IReadOnlyList<string> lines, bool over, string prompt, Action done);
    }

    /// <summary>main.js's hooks: `enter(key, inputs, onBuilt, loadInfo)` and `world()`.</summary>
    public interface IInterludeHooks
    {
        void Enter(string stageId, BodyInputs inputs, Action onBuilt, string kicker, string title);

        World World();
    }

    /// <summary>What the interlude is doing (test hooks).</summary>
    public sealed class InterludeState
    {
        public string Id, Phase, Who;
        public bool Alone;
        public bool HasDecoy;
        public double Along;
        public bool Screaming;
        public double[] At;
        public double? Done;
    }

    public sealed class StoryInterludes
    {
        private readonly Tables _t;
        private readonly IInterludeLevel _level;

        public StoryInterludes(Tables t, IInterludeLevel level)
        {
            _t = t;
            _level = level;
        }

        /// <summary>interlude.js:34 interludeInputs: a preset key as a player's inputs: the level cast's (normalised) or the game's.</summary>
        private BodyInputs InputsOf(string key) =>
            _level.Presets.Has(key) ? _level.Presets.Preset(key) : Bodies.NormaliseInputs(_t, BodyInputsClone.Of(_t.Body.Presets[key]));

        /// <summary>interlude.js:42 interludeDecoy: the held man of an interlude's stage who runs out into the dark when `who` is played (its `cast[who].decoy`: a spawn id of the stage's `decoy.hold`), or null.</summary>
        public Fighter Decoy(World world, JsValue def, string who)
        {
            InterludeDecoy stage = _level.DecoyOf(StoryJs.ToStr(StoryJs.Get(def, "stage")));
            JsValue id = StoryJs.Opt(StoryJs.Opt(StoryJs.Opt(def, "cast"), who), "decoy");
            if (stage == null || !StoryJs.Truthy(id)) return null;
            foreach (Fighter man in StageFns.HeldMen(world, stage.Hold)) if (man.Spawn != null && man.Spawn.Id == id.Text) return man;
            return null;
        }

        /// <summary>interlude.js:49 interludeFlight: the decoy's flight begun (level.js startFlight), a breath of its own after the dark comes down: null if the interlude has none.</summary>
        public InterludeFlight Flight(World world, JsValue def, string who)
        {
            InterludeDecoy stage = _level.DecoyOf(StoryJs.ToStr(StoryJs.Get(def, "stage")));
            Fighter fighter = Decoy(world, def, who);
            return fighter != null ? _level.StartFlight(world, fighter, stage, world.Time + stage.Breath * 2) : null;
        }

        /// <summary>
        /// interlude.js:59 interludeLiftAt: the world time the dark lifts: `decoy.lift` s into the flight (the screams go on as the player takes over; without a
        /// `lift`, at the flight's end), or, with no one to run, the decoy's silence's length from now.
        /// </summary>
        public double LiftAt(World world, JsValue def, InterludeFlight flight)
        {
            InterludeDecoy decoy = _level.DecoyOf(StoryJs.ToStr(StoryJs.Get(def, "stage")));
            return flight != null ? flight.StartAt + (decoy.Lift ?? double.PositiveInfinity) : world.Time + (decoy?.Silence ?? 0);
        }

        /// <summary>interlude.js:64 createInterlude(hooks): the machine for one interlude at a time.</summary>
        public Interlude Create(IInterludeHooks hooks, IInterludeScreens screens, Func<JsValue, string> say = null) => new Interlude(this, hooks, screens, say ?? (text => StoryLife.Text(text, "en")));

        public sealed class Interlude
        {
            private sealed class Run
            {
                public JsValue Def;
                public string Who;
                public bool Alone;
                public Action OnDone, OnLeft;
                public string Phase;
                public IInterludeDark Dark;
                public World World;
                public InterludeFlight Flight;
                public double? LiftAt;
            }

            private readonly StoryInterludes _owner;
            private readonly IInterludeHooks _hooks;
            private readonly IInterludeScreens _screens;
            private readonly Func<JsValue, string> _say;
            // The one in hand: { def, who, alone, onDone, onLeft, phase, dark, world, flight, liftAt }.
            private Run _run;

            internal Interlude(StoryInterludes owner, IInterludeHooks hooks, IInterludeScreens screens, Func<JsValue, string> say)
            {
                _owner = owner;
                _hooks = hooks;
                _screens = screens;
                _say = say;
            }

            private List<string> Say(JsValue list)
            {
                var said = new List<string>();
                foreach (JsValue each in StoryJs.ListOf(list)) said.Add(_say(each));
                return said;
            }

            /// <summary>
            /// interlude.js:73 begin: begin `def` (an INTERLUDES entry): its cards, the choice, the stage. `alone`: played from the Story screen (onDone goes back
            /// there). `onLeft`: the game left its stage before its end (stop).
            /// </summary>
            public void Begin(JsValue def, bool alone = false, Action onDone = null, Action onLeft = null)
            {
                _run = new Run { Def = def, Alone = alone, OnDone = onDone, OnLeft = onLeft, Phase = "opening" };
                Run mine = _run;
                _screens.ShowOpening(() =>
                {
                    if (_run != mine) return;
                    Choose();
                }, _say(StoryJs.Get(def, "kicker")), _say(StoryJs.Get(def, "title")), Say(StoryJs.Get(def, "lore")), _say(StoryJs.Get(def, "begin")));
            }

            /// <summary>interlude.js:84 choose: the choice card; a pick enters the stage.</summary>
            private void Choose()
            {
                Run mine = _run;
                _run.Phase = "choice";
                JsValue choice = StoryJs.Get(_run.Def, "choice");
                var choices = new List<(string Label, string Note)>();
                foreach (JsValue each in StoryJs.ListOf(StoryJs.Get(choice, "choices"))) choices.Add((_say(StoryJs.Get(each, "label")), _say(StoryJs.Get(each, "note"))));
                _screens.ShowChoice(_say(StoryJs.Get(_run.Def, "kicker")), _say(StoryJs.Get(_run.Def, "title")), Say(StoryJs.Get(choice, "text")), choices, index =>
                {
                    if (_run != mine) return;
                    Picked(StoryJs.Get(StoryJs.At(StoryJs.Get(choice, "choices"), index), "who").Text);
                });
            }

            /// <summary>interlude.js:95 picked: who is played: the stage built with them, and the dark begun on it before the loading screen lifts.</summary>
            private void Picked(string who)
            {
                Run mine = _run;
                _run.Who = who;
                _run.Phase = "entered";
                JsValue def = _run.Def;
                _hooks.Enter(StoryJs.Get(def, "stage").Text, _owner.InputsOf(StoryJs.Get(StoryJs.Get(StoryJs.Get(def, "cast"), who), "preset").Text), () =>
                {
                    if (_run != mine) return;
                    StartDark(_hooks.World());
                }, _say(StoryJs.Get(def, "kicker")), _say(StoryJs.Get(def, "title")));
            }

            /// <summary>interlude.js:106 startDark: the screen black, the line said, and the other one let out into the streets to be heard going (in the world's step: startFlight).</summary>
            private void StartDark(World world)
            {
                _run.Phase = "dark";
                _run.World = world;
                JsValue lines = StoryJs.Opt(StoryJs.Get(_run.Def, "decoy"), _run.Who);
                _run.Dark = _screens.ShowDark(lines.IsNullish ? new List<string>() : Say(lines), () =>
                {
                    if (_run != null) _run.Phase = "playing";
                });
                _run.Flight = _owner.Flight(world, _run.Def, _run.Who);
                _run.LiftAt = _owner.LiftAt(world, _run.Def, _run.Flight);
            }

            /// <summary>interlude.js:117 frame (main.js drainLevel): the dark lifted at its time (LiftAt), or once the flight is over (the flight is the world's step).</summary>
            public void Frame(World world)
            {
                if (_run == null || _run.Phase != "dark" || _run.World != world || _run.LiftAt == double.NegativeInfinity) return;
                bool over = world.Time >= _run.LiftAt || (_run.Flight != null && _run.Flight.Done.HasValue);
                if (!over) return;
                _run.LiftAt = double.NegativeInfinity;
                _run.Dark?.Lift();
            }

            /// <summary>interlude.js:126 isOurs: whether `world` is the interlude's stage in play.</summary>
            private bool IsOurs(World world) => _run != null && world?.Stage?.Def?.Id == StoryJs.Get(_run.Def, "stage").Text;

            /// <summary>interlude.js:129 deathText: the death card's words for this world, if it is the interlude's (else null: the stage's own YOU DIED).</summary>
            public string DeathText(World world) => IsOurs(world) ? _say(StoryJs.Get(_run.Def, "death")) : null;

            /// <summary>interlude.js:132 goal: the far bank reached: the ending's lines, then onDone. True if it was the interlude's.</summary>
            public bool Goal(World world)
            {
                if (!IsOurs(world) || _run.Phase == "ending") return false;
                _run.Phase = "ending";
                JsValue def = _run.Def;
                var lines = new List<string>();
                lines.AddRange(Say(StoryJs.Get(StoryJs.Get(def, "endings"), _run.Who)));
                lines.AddRange(Say(StoryJs.Get(def, "paper")));
                lines.AddRange(Say(StoryJs.Get(def, "closing")));
                lines.Add(_say(StoryJs.Get(def, "end")));
                Action done = _run.OnDone;
                Run finished = _run;
                _screens.ShowEnding(lines, false, _say(StoryJs.Get(def, "tap")), () =>
                {
                    if (_run == finished) _run = null;
                    done?.Invoke();
                });
                return true;
            }

            /// <summary>
            /// interlude.js:151 stop: the game leaves the stage (out of level mode, or into another stage; `next` the stage entered, if one): once on its stage,
            /// nothing more is shown for it and the story is told it was left (`onLeft`: it goes on). Its own way onto its stage, or a retry of it, leaves it be.
            /// True if it stopped.
            /// </summary>
            public bool Stop(string next = null)
            {
                if (_run == null || _run.World == null || next == StoryJs.Get(_run.Def, "stage").Text) return false;
                Run left = _run;
                _run.Dark?.Close();
                _run = null;
                left.OnLeft?.Invoke();
                return true;
            }

            /// <summary>interlude.js:163 state: what the interlude is doing (test hooks).</summary>
            public InterludeState State()
            {
                if (_run == null) return null;
                Fighter decoy = _run.Flight != null && _run.World != null && _run.Flight.Id < _run.World.Fighters.Count ? _run.World.Fighters[_run.Flight.Id] : null;
                return new InterludeState
                {
                    Id = StoryJs.Get(_run.Def, "id").Text, Phase = _run.Phase, Who = _run.Who, Alone = _run.Alone,
                    HasDecoy = _run.Flight != null,
                    Along = _run.Flight != null ? Js.Round(_run.Flight.Along) : 0,
                    Screaming = decoy != null && StoryJs.Truthy(decoy.Screaming),
                    At = decoy != null ? new[] { decoy.X[P.Pelvis * 3], decoy.X[P.Pelvis * 3 + 2] } : null,
                    Done = _run.Flight?.Done,
                };
            }
        }
    }
}
