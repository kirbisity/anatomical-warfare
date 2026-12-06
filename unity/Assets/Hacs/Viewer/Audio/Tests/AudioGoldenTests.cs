using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Hacs.Viewer.Audio.Tests
{
    /// <summary>
    /// The forest flagship's sound decided as the page decides it: the cue golden (Golden/duel-sengoku-audio.json, unity/Tools~/audio/cues.mjs: the
    /// page's own engine run on duel-sengoku seed 7) gives each 30 Hz tick's logged events, the men, the listener and the dice the page drew, by
    /// call site; the director fed the same must draw the same dice at the same sites and decide the same sounds: which take, when, from where
    /// in it, at what rate and gain, when its fade starts and when it stops; the synth parts beside them; the voices' count; the beds' gains.
    /// Pure C# (no UnityEngine): Unity's EditMode runner and `dotnet test unity/Tools~/audio/dotnet` run this same file.
    /// </summary>
    public class AudioGoldenTests
    {
        private const double Relative = 1e-9, Absolute = 1e-12;

        private static string GoldenPath([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here) ?? "";
            if (!Path.IsPathRooted(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), dir);
            string path = Path.Combine(dir, "Golden", "duel-sengoku-audio.json");
            return File.Exists(path) ? path : Path.Combine("Assets", "Hacs", "Viewer", "Audio", "Tests", "Golden", "duel-sengoku-audio.json");
        }

        private static AudioJson _golden;
        private static AudioJson Golden => _golden ??= AudioJson.Parse(File.ReadAllText(GoldenPath()));

        /// <summary>The page's dice, replayed in order; each draw must come from the site the page drew it at.</summary>
        private sealed class ReplayDice : IAudioDice
        {
            public readonly Queue<(string Site, double Value)> Left = new Queue<(string, double)>();
            public int Tick, Drawn;

            public double Next(AudioDiceSite site)
            {
                if (Left.Count == 0) Assert.Fail("tick " + Tick + ": the director drew a die at " + site + " where the page drew none");
                (string expected, double value) = Left.Dequeue();
                Assert.That(SiteOf(expected), Is.EqualTo(site), "tick " + Tick + ": die " + Drawn + " (" + expected + ")");
                Drawn++;
                return value;
            }

            private static AudioDiceSite SiteOf(string site)
            {
                switch (site)
                {
                    case "cries.js:memory": return AudioDiceSite.CriesMemory;
                    case "cries.js:Object.tick": return AudioDiceSite.Cries;
                    case "sampled.js:jitter": return AudioDiceSite.Jitter;
                    case "samples.js:Object.pick": return AudioDiceSite.Pick;
                    case "engine.js:breathe": return AudioDiceSite.Breathe;
                    case "ambience.js:Object.update": return AudioDiceSite.Ambience;
                    default: throw new ArgumentException("a die at an unknown site: " + site);
                }
            }
        }

        /// <summary>Every take of every set decoded (as in the golden's run); the lengths and transients of those played are the golden's (ffmpeg at 48 kHz).</summary>
        private sealed class GoldenTakes : ITakeSource
        {
            private readonly Dictionary<string, TakeInfo> _known = new Dictionary<string, TakeInfo>();
            private readonly HashSet<string> _files = new HashSet<string>();

            public GoldenTakes(AudioJson golden)
            {
                int rate = (int)golden.Num("sampleRate");
                foreach (KeyValuePair<string, AudioJson> take in golden["takes"].Fields) _known[take.Key] = TakeInfo.Of((int)take.Value.Num("length"), (int)take.Value.Num("first"), rate);
                foreach (string[] files in SampleBank.Sets.Values) foreach (string file in files) _files.Add(file);
            }

            public bool TryTake(string name, out TakeInfo take)
            {
                if (_known.TryGetValue(name, out take)) return true;
                take = new TakeInfo { Duration = double.NaN, Offset = double.NaN };
                return _files.Contains(name);
            }
        }

        private static void Near(double expected, double actual, string what)
        {
            if (double.IsNaN(expected) && double.IsNaN(actual)) return;
            Assert.That(Math.Abs(actual - expected) <= Relative * Math.Abs(expected) + Absolute, Is.True, what + ": expected " + expected.ToString("R") + ", was " + actual.ToString("R"));
        }

        [Test]
        public void TheForestDuelDecidesAsThePage()
        {
            AudioJson golden = Golden;
            var director = new HacsAudioDirector(_replayDice = new ReplayDice(), new GoldenTakes(golden)) { Place = golden["bout"].Str("place") };
            AudioJson match = golden["bedMatch"];
            for (int bed = 0; bed < AmbiencePlan.Beds.Length; bed++) director.BedMatch[bed] = match.Num(AmbiencePlan.BedFiles[bed], 1);
            Replay(director, Relative);
        }

        /// <summary>
        /// The live game's take source (Play/Resources/HacsAudioTakes.json, the table the golden was made from) decides the same: every take the bank
        /// may pick is in it, and the beds' matches it gives (the synth bed's RMS ÷ the loop's) are the page's to its float32 rounding.
        /// </summary>
        [Test]
        public void TheLiveTakeTableDecidesAsThePage()
        {
            TakeTable table = TakeTable.Parse(File.ReadAllText(TakesPath()));
            foreach (string[] files in SampleBank.Sets.Values) foreach (string file in files) Assert.That(table.Has(file), Is.True, "the take table has no " + file);
            foreach (string file in AmbiencePlan.BedFiles) Assert.That(double.IsNaN(table.LoopRms(file)), Is.False, "the take table has no level for " + file);
            AudioJson golden = Golden;
            var director = new HacsAudioDirector(_replayDice = new ReplayDice(), table) { Place = golden["bout"].Str("place") };
            table.MatchBeds(director);
            AudioJson match = golden["bedMatch"];
            for (int bed = 0; bed < AmbiencePlan.Beds.Length; bed++)
            {
                double page = match.Num(AmbiencePlan.BedFiles[bed]);
                if (!double.IsNaN(page)) Assert.That(Math.Abs(director.BedMatch[bed] - page) <= 1e-6 * page, Is.True, AmbiencePlan.Beds[bed] + " match: " + page.ToString("R") + " vs " + director.BedMatch[bed].ToString("R"));
            }
            Replay(director, 1e-6);
        }

        private static string TakesPath([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here) ?? "";
            if (!Path.IsPathRooted(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), dir);
            string path = Path.Combine(dir, "..", "Play", "Resources", "HacsAudioTakes.json");
            return File.Exists(path) ? path : Path.Combine("Assets", "Hacs", "Viewer", "Audio", "Play", "Resources", "HacsAudioTakes.json");
        }

        private ReplayDice _replayDice;

        /// <summary>The golden's ticks fed to <paramref name="director"/>, every decision compared; the beds' gains within <paramref name="bedTolerance"/> (relative).</summary>
        private void Replay(HacsAudioDirector director, double bedTolerance)
        {
            AudioJson golden = Golden;
            ReplayDice dice = _replayDice;

            var voices = new Dictionary<int, AudioVoice>();
            foreach (AudioJson v in golden["voices"].Items) voices[v.Int("id", 0)] = AudioVoice.FromJson(v);
            var fighters = new List<AudioFighter>();
            var events = new List<SoundEvent>();
            var chainOf = new Dictionary<int, int>();
            var beds = new double[AmbiencePlan.Beds.Length];
            double frameHz = golden["bout"].Num("frameHz");
            double step = 1 / frameHz + 1 / frameHz;
            int takes = 0, synths = 0;

            foreach (AudioJson tick in golden["ticks"].Items)
            {
                int index = tick.Int("tick", 0);
                dice.Tick = index;
                string at = "tick " + index;
                double now = tick.Num("frame") / frameHz;
                Near(tick.Num("now"), now, at + " now");

                AudioJson listener = tick["listener"];
                AudioListenerState ear = director.Listener;
                ear.X = listener["at"][0].Number; ear.Y = listener["at"][1].Number; ear.Z = listener["at"][2].Number;
                for (int k = 0; k < 3; k++)
                {
                    ear.Right[k] = listener["right"][k].Number;
                    ear.Up[k] = listener["up"][k].Number;
                    ear.Forward[k] = listener["forward"][k].Number;
                }
                ear.CircleX = listener["circle"][0].Number; ear.CircleY = listener["circle"][1].Number; ear.CircleZ = listener["circle"][2].Number;
                ear.Makeup = listener.Num("makeup");

                events.Clear();
                foreach (AudioJson e in tick["events"].Items) events.Add(SoundEvent.FromJson(e));
                AudioJson men = tick["fighters"];
                while (fighters.Count < men.Count) fighters.Add(new AudioFighter());
                for (int i = 0; i < men.Count; i++)
                {
                    fighters[i].Read(men[i]);
                    fighters[i].Voice = voices[fighters[i].Id];
                }
                foreach (AudioJson die in tick["dice"].Items) dice.Left.Enqueue((die[0].Text, die[1].Number));

                director.Tick(now, step, events, fighters);

                Assert.That(dice.Left.Count, Is.EqualTo(0), at + ": dice the page drew and the director did not");
                AudioJson candidates = tick["candidates"];
                Assert.That(director.Candidates.Count, Is.EqualTo(candidates.Count), at + ": candidates");
                for (int i = 0; i < candidates.Count; i++)
                {
                    SoundCandidate mine = director.Candidates[i];
                    AudioJson page = candidates[i];
                    string what = at + " candidate " + i;
                    Assert.That(mine.Event.Type, Is.EqualTo(page.Str("type")), what + " type");
                    Near(page.Num("atEar"), mine.AtEar, what + " atEar");
                    Near(page.Num("distance"), mine.Distance, what + " distance");
                    Near(page.Num("reach"), mine.Reach, what + " reach");
                    Assert.That(mine.Played, Is.EqualTo(page.Truthy("played")), what + " played");
                    AudioJson cry = page["cry"];
                    if (cry != null)
                    {
                        Assert.That(mine.Event.Cry, Is.Not.Null, what + " cry");
                        Assert.That(mine.Event.Cry.Kind, Is.EqualTo(cry.Str("kind")), what + " cry kind");
                        Near(cry.Num("delay"), mine.Event.Cry.Delay, what + " cry delay");
                        Near(cry.Num("rate"), mine.Event.Cry.Rate, what + " cry rate");
                        Near(cry.Num("intensity"), mine.Event.Cry.Intensity, what + " cry intensity");
                    }
                }
                Assert.That(director.VoicesAfterPlay, Is.EqualTo(tick.Int("voices", -1)), at + ": voices playing");

                var pageTakes = new List<AudioJson>();
                var pageSynths = new List<AudioJson>();
                foreach (AudioJson cue in tick["cues"].Items) (cue.Str("kind") == "take" ? pageTakes : pageSynths).Add(cue);
                var myTakes = director.Cues.FindAll(c => c.Kind == AudioCueKind.Take);
                var mySynths = director.Cues.FindAll(c => c.Kind == AudioCueKind.Synth);
                Assert.That(myTakes.Count, Is.EqualTo(pageTakes.Count), at + ": takes started");
                Assert.That(mySynths.Count, Is.EqualTo(pageSynths.Count), at + ": synth parts started");
                for (int i = 0; i < myTakes.Count; i++)
                {
                    AudioCue mine = myTakes[i];
                    AudioJson page = pageTakes[i];
                    string what = at + " take " + i + " (" + page.Str("take") + ")";
                    Assert.That(mine.Take, Is.EqualTo(page.Str("take")), what);
                    SameChain(chainOf, page.Int("chain", -1), mine.Chain, what);
                    Near(page.Num("when"), mine.When, what + " when");
                    Near(page.Num("offset"), mine.Offset, what + " offset");
                    Near(page.Num("rate"), mine.Rate, what + " rate");
                    Near(page.Num("peak"), mine.Peak, what + " peak");
                    Near(page.Num("stop"), mine.Stop, what + " stop");
                    Near(page.Num("fadeAt"), mine.FadeAt, what + " fadeAt");
                    Near(page.Num("lowpass"), mine.Lowpass, what + " lowpass");
                    Near(page.Num("fadeIn", 0), mine.FadeIn, what + " fadeIn");
                    takes++;
                }
                for (int i = 0; i < mySynths.Count; i++)
                {
                    AudioCue mine = mySynths[i];
                    AudioJson page = pageSynths[i];
                    string what = at + " synth " + i + " (" + page.Str("family") + ")";
                    Assert.That(mine.Family, Is.EqualTo(page.Str("family")), what);
                    SameChain(chainOf, page.Int("chain", -1), mine.Chain, what);
                    Near(page.Num("when"), mine.When, what + " when");
                    Near(page.Num("gain"), mine.Gain, what + " gain");
                    Near(page.Num("stop"), mine.Stop, what + " stop");
                    Near(page.Num("ends"), mine.Ends, what + " ends");
                    Assert.That(mine.Sources, Is.EqualTo(page.Int("sources", -1)), what + " sources");
                    AudioJson p = page["params"];
                    Assert.That(mine.Params.Surface, Is.EqualTo(p.Str("surface")), what + " surface");
                    Near(p.Num("thud"), mine.Params.Thud, what + " thud");
                    Near(p.Num("seconds"), mine.Params.Seconds, what + " seconds");
                    Near(p.Num("groundGain"), mine.Params.GroundGain, what + " groundGain");
                    Assert.That(mine.Params.Armour, Is.EqualTo(p.Str("armour")), what + " armour");
                    synths++;
                }
                foreach (AudioJson chain in tick["chains"].Items)
                {
                    int id = chain.Int("id", -1);
                    string what = at + " chain " + id;
                    Assert.That(chainOf.ContainsKey(id), Is.True, what + ": no sound of the director's is on it");
                    AudioChain mine = director.Active.Find(c => c.Id == chainOf[id]);
                    Assert.That(mine, Is.Not.Null, what + ": not playing");
                    AudioJson place = chain["at"];
                    Near(place[0].Number, mine.X, what + " x");
                    Near(place[1].Number, mine.Y, what + " y");
                    Near(place[2].Number, mine.Z, what + " z");
                    Near(chain.Num("occlusion"), mine.Occlusion, what + " occlusion");
                    Near(chain.Num("cutoff"), mine.Cutoff, what + " cutoff");
                    Near(chain.Num("send"), mine.Send, what + " send");
                    Near(chain.Num("tail"), mine.Tail, what + " tail");
                    if (chain.Str("type") != null)
                    {
                        Assert.That(mine.Type, Is.EqualTo(chain.Str("type")), what + " type");
                        Near(chain.Num("atEar"), mine.AtEar, what + " atEar");
                    }
                }
                AudioJson bedsNow = tick["beds"];
                if (bedsNow != null) for (int bed = 0; bed < beds.Length; bed++) beds[bed] = bedsNow.Num(AmbiencePlan.BedFiles[bed]);
                for (int bed = 0; bed < beds.Length; bed++)
                {
                    string what = at + " bed " + AmbiencePlan.Beds[bed];
                    if (bedTolerance <= Relative) Near(beds[bed], director.BedGain[bed], what);
                    else Assert.That(Math.Abs(director.BedGain[bed] - beds[bed]) <= bedTolerance * Math.Abs(beds[bed]) + Absolute, Is.True, what + ": expected " + beds[bed].ToString("R") + ", was " + director.BedGain[bed].ToString("R"));
                }
            }

            AudioJson summary = golden["summary"];
            Assert.That(takes, Is.EqualTo(summary.Int("takes", -1)), "takes in all");
            Assert.That(synths, Is.EqualTo(summary.Int("synths", -1)), "synth parts in all");
            Assert.That(dice.Drawn, Is.EqualTo(summary.Int("dice", -1)), "dice in all");
        }

        /// <summary>The golden's chain ids are its own count; each must be one of the director's, the same one throughout.</summary>
        private static void SameChain(Dictionary<int, int> chainOf, int page, AudioChain mine, string what)
        {
            Assert.That(mine, Is.Not.Null, what + ": no chain");
            if (chainOf.TryGetValue(page, out int known)) Assert.That(mine.Id, Is.EqualTo(known), what + ": its chain");
            else
            {
                Assert.That(chainOf.ContainsValue(mine.Id), Is.False, what + ": a chain the page split");
                chainOf[page] = mine.Id;
            }
        }

        [Test]
        public void Mulberry32IsTheGoldensStream()
        {
            // cues.mjs mulberry32(7)'s first draws (the dice the golden replays are its stream, so the live dice are the same kind).
            var dice = new Mulberry32Dice(7);
            AudioJson first = Golden["ticks"][0]["dice"];
            Assert.That(dice.Next(AudioDiceSite.Pick), Is.EqualTo(first[0][1].Number));
            Assert.That(dice.Next(AudioDiceSite.Pick), Is.EqualTo(first[1][1].Number));
        }

        [Test]
        public void TheEarRidesInTheTickJson()
        {
            const string ear = "\"ear\":{\"x\":1,\"y\":1.6,\"z\":-2,\"radius\":20}";
            Assert.That(AudioJson.WithField(null, ear), Is.EqualTo("{" + ear + "}"));
            Assert.That(AudioJson.WithField("{}", ear), Is.EqualTo("{" + ear + "}"));
            string keys = AudioJson.WithField("{\"keys\":[{\"code\":\"KeyW\"}],\"blur\":true}", ear);
            Assert.That(keys, Is.EqualTo("{\"keys\":[{\"code\":\"KeyW\"}],\"blur\":true," + ear + "}"));
            AudioJson parsed = AudioJson.Parse(keys);
            Assert.That(parsed["ear"].Num("z"), Is.EqualTo(-2));
            Assert.That(parsed.Truthy("blur"), Is.True);
        }

        [Test]
        public void TheOpenAirHasNoReverb()
        {
            AudioRoom open = Acoustics.OpenRoom();
            Assert.That(open.Enclosure, Is.EqualTo(0));
            Assert.That(open.Wet, Is.EqualTo(0));
            Assert.That(Acoustics.ReverbSend(open, 5), Is.EqualTo(0));
            Near(1 - 25 / 30.0, Acoustics.OpenAirSend(open, 5), "the open-air tail at 5 m");
        }

        [Test]
        public void AShutRoomRingsBySabine()
        {
            // A box 4 m across with a roof 3 m up: every ray meets a wall (the rising ones the roof), so it keeps nearly all its energy.
            var hits = new double[Acoustics.RayCount];
            for (int i = 0; i < 8; i++) hits[i] = 2;
            for (int i = 8; i < 11; i++) hits[i] = 3 / Math.Sqrt(0.5) / 1.5;
            hits[11] = 1.4;
            var room = new AudioRoom();
            Acoustics.RoomFromProbe(hits, room);
            Assert.That(room.Enclosure, Is.EqualTo(1));
            Assert.That(room.Roofed, Is.True);
            double meanFree = (8 * 2 + 3 * (3 / Math.Sqrt(0.5) / 1.5) + 1.4) / 12;
            Near(0.04 * meanFree / Acoustics.Absorption, room.Rt60, "rt60");
        }
    }
}
