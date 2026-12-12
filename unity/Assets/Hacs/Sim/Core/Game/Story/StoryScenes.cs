// The story's scene tables, read (slice B3-S3): runner.js STORY_RUN and STORY_JUDGEMENT, scenes/stage.js STORY_SCENE, scenes/sets.js STORY_SET and
// STORY_SETS, scenes/finale.js STORY_FINALE, from StoryScenesTables.g.cs (gen-story-scenes.mjs, the live modules). Each table is the source's value
// (StoryJs: a plain object an OrderedMap, an array a List); the numbers the code reads are typed once here (RunSpec, SceneSpec), in the source's names.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>runner.js:32 STORY_RUN.</summary>
    public sealed class RunSpec
    {
        public readonly double LeftPlaceMetres, LeftPlaceSeconds, Ahead, PlaceMates, HeroDownSeconds, DecidedSeconds, Step;

        public RunSpec(JsValue run)
        {
            JsValue left = StoryJs.Get(run, "leftPlace");
            LeftPlaceMetres = StoryJs.Get(left, "metres").Number;
            LeftPlaceSeconds = StoryJs.Get(left, "seconds").Number;
            Ahead = StoryJs.Get(run, "ahead").Number;
            PlaceMates = StoryJs.Get(run, "placeMates").Number;
            HeroDownSeconds = StoryJs.Get(run, "heroDownSeconds").Number;
            DecidedSeconds = StoryJs.Get(run, "decidedSeconds").Number;
            Step = StoryJs.Get(run, "step").Number;
        }
    }

    /// <summary>scenes/stage.js:37 STORY_SCENE, typed.</summary>
    public sealed class SceneSpec
    {
        public readonly double LineBase, LineEmpty, LineMost, CutClose, CutHold, CutLift, Bars, SkipAfter, TurnStoop, TurnRoll, TurnToward, Kneel, StandOff;
        public readonly double StoopShare, StoopLean, StoopHandsUp, BowSearch, BowStill, CameraPitch, CameraDistance, CameraLift, CameraTurn, EndHold, Clear, ClearStanding, OpenDark;
        public readonly double[] SprawlArm, SprawlElbow, SprawlLeg, SprawlKnee;
        public readonly double SprawlHead, SprawlSettle;
        public readonly double[] CameraTurns;
        private readonly JsValue _perChar;

        public SceneSpec(JsValue scene)
        {
            JsValue line = StoryJs.Get(scene, "line"), cut = StoryJs.Get(scene, "cut"), turn = StoryJs.Get(scene, "turn"), stoop = StoryJs.Get(scene, "stoop"), bow = StoryJs.Get(scene, "bow");
            JsValue camera = StoryJs.Get(scene, "camera"), sprawl = StoryJs.Get(scene, "sprawl");
            LineBase = StoryJs.Get(line, "base").Number;
            _perChar = StoryJs.Get(line, "perChar");
            LineMost = StoryJs.Get(line, "most").Number;
            LineEmpty = StoryJs.Get(line, "empty").Number;
            CutClose = StoryJs.Get(cut, "close").Number;
            CutHold = StoryJs.Get(cut, "hold").Number;
            CutLift = StoryJs.Get(cut, "lift").Number;
            Bars = StoryJs.Get(scene, "bars").Number;
            SkipAfter = StoryJs.Get(scene, "skipAfter").Number;
            TurnStoop = StoryJs.Get(turn, "stoop").Number;
            TurnRoll = StoryJs.Get(turn, "roll").Number;
            TurnToward = StoryJs.Get(turn, "toward").Number;
            Kneel = StoryJs.Get(scene, "kneel").Number;
            StandOff = StoryJs.Get(scene, "standOff").Number;
            StoopShare = StoryJs.Get(stoop, "share").Number;
            StoopLean = StoryJs.Get(stoop, "lean").Number;
            StoopHandsUp = StoryJs.Get(stoop, "handsUp").Number;
            BowSearch = StoryJs.Get(bow, "search").Number;
            BowStill = StoryJs.Get(bow, "still").Number;
            CameraPitch = StoryJs.Get(camera, "pitch").Number;
            CameraDistance = StoryJs.Get(camera, "distance").Number;
            CameraLift = StoryJs.Get(camera, "lift").Number;
            CameraTurn = StoryJs.Get(camera, "turn").Number;
            CameraTurns = Numbers(StoryJs.Get(camera, "turns"));
            EndHold = StoryJs.Get(scene, "endHold").Number;
            Clear = StoryJs.Get(scene, "clear").Number;
            ClearStanding = StoryJs.Get(scene, "clearStanding").Number;
            OpenDark = StoryJs.Get(scene, "openDark").Number;
            SprawlArm = Numbers(StoryJs.Get(sprawl, "arm"));
            SprawlElbow = Numbers(StoryJs.Get(sprawl, "elbow"));
            SprawlLeg = Numbers(StoryJs.Get(sprawl, "leg"));
            SprawlKnee = Numbers(StoryJs.Get(sprawl, "knee"));
            SprawlHead = StoryJs.Get(sprawl, "head").Number;
            SprawlSettle = StoryJs.Get(sprawl, "settle").Number;
        }

        /// <summary>`perChar[language] ?? perChar.en`.</summary>
        public double PerChar(string language)
        {
            JsValue each = StoryJs.Opt(_perChar, language);
            return (each.IsNullish ? StoryJs.Get(_perChar, "en") : each).Number;
        }

        internal static double[] Numbers(JsValue list)
        {
            List<JsValue> items = StoryJs.ListOf(list);
            var numbers = new double[items.Count];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = items[i].Number;
            return numbers;
        }
    }

    /// <summary>The scene tables, each the source's value (StoryJs), read once per instance from the generated JSON.</summary>
    public sealed partial class StoryScenesTables
    {
        /// <summary>runner.js:32 STORY_RUN.</summary>
        public readonly JsValue StoryRun;
        /// <summary>runner.js:55 STORY_JUDGEMENT.</summary>
        public readonly JsValue StoryJudgement;
        /// <summary>scenes/stage.js:37 STORY_SCENE.</summary>
        public readonly JsValue StoryScene;
        /// <summary>scenes/sets.js:18 STORY_SET.</summary>
        public readonly JsValue StorySet;
        /// <summary>scenes/sets.js:277 STORY_SETS.</summary>
        public readonly JsValue StorySets;
        /// <summary>scenes/finale.js:17 STORY_FINALE.</summary>
        public readonly JsValue StoryFinale;
        public readonly RunSpec Run;
        public readonly SceneSpec Scene;

        private StoryScenesTables()
        {
            DataNode tables = Data.Parse(Json, "StoryScenesTables")["tables"];
            StoryRun = StoryJs.FromData(tables["STORY_RUN"], null);
            StoryJudgement = StoryJs.FromData(tables["STORY_JUDGEMENT"], null);
            StoryScene = StoryJs.FromData(tables["STORY_SCENE"], null);
            StorySet = StoryJs.FromData(tables["STORY_SET"], null);
            StorySets = StoryJs.FromData(tables["STORY_SETS"], null);
            StoryFinale = StoryJs.FromData(tables["STORY_FINALE"], null);
            Run = new RunSpec(StoryRun);
            Scene = new SceneSpec(StoryScene);
        }

        /// <summary>A fresh copy of the tables (a caller may change its own; the source's modules are one per page).</summary>
        public static StoryScenesTables Load() => new StoryScenesTables();
    }
}
