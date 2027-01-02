// A story's cards where it begins with a choice and somebody else's flight (The Last Night): what came before, and who goes, over the room itself, which stands still behind them; then the
// dark with its line, lifting by the story's own clock (StoryView.Dark); at the end its lines, one paragraph to a press. The words are the story's (card.*). Enter or A goes on, the arrows
// or the stick choose, a click or a touch does both. Nothing here decides anything: the choice is sent (StoryWire.RequestWho) and the night is made anew by it.
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hacs.Player
{
    public sealed class StoryCards : MonoBehaviour
    {
        public string Story;

        private StoryWords _words;
        private BattleHud _hud;
        private int _page, _pick, _styled;
        private bool _sent, _held, _stick, _left;
        private float _lineAt = -1f, _pageAt, _downAt = -1f, _liftAt = -1f;
        private int _even;
        private float _downLast;

        // The night made anew after his end takes its second: the black stays over it till this many frames have come at an even pace, each within Even, and lifts then over LiftFor (s).
        private const int EvenFrames = 6;
        private const float Even = 0.05f, LiftFor = 1.2f, BlackMost = 4f;   // (on a machine that never keeps that pace it lifts after BlackMost all the same)
        private Texture2D _black;
        private GUIStyle _title, _small, _text, _choice, _note, _teach;
        private readonly List<Rect> _boxes = new List<Rect>();

        private void Start() => _words = StoryWords.Load(DataFolder.Content(), Story);

        private static bool Chinese => LiveTouch.Language() == Lang.Zh;

        private string Say(string key) => _words != null && _words.Has(key) ? _words.Say(key, Chinese ? "zh" : "en") : null;

        // The paragraphs of a card: key.1, key.2, ...
        private List<string> Lines(string key)
        {
            var lines = new List<string>();
            for (int i = 1; Say(key + "." + i) is string line; i++) lines.Add(line);
            return lines;
        }

        private List<string> Ending(StoryView view)
        {
            // (an ending that names its own card, line by line, has that one)
            if (view.Card != null && view.Card.Length > 0)
            {
                var own = new List<string>();
                foreach (string key in view.Card) if (Say(key) is string said) own.Add(said);
                return own;
            }
            List<string> lines = Lines("card.end." + view.Ended);
            lines.AddRange(Lines("card.end"));
            return lines;
        }

        private void Hold(bool on)
        {
            if (_held == on) return;
            Hacs.Viewer.Playback playback = LiveGameFlow.Running != null && LiveGameFlow.Running.Watch != null && LiveGameFlow.Running.Watch.Viewer != null ? LiveGameFlow.Running.Watch.Viewer.Playback : null;
            if (playback == null) return;
            _held = on;
            playback.Playing = !on;
        }

        private void Update()
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story || GameSession.Current.Phase != GamePhase.Playing) return;
            if (_hud == null) _hud = FindAnyObjectByType<BattleHud>();
            // (His breath, held: X, or the pad's left shoulder. In a battle the key draws up a wedge; here nobody is commanded.)
            StoryHost.Wire.Hold = view.Air != null && view.Choose == null && !view.Down && (_hud == null || !_hud.PauseOpen) && Application.isFocused
                && ((Keyboard.current != null && Keyboard.current.xKey.isPressed) || (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed));
            bool paused = _hud != null && _hud.PauseOpen;
            if (paused) return;
            bool choosing = view.Choose != null && !_sent;
            Hold(choosing);
            if (view.Choose == null) _sent = false;
            if (view.Down) { _liftAt = 0f; _even = 0; _downLast = Time.unscaledTime; }
            else if (_liftAt == 0f)
            {
                _even = Time.unscaledDeltaTime < Even ? _even + 1 : 0;
                if (_even >= EvenFrames || Time.unscaledTime - _downLast > BlackMost) _liftAt = Time.unscaledTime;
            }
            if (view.Dark > 0.9 && _lineAt < 0f && view.Choose == null) _lineAt = Time.unscaledTime;
            if (!choosing && view.Ended == null) return;

            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            Mouse mouse = Mouse.current;
            bool go = (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            bool click = (mouse != null && mouse.leftButton.wasPressedThisFrame) || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (Time.unscaledTime - _pageAt < 0.35f) return;
            if (view.Ended != null)
            {
                if (!go && !click) return;
                _pageAt = Time.unscaledTime;
                if (_page < Ending(view).Count - 1) { _page++; return; }
                if (_left) return;
                _left = true;
                StoryHost.Forget(Story);
                if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
                return;
            }
            int lore = Lines("card.lore").Count;
            if (_page < lore)
            {
                if (go || click) { _page++; _pageAt = Time.unscaledTime; }
                return;
            }
            float side = pad != null ? pad.leftStick.ReadValue().x + (pad.dpad.right.isPressed ? 1f : 0f) - (pad.dpad.left.isPressed ? 1f : 0f) : 0f;
            int move = (keys != null && (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) ? 1 : 0) - (keys != null && (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) ? 1 : 0);
            if (Mathf.Abs(side) > 0.5f) { if (!_stick) move += side > 0f ? 1 : -1; _stick = true; } else _stick = false;
            _pick = Mathf.Clamp(_pick + move, 0, view.Choose.Length - 1);
            if (click)
            {
                Vector2 at = mouse != null && mouse.leftButton.wasPressedThisFrame ? mouse.position.ReadValue() : Touchscreen.current.primaryTouch.position.ReadValue();
                at.y = Screen.height - at.y;
                int hit = _boxes.FindIndex(b => b.Contains(at));
                if (hit < 0) return;
                _pick = hit;
                go = true;
            }
            if (!go) return;
            StoryHost.Wire.RequestWho(view.Choose[_pick]);
            _sent = true;
            _page = 0;
            Hold(false);
        }

        private void Styles(float scale)
        {
            int key = Mathf.RoundToInt(scale * 100) * 2 + (Chinese ? 1 : 0);
            if (_title != null && key == _styled) return;
            _styled = key;
            // (the menu title's serif, in either language, warm on the black)
            Font font = Hacs.Menu.UI.StoryFonts.Serif(Chinese);
            float larger = scale * Hacs.Menu.UI.StoryFonts.Larger(Chinese);
            GUIStyle Make(int size, TextAnchor anchor, float grey, bool wrap = true) =>
                new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.RoundToInt(size * larger), alignment = anchor, wordWrap = wrap, normal = { textColor = new Color(grey, grey * 0.93f, grey * 0.8f) } };
            _title = Make(34, TextAnchor.LowerCenter, 0.86f);
            _small = Make(15, TextAnchor.MiddleCenter, 0.5f);
            _text = Make(21, TextAnchor.MiddleCenter, 0.88f);
            _teach = Make(17, TextAnchor.MiddleCenter, 0.72f);
            _choice = Make(22, TextAnchor.UpperCenter, 0.9f);
            _note = Make(15, TextAnchor.UpperCenter, 0.66f);
        }

        private void Shade(Rect r, float alpha)
        {
            Color keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, _black);
            GUI.color = keep;
        }

        private void OnGUI()
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story || GameSession.Current.Phase != GamePhase.Playing || Event.current.type != EventType.Repaint) return;
            if (_hud != null && _hud.PauseOpen) return;
            float w = Screen.width, h = Screen.height, scale = Mathf.Max(1f, h / 720f), now = Time.unscaledTime, wide = Mathf.Min(w * 0.72f, 860f * scale), left = (w - wide) / 2f;
            Styles(scale);
            if (_black == null) { _black = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave }; _black.SetPixel(0, 0, Color.black); _black.Apply(); }
            GUI.depth = -950;
            var all = new Rect(0, 0, w, h);
            if (view.Ended != null)
            {
                Shade(all, 1f);
                List<string> lines = Ending(view);
                if (lines.Count > 0) GUI.Label(new Rect(left, h * 0.3f, wide, h * 0.36f), lines[Mathf.Min(_page, lines.Count - 1)], _text);
                if (now - _pageAt > 1.5f) GUI.Label(new Rect(0, h * 0.84f, w, 32f * scale), Say("card.tap") ?? "", _small);
                return;
            }
            if (view.Choose != null && !_sent)
            {
                List<string> lore = Lines("card.lore");
                if (_page < lore.Count)
                {
                    // (nothing of the room yet but its coals behind the words)
                    Shade(all, 0.82f);
                    if (_page == 0)
                    {
                        GUI.Label(new Rect(0, h * 0.13f, w, 30f * scale), Say("card.kicker") ?? "", _small);
                        GUI.Label(new Rect(0, h * 0.17f, w, 62f * scale), Say("card.title") ?? "", _title);
                    }
                    GUI.Label(new Rect(left, h * 0.36f, wide, h * 0.3f), lore[_page], _text);
                    GUI.Label(new Rect(0, h * 0.84f, w, 32f * scale), Say(_page == 0 ? "card.begin" : "card.tap") ?? "", _small);
                    return;
                }
                Shade(all, 0.62f);
                GUI.Label(new Rect(left, h * 0.18f, wide, h * 0.18f), Say("card.choice") ?? "", _text);
                _boxes.Clear();
                float each = wide / view.Choose.Length;
                for (int i = 0; i < view.Choose.Length; i++)
                {
                    var box = new Rect(left + each * i + 10f * scale, h * 0.44f, each - 20f * scale, h * 0.34f);
                    _boxes.Add(box);
                    Shade(box, i == _pick ? 0.75f : 0.4f);
                    Color keep = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, i == _pick ? 1f : 0.5f);
                    GUI.Label(new Rect(box.x, box.y + 14f * scale, box.width, 42f * scale), Say("card.who." + view.Choose[i]) ?? view.Choose[i], _choice);
                    GUI.Label(new Rect(box.x + 14f * scale, box.y + 62f * scale, box.width - 28f * scale, box.height - 70f * scale), Say("card.note." + view.Choose[i]) ?? "", _note);
                    GUI.color = keep;
                }
                return;
            }
            // (He is dead: the dark comes down with its line, and the night begins again from the last place he hid, or from the floor of the room.)
            if (view.Down)
            {
                if (_downAt < 0f) _downAt = now;
                float gone = now - _downAt;
                Shade(all, Mathf.Clamp01(gone / 1.6f));
                Color keep = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((gone - 0.8f) / 0.8f));
                // (what it was, plainly, and then the night's own line)
                string cause = view.Cause != null ? Say("say.death." + view.Cause) : null;
                GUI.Label(new Rect(left, h * 0.38f, wide, h * 0.26f), (cause != null ? cause + "\n\n" : "") + (Say("say.death") ?? ""), _text);
                GUI.color = keep;
                return;
            }
            _downAt = -1f;
            float over = _liftAt < 0f ? 0f : _liftAt == 0f ? 1f : 1f - (now - _liftAt) / LiftFor;
            if (_liftAt > 0f && over <= 0f) _liftAt = -1f;
            if (over > view.Dark) { Shade(all, over); return; }
            Edge(view, all);
            Teach(view, w, h, scale, now);
            if (view.Dark > 0.001)
            {
                Shade(all, (float)view.Dark);
                // (the line first, and gone before the black lifts)
                string line = view.Who == null || view.Deaths > 0 ? null : Say("card.dark." + view.Who);
                float since = _lineAt < 0f ? 0f : now - _lineAt;
                if (line == null || since > 6f) return;
                Color keep = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(since / 0.8f) * Mathf.Clamp01((6f - since) / 1.5f));
                GUI.Label(new Rect(left, h * 0.4f, wide, h * 0.2f), line, _text);
                GUI.color = keep;
            }
        }

        // ---- what he has of himself: the picture's edge -------------------------------------------------------------------------------------------

        private Texture2D _edge;
        private float _closing, _cold;

        // The edge of what he sees closes in as his held breath runs out and as somebody comes near him, and whitens with the cold.
        private void Edge(StoryView view, Rect all)
        {
            if (view.Choose != null) return;
            if (_edge == null)
            {
                const int size = 128;
                _edge = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.8f))));
                    }
                _edge.SetPixels32(pixels);
                _edge.Apply(false, true);
            }
            float near = double.IsInfinity(view.Nearest) ? 0f : Mathf.Clamp01(1f - (float)view.Nearest / 8f) * 0.45f;
            float breath = view.Air.HasValue ? Mathf.Pow(1f - Mathf.Clamp01((float)view.Air.Value), 1.5f) * 0.95f : 0f;
            float step = Time.unscaledDeltaTime;
            _closing = Mathf.MoveTowards(_closing, Mathf.Max(near, breath), step * 0.8f);
            _cold = Mathf.MoveTowards(_cold, Mathf.Clamp01(((float)view.Chill - 0.35f) / 0.65f) * 0.3f, step * 0.1f);
            Color keep = GUI.color;
            if (_cold > 0.004f) { GUI.color = new Color(0.72f, 0.82f, 1f, _cold); GUI.DrawTexture(all, _edge); }
            if (_closing > 0.004f) { GUI.color = new Color(0f, 0f, 0f, _closing); GUI.DrawTexture(all, _edge); }
            GUI.color = keep;
        }

        // ---- the keys, each told once ------------------------------------------------------------------------------------------------------------

        private const string TaughtKey = Hacs.Prefs.PrefKeys.Prefix + "story.taught";
        private const float TeachFor = 6.5f, TeachRest = 5f;
        private string _taught, _teaching;
        private float _teachAt = -100f, _crept, _openAt = -1f;

        private bool Untaught(string what) => _taught.IndexOf(" " + what + " ", System.StringComparison.Ordinal) < 0;

        // One quiet line at a time, when it is first of use to him, and never again: the whole list stands in the pause.
        private void Teach(StoryView view, float w, float h, float scale, float now)
        {
            if (view.Choose != null || view.Dark > 0.02 || view.Who == null) return;
            _taught ??= " " + PlayerPrefs.GetString(TaughtKey, "").Trim() + " ";
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool onPad = pad != null && pad.leftStick.ReadValue().sqrMagnitude > 0.04f;
            bool goes = onPad || (keys != null && (keys.wKey.isPressed || keys.aKey.isPressed || keys.sKey.isPressed || keys.dKey.isPressed));
            if (view.Low && goes) _crept += Time.unscaledDeltaTime;
            if (now - _teachAt > TeachFor + TeachRest || (_teaching != "breath" && view.Nearest < 6 && Untaught("breath")) || (view.TooLow && _teaching != "creep" && Untaught("creep")))
            {
                // (the first of them while he still lies where he woke: how he gets about at all)
                if (_openAt < 0f) _openAt = now;
                string next = view.Low && !goes && Untaught("go") ? (now - _openAt > 2.5f ? "go" : null)
                    : view.Nearest < 6 && view.Air != null && Untaught("breath") ? "breath"
                    : view.TooLow && Untaught("creep") ? "creep"
                    : view.Low && !goes && view.Nearest < 16 && Untaught("still") ? "still"
                    : !view.Low && goes && view.Nearest < 20 && Untaught("soft") ? "soft"
                    : view.Low && _crept > 2.5f && view.Nearest > 10 && Untaught("up") ? "up" : null;
                if (next != null)
                {
                    _teaching = next;
                    _teachAt = now;
                    _teachPad = onPad || (pad != null && keys != null && pad.lastUpdateTime > keys.lastUpdateTime) || keys == null;
                    _taught += next + " ";
                    PlayerPrefs.SetString(TaughtKey, _taught.Trim());
                }
            }
            float since = now - _teachAt;
            if (_teaching == null || since > TeachFor) return;
            string line = Say("teach." + _teaching + (_teachPad ? ".pad" : "")) ?? Say("teach." + _teaching);
            if (line == null) return;
            string key = _teaching == "soft" ? BattleHud.Book.KeyOf("quiet") : _teaching == "up" || _teaching == "creep" || _teaching == "go" ? BattleHud.Book.KeyOf("crawl") : "x";
            Color keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(since / 1.2f) * Mathf.Clamp01((TeachFor - since) / 1.5f));
            GUI.Label(new Rect(0, h * 0.86f, w, 34f * scale), line.Replace("{key}", string.IsNullOrEmpty(key) ? "" : char.ToUpperInvariant(key[0]) + key.Substring(1)), _teach);
            GUI.color = keep;
        }

        private bool _teachPad;

        private void OnDestroy()
        {
            if (_edge != null) Destroy(_edge);
            StoryHost.Wire.Hold = false;
            Hold(false);
            if (_black != null) Destroy(_black);
        }
    }
}
