using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// Who is who in a battle's crowd: each side's emblem over its general (src/generalmark.js), so that the man a side forms on is found, and the moment command passes is seen; and a
    /// thin ring in his side's colour at each man's feet (src/siderings.js), off until asked for. The colours and signs are the strength bar's. Neither is drawn in photo mode, in
    /// the replay, or in a story; the emblem fades out near the eye, and never stands over the man played.
    /// </summary>
    public sealed partial class BattleHud
    {
        private readonly GeneralMark[] _generalMarks = new GeneralMark[2];
        private SideRings _rings;

        /// <summary>The emblem over each general is shown (on at first), and the rings at the men's feet (off at first).</summary>
        public static bool GeneralsMarked { get; set; } = true;
        public static bool RingsShown { get; set; }

        private void BuildMarks()
        {
            for (int side = 0; side < 2; side++)
            {
                _generalMarks[side] = new GeneralMark(side == 0);
                _root.Insert(0, _generalMarks[side]);
            }
        }

        private void DropMarks()
        {
            _rings?.Destroy();
            _rings = null;
        }

        private void DrawMarks(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool over)
        {
            bool story = GameSession.Current.Request?.Mode == GameModeKeys.Story;
            bool on = r != null && r.Battle && r.BattleMode && !story && !over;
            FrameBuffer drawn = watch.Viewer.Drawn;
            Camera cam = watch.Viewer.ViewCamera;
            on &= drawn != null && cam != null && cam.pixelWidth > 0 && cam.pixelHeight > 0;
            RingsNow(on && RingsShown && !PauseOpen, bout, r, drawn, cam);
            int me = watch.Played ? watch.Pad.Player : -1;
            // (the picture fills the panel; this screen's frame stands inside a phone's safe area)
            Rect panel = _root.parent.layout, frame = _root.layout;
            for (int side = 0; side < 2; side++)
            {
                GeneralMark mark = _generalMarks[side];
                int man = on && GeneralsMarked && !PauseOpen ? General(bout, drawn, side) : -1;
                // (his own plate stands over him already while he is the man fought)
                bool plated = man >= 0 && man == _foeShown;
                Vector3 at = man >= 0 && man != me && !plated ? drawn.Particle(man, Hacs.Sim.P.Head) + Vector3.up * GeneralMarkRules.Lift : Vector3.zero;
                Vector3 seen = man >= 0 && man != me && !plated ? cam.WorldToScreenPoint(at) : Vector3.back;
                float strength = seen.z > 0f ? GeneralMarkRules.Strength(seen.z) : 0f;
                HudKit.Show(mark, strength > 0.01f);
                if (strength <= 0.01f) continue;
                mark.Of(side == 0 ? r.RedFaction : r.BlueFaction);
                mark.style.opacity = strength;
                float left = seen.x / cam.pixelWidth * panel.width - frame.x - GeneralMarkRules.Size / 2f, top = (cam.pixelHeight - seen.y) / cam.pixelHeight * panel.height - frame.y - GeneralMarkRules.Size;
                // (far off, he stands under the strength bar at the top of the picture: his mark just below the bar then, not behind it)
                Rect bar = _strength.layout;
                if (bar.width > 0f && left + GeneralMarkRules.Size > bar.xMin && left < bar.xMax && top < bar.yMax + 3f && top + GeneralMarkRules.Size > bar.yMin) top = bar.yMax + 3f;
                mark.style.left = left;
                mark.style.top = top;
            }
        }

        /// <summary>The man who leads the side now, up on his feet in the picture (-1: nobody).</summary>
        private static int General(LiveJsFrames bout, FrameBuffer drawn, int side)
        {
            for (int i = 0; i < bout.Hud.Named.Count; i++)
            {
                int man = bout.Hud.Named[i];
                if (man >= 0 && man < bout.FighterCount && man < drawn.FighterCount && bout.Fighter(man).Corner == side && bout.Hud.IsGeneral(man)
                    && FrameFlags.State(drawn.Flags[man]) != FrameFlags.Out) return man;
            }
            return -1;
        }

        private void RingsNow(bool on, LiveJsFrames bout, BattleReading r, FrameBuffer drawn, Camera cam)
        {
            if (!on) { _rings?.Hide(); return; }
            _rings ??= new SideRings();
            _rings.Draw(bout, drawn, r.Unseen, cam);
        }

        /// <summary>The kept choices put in force.</summary>
        internal static void ReadMarks()
        {
            GeneralsMarked = PlayerPrefs.GetString(PrefKeys.GeneralMarks, "on") != "off";
            RingsShown = PlayerPrefs.GetString(PrefKeys.SideRings, "off") == "on";
        }
    }

    /// <summary>A side's emblem on a dark field, edged in the side's colour and in its own shape (red a diamond, blue a shield); the plain sign where the side has no emblem.</summary>
    internal sealed class GeneralMark : VisualElement
    {
        private readonly bool _red;
        private string _faction;
        private bool _made;

        public GeneralMark(bool red)
        {
            _red = red;
            name = red ? "general-red" : "general-blue";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.width = style.height = GeneralMarkRules.Size;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.display = DisplayStyle.None;
            generateVisualContent += Draw;
        }

        public void Of(string faction)
        {
            if (_made && faction == _faction) return;
            _made = true;
            _faction = faction;
            Clear();
            VisualElement emblem = EmblemMarks.Make(faction, "banner", GeneralMarkRules.Size * 0.6f);
            if (emblem == null) return;
            emblem.style.marginRight = 0;
            emblem.style.color = HudKit.Side(_red);
            Add(emblem);
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 4f) return;
            Painter2D p = mgc.painter2D;
            void Shape(float grow)
            {
                Vector2 At(float x, float y) => new Vector2(r.center.x + r.width * grow * (x - 0.5f), r.center.y + r.height * grow * (y - 0.5f));
                p.BeginPath();
                if (_red)
                {
                    p.MoveTo(At(0.5f, -0.08f)); p.LineTo(At(1.08f, 0.5f)); p.LineTo(At(0.5f, 1.08f)); p.LineTo(At(-0.08f, 0.5f));
                }
                else
                {
                    p.MoveTo(At(0.06f, 0.04f)); p.LineTo(At(0.94f, 0.04f)); p.LineTo(At(0.94f, 0.5f));
                    p.BezierCurveTo(At(0.94f, 0.78f), At(0.7f, 0.94f), At(0.5f, 1f));
                    p.BezierCurveTo(At(0.3f, 0.94f), At(0.06f, 0.78f), At(0.06f, 0.5f));
                }
                p.ClosePath();
            }
            Shape(1f);
            p.fillColor = new Color(0.063f, 0.055f, 0.047f, 0.82f);
            p.Fill();
            p.lineJoin = LineJoin.Round;
            p.strokeColor = new Color(0.04f, 0.047f, 0.07f, 0.85f);
            p.lineWidth = 3.4f;
            p.Stroke();
            Shape(1f);
            p.strokeColor = HudKit.Side(_red);
            p.lineWidth = 1.8f;
            p.Stroke();
        }
    }
}
