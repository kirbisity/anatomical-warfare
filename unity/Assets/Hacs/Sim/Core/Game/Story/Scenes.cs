// src/story/scenes/stage.js (slice B3-S3): story mode's scenes staged in the game's own 3D with the real men. A chapter's scene script (the writer's) is
// lines, each with who says it and a `stage` word; this plays it on a world (the battle's field as the battle left it), on the world's clock. No DOM:
// the page draws the lines, the dark and the bars from `Look`, and the camera from `Focus`. The play is the source's object held as a class
// (ScenePlay), its lines SceneLines, a set's figures SceneFigures; a scene, a line and the life stay the story's plain values (StoryJs). A line's own
// `when` is a function of the data (StoryRunner.Call). What the source takes from levelmode/items.js (holdPlayer, lane L4a) goes through
// StageHold.HoldPlayer below.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    /// <summary>
    /// What stage.js calls in levelmode/items.js (lane B3-L4a): holdPlayer. The source's four lines are mirrored here ahead of that port, because every
    /// posed figure of a scene is held by it and no scene could be stepped without it; L4a's port replaces this body at the join.
    /// </summary>
    public static class StageHold
    {
        /// <summary>items.js:24 holdPlayer(me): hold the player still: no steps, no run, nowhere to go.</summary>
        public static void HoldPlayer(Fighter me)
        {
            me.Move = 0;
            me.Strafe = 0;
            me.GoTo = null;
            me.Running = false;
        }
    }

    /// <summary>A set's walking figure: where he goes and how (sets.js walk: `{ to: [x, z], pace?, stop?, then? }`).</summary>
    public sealed class SceneWalk
    {
        public double[] To;
        public double? Pace;
        public double? Stop;
        public string Then;
    }

    /// <summary>A set's figure as the scene holds it: `{ index, who, at, yaw, pose, walk, hands, lean, since, share, from }` (sets.js :240, stage.js :386-:549).</summary>
    public sealed class SceneFigure
    {
        public int Index;
        public string Who;
        public double[] At;
        public double Yaw;
        public string Pose = "stand";
        public SceneWalk Walk;
        public string Hands;
        public double? Lean;
        /// <summary>`since`: undefined until the scene places him.</summary>
        public double? Since;
        public double? Share;
        public double? From;

        public SceneFigure Copy()
        {
            var copy = (SceneFigure)MemberwiseClone();
            return copy;
        }
    }

    /// <summary>A set's camera (sets.js :250, stage.js :739): `{ target, yaw, pitch, distance, drift? }`.</summary>
    public sealed class SceneCamera
    {
        public double[] Target;
        public double Yaw, Pitch, Distance;
        public double? DriftYaw, DriftDistance;
        public bool HasDrift;

        public static SceneCamera Of(JsValue camera)
        {
            if (camera.IsNullish) return null;
            JsValue drift = StoryJs.Opt(camera, "drift");
            JsValue target = StoryJs.Opt(camera, "target");
            return new SceneCamera
            {
                Target = target.IsNullish ? null : SceneSpec.Numbers(target),
                Yaw = StoryJs.Opt(camera, "yaw").IsNullish ? double.NaN : StoryJs.Get(camera, "yaw").Number,
                Pitch = StoryJs.Get(camera, "pitch").Number,
                Distance = StoryJs.Get(camera, "distance").Number,
                HasDrift = !drift.IsNullish,
                DriftYaw = StoryJs.Opt(drift, "yaw").IsNullish ? (double?)null : StoryJs.Get(drift, "yaw").Number,
                DriftDistance = StoryJs.Opt(drift, "distance").IsNullish ? (double?)null : StoryJs.Get(drift, "distance").Number,
            };
        }
    }

    /// <summary>The camera's place for the page's orbit: `{ target [x, y, z], yaw, pitch, distance }`.</summary>
    public sealed class SceneFocus
    {
        public double[] Target;
        public double Yaw, Pitch, Distance;
    }

    /// <summary>What the screen shows now: `{ black, bars, line: { who, text } | null }`.</summary>
    public sealed class SceneLook
    {
        public double Black, Bars;
        public bool HasLine;
        public JsValue Who = JsValue.Undefined;
        public string Text;
    }

    /// <summary>A line of the script as the play holds it (`{ ...line, seconds }`).</summary>
    public sealed class SceneLine
    {
        public JsValue Who = JsValue.Undefined;
        public JsValue Text = JsValue.Undefined;
        public JsValue Stage = JsValue.Undefined;
        public double Seconds;
    }

    /// <summary>A stage word: `{ word, who, to }` (who and to null where not given).</summary>
    public struct SceneWord
    {
        public string Word, Who, To;
    }

    /// <summary>The screen's own dark (stage.js :295): `{ from, to, at, seconds }`.</summary>
    public sealed class SceneDark
    {
        public double From, To, At, Seconds;
    }

    /// <summary>A body being turned over (stage.js :579): `{ from, total, done, at }`.</summary>
    public sealed class SceneRoll
    {
        public double From, Total, Done, At;
    }

    /// <summary>A scene being played (stage.js :286 createScenePlay's object).</summary>
    public sealed class ScenePlay
    {
        public World World;
        public JsValue Scene;
        public int Hero;
        public OrderedMap<string, int> Cast;
        public string Language;
        public List<SceneLine> Lines;
        public string SubjectId;
        public int? Subject;
        public int Index;
        public double Into, Time;
        public bool Set, Done, Started;
        public SceneRoll Roll;
        public string Stage;
        public double StageSince;
        public double? CutAt;
        public double Ending;
        public bool Staged;
        public List<SceneFigure> Figures;
        public SceneCamera Camera;
        public Dictionary<string, SceneCamera> Cameras;
        public double CameraAt;
        public SceneDark Dark;
        public List<SceneFigure> Falls = new List<SceneFigure>();
        public double? CameraTurn;
        public double[] Side;
    }

    /// <summary>What fell due in a step: a line coming up (its index), or 'done'.</summary>
    public struct SceneDue
    {
        public int? Line;
        public bool Done;
    }

    public sealed partial class StoryStage
    {
        private readonly StoryScenesTables _tables;
        private readonly StoryRunner _runner;
        private readonly SceneSpec _spec;

        public StoryStage(StoryScenesTables tables, StoryRunner runner, SetSpec set)
        {
            _tables = tables;
            _runner = runner;
            _spec = tables.Scene;
            Set = set;
        }

        /// <summary>sets.js STORY_SET, typed.</summary>
        public SetSpec Set { get; }

        public SceneSpec Spec => _spec;

        // ---- vectors ------------------------------------------------------------------------------------------------------------------------

        private static double[] PointOf(Fighter fighter, int index) => new[] { fighter.X[index * 3], fighter.X[index * 3 + 1], fighter.X[index * 3 + 2] };

        private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };

        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

        private static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        private static double[] Norm(double[] a)
        {
            double length = Js.Or(JsMath.Hypot(a[0], a[1], a[2]), 1);
            return new[] { a[0] / length, a[1] / length, a[2] / length };
        }

        private static double Smooth(double u)
        {
            double t = Js.Min(1, Js.Max(0, u));
            return t * t * (3 - 2 * t);
        }

        private static double Range(double[] range, double vary) => range[0] + ((range[1] - range[0]) * (vary + 1)) / 2;

        /// <summary>stage.js:84 sceneVary: a number in [-1, 1] for a man and a key, the same each time: his own way of standing, his own way of lying.</summary>
        public static double Vary(Fighter fighter, string key)
        {
            uint hash = StoryLife.Hash(fighter.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (fighter.Body?.Inputs?.Name ?? "") + ":" + key);
            return (hash / 4294967295.0) * 2 - 1;
        }

        // ---- bodies -------------------------------------------------------------------------------------------------------------------------

        /// <summary>The long axis of a body (hips to neck) and the way its chest faces (at yaw 0 a man faces +x, his left shoulder at +z).</summary>
        public static (double[] Pelvis, double[] Axis, double[] Chest) BodyAxes(Fighter fighter)
        {
            double[] pelvis = PointOf(fighter, P.Pelvis);
            double[] axis = Norm(Sub(PointOf(fighter, P.Neck), pelvis));
            double[] across = Sub(PointOf(fighter, P.LShoulder), PointOf(fighter, P.RShoulder));
            double[] chest = Norm(Cross(axis, across));
            return (pelvis, axis, chest);
        }

        // The trunk and head: what a body turned over rests on (its limbs fall where the roll leaves them).
        private static readonly int[] Trunk = { P.Head, P.Neck, P.LShoulder, P.RShoulder, P.Pelvis, P.LHip, P.RHip };

        private static double RadiusOf(Fighter fighter, int index) => fighter.Radius != null && index < fighter.Radius.Length ? fighter.Radius[index] : 0.05;

        /// <summary>
        /// stage.js:120 rollBody: turn a body about its own long axis through its hips by `angle` (rad), and set it on the floor (its lowest part at
        /// `floor`; `trunk`: its trunk's lowest, the limbs left to the floor's own push, as a body being rolled over flops).
        /// </summary>
        public static void RollBody(Fighter fighter, double angle, double floor = 0, bool trunk = false)
        {
            var (pelvis, axis, _) = BodyAxes(fighter);
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double[] x = fighter.X;
            for (int index = 0; index < x.Length / 3; index += 1)
            {
                double[] v = { x[index * 3] - pelvis[0], x[index * 3 + 1] - pelvis[1], x[index * 3 + 2] - pelvis[2] };
                double[] k = Cross(axis, v);
                double along = Dot(axis, v) * (1 - cos);
                // Rodrigues: v cos + (k x v) sin + k (k . v)(1 - cos).
                for (int c = 0; c < 3; c += 1) x[index * 3 + c] = pelvis[c] + v[c] * cos + k[c] * sin + axis[c] * along;
            }
            double low = double.PositiveInfinity;
            if (trunk) { for (int i = 0; i < Trunk.Length; i++) { int index = Trunk[i]; if (index < x.Length / 3) low = Js.Min(low, x[index * 3 + 1] - RadiusOf(fighter, index)); } }
            else for (int index = 0; index < x.Length; index++) if (index < x.Length / 3) low = Js.Min(low, x[index * 3 + 1] - RadiusOf(fighter, index));
            for (int index = 1; index < x.Length; index += 3) x[index] += floor - low;
            Array.Copy(x, fighter.Prev, x.Length);
            if (fighter.V != null) Array.Clear(fighter.V, 0, fighter.V.Length);
        }

        /// <summary>
        /// stage.js:146 layOut: lay a body down where it lies, face down (the way a man falls forward into mud), its head the way it lay: his own body's
        /// proportions (a fresh standing figure of his inputs, createFighter), sprawled as STORY_SCENE.sprawl has it (the arms thrown out, a knee drawn
        /// up, the head turned: his own way), turned to lie along the ground; then his own weight lets it settle (the ragdoll on the floor, `sprawl.settle`
        /// s) before it is left lying still (out past WORLD.goneSeconds: not simulated, as the long dead of a battle are), so the scene alone moves it.
        /// </summary>
        public void LayOut(World world, Fighter fighter, double floor = 0, double[] toward = null)
        {
            // (createFighter's draws never reach the points read here: his phases, a mixed style's pick and his arming.)
            Fighter stand = Fighters.CreateFighter(world.Tables, world.Memo, fighter.Body.Inputs, fighter.Id, fighter.Corner, 0, 0, new Rng(0x80000000u));
            double[] At(int index) => PointOf(stand, index);
            double Length(int a, int b) => JsMath.Hypot(Sub(At(a), At(b))[0], Sub(At(a), At(b))[1], Sub(At(a), At(b))[2]);
            double[] pelvis = At(P.Pelvis);
            // The standing figure straightened, relative to its hips (x ahead, y up, z to his left).
            int count = stand.X.Length / 3;
            var local = new double[count][];
            for (int index = 0; index < count; index++) local[index] = Sub(At(index), pelvis);
            local[P.Neck] = new[] { 0, Length(P.Pelvis, P.Neck), 0 };
            local[P.Head] = new[] { 0, local[P.Neck][1] + Length(P.Neck, P.Head), 0 };
            // A limb's way in the plane of his back (his frame: y up the body, z to his left), `angle` rad out from straight down.
            double[] Outward(double angle, double side) => new[] { 0, -JsMath.Cos(angle), side * JsMath.Sin(angle) };
            double[] Reach(double[] from, double[] way, double by) => new[] { from[0] + way[0] * by, from[1] + way[1] * by, from[2] + way[2] * by };
            double headTurn = Vary(fighter, "head") * _spec.SprawlHead;
            local[P.Head] = Reach(local[P.Neck], new[] { 0, JsMath.Cos(headTurn), JsMath.Sin(headTurn) }, Length(P.Neck, P.Head));
            foreach (var (shoulder, elbow, hand, side) in new[] { (P.LShoulder, P.LElbow, P.LHand, 1), (P.RShoulder, P.RElbow, P.RHand, -1) })
            {
                double width = Js.Or(Math.Abs(local[shoulder][2]), 0.17);
                // (Seldom both alike: the right arm mostly the other way from the left.)
                double vary = side == 1 ? Vary(fighter, "arm") : -0.6 * Vary(fighter, "arm") + 0.4 * Vary(fighter, "armOther");
                double thrown = Range(_spec.SprawlArm, vary);
                double bent = thrown + Range(_spec.SprawlElbow, Vary(fighter, "elbow" + side));
                local[shoulder] = new[] { 0, local[P.Neck][1] - 0.04, side * width };
                local[elbow] = Reach(local[shoulder], Outward(thrown, side), Length(shoulder, elbow));
                local[hand] = Reach(local[elbow], Outward(bent, side), Length(elbow, hand));
            }
            // (The one knee drawn up: the left or the right, as he fell.)
            int drawn = Vary(fighter, "knee") > 0 ? 1 : -1;
            foreach (var (hip, knee, foot, side) in new[] { (P.LHip, P.LKnee, P.LFoot, 1), (P.RHip, P.RKnee, P.RFoot, -1) })
            {
                double width = Js.Or(Math.Abs(local[hip][2]), 0.09);
                double apart = Range(_spec.SprawlLeg, Vary(fighter, "leg" + side));
                double bend = side == drawn ? Range(_spec.SprawlKnee, Vary(fighter, "kneeBend")) : 0;
                local[hip] = new[] { 0, local[hip][1], side * width };
                local[knee] = Reach(local[hip], Outward(apart + bend, side), Length(hip, knee));
                local[foot] = Reach(local[knee], Outward(apart - bend * 0.4, side), Length(knee, foot));
            }
            // Lying: his up along the ground the way his head lay, his front down; his left (a proper turn, not a mirror) across.
            double[] now = PointOf(fighter, P.Pelvis);
            double[] head = PointOf(fighter, P.Head);
            // (Or the way the scene lays him: `toward`, his head that way.)
            double[] flat = toward != null ? new[] { toward[0], 0, toward[2] } : new[] { head[0] - now[0], 0, head[2] - now[2] };
            double[] along = JsMath.Hypot(flat[0], flat[2]) > 0.05 ? Norm(flat) : new double[] { 1, 0, 0 };
            double[] left = { -along[2], 0, along[0] };
            double[] x = fighter.X;
            double[] down = { 0, -1, 0 };
            for (int index = 0; index < count; index++)
            {
                double ahead = local[index][0], rise = local[index][1], across = local[index][2];
                for (int c = 0; c < 3; c += 1) x[index * 3 + c] = now[c] + ahead * down[c] + rise * along[c] + across * left[c];
            }
            double low = double.PositiveInfinity;
            for (int index = 0; index < x.Length / 3; index += 1) low = Js.Min(low, x[index * 3 + 1] - RadiusOf(fighter, index));
            for (int index = 1; index < x.Length; index += 3) x[index] += floor - low;
            Array.Copy(x, fighter.Prev, x.Length);
            if (fighter.V != null) Array.Clear(fighter.V, 0, fighter.V.Length);
            SettleBody(world, fighter);
        }

        /// <summary>stage.js:201 settleBody: a body left to its own weight a moment (STORY_SCENE.sprawl.settle s of the ragdoll), then lying still, unsimulated.</summary>
        public void SettleBody(World world, Fighter fighter)
        {
            fighter.OutFor = world.Tables.Config.World.GoneSeconds - _spec.SprawlSettle;
            // (Woken, if he had come to rest: physics.js lets a still body sleep.)
            fighter.StillFor = 0;
        }

        /// <summary>stage.js:208 rollToward: the angle (rad) about its long axis that turns a body's chest to face `toward` (a direction: [0, -1, 0] face down).</summary>
        public static double RollToward(Fighter fighter, double[] toward)
        {
            var (_, axis, chest) = BodyAxes(fighter);
            double along = Dot(toward, axis);
            double[] want = Norm(Sub(toward, new[] { axis[0] * along, axis[1] * along, axis[2] * along }));
            return JsMath.Atan2(Dot(Cross(chest, want), axis), Dot(chest, want));
        }

        // ---- lines --------------------------------------------------------------------------------------------------------------------------

        /// <summary>stage.js:215 lineSeconds: how long a line stays up (s), by its length in the language shown.</summary>
        public double LineSeconds(SceneLine line, string language = "en")
        {
            string text = StoryLife.Text(line?.Text ?? JsValue.Undefined, language);
            if (text.Length == 0) return _spec.LineEmpty;
            return Js.Min(_spec.LineMost, _spec.LineBase + text.Length * _spec.PerChar(language));
        }

        /// <summary>stage.js:239 sceneWords: a line's stage words, each with whom it moves (null: as the scene has it) and, for `approach`, to whom.</summary>
        public static List<SceneWord> Words(SceneLine line) => Words(line?.Stage ?? JsValue.Undefined);

        /// <summary>The stage words of a `stage` value: a list's entries, or the one (a string); none for a falsy.</summary>
        public static List<SceneWord> Words(JsValue stage)
        {
            var words = new List<SceneWord>();
            List<JsValue> list = StoryJs.ListOf(stage);
            if (list != null) { foreach (JsValue entry in list) words.Add(Word(StoryJs.ToStr(entry))); }
            else if (StoryJs.Truthy(stage)) words.Add(Word(StoryJs.ToStr(stage)));
            return words;
        }

        private static SceneWord Word(string entry)
        {
            string[] parts = entry.Split(':');
            return new SceneWord { Word = parts[0], Who = parts.Length > 1 ? parts[1] : null, To = parts.Length > 2 ? parts[2] : null };
        }

        /// <summary>The line of a scene's script as the play holds it.</summary>
        private static SceneLine LineOf(JsValue line) => new SceneLine { Who = StoryJs.Opt(line, "who"), Text = StoryJs.Opt(line, "line"), Stage = StoryJs.Opt(line, "stage") };

        /// <summary>stage.js:226 sceneSubject: whose body the scene is about.</summary>
        private static string Subject(JsValue scene, OrderedMap<string, int> cast, IReadOnlyList<string> fallen)
        {
            JsValue named = StoryJs.Opt(scene, "subject");
            if (StoryJs.Truthy(named) && cast.ContainsKey(StoryJs.ToStr(named))) return StoryJs.ToStr(named);
            JsValue id = StoryJs.Opt(scene, "id");
            if (id.Kind == JsKind.String && cast.ContainsKey(id.Text)) return id.Text;
            List<JsValue> script = StoryJs.ListOf(StoryJs.Opt(scene, "script"));
            if (script != null)
            {
                foreach (JsValue line in script)
                {
                    JsValue who = StoryJs.Get(line, "who");
                    // (`.find((who) => cast[who] !== undefined && who !== 'hero')`, then `if (spoken)`.)
                    if (who.Kind == JsKind.String && cast.ContainsKey(who.Text) && who.Text != "hero" && StoryJs.Truthy(who)) return who.Text;
                }
            }
            bool mourns = false;
            if (script != null)
            {
                foreach (JsValue line in script)
                {
                    foreach (SceneWord w in Words(StoryJs.Opt(line, "stage")))
                        if (w.Word == "kneel" || w.Word == "search" || w.Word == "still" || w.Word == "turn") mourns = true;
                    if (mourns) break;
                }
            }
            if (!mourns) return null;
            foreach (string each in fallen) if (cast.ContainsKey(each)) return each;
            return null;
        }

        /// <summary>A line is for this life (its own `when`, if it has one; a `when` that throws is not).</summary>
        private bool LineFor(JsValue line, JsValue life)
        {
            JsValue when = StoryJs.Opt(line, "when");
            if (!StoryJs.IsFunction(when)) return true;
            try
            {
                return StoryJs.Truthy(_runner.Call(when, life));
            }
            catch (StoryTypeError)
            {
                return false;
            }
        }

        /// <summary>
        /// stage.js:262 sceneLines: the lines as staged: a scene about a body opens in the dark (its first line a `cut`, unless it stages something
        /// itself), and a body that is to be knelt by is first turned over (a silent `turn` after the opening line, if the script has none). A set
        /// scene's lines are as written.
        /// </summary>
        private List<SceneLine> LinesOf(JsValue scene, string subject, JsValue life, bool staged)
        {
            var lines = new List<SceneLine>();
            JsValue script = StoryJs.Opt(scene, "script");
            if (!script.IsNullish) foreach (JsValue line in StoryJs.ListOf(script)) if (LineFor(line, life)) lines.Add(LineOf(line));
            if (staged || subject == null || lines.Count == 0) return lines;
            if (Words(lines[0]).Count == 0) lines[0].Stage = JsValue.Of("cut");
            bool turn = false;
            foreach (SceneLine line in lines) foreach (SceneWord w in Words(line)) if (w.Word == "turn") turn = true;
            if (!turn) lines.Insert(1, new SceneLine { Who = JsValue.Of("narrator"), Stage = JsValue.Of("turn"), Text = StoryJs.Obj(("zh", JsValue.Of("")), ("en", JsValue.Of(""))) });
            return lines;
        }

        /// <summary>stage.js:271 sceneLineLength: how long a line holds (s): read, its dark closing first if it brings one, and the last held on.</summary>
        private double LineLength(ScenePlay play, int index)
        {
            if (index < 0 || index >= play.Lines.Count) return 0;
            SceneLine line = play.Lines[index];
            bool cut = false, dark = false;
            foreach (SceneWord w in Words(line)) { if (w.Word == "cut") cut = true; if (w.Word == "dark") dark = true; }
            double closing = cut ? _spec.CutClose + _spec.CutHold : dark ? _spec.CutClose : 0;
            double opening = play.Staged && index == 0 ? _spec.OpenDark : 0;
            return line.Seconds + closing + opening + (index == play.Lines.Count - 1 ? _spec.EndHold : 0);
        }

        // ---- the play -----------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// stage.js:286 createScenePlay: begin a scene on a world: `hero` the index of the man played, `cast` { id: index } (the battle's named men, or a
        /// set's figures), `fallen` the ids of those who fell in it, `language`, `life` (for the lines' own `when`), `figures` (a set's: from
        /// storySetSetup, placed and posed by the scene), `camera` (a set's).
        /// </summary>
        public ScenePlay CreatePlay(World world, JsValue scene, int hero, OrderedMap<string, int> cast = null, IReadOnlyList<string> fallen = null, string language = "en",
            JsValue life = default, IReadOnlyList<SceneFigure> figures = null, SceneCamera camera = null, IReadOnlyDictionary<string, SceneCamera> cameras = null)
        {
            cast ??= new OrderedMap<string, int>();
            fallen ??= new List<string>();
            bool staged = figures != null;
            string subjectId = staged ? null : Subject(scene, cast, fallen);
            List<SceneLine> lines = LinesOf(scene, subjectId, life.Kind == JsKind.Undefined ? JsValue.Null : life, staged);
            foreach (SceneLine line in lines) line.Seconds = LineSeconds(line, language);
            var play = new ScenePlay
            {
                World = world, Scene = scene, Hero = hero, Cast = cast, Language = language, Lines = lines, SubjectId = subjectId,
                Subject = subjectId != null ? cast[subjectId] : (int?)null,
                Staged = staged, Figures = staged ? CopyFigures(figures) : null, Camera = camera,
                Cameras = new Dictionary<string, SceneCamera> { ["main"] = camera },
                Dark = staged ? new SceneDark { From = 1, To = 0, At = _spec.OpenDark, Seconds = _spec.CutLift } : null,
            };
            if (cameras != null) foreach (KeyValuePair<string, SceneCamera> each in cameras) play.Cameras[each.Key] = each.Value;
            return play;
        }

        private static List<SceneFigure> CopyFigures(IReadOnlyList<SceneFigure> figures)
        {
            var copy = new List<SceneFigure>(figures.Count);
            foreach (SceneFigure figure in figures) copy.Add(figure.Copy());
            return copy;
        }

        private static Fighter HeroOf(ScenePlay play) => play.Hero >= 0 && play.Hero < play.World.Fighters.Count ? play.World.Fighters[play.Hero] : null;

        private static Fighter SubjectOf(ScenePlay play) => play.Subject.HasValue && play.Subject.Value < play.World.Fighters.Count ? play.World.Fighters[play.Subject.Value] : null;

        /// <summary>stage.js:309 clearRound: every other man of the field within STORY_SCENE.clear of the middle of the two of them moved straight out to that distance.</summary>
        private void ClearRound(ScenePlay play, Fighter body, double[] standAt)
        {
            double[] pelvis = PointOf(body, P.Pelvis);
            double[] centre = { (pelvis[0] + standAt[0]) / 2, (pelvis[2] + standAt[1]) / 2 };
            Fighter hero = HeroOf(play);
            // How far a thing at `at` must go straight out from the middle to be `reach` from it ([dx, dz]), or null if it is far enough.
            double[] OutTo(double[] at, double reach)
            {
                double[] off = { at[0] - centre[0], at[1] - centre[1] };
                double distance = JsMath.Hypot(off[0], off[1]);
                if (distance >= reach) return null;
                double[] way = distance > 0.05 ? new[] { off[0] / distance, off[1] / distance } : new double[] { 1, 0 };
                return new[] { centre[0] + way[0] * reach - at[0], centre[1] + way[1] * reach - at[1] };
            }
            foreach (Fighter other in play.World.Fighters)
            {
                if (other == body || other == hero) continue;
                double[] by = OutTo(new[] { other.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] }, other.State == FighterStates.Out ? _spec.Clear : _spec.ClearStanding);
                if (by == null) continue;
                // (A man on his horse goes with it, the two set down together.)
                if (other.Mount != null && other.State != FighterStates.Out) Mounted.PlaceMounted(play.World, other, other.Mount.At[0] + by[0], other.Mount.At[1] + by[1], other.Yaw);
                else Fighters.PlaceFighter(other, other.Root[0] + by[0], other.Root[1] + by[1]);
                if (other.V != null) Array.Clear(other.V, 0, other.V.Length);
            }
            // What lies on the ground there (dropped weapons, hats knocked off), but his own.
            var things = new List<(double? Owner, double[] X, bool Attached)>();
            if (play.World.Debris != null) foreach (Debris d in play.World.Debris) things.Add((d.Owner, d.X, false));
            if (play.World.Props != null) foreach (Prop p in play.World.Props) things.Add((p.Owner, p.X, p.Attached));
            foreach (var thing in things)
            {
                if ((hero != null && thing.Owner.HasValue && thing.Owner.Value == hero.Id) || thing.X == null || thing.Attached) continue;
                double[] by = OutTo(new[] { thing.X[0], thing.X[2] }, _spec.Clear);
                if (by == null) continue;
                thing.X[0] += by[0];
                thing.X[2] += by[1];
            }
        }

        /// <summary>stage.js:341 setScene: the scene set, in the dark of a cut: the subject laid face down where he lies (out, if he was not), the hero over him.</summary>
        private void SetScene(ScenePlay play)
        {
            play.Set = true;
            if (play.Staged)
            {
                StageSetFigures(play.World, play.Figures);
                return;
            }
            World world = play.World;
            Fighter hero = HeroOf(play);
            Fighter body = SubjectOf(play);
            if (hero == null || body == null) return;
            // (Fallen in the story: if the battle left him crawling or senseless, he lies still now.)
            if (body.State != FighterStates.Out) Wounding.KnockOut(world, body, new SimEvent { Time = world.Time, Effects = new List<string>() }, "lies dead in the mud", "killed");
            LayOut(world, body);
            // Where he stands: beside the hips, on the side the chest will face when turned up (the roll goes toward him), facing the body.
            var (pelvis, axis, _) = BodyAxes(body);
            double[] side = Norm(Cross(new double[] { 0, 1, 0 }, axis));
            double[] at = { pelvis[0] + side[0] * _spec.StandOff, pelvis[2] + side[2] * _spec.StandOff };
            double yaw = JsMath.Atan2(-(pelvis[2] - at[1]), pelvis[0] - at[0]);
            hero.Punch = null;
            hero.JsSet("punch");
            hero.Rush = null;
            hero.JsSet("rush");
            hero.Clinch = null;
            hero.JsSet("clinch");
            hero.Kneel = null;
            hero.JsSetUndefined("kneel");
            Fighters.PlaceOnFloor(hero, at[0], at[1], 0, yaw);
            hero.Yaw = yaw;
            Array.Copy(hero.X, hero.Prev, hero.X.Length);
            if (hero.V != null) Array.Clear(hero.V, 0, hero.V.Length);
            play.Side = side;
            ClearRound(play, body, at);
        }

        // ---- a set's figures ----------------------------------------------------------------------------------------------------------------

        /// <summary>stage.js:374 layDead: lay a man down dead where he stands: out, laid straight (face down, or face up: `up`).</summary>
        public void LayDead(World world, Fighter fighter, bool up = false, string reason = "lies dead", double? yaw = null)
        {
            if (fighter.State != FighterStates.Out) Wounding.KnockOut(world, fighter, new SimEvent { Time = world.Time, Effects = new List<string>() }, reason, "killed");
            fighter.Kneel = null;
            fighter.JsSetUndefined("kneel");
            // (Laid along the way he faced, his head that way: a set's `face`.)
            LayOut(world, fighter, 0, yaw.HasValue ? new[] { JsMath.Cos(yaw.Value), 0, -JsMath.Sin(yaw.Value) } : null);
            if (up) RollBody(fighter, RollToward(fighter, new double[] { 0, 1, 0 }));
        }

        /// <summary>
        /// stage.js:386 stageSetFigures: put a set's figures where it says, before the first step (in the dark): each on his spot facing his way; the dead
        /// laid down; the kneeling already down (a set opens on the moment, not on the getting there).
        /// </summary>
        public List<SceneFigure> StageSetFigures(World world, List<SceneFigure> figures)
        {
            foreach (SceneFigure figure in figures)
            {
                if (figure.Index < 0 || figure.Index >= world.Fighters.Count) continue;
                Fighter fighter = world.Fighters[figure.Index];
                Fighters.PlaceOnFloor(fighter, figure.At[0], figure.At[1], 0, figure.Yaw);
                fighter.Yaw = figure.Yaw;
                Array.Copy(fighter.X, fighter.Prev, fighter.X.Length);
                if (fighter.V != null) Array.Clear(fighter.V, 0, fighter.V.Length);
                StageHold.HoldPlayer(fighter);
                // Standing at ease (walk mode's stance: the guard down, the hands by his sides), not on guard: nobody here is fighting.
                fighter.Walking = true;
                figure.Since = double.NegativeInfinity;
                bool posed = Set.Poses.ContainsKey(figure.Pose);
                figure.Share = posed ? 1 : 0;
                fighter.Ease = posed ? JsValue.Undefined : EaseFor(fighter, figure.Pose == "walk");
                if (figure.Pose == "lie" || figure.Pose == "lieUp") LayDead(world, fighter, figure.Pose == "lieUp", "lies dead", figure.Yaw);
            }
            return figures;
        }

        private static JsValue Num(double[] values)
        {
            var items = new List<JsValue>(values.Length);
            foreach (double v in values) items.Add(JsValue.Of(v));
            return JsValue.OfObject(items);
        }

        private static double[] ToSide(double[] place, string side) => new[] { place[0], place[1], side == "l" ? place[2] : -place[2] };

        /// <summary>
        /// stage.js:411 easeFor: how a man stands at ease (STORY_SET.ease; physics.js easePose takes it): his free hands down by his thighs, a long weapon
        /// grounded by his foot or a short one held point down (`walking`: only the weapon, at the slope or low, his arms left to the stride), the shield
        /// hung at his side, the feet side by side; his own lean, weight shift and turn of the head, and the slow sway of a man standing (`time`, s).
        /// </summary>
        public JsValue EaseFor(Fighter fighter, bool walking = false, double time = 0)
        {
            EaseSpec spec = Set.Ease;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            double[] shoulder = { 0, L.Ankle + L.Shank + L.Thigh + L.Trunk - 0.025 * H, L.ShoulderSpan / 2 };
            // A hand let down by his side (`ahead`, `out` of height, the arm `hang` of its length below the shoulder: his own body's).
            double[] Hanging(HandSpec hand)
            {
                double arm = (L.UpperArm + L.ForearmToFist) * hand.Hang;
                double across = hand.Out * H - shoulder[2];
                double down = JsMath.Sqrt(Js.Max(0, arm * arm - JsMath.Pow(hand.Ahead * H, 2) - across * across));
                return new[] { hand.Ahead, (shoulder[1] - down) / H, hand.Out };
            }
            var hands = new OrderedMap<string, JsValue>(true);
            if (!walking)
            {
                hands["l"] = Num(ToSide(Hanging(spec.Hand), "l"));
                hands["r"] = Num(ToSide(Hanging(spec.Hand), "r"));
                if (fighter.Shield != null) hands["l"] = Num(ToSide(spec.Shield, "l"));
            }
            JsValue bladeDir = JsValue.Null;
            Weapon weapon = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon : null;
            if (weapon != null)
            {
                string side = weapon.Main;
                bool isLong = N(weapon.Spec.Length) + N(weapon.Spec.Handle) >= spec.GroundedFrom;
                if (isLong && !walking)
                {
                    // Stood on its butt: the hand as high up the shaft as its grip is from the butt (on the floor), within his reach.
                    double up = Js.Min(spec.GroundedMost, Js.Max(spec.GroundedHand[1], (N(weapon.Spec.Handle) * JsMath.Cos(spec.GroundedLean) + spec.GroundedFloor) / H));
                    hands[side] = Num(ToSide(new[] { spec.GroundedHand[0], up, spec.GroundedHand[2] }, side));
                    bladeDir = Num(ToSide(new[] { JsMath.Sin(spec.GroundedLean) * 0.4, JsMath.Cos(spec.GroundedLean), JsMath.Sin(spec.GroundedLean) }, side));
                }
                else
                {
                    double[] carryHand = isLong ? spec.CarriedHand : null;
                    double[] hand = isLong ? carryHand : Hanging(spec.LowHand);
                    hands[side] = Num(ToSide(hand, side));
                    bladeDir = Num(ToSide(isLong ? spec.CarriedDir : spec.LowDir, side));
                }
            }
            JsValue handsValue = JsValue.OfObject(hands);
            if (walking) return StoryJs.Obj(("hands", handsValue), ("bladeDir", bladeDir));
            double weight = Vary(fighter, "weight");
            double foot = Vary(fighter, "foot");
            double sign = Js.Sign(Js.Or(foot, 1));
            return StoryJs.Obj(
                ("hands", handsValue),
                ("bladeDir", bladeDir),
                ("stance", spec.StanceWith(spec.StanceStagger * sign)),
                ("roll", JsValue.Of(spec.VaryRoll * weight + spec.SwayRoll * JsMath.Sin(Math.PI * 2 * spec.SwayHz * time + fighter.Id * 1.7))),
                ("hipYaw", JsValue.Of(spec.VaryHipYaw * weight)),
                ("twist", JsValue.Of(spec.VaryTwist * Vary(fighter, "twist"))),
                ("lean", JsValue.Of(spec.VaryLean * Vary(fighter, "lean"))),
                ("headOffset", Num(new[] { 0, -Math.Abs(spec.VaryHead * Vary(fighter, "nod")), spec.VaryHead * Vary(fighter, "head") })));
        }

        private static double N(double? v) => v ?? double.NaN;

        /// <summary>stage.js:475 restHands: a kneeling man's hands at rest on his thighs, as a man kneels or squats with nothing in his hands (STORY_SET.rest).</summary>
        private List<double[]> RestHands(Fighter fighter)
        {
            double[] pelvis = PointOf(fighter, P.Pelvis);
            double[] forward = { JsMath.Cos(fighter.Yaw), 0, -JsMath.Sin(fighter.Yaw) };
            double[] left = { -forward[2], 0, forward[0] };
            double[] knee = { pelvis[0] + forward[0] * Set.RestAhead, pelvis[1] + Set.RestUp, pelvis[2] + forward[2] * Set.RestAhead };
            return new List<double[]> { Offset(knee, left, Set.RestApart), Offset(knee, left, -Set.RestApart) };
        }

        private static double[] Offset(double[] from, double[] way, double by) => new[] { from[0] + way[0] * by, from[1] + way[1] * by, from[2] + way[2] * by };

        /// <summary>stage.js:458 setHands: a figure's hands for his pose: behind his back (bound), or held out before him to meet another's (a child's round his).</summary>
        private List<double[]> SetHands(Fighter fighter, SceneFigure figure, double share)
        {
            double[] pelvis = PointOf(fighter, P.Pelvis);
            double[] forward = { JsMath.Cos(fighter.Yaw), 0, -JsMath.Sin(fighter.Yaw) };
            double[] left = { -forward[2], 0, forward[0] };
            if (Set.Poses.TryGetValue(figure.Pose, out PoseSpec pose) && pose.Behind)
            {
                double[] back = { pelvis[0] - forward[0] * 0.2, pelvis[1] + 0.05, pelvis[2] - forward[2] * 0.2 };
                return new List<double[]> { Offset(back, left, 0.06), Offset(back, left, -0.06) };
            }
            if (figure.Hands == "meet")
            {
                double[] neck = PointOf(fighter, P.Neck);
                double[] reach = { pelvis[0] + forward[0] * 0.42, (neck[1] + pelvis[1]) / 2 - 0.02 * share, pelvis[2] + forward[2] * 0.42 };
                return new List<double[]> { Offset(reach, left, 0.05), Offset(reach, left, -0.05) };
            }
            return RestHands(fighter);
        }

        /// <summary>stage.js:485 poseSetFigures: each step: every figure held where he is and posed as the set or the line says (the walkers walked), the dead left lying.</summary>
        public void PoseSetFigures(World world, IReadOnlyList<SceneFigure> figures, double time)
        {
            WalkSpec walk = Set.Walk;
            foreach (SceneFigure figure in figures)
            {
                Fighter fighter = figure.Index >= 0 && figure.Index < world.Fighters.Count ? world.Fighters[figure.Index] : null;
                // (Not yet placed: the page may step the world once before the scene sets it.)
                if (fighter == null || fighter.State == FighterStates.Out || !figure.Since.HasValue) continue;
                if (figure.Pose == "walk" && figure.Walk != null)
                {
                    double[] to = figure.Walk.To;
                    double distance = JsMath.Hypot(to[0] - fighter.Root[0], to[1] - fighter.Root[1]);
                    double pace = figure.Walk.Pace ?? walk.Pace;
                    if (distance > (figure.Walk.Stop ?? walk.Stop))
                    {
                        fighter.GoTo = new[] { to[0], 0, to[1] };
                        fighter.Move = pace;
                        fighter.Strafe = 0;
                        fighter.Running = pace > walk.Run;
                        fighter.Kneel = null;
                        fighter.JsSetUndefined("kneel");
                        fighter.Ease = EaseFor(fighter, true);
                        continue;
                    }
                    figure.Pose = figure.Walk.Then ?? "stand";
                    figure.Since = time;
                    figure.Share = 0;
                }
                StageHold.HoldPlayer(fighter);
                bool posed = Set.Poses.TryGetValue(figure.Pose, out PoseSpec pose);
                double eased = Smooth((time - figure.Since.Value) / _spec.Kneel);
                // (Standing, at ease; down on his knees, the kneel has his hands.)
                fighter.Ease = posed ? JsValue.Undefined : EaseFor(fighter, false, world.Time);
                if (posed)
                {
                    figure.Share = Js.Max(figure.Share ?? 0, eased);
                    double share = pose.Share * figure.Share.Value;
                    fighter.Kneel = new KneelState { Share = share, Lean = figure.Lean ?? pose.Lean, Hands = SetHands(fighter, figure, share) };
                }
                else if (fighter.Kneel != null)
                {
                    // Getting up: the kneel let go, eased.
                    double share = (1 - eased) * (figure.From ?? fighter.Kneel.Share);
                    figure.From ??= fighter.Kneel.Share;
                    fighter.Kneel = share > 0.02 ? new KneelState { Share = share, Lean = fighter.Kneel.Lean, Hands = null, Chained = fighter.Kneel.Chained } : null;
                    if (fighter.Kneel == null) { figure.From = null; fighter.JsSetUndefined("kneel"); }
                }
            }
        }

        /// <summary>stage.js:526 setWord: a figure is told a stage word (`who` a figure's name, or a role's: every figure of that role, as the row of the condemned).</summary>
        private void SetWord(ScenePlay play, string word, string who, string to = null)
        {
            var named = play.Figures.FindAll(each => each.Who == who);
            var figures = named.Count > 0 ? named : play.Figures.FindAll(each => (each.Who ?? "undefined").StartsWith(who + "-", StringComparison.Ordinal));
            foreach (SceneFigure figure in figures) SetFigureWord(play, figure, word, to);
        }

        private void SetFigureWord(ScenePlay play, SceneFigure figure, string word, string to = null)
        {
            int index = figure.Index;
            Fighter fighter = index >= 0 && index < play.World.Fighters.Count ? play.World.Fighters[index] : null;
            if (Set.Poses.ContainsKey(word))
            {
                figure.Pose = word;
                figure.Since = play.Time;
                figure.Share = 0;
            }
            else if (word == "rise")
            {
                figure.Pose = "stand";
                figure.Since = play.Time;
                figure.From = null;
            }
            else if (word == "fall") play.Falls.Add(figure);
            else if (word == "approach")
            {
                // To the one named (`approach:who:to`), else to the hero (the hero himself: to the first other figure who is not lying).
                SceneFigure toward = to != null ? play.Figures.Find(each => each.Who == to)
                    : figure.Index == play.Hero ? play.Figures.Find(each => each.Index != index && each.Pose != "lie" && each.Pose != "lieUp")
                    : play.Figures.Find(each => each.Index == play.Hero);
                Fighter target = toward != null && toward.Index < play.World.Fighters.Count ? play.World.Fighters[toward.Index] : null;
                if (target == null || fighter == null) return;
                double[] at = { target.Root[0], target.Root[1] };
                double[] off = { fighter.Root[0] - at[0], fighter.Root[1] - at[1] };
                double distance = Js.Or(JsMath.Hypot(off[0], off[1]), 1);
                double near = Set.Walk.Short;
                figure.Pose = "walk";
                figure.Walk = new SceneWalk { To = new[] { at[0] + (off[0] / distance) * near, at[1] + (off[1] / distance) * near }, Pace = Set.Walk.Slow, Stop = 0.1 };
            }
        }

        /// <summary>stage.js:552 setLineWords: a line's words begin: the screen's (dark, lift) and the figures' (each word to the one it names, else the line's speaker if he is a figure, else the hero).</summary>
        private void SetLineWords(ScenePlay play, SceneLine line)
        {
            foreach (SceneWord w in Words(line))
            {
                if (w.Word == "dark") play.Dark = new SceneDark { From = DarkNow(play), To = 1, At = play.Time, Seconds = _spec.CutClose };
                else if (w.Word == "lift") play.Dark = new SceneDark { From = DarkNow(play), To = 0, At = play.Time, Seconds = _spec.CutLift };
                else if (w.Word == "shot")
                {
                    if (w.Who != null && play.Cameras.TryGetValue(w.Who, out SceneCamera camera) && camera != null)
                    {
                        play.Camera = camera;
                        play.CameraAt = play.Time;
                    }
                }
                else
                {
                    string speaker = line.Who.Kind == JsKind.String && play.Cast.ContainsKey(line.Who.Text) ? line.Who.Text : "hero";
                    SetWord(play, w.Word, w.Who ?? speaker, w.To);
                }
            }
        }

        /// <summary>stage.js:563 sceneDark: the screen's own dark now (0..1): a set scene's opening, and its `dark` and `lift`.</summary>
        private double DarkNow(ScenePlay play)
        {
            if (play.Dark == null) return 0;
            double u = Smooth((play.Time - play.Dark.At) / play.Dark.Seconds);
            return play.Dark.From + (play.Dark.To - play.Dark.From) * u;
        }

        // ---- the play, stepped --------------------------------------------------------------------------------------------------------------

        /// <summary>stage.js:572 beginStage: a stage word begins.</summary>
        private void BeginStage(ScenePlay play, string stage)
        {
            play.Stage = stage;
            play.StageSince = play.Time;
            Fighter hero = HeroOf(play);
            Fighter body = SubjectOf(play);
            if (stage == "cut") play.CutAt = play.Time;
            if (stage == "turn" && body != null)
            {
                // Face up, the chest turned toward where he stands.
                double lean = _spec.TurnToward;
                double[] toward = play.Side != null ? new[] { play.Side[0] * lean, 1, play.Side[2] * lean } : new double[] { 0, 1, 0 };
                play.Roll = new SceneRoll { From = 0, Total = RollToward(body, Norm(toward)), Done = 0, At = play.Time + _spec.TurnStoop };
            }
            if (stage == "kneel" && hero?.Weapon != null) Arms.DropWeapon(play.World, hero, "dropped");
        }

        /// <summary>stage.js:588 beginLine: a line comes up: its stage words begin.</summary>
        private void BeginLine(ScenePlay play, SceneLine line)
        {
            if (line == null) return;
            if (play.Staged)
            {
                SetLineWords(play, line);
                return;
            }
            List<SceneWord> words = Words(line);
            if (words.Count > 0) BeginStage(play, words[0].Word);
        }

        /// <summary>stage.js:599 poseHero: the hero's pose for the stage now, each step.</summary>
        private void PoseHero(ScenePlay play)
        {
            Fighter hero = HeroOf(play);
            Fighter body = SubjectOf(play);
            if (hero == null || hero.State == FighterStates.Out) return;
            StageHold.HoldPlayer(hero);
            double since = play.Time - play.StageSince;
            string stage = play.Stage;
            KneelState kneel = hero.Kneel ?? new KneelState { Share = 0 };
            if (stage == "turn" && body != null)
            {
                var (pelvis, _, _) = BodyAxes(body);
                double[] shoulder = PointOf(body, P.RShoulder);
                double[] over = { (pelvis[0] + shoulder[0]) / 2, Js.Max(pelvis[1], shoulder[1]) + _spec.StoopHandsUp, (pelvis[2] + shoulder[2]) / 2 };
                hero.Kneel = new KneelState { Share = _spec.StoopShare * Smooth(since / _spec.TurnStoop), Lean = _spec.StoopLean, Hands = new List<double[]> { over, (double[])over.Clone() } };
            }
            else if (stage == "kneel" || stage == "search" || stage == "still")
            {
                double share = stage == "kneel" ? Js.Max(kneel.Share, Smooth(since / _spec.Kneel)) : 1;
                double[] chest = null;
                if (body != null)
                {
                    double[] neck = PointOf(body, P.Neck), pelvis = PointOf(body, P.Pelvis);
                    chest = new[] { (neck[0] + pelvis[0] * 0.6) / 1.6, (neck[1] + pelvis[1] * 0.6) / 1.6, (neck[2] + pelvis[2] * 0.6) / 1.6 };
                }
                // (Kneeling, his hands on his thighs; searching and still, on the body.)
                List<double[]> hands = stage == "kneel" || chest == null ? RestHands(hero) : new List<double[]> { new[] { chest[0], chest[1] + 0.04, chest[2] - 0.1 }, new[] { chest[0], chest[1] + 0.04, chest[2] + 0.1 } };
                double lean = stage == "search" ? _spec.BowSearch : stage == "still" ? _spec.BowStill : 0.2;
                hero.Kneel = new KneelState { Share = share, Lean = lean, Hands = hands };
            }
            else if (stage == "rise")
            {
                double share = 1 - Smooth(since / _spec.Kneel);
                if (share > 0.02) hero.Kneel = new KneelState { Share = share, Lean = kneel.Lean, Hands = null, Chained = kneel.Chained };
                else { hero.Kneel = null; hero.JsSetUndefined("kneel"); }
            }
        }

        /// <summary>stage.js:625 rollStep: the body's roll during a turn, eased over its seconds.</summary>
        private void RollStep(ScenePlay play)
        {
            Fighter body = SubjectOf(play);
            if (play.Roll == null || body == null) return;
            double u = Smooth((play.Time - play.Roll.At) / _spec.TurnRoll);
            double wanted = play.Roll.Total * u;
            double by = wanted - play.Roll.Done;
            if (Math.Abs(by) > 1e-4)
            {
                // (Turned over by the trunk, his limbs left to fall where they will, his own weight on them as he goes.)
                RollBody(body, by, 0, true);
                SettleBody(play.World, body);
                play.Roll.Done = wanted;
            }
            if (u >= 1) play.Roll = null;
        }

        /// <summary>stage.js:641 fallStep: the men to lay down in the dark: laid once it is dark (or at once, with no dark coming).</summary>
        private void FallStep(ScenePlay play)
        {
            if (play.Falls.Count == 0) return;
            if (play.Dark != null && play.Dark.To == 1 && DarkNow(play) < 0.98) return;
            var due = new List<SceneFigure>(play.Falls);
            play.Falls.Clear();
            foreach (SceneFigure figure in due)
            {
                if (figure.Index >= 0 && figure.Index < play.World.Fighters.Count) LayDead(play.World, play.World.Fighters[figure.Index]);
                figure.Pose = "lie";
            }
        }

        /// <summary>
        /// stage.js:655 stepScene: move the scene on by `dt` s of the world's clock. Returns what fell due: a line coming up (its index), 'done' at the end.
        /// The world itself is stepped by the page (or the test), the scene's posing each step through `Think`.
        /// </summary>
        public List<SceneDue> Step(ScenePlay play, double dt)
        {
            var due = new List<SceneDue>();
            if (play.Done) return due;
            if (play.Time == 0 && play.Index == 0 && !play.Started)
            {
                play.Started = true;
                due.Add(new SceneDue { Line = 0 });
                SceneLine first = play.Lines.Count > 0 ? play.Lines[0] : null;
                BeginLine(play, first);
                List<SceneWord> opening = Words(first);
                if (play.Staged || opening.Count == 0 || opening[0].Word != "cut") SetScene(play);
            }
            play.Time += dt;
            play.Into += dt;
            // In a cut, the scene is set once the dark has closed.
            if (play.CutAt.HasValue && !play.Set && play.Time - play.CutAt.Value >= _spec.CutClose) SetScene(play);
            FallStep(play);
            RollStep(play);
            SceneLine line = play.Index < play.Lines.Count ? play.Lines[play.Index] : null;
            if (line != null && play.Into >= LineLength(play, play.Index))
            {
                play.Index += 1;
                play.Into = 0;
                if (play.Index >= play.Lines.Count)
                {
                    play.Done = true;
                    // (At ease no longer: whatever comes next has them as it finds them.)
                    foreach (Fighter fighter in play.World.Fighters) fighter.Ease = JsValue.Undefined;
                    due.Add(new SceneDue { Done = true });
                }
                else
                {
                    due.Add(new SceneDue { Line = play.Index });
                    BeginLine(play, play.Lines[play.Index]);
                }
            }
            if (play.Lines.Count == 0 && !play.Done)
            {
                play.Done = true;
                due.Add(new SceneDue { Done = true });
            }
            return due;
        }

        /// <summary>stage.js:693 sceneThink: each step of the world while the scene plays: the poses as the stage has them (the page or the test calls it in the world's think).</summary>
        public void Think(ScenePlay play)
        {
            if (play == null || play.Done) return;
            if (play.Staged)
            {
                PoseSetFigures(play.World, play.Figures, play.Time);
                return;
            }
            // (The fighting over: every man still on his feet stands at ease, the hero too while he is not stooped or down by the body.)
            foreach (Fighter fighter in play.World.Fighters) if (fighter.State == FighterStates.Up && fighter.Kneel == null) fighter.Ease = EaseFor(fighter, false, play.World.Time);
            PoseHero(play);
        }

        /// <summary>stage.js:708 sceneHeld: the world's men the scene holds (they think nothing of their own while it plays): a set's every figure; on a battle's field, everyone.</summary>
        public List<int> Held(ScenePlay play)
        {
            var ids = new List<int>();
            if (play == null || play.Done) return ids;
            if (play.Staged)
            {
                foreach (SceneFigure figure in play.Figures) if (figure.Index >= 0 && figure.Index < play.World.Fighters.Count) ids.Add(play.World.Fighters[figure.Index].Id);
            }
            else foreach (Fighter fighter in play.World.Fighters) ids.Add(fighter.Id);
            return ids;
        }

        /// <summary>stage.js:715 skipSceneLine: skip to the next line (a tap), once the line has been up a moment.</summary>
        public bool SkipLine(ScenePlay play)
        {
            if (play.Done || play.Into < _spec.SkipAfter) return false;
            play.Into = LineLength(play, play.Index);
            return true;
        }

        /// <summary>stage.js:722 sceneLook: what the screen shows now.</summary>
        public SceneLook Look(ScenePlay play)
        {
            double black = 0;
            if (play.CutAt.HasValue)
            {
                double t = play.Time - play.CutAt.Value;
                black = t < _spec.CutClose ? Smooth(t / _spec.CutClose) : 1 - Smooth((t - _spec.CutClose - _spec.CutHold) / _spec.CutLift);
            }
            black = Js.Max(black, DarkNow(play));
            double bars = play.Done ? 0 : Smooth(play.Time / _spec.Bars);
            SceneLine line = play.Index < play.Lines.Count ? play.Lines[play.Index] : null;
            bool cutting = false;
            foreach (SceneWord w in Words(line)) if (w.Word == "cut") cutting = true;
            bool opening = play.Staged && play.Index == 0 && play.Time < _spec.OpenDark;
            bool shown = line != null && !opening && (!cutting || play.Time - (play.CutAt ?? 0) >= _spec.CutClose);
            var look = new SceneLook { Black = Js.Max(0, Js.Min(1, black)), Bars = bars };
            if (shown)
            {
                look.HasLine = true;
                look.Who = line.Who;
                look.Text = StoryLife.Text(line.Text, play.Language);
            }
            return look;
        }

        /// <summary>stage.js:739 setFocus: a set's camera at `time` s into it: its own shot, drifting as it says.</summary>
        public static SceneFocus SetFocus(SceneCamera camera, double time)
        {
            if (camera?.Target == null) return null;
            return new SceneFocus
            {
                Target = (double[])camera.Target.Clone(),
                Yaw = camera.Yaw + (camera.DriftYaw ?? 0) * time,
                Pitch = camera.Pitch,
                Distance = camera.Distance * Js.Max(0.5, 1 + ((camera.DriftDistance ?? 0) * time) / 10),
            };
        }

        /// <summary>stage.js:751 sceneFocus: where the scene's camera looks, and from where.</summary>
        public SceneFocus Focus(ScenePlay play)
        {
            if (play.Staged) return SetFocus(play.Camera, play.Time - play.CameraAt);
            Fighter hero = HeroOf(play);
            Fighter body = SubjectOf(play);
            if (hero == null) return null;
            double[] head = PointOf(hero, P.Pelvis);
            double[] lying = body != null ? PointOf(body, P.Pelvis) : head;
            double[] middle = { (head[0] + lying[0]) / 2, Js.Min(head[1], 0.9) * 0.5 + _spec.CameraLift, (head[2] + lying[2]) / 2 };
            double across = JsMath.Atan2(head[2] - lying[2], head[0] - lying[0]);
            // (The side chosen once the scene is set, and kept: the camera does not jump from side to side as he moves.)
            if (play.Set && !play.CameraTurn.HasValue) play.CameraTurn = CameraTurn(play.World, middle, across);
            return new SceneFocus { Target = middle, Yaw = across + (play.CameraTurn ?? _spec.CameraTurn), Pitch = _spec.CameraPitch, Distance = _spec.CameraDistance };
        }

        /// <summary>stage.js:766 sceneCameraTurn: the way round the two of them the camera stands (rad off the line from the body to him): its own, else one no wall hides.</summary>
        private double CameraTurn(World world, double[] middle, double across)
        {
            var turns = new List<double> { _spec.CameraTurn };
            turns.AddRange(_spec.CameraTurns);
            var yaws = new List<double>();
            foreach (double turn in turns) yaws.Add(across + turn);
            double? yaw = ClearYaw(world, new[] { middle[0], middle[2] }, _spec.CameraDistance * JsMath.Cos(_spec.CameraPitch), yaws);
            if (!yaw.HasValue) return _spec.CameraTurn;
            for (int i = 0; i < turns.Count; i++) if (across + turns[i] == yaw.Value) return turns[i];
            return double.NaN;
        }

        /// <summary>
        /// stage.js:777 sceneClearYaw: of the camera's ways round a point on the floor (`yaws`, rad, in the order wanted; the camera `reach` m out on the
        /// floor), the first from which no wall or screen of the field's works stands between it and the point; null if every one is hidden.
        /// </summary>
        public static double? ClearYaw(World world, double[] at, double reach, IReadOnlyList<double> yaws)
        {
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            var walls = new List<Wall>();
            if (works != null)
            {
                if (works.Walls != null) walls.AddRange(works.Walls);
                if (works.Screens != null) walls.AddRange(works.Screens);
            }
            // Whether the floor's line from a to b crosses the wall's (2D: a wall stands taller than the shot's low eye).
            double Side(double[] p, double[] q, double[] r) => (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]);
            bool Crosses(double[] a, double[] b, Wall wall) => Side(a, b, wall.A) * Side(a, b, wall.B) < 0 && Side(wall.A, wall.B, a) * Side(wall.A, wall.B, b) < 0;
            foreach (double yaw in yaws)
            {
                double[] eye = { at[0] + JsMath.Cos(yaw) * reach, at[1] + JsMath.Sin(yaw) * reach };
                bool hidden = false;
                foreach (Wall wall in walls) if (Crosses(at, eye, wall)) { hidden = true; break; }
                if (!hidden) return yaw;
            }
            return null;
        }
    }
}
