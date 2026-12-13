using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Hacs.Viewer.Showcase.Fx;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Lane 5 (light, shaders, effects): stills of the recorded fights at the battle camera (the viewer's own orbit camera, each fight in its place's look) with the
    /// combat effects running as the live game runs them (ImpactFx's sparks, chips and ground dust; the blood; the gun smoke and the weather), each frame rolled up to
    /// so what a blow threw is still in the air. Needs a graphics device (no -nographics); exits the editor itself:
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.FxCapture.Capture -captureOut DIR [-quality low|medium|high] [-only NAME] [-size WxH]
    /// </summary>
    public static class FxCapture
    {
        private const int Preroll = 50, Settle = 3;

        private sealed class Job
        {
            public string Name, Fight, Weather;
            public int Frame, Look = -1;
            public bool DemoShots;
        }

        /// <summary>The frame of the n-th event of one of <paramref name="kinds"/> (+ <paramref name="after"/>), else <paramref name="fallback"/>.</summary>
        private static int EventFrame(IFrameSource source, string[] kinds, int nth, int after, int fallback)
        {
            int seen = 0;
            foreach (FightEvent e in source.Events)
            {
                if (Array.IndexOf(kinds, e.Kind) < 0) continue;
                if (seen++ == nth) return Mathf.Min(source.FrameCount - 1, e.Frame + after);
            }
            return fallback;
        }

        public static void Capture()
        {
            string outDir = ShowcaseCapture.Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            int width = 1600, height = 900;
            string size = ShowcaseCapture.Argument("-size");
            if (size != null) { string[] wh = size.Split('x'); width = int.Parse(wh[0]); height = int.Parse(wh[1]); }
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;

            string[] catalogue = new string[viewer.ReplayCount];
            for (int i = 0; i < catalogue.Length; i++) catalogue[i] = viewer.ReplayName(i);

            var jobs = new Queue<Job>();
            jobs.Enqueue(new Job { Name = "fx1-duel-clash", Fight = "duel" });
            jobs.Enqueue(new Job { Name = "fx2-field-blow", Fight = "duel-field" });
            jobs.Enqueue(new Job { Name = "fx4-mounted-hooves", Fight = "mounted", Frame = 300 });
            jobs.Enqueue(new Job { Name = "fx5-sarhu-battle", Fight = "sarhu60", Frame = 420, DemoShots = true });
            jobs.Enqueue(new Job { Name = "fx6-sengoku-mist", Fight = "duel-sengoku" });
            jobs.Enqueue(new Job { Name = "fx7-field-rain", Fight = "duel-field", Weather = "rain" });
            jobs.Enqueue(new Job { Name = "fx8-sengoku-snow", Fight = "duel-sengoku", Weather = "snow" });
            string only = ShowcaseCapture.Argument("-only");
            if (only != null) { var kept = new Queue<Job>(); foreach (Job j in jobs) if (j.Name.Contains(only)) kept.Enqueue(j); jobs = kept; }

            string open = null;
            Job job = null;
            ImpactFx impact = null;
            int stage = 0, rolled = 0;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (job == null)
                {
                    if (jobs.Count == 0)
                    {
                        impact?.Destroy();
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        return false;
                    }
                    job = jobs.Dequeue();
                    stage = 0;
                }
                if (stage == 0)
                {
                    if (Array.IndexOf(catalogue, job.Fight) < 0) { Debug.LogWarning("[fx] no replay " + job.Fight); job = null; return true; }
                    if (open != job.Fight) { viewer.Open(Array.IndexOf(catalogue, job.Fight)); viewer.Playback.Playing = false; open = job.Fight; }
                    IFrameSource source = viewer.Source;
                    if (job.Frame == 0)
                        job.Frame = job.Name.Contains("blow")
                            ? EventFrame(source, new[] { "landed" }, 1, 3, source.FrameCount / 2)
                            : EventFrame(source, new[] { "clash", "deflect", "glance" }, 0, 2, source.FrameCount / 2);
                    director.SetLook(job.Look >= 0 ? job.Look : ShowcaseLooks.For(source));
                    director.SetShot(ShotKind.Orbit);
                    director.Dust?.Clear();
                    BeginJob(director, job);
                    impact?.Destroy();
                    impact = ImpactFx.Attach(director, null);
                    rolled = Mathf.Max(0, job.Frame - Preroll);
                    viewer.Playback.SeekFrame(rolled);
                    viewer.SnapCamera();
                    stage++;
                    return true;
                }
                if (rolled < job.Frame)
                {
                    rolled = Math.Min(job.Frame, rolled + 1);
                    viewer.Playback.SeekFrame(rolled);
                    viewer.DrawFrame();
                    impact.Update(viewer.Playback.Time, viewer.Drawn);
                    StepJob(director, job, rolled);
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                viewer.SnapCamera();
                viewer.DrawFrame();
                impact.Update(viewer.Playback.Time, viewer.Drawn);
                StepJob(director, job, rolled);
                viewer.ViewCamera.Render();
                var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, job.Name + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                Debug.Log("[fx] " + path + " frame " + job.Frame + " look " + director.Look + " struck " + impact.Struck + " grounded " + impact.Grounded + Report(director));
                EndJob(director, job);
                job = null;
                return true;
            });
        }

        // ---- the lane's own effects

        private static void BeginJob(ShowcaseDirector director, Job job)
        {
            WeatherFx.Forced = job.Weather;
            if (job.Weather != null) director.SetLook(director.Look); // (the look again, so the forced weather and its fog are put on)
            director.Smoke?.Clear();
        }

        /// <summary>
        /// The demonstration volley (fx5): the recorded fights carry no shot events (the replays predate them; needs/mac-fx.md), so each man holding a matchlock
        /// fires once in the roll-up, from his own muzzle in the drawn frame, through the same <see cref="GunSmoke.Add"/> a shot event takes.
        /// </summary>
        private static void StepJob(ShowcaseDirector director, Job job, int frame)
        {
            if (!job.DemoShots || director.Smoke == null) return;
            BattleViewer v = director.Viewer;
            FrameBuffer drawn = v.Drawn;
            if (drawn == null) return;
            int start = Mathf.Max(0, job.Frame - Preroll);
            for (int i = 0; i < drawn.FighterCount; i++)
            {
                if (!FrameFlags.HasMain(drawn.Flags[i]) || FrameFlags.State(drawn.Flags[i]) == FrameFlags.Out) continue;
                int kind = drawn.MainKind[i];
                if (kind >= v.Source.Weapons.Count || SmokeRules.KindOf(v.Source.Weapons[kind].Kind) == GunKind.None) continue;
                if (frame != start + 4 + (i * 7) % 30) continue;
                Vector3 way = Vector3.zero;
                Vector3 muzzle = GunSmoke.MuzzleOf(drawn, i, ref way);
                // (the recorded men carry their matchlocks shouldered; a man firing levels his: the demonstration fires level, toward the other side's middle)
                Vector3 foe = Vector3.zero; int foes = 0;
                for (int j = 0; j < drawn.FighterCount; j++) if (v.Source.Fighter(j).Corner != v.Source.Fighter(i).Corner && FrameFlags.State(drawn.Flags[j]) != FrameFlags.Out) { foe += drawn.Particle(j, Hacs.Sim.P.Pelvis); foes++; }
                if (foes > 0) { way = foe / foes - muzzle; way.y = 0f; }
                Debug.Log("[fx] demo shot " + i + " " + v.Source.Weapons[kind].Kind + " at " + muzzle.ToString("F1") + " way " + way.ToString("F2") + " seen at " + v.ViewCamera.WorldToViewportPoint(muzzle).ToString("F2"));
                director.Smoke.Add(new SmokeShot { Seconds = v.Playback.Time + v.Source.FrameSeconds * 0.5f, Muzzle = muzzle, Way = way, Kind = SmokeRules.KindOf(v.Source.Weapons[kind].Kind), Shooter = i });
            }
        }

        private static void EndJob(ShowcaseDirector director, Job job) { WeatherFx.Forced = null; }

        private static string Report(ShowcaseDirector director) =>
            " quality " + ShowcaseQuality.Choice.Quality + " reach " + (director.Quality != null ? director.Quality.Reach : -1f) + " scale " + (director.Quality != null ? director.Quality.Scale : -1f)
            + " smoke " + (director.Smoke != null ? director.Smoke.Fired + "/" + director.Smoke.CloudsNow : "-") + " weather " + (director.Weather != null ? director.Weather.Plan.Fall + " " + director.Weather.Now : "-");
    }
}
