// The story's own card over the battle's HUD (which stays as it is, less the armies' bar): where he is and whether the light has him, the
// one thing at his hand with its key or its pad button, the lines told (two lines at most), the dark over a rest and a death, the ending.
// It keeps the save the story's game hands out at each fire (StoryHost.Keep) and sends the context press (Enter; A on a pad). Drawn with
// IMGUI as the loading card is; English and Chinese (the story's words.json, and the game's ui strings for its own few words).
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hacs.Player
{
    public sealed class StoryScreen : MonoBehaviour
    {
        public string Story;

        /// <summary>Seconds a told line stays, and the dark over a new bout lasts.</summary>
        public static float LineFor = 7f, DarkFor = 1.6f;
        /// <summary>How long the dark takes to come down as he sits down by a fire (s).</summary>
        public static float RestFall = 0.7f;
        private float _restAt = -1f;
        private bool _restSent;

        private StoryWords _words;
        private BattleHud _hud;
        /// <summary>A press let go within this is a short one (s); held this long, the deed is done quietly.</summary>
        public const float ShortPress = 0.25f, QuietHold = 1.8f;
        private bool _pauseWas;
        private int _leftAsked;
        private float _handAt = -1f;
        private bool _handDone;
        private int _saves, _bouts = -1, _deaths, _told = -1;
        private float _darkAt = -100f, _noteUntil, _downAt = -1f, _startedAt;
        private float _lookAt = -1f;
        private string _note;
        private readonly List<string> _lines = new List<string>();
        private readonly List<float> _until = new List<float>(), _from = new List<float>();
        /// <summary>The first lines of the night wait this long after the picture is there, and so long between them; the name of a place stands this long.</summary>
        public static float StartAfter = 3f, StartBetween = 0.8f, AreaFor = 5f;
        private float _startNext = -1f, _areaAt = -1f;
        private string _areaShown;
        private GUIStyle _sign;
        private bool _pad, _left;
        private GUIStyle _area, _small, _line, _prompt, _cap, _end;
        private Texture2D _black, _plate;
        private int _styledFor;

        private void Start()
        {
            _words = StoryWords.Load(DataFolder.Content(), Story);
            _startedAt = Time.unscaledTime;
            // (what was asked in a night before this one is not asked of this one)
            _leftAsked = StoryHost.Wire.LeftsAsked;
        }

        private static bool Chinese => LiveTouch.Language() == Lang.Zh;

        private string Say(string key) => _words != null && _words.Has(key) ? _words.Say(key, Chinese ? "zh" : "en") : null;

        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            ["story.fell"] = "You fall.", ["story.wake"] = "You wake at the last fire.", ["story.rested"] = "You rest. The watch returns to its posts.",
            ["story.continued"] = "Continued from the last fire.", ["story.leave"] = "Leave", ["story.lost"] = "The kept night could not be read. This one begins anew.",
            ["story.hunted"] = "They are after you", ["story.seen"] = "In the light", ["story.dark"] = "In the dark",
        };

        private static string Ui(string key)
        {
            string word = LiveLaunch.Words?.T(key);
            return word != null && word != key ? word : English.TryGetValue(key, out string english) ? english : key;
        }

        /// <summary>The last line whose turn has come.</summary>
        private string Latest(float now)
        {
            for (int i = _lines.Count - 1; i >= 0; i--) if (_from[i] <= now) return _lines[i];
            return null;
        }

        private void Note(string text, float seconds)
        {
            _note = text;
            _noteUntil = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story) return;
            if (_hud == null) _hud = FindAnyObjectByType<BattleHud>();
            float now = Time.unscaledTime;

            // the last fire's save, kept as it is handed out
            if (view.Save != null && view.Saves != _saves)
            {
                _saves = view.Saves;
                // (a night begun anew writes nothing as it begins: its first save is only its beginning, and the night kept before it is lost
                // "when you rest at the first fire", as the Story screen says, or when he leaves this one through the pause; not by pressing Begin anew)
                if (view.Ended == null && (StoryHost.Continued || view.Saves > 1)) StoryHost.Keep(Story, view.Save);
            }

            // the night as it stands, for the file when the player leaves: asked as the pause opens, kept when it comes (null: somebody is after him, the last fire's stays)
            bool pauseNow = _hud != null && _hud.PauseOpen;
            if (pauseNow && !_pauseWas && view.Ended == null) StoryHost.Wire.RequestLeft();
            _pauseWas = pauseNow;
            if (view.LeftAsked != _leftAsked)
            {
                _leftAsked = view.LeftAsked;
                if (view.Left != null && view.Ended == null) StoryHost.Keep(Story, view.Left);
            }

            // a new bout (a rest, a waking): the dark over the change, and why
            if (view.Bouts != _bouts)
            {
                // (a story told in the dark says nothing over it: its cards have the beginning and the end of him, StoryCards)
                bool hushed = StoryHost.Setting(Story).Dark;
                if (_bouts >= 0)
                {
                    // (the same world shown anew, somebody dressed otherwise: a short dark and no word; a rest or a waking: the long dark and why)
                    bool clothes = view.Why == "clothes";
                    _darkAt = clothes ? now - DarkFor * 0.6f : now;
                    _lookAt = now + 0.4f;
                    if (!clothes && !hushed) Note(Ui(view.Why == "wake" || view.Deaths > _deaths ? "story.wake" : "story.rested"), 5f);
                }
                else if (view.Lost || StoryHost.LostNight) Note(Ui("story.lost"), 10f);
                else if (StoryHost.Continued && (view.Remade || !hushed)) Note(view.Remade ? Say("say.older_night") : Ui("story.continued"), view.Remade ? 10f : 6f);
                _bouts = view.Bouts;
                _restAt = -1f; _restSent = false;
                // (a night begun again, near where he fell even: the first picture again)
                if (Hacs.Viewer.FollowCam.Now.Room != null) LiveGameFlow.Running?.Watch?.Pad.Follow.Reset();
                _deaths = view.Deaths;
                _downAt = -1f;
            }
            // (the open air after a waking is the viewer's own to put on again: PlaceStage.LightAir, 4e9d4e147; this screen's Restage did the same and is gone)
            if (_lookAt > 0f && now >= _lookAt) _lookAt = -1f;
            if (_restAt >= 0f && now - _restAt >= RestFall && !_restSent) { _restSent = true; StoryHost.Wire.RequestAct(); }
            if (_restAt >= 0f && now - _restAt > RestFall + 6f) { _restAt = -1f; _restSent = false; }   // (nothing came of it: a man had come upon him)
            if (view.Down && _downAt < 0f) _downAt = now;
            if (!view.Down) _downAt = -1f;

            // what is told, once each (a run continued has told its old lines already)
            // (nothing is said under the loading card: the first lines of the night begin once the picture is there, one after the other)
            bool shown = GameSession.Current.Phase == GamePhase.Playing;
            if (_told < 0) _told = StoryHost.Continued ? view.ToldFrom + view.Told.Length - 1 : 0;
            for (int i = 0; shown && i < view.Told.Length; i++)
            {
                int number = view.ToldFrom + i;
                if (number <= _told) continue;
                _told = number;
                StoryTold told = view.Told[i];
                if (told.Type == "death" || told.Type == "rested" || told.Word == null) continue;
                string text = Say(told.Word);
                if (string.IsNullOrEmpty(text)) continue;
                float from = told.Id == "start" ? Mathf.Max(now + StartAfter, _startNext) : now;
                _lines.Add(text);
                _from.Add(from);
                // (what he looks at or reads is longer than what is said, and stays so)
                _until.Add(from + (told.Type == "look" ? LineFor * 1.6f : LineFor) + 0.04f * text.Length);
                if (told.Id == "start") _startNext = _until[_until.Count - 1] + StartBetween;
            }
            while (_lines.Count > 0 && (now > _until[0] || _lines.Count > 4)) { _lines.RemoveAt(0); _until.RemoveAt(0); _from.RemoveAt(0); }
            if (shown && view.Area != _areaShown) { _areaShown = view.Area; _areaAt = now; }

            StoryHost.Wire.Quiet = BattleHud.QuietHeld;
            // the hand: Enter, or A on a pad
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (pad != null && (pad.wasUpdatedThisFrame && (pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.buttonSouth.isPressed || pad.rightStick.ReadValue().sqrMagnitude > 0.04f))) _pad = true;
            if (keys != null && keys.anyKey.wasPressedThisFrame) _pad = false;
            bool pressed = (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            bool handDown = (keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed)) || (pad != null && pad.buttonSouth.isPressed);
            bool paused = _hud != null && _hud.PauseOpen;
            if (view.Ended != null && StoryHost.Setting(Story).Cards) return;
            if (view.Ended != null)
            {
                // the ending: its name stays; the press leaves, and the night is over (no save to return to)
                if (pressed && !paused && !_left && now - _startedAt > 1f)
                {
                    _left = true;
                    StoryHost.Forget(Story);
                    if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
                }
                return;
            }
            // (a short press does the deed at once; held, it is done slowly and quietly, when the hold is full)
            bool can = !paused && view.Prompt != null && !view.Down;
            if (pressed && can) { _handAt = now; _handDone = false; }
            if (_handAt >= 0f)
            {
                float held = now - _handAt;
                if (!can) _handAt = -1f;
                else if (handDown && held >= QuietHold) { if (!_handDone) StoryHost.Wire.RequestAct(true); _handDone = true; }
                else if (!handDown)
                {
                    // (a rest makes the world anew, two or three seconds in which nothing moves: the dark comes down first and the press is sent under it)
                    if (!_handDone && view.Prompt != null && view.Prompt.Length > 0 && view.Prompt[0] == "act.rest") _restAt = now;
                    else if (!_handDone) StoryHost.Wire.RequestAct();
                    _handAt = -1f;
                }
                StoryHost.Wire.Working = _handAt >= 0f && held > ShortPress ? Mathf.Clamp01(held / QuietHold) : 0f;
            }
            else StoryHost.Wire.Working = 0f;
        }

        private void Styles(float scale)
        {
            int key = Mathf.RoundToInt(scale * 100) * 2 + (Chinese ? 1 : 0);
            if (_area != null && key == _styledFor) return;
            _styledFor = key;
            Font font = Chinese ? Hacs.Menu.UI.CjkFonts.Imgui : null, serif = Hacs.Menu.UI.StoryFonts.Serif(Chinese);
            float larger = Hacs.Menu.UI.StoryFonts.Larger(Chinese);
            // (the story's own voice in the menu title's serif, as the cards have it (StoryCards); what tells a key stays in the plain face)
            GUIStyle Told(GUIStyle style) { style.font = serif; style.fontSize = Mathf.RoundToInt(style.fontSize * larger); return style; }
            GUIStyle Make(int size, TextAnchor anchor, Color colour, bool wrap = false) =>
                new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.RoundToInt(size * scale), alignment = anchor, wordWrap = wrap, normal = { textColor = colour } };
            _area = Told(Make(20, TextAnchor.UpperLeft, new Color(0.93f, 0.86f, 0.7f)));
            _sign = Told(Make(14, TextAnchor.UpperLeft, new Color(0.75f, 0.72f, 0.66f)));
            _small = Make(13, TextAnchor.UpperLeft, new Color(0.75f, 0.72f, 0.66f));
            _line = Told(Make(19, TextAnchor.LowerCenter, new Color(0.95f, 0.92f, 0.84f), true));
            _prompt = Make(17, TextAnchor.MiddleLeft, new Color(0.95f, 0.92f, 0.84f));
            _cap = Make(15, TextAnchor.MiddleCenter, new Color(0.08f, 0.07f, 0.06f));
            _cap.fontStyle = FontStyle.Bold;
            _end = Told(Make(40, TextAnchor.MiddleCenter, new Color(0.93f, 0.86f, 0.7f)));
        }

        private static Texture2D Flat(Color colour)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, colour);
            t.Apply();
            return t;
        }

        private void Shade(Rect r, float alpha, Texture2D with)
        {
            Color keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, with);
            GUI.color = keep;
        }

        private void OnGUI()
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story || GameSession.Current.Phase != GamePhase.Playing) return;
            if (Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Max(1f, Screen.height / 720f), now = Time.unscaledTime;
            Styles(scale);
            if (_black == null) { _black = Flat(Color.black); _plate = Flat(new Color(0.93f, 0.86f, 0.7f)); }
            GUI.depth = -900;
            bool paused = _hud != null && _hud.PauseOpen;
            float w = Screen.width, h = Screen.height;

            // the dark: over a new bout, and coming down on a man who has fallen
            float dark = Mathf.Clamp01(1f - (now - _darkAt) / DarkFor);
            if (_restAt >= 0f) dark = Mathf.Max(dark, Mathf.Clamp01((now - _restAt) / RestFall));
            if (_downAt >= 0f) dark = Mathf.Max(dark, Mathf.Clamp01((now - _downAt) / 3f) * 0.85f);
            if (StoryHost.Setting(Story).Cards && (view.Ended != null || view.Choose != null || view.Dark > 0.02 || view.Down)) return;
            if (view.Ended != null) dark = Mathf.Max(dark, 0.6f);
            if (dark > 0.001f) Shade(new Rect(0, 0, w, h), dark, _black);

            if (view.Ended != null)
            {
                GUI.Label(new Rect(0, h * 0.23f, w, 74 * scale), Say("end." + view.Ended) ?? view.Ended, _end);
                // (the ending's card: its lines read from what he did, "{n}" how often he fell)
                if (view.Card != null)
                {
                    float cardWide = Mathf.Min(w * 0.7f, 860f * scale);
                    TextAnchor was = _line.alignment;
                    _line.alignment = TextAnchor.UpperCenter;
                    float y = h * 0.24f + 84 * scale;
                    for (int i = 0; i < view.Card.Length; i++)
                    {
                        string text = (Say(view.Card[i]) ?? view.Card[i]).Replace("{n}", view.Deaths.ToString());
                        float high = _line.CalcHeight(new GUIContent(text), cardWide);
                        GUI.Label(new Rect((w - cardWide) / 2f, y, cardWide, high), text, _line);
                        y += high + 10 * scale;
                    }
                    _line.alignment = was;
                }
                if (!paused) Prompt(new[] { Ui("story.leave") }, w, h, scale);
                return;
            }

            // where he is, and whether the light has him
            if (!paused && !StoryHost.Setting(Story).Dark)
            {
                // (the name of a place as he comes into it, and gone again; whether the light has him stays, small, in a corner of its own)
                float left = 22 * scale, top = 64 * scale, since = now - _areaAt;
                float named = _areaAt < 0f ? 0f : Mathf.Clamp01(since / 0.8f) * Mathf.Clamp01((AreaFor - since) / 1.2f);
                if (named > 0.01f)
                {
                    Color was = GUI.color;
                    GUI.color = new Color(was.r, was.g, was.b, was.a * named);
                    GUI.Label(new Rect(left, top, w * 0.5f, 36 * scale), Say("area." + view.Area) ?? view.Area, _area);
                    GUI.color = was;
                }
                string state = view.Hunted ? Ui("story.hunted") : Ui(view.Lit >= 0.5 ? "story.seen" : "story.dark");
                Color keep = _sign.normal.textColor;
                if (view.Hunted) _sign.normal.textColor = new Color(0.9f, 0.42f, 0.3f);
                GUI.Label(new Rect(left, top + 38 * scale, w * 0.5f, 26 * scale), state, _sign);
                _sign.normal.textColor = keep;
            }

            // what is told: two lines at most, over the lower third
            float lineWide = Mathf.Min(w * 0.74f, 900f * scale);
            string said = _downAt >= 0f ? Ui("story.fell") : now < _noteUntil ? _note : Latest(now);
            if (said != null && !paused) GUI.Label(new Rect((w - lineWide) / 2f, h * 0.66f - 20 * scale, lineWide, 84 * scale), said, _line);

            // (the pause is the battle screen's: what he carries, what he has read, the ways out of the night: Hud/BattleHud.Story.cs)
            if (paused) return;
            if (view.Prompt != null && !view.Down)
            {
                var words = new string[view.Prompt.Length];
                for (int i = 0; i < words.Length; i++) words[i] = Say(view.Prompt[i]) ?? view.Prompt[i];
                Prompt(words, w, h, scale);
            }
        }

        // The one thing at his hand: its key's cap (Enter) or the pad's button (A), then the words.
        private void Prompt(string[] words, float w, float h, float scale)
        {
            string text = words.Length > 1 ? words[0] + (Chinese ? "：" : ": ") + string.Join(Chinese ? "" : " ", words, 1, words.Length - 1) : words[0];
            string cap = _pad ? "A" : "Enter";
            if (StoryHost.Setting(Story).Dark)
            {
                // (told in the dark: one quiet line, no plate)
                TextAnchor was = _line.alignment;
                Color keep = GUI.color;
                _line.alignment = TextAnchor.MiddleCenter;
                GUI.color = new Color(1f, 1f, 1f, 0.7f);
                GUI.Label(new Rect(0, h * 0.79f, w, 40f * scale), cap + "  \u00b7  " + text, _line);
                GUI.color = keep;
                _line.alignment = was;
                return;
            }
            float capWide = (_pad ? 30f : 62f) * scale, high = 30f * scale;
            float textWide = Mathf.Min(_prompt.CalcSize(new GUIContent(text)).x, w * 0.7f);
            float x = (w - capWide - 10f * scale - textWide) / 2f, y = h * 0.8f;
            Shade(new Rect(x - 12f * scale, y - 6f * scale, capWide + textWide + 34f * scale, high + 12f * scale), 0.62f, _black);
            Shade(new Rect(x, y, capWide, high), 0.95f, _plate);
            GUI.Label(new Rect(x, y, capWide, high), cap, _cap);
            GUI.Label(new Rect(x + capWide + 10f * scale, y, textWide + 4f, high), text, _prompt);
        }

        private void OnDestroy()
        {
            if (_black != null) Destroy(_black);
            if (_plate != null) Destroy(_plate);
        }
    }
}
