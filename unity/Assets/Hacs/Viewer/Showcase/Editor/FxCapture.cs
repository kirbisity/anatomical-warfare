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
            // (round 2: the sun lifted for the ring's shadow; a ford put across the fight with a plain water surface; a burning house off the fight)
            public float SunElevation;
            public ShotKind Shot = ShotKind.Orbit;
            public bool Ford, Blaze;
            // (round 6: the camera put close on a blood decal shown at the frame: "mark" (a wound on a man) or "pool")
            public string Aim;
            // (round 7: the battle camera kept within a few metres of the most wounded man through the roll-up: marks are drawn on men within
            // ShowcaseBlood.MarksFar (28 m) of the camera, and a battle's own camera stands further off)
            public bool Near;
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
            ImpactFx.Whole = true; // (a still's frame: the impact plan built whole, round 4)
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
            jobs.Enqueue(new Job { Name = "fx3-colosseum-clash", Fight = "duel-colosseum" });
            jobs.Enqueue(new Job { Name = "fx4-mounted-hooves", Fight = "mounted", Frame = 300 });
            jobs.Enqueue(new Job { Name = "fx5-sarhu-battle", Fight = "sarhu60-shots", Frame = 420, DemoShots = true });
            jobs.Enqueue(new Job { Name = "fx6-sengoku-mist", Fight = "duel-sengoku" });
            jobs.Enqueue(new Job { Name = "fx7-field-rain", Fight = "duel-field", Weather = "rain" });
            jobs.Enqueue(new Job { Name = "fx8-sengoku-snow", Fight = "duel-sengoku", Weather = "snow" });
            jobs.Enqueue(new Job { Name = "fx9-ring-sun45", Fight = "duel", SunElevation = 45f });
            jobs.Enqueue(new Job { Name = "fx10-field-night-torches", Fight = "duel-field", Look = 3 });
            jobs.Enqueue(new Job { Name = "fx11-mounted-ford", Fight = "mounted", Frame = 300, Ford = true });
            jobs.Enqueue(new Job { Name = "fx12-field-ford-blow", Fight = "duel-field", Ford = true });
            jobs.Enqueue(new Job { Name = "fx13-sengoku-night-ash-blaze", Fight = "duel-sengoku", Look = 3, Weather = "ash", Blaze = true });
            jobs.Enqueue(new Job { Name = "fx14-colosseum-blow", Fight = "duel-colosseum" });
            jobs.Enqueue(new Job { Name = "fx15-colosseum-close-blow", Fight = "duel-colosseum", Shot = ShotKind.LowClose });
            jobs.Enqueue(new Job { Name = "fx16-colosseum-wound", Fight = "duel-colosseum", Aim = "mark" });
            jobs.Enqueue(new Job { Name = "fx17-sarhu-wound", Fight = "sarhu60", Aim = "mark", Frame = 800, Near = true });
            jobs.Enqueue(new Job { Name = "fx18-sarhu-pool", Fight = "sarhu60", Aim = "pool", Frame = 120 });
            jobs.Enqueue(new Job { Name = "fx19-sarhu-pool-later", Fight = "sarhu60", Aim = "pool", Frame = 360 });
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
                    // (each hand's mesh made on the frame that asks for it, not on a worker: the same frame shows the same hands in every run)
                    if (viewer.Figures?.HandsFeet != null) viewer.Figures.HandsFeet.Background = false;
                    IFrameSource source = viewer.Source;
                    // (round 2: a fight whose record carries its volleys (v14 shots) is caught just after its last shot, the clouds of all of them in the air)
                    if (job.DemoShots)
                    {
                        // (the last gun's: a bow's shot raises no smoke, and a hand gun's cloud is gone in its linger)
                        int lastGun = -1;
                        foreach (FightEvent e in source.Events) if (e.Kind == FightShots.ShotKind && SmokeRules.KindOf(e.Text) != GunKind.None) lastGun = e.Frame;
                        if (lastGun >= 0) job.Frame = Mathf.Min(source.FrameCount - 1, lastGun + 30);
                    }
                    if (job.Frame == 0 && job.Aim != null) job.Frame = source.FrameCount * 3 / 4;
                    if (job.Frame == 0)
                        job.Frame = job.Name.Contains("blow")
                            ? EventFrame(source, new[] { "landed" }, 1, 3, source.FrameCount / 2)
                            : EventFrame(source, new[] { "clash", "deflect", "glance" }, 0, 2, source.FrameCount / 2);
                    director.SetLook(job.Look >= 0 ? job.Look : ShowcaseLooks.For(source));
                    director.SetShot(job.Shot);
                    director.Dust?.Clear();
                    BeginJob(director, job);
                    if (job.Near)
                    {
                        _placeWas = viewer.AfterCameraPlaced;
                        Action<BattleViewer> placeWas = _placeWas;
                        viewer.AfterCameraPlaced = v => { NearWounded(director, v); placeWas?.Invoke(v); };
                    }
                    // (round 2: the director strikes a replay's impacts itself when no cut plays it; the capture reads its)
                    impact = null;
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
                    impact = director.ImpactFx;
                    StepJob(director, job, rolled);
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                viewer.SnapCamera();
                viewer.DrawFrame();
                impact = director.ImpactFx;
                StepJob(director, job, rolled);
                string aimed = job.Aim != null ? AimAtBlood(viewer.ViewCamera, job.Aim, target, outDir, job.Name) : "";
                if (job.Near)
                {
                    var bp = director.BloodFx?.Player;
                    int wounded = 0, marks = 0;
                    if (bp != null) foreach (var m in bp.Marks) if (m.Count > 0) { wounded++; marks += m.Count; }
                    int landed = 0, marked = 0, first = -1;
                    if (bp != null)
                        foreach (var e in bp.Wounds.Events)
                            if (e.Kind == "landed") { landed++; if (e.Point != null && !string.IsNullOrEmpty(e.Target)) { marked++; if (first < 0) first = e.Frame; } }
                    aimed += " | near man " + _nearMan + ", " + wounded + " men with " + marks + " marks; the record: " + landed + " blows landed, " + marked + " with a point and a target, the first at frame " + first;
                }
                viewer.ViewCamera.Render();
                var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, job.Name + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                Debug.Log("[fx] " + path + " frame " + job.Frame + " look " + director.Look + " struck " + (impact != null ? impact.Struck : -1) + " grounded " + (impact != null ? impact.Grounded : -1) + " sweat " + (director.Hits != null ? director.Hits.Sweated : -1) + Report(director) + aimed);
                if (ShowcaseCapture.Argument("-diag") != null) Diagnose(director);
                EndJob(director, job);
                job = null;
                return true;
            });
        }

        /// <summary>
        /// Round 6: the camera put close on the blood decals of <paramref name="kind"/> ("mark" or "pool") that are shown (on and not parked under the
        /// ground), so a still shows whether the projectors draw: the widest first. Read from the projectors by name (FindObjectsOfTypeAll: the blood's are DontSave, which FindObjectsByType skips), so it works on any version of the blood.
        /// </summary>
        private static string AimAtBlood(Camera camera, string kind, RenderTexture target, string outDir, string name)
        {
            string prefix = kind == "pool" ? "pool cell" : "mark ";
            var shown = new List<UnityEngine.Rendering.Universal.DecalProjector>();
            foreach (var p in Resources.FindObjectsOfTypeAll<UnityEngine.Rendering.Universal.DecalProjector>())
                if (p.isActiveAndEnabled && p.name.StartsWith(prefix) && p.transform.position.y > -1000f && p.fadeFactor > 0f) shown.Add(p);
            if (shown.Count == 0) return " | aim " + kind + ": none shown";
            // (the widest first: a still of the biggest pool or wound the frame has)
            shown.Sort((a, b) => (b.size.x * b.size.y).CompareTo(a.size.x * a.size.y));
            var b = new System.Text.StringBuilder(" | aim " + kind + ": " + shown.Count + " shown");
            // (each of the widest few its own still, name-1, name-2 ...: a wound may sit behind a shield from one side; the widest last, for the job's own still)
            for (int k = Mathf.Min(3, shown.Count - 1); k >= 0; k--)
            {
                var p = shown[k];
                Vector3 at = p.transform.position, into = p.transform.forward;
                float reach = Mathf.Max(p.size.x, p.size.y);
                Vector3 from = kind == "pool"
                    ? at + Vector3.up * Mathf.Max(0.8f, reach * 2.2f) + new Vector3(0f, 0f, -Mathf.Max(0.5f, reach * 1.4f))
                    : at - into * Mathf.Max(0.35f, reach * 3f) + Vector3.up * 0.05f;
                camera.transform.position = from;
                camera.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up);
                b.Append("; ").Append(k + 1).Append(' ').Append(p.name).Append(" at ").Append(at.ToString("F2")).Append(" size ").Append(p.size.ToString("F2"));
                if (k == 0) break;
                camera.Render();
                var shot = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, name + "-" + (k + 1) + ".png"), shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
            }
            return b.ToString();
        }

        // ---- the lane's own effects

        private static GameObject _water;
        private static bool _blazed;

        private static void BeginJob(ShowcaseDirector director, Job job)
        {
            // (-round1: the "before" of round 2: no fire, splashes, puffs or ash, as round 1 drew them)
            bool round1 = ShowcaseCapture.Argument("-round1") != null;
            if (director.Fire != null) director.Fire.On = !round1;
            if (director.Splash != null) director.Splash.On = !round1;
            if (director.Hits != null) director.Hits.On = !round1;
            ShowcaseDirector.ReplayImpacts = !round1;
            WeatherFx.Forced = round1 && job.Weather == "ash" ? null : job.Weather;
            if (job.Weather != null) director.SetLook(director.Look); // (the look again, so the forced weather and its fog are put on)
            director.Smoke?.Clear();
        }

        /// <summary>
        /// The demonstration volley (fx5), a fallback only: a record with shot events (v14) smokes its own volleys; one without (an old replay) has each man holding a matchlock
        /// fires once in the roll-up, from his own muzzle in the drawn frame, through the same <see cref="GunSmoke.Add"/> a shot event takes.
        /// </summary>
        private static void StepJob(ShowcaseDirector director, Job job, int frame)
        {
            if (job.SunElevation > 0f && RenderSettings.sun != null)
            {
                Vector3 e = RenderSettings.sun.transform.eulerAngles;
                RenderSettings.sun.transform.rotation = Quaternion.Euler(job.SunElevation, e.y, 0f);
            }
            if ((job.Ford || job.Blaze) && _water == null && _blazed == false && director.Viewer.Drawn != null)
            {
                FrameBuffer d = director.Viewer.Drawn;
                Vector3 c = Vector3.zero; int n = 0;
                for (int i = 0; i < d.FighterCount; i++) if (FrameFlags.State(d.Flags[i]) != FrameFlags.Out) { c += d.Particle(i, Hacs.Sim.P.Pelvis); n++; }
                if (n > 0) c /= n;
                float ground = ShowcaseDirector.GroundAt(c);
                if (job.Ford)
                {
                    // a ford 16 m across the fight and 60 m along it, 0.3 m deep, its surface a flat sheet of still water (the place lane draws the real one)
                    float surface = ground + 0.1f;
                    SplashFx.Forced = new Ford(new Vector3(c.x - 8f, surface, c.z - 30f), new Vector3(c.x + 8f, surface, c.z + 30f), 0.3f);
                    _water = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    _water.name = "Capture ford";
                    UnityEngine.Object.DestroyImmediate(_water.GetComponent<Collider>());
                    _water.transform.position = new Vector3(c.x, surface, c.z);
                    _water.transform.localScale = new Vector3(1.6f, 1f, 6f);
                    var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
                    m.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.2f, 0.72f)); m.SetFloat("_Smoothness", 0.93f);
                    _water.GetComponent<MeshRenderer>().sharedMaterial = m;
                }
                if (job.Blaze && director.Fire != null) { director.Fire.AddBlaze(new Vector3(c.x + 9f, ground, c.z + 7f), 7f); _blazed = true; }
            }
            if (!job.DemoShots || director.Smoke == null) return;
            BattleViewer v = director.Viewer;
            // (round 2: the record's own volleys (v14 shots) drive the smoke; the demonstration is only a fallback for a record without them)
            foreach (FightEvent e in v.Source.Events) if (e.Kind == FightShots.ShotKind) return;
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

        /// <summary>The light's state for a still (the ring's missing sun shadow, round 2): the sun, the shadow settings, and what stands round the fight.</summary>
        private static void Diagnose(ShowcaseDirector director)
        {
            var b = new System.Text.StringBuilder("[fx diag] ");
            Light sun = RenderSettings.sun;
            if (sun != null) b.Append("sun ").Append(sun.enabled).Append(" i ").Append(sun.intensity.ToString("F2")).Append(" shadows ").Append(sun.shadows).Append(" strength ").Append(sun.shadowStrength.ToString("F2"))
                .Append(" elev ").Append((-sun.transform.forward.y * Mathf.Rad2Deg).ToString("F1")).Append(" dir ").Append(sun.transform.forward.ToString("F2")).Append(" cull ").Append(sun.cullingMask).Append(" layer-mask ").Append(sun.renderingLayerMask);
            if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                b.Append(" | urp ").Append(urp.name).Append(" dist ").Append(urp.shadowDistance).Append(" casc ").Append(urp.shadowCascadeCount).Append(" res ").Append(urp.mainLightShadowmapResolution).Append(" depthBias ").Append(urp.shadowDepthBias).Append(" normalBias ").Append(urp.shadowNormalBias);
            Camera cam = director.Viewer.ViewCamera;
            b.Append(" | cam ").Append(cam.transform.position.ToString("F1")).Append(" renderShadows ").Append(UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderShadows);
            b.Append(" | ambient ").Append(RenderSettings.ambientMode).Append(" ").Append(RenderSettings.ambientSkyColor).Append(" fog ").Append(RenderSettings.fogDensity.ToString("F4"));
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) b.Append(" | light ").Append(l.name).Append(' ').Append(l.type).Append(' ').Append(l.enabled && l.gameObject.activeInHierarchy).Append(" i ").Append(l.intensity.ToString("F2")).Append(" sh ").Append(l.shadows);
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.bounds.SqrDistance(Vector3.zero) > 25f) continue;
                b.Append(" | mr ").Append(r.name).Append(' ').Append(r.sharedMaterial != null ? r.sharedMaterial.shader.name : "null").Append(" recv ").Append(r.receiveShadows).Append(" cast ").Append(r.shadowCastingMode).Append(" layer ").Append(r.gameObject.layer);
            }
            Debug.Log(b.ToString());
        }

        private static Action<BattleViewer> _placeWas;
        private static int _nearMan = -1;

        /// <summary>Round 7: the camera put 3.5 m off the man with the most blood marks (before the showcase places its effects, which read it).</summary>
        private static void NearWounded(ShowcaseDirector director, BattleViewer v)
        {
            var player = director.BloodFx?.Player;
            FrameBuffer drawn = v.Drawn;
            if (player == null || drawn == null) return;
            int best = -1;
            for (int man = 0; man < player.Marks.Length && man < drawn.FighterCount; man++)
                if (player.Marks[man].Count > 0 && FrameFlags.State(drawn.Flags[man]) != FrameFlags.Out && (best < 0 || player.Marks[man].Count > player.Marks[best].Count)) best = man;
            _nearMan = best;
            if (best < 0) return;
            Vector3 pelvis = drawn.Particle(best, Hacs.Sim.P.Pelvis);
            Vector3 from = pelvis + new Vector3(0f, 1.2f, -3.5f);
            v.ViewCamera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(pelvis - from, Vector3.up));
        }

        private static void EndJob(ShowcaseDirector director, Job job)
        {
            if (job.Near && _placeWas != null) { director.Viewer.AfterCameraPlaced = _placeWas; _placeWas = null; }
            WeatherFx.Forced = null;
            SplashFx.Forced = null;
            if (_water != null) { UnityEngine.Object.DestroyImmediate(_water.GetComponent<MeshRenderer>().sharedMaterial); UnityEngine.Object.DestroyImmediate(_water); _water = null; }
            director.Fire?.ClearBlazes();
            _blazed = false;
            director.Splash?.Clear();
            director.Hits?.Clear();
        }

        private static string Report(ShowcaseDirector director) =>
            " quality " + ShowcaseQuality.Choice.Quality + " reach " + (director.Quality != null ? director.Quality.Reach : -1f) + " scale " + (director.Quality != null ? director.Quality.Scale : -1f)
            + " smoke " + (director.Smoke != null ? director.Smoke.Fired + "/" + director.Smoke.CloudsNow : "-") + " weather " + (director.Weather != null ? director.Weather.Plan.Fall + " " + director.Weather.Now : "-")
            + " fire " + (director.Fire != null ? director.Fire.Torches + "t/" + director.Fire.Blazes + "b/" + director.Fire.Alive : "-")
            + " splash " + (director.Splash != null ? director.Splash.Splashes + "/" + director.Splash.Alive : "-")
            + " hits " + (director.Hits != null ? director.Hits.Puffs + "/" + director.Hits.Landed + "l/" + director.Hits.Alive : "-");
    }
}
