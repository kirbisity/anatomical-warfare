using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Menu.UI;
using Hacs.Player.Tutorial;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The tutorial walked by the inputs each step asks for (-hacsWalk tutorial): the keys and the clicks go into the live watch's own keys, as the keyboard
    /// and the mouse put them (LiveKeyboard, LiveMouse: a click on the man is a <c>click-zone-side</c> key, the touch's hold a <c>shove</c> key); the view is
    /// turned as the mouse's drag turns it (the follow camera's Look). Each step is played until the card says it is done (it then moves on by itself), or
    /// for its time; a step not done in its time is written as FAIL and skipped by the card's Skip. The finish card's Again, Next and Back to menu, and the
    /// battle part's mistake and Try again, are pressed on the way.
    /// </summary>
    public sealed partial class PlayerProof
    {
        // ---- the bot's hands: the keys to hold, the taps to make, fed to the live watch each frame ----

        private readonly HashSet<string> _hold = new HashSet<string>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly Queue<string> _taps = new Queue<string>();
        private readonly Queue<(string key, double seconds)> _presses = new Queue<(string, double)>();
        // (the guard's T is held a beat: pressed and let go in one instant, the guard is set and cleared before a step reads it, so no deflect)
        private readonly Dictionary<string, double> _beat = new Dictionary<string, double>();
        private const double GuardBeat = 0.25;
        private Action<LiveKeys, double> _keyboard;

        private void BotPoll(LiveKeys keys, double now)
        {
            foreach (string k in new List<string>(_held)) if (!_hold.Contains(k) && !_beat.ContainsKey(k)) { keys.Release(k, now); _held.Remove(k); }
            foreach (string k in _hold) if (_held.Add(k)) keys.Press(k, now);
            foreach (string k in new List<string>(_beat.Keys)) if (now >= _beat[k]) { _beat.Remove(k); if (!_hold.Contains(k)) { keys.Release(k, now); _held.Remove(k); } }
            while (_presses.Count > 0)
            {
                (string k, double seconds) = _presses.Dequeue();
                if (_held.Add(k)) keys.Press(k, now);
                _beat[k] = now + seconds;
            }
            while (_taps.Count > 0)
            {
                string k = _taps.Dequeue();
                if (k == "t") { if (_held.Add(k)) keys.Press(k, now); _beat[k] = now + GuardBeat; continue; }
                keys.Press(k, now);
                keys.Release(k, now);
            }
        }

        private void Tap(string key) => _taps.Enqueue(key);

        /// <summary>A press of <paramref name="key"/> held <paramref name="seconds"/> (the guard's T held through the deflect's window).</summary>
        private void Press(string key, double seconds) => _presses.Enqueue((key, seconds));

        private void Let() { _hold.Clear(); }

        private static LiveWatch Watch => LiveGameFlow.Running?.Watch;

        private static TutorialView Card => CSharpSim.Data?.Tutorial?.Current;

        private static LivePlayer Me => Watch?.Shown?.Player;

        private static Vector3 MeAt => Me == null ? Vector3.zero : new Vector3((float)Me.MeX, 0f, (float)Hacs.Viewer.SimDrawn.Z(Me.MeZ));

        /// <summary>The other man nearest him (Unity's axes, on the floor), by the frame drawn; NaN with none.</summary>
        private static Vector3 Other(out int index)
        {
            index = -1;
            LiveWatch w = Watch;
            FrameBuffer frame = w?.Viewer?.Drawn;
            if (frame == null || Me == null) return new Vector3(float.NaN, 0, float.NaN);
            Vector3 me = MeAt, best = new Vector3(float.NaN, 0, float.NaN);
            float near = float.MaxValue;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (i == Me.Fighter) continue;
                Vector3 p = frame.Particle(i, 8);
                p.y = 0;
                float d = (p - me).magnitude;
                if (d < near) { near = d; best = p; index = i; }
            }
            return best;
        }

        private static Vector3 Other() => Other(out _);

        private static float Distance(Vector3 to) => float.IsNaN(to.x) ? float.MaxValue : (to - MeAt).magnitude;

        /// <summary>The walking keys that take him toward <paramref name="goal"/> the way the camera looks (W A S D are the camera's), Shift to run; none once within <paramref name="stop"/>.</summary>
        private void Steer(Vector3 goal, float stop, bool run = false)
        {
            foreach (string k in new[] { "w", "a", "s", "d", "shift" }) _hold.Remove(k);
            LiveWatch w = Watch;
            if (w == null || Me == null || float.IsNaN(goal.x)) return;
            Vector3 to = goal - MeAt;
            to.y = 0;
            if (to.magnitude < stop) return;
            Vector3 f = w.Pad.Target - w.Pad.Eye;
            f.y = 0;
            if (f.sqrMagnitude < 1e-6f) f = Vector3.forward;
            f.Normalize();
            var r = new Vector3(f.z, 0, -f.x);
            to.Normalize();
            float ahead = Vector3.Dot(to, f), side = Vector3.Dot(to, r);
            if (ahead > 0.38f) _hold.Add("w");
            if (ahead < -0.38f) _hold.Add("s");
            if (side > 0.38f) _hold.Add("d");
            if (side < -0.38f) _hold.Add("a");
            if (run) _hold.Add("shift");
        }

        private Vector3 _tipWas = new Vector3(float.NaN, 0, 0);
        private double _tipAt;
        private float _tipFastest;

        /// <summary>
        /// How fast the other man's blade tip moves (m/s), by the frames drawn: his blow coming. The bot has no sight of the sim's world (the worker owns it),
        /// so it reads the blow as a hand watching him would, by the steel's speed.
        /// </summary>
        private float FoeTipSpeed()
        {
            Other(out int foe);
            FrameBuffer frame = Watch?.Viewer?.Drawn;
            double now = Time.realtimeSinceStartupAsDouble;
            if (foe < 0 || frame == null) return 0;
            var tip = new Vector3(frame.Main[foe * 6 + 3], frame.Main[foe * 6 + 4], frame.Main[foe * 6 + 5]);
            float speed = 0;
            if (!float.IsNaN(_tipWas.x) && now - _tipAt > 1e-3 && now - _tipAt < 0.2) speed = (tip - _tipWas).magnitude / (float)(now - _tipAt);
            if (tip != _tipWas) { _tipWas = tip; _tipAt = now; }
            _tipFastest = Mathf.Max(_tipFastest, speed);
            return speed;
        }

        /// <summary>His tip past this (m/s): a blow on its way (a sword's tip at rest or in his footwork moves a few m/s, in a cut 10 or more).</summary>
        private const float BlowTipSpeed = 7f;

        private static Vector3 Js(double[] xz) => new Vector3((float)xz[0], 0f, (float)Hacs.Viewer.SimDrawn.Z(xz[1]));

        // ---- the walk ----

        private IEnumerator WalkTutorial()
        {
            yield return Step("Battle Mode's tutorial card: the yard part, Start", TutorialStart("part-yard"), "01-yard-start");
            _keyboard = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = BotPoll;
            try
            {
                yield return YardLesson(NewcomerPath.Basics, "02-basics-");
                yield return Step("the basics' finish card", Until(() => Card != null && Card.Finished && Named("finish-again") != null, 20, "the finish card"), "03-basics-finish");
                yield return Step("finish card's Again: the basics from their first step", TutorialAgain(), "04-basics-again");
                yield return Step("Skip through the basics to their finish", SkipAll(), "05-basics-skipped");
                yield return Step("finish card's Next: the battle part", TutorialNext(), "06-battle-start");
                for (int i = 0; i < BattleSteps.All.Count; i++)
                {
                    string key = BattleSteps.All[i].Key;
                    yield return Step("battle " + (i + 1) + " " + key, BattleStepOf(i, key), "07-battle-" + (i + 1) + "-" + key);
                    yield return AfterBattleStep(i);
                }
                yield return Step("battle's finish card", Until(() => Card != null && Card.Finished && Named("finish-back") != null, 20, "the finish card"), "08-battle-finish");
                yield return Step("battle finish card's Again: the battle part afresh", TutorialAgain(), "09-battle-again");
                yield return Step("Skip tutorial: back to the menu", SkipTutorial(), "10-menu");
                yield return Step("the second lesson, Start", TutorialStart("part-arms"), "11-arms-start");
                yield return YardLesson(NewcomerPath.Arms, "12-arms-");
                yield return Step("the second lesson's finish card", Until(() => Card != null && Card.Finished && Named("finish-back") != null, 20, "the finish card"), "13-arms-finish");
            }
            finally
            {
                Let();
                LiveWatch.KeyboardPoll = _keyboard;
            }
        }

        private IEnumerator YardLesson(string lesson, string still)
        {
            System.Collections.Generic.IReadOnlyList<TutorialStep> steps = TutorialSteps.Of(lesson);
            for (int i = 0; i < steps.Count; i++)
            {
                string key = steps[i].Key;
                yield return Step(lesson + " " + (i + 1) + " " + key, YardStep(i, key), still + (i + 1).ToString("00", CultureInfo.InvariantCulture) + "-" + key);
                yield return AfterYardStep(i);
            }
        }

        private IEnumerator TutorialStart(string part)
        {
            yield return OpenLevels();
            yield return PressNamed(part, MenuRoot);
            yield return PressNamed("start", MenuRoot.Q("tutorial") ?? MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the tutorial begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            yield return Until(() => Card != null && Me != null, 30, "the tutorial's card and the man played");
            Note(session.Request?.Title + "; card " + Card.Part + " " + (Card.Index + 1) + "/" + Card.Count + " " + Card.Key);
            yield return new WaitForSecondsRealtime(1.5f);
        }

        /// <summary>The step's card is up (the run on the step at <paramref name="index"/>), else a note of where it is.</summary>
        private IEnumerator OnStep(int index, string key, float wait = 15f)
        {
            yield return Until(() => Card != null && !Card.Finished && (Card.Index >= index), wait, "the card at step " + (index + 1));
            if (Card.Index != index || Card.Key != key) Note("the card is at " + (Card.Index + 1) + " " + Card.Key);
        }

        private bool Passed(int index) => Card != null && (Card.Finished || Card.Index > index || Card.Index == index && Card.Done);

        /// <summary>Plays the step's goal with <paramref name="act"/> each frame until it is done or <paramref name="seconds"/> pass; FAIL then.</summary>
        private IEnumerator Play(int index, float seconds, Func<double, bool> act)
        {
            double began = Time.realtimeSinceStartupAsDouble;
            while (!Passed(index))
            {
                double t = Time.realtimeSinceStartupAsDouble - began;
                if (t > seconds) { Let(); Fail("not done in " + seconds + " s (card " + (Card != null ? Card.Index + 1 + " " + Card.Key + (Card.Done ? " done" : "") : "none") + ", action '" + Me?.Action + "')"); }
                if (act(t)) { }
                yield return null;
            }
            Let();
            Note("done");
        }

        private double _nextTap;

        /// <summary>A tap of <paramref name="key"/> every <paramref name="every"/> s of the step's time.</summary>
        /// <summary>At a sword's length from the other man: in from beyond 2.6 m, back (S held) from inside 1.6 m, where his grips come rather than his blows.</summary>
        private void Spaced()
        {
            Vector3 o = Other();
            if (float.IsNaN(o.x)) return;
            if (Distance(o) < 1.6f) { foreach (string k in new[] { "w", "a", "d", "shift" }) _hold.Remove(k); _hold.Add("s"); return; }
            _hold.Remove("s");
            Steer(o, 2.6f);
        }

        private void Every(double t, double every, string key)
        {
            if (t < _nextTap) return;
            _nextTap = t + every;
            Tap(key);
        }

        private IEnumerator YardStep(int index, string key)
        {
            yield return OnStep(index, key);
            _nextTap = 0;
            int phase = 0;
            double phaseAt = 0;
            bool Locked() => Me != null && Me.Is(LivePlayer.Locked);
            switch (key)
            {
                case "look":
                    yield return Play(index, 20, t => { Watch.Pad.Follow.Look(0.05, 0, Watch.Now); return true; });
                    break;
                case "move":
                    yield return Play(index, 30, t => { Steer(Other(), 1.6f); return true; });
                    break;
                case "lock":
                    yield return Play(index, 15, t => { Every(t, 2.0, "tab"); return true; });
                    break;
                case "strike":
                {
                    string[] cuts = { "click-head-l", "click-body-r", "click-legs-l", "click-body-l", "click-head-r" };
                    int n = 0;
                    yield return Play(index, 30, t => { Steer(Other(), 1.5f); if (t >= _nextTap) { _nextTap = t + 1.3; Tap(cuts[n++ % cuts.Length]); } return true; });
                    break;
                }
                case "combo":
                    yield return Play(index, 30, t => { Steer(Other(), 1.5f); if (t >= _nextTap) { _nextTap = t + 1.6; Tap("click-body-l"); phaseAt = t; phase = 1; } else if (phase == 1 && t - phaseAt > 0.2) { Tap("click-body-l"); phase = 0; } return true; });
                    break;
                case "shove":
                    // (the mouse's press-and-hold, which the card asks for: the touch's hold sends this key; see the walk's note on the mouse)
                    yield return Play(index, 20, t => { Steer(Other(), 1.3f); Every(t, 1.2, "shove"); return true; });
                    break;
                case "guard":
                    yield return Play(index, 20, t => { _hold.Add("t"); return true; });
                    break;
                case "evade":
                    yield return Play(index, 60, t =>
                    {
                        // first the step out as his blows come (a tap of E now and then near him), then a run at him from a few strides off and E
                        if (t < 20) { Steer(Other(), 1.8f); Every(t, 0.45, "e"); return true; }
                        double c = (t - 20) % 8;
                        Vector3 o = Other();
                        if (c < 3.5) { Vector3 away = MeAt + (MeAt - o).normalized * 5f; Steer(away, 0.5f); }
                        else { Steer(o, 0.3f, run: true); if (Distance(o) < 2.6f) Every(t, 0.3, "e"); }
                        return true;
                    });
                    break;
                case "pickUp":
                    yield return Play(index, 30, t =>
                    {
                        if (!string.IsNullOrEmpty(Me?.Action)) { Let(); Every(t, 0.6, "f"); return true; }
                        Vector3 sword = Loose();
                        Steer(float.IsNaN(sword.x) ? MeAt : sword, 0.4f);
                        return true;
                    });
                    break;
                case "unlock":
                    yield return Play(index, 15, t => { if (Locked()) Every(t, 2.0, "tab"); return true; });
                    break;
                case "jumpRun":
                    yield return Play(index, 30, t =>
                    {
                        // (round the yard's middle, 5 m out, a quarter turn ahead of him: running away from Edric ran him into the arena's wall)
                        // (as a hand does it: a few strides at a run, then stood and Space; in turns of 10 s. Space every 1.5 s all through the run
                        // landed no jump in three runs of six (why not read: the step's card does not say which half was missing))
                        double turn = t % 10;
                        if (turn < 4)
                        {
                            float a = Mathf.Atan2(MeAt.z, MeAt.x) + 0.8f;
                            Steer(new Vector3(Mathf.Cos(a) * 5f, 0f, Mathf.Sin(a) * 5f), 0.1f, run: true);
                        }
                        else
                        {
                            Steer(MeAt, 1f);
                            if (turn > 5) Every(t, 1.5, " ");
                        }
                        return true;
                    });
                    break;
                case "bow":
                    yield return Play(index, 30, t =>
                    {
                        if (!string.IsNullOrEmpty(Me?.Action) && Distance(Js(YardSpec.BowAt)) < 2.5f) { Let(); Every(t, 0.6, "f"); return true; }
                        Steer(Js(YardSpec.BowAt), 0.3f);
                        return true;
                    });
                    break;
                case "shoot":
                    yield return Play(index, 45, t => { if (!Locked()) Every(t, 1.5, "tab"); else Every(t, 1.4, "f"); return true; });
                    break;
                case "sidearm":
                    yield return Play(index, 15, t => { Every(t, 2.0, "."); return true; });
                    break;
                case "brawl":
                    yield return Play(index, 60, t =>
                    {
                        Vector3 o = Other();
                        Steer(o, 1.2f);
                        // (F only while the button says Wrestle, as a hand presses it once: with the blade let fall the button over it is Pick up, and F again put the blade
                        // back in his hand, so a blow landed with it was not the brawl's; the run went drop, pick up, drop till the step's time ran out)
                        if (Me != null && Me.Action == "wrestle") Every(t, 0.7, "f");
                        else Every(t, 0.6, t % 2 < 1 ? "click-body-l" : "click-head-r");
                        return true;
                    });
                    break;
                case "armour":
                    yield return Play(index, 40, t =>
                    {
                        if (!string.IsNullOrEmpty(Me?.Action) && Distance(Js(YardSpec.StandAt)) < 2.5f) { Let(); Every(t, 0.6, "f"); return true; }
                        Steer(Js(YardSpec.StandAt), 0.4f);
                        return true;
                    });
                    break;
                case "deflect":
                {
                    // (T pressed as his blow comes, read by his blade's speed, and held through the deflect's window (0.45 s for the katana); never again
                    // within the deflect's spam, 0.3 s, of the guard let down, or it comes up stale: config.js deflect)
                    double pressed = -10;
                    _tipFastest = 0;
                    yield return Play(index, 60, t =>
                    {
                        if (!Locked()) { Every(t, 1.5, "tab"); return true; }
                        Spaced();
                        if (FoeTipSpeed() > BlowTipSpeed && t - pressed > 0.45 + 0.35) { pressed = t; Press("t", 0.45); }
                        return true;
                    });
                    Note("his tip at most " + _tipFastest.ToString("F1", CultureInfo.InvariantCulture) + " m/s");
                    break;
                }
                case "bigDeflect":
                {
                    // (a late press: the guard up within the big share of the window before the blow lands (0.05-0.12 s). His blow is seen coming by his
                    // blade's speed; the press waits a delay after it, stepped from 0 to 0.25 s blow by blow, so one lands at the last moment)
                    double seen = -10, pressed = -10;
                    int n = 0;
                    double[] delays = { 0.0, 0.06, 0.12, 0.18, 0.24 };
                    _tipFastest = 0;
                    yield return Play(index, 90, t =>
                    {
                        if (!Locked()) { Every(t, 1.5, "tab"); return true; }
                        Spaced();
                        if (FoeTipSpeed() > BlowTipSpeed && t - seen > 0.8 && t - pressed > 0.3 + 0.35) seen = t;
                        if (seen > pressed && t - seen >= delays[n % delays.Length]) { pressed = t; n++; Press("t", 0.3); }
                        return true;
                    });
                    Note("his tip at most " + _tipFastest.ToString("F1", CultureInfo.InvariantCulture) + " m/s, " + n + " presses");
                    break;
                }
                case "execute":
                    yield return Play(index, 90, t =>
                    {
                        if (!Locked()) { Every(t, 1.5, "tab"); return true; }
                        Steer(Other(), 1.4f);
                        if (Me != null && Me.Action != null && Me.Action.Length > 0) Every(t, 0.3, "f");
                        else Every(t, 0.6, t % 2 < 1 ? "t" : "click-head-m");
                        return true;
                    });
                    break;
                default:
                    Fail("no driver for the step " + key);
                    break;
            }
        }

        private static Vector3 Loose()
        {
            var loose = Watch?.Shown?.Loose;
            if (loose == null) return new Vector3(float.NaN, 0, float.NaN);
            foreach (LooseWeapon w in loose) if (w.Dropped) return new Vector3(w.Arms[0], 0, w.Arms[2]);
            return new Vector3(float.NaN, 0, float.NaN);
        }

        private Button CardButton(string word)
        {
            TutorialOverlay overlay = TutorialOverlay.Running;
            if (overlay == null) return null;
            return Texted(HudWords.Of(LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString()), word), overlay.GetComponent<UIDocument>().rootVisualElement);
        }

        /// <summary>After a yard step: where it was not done, the card's Skip takes the run on (its failure is in the row already).</summary>
        private IEnumerator AfterYardStep(int index)
        {
            Let();
            if (Card == null || Card.Finished || Card.Index > index) yield break;
            if (Card.Index < index) yield break;   // (died and begun again earlier: the next step's wait reports it)
            Button skip = CardButton(Card.Done ? "next" : "skip");
            if (skip != null) Submit(skip);
            else CSharpSim.Data.Tutorial.RequestSkip();
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while (!(Card == null || Card.Finished || Card.Index > index) && Time.realtimeSinceStartupAsDouble < until) yield return null;
            if (Card != null && !Card.Finished && Card.Index <= index) Line("  the card did not move past step " + (index + 1) + " on Skip");
        }

        private IEnumerator TutorialAgain()
        {
            yield return PressNamed("finish-again");
            yield return Until(() => Card != null && !Card.Finished && Card.Index == 0, 30, "the part from its first step");
            Note("card " + Card.Part + " " + (Card.Index + 1) + "/" + Card.Count + " " + Card.Key);
            yield return new WaitForSecondsRealtime(1f);
        }

        private IEnumerator SkipAll()
        {
            int presses = 0;
            while (Card != null && !Card.Finished && presses < 40)
            {
                int at = Card.Index;
                // (either word: the card's Done and its button's word change a frame apart)
                Button skip = CardButton(Card.Done ? "next" : "skip") ?? CardButton(Card.Done ? "skip" : "next");
                Expect(skip != null, "no Skip on the card at step " + (at + 1));
                Submit(skip);
                presses++;
                yield return Until(() => Card == null || Card.Finished || Card.Index != at, 10, "Skip past step " + (at + 1));
            }
            Expect(Card != null && Card.Finished, "not at the finish after " + presses + " Skips");
            Note(presses + " Skips");
            yield return new WaitForSecondsRealtime(1f);
        }

        private IEnumerator TutorialNext()
        {
            yield return PressNamed("finish-next");
            GameSession session = GameSession.Current;
            yield return Until(() => Card != null && Card.Part == TutorialGuide.Battle && Me != null, 240, "the battle part's card");
            Note(session.Request?.Title + "; card " + (Card.Index + 1) + "/" + Card.Count + " " + Card.Key);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator SkipTutorial()
        {
            // (the corner's Skip tutorial, there while a part is on: the battle part has just begun again)
            yield return PressNamed("tutorial-skip-all");
            yield return Until(() => AtMenu(), 60, "the menu");
        }

        // ---- the battle part ----

        private static readonly List<int> RedFoot = new List<int>(), Blue = new List<int>();

        /// <summary>The nearest of the spearmen to any of his gunners (m), from the frame drawn.</summary>
        private static float Nearest()
        {
            LiveWatch w = Watch;
            FrameBuffer frame = w?.Viewer?.Drawn;
            if (frame == null) return float.MaxValue;
            float best = float.MaxValue;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (w.Shown.Fighter(i).Corner != 0 || w.Shown.Fighter(i).Horse != null) continue;
                Vector3 a = frame.Particle(i, 8);
                for (int j = 0; j < frame.FighterCount; j++)
                {
                    if (w.Shown.Fighter(j).Corner == 0) continue;
                    Vector3 b = frame.Particle(j, 8);
                    a.y = b.y = 0;
                    best = Mathf.Min(best, (a - b).magnitude);
                }
            }
            return best;
        }

        private static Vector3 Centre(int corner, bool foot)
        {
            LiveWatch w = Watch;
            FrameBuffer frame = w?.Viewer?.Drawn;
            Vector3 sum = Vector3.zero;
            int n = 0;
            if (frame == null) return new Vector3(float.NaN, 0, float.NaN);
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if ((w.Shown.Fighter(i).Corner == 0) != (corner == 0)) continue;
                if (foot && w.Shown.Fighter(i).Horse != null) continue;
                // (the men still on their feet: the fallen lie where the volley left them, behind the line's own middle)
                if (FrameFlags.State(frame.Flags[i]) != FrameFlags.Up) continue;
                Vector3 p = frame.Particle(i, 8);
                p.y = 0;
                sum += p;
                n++;
            }
            return n == 0 ? new Vector3(float.NaN, 0, float.NaN) : sum / n;
        }

        /// <summary>The share of the enemy still fit to fight, as the battle bar shows it to him ("4 / 12 Enemy": the fled, the panicked and the down not counted); 1 before it reads.</summary>
        private static float TheirFitShare()
        {
            BattleReading r = CSharpSim.Data?.Battle;
            if (r == null || !r.Battle || r.Theirs == null || r.Theirs.Start <= 0) return 1f;
            return (float)r.Theirs.Fit / r.Theirs.Start;
        }

        /// <summary>The nearest man of <paramref name="corner"/>'s side still on his feet to him, by the frame drawn; NaN with none.</summary>
        private static Vector3 NearestUp(int corner)
        {
            LiveWatch w = Watch;
            FrameBuffer frame = w?.Viewer?.Drawn;
            Vector3 best = new Vector3(float.NaN, 0, float.NaN);
            if (frame == null || Me == null) return best;
            float near = float.MaxValue;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if ((w.Shown.Fighter(i).Corner == 0) != (corner == 0) || FrameFlags.State(frame.Flags[i]) != FrameFlags.Up) continue;
                Vector3 p = frame.Particle(i, 8);
                p.y = 0;
                float d = Distance(p);
                if (d < near) { near = d; best = p; }
            }
            return best;
        }

        private IEnumerator BattleStepOf(int index, string key)
        {
            yield return OnStep(index, key, 30f);
            _nextTap = 0;
            int phase = 0;
            switch (key)
            {
                case "line":
                    yield return Play(index, 40, t => { if (t >= _nextTap) { _nextTap = t + 8; Tap("g"); phase = 1; } else if (phase == 1 && t > _nextTap - 7.5) { Tap("z"); phase = 0; } return true; });
                    break;
                case "toggle":
                    yield return Play(index, 50, t =>
                    {
                        if (t >= _nextTap) { _nextTap = t + 12; phase = 1; Tap("g"); }
                        else if (phase == 1 && t > _nextTap - 11.6) { Tap("x"); phase = 2; }
                        else if (phase == 2 && t > _nextTap - 7) { Tap("g"); phase = 3; }
                        else if (phase == 3 && t > _nextTap - 6.6) { Tap("z"); phase = 0; }
                        return true;
                    });
                    break;
                case "march":
                    yield return Play(index, 50, t =>
                    {
                        if (t >= _nextTap) { _nextTap = t + 15; phase = 1; Tap("6"); }
                        else if (phase == 1 && t > _nextTap - 10) { Tap("5"); phase = 2; }
                        else if (phase == 2 && t > _nextTap - 6) { Tap("9"); phase = 0; }
                        return true;
                    });
                    break;
                case "fire":
                {
                    // the mistake first (fired far too soon), its Try again, then the fire held till they are within the guns' range
                    yield return new WaitForSecondsRealtime(1f);
                    Tap("h");
                    yield return Until(() => Card != null && Card.Mistake != null, 10, "the early volley's mistake");
                    double range = Card.GuideRange;
                    Note("mistake '" + Card.Mistake + "', range " + range.ToString("F1", CultureInfo.InvariantCulture) + " m");
                    yield return Shot(_walkPath + "-07-battle-4-mistake");
                    Button retry = CardButton("tryAgain");
                    Expect(retry != null, "no Try again on the mistake");
                    Submit(retry);
                    yield return Until(() => Card != null && Card.Mistake == null, 10, "the mistake put away by Try again");
                    float fireAt = (float)(range > 1 ? range - 1.5 : 13);
                    bool fired = false;
                    yield return Play(index, 120, t => { if (!fired && Nearest() <= fireAt) { Tap("h"); fired = true; Note("fired at " + Nearest().ToString("F1", CultureInfo.InvariantCulture) + " m"); } return true; });
                    break;
                }
                case "charge":
                {
                    // (as a hand plays it, by the card's words: wait out on the flank till the guns have broken their line, then round behind them and in; a
                    // mistake's card read and Try again pressed. Riding in at once, with three in four of them still up, was 'earlyCharge', and with its card
                    // left up the step stood still)
                    double retried = -10;
                    yield return Play(index, 180, t =>
                    {
                        if (Card != null && Card.Mistake != null)
                        {
                            Let();
                            if (t - retried > 2 && CardButton("tryAgain") is Button again) { Submit(again); retried = t; Note("mistake '" + Card.Mistake + "', Try again"); phase = 0; }
                            return true;
                        }
                        Vector3 red = Centre(0, true), blue = Centre(1, false);
                        if (float.IsNaN(blue.x) || float.IsNaN(red.x)) return true;
                        Vector3 way = (blue - red).normalized;
                        var across = new Vector3(way.z, 0, -way.x);
                        Vector3 behind = blue + way * 8f;
                        Vector3 flank = (red + blue) * 0.5f + across * 14f;
                        bool broken = TheirFitShare() <= BattleTutorialSpec.BreakShare - 0.05;
                        if (phase == 0 && broken && Distance(flank) < 4f) phase = 1;
                        if (phase == 1 && Distance(behind) < 4f) phase = 2;
                        // (behind them: into the nearest spearman still up, as a rider picks his man; the horse at a run strikes him of itself, control.js autoCharge)
                        Steer(phase == 0 ? flank : phase == 1 ? behind + across * 4f : NearestUp(1), phase == 0 ? 2f : 0.5f, run: true);
                        return true;
                    });
                    break;
                }
                default:
                    Fail("no driver for the battle step " + key);
                    break;
            }
        }

        private IEnumerator AfterBattleStep(int index) => AfterYardStep(index);
    }
}
