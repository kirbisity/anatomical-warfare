// What the player sees of the tutorial (slice S10, D61): the run's current step as plain data. A TutorialGuide drives one part's run (the yard's
// TutorialRun over a YardStage's Observe, the battle's BattleRun over a BattleWatch's See) beside the bout, a step done is shown its tick for
// TutorialSpec.DoneSeconds and the next called up, and what a card shows is read from it as a TutorialView (the step's words in both languages and
// both hands, the progress, the finish, the battle's mistake). The card itself is the player's (Player/Tutorial). Skip and Dismiss are the
// player's two controls. Not here: the yard's staging of steps (the bow laid, the armour's frame, the knight: YardStage.Stage) and Edric's swings
// (its hooks), the controls' signals (look, strike, combo, hold: the pad's, so those steps are passed with Skip), the ground guides (the viewer's).
using System;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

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
        /// <summary>The battle's mistake held (its key), or null; and its words.</summary>
        public string Mistake, MistakeTitle, MistakeZhTitle, MistakeText, MistakeZhText;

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
        public const string Yard = "yard", Battle = "battle";

        private readonly string _part;
        private readonly TutorialRun _yard;
        private readonly YardStage _stage;
        private readonly BattleRun _battle;
        private readonly BattleWatch _watch;
        private double _doneFor;
        private int _serial;
        private TutorialView _view;

        /// <summary>The yard's guide: the run over `world`'s trainee and partner, `orders` the player's (the lock is read from them).</summary>
        public TutorialGuide(Tables t, World world, ControlOrders orders)
        {
            _part = Yard;
            _yard = new TutorialRun();
            _stage = new YardStage(t, world, orders, _yard);
            Refresh();
        }

        /// <summary>The battle's guide: the run over `world`, `generalId` the player's general (-1 with none).</summary>
        public TutorialGuide(AiData ai, World world, int generalId)
        {
            _part = Battle;
            _battle = new BattleRun();
            _watch = new BattleWatch(ai, world, generalId);
            Refresh();
        }

        public string Part => _part;

        /// <summary>The card as it is now.</summary>
        public TutorialView View => _view;

        private int Count => _part == Yard ? TutorialSteps.All.Count : BattleSteps.All.Count;

        /// <summary>The bout moved on by `dt` s: what the world shows is read, a done step shown its tick, then the next.</summary>
        public void Update(double dt)
        {
            bool done;
            if (_part == Yard)
            {
                if (_yard.Finished) return;
                _yard.Observe(_stage.Observe(), dt);
                done = _yard.Done;
            }
            else
            {
                if (_battle.Finished) return;
                _battle.Observe(_watch.See(), dt);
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

        private void Advance()
        {
            _doneFor = 0;
            if (_part == Yard) _yard.Next();
            else
            {
                _battle.Next();
                _watch.Skip();
            }
        }

        private void Refresh()
        {
            var view = new TutorialView { Part = _part, Count = Count };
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
        private int _skips, _dismisses;

        /// <summary>The card now, or null (no tutorial bout).</summary>
        public TutorialView Current => System.Threading.Volatile.Read(ref _current);

        public void Publish(TutorialView view) => System.Threading.Volatile.Write(ref _current, view);

        /// <summary>The player's Skip press (Next once the step is done).</summary>
        public void RequestSkip() => System.Threading.Interlocked.Increment(ref _skips);

        /// <summary>The player's put-away of a battle mistake.</summary>
        public void RequestDismiss() => System.Threading.Interlocked.Increment(ref _dismisses);

        /// <summary>Presses left since the last call (the sim's thread takes them).</summary>
        public void Take(out int skips, out int dismisses)
        {
            skips = System.Threading.Interlocked.Exchange(ref _skips, 0);
            dismisses = System.Threading.Interlocked.Exchange(ref _dismisses, 0);
        }
    }
}
