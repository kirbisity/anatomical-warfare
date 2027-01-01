using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The card over the live scene while its fight loads: what is coming (place, title, its line), what is being done now with a bar that goes on, and how to leave. In the menus' own
    /// typeface and where the menu's card stood, so that the one goes over into the other.
    /// </summary>
    public sealed class LoadingCard : MonoBehaviour
    {
        private UIDocument _doc;
        private VisualElement _root, _fill, _way;
        private Label _doing;
        private float _shown;
        private int _vsync;
        private int _stage = -1;
        private bool _onPad;
        private Lang _lang;

        private void Awake()
        {
            _doc = gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = HudPanelScale.Load(gameObject);
            CjkFonts.Install(_doc.panelSettings);
            // (a panel of its own: it is the panel's order that puts it over the battle's screens, not the document's)
            _doc.panelSettings.sortingOrder = 100;
            Build();
            // (while it stands the fight is put up some of it a frame, so that the bar goes on and Esc is heard)
            LoadSteps.BudgetMs = FrameMs;
            // (no frame of the card waits for the display: a sixtieth lost after each piece would make the load a fifth longer)
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
        }

        /// <summary>How long a frame may build while the card stands (ms): a step begun just within it still ends by about a tenth of a second.</summary>
        public static double FrameMs = 30;

        private void OnDestroy()
        {
            LoadSteps.BudgetMs = 0;
            if (QualitySettings.vSyncCount == 0) QualitySettings.vSyncCount = _vsync;
            if (_doc != null && _doc.panelSettings != null) Destroy(_doc.panelSettings);
        }

        private string W(string key)
        {
            string word = HudWords.Of(_lang, key);
            return word != key || LiveLaunch.Words == null ? word : LiveLaunch.Words.T(key);
        }

        private void Build()
        {
            _lang = LiveTouch.Language();
            _onPad = PadDevice.Using;
            VisualElement top = _doc.rootVisualElement;
            top.Clear();
            top.styleSheets.Clear();
            var sheet = Resources.Load<StyleSheet>("BattleHud/BattleHud");
            if (sheet != null) top.styleSheets.Add(sheet);
            top.style.flexGrow = 1;
            _root = HudKit.Box(top, "bh", true);   // (a finger on it is its own: beneath it the fight's buttons may stand already)
            _root.name = "loading-card";
            _root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 1f);
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.Center;
            GameRequest request = GameSession.Current.Request;
            Line(request?.Kicker, 15, false);
            Label title = Line(request?.Title, 30, true);
            // (a story's title in the serif it is told in: StoryFonts)
            if (title != null && request.Mode == GameModeKeys.Story && StoryFonts.Serif(_lang == Lang.Zh) is Font serif)
            {
                title.style.unityFontDefinition = FontDefinition.FromFont(serif);
                title.style.fontSize = 30 * StoryFonts.Larger(_lang == Lang.Zh);
            }
            Line(request?.Line, 15, false);
            _doing = HudKit.Text(_root, "soft");
            _doing.style.fontSize = 15;
            _doing.style.marginTop = 26;
            VisualElement bar = HudKit.Box(_root, "");
            bar.style.width = 260;
            bar.style.height = 3;
            bar.style.marginTop = 10;
            bar.style.backgroundColor = new Color(0.925f, 0.898f, 0.827f, 0.14f);
            _fill = HudKit.Box(bar, "");
            _fill.style.height = 3;
            _fill.style.backgroundColor = HudKit.Gold;
            _way = HudKit.Box(_root, "row");
            _way.style.position = Position.Absolute;
            _way.style.bottom = 26;
            Label leave = HudKit.Text(_way, "muted", _onPad ? PadDevice.Say(HudWords.Of(_lang, "load.leavePad"), _lang) : HudWords.Of(_lang, "load.leave"));
            leave.style.fontSize = 14;
            HudKit.Show(_way, !Application.isMobilePlatform);
            _stage = -1;
        }

        private Label Line(string text, float size, bool title)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Label l = HudKit.Text(_root, title ? "" : "soft", text);
            l.style.fontSize = size;
            l.style.maxWidth = 720;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginBottom = 8;
            if (title) l.style.color = new Color(0.93f, 0.86f, 0.7f);
            return l;
        }

        // (what each part of the loading reaches on the bar; within a part it creeps on, so a long one is seen to go on)
        private static readonly float[] Reach = { 0.12f, 0.6f, 0.92f, 1f };
        private static readonly string[] Doing = { "load.place", "load.world", "load.men", "load.frame" };

        /// <summary>The part of the loading under way: 0 the scene, 1 the fight made, 2 its men dressed and its ground laid, 3 the first picture.</summary>
        public void Stage(int stage)
        {
            if (_onPad != PadDevice.Using || _lang != LiveTouch.Language()) Build();
            if (stage != _stage) { _stage = stage; HudKit.Set(_doing, W(Doing[stage])); }
            float from = stage == 0 ? 0f : Reach[stage - 1];
            _shown = Mathf.Max(_shown, from);
            // (the men and the ground, the long part, by what is done of it: LoadSteps; the others, waited for, creep)
            if (stage == 2) _shown = Mathf.Max(_shown, Mathf.Lerp(from, Reach[stage], LoadSteps.Share));
            else _shown += (Reach[stage] - _shown) * Mathf.Min(0.5f, Time.unscaledDeltaTime * 0.35f);
            _fill.style.width = Length.Percent(_shown * 100f);
        }
    }
}
