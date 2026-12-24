using System;
using System.Collections;
using System.Globalization;
using Hacs.Viewer;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk portrait-KEY [-hacsKitLooks knight/8,knight/9] [-hacsKitsAt 6,14,24,36]</c>: pictures of a man of a battle by photo mode as the player has it: the battle held at each of
    /// those seconds, and of the men in those looks on their feet, the one a camera sees best taken whole, from the waist up, by his head, and at a foe. Nothing of the battle is changed.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private struct Sitting { public string Name; public float Away, Eye, Aim, Fov, Turn, Most; public bool Foe; }

        private static readonly Sitting[] Sittings =
        {
            new Sitting { Name = "whole", Away = 6.5f, Eye = 1.25f, Aim = 0.95f, Fov = 21f, Turn = 28f, Most = 45f },
            new Sitting { Name = "waist", Away = 3.4f, Eye = 1.5f, Aim = 1.3f, Fov = 20f, Turn = 20f, Most = 40f },
            new Sitting { Name = "helmet", Away = 2.2f, Eye = 1.72f, Aim = 1.64f, Fov = 16f, Turn = 30f, Most = 50f },
            new Sitting { Name = "fight", Away = 5f, Eye = 1.35f, Aim = 1.0f, Fov = 30f, Turn = 45f, Most = 80f, Foe = true },
        };

        private IEnumerator WalkPortrait(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            string[] looks = (Argument("-hacsKitLooks") ?? "knight/8,knight/9").Split(',');
            foreach (string at in (Argument("-hacsKitsAt") ?? "6,14,24,36").Split(','))
            {
                // (the battle's own seconds: it stands while a picture is taken)
                float when = float.Parse(at, CultureInfo.InvariantCulture);
                yield return Until(() => Watched == null || Watched.Playback.Time >= when, 600, "the battle at " + at + " s");
                yield return Step(key + " at " + at + " s", Portraits(_walkPath + "-" + at, looks), null);
            }
            yield return Home();
        }

        private IEnumerator Portraits(string name, string[] looks)
        {
            BattleHud hud = FindAnyObjectByType<BattleHud>();
            BattleViewer v = Watched;
            Expect(hud != null && v != null, "no battle to look at");
            hud.Photo = true;
            try
            {
                for (int i = 0; i < 4; i++) yield return null;
                hud.Quiet();
                int taken = 0;
                foreach (Sitting sitting in Sittings)
                {
                    if (!Best(v, looks, sitting, out int man, out Vector3 eye, out Vector3 aim)) { Line(name + "-" + sitting.Name + ": nobody clear"); continue; }
                    hud.PhotoStand(eye, aim, sitting.Fov);
                    yield return new WaitForSecondsRealtime(0.8f);
                    // (the men the camera has come to are made close on a worker)
                    for (float until = Time.realtimeSinceStartup + 12f; v.Bodies != null && v.Bodies.CloseWaiting > 0 && Time.realtimeSinceStartup < until;) yield return null;
                    yield return new WaitForSecondsRealtime(0.8f);
                    DressInputs dress = v.Source.Fighter(man).Dress;
                    Line(name + "-" + sitting.Name + ": man " + man + ", " + dress.Kind + "/" + (int)dress.Design);
                    yield return Shot(name + "-" + sitting.Name);
                    taken++;
                }
                Note(taken + " pictures");
            }
            finally { hud.Photo = false; }
        }

        // The man and the camera's side of him with nobody between or before the lens, room about him, his front turned as asked, and the picture's way across the armies (at a flank's
        // trees, not along the ranks).
        private static bool Best(BattleViewer v, string[] looks, Sitting sitting, out int man, out Vector3 eye, out Vector3 aim)
        {
            man = -1;
            eye = aim = Vector3.zero;
            int count = v.Source.FighterCount;
            var at = new Vector3[count];
            Vector3 red = Vector3.zero, blue = Vector3.zero;
            int reds = 0, blues = 0;
            for (int i = 0; i < count; i++)
            {
                at[i] = At(v, i, Hacs.Sim.P.Pelvis);
                if (v.Source.Fighter(i).Corner == 0) { red += at[i]; reds++; } else { blue += at[i]; blues++; }
            }
            Vector3 along = blue / Mathf.Max(1, blues) - red / Mathf.Max(1, reds);
            along.y = 0;
            along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right;
            float best = -1e6f;
            // (his front toward the sun, so that it is lit)
            Light sun = RenderSettings.sun;
            Vector3 lit = sun != null ? -sun.transform.forward : Vector3.zero;
            lit.y = 0;
            for (int i = 0; i < count; i++)
            {
                DressInputs dress = v.Source.Fighter(i).Dress;
                if (dress == null || FrameFlags.State(v.Drawn.Flags[i]) != FrameFlags.Up || FrameFlags.Mounted(v.Drawn.Flags[i])) continue;
                if (Array.IndexOf(looks, dress.Kind + "/" + ((int)dress.Design).ToString(CultureInfo.InvariantCulture)) < 0) continue;
                float feet = Mathf.Min(At(v, i, Hacs.Sim.P.LFoot).y, At(v, i, Hacs.Sim.P.RFoot).y);
                Vector3 head = At(v, i, Hacs.Sim.P.Head);
                if (head.y - feet < 1.35f) continue;   // (bent or going down)
                float room = 6f, foe = 6f;
                int against = -1;
                for (int j = 0; j < count; j++)
                {
                    if (j == i) continue;
                    float apart = Vector3.Distance(at[i], at[j]);
                    room = Mathf.Min(room, apart);
                    if (v.Source.Fighter(j).Corner != v.Source.Fighter(i).Corner && FrameFlags.State(v.Drawn.Flags[j]) == FrameFlags.Up) if (apart < foe) { foe = apart; against = j; }
                }
                if (sitting.Foe && (foe < 0.7f || foe > 3f)) continue;
                Vector3 front = Facing(v, i);
                for (int turn = -80; turn <= 80; turn += 8)
                {
                    if (Mathf.Abs(turn) > sitting.Most) continue;
                    Vector3 side = Quaternion.AngleAxis(turn, Vector3.up) * front;
                    Vector3 look = sitting.Name == "helmet" ? head : new Vector3(at[i].x, feet + sitting.Aim, at[i].z);
                    Vector3 stand = new Vector3(look.x, feet + sitting.Eye, look.z) + side * sitting.Away;
                    float score = Mathf.Min(room, 3f) * (sitting.Foe ? 0f : 0.8f) - Mathf.Abs(Mathf.Abs(turn) - sitting.Turn) / 40f + 1f * (1f - Mathf.Abs(Vector3.Dot(side, along))) + 1.5f * Vector3.Dot(front, lit) + 1f * Vector3.Dot(side, lit);
                    for (int j = 0; j < count && score > best; j++)
                    {
                        if (j == i) continue;
                        // (his foe belongs in that picture, beside him: only not between him and the lens)
                        bool his = sitting.Foe && j == against;
                        Vector3 off = at[j] - stand;
                        off.y = 0;
                        float ahead = Vector3.Dot(off, -side), across = (off + side * ahead).magnitude;
                        // (in the picture nearer than he is, or at the camera's shoulder)
                        if (off.magnitude < 0.9f || ahead > 0f && ahead < sitting.Away - 0.35f && across < (his ? 0.7f : 0.75f + ahead * Mathf.Tan(sitting.Fov * 0.5f * Mathf.Deg2Rad) * (sitting.Foe ? 1.1f : 1.8f))) score -= 50f;
                    }
                    if (score <= best) continue;
                    best = score;
                    man = i; eye = stand; aim = look;
                }
            }
            return man >= 0 && best > -40f;
        }
    }
}
