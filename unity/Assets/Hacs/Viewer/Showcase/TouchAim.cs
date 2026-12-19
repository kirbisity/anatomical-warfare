using UnityEngine;
using Hacs.Game.Host;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// mac/phone-controls: the page's tap on the man (touch.js's tap, fightui/target.js tapInWorld over fightUiPlaceOnHim), shared by the mouse's click
    /// (<see cref="LiveMouse"/>) and the finger's tap (<see cref="LiveTouch"/>). The man struck at is the one locked on, else in a duel the other, else
    /// in a battle the nearest enemy on his feet in front of the camera (control.js attackMark's man, as the viewer can tell it). His head, neck, pelvis
    /// and feet are put on the screen in the web's CSS px (the touch panel's units; a screen's px over <see cref="LiveMouse.DisplayScale"/>), where
    /// <see cref="FightUi.PlaceOnHim"/>'s thresholds are meant (a 70 px least figure), and the place it lands on goes into the keys as
    /// <see cref="HostPad.ClickKey"/>; the pad picks the move of his style that answers it (the weapon's blow for a man holding one). Off him it is
    /// nothing: the page pulses its ring and throws no blow (target.js: "off them, the ring pulses to show where to tap").
    /// </summary>
    public static class TouchAim
    {
        /// <summary>Hacs.Sim.P's order: 0 head, 1 neck, 8 pelvis, 13 and 14 the feet.</summary>
        public static readonly int[] Particles = { 0, 1, 8, 13, 14 };

        /// <summary>A battle's farthest man a tap can be meant for (m), as the page's charge pick: a man nearer than this.</summary>
        public const float BattleReach = 8f;

        /// <summary>The man struck at: the lock's, else in a duel the one not played, else the nearest up enemy in front (-1: none).</summary>
        public static int Foe(LiveJsFrames bout, FrameBuffer frame, int me, Camera cam)
        {
            if (bout == null || me < 0) return -1;
            if (bout.Status != null && bout.Status.Lock >= 0 && bout.Status.Lock != me) return bout.Status.Lock;
            if (bout.FighterCount == 2) return 1 - me;
            if (frame == null || cam == null || me >= frame.FighterCount) return -1;
            int mine = bout.Fighter(me).Corner;
            Vector3 at = frame.Particle(me, Hacs.Sim.P.Pelvis);
            int best = -1;
            float bestD = BattleReach;
            for (int i = 0; i < frame.FighterCount && i < bout.FighterCount; i++)
            {
                if (i == me || bout.Fighter(i).Corner == mine || FrameFlags.State(frame.Flags[i]) != FrameFlags.Up) continue;
                Vector3 p = frame.Particle(i, Hacs.Sim.P.Pelvis);
                if (cam.WorldToScreenPoint(p).z <= 0) continue;
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(at.x, at.z));
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// The foe's figure (head, neck, pelvis, two feet) on the screen in a space <paramref name="size"/> wide and high (top-left origin), into
        /// <paramref name="figure"/>; false if he is behind the camera.
        /// </summary>
        public static bool Figure(Camera cam, FrameBuffer frame, int foe, Vector2 size, Vector2[] figure)
        {
            if (cam == null || frame == null || foe < 0 || foe >= frame.FighterCount || cam.pixelWidth <= 0 || cam.pixelHeight <= 0) return false;
            for (int i = 0; i < Particles.Length; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(frame.Particle(foe, Particles[i]));
                if (s.z <= 0) return false;
                figure[i] = new Vector2(s.x / cam.pixelWidth * size.x, (cam.pixelHeight - s.y) / cam.pixelHeight * size.y);
            }
            return true;
        }

        /// <summary>Where a tap at <paramref name="tap"/> lands on <paramref name="figure"/> (both in web px, top-left origin), or null off him.</summary>
        public static FightUiPlace Place(Vector2 tap, Vector2[] figure)
        {
            if (figure == null || figure.Length < 5) return null;
            double[] P(Vector2 v) => new double[] { v.x, v.y };
            return FightUi.PlaceOnHim(P(tap), P(figure[0]), P(figure[1]), P(figure[2]), P(figure[3]), P(figure[4]));
        }

        /// <summary>The key a tap on <paramref name="place"/> goes out under (null for none).</summary>
        public static string KeyOf(FightUiPlace place) => place == null ? null : HostPad.ClickKey(place.Zone, place.Side);

        /// <summary>The ring's place on him (target.js update): between his neck and hips, 0.6 and 0.4; its size a fifth of his height, 22 to 54 px.</summary>
        public static Vector2 RingAt(Vector2[] figure) => figure[1] * 0.6f + figure[2] * 0.4f;

        public static float RingSize(Vector2[] figure) => Mathf.Clamp((Mathf.Max(figure[3].y, figure[4].y) - figure[0].y) * 0.2f, 22f, 54f);

        /// <summary>The zone's middle on him for its highlight: head, the body between neck and hips, legs between hips and feet; a side's a little across.</summary>
        public static Vector2 ZoneAt(FightUiPlace place, Vector2[] figure)
        {
            if (place == null) return RingAt(figure);
            float tall = Mathf.Max(70f, Mathf.Max(figure[3].y, figure[4].y) - figure[0].y);
            Vector2 mid = place.Zone == "head" ? figure[0] : place.Zone == "legs" ? (figure[2] + (figure[3] + figure[4]) * 0.5f) * 0.5f : (figure[1] + figure[2]) * 0.5f;
            return mid + new Vector2(place.Side * tall * 0.08f, 0f);
        }
    }
}
