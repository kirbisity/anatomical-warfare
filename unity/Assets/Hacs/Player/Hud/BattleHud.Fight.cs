using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The fight of the man played, on a screen with a mouse or a pad (a touch screen's are LiveTouch's): the ring on the man he is on, that man's name and health, the place his
    /// blow was asked for and how it went, the blow coming at him, the few hints of what can be done, and his fall and waking as the next man of his side.
    /// </summary>
    public sealed partial class BattleHud
    {
        /// <summary>Seconds a place aimed at stays marked, a blow's word stays, and the word of one coming.</summary>
        public const float MarkFor = 0.9f, ToastFor = 1.5f, ComingFor = 0.7f;

        internal static readonly Dictionary<string, Color> BlowColour = new Dictionary<string, Color>
        {
            // (fightui/logic.js FIGHT_UI.colours: Okabe and Ito's colour-blind-safe set)
            ["straight"] = HudKit.Hex(0x56b4e9), ["side"] = HudKit.Hex(0xe69f00), ["down"] = HudKit.Hex(0xcc79a7), ["rising"] = HudKit.Hex(0x2bc48a), ["low"] = HudKit.Hex(0xf0e442), ["push"] = HudKit.Hex(0xe3622b),
        };

        private VisualElement _foe, _foeBar, _foeFill, _toast, _coming, _hints, _dark;
        private TargetRing _ring;
        private ZoneMark _zone;
        private HudIcon _foeLock;
        private Label _foeName, _foeTag, _toastBlow, _toastHow, _comingWhat, _comingDo, _darkWord;
        private VisualElement _comingKey;
        private string _comingCap;
        private string _hintsDrawn;
        // (the man under the plate now, -1: none)
        private int _foeShown = -1;
        private float _markUntil = -100f, _toastUntil = -100f, _comingUntil = -100f;
        private HostAsk _askSeen;
        private bool _askKnown;
        private string _strikeSeen;
        private LiveFeel _feel;
        private readonly Vector2[] _figure = new Vector2[5];
        private readonly HandOff _handOff = new HandOff();
        private double _fightClock;
        private int _darkFor = -2, _wakeToSay = -1;
        private HintBook _learnt;

        private void BuildFight()
        {
            _dark = HudKit.Box(null, "dark");
            _darkWord = HudKit.Text(_dark, "name");
            _root.Insert(0, _dark);
            HudKit.Show(_dark, false);
            _ring = new TargetRing();
            _root.Insert(1, _ring);
            _zone = new ZoneMark();
            _root.Insert(2, _zone);
            _foe = HudKit.Box(null, "foe plate");
            VisualElement top = HudKit.Box(_foe, "row spread");
            VisualElement who = HudKit.Box(top, "row");
            _foeLock = new HudIcon("lock");
            _foeLock.AddToClassList("foe-lock");
            who.Add(_foeLock);
            _foeName = HudKit.Text(who, "");
            _foeTag = HudKit.Text(top, "warn");
            _foeTag.style.marginLeft = 10;
            _foeBar = HudKit.Box(_foe, "bar slim");
            _foeFill = HudKit.Box(_foeBar, "fill");
            _root.Insert(3, _foe);
            _toast = HudKit.Box(null, "toast plate");
            _toastBlow = HudKit.Text(_toast, "toast-blow");
            _toastHow = HudKit.Text(_toast, "soft");
            _root.Insert(4, _toast);
            _coming = HudKit.Box(null, "toast coming plate");
            _comingWhat = HudKit.Text(_coming, "bad");
            _comingKey = HudKit.Box(_coming, "row coming-key");
            _comingCap = null;
            _comingDo = HudKit.Text(_coming, "");
            _root.Insert(5, _coming);
            _hints = HudKit.Box(_root, "hints plate fades");
            _hintsDrawn = null;
            foreach (VisualElement e in new VisualElement[] { _ring, _zone, _foe, _toast, _coming, _hints }) HudKit.Show(e, false);
            _learnt ??= HintBook.Load(PlayerPrefs.GetString(PrefKeys.HintsLearnt, ""));
        }

        private void NewBoutFight()
        {
            _handOff.Clear();
            _wakeToSay = -1;
            _fightClock = 0;
            _askKnown = false;
            _askSeen = null;
            _strikeSeen = null;
            _markUntil = _toastUntil = _comingUntil = -100f;
        }

        private void DrawFight(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool over)
        {
            Fallen(watch, bout, r, over);
            Hear(watch);
            int me = watch.Pad.Player;
            bool on = watch.Played && !over && !PauseOpen && !Touch && !_handOff.Falling && me >= 0 && me < bout.Status.Men.Length && bout.Status.Men[me].State != 2;
            if (!on)
            {
                _foeShown = -1;
                HudKit.Show(_ring, false); HudKit.Show(_zone, false); HudKit.Show(_foe, false);
                HudKit.Show(_toast, false); HudKit.Show(_coming, false); HudKit.Show(_hints, false);
                _askKnown = false;
                return;
            }
            float now = Time.unscaledTime;
            Camera cam = watch.Viewer.ViewCamera;
            FrameBuffer drawn = watch.Viewer.Drawn;
            Rect panel = _root.layout;
            int foe = cam != null && drawn != null ? TouchAim.Foe(bout, drawn, me, cam) : -1;
            if (foe >= 0 && FoeShown != null && !FoeShown(foe)) foe = -1;
            // (a story: no man's plate, ring or call before somebody is after him)
            if (foe >= 0 && InStory && Told?.Hunted != true) foe = -1;
            bool seen = foe >= 0 && foe < bout.Status.Men.Length && panel.width > 0 && TouchAim.Figure(cam, drawn, foe, new Vector2(panel.width, panel.height), _figure);
            var sim = watch.Sim as CSharpSim;
            Asked(sim?.LastAsk, seen, now);
            Coming(sim, foe, now);
            HorseReading horse = r != null ? r.HorseOf(foe) : default;
            DrawFoe(bout, foe, seen, now, bout.FighterCount == 2, horse.There ? WearWords.Horse(horse.Harm, horse.Bleeding, horse.Lame, horse.Down) : null);
            DrawHints(watch, bout, r);
        }

        // ---- the man he is on -----------------------------------------------------------------------------------------------------

        /// <summary>Whether a man's plate may be shown (a story: only a man the player has seen, never through a wall); null: every man's.</summary>
        public static System.Func<int, bool> FoeShown;

        private void DrawFoe(LiveJsFrames bout, int foe, bool seen, float now, bool duel, string horse)
        {
            bool locked = seen && bout.Status.Lock == foe;
            HudKit.Show(_ring, seen);
            // (in a duel his health is at the top: his plate only once his horse has something to tell)
            HudKit.Show(_foe, seen && (!duel || horse != null));
            _foeShown = seen && !duel ? foe : -1;
            HudKit.Show(_zone, seen && now < _markUntil);
            HudKit.Show(_toast, seen && now < _toastUntil);
            HudKit.Show(_coming, seen && now < _comingUntil);
            if (!seen) return;
            float tall = Mathf.Max(_figure[3].y, _figure[4].y) - _figure[0].y;
            // (between his neck and his hips, clear of his face)
            float size = Mathf.Clamp(tall * 0.46f, 26f, 150f);
            Vector2 chest = _figure[1] * 0.45f + _figure[2] * 0.55f;
            _ring.Place(chest, size, locked);
            LiveMan man = bout.Status.Men[foe];
            Vector2 head = _figure[0];
            float over = Mathf.Clamp(tall * 0.14f, 10f, 46f);
            float right = _fitted.x;
            if (!duel || horse != null)
            {
                HudKit.Show(_foeLock, locked);
                HudKit.Set(_foeName, ShortOf(bout.Fighter(foe).Name));
                HudKit.Set(_foeTag, Tag(man) ?? (horse != null ? W(horse) : ""));
                _foeFill.style.width = Length.Percent(Mathf.Clamp01(man.Health) * 100);
                _foeFill.style.backgroundColor = HudKit.Side(bout.Fighter(foe).Corner == 0);
                float wide = _foe.resolvedStyle.width;
                if (float.IsNaN(wide) || wide <= 0) wide = 130f;
                _foe.style.left = Mathf.Clamp(head.x - wide / 2f, 8f, right - wide - 8f);
                _foe.style.top = Mathf.Max(100f, head.y - over - 38f);
            }
            Camera eye = Watch.Viewer.ViewCamera;
            Vector3 mine = eye.WorldToScreenPoint(Watch.Viewer.Drawn.Particle(Watch.Pad.Player, Hacs.Sim.P.Head));
            // (on the side away from the player's own man, unless the screen ends there)
            bool east = mine.z > 0f ? mine.x / eye.pixelWidth * right <= head.x : head.x < right * 0.62f;
            if (east && head.x > right * 0.8f) east = false;
            if (!east && head.x < right * 0.2f) east = true;
            float beside = Mathf.Clamp(tall * 0.32f, 34f, 150f);
            _toast.style.left = east ? new StyleLength(head.x + beside) : new StyleLength(StyleKeyword.Auto);
            _toast.style.right = east ? new StyleLength(StyleKeyword.Auto) : new StyleLength(right - head.x + beside);
            // (both beside him, never over a head: the blow coming at the height of his face, the player's own under it)
            float level = Mathf.Max(duel ? 76f : 104f, head.y - 14f);
            _coming.style.left = _toast.style.left;
            _coming.style.right = _toast.style.right;
            _coming.style.top = level;
            _toast.style.top = Mathf.Max(level + 36f, head.y + tall * 0.12f);
        }

        private string Blow(string move)
        {
            string named = MoveNames.Of(move, _lang);
            return named != null ? N(named) : LiveTouch.MoveWords(move, _lang);
        }

        /// <summary>His blow as the sim took it (HostPad.LastAsk): the place marked on the man in its kind's colour, and its name at once.</summary>
        private void Asked(HostAsk ask, bool seen, float now)
        {
            if (!_askKnown) { _askKnown = true; _askSeen = ask; return; }
            if (ReferenceEquals(ask, _askSeen)) return;
            _askSeen = ask;
            if (ask == null) return;
            Did("strike");
            Color colour = ask.Group != null && BlowColour.TryGetValue(ask.Group, out Color c) ? c : HudKit.Gold;
            if (seen)
            {
                float tall = Mathf.Max(_figure[3].y, _figure[4].y) - _figure[0].y;
                _zone.Place(TouchAim.ZoneAt(new FightUiPlace { Zone = ask.Zone, Side = ask.ScreenSide }, _figure), Mathf.Clamp(tall * (ask.Zone == FightParts.Head ? 0.14f : 0.2f), 20f, 64f), colour);
                _markUntil = now + MarkFor;
            }
            HudKit.Set(_toastBlow, Blow(ask.Move));
            HudKit.Set(_toastHow, "");
            _toast.style.borderLeftColor = colour;
            _toastUntil = now + ToastFor;
        }

        /// <summary>The foe's blow as it begins, at the man played: its name, and what answers it.</summary>
        private void Coming(CSharpSim sim, int foe, float now)
        {
            string strike = sim != null && foe >= 0 ? sim.StrikeOf(foe) : null;
            bool begun = strike != null && strike != _strikeSeen;
            _strikeSeen = strike;
            LiveJsFrames bout = _bout;
            if (!begun || bout == null) return;
            bool deflects = bout.Player != null && bout.Player.Can(LivePlayer.Deflects), peril = bout.Me != null && bout.Me.peril != null && System.Array.IndexOf(bout.Me.peril, foe) >= 0;
            HudKit.Set(_comingWhat, Blow(strike));
            // (a stroke that cannot be deflected is stepped out of: perilmark.js)
            string cap = peril ? "stepOut" : "guard";
            if (_comingCap != cap)
            {
                _comingCap = cap;
                _comingKey.Clear();
                AddCap(_comingKey, cap);
            }
            HudKit.Set(_comingDo, W(peril ? "touch.stepOut" : deflects ? "touch.deflect" : "touch.guard"));
            _comingUntil = now + ComingFor;
        }

        private void Hear(LiveWatch watch)
        {
            if (_feel == watch.Feel) return;
            if (_feel != null) _feel.Heard -= Heard;
            _feel = watch.Feel;
            if (_feel != null) _feel.Heard += Heard;
        }

        private void Heard(FeelEvent e)
        {
            LiveWatch watch = Watch;
            Feel(e, watch);
            string how = watch != null && watch.Played ? LiveTouch.OutcomeOf(e, watch.Pad.Player) : null;
            if (how == null || _toastHow == null) return;
            if (e.kind != "bladeBlock" && !string.IsNullOrEmpty(e.punch)) HudKit.Set(_toastBlow, Blow(e.punch));
            HudKit.Set(_toastHow, W("fightui.outcome." + how));
            _toastUntil = Time.unscaledTime + ToastFor;
        }

        /// <summary>The hands feel the player's own blows and those he takes. Another's fight shakes nothing.</summary>
        private static void Feel(FeelEvent e, LiveWatch watch)
        {
            if (e == null || watch == null || !watch.Played || !PadDevice.Using) return;
            int me = watch.Pad.Player;
            if (me < 0 || e.attacker != me && e.defender != me) return;
            // (a blade that met his: the one whose blow it was is the attacker)
            PadDevice.Rumble(PadRumble.Of(e.kind, e.attacker == me, e.big ? 1f : (float)e.hit));
        }

        // ---- his fall ------------------------------------------------------------------------------------------------------------

        private void Fallen(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool over)
        {
            if (watch.Viewer.Playback.Playing) _fightClock += Time.unscaledDeltaTime;
            bool battle = r != null && r.Battle && r.BattleMode;
            if (battle && !over && watch.Played && r.Player >= 0 && _handOff.Step(_fightClock, r.Player, r.PlayerOut, r.WakeAs))
            {
                // (woken as the next man of his side; with nobody left, the fight is watched to its end. The next bout is his general's again: PlayAs holds the side.)
                watch.Pad.Switch(_handOff.To, true);
                _wakeToSay = _handOff.To;
            }
            // (said once the sim plays him: whether the command came to him with it)
            if (r != null && _wakeToSay >= 0 && r.Player == _wakeToSay && _wakeToSay < bout.FighterCount)
            {
                _desk.Add(r.Time, W(r.CanCommand ? "hud.inherits" : "hud.wakeAs").Replace("{name}", Man(bout, _wakeToSay)), 3);
                _wakeToSay = -1;
            }
            float dark = over ? 0f : (float)_handOff.Dark(_fightClock);
            HudKit.Show(_dark, dark > 0.004f);
            if (dark <= 0.004f) return;
            _dark.style.backgroundColor = new Color(0.02f, 0.015f, 0.012f, dark);
            bool falling = _handOff.Falling && r != null;
            if (falling && r.WakeAs == _darkFor && _darkWord.text.Length > 0) { _darkWord.style.opacity = Mathf.Clamp01(dark * 3f); return; }
            _darkFor = falling ? r.WakeAs : -2;
            HudKit.Set(_darkWord, !falling ? "" : r.WakeAs >= 0 && r.WakeAs < bout.FighterCount ? W("hud.fallenNext").Replace("{name}", Man(bout, r.WakeAs)) : W("hud.fallenNobody"));
            _darkWord.style.opacity = Mathf.Clamp01(dark * 3f);
        }

        // ---- the hints ------------------------------------------------------------------------------------------------------------

        private void Did(string id)
        {
            if (_learnt != null && _learnt.Did(id)) PlayerPrefs.SetString(PrefKeys.HintsLearnt, _learnt.Save());
        }

        private float _hintsAt;
        private readonly List<string> _chances = new List<string>(), _lessons = new List<string>();

        private void DrawHints(LiveWatch watch, LiveJsFrames bout, BattleReading r)
        {
            // (five times a second is quick enough for a hint)
            if (Time.unscaledTime < _hintsAt && _hintsDrawn != null) return;
            _hintsAt = Time.unscaledTime + 0.2f;
            LivePlayer me = bout.Player;
            _chances.Clear();
            _lessons.Clear();
            if (me != null)
            {
                if (!string.IsNullOrEmpty(me.Action)) _chances.Add("special");
                if (me.Can(LivePlayer.Art)) _chances.Add("art");
            }
            // (a general's orders first: on a pad and on a touch screen nothing else on the screen says how they are given)
            bool leads = r != null && r.CanCommand, orders = leads && _onPad;
            if (orders) _lessons.Add("wheel");
            _lessons.Add("strike");
            _lessons.Add("guard");
            if (bout.Status.Lock < 0) _lessons.Add("lock");
            if (leads && !orders) _lessons.Add("wheel");
            _lessons.Add("stepOut");
            _lessons.Add("run");
            List<string> show = _learnt.Pick(_chances, _lessons);
            string drawn = (_onPad ? "pad" : "keys") + string.Join(",", show) + (me != null ? me.Action + me.Can(LivePlayer.Deflects) : "");
            HudKit.Show(_hints, show.Count > 0 && !Lessons && !InStory);
            if (drawn == _hintsDrawn) return;
            _hintsDrawn = drawn;
            _hints.Clear();
            foreach (string id in show)
            {
                VisualElement row = HudKit.Box(_hints, "row hint");
                AddCap(row, id);
                HudKit.Text(row, "hint-word", id == "special" ? ActionWord(me.Action) : id == "guard" ? W(me != null && me.Can(LivePlayer.Deflects) ? "hint.deflect" : "hint.guard") : id == "strike" && _onPad ? W("hint.strikePad") : W("hint." + id));
            }
        }


        private string ActionWord(string action)
        {
            string word = W("action." + action);
            return word == "action." + action ? LiveTouch.MoveWords(action, _lang) : word;
        }
    }

    /// <summary>The ring on the man the player is on: four short arcs about his chest, bright when he is locked on, faint when he is only the nearest; edged dark, so it reads on snow.</summary>
    internal sealed class TargetRing : VisualElement
    {
        private bool _locked;

        public TargetRing()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            generateVisualContent += Draw;
        }

        public void Place(Vector2 at, float size, bool locked)
        {
            style.left = at.x - size / 2f;
            style.top = at.y - size / 2f;
            style.width = style.height = size;
            if (locked == _locked) return;
            _locked = locked;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 4f) return;
            Painter2D p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? new Color(0.05f, 0.04f, 0.035f, _locked ? 0.7f : 0.4f) : _locked ? HudKit.Hex(0xff5c7a) : new Color(0.93f, 0.9f, 0.83f, 0.5f);
                p.lineWidth = pass == 0 ? (_locked ? 5f : 3.5f) : (_locked ? 2.4f : 1.5f);
                for (int k = 0; k < 4; k++)
                {
                    float mid = 45f + 90f * k;
                    p.BeginPath();
                    p.Arc(r.center, r.width / 2f - 3f, Angle.Degrees(mid - 17f), Angle.Degrees(mid + 17f));
                    p.Stroke();
                }
            }
        }
    }

    /// <summary>The place a blow was asked for: a small circle in the kind's colour, edged dark.</summary>
    internal sealed class ZoneMark : VisualElement
    {
        private Color _colour = HudKit.Gold;

        public ZoneMark()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            generateVisualContent += mgc =>
            {
                Rect r = contentRect;
                if (r.width <= 4f) return;
                Painter2D p = mgc.painter2D;
                for (int pass = 0; pass < 2; pass++)
                {
                    p.strokeColor = pass == 0 ? new Color(0.05f, 0.04f, 0.035f, 0.7f) : _colour;
                    p.lineWidth = pass == 0 ? 5.5f : 3f;
                    p.BeginPath();
                    p.Arc(r.center, r.width / 2f - 3f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                }
            };
        }

        public void Place(Vector2 at, float size, Color colour)
        {
            style.left = at.x - size / 2f;
            style.top = at.y - size / 2f;
            style.width = style.height = size;
            _colour = colour;
            MarkDirtyRepaint();
        }
    }
}
