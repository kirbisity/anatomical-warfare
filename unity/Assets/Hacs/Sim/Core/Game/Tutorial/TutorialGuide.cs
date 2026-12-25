// What the player sees of the tutorial (slice S10, D61): the run's current step as plain data. A TutorialGuide drives one part's run (the yard's
// TutorialRun over a YardStage's Observe, the battle's BattleRun over a BattleWatch's See) beside the bout, a step done is shown its tick for
// TutorialSpec.DoneSeconds and the next called up, and what a card shows is read from it as a TutorialView (the step's words in both languages and
// both hands, the progress, the finish, the battle's mistake). The card itself is the player's (Player/Tutorial). Skip, Dismiss and Retry are the
// player's step controls (Skip all, Again and Next are the card's own: they leave or begin a run, Player/Tutorial). Not here: the yard's staging of steps (the bow laid, the armour's frame, the knight: YardStage.Stage) and Edric's swings
// (its hooks), the controls' signals (look, strike, combo, hold: the pad's, so those steps are passed with Skip), the ground guides (the viewer's).
using System;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Tutorial
{
    /// <summary>One look at the tutorial's card: immutable once published, so a thread may hand it to another.</summary>
    public sealed class TutorialView
    {
        /// <summary>'yard' or 'battle'.</summary>
        public string Part;
        /// <summary>Counts up with every change of the card (a step, its tick, a mistake, the finish), so a reader redraws only on a new one.</summary>
        public int Serial;
        /// <summary>The step's place (0-based) among Count, Count at the finish.</summary>
        public int Index, Count;
        public string Key;
        public bool Done, Finished, Finale;
        public string Title, ZhTitle, Touch, ZhTouch, Mouse, ZhMouse;
        /// <summary>This step is begun again because a man went down (or the battle was lost).</summary>
        public bool Fell;
        /// <summary>The battle's mistake held (its key), or null; and its words.</summary>
        public string Mistake, MistakeTitle, MistakeZhTitle, MistakeText, MistakeZhText;
        /// <summary>The ground guide the held mistake draws ('range' or 'flank'), else null; set with the four below while a mistake is held, all null/0 otherwise.</summary>
        public string Guide;
        /// <summary>The matchlock's effective range in m (BattleWatch.Range); 0 with no mistake held.</summary>
        public double GuideRange;
        /// <summary>[x, z] in the sim's axes: his gunners' middle, the standing spearmen's middle (null where none is left), and the way the spearmen face (a unit [x, z]).</summary>
        public double[] GuideShotCentre, GuideEnemyCentre, GuideEnemyFacing;

        /// <summary>The step's title in 'zh' or English (a Chinese word missing is the English).</summary>
        public string TitleIn(string lang) => lang == "zh" && !string.IsNullOrEmpty(ZhTitle) ? ZhTitle : Title;

        /// <summary>The step's instruction in the language and the hand asked for (touch: a finger; else a mouse and keys).</summary>
        public string BodyIn(string lang, bool touch)
        {
            bool zh = lang == "zh";
            if (touch) return zh && !string.IsNullOrEmpty(ZhTouch) ? ZhTouch : Touch;
            return zh && !string.IsNullOrEmpty(ZhMouse) ? ZhMouse : Mouse;
        }

        public string MistakeTitleIn(string lang) => lang == "zh" && !string.IsNullOrEmpty(MistakeZhTitle) ? MistakeZhTitle : MistakeTitle;

        public string MistakeTextIn(string lang) => lang == "zh" && !string.IsNullOrEmpty(MistakeZhText) ? MistakeZhText : MistakeText;
    }

    /// <summary>One part's run, fed from its bout each tick.</summary>
    public sealed class TutorialGuide
    {
        public const string Yard = "yard", Basics = "basics", Arms = "arms", Battle = "battle";

        private readonly string _part;
        private readonly string _lesson;
        private readonly System.Collections.Generic.IReadOnlyList<TutorialStep> _steps;
        private readonly TutorialRun _yard;
        private readonly YardStage _stage;
        private readonly BattleRun _battle;
        private readonly BattleWatch _watch;
        private double _doneFor;
        private int _serial;
        private TutorialView _view;

        private readonly World _world;
        private readonly AiData _ai;
        private double? _startSerial;
        private readonly int _generalId = -1;
        private string _restartKey;
        private Punch _lastPunch;
        private string _lastZone;
        private double _lastAskAt = double.NegativeInfinity;

        /// <summary>s between two asks for the same blow that make the second a combination (fightui/logic.js FIGHT_UI.againWithin).</summary>
        public const double ComboWithin = 0.7;

        /// <summary>
        /// The yard's guide: the run over `world`'s trainee and partner, `orders` the player's (the lock is read from them). The yard is laid out as
        /// placeYard lays it, the first step staged; `resumeAt` (a step's key; null: the first) a yard begun again after a death.
        /// </summary>
        /// <param name="lesson">"basics" or "arms": the yard's half taught; else the whole of it.</param>
        public TutorialGuide(Tables t, World world, ControlOrders orders, string resumeAt = null, string lesson = Yard)
        {
            _part = Yard;
            _lesson = lesson == Basics || lesson == Arms ? lesson : Yard;
            _steps = TutorialSteps.Of(_lesson);
            _world = world;
            _yard = new TutorialRun(_steps);
            _stage = new YardStage(t, world, orders, _yard);
            if (resumeAt != null) _yard.RestartAt(resumeAt);
            _stage.Place();
            // (The knight's steps are staged by the run's beginning them; any other is staged by the placing.)
            if (_yard.Step != null && TutorialSteps.IndexOf(TutorialSteps.All, _yard.Step.Key) >= TutorialSteps.IndexOf(TutorialSteps.All, TutorialSpec.RestartFrom)) Begin();
            Refresh();
        }

        /// <summary>
        /// The battle's guide: the run over `world`, `generalId` the player's general (-1 with none); `resumeAt` (a step's key; null: the first) a part
        /// begun again after a defeat or a restart. The battle is staged as battletutorial's main.js does: hold fire on and his men holding, the spearmen's leader
        /// holding their line; the step's `stage` ('line': his gunners drawn up; 'enemyAdvance': the same, and the spearmen sent on) as it begins.
        /// </summary>
        public TutorialGuide(AiData ai, World world, int generalId, string resumeAt = null)
        {
            _part = _lesson = Battle;
            _world = world;
            _generalId = generalId;
            _ai = ai;
            _battle = new BattleRun();
            _watch = new BattleWatch(ai, world, generalId);
            PlaceBattle();
            if (resumeAt != null) _battle.RestartAt(resumeAt);
            BeginBattle();
            Refresh();
        }

        /// <summary>
        /// The step to begin the part again at, when the player has died (the yard: a man out, so the yard starts again at the knight's first step,
        /// else at the step he was on; the battle: his general or his guns gone, at the step's restartFrom); null while the part goes on. The host
        /// makes the bout again and a new guide resumes there.
        /// </summary>
        public string RestartKey => _restartKey;

        /// <summary>
        /// Where a restart the player asks for (the HUD's) begins the part again: the battle's step it is on, or the step its defeat starts from; the yard's step it is on, or the
        /// knight's first (this port's: the web's yard began at its first step); null for a finished run. The steps done are kept, and this step's staging is done again.
        /// </summary>
        public string RestartFor => _part == Battle ? !_battle.Finished && _battle.Step != null ? BattleSteps.RestartStepFor(_battle.Step.Key) : null
            : !_yard.Finished && _yard.Step != null ? AgainAt(_yard.Step.Key) : null;

        // (a step of the yard begun again: itself, or the first of the knight's)
        private static string AgainAt(string key) =>
            TutorialSteps.IndexOf(TutorialSteps.All, key) >= TutorialSteps.IndexOf(TutorialSteps.All, TutorialSpec.RestartFrom) ? TutorialSpec.RestartFrom : key;

        /// <summary>The part was begun again because a man of the yard went down, or the general or his guns were lost: the card says so while this step lasts.</summary>
        public void SayFell()
        {
            _fellAt = Index;
            _view = null;
            Refresh();
        }

        private int _fellAt = -1;
        private int Index => _part == Yard ? _yard.Index : _battle.Index;

        /// <summary>Called with a man's fighter id each time the yard makes him over (armour put on, the knight swapped in, the bow handed over: main.js rebuildFighterView). The battle has none.</summary>
        public Action<int> Rebuilt
        {
            get => _stage?.Rebuilt;
            set { if (_stage != null) _stage.Rebuilt = value; }
        }

        /// <summary>The sim's hooks for the bout's steps (the yard's partner and his swings); null for the battle.</summary>
        public SimHooks Hooks() => _part == Yard ? _stage.Hooks() : null;

        /// <summary>What the controls report: the camera turned by `rad` (the look step's).</summary>
        public void Looked(double rad)
        {
            if (_part == Yard) _yard.Signal("look", rad);
        }

        /// <summary>
        /// A blow asked for (move, zone, at the world's `time`): asked again for the same place within ComboWithin s, a combination (kit.js throwMove signals
        /// 'combo' on `again`, the same place pressed twice quickly). The move need not match: the second press picks the next move after the first (FightUi.Target's
        /// `again`, "the cut, then the next one after it"), so asking the same move twice never came from a click and the step could not be passed (the walk of 12-20).
        /// </summary>
        public void Asked(string move, string zone, double time)
        {
            if (_part != Yard) return;
            if (zone == _lastZone && time - _lastAskAt < ComboWithin) _yard.Signal("combo");
            _lastZone = zone; _lastAskAt = time;
        }

        /// <summary>A press held (the shove).</summary>
        public void Held()
        {
            if (_part == Yard) _yard.Signal("hold");
        }

        /// <summary>The step as it begins (tutorial.js begin(step)): the yard staged for it, 'step:key' then the step's own.</summary>
        private void Begin()
        {
            if (_part == Battle) { BeginBattle(); return; }
            TutorialStep step = _yard.Step;
            if (_yard.Finished) _stage.Stage("finished");
            else if (step != null)
            {
                _stage.Stage("step:" + step.Key);
                if (step.Stage != null) _stage.Stage(step.Stage);
            }
        }

        // ---- the battle's staging (main.js placeBattle, battleLineUp, battleStage) ---------------------------------------------------

        private Fighter General => _world.Commanders != null && _world.Commanders.TryGetValue("red", out double? id) && id != null && id.Value >= 0 && id.Value < _world.Fighters.Count ? _world.Fighters[(int)id.Value] : null;

        private Fighter FoeLeader => _world.Commanders != null && _world.Commanders.TryGetValue("blue", out double? id) && id != null && id.Value >= 0 && id.Value < _world.Fighters.Count ? _world.Fighters[(int)id.Value] : null;

        /// <summary>The way from his gunners to the spearmen ([x, z], a unit): their middle from his men's.</summary>
        private double[] TowardFoe()
        {
            double[] from = _watch.ShotCentre(), to = _watch.EnemyCentre();
            if (from == null || to == null) return new double[] { 1, 0 };
            double length = Js.Or(JsMath.Hypot(to[0] - from[0], to[1] - from[1]), 1);
            return new[] { (to[0] - from[0]) / length, (to[1] - from[1]) / length };
        }

        /// <summary>A world just made: hold fire on, his men holding where they stand, the spearmen's leader holding their line.</summary>
        private void PlaceBattle()
        {
            // (The lesson's enemy does what the lesson has him do, step by step: no general's judgement of his own beside it.)
            _world.NoFieldGenerals = true;
            Fighter general = General;
            if (general == null) return;
            CommandFns.GiveFireOrder(_ai, _world, general, true);
            _startSerial = CommandFns.GiveOrder(_ai, _world, general, "hold")?.Serial;
            Fighter leader = FoeLeader;
            if (leader != null) CommandFns.GiveOrder(_ai, _world, leader, "line", new double[] { -1, 0 });
            _watch.Skip();
        }

        /// <summary>
        /// His gunners drawn up in a line facing the spearmen, only where he never drew them up himself (a world just made, or the steps before
        /// skipped); in a world just made each man is stood in his place at once, with no waiting while they walk.
        /// </summary>
        private void LineUp()
        {
            Fighter general = General;
            if (general == null) return;
            bool fresh = _world.Time < 0.5;
            Command standing = BattleTutorialFns.NewestOrder(_world, "red");
            if (!fresh && standing?.Serial != _startSerial) return;
            Command command = CommandFns.GiveOrder(_ai, _world, general, "line", TowardFoe());
            if (command?.Places == null || !fresh) return;
            foreach (System.Collections.Generic.KeyValuePair<string, double[]> entry in command.Places) // js-for-of
            {
                int id = (int)Js.ToNumber(entry.Key);
                if (id >= 0 && id < _world.Fighters.Count) Fighters.PlaceFighter(_world.Fighters[id], entry.Value[0], entry.Value[1]);
            }
        }

        /// <summary>The battle's step as it begins (main.js battleStage): its `stage`, then 'step:key'.</summary>
        private void BeginBattle()
        {
            BattleStep step = _battle.Step;
            if (step == null) return;
            Fighter general = General;
            if (step.Stage == "line") LineUp();
            else if (step.Stage == "enemyAdvance")
            {
                LineUp();
                if (general != null && !CommandFns.HoldingFire(_world, "red")) CommandFns.GiveFireOrder(_ai, _world, general, true);
                // The spearmen come on: their leader's line told to advance (it becomes their charge near the guns).
                Fighter leader = FoeLeader;
                if (leader != null) CommandFns.GiveOrder(_ai, _world, leader, "advance", new double[] { -1, 0 });
                _watch.Skip();
            }
            // (The fire step skipped: the guns let go for the charge, as opening fire would have.)
            if (step.Key == "charge" && general != null && CommandFns.HoldingFire(_world, "red")) CommandFns.GiveFireOrder(_ai, _world, general, false);
        }

        /// <summary>kit.js update: a blow of the trainee's begun (a strike, by whatever asked for it) is the strike step's signal.</summary>
        private void SeeStrike()
        {
            Fighter trainee = _stage.Trainee();
            Punch punch = trainee?.Punch;
            if (punch != null && !ReferenceEquals(punch, _lastPunch) && punch.Spec?.Kind == "strike") _yard.Signal("strike", punch.TypeValue);
            _lastPunch = punch;
        }

        /// <summary>The part taught, as its entry names it: "yard", "basics", "arms" or "battle".</summary>
        public string Part => _lesson;

        /// <summary>The card as it is now.</summary>
        public TutorialView View => _view;

        private int Count => _part == Yard ? _steps.Count : BattleSteps.All.Count;

        /// <summary>The bout moved on by `dt` s: what the world shows is read, a done step shown its tick, then the next.</summary>
        public void Update(double dt)
        {
            bool done;
            if (_restartKey != null) return;
            if (_part == Yard)
            {
                if (_yard.Finished) return;
                // (A man out in the yard, between steps: the yard begins again.)
                if (_stage.Restart) { Died(); return; }
                SeeStrike();
                _yard.Observe(_stage.Observe(), dt);
                if (_stage.Restart) { Died(); return; }
                done = _yard.Done;
            }
            else
            {
                if (_battle.Finished) return;
                BattleSeen seen = _watch.See();
                // Beaten (his general down or fled, or his guns gone): the part begun again at the step it starts from (observeBattle).
                if (_generalId >= 0 && (seen.GeneralOut || seen.ShotLeft == 0))
                {
                    _restartKey = BattleSteps.RestartStepFor(_battle.Step?.Key);
                    return;
                }
                _battle.Observe(seen, dt);
                done = _battle.Done;
            }
            if (done)
            {
                _doneFor += dt;
                if (_doneFor >= TutorialSpec.DoneSeconds) Advance();
            }
            Refresh();
        }

        /// <summary>The step passed over, done or not (the card's Skip, and its Next once done).</summary>
        public void Skip()
        {
            Advance();
            Refresh();
        }

        /// <summary>The battle's mistake read and put away: the part goes on.</summary>
        public void Dismiss()
        {
            if (_part != Battle || _battle.Mistake == null) return;
            _battle.ClearMistake();
            _watch.Skip();
            Refresh();
        }

        /// <summary>
        /// The battle's mistake read and the step tried again (tutorial.js retry, main.js retryBattleMistake): as Dismiss, and the fire held again after
        /// an early volley; a late one begins the part again at the fire step (the host makes the bout anew, <see cref="RestartKey"/>).
        /// </summary>
        public void Retry()
        {
            if (_part != Battle || _battle.Mistake == null) return;
            string kind = _battle.Mistake;
            Dismiss();
            if (kind == "earlyFire")
            {
                Fighter general = General;
                if (general != null) CommandFns.GiveFireOrder(_ai, _world, general, true);
            }
            else if (kind == "lateFire") _restartKey = BattleTutorialSpec.RestartFrom;
        }

        private void Died() => _restartKey = _yard.Step != null ? AgainAt(_yard.Step.Key) : null;

        private void Advance()
        {
            _doneFor = 0;
            if (_part == Yard)
            {
                _yard.Next();
                Begin();
            }
            else
            {
                _battle.Next();
                BeginBattle();
                _watch.Skip();
            }
        }

        private void Refresh()
        {
            var view = new TutorialView { Fell = Index == _fellAt, Part = _lesson, Count = Count };
            if (_part == Yard)
            {
                view.Index = _yard.Finished ? Count : _yard.Index;
                view.Finished = _yard.Finished;
                view.Done = _yard.Done;
                TutorialStep step = _yard.Step;
                if (step != null)
                {
                    view.Key = step.Key; view.Finale = step.Finale;
                    view.Title = step.Title; view.ZhTitle = step.ZhTitle; view.Touch = step.Touch; view.ZhTouch = step.ZhTouch; view.Mouse = step.Mouse; view.ZhMouse = step.ZhMouse;
                }
            }
            else
            {
                view.Index = _battle.Finished ? Count : _battle.Index;
                view.Finished = _battle.Finished;
                view.Done = _battle.Done;
                BattleStep step = _battle.Step;
                if (step != null)
                {
                    view.Key = step.Key; view.Finale = step.Finale;
                    view.Title = step.Title; view.ZhTitle = step.ZhTitle; view.Touch = step.Touch; view.ZhTouch = step.ZhTouch; view.Mouse = step.Mouse; view.ZhMouse = step.ZhMouse;
                }
                string mistake = _battle.Mistake;
                if (mistake != null && BattleSteps.Mistakes.TryGetValue(mistake, out BattleMistake words))
                {
                    view.Mistake = mistake;
                    view.MistakeTitle = words.Title; view.MistakeZhTitle = words.ZhTitle; view.MistakeText = words.Text; view.MistakeZhText = words.ZhText;
                    // (The guides' data, from the watch's own reads: the same men and facing its judging uses.)
                    view.Guide = words.Guide;
                    view.GuideRange = _watch.Range;
                    view.GuideShotCentre = _watch.ShotCentre();
                    view.GuideEnemyCentre = _watch.EnemyCentre();
                    view.GuideEnemyFacing = _watch.EnemyFacing();
                }
            }
            // (a card the same as the last keeps it and its serial, so a reader does not redraw each tick)
            if (_view != null && _view.Index == view.Index && _view.Finished == view.Finished && _view.Done == view.Done && _view.Mistake == view.Mistake) return;
            view.Serial = ++_serial;
            _view = view;
        }
    }

    /// <summary>
    /// The seam between the sim's thread and the player's UI, one on the host's data (the sim runs on a worker, Viewer/Frames/CSharpSim): the bout's guide publishes its
    /// card here, the card's controls leave their presses here. Until the viewer's wire carries a tutorial packet, this is how a screen reads it.
    /// </summary>
    public sealed class TutorialLink
    {
        private TutorialView _current;
        private int _skips, _dismisses, _retries;

        /// <summary>The card now, or null (no tutorial bout).</summary>
        public TutorialView Current => System.Threading.Volatile.Read(ref _current);

        public void Publish(TutorialView view) => System.Threading.Volatile.Write(ref _current, view);

        /// <summary>The player's Skip press (Next once the step is done).</summary>
        public void RequestSkip() => System.Threading.Interlocked.Increment(ref _skips);

        /// <summary>The player's put-away of a battle mistake.</summary>
        public void RequestDismiss() => System.Threading.Interlocked.Increment(ref _dismisses);

        /// <summary>The player's Try again after a battle mistake.</summary>
        public void RequestRetry() => System.Threading.Interlocked.Increment(ref _retries);

        /// <summary>Retries left since the last call (the sim's thread takes them).</summary>
        public int TakeRetries() => System.Threading.Interlocked.Exchange(ref _retries, 0);

        /// <summary>Presses left since the last call (the sim's thread takes them).</summary>
        public void Take(out int skips, out int dismisses)
        {
            skips = System.Threading.Interlocked.Exchange(ref _skips, 0);
            dismisses = System.Threading.Interlocked.Exchange(ref _dismisses, 0);
        }
    }
}
