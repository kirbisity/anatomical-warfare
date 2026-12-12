// src/story/scenes/finale.js (slice B3-S3): the Hun River finale: he lies dying under the company flag, and the life he lived comes back to him. Pure (no
// DOM): the page films it, the tests run it. What he sees is drawn from the life the player lived: the flashback pool (chapters/flashbacks.js, the
// writer's), each entry shown only if its `when(life)` holds; of those, a few by their `weight` (a seeded draw: the same life always sees the same things,
// another life other things), with what a life cannot leave out kept in. They come in the order he lived them. Then the `last` lines.
using System;
using Hacs.Sim.Engine;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A look of the screen: `{ grey, warm, dim, vignette, to?: { grey, dim } }`.</summary>
    public sealed class FinaleScreen
    {
        public double Grey, Warm, Dim, Vignette;
        public double? ToGrey, ToDim;
    }

    /// <summary>A shot of the finale (finale.js:177 finaleShots).</summary>
    public sealed class FinaleShot
    {
        /// <summary>'field' | 'memory' | 'black'.</summary>
        public string Kind;
        public string Id;
        public string Set;
        public double? Year;
        public Dictionary<string, string> Alias = new Dictionary<string, string>();
        public Dictionary<string, string> Poses = new Dictionary<string, string>();
        public SceneCamera Camera;
        public JsValue Text = JsValue.Undefined;
        public string Tone;
        public JsValue Cast = JsValue.Undefined;
        public FinaleScreen Look;
        public bool First, LastField;
        public double? Step, Closer;
    }

    /// <summary>The finale being played (finale.js:215 createFinalePlay's object).</summary>
    public sealed class FinalePlay
    {
        public List<FinaleShot> Shots;
        public string Language;
        public int Index;
        public double Into, Time;
        public bool Done, Started, Skipped;
    }

    /// <summary>What fell due in a finale step: a shot beginning (its index) or 'done'.</summary>
    public struct FinaleDue
    {
        public int? Shot;
        public bool Done;
    }

    /// <summary>What the screen shows now (finale.js:264 finaleLook).</summary>
    public sealed class FinaleView
    {
        public int Shot;
        public string Kind, Id;
        public double Black, Grey, Warm, Dim, Vignette, Bars, Pace;
        public bool HasLine;
        public string LineText, LineTone;
    }

    public sealed class StoryFinale
    {
        private readonly StoryRunner _runner;
        private readonly JsValue _spec;
        private readonly JsValue _memories;

        public StoryFinale(StoryScenesTables tables, StoryRunner runner)
        {
            _runner = runner;
            _spec = tables.StoryFinale;
            _memories = StoryJs.Get(_spec, "memories");
        }

        /// <summary>STORY_FINALE (finale.js:17).</summary>
        public JsValue Spec => _spec;

        private double Num(params string[] path)
        {
            JsValue v = _spec;
            foreach (string key in path) v = StoryJs.Get(v, key);
            return v.Number;
        }

        /// <summary>STORY_FINALE.memories[id], or undefined.</summary>
        public JsValue MemoryOf(string id) => StoryJs.Opt(_memories, id);

        /// <summary>STORY_FINALE.keep: what a life cannot leave out, each a group of which one is kept.</summary>
        public List<List<string>> Keep()
        {
            var groups = new List<List<string>>();
            foreach (JsValue group in StoryJs.ListOf(StoryJs.Get(_spec, "keep")))
            {
                var ids = new List<string>();
                foreach (JsValue id in StoryJs.ListOf(group)) ids.Add(id.Text);
                groups.Add(ids);
            }
            return groups;
        }

        /// <summary>finale.js:114 finaleFor: whether an entry is for this life (its `when`; one that throws is not).</summary>
        private bool For(JsValue entry, JsValue life)
        {
            try
            {
                JsValue when = StoryJs.Opt(entry, "when");
                // (`entry.when?.(life) ?? true`: no `when`, or one that gives undefined or null, is always.)
                JsValue result = StoryJs.IsFunction(when) ? _runner.Call(when, life) : JsValue.Undefined;
                return StoryJs.Truthy(StoryJs.Coalesce(result, JsValue.True));
            }
            catch (StoryTypeError)
            {
                return false;
            }
        }

        private double YearOf(JsValue entry, JsValue life)
        {
            JsValue year = StoryJs.Opt(MemoryOf(StoryJs.ToStr(StoryJs.Get(entry, "id"))), "year");
            return StoryJs.ToNumber(StoryJs.Coalesce(year, StoryJs.Coalesce(StoryJs.Opt(life, "year"), JsValue.Of(1621))));
        }

        /// <summary>
        /// finale.js:129 finaleFlashbacks: what he sees: `Drawn` the entries in the order he lived them, `Last` the closing entries in the pool's order.
        /// Deterministic for a life: the draw's seed is the life's own (its seed and which life of the player's it is).
        /// </summary>
        public (List<JsValue> Drawn, List<JsValue> Last) Flashbacks(JsValue life, JsValue pool, int? count = null)
        {
            List<JsValue> all = StoryJs.ListOf(pool);
            var eligible = new List<int>();
            var last = new List<JsValue>();
            for (int i = 0; i < all.Count; i++)
            {
                bool isLast = StoryJs.Truthy(StoryJs.Opt(all[i], "last"));
                if (!isLast && For(all[i], life)) eligible.Add(i);
                else if (isLast && For(all[i], life)) last.Add(all[i]);
            }
            double extra = StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(life, "family"), "wife")) ? Num("familyExtra") : 0;
            double wanted = Js.Min(eligible.Count, count ?? Num("count") + extra);
            string seedText = StoryJs.ToStr(StoryJs.Opt(life, "seed")) + ":" + StoryJs.ToStr(StoryJs.Coalesce(StoryJs.Opt(life, "lives"), JsValue.Of(1))) + ":finale";
            Rng random = Rng.Seeded(StoryLife.Hash(seedText));
            // A weighted draw without replacement (each entry's key u^(1/weight), the highest keys taken).
            var keyed = new List<(int Pool, double Key)>();
            foreach (int index in eligible)
            {
                double weight = StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(all[index], "weight"), JsValue.Of(1)));
                keyed.Add((index, JsMath.Pow(random.Next(), 1 / Js.Max(1e-3, weight))));
            }
            var order = new List<(int Pool, double Key, int At)>();
            for (int i = 0; i < keyed.Count; i++) order.Add((keyed[i].Pool, keyed[i].Key, i));
            order.Sort((a, b) =>
            {
                double d = b.Key - a.Key;
                return d < 0 ? -1 : d > 0 ? 1 : a.At.CompareTo(b.At);
            });
            keyed = order.ConvertAll(each => (each.Pool, each.Key));
            int RankOf(int poolIndex) => keyed.FindIndex(k => k.Pool == poolIndex);
            var chosen = new List<int>();
            for (int i = 0; i < Math.Min((int)wanted, keyed.Count); i++) chosen.Add(keyed[i].Pool);
            // What a life cannot leave out: one of each group it has, swapped in for the least of the rest drawn.
            var kept = new HashSet<int>();
            foreach (List<string> group in Keep())
            {
                var members = eligible.FindAll(index => group.Contains(StoryJs.ToStr(StoryJs.Get(all[index], "id"))));
                if (members.Count == 0) continue;
                bool hasHad = members.Exists(index => chosen.Contains(index));
                if (hasHad)
                {
                    kept.Add(members.Find(index => chosen.Contains(index)));
                    continue;
                }
                members.Sort((a, b) =>
                {
                    double wa = StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(all[a], "weight"), JsValue.Of(1)));
                    double wb = StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(all[b], "weight"), JsValue.Of(1)));
                    double d = wb - wa;
                    if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
                    return RankOf(a).CompareTo(RankOf(b));
                });
                int best = members[0];
                int drop = Droppable(chosen, kept, RankOf);
                if (drop >= 0 && chosen.Count >= wanted) chosen.Remove(drop);
                if (!chosen.Contains(best)) chosen.Add(best);
                kept.Add(best);
            }
            // At least one of the slightly beautiful moments, if the life had any.
            if (!chosen.Exists(index => StoryJs.Same(StoryJs.Opt(all[index], "tone"), "beautiful")))
            {
                int beautiful = -1;
                foreach (var k in keyed) if (StoryJs.Same(StoryJs.Opt(all[k.Pool], "tone"), "beautiful")) { beautiful = k.Pool; break; }
                int drop = Droppable(chosen, kept, RankOf);
                if (beautiful >= 0)
                {
                    if (drop >= 0 && chosen.Count >= wanted) chosen.Remove(drop);
                    if (!chosen.Contains(beautiful)) chosen.Add(beautiful);
                }
            }
            var drawnIndices = new List<int>(chosen);
            drawnIndices.Sort((a, b) =>
            {
                double d = YearOf(all[a], life) - YearOf(all[b], life);
                if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
                return a.CompareTo(b);
            });
            var drawn = new List<JsValue>();
            foreach (int index in drawnIndices) drawn.Add(all[index]);
            return (drawn, last);
        }

        /// <summary>`[...chosen].filter((entry) => !protectedSet.has(entry)).sort(by keyed index, the last first)[0]`: the least of the rest drawn, or -1.</summary>
        private static int Droppable(List<int> chosen, HashSet<int> kept, Func<int, int> rankOf)
        {
            var rest = chosen.FindAll(index => !kept.Contains(index));
            if (rest.Count == 0) return -1;
            rest.Sort((a, b) => rankOf(b).CompareTo(rankOf(a)));
            return rest[0];
        }

        /// <summary>finale.js:168 finaleRead: how long a line holds (s), by its length in the language shown.</summary>
        private double Read(JsValue text, string language, string spec = "line")
        {
            JsValue s = StoryJs.Get(_spec, spec);
            string shown = StoryLife.Text(text, language);
            JsValue perChar = StoryJs.Get(s, "perChar");
            JsValue each = StoryJs.Opt(perChar, language);
            double per = (each.IsNullish ? StoryJs.Get(perChar, "en") : each).Number;
            return Js.Min(StoryJs.Get(s, "most").Number, StoryJs.Get(s, "base").Number + shown.Length * per) + StoryJs.Get(s, "after").Number;
        }

        private FinaleScreen ToneLook(JsValue tone)
        {
            JsValue tones = StoryJs.Get(StoryJs.Get(_spec, "look"), "tone");
            JsValue look = StoryJs.Opt(tones, tone.Kind == JsKind.String ? tone.Text : "sad");
            if (look.IsNullish) look = StoryJs.Get(tones, "sad");
            return new FinaleScreen { Grey = StoryJs.Get(look, "grey").Number, Warm = StoryJs.Get(look, "warm").Number, Dim = StoryJs.Get(look, "dim").Number, Vignette = StoryJs.Get(look, "vignette").Number };
        }

        private static Dictionary<string, string> Strings(JsValue map)
        {
            var result = new Dictionary<string, string>();
            if (map.IsNullish) return result;
            foreach (string key in StoryJs.Keys(map)) result[key] = StoryJs.ToStr(StoryJs.Get(map, key));
            return result;
        }

        /// <summary>
        /// finale.js:177 finaleShots: the shots of the finale for a life: the field first, each remembered moment on its set, back to the field between some, the
        /// last field shot on the waist tag, then black, and the letter on the black.
        /// </summary>
        public List<FinaleShot> Shots(JsValue life, JsValue pool)
        {
            var (drawn, last) = Flashbacks(life, pool);
            JsValue look = StoryJs.Get(_spec, "look");
            JsValue fieldLook = StoryJs.Get(look, "field");
            double[] grey = SceneSpec.Numbers(StoryJs.Get(fieldLook, "grey")), dim = SceneSpec.Numbers(StoryJs.Get(fieldLook, "dim"));
            double stepGrey = StoryJs.Get(StoryJs.Get(fieldLook, "step"), "grey").Number, stepDim = StoryJs.Get(StoryJs.Get(fieldLook, "step"), "dim").Number;
            double vignette = StoryJs.Get(fieldLook, "vignette").Number;
            double closer = Num("closer");
            FinaleShot Field(double step) => new FinaleShot
            {
                Kind = "field", Set = "field", Year = 1621, Step = step,
                Look = new FinaleScreen { Grey = Js.Min(0.95, grey[1] + stepGrey * step), Dim = Js.Max(0.4, dim[1] + stepDim * step), Warm = 0, Vignette = vignette },
                Closer = JsMath.Pow(closer, step),
            };
            var shots = new List<FinaleShot>
            {
                new FinaleShot { Kind = "field", First = true, Step = 0, Look = new FinaleScreen { Grey = grey[0], Dim = dim[0], Warm = 0, Vignette = vignette * 0.6, ToGrey = grey[1], ToDim = dim[1] } },
            };
            int returns = 0;
            for (int index = 0; index < drawn.Count; index++)
            {
                JsValue entry = drawn[index];
                JsValue memory = MemoryOf(StoryJs.ToStr(StoryJs.Get(entry, "id")));
                JsValue set = StoryJs.Opt(memory, "set"), year = StoryJs.Opt(memory, "year"), camera = StoryJs.Opt(memory, "camera");
                shots.Add(new FinaleShot
                {
                    Kind = "memory", Id = StoryJs.ToStr(StoryJs.Get(entry, "id")),
                    Set = set.IsNullish ? "field" : set.Text, Year = year.IsNullish ? 1621 : year.Number,
                    Alias = Strings(StoryJs.Opt(memory, "alias")), Poses = Strings(StoryJs.Opt(memory, "poses")),
                    Camera = camera.IsNullish ? null : SceneCamera.Of(camera),
                    Text = StoryJs.Opt(entry, "text"), Tone = StoryJs.Opt(entry, "tone").IsNullish ? null : StoryJs.ToStr(StoryJs.Opt(entry, "tone")),
                    Cast = StoryJs.Coalesce(StoryJs.Opt(entry, "cast"), StoryJs.Arr()), Look = ToneLook(StoryJs.Opt(entry, "tone")),
                });
                bool more = index < drawn.Count - 1;
                if (more && (index + 1) % (int)Num("every") == 0)
                {
                    returns += 1;
                    shots.Add(Field(returns));
                }
            }
            // The waist tag over the last of the field (close on him), then the rest of the last lines on black.
            if (last.Count > 0)
            {
                JsValue tag = last[0];
                FinaleShot field = Field(returns + 1);
                field.Id = StoryJs.ToStr(StoryJs.Get(tag, "id"));
                field.Text = StoryJs.Opt(tag, "text");
                field.Tone = StoryJs.Opt(tag, "tone").IsNullish ? null : StoryJs.ToStr(StoryJs.Opt(tag, "tone"));
                field.LastField = true;
                JsValue camera = StoryJs.Opt(MemoryOf(field.Id), "camera");
                field.Camera = camera.IsNullish ? null : SceneCamera.Of(camera);
                shots.Add(field);
                for (int i = 1; i < last.Count; i++)
                {
                    JsValue entry = last[i];
                    shots.Add(new FinaleShot
                    {
                        Kind = "black", Id = StoryJs.ToStr(StoryJs.Get(entry, "id")), Text = StoryJs.Opt(entry, "text"),
                        Tone = StoryJs.Opt(entry, "tone").IsNullish ? null : StoryJs.ToStr(StoryJs.Opt(entry, "tone")),
                        Look = new FinaleScreen { Grey = 1, Dim = 0, Warm = 0, Vignette = 1 },
                    });
                }
            }
            return shots;
        }

        /// <summary>finale.js:205 finaleShotSeconds: how long a shot lasts (s) in a language.</summary>
        public double ShotSeconds(FinaleShot shot, string language = "en")
        {
            double hold = Num("black", "hold");
            if (shot.Kind == "black") return hold + Read(shot.Text, language, "letter");
            double open = shot.First ? 0 : hold + Num("black", "open");
            double close = shot.LastField ? Num("black", "last") : Num("black", "close");
            double body = StoryJs.Truthy(shot.Text) ? Read(shot.Text, language) : shot.First ? Num("field", "first") : Num("field", "between");
            return open + body + close;
        }

        /// <summary>finale.js:215 createFinalePlay: begin the finale: its shots, in a language.</summary>
        public static FinalePlay CreatePlay(List<FinaleShot> shots, string language = "en") => new FinalePlay { Shots = shots, Language = language };

        /// <summary>finale.js:220 stepFinale: move it on `dt` s. Returns what fell due: a shot as each begins (its index), 'done' at the end.</summary>
        public List<FinaleDue> Step(FinalePlay play, double dt)
        {
            var due = new List<FinaleDue>();
            if (play.Done) return due;
            if (!play.Started)
            {
                play.Started = true;
                due.Add(new FinaleDue { Shot = 0 });
            }
            play.Time += dt;
            play.Into += dt;
            double length = ShotSeconds(play.Shots[play.Index], play.Language);
            if (play.Into >= length)
            {
                play.Index += 1;
                play.Into = 0;
                play.Skipped = false;
                if (play.Index >= play.Shots.Count)
                {
                    play.Done = true;
                    due.Add(new FinaleDue { Done = true });
                }
                else due.Add(new FinaleDue { Shot = play.Index });
            }
            return due;
        }

        /// <summary>finale.js:243 skipFinale: a tap: on to the shot's close (not before its line has been up a moment).</summary>
        public bool Skip(FinalePlay play)
        {
            if (play.Done || play.Skipped) return false;
            FinaleShot shot = play.Shots[play.Index];
            double hold = Num("black", "hold");
            double open = shot.First || shot.Kind == "black" ? hold : hold + Num("black", "open");
            if (play.Into < open + 0.6) return false;
            double close = shot.Kind == "black" ? 0 : shot.LastField ? Num("black", "last") : Num("black", "close");
            play.Into = Js.Max(play.Into, ShotSeconds(shot, play.Language) - close);
            play.Skipped = true;
            return true;
        }

        private static double Smooth(double u)
        {
            double t = Js.Min(1, Js.Max(0, u));
            return t * t * (3 - 2 * t);
        }

        /// <summary>finale.js:264 finaleLook: what the screen shows now.</summary>
        public FinaleView Look(FinalePlay play)
        {
            FinaleShot shot = play.Shots[Math.Min(play.Index, play.Shots.Count - 1)];
            double hold = Num("black", "hold"), openTime = Num("black", "open");
            double length = ShotSeconds(shot, play.Language);
            double t = play.Into;
            double openAt = shot.First ? 0 : hold;
            double opened = shot.First ? 1 : Smooth((t - openAt) / openTime);
            double close = shot.LastField ? Num("black", "last") : Num("black", "close");
            double closing = shot.Kind == "black" ? 0 : Smooth((t - (length - close)) / close);
            double dark = shot.Kind == "black" || play.Done ? 1 : Js.Max(1 - opened, closing);
            // The first shot's colour going out of it as it plays.
            bool ramps = shot.Look.ToGrey.HasValue;
            double ramp = ramps ? Smooth(t / length) : 0;
            double grey = ramps ? shot.Look.Grey + (shot.Look.ToGrey.Value - shot.Look.Grey) * ramp : shot.Look.Grey;
            double dim = ramps ? shot.Look.Dim + (shot.Look.ToDim.Value - shot.Look.Dim) * ramp : shot.Look.Dim;
            // The line: up once the shot is open (on black: after the hold), and gone as it closes.
            double lineFrom = shot.Kind == "black" ? hold : openAt + openTime * 0.5;
            bool hasLine = StoryJs.Truthy(shot.Text) && t >= lineFrom && closing < 0.5;
            return new FinaleView
            {
                Shot = play.Index, Kind = shot.Kind, Id = shot.Id, Black = dark, Grey = grey, Warm = shot.Look.Warm, Dim = dim, Vignette = shot.Look.Vignette,
                Bars = 1, HasLine = hasLine, LineText = hasLine ? StoryLife.Text(shot.Text, play.Language) : null, LineTone = hasLine ? shot.Tone : null,
                Pace = shot.Kind == "field" ? Num("pace") : 1,
            };
        }

        /// <summary>finale.js:288 finaleSeconds: the finale's length in all (s), in a language.</summary>
        public double Seconds(IReadOnlyList<FinaleShot> shots, string language = "en")
        {
            double sum = 0;
            foreach (FinaleShot shot in shots) sum += ShotSeconds(shot, language);
            return sum;
        }
    }
}
