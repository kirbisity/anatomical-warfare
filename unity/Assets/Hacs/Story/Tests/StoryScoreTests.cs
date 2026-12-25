using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>What Dunnottar sounds of: the tones the game makes itself, and the rule of what is heard, where and when. (How it sounds is for ears.)</summary>
    public class StoryScoreTests
    {
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;
        private static StoryPlace Place => StorySeaTests.PlaceOnce.Value;

        private static StoryView Card(string area, int bouts = 1, string why = "begin", int bell = 6, double[] ear = null, string[] open = null) =>
            new StoryView { Story = "dunnottar", Area = area, Bouts = bouts, Why = why, Bell = bell, Bells = 8, Open = open ?? new string[0], Ear = ear ?? new double[] { 0, 48, 0 } };

        private static double Loud(float[] y, double from, double to)
        {
            double sum = 0;
            int a = (int)(from * StoryTones.Rate), b = Math.Min(y.Length, (int)(to * StoryTones.Rate));
            for (int i = a; i < b; i++) sum += (double)y[i] * y[i];
            return Math.Sqrt(sum / Math.Max(1, b - a));
        }

        // How strong one pitch is in a stretch of it.
        private static double Pitch(float[] y, double hertz, double from, double to)
        {
            double re = 0, im = 0;
            int a = (int)(from * StoryTones.Rate), b = (int)(to * StoryTones.Rate);
            for (int i = a; i < b; i++)
            {
                double w = 2 * Math.PI * hertz * i / StoryTones.Rate;
                re += y[i] * Math.Cos(w);
                im += y[i] * Math.Sin(w);
            }
            return 2 * Math.Sqrt(re * re + im * im) / (b - a);
        }

        [Test]
        public void TheTonesAreMadeCleanAndTheSameEachTime()
        {
            var tones = new Dictionary<string, Func<float[]>> { ["bell"] = () => StoryTones.Bell(), ["slab"] = () => StoryTones.Slab() };
            for (int i = 0; i < 4; i++) { int man = i; tones["snore-" + i] = () => StoryTones.Snore(man); tones["talk-" + i] = () => StoryTones.Talk(man); }
            tones["heart"] = StoryTones.Heart; tones["embers"] = () => StoryTones.Embers(); tones["mats"] = StoryTones.Mats; tones["snowfall"] = StoryTones.Snowfall; tones["dog"] = StoryTones.Dog;
            foreach (KeyValuePair<string, Func<float[]>> tone in tones)
            {
                float[] y = tone.Value();
                Assert.That(y.All(s => !float.IsNaN(s) && Math.Abs(s) <= 0.901f), Is.True, tone.Key + " neither breaks nor clips");
                Assert.That(y.Max(s => Math.Abs(s)), Is.GreaterThan(0.4), tone.Key);
                Assert.That(Math.Abs(y[0]) + Math.Abs(y[y.Length - 1]), Is.LessThan(0.01), tone.Key + " begins and ends at nothing");
                Assert.That(Math.Abs(y.Average(s => (double)s)), Is.LessThan(0.02), tone.Key + " has no offset");
                Assert.That(tone.Value(), Is.EqualTo(y), tone.Key + " is the same each time");
            }
            float[] bell = StoryTones.Bell();
            Assert.That(Pitch(bell, 1240, 0.05, 0.4), Is.GreaterThan(4 * Pitch(bell, 1400, 0.05, 0.4)), "the nominal rings");
            Assert.That(Pitch(bell, 733.5, 0.1, 1.5), Is.GreaterThan(4 * Pitch(bell, 800, 0.1, 1.5)), "and the minor third under it");
            Assert.That(Pitch(bell, 310, 4, 6), Is.GreaterThan(3 * Pitch(bell, 1240, 4, 6)), "the hum is what is left");
            Assert.That(Loud(bell, 0, 0.5), Is.GreaterThan(4 * Loud(bell, 5, 6)), "it dies away");
            float[] snore = StoryTones.Snore(0);
            Assert.That(Loud(snore, 0.4, 1.0), Is.GreaterThan(4 * Loud(snore, 1.45, 1.6)), "a breath, then a rest");
            Assert.That(Loud(snore, 2, 2.6), Is.GreaterThan(2 * Loud(snore, 1.45, 1.6)), "and the breath out");
        }

        [Test]
        public void ARestIsRungOnTheChapelsBellAndTheCountTellsTheTide()
        {
            Assert.That(Place.Hung, Is.Not.Null, "the bell hangs somewhere");
            Assert.That(Place.Hung[1], Is.InRange(54, 58));
            var sounds = new StoryScore(Level, Place, Place.Hung);
            var heard = new List<StoryCue>();
            sounds.Plan(Card("moor"), 0.03, heard);
            Assert.That(heard, Is.Empty, "nothing at the start");
            sounds.Plan(Card("moor", 2, "rest", 7), 0.03, heard);
            Assert.That(heard.Count(s => s.Tone == "bell"), Is.EqualTo(8));
            Assert.That(heard.All(s => s.Far), Is.True, "over the whole rock");
            Assert.That(heard.Select(s => s.After).Distinct().Count(), Is.EqualTo(8), "one after another");
            heard.Clear();
            sounds.Plan(Card("moor", 3, "wake", 7), 0.03, heard);
            Assert.That(heard, Is.Empty, "a waking is not rung");
            StoryFacts facts = StoryRules.Begin(Level);
            for (int rests = 0; rests < 8; rests++)
            {
                Assert.That(StoryClock.Tide(Level, facts) == "low", Is.EqualTo(StoryScore.Strokes(StoryClock.BellOfDay(Level, facts)) % 2 == 0), "an even count: the sea is out");
                StoryClock.Rest(Level, facts);
            }
        }

        [Test]
        public void ADoorIsHeardByWhatItIsAndOnlyWhenItMoves()
        {
            var sounds = new StoryScore(Level, Place, null);
            var heard = new List<StoryCue>();
            sounds.Plan(Card("pends", open: new[] { "chapel-crypt" }), 0.03, heard);
            Assert.That(heard, Is.Empty, "a door that stands open makes no sound");
            sounds.Plan(Card("pends", open: new[] { "chapel-crypt", "fiddle-gate" }), 0.03, heard);
            Assert.That(heard.Select(s => s.Set), Is.EqualTo(new[] { "portcullis-chain", "portcullis-slam" }));
            Assert.That(heard[0].At[0], Is.EqualTo(29).Within(1), "at the gate, not at the windlass");
            Assert.That(heard.All(s => s.Cause == "door fiddle-gate"), Is.True);
            heard.Clear();
            sounds.Plan(Card("graveyard", open: new[] { "chapel-crypt", "fiddle-gate", "graveyard-crypt" }), 0.03, heard);
            Assert.That(heard.Single().Tone, Is.EqualTo("slab"));
            heard.Clear();
            sounds.Plan(Card("watergate", open: new[] { "chapel-crypt", "fiddle-gate", "graveyard-crypt", "watergate-postern" }), 0.03, heard);
            Assert.That(heard.Select(s => s.Set), Is.EqualTo(new[] { "door-creak", "shackle" }), "an iron yett");
            heard.Clear();
            sounds.Plan(Card("moor", 2, "wake"), 0.03, heard);
            Assert.That(heard, Is.Empty, "a new world's doors are where they are");
        }

        [Test]
        public void TheSleepersTheManInTheHoleAndTheWaterAreHeardWhereTheyAre()
        {
            var stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            StoryRun run = StoryRun.Begin(Level, stage);
            StoryMan sleeper = stage.Place.Men.Find(m => m.Id == "sleeper-1");
            Hacs.Sim.Physics.Fighters.PlaceOnFloor(stage.World.Fighters[0], sleeper.Post[0] + 2, sleeper.Post[2] - 2, 45, 0);
            double[][] asleep = stage.Minds.Asleep(stage.World);
            Assert.That(asleep.Length, Is.InRange(2, 6), "those of the rooms next to him, not all ten");
            Assert.That(stage.Bound(run.Facts), Is.Not.Null);
            var sounds = new StoryScore(Level, Place, null);
            List<StoryCue> For(StoryView card, double seconds)
            {
                var heard = new List<StoryCue>();
                for (double t = 0; t < seconds; t += 0.05) sounds.Plan(card, 0.05, heard);
                Assert.That(heard.All(s => s.At.All(v => !double.IsNaN(v)) && s.Level > 10 && s.Speed > 0.5 && s.Cause != null), Is.True);
                return heard;
            }
            StoryView lodgings = Card("lodgings", ear: new[] { sleeper.Post[0], 46.5, sleeper.Post[2] });
            lodgings.Asleep = asleep;
            Assert.That(For(lodgings, 30).Count(s => s.Tone != null && s.Tone.StartsWith("snore-", StringComparison.Ordinal)), Is.InRange(asleep.Length * 4, asleep.Length * 8), "a breath every four or five seconds each");
            StoryView hole = Card("sump", ear: new[] { 200.0, 11.6, 27 });
            hole.Bound = stage.Bound(run.Facts);
            List<StoryCue> below = For(hole, 60);
            Assert.That(below.Count(s => s.Set == "voice-male-moan"), Is.InRange(2, 6));
            Assert.That(below.Count(s => s.Set == "drip"), Is.InRange(12, 52));
            StoryView window = Card("litroom", ear: new[] { 217.0, 51.6, 47 });
            window.Bound = hole.Bound;
            List<StoryCue> up = For(window, 45).Where(s => s.Set == "voice-male-moan").ToList();
            Assert.That(up.Count, Is.GreaterThan(0), "up the shaft into the room over him");
            Assert.That(up.All(s => s.Dull < 1000), Is.True, "dull");
            window.Area = "greatchamber";
            Assert.That(For(window, 60).Count(s => s.Set == "voice-male-moan"), Is.Zero, "and nowhere else up there");
        }

        [Test]
        public void ASoundIsHeardThroughWhatStandsBetween()
        {
            var ear = new StoryEar(Place);
            StoryMan one = Place.Men.Find(m => m.Id == "sleeper-1"), two = Place.Men.Find(m => m.Id == "sleeper-2"), next = Place.Men.Find(m => m.Id == "sleeper-3");
            double[] Head(StoryMan man) => new[] { man.Post[0], man.Post[1] + 0.3, man.Post[2] };
            StoryBetween open = ear.Between(Head(two), new[] { one.Post[0], 46.6, one.Post[2] - 1 }, null);
            Assert.That(open.Open, Is.True, "his neighbour in the same room");
            Assert.That(open.Loss, Is.Zero);
            StoryBetween wall = ear.Between(Head(next), new[] { one.Post[0], 46.6, one.Post[2] - 1 }, null);
            TestContext.Out.WriteLine("between: next room " + wall.Walls + " walls, " + wall.Metres.ToString("0.00") + " m, " + wall.Loss.ToString("0") + " dB, under " + wall.Dull.ToString("0") + " Hz");
            Assert.That(wall.Walls, Is.EqualTo(1), "the next room, a wall between");
            Assert.That(wall.Loss, Is.InRange(15, 30));
            Assert.That(wall.Dull, Is.LessThan(1000));
            StoryBetween above = ear.Between(Head(one), new[] { one.Post[0], 51.6, one.Post[2] - 1 }, null);
            TestContext.Out.WriteLine("between: from the gallery " + above.Floors + " floors, " + above.Metres.ToString("0.00") + " m, " + above.Loss.ToString("0") + " dB, under " + above.Dull.ToString("0") + " Hz");
            Assert.That(above.Floors, Is.EqualTo(1), "the gallery's boards over him");
            Assert.That(above.Walls, Is.Zero);
            Assert.That(above.Loss, Is.LessThan(wall.Loss), "boards let more through than stone");
            // The cellar's door: shut and open.
            StoryDoor door = Place.Doors.Find(d => d.Link == "eastrange-whigs");
            double[] here = { door.At[0], 46.2, door.At[1] - 1.5 }, there = { door.At[0], 45.6, door.At[1] + 2.5 };
            StoryBetween shut = ear.Between(here, there, new string[0]), stands = ear.Between(here, there, new[] { "eastrange-whigs" });
            Assert.That(shut.Doors, Is.EqualTo(1));
            Assert.That(stands.Doors, Is.Zero);
            Assert.That(stands.Loss, Is.LessThan(shut.Loss));
            // In the open it goes over a wall.
            StoryBetween over = ear.Between(new[] { 100.0, 47, 20 }, new[] { 84.0, 49, -36 }, null);
            Assert.That(over.Loss, Is.LessThanOrEqualTo(ear.MostOutside));
        }

        [Test]
        public void TheAirGoesByWhereHeStands()
        {
            var sounds = new StoryScore(Level, Place, null);
            StoryView At(string area, double surf, bool roofed) { StoryView card = Card(area); card.Surf = surf; card.Roofed = roofed; return card; }
            StoryBeds strand = sounds.Air(At("strand", 1, false), 2), green = sounds.Air(At("green", 0, false), 46), gallery = sounds.Air(At("gallery", 0, true), 50), drain = sounds.Air(At("drain", 0.4, true), 25);
            Assert.That(strand.Surf, Is.GreaterThan(strand.Rain).And.GreaterThan(green.Surf + 20), "on the strand the surf is the loudest");
            Assert.That(green.Wind, Is.GreaterThan(strand.Wind), "on the top the wind");
            Assert.That(double.IsNegativeInfinity(gallery.Rain), Is.True);
            Assert.That(gallery.Roof, Is.GreaterThan(50), "under a roof the rain is on the slates");
            Assert.That(double.IsNegativeInfinity(drain.Roof) && double.IsNegativeInfinity(drain.Rain), Is.True, "inside the rock there is no rain");
            Assert.That(drain.Surf, Is.GreaterThan(drain.Wind), "and the sea comes through the stone");
        }

        [Test]
        public void TheSmithsHammerIsHeardInSpellsAndNotWhenHeIsTroubled()
        {
            int smith = Place.Men.FindIndex(m => m.Id == "smith");
            double[] post = Place.Men[smith].Post;
            StoryView yard = Card("stables");
            yard.Ear = new[] { post[0] + 5, post[1] + 1.6, post[2] };
            yard.Working = new[] { new[] { post[0], post[1] + 1, post[2], smith + 1.0 } };
            var sounds = new StoryScore(Level, Place, Place.Hung);
            var heard = new List<StoryCue>();
            for (int i = 0; i < 1200; i++) sounds.Plan(yard, 0.1, heard);
            Assert.That(heard.Count(s => s.Set == "hammer"), Is.InRange(15, 40), "five strokes and a rest, over two minutes");
            Assert.That(heard.Where(s => s.Set == "hammer").All(s => s.Through.Loss < 1), Is.True, "nothing between them");
        }

        [Test]
        public void AStormIsHeardByWhereHeStandsAndItsThunderByHowFarItIs()
        {
            var sounds = new StoryScore(Level, Place, null);
            StoryView green = Card("green"), hall = Card("greatchamber"), drain = Card("drain");
            hall.Roofed = drain.Roofed = true;
            StoryBeds calm = sounds.Air(green, 46);
            sounds.Storm = 1;
            StoryBeds storm = sounds.Air(green, 46);
            Assert.That(storm.Wind, Is.GreaterThan(calm.Wind + 5));
            Assert.That(storm.Rain, Is.GreaterThan(calm.Rain + 5));
            Assert.That(double.IsNegativeInfinity(sounds.Air(drain, 25).Rain), Is.True, "no storm rains into the rock");
            Assert.That(sounds.Thunder(green, 500, 0, 1, out StoryCue near), Is.True);
            Assert.That(sounds.Thunder(green, 6000, 0, 1, out StoryCue far), Is.True);
            Assert.That(near.Set, Is.EqualTo("thunder"));
            Assert.That(far.Set, Is.EqualTo("thunder-far"));
            Assert.That(near.Level, Is.GreaterThan(far.Level + 12));
            Assert.That(near.At[1], Is.GreaterThan(green.Ear[1] + 10), "from above");
            sounds.Thunder(hall, 500, 0, 1, out StoryCue inside);
            Assert.That(inside.Level, Is.LessThan(near.Level));
            Assert.That(inside.Dull, Is.LessThan(2000));
            Assert.That(sounds.Thunder(drain, 6000, 0, 1, out StoryCue _), Is.False, "a far one is not heard inside the rock");
        }

        [Test]
        public void EveryKindOfTheLastNightsSheetHasItsSound()
        {
            var tones = new[] { "talk-0", "talk-1", "talk-2", "talk-3", "mats", "snowfall", "embers", "dog" };
            foreach (string kind in new[] { "talk", "mats", "kneel", "spear", "breath", "gasp", "beam", "shutter", "snowfall", "embers", "dog" })
                for (int number = 0; number < 9; number++)
                {
                    Assert.That(StoryScore.Of(kind, new double[] { 1, 2, 3 }, 18, number, out StoryCue cue), Is.True, kind);
                    Assert.That((cue.Set != null) != (cue.Tone != null), Is.True, kind + " is a recording or a tone");
                    if (cue.Tone != null) Assert.That(tones, Does.Contain(cue.Tone));
                    Assert.That(cue.Level, Is.EqualTo(StoryScore.Edge + 20 * Math.Log10(18)).Within(1e-9), "just heard at the edge of its reach");
                }
            Assert.That(StoryScore.Of("trumpet", new double[3], 18, 0, out StoryCue _), Is.False);
            StoryScore.Heart(0, 0, false, out double rest, out double silent);
            StoryScore.Heart(1, 0.5, true, out double fast, out double loud);
            Assert.That(double.IsNegativeInfinity(silent), Is.True, "nobody hears his heart at peace");
            Assert.That(fast, Is.GreaterThan(rest + 40));
            Assert.That(loud, Is.GreaterThan(50));
        }

        [Test]
        public void EveryNamedGroundHasItsStep()
        {
            var named = new SortedSet<string>(Place.Noise.Where(b => b.Name != null).Select(b => b.Name), StringComparer.Ordinal);
            foreach (string ground in named) TestContext.Out.WriteLine("ground " + ground + ": " + StoryScore.Foot(ground));
            Assert.That(named.Where(g => StoryScore.Foot(g) == null), Is.Empty);
            Assert.That(StoryScore.Foot("gallery boards"), Is.EqualTo("wood"));
            Assert.That(StoryScore.Foot("soft straw"), Is.EqualTo("earth"));
            Assert.That(StoryScore.Foot("wet stone, water going down"), Is.EqualTo("stone"));
        }
    }
}
