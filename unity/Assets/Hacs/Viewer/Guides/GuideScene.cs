// What the battle tutorial's guides are laid from, read off the frame the viewer draws (not the sim): his gunners' middle, the spearmen's middle,
// the way their line faces, its half-width, where his general is. BattleWatch (Game/Tutorial/BattleTutorial.cs) works the same out on the sim's side
// (ShotCentre, EnemyCentre, EnemyFacing) but does not publish them; until it does, the viewer reads them from the men as drawn.
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer.Guides
{
    /// <summary>One man as the guides see him: his ground place (Unity x, z), his side (0 red, the player's; 1 blue), whether he is up, out, mounted.</summary>
    public struct GuideMan
    {
        public Vector2 At;
        public int Corner;
        public int State;
        public bool Mounted;

        public bool Up => State == FrameFlags.Up;
        public bool Out => State == FrameFlags.Out;
    }

    /// <summary>The field as the guides need it.</summary>
    public struct GuideField
    {
        public bool HasShot, HasEnemy, HasGeneral;
        public Vector2 ShotCentre, EnemyCentre, General;
        /// <summary>The way the spearmen's line faces (a unit, toward his gunners, or toward him with none).</summary>
        public Vector2 EnemyFacing;
        /// <summary>Half the spearmen's line's width (m), at least 2.</summary>
        public float Half;

        /// <summary>The way from his gunners to the spearmen (a unit): the range line's way.</summary>
        public Vector2 TowardEnemy => HasShot && HasEnemy && (EnemyCentre - ShotCentre).sqrMagnitude > 1e-6f ? (EnemyCentre - ShotCentre).normalized : Vector2.right;
    }

    public static class GuideScene
    {
        public const int Red = 0, Blue = 1;

        /// <summary>The men of <paramref name="frame"/> (their pelvis on the ground plane), <paramref name="info"/> their records; into <paramref name="into"/>.</summary>
        public static List<GuideMan> Men(FrameBuffer frame, System.Func<int, FighterInfo> info, int count, List<GuideMan> into)
        {
            into.Clear();
            int n = Mathf.Min(count, frame.FighterCount);
            for (int i = 0; i < n; i++)
            {
                int at = i * FrameBuffer.ParticleFloats + P.Pelvis * 3;
                byte flags = frame.Flags[i];
                into.Add(new GuideMan
                {
                    At = new Vector2(frame.Particles[at], frame.Particles[at + 2]),
                    Corner = info(i)?.Corner ?? -1,
                    State = FrameFlags.State(flags),
                    Mounted = FrameFlags.Mounted(flags),
                });
            }
            return into;
        }

        /// <summary>
        /// The field from the men (BattleWatch's reading, done on what is drawn): his gunners are his side's men on foot, not him, not out; the
        /// spearmen those of the other side still up. <paramref name="general"/> is the man played (−1: the first mounted man of his side).
        /// </summary>
        public static GuideField Read(IReadOnlyList<GuideMan> men, int general)
        {
            var field = new GuideField { Half = 2f };
            if (general < 0 || general >= men.Count)
            {
                general = -1;
                for (int i = 0; i < men.Count && general < 0; i++) if (men[i].Corner == Red && men[i].Mounted && !men[i].Out) general = i;
            }
            if (general >= 0) { field.HasGeneral = true; field.General = men[general].At; }
            Vector2 shot = Vector2.zero, enemy = Vector2.zero;
            int shots = 0, enemies = 0;
            for (int i = 0; i < men.Count; i++)
            {
                GuideMan man = men[i];
                if (man.Corner == Red && i != general && !man.Mounted && !man.Out) { shot += man.At; shots++; }
                else if (man.Corner == Blue && man.Up) { enemy += man.At; enemies++; }
            }
            if (shots > 0) { field.HasShot = true; field.ShotCentre = shot / shots; }
            if (enemies > 0) { field.HasEnemy = true; field.EnemyCentre = enemy / enemies; }
            // (battletutorial.js enemyFacing: from their middle toward his gunners', or toward him with none left)
            field.EnemyFacing = new Vector2(-1, 0);
            if (field.HasEnemy && (field.HasShot || field.HasGeneral))
            {
                Vector2 to = field.HasShot ? field.ShotCentre : field.General;
                Vector2 d = to - field.EnemyCentre;
                field.EnemyFacing = d.sqrMagnitude > 1e-6f ? d.normalized : new Vector2(-1, 0);
            }
            if (field.HasEnemy)
            {
                var left = new Vector2(-field.EnemyFacing.y, field.EnemyFacing.x);
                for (int i = 0; i < men.Count; i++)
                    if (men[i].Corner == Blue && men[i].Up) field.Half = Mathf.Max(field.Half, Mathf.Abs(Vector2.Dot(men[i].At - field.EnemyCentre, left)));
            }
            return field;
        }
    }
}
