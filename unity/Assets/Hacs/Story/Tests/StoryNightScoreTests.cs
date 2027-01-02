using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>What The Last Night sounds of: each sound of the world once and as near as the watch's rule has it, the player's own breath and heart, coals, boards, wind and paper, and the stillness between.</summary>
    public class StoryNightScoreTests
    {
        private static readonly Lazy<StoryPlace> PlaceOnce = new Lazy<StoryPlace>(() => StoryPlace.Load(StoryFiles.Content, "lastnight"));
        private static readonly Lazy<StoryLevel> LevelOnce = new Lazy<StoryLevel>(() => StoryLevel.Load(StoryFiles.Content, "lastnight"));
        private static StoryPlace Place => PlaceOnce.Value;

        private static StoryScore Score() => new StoryScore(LevelOnce.Value, Place, Place.Hung);

        private static StoryView Night(double[] ear, bool roofed = true) => new StoryView
        {
            Story = "lastnight", Area = "house", Bouts = 1, Why = "begin", Open = new string[0], Ear = ear, Roofed = roofed, Who = "father", Air = 1, BreathReach = 0.8,
        };

        private static List<StoryCue> For(StoryScore score, StoryView view, double seconds, Action<double> change = null)
        {
            var heard = new List<StoryCue>();
            for (double t = 0; t < seconds; t += 0.05) { change?.Invoke(t); score.Plan(view, 0.05, heard); }
            return heard;
        }

        private static readonly double[] Bed = { 20.75, 0.5, 28.7 };

        [Test]
        public void TheWorldsSoundsArePlayedOnceAndAsNearAsTheyAre()
        {
            StoryView view = Night(Bed);
            StoryScore score = Score();
            view.Sounds = new[] { new StorySound { Kind = "talk", X = 30, Y = 1.5, Z = 28.7, Reach = 36, Near = 0.4, Id = 3 }, new StorySound { Kind = "scream", X = 60, Y = 1.4, Z = 10, Reach = 170, Near = 0.5, Id = 4 } };
            view.Cry = new StoryCry { Voice = "female" };
            List<StoryCue> heard = For(score, view, 0.5);
            StoryCue talk = heard.Single(s => s.Cause == "talk"), scream = heard.Single(s => s.Cause == "scream");
            // (nine metres off and four tenths near: it carries fifteen here, the wall's half counted already)
            Assert.That(talk.Level, Is.EqualTo(StoryScore.Edge + 20 * Math.Log10(9.3 / 0.6)).Within(0.6));
            Assert.That(talk.Better == "talk-ja" && talk.Tone == null && talk.Set == null, Is.True, "his words are a recording or nothing");
            Assert.That(heard.Count(s => s.Cause == "his cough"), Is.EqualTo(1), "what is real of him is heard");
            Assert.That(scream.Set, Is.EqualTo("voice-female-flee"));
            view.Sounds = new[] { view.Sounds[1], new StorySound { Kind = "beam", X = 41, Y = 1.5, Z = 19.2, Reach = 26, Near = 0.1, Id = 5 } };
            Assert.That(For(score, view, 0.5).Select(s => s.Cause).Where(c => c == "talk" || c == "scream" || c == "beam"), Is.EquivalentTo(new[] { "beam" }));
        }

        [Test]
        public void HisBreathIsHeardByHimAndNotWhileHeHoldsIt()
        {
            StoryView view = Night(Bed);
            StoryScore score = Score();
            List<StoryCue> rest = For(score, view, 30).Where(s => s.Cause == "himself").ToList();
            Assert.That(rest.Count, Is.InRange(6, 8), "a breath every four seconds and more");
            Assert.That(rest.All(s => s.Inside && s.Better == "breath-fear-male"), Is.True);
            view.Holding = true;
            view.Nearest = 3;
            List<StoryCue> held = For(score, view, 10).Where(s => s.Cause == "himself").ToList();
            Assert.That(held.All(s => s.Tone == "heart"), Is.True, "his heart alone");
            Assert.That(held.Count, Is.InRange(17, 22), "two beats a second, a man three metres off");
            view.Holding = false;
            Assert.That(For(score, view, 0.2).Count(s => s.Better == "breath-hold-male"), Is.EqualTo(1), "let go");
            view.Nearest = double.PositiveInfinity;
            view.BreathReach = 5.8;
            Assert.That(For(score, view, 30).Count(s => s.Better == "breath-fear-male"), Is.InRange(14, 18), "spent");
            Assert.That(For(score, view, 5).Any(s => s.Tone == "heart"), Is.False, "nobody near");
            view.Who = "daughter";
            view.Sounds = new[] { new StorySound { Kind = "gasp", X = Bed[0], Y = 0.5, Z = Bed[2], Reach = 7, Near = 1, Id = 1 } };
            Assert.That(For(score, view, 0.1).Count(s => s.Better == "gasp-female"), Is.EqualTo(1));
        }

        [Test]
        public void CoalsBoardsAndPaperEachFromItsPlaceAndStillnessBetween()
        {
            StoryLight coal = Place.Lights.First(l => l.Show == "ember" && !Place.Air.Exists(a => a.Kind == "embers" && Math.Abs(a.At[0] - l.At[0]) + Math.Abs(a.At[1] - l.At[1]) < 1.5));
            StoryView view = Night(new[] { coal.At[0] + 2, 1.5, coal.At[1] });
            List<StoryCue> heard = For(Score(), view, 120);
            Assert.That(heard.Count(s => s.Tone == "embers"), Is.InRange(8, 60));
            Assert.That(heard.Count / 120.0, Is.LessThan(1.2), "more still than not");
            view = Night(Bed);
            view.Steps = new[] { new StoryStep { Fighter = 5, X = 26, Z = 28.7, Near = 0.3, Reach = 7.5, Ground = "floorboards" } };
            Assert.That(For(Score(), view, 20).Count(s => s.Set == "floor-creak"), Is.InRange(5, 12));
            view.Lanterns = new[] { new[] { 26, 1.8, 28.7, 6.5, 1, 1 }, new[] { 60, 1.8, 28.7, 6.5, 1, 1 }, new[] { 22, 1.8, 28.7, 6.5, 1, 0.0 } };
            Assert.That(For(Score(), view, 60).Where(s => s.Set == "torch-swing").Select(s => s.Cause).Distinct(), Is.EqualTo(new[] { "torch 0" }), "the torch near him, not the far one nor the lantern");
            view.Steps[0].Ground = null;
            Assert.That(For(Score(), view, 20).Any(s => s.Set == "floor-creak"), Is.False, "snow does not creak like a board");
            int paper = Place.Stones.IndexOf("paper");
            Assert.That(paper, Is.GreaterThanOrEqualTo(0));
            view = Night(new[] { Place.Ground[paper].At[0] + 3, 1.5, Place.Ground[paper].At[1] + 3 });
            StoryScore score = Score();
            bool out_ = true;
            int flutters = 0;
            for (double t = 0; t < 180; t += 0.05)
            {
                var now = new List<StoryCue>();
                score.Plan(view, 0.05, now);
                foreach (StoryCue s in now.Where(s => s.Tone == "paper")) { flutters++; out_ &= score.Gust > 0; Assert.That(s.Through.Open || s.Through.Loss < 14, Is.True, "not behind itself"); }
            }
            Assert.That(flutters, Is.InRange(5, 40));
            Assert.That(out_, Is.True, "only while it blows");
        }

        [Test]
        public void TheAirIsWindAloneAndSinksWhenSomebodyStandsNear()
        {
            StoryView view = Night(Bed, roofed: false);
            StoryBeds open = Score().Air(view, 1.6);
            Assert.That(double.IsNegativeInfinity(open.Rain) && double.IsNegativeInfinity(open.Surf) && double.IsNegativeInfinity(open.Roof), Is.True, "it snows, and there is no sea");
            view.Nearest = 2;
            Assert.That(Score().Air(view, 1.6).Wind, Is.EqualTo(open.Wind - 6).Within(1e-9));
            view.Roofed = true;
            Assert.That(Score().Air(view, 1.6).Wind, Is.LessThan(open.Wind - 10));
        }

        [Test]
        public void AManWhoSpeaksIsHeardByWhatIsRealOfHimEveryTime()
        {
            StoryView view = Night(Bed);
            StoryScore score = Score();
            int torch = Place.Men.FindIndex(m => m.Id == "a1") + 1, black = Place.Men.FindIndex(m => m.Id == "black1") + 1, id = 0;
            string[] Say(string kind, int who, double silence)
            {
                view.Sounds = null;
                For(score, view, silence);
                view.Sounds = new[] { new StorySound { Kind = kind, X = 27, Y = 1.5, Z = 28.7, Reach = 36, Near = 0.6, Id = ++id, Fighter = who } };
                return For(score, view, 0.05).Where(s => s.Cause.StartsWith("his ", StringComparison.Ordinal)).Select(s => s.Set).ToArray();
            }
            Assert.That(Say("talk", torch, 1), Is.EqualTo(new[] { "cough" }), "after a silence his throat");
            Assert.That(Say("talk", torch, 1.7)[0], Is.EqualTo("lamellarstep"), "then his armour");
            Assert.That(Say("talk", torch, 1.7)[0], Is.EqualTo("lamellarstep"));
            Assert.That(Say("talk", torch, 5), Is.EqualTo(new[] { "breath-male-out" }), "by turns");
            Assert.That(Say("talk", black, 5), Is.EqualTo(new[] { "breath-mask", "lamellarstep" }), "the black one is a mask and plates");
            Assert.That(Say("shout", torch, 5), Is.EqualTo(new[] { "breath-male-in", "lamellarstep", "lamellarstep" }), "a sharp breath, and his gear jerked round");
            score.Spoken = set => set == "talk-ja";
            Assert.That(Say("talk", torch, 5), Is.Empty, "recorded words need nothing in their place");
        }

        [Test]
        public void HornsScrapeAlongTheBeamInFourTakesFromOverhead()
        {
            StoryView view = Night(Bed);
            StoryScore score = Score();
            var takes = new HashSet<string>();
            for (int id = 1; id <= 4; id++)
            {
                view.Sounds = new[] { new StorySound { Kind = "horns", X = 24, Y = 1.85, Z = 28.7, Reach = 14, Near = 0.7, Id = id } };
                StoryCue cue = For(score, view, 0.05).Single(s => s.Cause == "horns");
                takes.Add(cue.Tone);
                Assert.That(cue.At[1], Is.EqualTo(1.85));
                Assert.That(cue.Better, Is.EqualTo("horn-scrape"), "a recording by that name is taken up when there is one");
            }
            Assert.That(takes.Count, Is.EqualTo(4));
            for (int take = 0; take < 4; take++)
            {
                float[] y = StoryTones.Scrape(take);
                Assert.That(y.All(s => !float.IsNaN(s) && Math.Abs(s) <= 0.901f) && y.Max(s => Math.Abs(s)) > 0.4, Is.True);
                Assert.That((double)y.Length / StoryTones.Rate, Is.InRange(0.6, 1.05));
                Assert.That(Math.Abs(y[0]) + Math.Abs(y[y.Length - 1]), Is.LessThan(0.01), "no click");
                Assert.That(StoryTones.Scrape(take), Is.EqualTo(y));
            }
        }

        [Test]
        public void TheBlackOnesBreatheInTheirMasks()
        {
            Assert.That(Place.Men.Count(m => m.Work != null && m.Work.Set == "breath-mask" && m.Work.Always), Is.EqualTo(3));
        }
    }
}
