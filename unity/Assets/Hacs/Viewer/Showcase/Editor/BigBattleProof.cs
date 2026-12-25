using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Lane 5, round 11: the player's large-battle proof (PlayerProof's <c>-hacsProof DIR -hacsBattle custom500 [-hacsSeconds n]</c>) run in the batch editor:
    /// the menu scene opened and Play entered, PlayerProof (which reads the same command line) does the rest and writes battle.txt; this quits the editor
    /// when it writes proof.ok or proof.failed, or battle.txt (or after <c>-proofTimeout</c> seconds, 900). A batch editor has no game view, so the cameras that draw to
    /// the screen draw into a <c>-proofSize</c> (1600x900) target instead: the frame times hold the render, as a player's do.
    /// <c>Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.BigBattleProof.Run -hacsProof DIR -hacsBattle custom500 -hacsSeconds 30 -lookQuality low</c>
    /// </summary>
    [InitializeOnLoad]
    public static class BigBattleProof
    {
        private const string Flag = "hacs.bigbattle.proof", StartedKey = "hacs.bigbattle.proof.started";
        private const string MenuScene = "Assets/Hacs/Menu/Scenes/Menu.unity";
        private static RenderTexture _target;

        static BigBattleProof()
        {
            if (SessionState.GetBool(Flag, false)) { SlowFrameProbe.Configure(); HudShots.Configure(); EditorApplication.update += Tick; }
        }

        public static void Run()
        {
            string dir = ShowcaseCapture.Argument("-hacsProof") ?? throw new ArgumentException("-hacsProof <dir> is required");
            if (ShowcaseCapture.Argument("-hacsBattle") == null) throw new ArgumentException("-hacsBattle <key> is required");
            Directory.CreateDirectory(dir);
            foreach (string old in new[] { "proof.ok", "proof.failed", "battle.txt" }) File.Delete(Path.Combine(dir, old));
            ShaderUtil.allowAsyncCompilation = false;
            // (round 26: -slowProbeDeep, the profiler's deep profile for the call sites under the live watch: times inflated, shares kept)
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-slowProbeDeep") >= 0) UnityEditorInternal.ProfilerDriver.deepProfiling = true;
            EditorSceneManager.OpenScene(MenuScene);
            SessionState.SetBool(Flag, true);
            SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                string dir = ShowcaseCapture.Argument("-hacsProof");
                double timeout = double.Parse(ShowcaseCapture.Argument("-proofTimeout") ?? "900", System.Globalization.CultureInfo.InvariantCulture);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartedKey, 0f) > timeout) { Debug.LogError("[bigproof] timed out"); Finish(1); return; }
                if (!Application.isPlaying) return;
                Aim();
                Stills(dir);
                SlowFrameProbe.Tick();
                // (round 31, -hudShots DIR: the HUD's and the menu's stills; the proof's end waits for them, and they end it)
                if (HudShots.On) { HudShots.Tick(_target); if (HudShots.Done) Finish(0); return; }
                // (round 33, -census: the managed heap the live battle holds when its battle.txt is written, after the seconds asked)
                if (!_censused && File.Exists(Path.Combine(dir, "battle.txt")) && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-census") >= 0) { _censused = true; LiveCensus(); }
                if (File.Exists(Path.Combine(dir, "proof.ok"))) Finish(0);
                else if (File.Exists(Path.Combine(dir, "proof.failed"))) Finish(1);
                // (the proof's last still waits for the end of a frame a batch editor never draws to a screen: battle.txt written 10 s ago is the end)
                else if (File.Exists(Path.Combine(dir, "battle.txt")) && (DateTime.Now - File.GetLastWriteTime(Path.Combine(dir, "battle.txt"))).TotalSeconds > 10) Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[bigproof] " + e);
                Finish(1);
            }
        }

        /// <summary>Every camera that draws to the screen draws into the target (a new camera of the live scene's is taken up as it comes).</summary>
        private static void Aim()
        {
            if (_target == null)
            {
                string[] size = (ShowcaseCapture.Argument("-proofSize") ?? "1600x900").Split('x');
                _target = new RenderTexture(int.Parse(size[0]), int.Parse(size[1]), 24) { name = "big battle proof target" };
            }
            foreach (Camera camera in Camera.allCameras)
                if (camera.targetTexture == null && camera.cameraType == CameraType.Game
                    && (!camera.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalCameraData data) || data.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base))
                    camera.targetTexture = _target;
        }

        // ---- (mac/crowdlooks) -proofStills 20,34: the target saved as a jpg so many seconds after the battle opened, with a line a man of how he is drawn
        private static double _opened = -1;
        private static int _still;

        private static void Stills(string dir)
        {
            string asked = ShowcaseCapture.Argument("-proofStills");
            if (asked == null || _target == null) return;
            BattleViewer viewer = BattleViewerOf();
            if (viewer == null || viewer.Source == null || viewer.Bodies == null) return;
            if (_opened < 0) _opened = EditorApplication.timeSinceStartup;
            // (-proofParts: after each still, the same view with the kit (helmets, weapons) left out, then with the armour left out, two frames apart: which
            // draw a shape belongs to; each with a close-up of the nearest dressed man's head)
            if (_detailPhase > 0)
            {
                // (-proofDetailAB: the same view a few frames on with the crowd's dresses at the other loft detail)
                if (++_partsWait < 3) return;
                _partsWait = 0;
                Capture(dir, viewer, _partsName + "-otherdetail", log: false);
                viewer.Bodies.SwapCrowdDetail();
                _detailPhase = 0;
                return;
            }
            if (_cutPhase > 0)
            {
                // (w4s, -proofCutAB: the same view a frame or two on with the crowd's painted heads and shoes drawn as before the renderer cut, a call a
                // template and a mesh a man)
                if (++_partsWait < 2) return;
                _partsWait = 0;
                Capture(dir, viewer, _partsName + "-before-cut", log: false);
                File.WriteAllText(Path.Combine(dir, _partsName + "-before-cut.calls.txt"), "renderer cut off: " + viewer.Heads?.CallsSaid() + "; " + viewer.Figures?.HandsFeet?.CallsSaid() + "\n");
                HeadRenderer.HeadBankOn = true;
                HandsFeetRenderer.ShoesByShape = true;
                _cutPhase = 0;
                return;
            }
            if (_facePhase > 0)
            {
                // (-proofFaces: the same view a few frames on with every crowd man in his painted head, the round before's)
                if (++_partsWait < 3) return;
                _partsWait = 0;
                Capture(dir, viewer, _partsName + "-painted", log: false);
                HeadRenderer.CrowdFacePixels = _faceWas;
                _facePhase = 0;
                return;
            }
            if (_partsPhase > 0)
            {
                if (++_partsWait < 3) return;
                _partsWait = 0;
                Capture(dir, viewer, _partsName + (_partsPhase == 1 ? "-nokit" : "-noarmour"), log: false);
                if (_partsPhase == 1) { DrawParts.Kit = true; DrawParts.Armour = false; _partsPhase = 2; }
                else { DrawParts.Armour = true; _partsPhase = 0; }
                return;
            }
            if (NearShot(dir, viewer)) return;
            string[] at = asked.Split(',');
            if (_still >= at.Length) return;
            double due = double.Parse(at[_still], System.Globalization.CultureInfo.InvariantCulture);
            if (EditorApplication.timeSinceStartup - _opened < due) return;
            string name = "still-" + at[_still].Trim() + "s";
            _still++;
            _focus = Focus(viewer);
            Capture(dir, viewer, name, log: true);
            // (mac/natural-edges, -proofOverview: the floor and its edges from two high corners, the battle's camera put back after)
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-proofOverview") >= 0) Overview(dir, viewer, name);
            // (mac/looks-w5, -proofNear kind[/design]: the camera a few metres from the nearest man of that outfit, for his head or his horse's tack)
            string nearKind = ShowcaseCapture.Argument("-proofNear");
            if (nearKind != null) { _nearName = name; _nearMan = NearestOf(viewer, nearKind); _nearWait = 0; }
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-proofParts") >= 0)
            {
                _partsName = name;
                _partsPhase = 1;
                _partsWait = 0;
                DrawParts.Kit = false;
            }
            else if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdDetailAB") >= 0)
            {
                _partsName = name;
                _detailPhase = 1;
                _partsWait = 0;
                viewer.Bodies.SwapCrowdDetail();
            }
            else if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-proofCutAB") >= 0)
            {
                _partsName = name;
                _cutPhase = 1;
                _partsWait = 0;
                HeadRenderer.HeadBankOn = false;
                HandsFeetRenderer.ShoesByShape = false;
            }
            else if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-proofFaces") >= 0)
            {
                _partsName = name;
                _facePhase = 1;
                _partsWait = 0;
                _faceWas = HeadRenderer.CrowdFacePixels;
                HeadRenderer.CrowdFacePixels = 0;
            }
        }

        // ---- (mac/looks-w5) -proofNear kind[/design] [-proofNearDistance m] [-proofNearAt head|horse] [-proofNearFrames n]: after each still, the battle's own camera moved for a
        // few frames to a few metres from the nearest man of that outfit kind (three-quarters to his face, or to his horse's head), so every choice the
        // viewer makes by the camera (culling, the heads' and the bodies' detail) is the near view's; name-near.jpg and a line of how his head was drawn

        private static Action<BattleViewer> _nearWas;
        private static BattleViewer _nearViewer;
        private static int _nearMan = -1, _nearWait;
        private static string _nearName;

        private static int NearestOf(BattleViewer viewer, string asked)
        {
            string[] parts = asked.Split('/');
            Camera camera = viewer.ViewCamera;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < viewer.Source.FighterCount; i++)
            {
                FighterInfo f = viewer.Source.Fighter(i);
                if (!viewer.Bodies.Lofted(i) || viewer.Bodies.Culled(i) || f.Dress?.Kind != parts[0]) continue;
                if (parts.Length > 1 && f.Dress.Design.ToString(System.Globalization.CultureInfo.InvariantCulture) != parts[1]) continue;
                if (ShowcaseCapture.Argument("-proofNearAt") == "horse" && f.Horse == null) continue;
                float d = (viewer.Drawn.Particle(i, Hacs.Sim.P.Head) - camera.transform.position).magnitude;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>Put the battle's camera by the near shot's man (run after the rig places it, before anything is drawn).</summary>
        private static void PlaceNear(BattleViewer v)
        {
            _nearWas?.Invoke(v);
            if (_nearMan < 0 || v.Drawn == null) return;
            FrameBuffer frame = v.Drawn;
            bool horse = ShowcaseCapture.Argument("-proofNearAt") == "horse";
            float distance = float.Parse(ShowcaseCapture.Argument("-proofNearDistance") ?? (horse ? "2.4" : "1.6"), System.Globalization.CultureInfo.InvariantCulture);
            Vector3 head = frame.Particle(_nearMan, Hacs.Sim.P.Head);
            Vector3 across = frame.Particle(_nearMan, Hacs.Sim.P.RShoulder) - frame.Particle(_nearMan, Hacs.Sim.P.LShoulder);
            Vector3 facing = -SimDrawn.Cross(across, Vector3.up).normalized * FaceSign;
            Vector3 side = SimDrawn.Cross(Vector3.up, facing).normalized;
            // (the horse's head: forward of the rider and down; the camera off his left, a little above)
            Vector3 aim = horse ? frame.Particle(_nearMan, Hacs.Sim.P.Pelvis) + facing * 0.95f + Vector3.down * 0.05f : head;
            Vector3 from = aim + (horse ? (facing * 0.7f - side * 0.7f).normalized : (facing * 0.8f + side * 0.6f).normalized) * distance + Vector3.up * (horse ? 0.35f : 0.15f);
            Transform t = v.ViewCamera.transform;
            t.position = from;
            t.LookAt(aim, Vector3.up);
            // (the showcase's depth of field, focused where the rig's camera looked, focused on him)
            foreach (UnityEngine.Rendering.Volume volume in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                if (volume.profile != null && volume.profile.TryGet(out UnityEngine.Rendering.Universal.DepthOfField dof)) dof.focusDistance.Override(Vector3.Distance(from, aim));
        }

        /// <summary>The near shot under way (true: this tick is its own); captured on the fourth tick (-proofNearFrames), then the camera given back to the rig.</summary>
        private static bool NearShot(string dir, BattleViewer viewer)
        {
            if (_nearMan < 0) return false;
            if (_nearViewer == null)
            {
                _nearViewer = viewer;
                _nearWas = viewer.AfterCameraPlaced;
                viewer.AfterCameraPlaced = PlaceNear;
            }
            // (-proofNearFrames n: held there n ticks first, 4 by default; more gives a crowd man's photo head, asked when he first came near, time to be made)
            if (++_nearWait < int.Parse(ShowcaseCapture.Argument("-proofNearFrames") ?? "4", System.Globalization.CultureInfo.InvariantCulture)) return true;
            _focus = _nearMan;
            Capture(dir, viewer, _nearName + "-near", log: false);
            FighterInfo f = viewer.Source.Fighter(_nearMan);
            HeadRenderer heads = viewer.Heads;
            File.WriteAllText(Path.Combine(dir, _nearName + "-near.txt"), "near: man " + _nearMan + " " + f.Name + ", " + (f.Dress != null ? f.Dress.Kind + "/" + f.Dress.Design : "no dress")
                + ", helm '" + f.Body?.Face?.HelmKind + "', crowd " + viewer.Bodies.CrowdMan(_nearMan) + ", template " + f.Template + ", head drawn here " + (heads != null && heads.Draws(_nearMan))
                + ", closed " + (heads != null && heads.Closed(_nearMan)) + ", photo head " + (heads != null && heads.CrowdFaceDrawn(_nearMan))
                + ", painted " + (heads != null && heads.HeadPainted(_nearMan)) + ", helmet drawn " + (viewer.Figures?.Helmets != null && viewer.Figures.Helmets.Draws(viewer.Source, _nearMan, viewer.Bodies))
                + ", helm colour " + f.Helm + ", horse " + (f.Horse != null ? f.Horse.Breed + "/" + f.Horse.Barding : "none") + "; " + heads?.CallsSaid() + "\n");
            viewer.AfterCameraPlaced = _nearWas;
            _nearViewer = null;
            _nearWas = null;
            _nearMan = -1;
            return true;
        }

        private static int _partsPhase, _partsWait, _facePhase, _detailPhase, _cutPhase, _focus = -1;
        private static double _faceWas;
        /// <summary>Which way the shoulders' cross turns: -proofFaceSign -1 flips it.</summary>
        private static float FaceSign => ShowcaseCapture.Argument("-proofFaceSign") == "-1" ? -1f : 1f;
        private static string _partsName;

        /// <summary>The battle's viewer: the live watch with the most men (the menu's backdrop fight has its own).</summary>
        private static BattleViewer BattleViewerOf()
        {
            BattleViewer best = null;
            foreach (var watch in UnityEngine.Object.FindObjectsByType<Hacs.Viewer.LiveWatch>(FindObjectsSortMode.None))
            {
                BattleViewer v = watch.Viewer;
                if (v == null || v.Source == null || v.Bodies == null) continue;
                if (best == null || v.Source.FighterCount > best.Source.FighterCount) best = v;
            }
            return best;
        }

        /// <summary>The nearest crowd man drawn in his dress whose head is on the screen, else the nearest man so; -1 none.</summary>
        private static int Focus(BattleViewer viewer)
        {
            Camera camera = viewer.ViewCamera;
            FrameBuffer frame = viewer.Drawn;
            if (camera == null || frame == null) return -1;
            int best = -1;
            double bestScore = double.MaxValue;
            // (-proofFocus kind: a man of that outfit kind first, as commoner: the kind whose men's colours differ most; female: a woman)
            string kind = ShowcaseCapture.Argument("-proofFocus");
            for (int i = 0; i < viewer.Source.FighterCount; i++)
            {
                if (!viewer.Bodies.Lofted(i) || viewer.Bodies.Culled(i)) continue;
                Vector3 head = frame.Particle(i, Hacs.Sim.P.Head);
                Vector3 v = camera.WorldToViewportPoint(head);
                if (v.z < 1.2f || v.x < 0.15f || v.x > 0.85f || v.y < 0.15f || v.y > 0.85f) continue;
                double score = v.z + (viewer.Bodies.CrowdDressOf(i) ? 0 : 100) + (kind == null || kind == "face" || viewer.Source.Fighter(i).Dress?.Kind == kind
                    || kind == "female" && viewer.Source.Fighter(i).Body != null && viewer.Source.Fighter(i).Body.Has(BodyRecord.Female) ? 0 : 1000);
                if (kind == "face")
                {
                    // (-proofFocus face: a crowd man with no helm, his face to the camera, nearest; in his photo head first where there are such)
                    FighterInfo f = viewer.Source.Fighter(i);
                    if (!viewer.Bodies.CrowdMan(i)) continue;
                    if (!string.IsNullOrEmpty(f.Body?.Face?.HelmKind)) score += 20;
                    Vector3 across = frame.Particle(i, Hacs.Sim.P.RShoulder) - frame.Particle(i, Hacs.Sim.P.LShoulder);
                    Vector3 facing = SimDrawn.Cross(across, Vector3.up).normalized * FaceSign;
                    Vector3 toCamera = (camera.transform.position - head).normalized;
                    if (Vector3.Dot(facing, toCamera) < 0.3f) continue;
                    if (viewer.Heads != null && !viewer.Heads.CrowdFaceDrawn(i)) score += 50;
                }
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Two stills from high over the floor's corners (the start camera's side, then the far one), looking at its middle; the camera put back after.</summary>
        private static void Overview(string dir, BattleViewer viewer, string name)
        {
            Camera camera = viewer.ViewCamera;
            if (camera == null || viewer.Source?.Arena == null) return;
            float hx = Mathf.Max(8f, viewer.Source.Arena.HalfX), hz = Mathf.Max(6f, viewer.Source.Arena.HalfZ);
            Vector3 at = camera.transform.position;
            Quaternion turn = camera.transform.rotation;
            RenderTexture was = camera.targetTexture;
            int focus = _focus;
            _focus = -1;
            camera.targetTexture = _target;
            for (int side = 1; side >= -1; side -= 2)
            {
                camera.transform.position = new Vector3(side * hx * 1.25f, Mathf.Max(hx, hz) * 0.75f, side * hz * 2.6f);
                camera.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, 0) - camera.transform.position + Vector3.up * 2f);
                camera.Render();
                Capture(dir, viewer, name + (side > 0 ? "-overview-near" : "-overview-far"), log: false);
            }
            camera.targetTexture = was;
            camera.transform.SetPositionAndRotation(at, turn);
            _focus = focus;
        }

        private static void Capture(string dir, BattleViewer viewer, string name, bool log)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = _target;
            var picture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), picture.EncodeToJPG(90));
            if (_focus >= 0 && viewer.ViewCamera != null && viewer.Drawn != null)
            {
                // (the close-up: a square round his head, three head-heights to a side, scaled up to 480 px)
                Camera camera = viewer.ViewCamera;
                Vector3 head = viewer.Drawn.Particle(_focus, Hacs.Sim.P.Head), neck = viewer.Drawn.Particle(_focus, Hacs.Sim.P.Neck);
                Vector3 a = camera.WorldToViewportPoint(head), b = camera.WorldToViewportPoint(neck);
                float side = Mathf.Clamp(Mathf.Abs(a.y - b.y) * _target.height * 5f, 96f, _target.height);
                int x0 = Mathf.Clamp((int)(a.x * _target.width - side / 2), 0, _target.width - (int)side);
                int y0 = Mathf.Clamp((int)(a.y * _target.height - side / 2), 0, _target.height - (int)side);
                var crop = new Texture2D((int)side, (int)side, TextureFormat.RGB24, false);
                crop.SetPixels(picture.GetPixels(x0, y0, (int)side, (int)side));
                crop.Apply();
                var up = RenderTexture.GetTemporary(480, 480);
                Graphics.Blit(crop, up);
                RenderTexture.active = up;
                var big = new Texture2D(480, 480, TextureFormat.RGB24, false);
                big.ReadPixels(new Rect(0, 0, 480, 480), 0, 0);
                big.Apply();
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(up);
                File.WriteAllBytes(Path.Combine(dir, name + "-closeup.jpg"), big.EncodeToJPG(90));
                UnityEngine.Object.DestroyImmediate(crop);
                UnityEngine.Object.DestroyImmediate(big);
                // (and the men round him: half the picture's width, centred on him)
                int w = _target.width / 2, h = _target.height / 2;
                int wx = Mathf.Clamp((int)(a.x * _target.width) - w / 2, 0, _target.width - w), wy = Mathf.Clamp((int)(a.y * _target.height) - h * 2 / 3, 0, _target.height - h);
                var wide = new Texture2D(w, h, TextureFormat.RGB24, false);
                wide.SetPixels(picture.GetPixels(wx, wy, w, h));
                wide.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + "-wide.jpg"), wide.EncodeToJPG(90));
                UnityEngine.Object.DestroyImmediate(wide);
                // (w4s: the feet of the nearest crowd man whose dressed feet are in the picture, a square of the head close-up's size round them, scaled up to 480 px)
                int feetOf = _focus;
                float nearest = float.MaxValue;
                for (int i = 0; i < viewer.Source.FighterCount; i++)
                {
                    if (!viewer.Bodies.CrowdMan(i) || viewer.Bodies.Culled(i) || viewer.Figures?.HandsFeet == null || !viewer.Figures.HandsFeet.DrawsFeet(i)) continue;
                    Vector3 vp = camera.WorldToViewportPoint((viewer.Drawn.Particle(i, Hacs.Sim.P.LFoot) + viewer.Drawn.Particle(i, Hacs.Sim.P.RFoot)) * 0.5f);
                    if (vp.z < 1.2f || vp.x < 0.1f || vp.x > 0.9f || vp.y < 0.1f || vp.y > 0.9f || vp.z >= nearest) continue;
                    nearest = vp.z;
                    feetOf = i;
                }
                Vector3 fa = camera.WorldToViewportPoint((viewer.Drawn.Particle(feetOf, Hacs.Sim.P.LFoot) + viewer.Drawn.Particle(feetOf, Hacs.Sim.P.RFoot)) * 0.5f);
                int fx = Mathf.Clamp((int)(fa.x * _target.width - side / 2), 0, _target.width - (int)side);
                int fy = Mathf.Clamp((int)(fa.y * _target.height - side / 2), 0, _target.height - (int)side);
                var feet = new Texture2D((int)side, (int)side, TextureFormat.RGB24, false);
                feet.SetPixels(picture.GetPixels(fx, fy, (int)side, (int)side));
                feet.Apply();
                var feetUp = RenderTexture.GetTemporary(480, 480);
                Graphics.Blit(feet, feetUp);
                RenderTexture.active = feetUp;
                var feetBig = new Texture2D(480, 480, TextureFormat.RGB24, false);
                feetBig.ReadPixels(new Rect(0, 0, 480, 480), 0, 0);
                feetBig.Apply();
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(feetUp);
                File.WriteAllBytes(Path.Combine(dir, name + "-feet.jpg"), feetBig.EncodeToJPG(90));
                UnityEngine.Object.DestroyImmediate(feet);
                UnityEngine.Object.DestroyImmediate(feetBig);
            }
            UnityEngine.Object.DestroyImmediate(picture);
            if (log)
            {
                FighterInfo f = _focus >= 0 ? viewer.Source.Fighter(_focus) : null;
                string focus = f == null ? "close-up: none\n" : "close-up: man " + _focus + " " + f.Name + ", " + (f.Dress != null ? f.Dress.Kind + "/" + f.Dress.Design : "no dress") + ", helm '" + f.Body?.Face?.HelmKind + "', dress key " + (f.Dress != null && f.Body != null ? BodyRenderer.DressKey(f) : "") + "\n";
                if (viewer.Heads != null)
                {
                    int near = 0;
                    for (int i = 0; i < viewer.Source.FighterCount; i++) if (viewer.Heads.CrowdFaceDrawn(i)) near++;
                    long all = 0;
                    int textures = 0;
                    foreach (Texture t in Resources.FindObjectsOfTypeAll<Texture>()) { all += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); textures++; }
                    focus += "memory (" + EditorUserBuildSettings.activeBuildTarget + "): face maps " + viewer.Heads.FaceMapsMemory() + "; every texture loaded " + textures + ", "
                        + (all / 1048576.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " MB\n";
                    if (viewer.Figures?.HandsFeet != null) focus += "feet: " + viewer.Figures.HandsFeet.CrowdFeet + " crowd men's dressed, " + viewer.Figures.HandsFeet.CrowdShoes + " crowd shoes made at the load from " + viewer.Figures.HandsFeet.CrowdShoeShapes + " shapes, " + viewer.Figures.HandsFeet.Cached + " hand and shoe meshes kept\n";
                    focus += "crowd photo heads: " + viewer.Heads.CrowdFacesMade + " templates made, " + near + " crowd men drawn in one" + (_focus >= 0 ? ", the close-up's man " + (viewer.Heads.CrowdFaceDrawn(_focus) ? "in one" : "not") : "") + " (-hacsCrowdFacePixels " + HeadRenderer.CrowdFacePixels + ")"
                        + "; near men still in their painted head " + viewer.Heads.NearPainted + ", the photo heads' wait from the first near frame: longest " + viewer.Heads.PhotoWaitLongest
                        + " frames, mean " + viewer.Heads.PhotoWaitMean.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                        + "; of those whose man came close (" + viewer.Heads.CloseWaits + "): longest " + viewer.Heads.CloseWaitLongest + ", mean "
                        + viewer.Heads.CloseWaitMean.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " (-hacsPhotoBySize " + (HeadRenderer.PhotoBySize ? 1 : 0) + ")\n";
                    // (w4s) the frame's calls by kind
                    focus += "renderer cut: " + viewer.Heads.CallsSaid() + (viewer.Figures?.HandsFeet != null ? "; " + viewer.Figures.HandsFeet.CallsSaid() : "") + "\n";
                }
                File.WriteAllText(Path.Combine(dir, name + ".men.txt"), focus + CrowdLog(viewer));
                File.WriteAllText(Path.Combine(dir, name + ".paints.txt"), viewer.Bodies.CrowdDressPaints());
                if (BodyRenderer.Profile) File.WriteAllText(Path.Combine(dir, name + ".profile.txt"), BodyRenderer.ProfileReport());
            }
            Debug.Log("[bigproof] still " + name);
        }

        /// <summary>Each man: his side, distance, whether he is a crowd man, how he was drawn (culled, far, tiny, near), whether he wears his lofted dress, and his outfit.</summary>
        private static string CrowdLog(BattleViewer viewer)
        {
            var o = new System.Text.StringBuilder();
            IFrameSource source = viewer.Source;
            BodyRenderer bodies = viewer.Bodies;
            Vector3 eye = viewer.ViewCamera != null ? viewer.ViewCamera.transform.position : Vector3.zero;
            FrameBuffer frame = viewer.Drawn;
            o.Append(bodies.CrowdDressSummary()).Append('\n');
            var watch = UnityEngine.Object.FindAnyObjectByType<Hacs.Viewer.LiveWatch>();
            foreach (var w in UnityEngine.Object.FindObjectsByType<Hacs.Viewer.LiveWatch>(FindObjectsSortMode.None)) if (w.Viewer == viewer) watch = w;
            if (watch != null && watch.Sim is CSharpSim cs) lock (cs.Census) if (cs.Census.Count > 0) o.Append("sim census (the AI's detail tiers; the viewer does not read them): ").Append(cs.Census[cs.Census.Count - 1]).Append('\n');
            o.Append("man\tname\tcorner\tdist_m\tcrowd\tdrawn\tdressed\tnote\toutfit\n");
            var rows = new System.Collections.Generic.List<(double, string)>();
            for (int i = 0; i < source.FighterCount; i++)
            {
                FighterInfo info = source.Fighter(i);
                double d = frame != null ? (frame.Particle(i, Hacs.Sim.P.Pelvis) - eye).magnitude : -1;
                string drawn = !bodies.Lofted(i) ? "figure" : bodies.Culled(i) ? "culled" : bodies.DrawsTiny(i) ? "tiny" : bodies.Far(i) ? "far" : "near";
                bool dressed = bodies.ArmourOf(i) != null || bodies.CrowdDressOf(i);
                rows.Add((d, i + "\t" + info.Name + "\t" + info.Corner + "\t" + d.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\t" + bodies.CrowdMan(i) + "\t" + drawn + "\t" + dressed
                    + "\t" + (bodies.ArmourNote(i) ?? "") + "\t" + (info.Dress != null ? info.Dress.Kind + "/" + info.Dress.Design + "/" + info.Dress.Faction : "none")));
            }
            rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            foreach ((double, string) r in rows) o.Append(r.Item2).Append('\n');
            return o.ToString();
        }

        private static bool _censused;

        private static void LiveCensus()
        {
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>();
            var director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>();
            var watch = UnityEngine.Object.FindAnyObjectByType<Hacs.Viewer.LiveWatch>();
            long heap = UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong(), used = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            long live = GC.GetTotalMemory(true);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            HeapCensus.Result r = HeapCensus.Take(int.Parse(ShowcaseCapture.Argument("-censusDepth") ?? "3"), ("viewer", viewer), ("director", director), ("watch (the live sim)", watch));
            Debug.Log($"[census] the live battle's end: mono heap {heap / 1048576.0:0} MB, used {used / 1048576.0:0} MB, live after a collection {live / 1048576.0:0} MB (the editor's own in it), collections so far {GC.CollectionCount(0)}; "
                + $"reached from the viewer, the director, the live watch and the Hacs statics ({clock.ElapsedMilliseconds} ms to walk): {r.Report(int.Parse(ShowcaseCapture.Argument("-censusTop") ?? "60"))}");
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Flag);
            SlowFrameProbe.Finish();
            if (_target != null) { _target.Release(); _target = null; }
            global::Hacs.Prefs.EditorArgs.Exit(code);
        }
    }
}
