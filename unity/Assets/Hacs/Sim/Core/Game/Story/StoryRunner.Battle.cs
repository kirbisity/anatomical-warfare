// src/story/runner.js:258-560 (slice B3-S2), line for line: a story battle made into a world and watched (storyBattleSetup, storyBattleWorld, storyCommandMen,
// storyWatch, storyPlaceOf, storyIsStorm, storyWatchStep, storyBattleOver, storyReadOutcome, storyHeadsIn, storyBattleDone, storyRunBattle, storyThemed).
// A standalone class (the chapter machine, runner.js:32-257, is lane B3-S3's): the constants it shares with that half (STORY_RUN, STORY_FALLS, STORY_OUT_KINDS)
// are copied here from runner.js:32-96, and what it calls in that half (storyEnd, storyCurrent, STORY_JUDGEMENT) comes through IStoryRunSeam.
// A run is the chapter machine's plain object (JsValue): { life, chapter, battle, deploy, setup, seed, outcome, queue, phase, index, dying }.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    /// <summary>What the battle half calls in the chapter machine (runner.js storyEnd, storyCurrent and STORY_JUDGEMENT): lane B3-S3's, held by a placeholder until it lands.</summary>
    public interface IStoryRunSeam
    {
        /// <summary>runner.js STORY_JUDGEMENT: `{ ahead, back, fled }`, each a card.</summary>
        JsValue Judgement { get; }

        /// <summary>runner.js storyEnd(run, death): the life's end on the chapter's ending page.</summary>
        void End(JsValue run, JsValue death);

        /// <summary>runner.js storyCurrent(run): the page the run is on.</summary>
        JsValue Current(JsValue run);
    }

    /// <summary>The seam until B3-S3's chapter machine lands: each call stops by name.</summary>
    public sealed class StoryRunSeamPending : IStoryRunSeam
    {
        public JsValue Judgement => throw new NotPortedException("runner.js:55 STORY_JUDGEMENT (lane B3-S3: the chapter machine)");
        public void End(JsValue run, JsValue death) => throw new NotPortedException("runner.js storyEnd (lane B3-S3: the chapter machine)");
        public JsValue Current(JsValue run) => throw new NotPortedException("runner.js storyCurrent (lane B3-S3: the chapter machine)");
    }

    /// <summary>runner.js:318 watch: how long together he has been out of his place, and which way.</summary>
    public sealed class StoryWatch
    {
        public double Away;
        public double Longest;
        public double Farthest;
        public double Distance;
        public string Way;
        public (double Ahead, double Right)? ToPlace;
        public List<(int Id, double[] From)> Mates;
        public double[] Carried;
        public StoryLeftPlace LeftPlace;
        public double? DecidedAt;
        public double? DownAt;
        public double[] Place;
    }

    /// <summary>`watch.leftPlace`: { way, seconds, metres, at }.</summary>
    public sealed class StoryLeftPlace
    {
        public string Way;
        public double Seconds;
        public double Metres;
        public double At;
    }

    /// <summary>The caller's `keep` of storyHeadsIn: the place in world.events and the men counted.</summary>
    public sealed class StoryHeadsKeep
    {
        public HashSet<double> Seen;
        public int Cursor;
    }

    /// <summary>A headless battle's result: { world, setup, watch, outcome }.</summary>
    public sealed class StoryBattleRun
    {
        public World World;
        public StorySetup Setup;
        public StoryWatch Watch;
        public JsValue Outcome;
    }

    public sealed class StoryBattleRunner
    {
        // runner.js:32 STORY_RUN.
        public const double LeftPlaceMetres = 8;
        public const double LeftPlaceSeconds = 10;
        public const double AheadShare = 0.3;
        public const int PlaceMates = 8;
        public const double HeroDownSeconds = 3;
        public const double DecidedSeconds = 6;
        public const double HeadlessStep = 0.1;

        // runner.js:84 STORY_FALLS (in the source's key order; STORY_OUT_KINDS is its keys).
        private static readonly (string Kind, string Zh, string En)[] Falls =
        {
            ("killed", "被杀", "killed"), ("bledOut", "流血而死", "bled to death"), ("died", "伤重而死", "died of his wounds"), ("drowned", "淹死", "drowned"),
            ("knockout", "被打昏在地，死在原地", "knocked senseless and left to die where he lay"), ("out", "伤重倒地，死在原地", "cut down past going on, and left where he lay"),
            ("severed", "被砍倒", "cut down"), ("finished", "受伤倒在地上，没能离开", "left wounded on the field, and never left it"), ("fell", "倒在战场上", "fell on the field"),
        };

        // runner.js:456 STORY_DEATHS (battletally.js's).
        private static readonly HashSet<string> Deaths = new HashSet<string> { "killed", "bledOut", "died", "drowned" };

        private readonly StoryBattleKit _k;
        private readonly StoryRanks _ranks;
        private readonly ArmyThemes _themes;
        private readonly IStoryRunSeam _seam;

        public StoryBattleRunner(StoryBattleKit kit, StoryRanks ranks, ArmyThemes themes, IStoryRunSeam seam = null)
        {
            _k = kit;
            _ranks = ranks;
            _themes = themes;
            _seam = seam ?? new StoryRunSeamPending();
        }

        /// <summary>Object.entries(value): each own key with its value, in key order.</summary>
        private static List<KeyValuePair<string, JsValue>> EntriesOf(JsValue value)
        {
            var entries = new List<KeyValuePair<string, JsValue>>();
            if (value.IsNullish) return entries;
            foreach (string key in StoryJs.Keys(value)) entries.Add(new KeyValuePair<string, JsValue>(key, StoryJs.Get(value, key)));
            return entries;
        }

        private static JsValue Words(string zh, string en) => StoryJs.Obj(("zh", JsValue.Of(zh)), ("en", JsValue.Of(en)));

        private static JsValue Fall(string kind)
        {
            foreach (var f in Falls) if (f.Kind == kind) return Words(f.Zh, f.En);
            return Words(Falls[Falls.Length - 1].Zh, Falls[Falls.Length - 1].En);
        }

        private static bool IsOutKind(string kind)
        {
            foreach (var f in Falls) if (f.Kind == kind) return true;
            return false;
        }

        /// <summary>:98 storyAt(fighter): [x, z] of the pelvis.</summary>
        private static double[] At(Fighter fighter) => new[] { fighter.X[Hacs.Sim.P.Pelvis * 3], fighter.X[Hacs.Sim.P.Pelvis * 3 + 2] };

        // ---- :258 storyBattleSetup ----------------------------------------------------------------------------------------------------------

        /// <summary>:258 storyBattleSetup(run, seed, deploy): the battle's setup, themed; the family it cast kept as made; `view` its own, with the day's seed where it can be walked.</summary>
        public StorySetup BattleSetup(StoryBattle battle, JsValue life, double seed = 1, JsValue deploy = default)
        {
            var options = new StorySetupOptions();
            if (StoryJs.Truthy(deploy)) options.Deploy = deploy;
            StorySetup setup = Themed(battle, battle.Setup(life, seed, options));
            JsValue family = StoryJs.Get(life, "family");
            foreach (var entry in setup.Comrades)
            {
                JsValue member = StoryJs.Get(family, entry.Key);
                if (member.Kind == JsKind.Object && !StoryJs.Truthy(StoryJs.Get(member, "inputs")) && entry.Value >= 0 && entry.Value < setup.Fighters.Count)
                    StoryJs.Set(member, "inputs", StoryJs.Clone(StoryJs.Of(setup.Fighters[entry.Value].Inputs)));
            }
            if (setup.View.IsNullish) setup.View = battle.View.IsNullish ? JsValue.Null : battle.View;
            if (StoryJs.Truthy(StoryJs.Get(setup.View, "roam"))) setup.View = StoryJs.Assign(StoryJs.Spread(setup.View), StoryJs.Obj(("day", JsValue.Of(seed))));
            return setup;
        }

        /// <summary>:556 storyThemed: each side in its army's colours (armythemes.js BATTLE_THEMES `story:&lt;id&gt;`; colour only).</summary>
        private StorySetup Themed(StoryBattle battle, StorySetup setup)
        {
            LevelPlain themes = _themes.BattleThemes("story:" + battle.Id, null);
            if (themes == null || setup?.Fighters == null) return setup;
            var fighters = new List<StoryFighter>(setup.Fighters.Count);
            foreach (StoryFighter fighter in setup.Fighters) fighters.Add(new StoryFighter(_themes.ThemedMan(fighter.Inputs, themes[fighter.Corner]), fighter.Corner));
            setup.Fighters = fighters;
            return setup;
        }

        // ---- :278 storyBattleWorld ----------------------------------------------------------------------------------------------------------

        /// <summary>:278 storyBattleWorld(setup, life): createWorld of the setup, large if more than seventy men, the battle seen through him, the orders his rank lets him give.</summary>
        public World BattleWorld(Tables tables, StorySetup setup, JsValue life)
        {
            var entries = new List<WorldEntry>(setup.Fighters.Count);
            foreach (StoryFighter fighter in setup.Fighters) entries.Add(new WorldEntry { Inputs = fighter.Inputs, Corner = fighter.Corner });
            World world = Hacs.Sim.Engine.Sim.CreateWorld(tables, entries, setup.Options);
            world.LargeBattle = TableDuelFns.LargeBattleOf(world);
            world.Perceiver = setup.Player;
            CommandMen(world, setup, life);
            return world;
        }

        /// <summary>:292 storyCommandMen(world, setup, life): whom he commands, as his rank says (STORY_RANKS `men`); null where there is no hero or he commands all.</summary>
        public List<JsValue> CommandMen(World world, StorySetup setup, JsValue life)
        {
            if (setup.Player < 0 || setup.Player >= world.Fighters.Count) return null;
            Fighter hero = world.Fighters[setup.Player];
            world.CommandMen ??= new OrderedMap<string, List<JsValue>>(true);
            double men = _ranks.RankOf(_ranks.GradeOf(life))?.Men ?? 0;
            if (double.IsPositiveInfinity(men))
            {
                world.CommandMen.Remove(hero.Corner);
                return null;
            }
            if (men > 0)
            {
                double[] heroAt = At(hero);
                var near = new List<Fighter>();
                foreach (Fighter fighter in world.Fighters) if (fighter.Corner == hero.Corner && fighter != hero) near.Add(fighter);
                Js.StableSort(near, (a, b) => Distance(At(a), heroAt).CompareTo(Distance(At(b), heroAt)));
                var chosen = new List<JsValue>();
                if (setup.Squad != null && setup.Squad.Count >= men)
                {
                    for (int i = 0; i < (int)men; i++) chosen.Add(JsValue.Of(setup.Squad[i]));
                }
                else
                {
                    for (int i = 0; i < near.Count && i < (int)men; i++) chosen.Add(JsValue.Of(near[i].Id));
                }
                world.CommandMen[hero.Corner] = chosen;
            }
            else world.CommandMen[hero.Corner] = new List<JsValue>();
            return world.CommandMen[hero.Corner];
        }

        private static double Distance(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        // ---- :311 storyWatch .. :383 storyWatchStep -----------------------------------------------------------------------------------------

        /// <summary>:311 storyWatch(setup).</summary>
        public StoryWatch Watch(StorySetup setup) => new StoryWatch { Place = setup.Slot.HasValue ? new[] { setup.Slot.Value.X, setup.Slot.Value.Z } : null };

        /// <summary>:321 storyPlaceOf(world, hero, watch): his place now (his slot in his side's formation; else carried as far as the men round him have gone); null where there is none.</summary>
        public double[] PlaceOf(World world, Fighter hero, StoryWatch watch)
        {
            Formation formation = null;
            if (hero.Slot != null && hero.Formation != null) world.Formations?.TryGetValue(hero.Formation, out formation);
            if (formation != null) return FormationFns.SlotAt(formation, hero.Slot);
            if (watch.Place == null) return null;
            if (watch.Mates == null)
            {
                var mates = new List<(int Id, double[] From)>();
                foreach (Fighter fighter in world.Fighters)
                    if (fighter != hero && fighter.Corner == hero.Corner && fighter.State != "out" && fighter.Mount == null) mates.Add((fighter.Id, At(fighter)));
                Js.StableSort(mates, (a, b) => Distance(a.From, watch.Place).CompareTo(Distance(b.From, watch.Place)));
                if (mates.Count > PlaceMates) mates.RemoveRange(PlaceMates, mates.Count - PlaceMates);
                watch.Mates = mates;
            }
            var going = new List<(int Id, double[] From)>();
            foreach (var mate in watch.Mates)
            {
                Fighter other = mate.Id >= 0 && mate.Id < world.Fighters.Count ? world.Fighters[mate.Id] : null;
                if (other?.State != "out" && other?.Fled != true) going.Add(mate);
            }
            if (going.Count == 0) return watch.Carried ?? watch.Place;
            var moved = new double[2];
            for (int k = 0; k < 2; k++)
            {
                double sum = 0;
                foreach (var mate in going) sum += At(world.Fighters[mate.Id])[k] - mate.From[k];
                moved[k] = sum / going.Count;
            }
            watch.Carried = new[] { watch.Place[0] + moved[0], watch.Place[1] + moved[1] };
            return watch.Carried;
        }

        /// <summary>:341 storyIsStorm(setup): its own `storm`, else ladders among its field's works.</summary>
        public static bool IsStorm(StorySetup setup) => setup.Storm ?? setup.LadderCount > 0;

        /// <summary>:344 storyWatchStep(watch, world, setup, dt): his distance from his place, counted while he is up and the battle undecided.</summary>
        public StoryWatch WatchStep(StoryWatch watch, World world, StorySetup setup, double dt)
        {
            if (setup.Player < 0 || setup.Player >= world.Fighters.Count) return watch;
            Fighter hero = world.Fighters[setup.Player];
            bool decided = BattleEnd.JudgeBattle(_k.Ai, world) != null;
            if (decided) watch.DecidedAt ??= world.Time;
            if (hero.State == "out" && hero.Fled != true) watch.DownAt ??= world.Time;
            double[] place = PlaceOf(world, hero, watch);
            if (place == null || decided || hero.State == "out")
            {
                watch.Away = 0;
                return watch;
            }
            double[] at = At(hero);
            double[] offset = { at[0] - place[0], at[1] - place[1] };
            double distance = JsMath.Hypot(offset[0], offset[1]);
            Formation formation = null;
            if (hero.Slot != null && hero.Formation != null) world.Formations?.TryGetValue(hero.Formation, out formation);
            double[] forward = formation?.Forward ?? new[] { hero.Corner == "red" ? 1.0 : -1.0, 0 };
            double[] right = { -forward[1], forward[0] };
            double ahead = offset[0] * forward[0] + offset[1] * forward[1];
            double aside = offset[0] * right[0] + offset[1] * right[1];
            // (In a storm, how far ahead he is does not count: only how far back or aside.)
            double counted = IsStorm(setup) && ahead > 0 ? Math.Abs(aside) : distance;
            watch.Distance = distance;
            watch.ToPlace = (-ahead, -aside);
            if (counted <= LeftPlaceMetres)
            {
                watch.Away = 0;
                return watch;
            }
            watch.Away += dt;
            watch.Farthest = Js.Max(watch.Farthest, distance);
            double along = ahead / distance;
            string way = along > AheadShare ? "ahead" : along < -AheadShare ? "back" : "aside";
            watch.Way = way;
            if (watch.Away > watch.Longest) watch.Longest = watch.Away;
            if (watch.Away >= LeftPlaceSeconds && watch.LeftPlace == null)
                watch.LeftPlace = new StoryLeftPlace { Way = way == "aside" ? "back" : way, Seconds = watch.Away, Metres = distance, At = world.Time };
            if (watch.LeftPlace != null)
            {
                watch.LeftPlace.Seconds = Js.Max(watch.LeftPlace.Seconds, watch.Away);
                watch.LeftPlace.Metres = Js.Max(watch.LeftPlace.Metres, distance);
            }
            return watch;
        }

        /// <summary>:386 storyBattleOver(world, setup, watch, battle): him down a while, or fled; its time up; its own `ends`, else the battle decided a while.</summary>
        public bool BattleOver(World world, StorySetup setup, StoryWatch watch, StoryBattle battle, double? seconds = null)
        {
            if (setup.Player < 0 || setup.Player >= world.Fighters.Count) return true;
            Fighter hero = world.Fighters[setup.Player];
            if (hero.Fled == true) return true;
            if (watch.DownAt.HasValue && world.Time - watch.DownAt.Value >= HeroDownSeconds) return true;
            if (world.Time >= (seconds ?? battle?.Seconds ?? double.PositiveInfinity)) return true;
            if (battle?.Ends != null) return battle.Ends(world);
            return watch.DecidedAt.HasValue && world.Time - watch.DecidedAt.Value >= DecidedSeconds;
        }

        // ---- :398 the fates -----------------------------------------------------------------------------------------------------------------

        private static JsValue NameOf(World world, StorySetup setup, int id)
        {
            if (id >= 0 && id < setup.Names.Count && !setup.Names[id].IsNullish) return setup.Names[id];
            string name = id >= 0 && id < world.Fighters.Count ? world.Fighters[id].Body.Inputs.Name ?? "" : "";
            return Words(name, name);
        }

        /// <summary>:403 storyFallOf: how a man went out: the event that put him out (its kind, its words, who did it), both ways.</summary>
        private JsValue FallOf(World world, StorySetup setup, Fighter fighter)
        {
            SimEvent found = null;
            for (int i = world.Events.Count - 1; i >= 0; i--)
            {
                SimEvent each = world.Events[i];
                if (each.Fighter == fighter.Id && IsOutKind(each.Kind)) { found = each; break; }
            }
            string kind = found?.Kind ?? "fell";
            JsValue words = Fall(kind);
            Fighter by = found != null && found.Attacker.HasValue && Math.Floor(found.Attacker.Value) == found.Attacker.Value && found.Attacker.Value != fighter.Id && found.Attacker.Value >= 0 && found.Attacker.Value < world.Fighters.Count ? world.Fighters[(int)found.Attacker.Value] : null;
            JsValue attacker = by != null ? NameOf(world, setup, by.Id) : JsValue.Null;
            bool own = by != null && by.Corner == fighter.Corner;
            string zh = StoryJs.ToStr(StoryJs.Get(words, "zh")), en = StoryJs.ToStr(StoryJs.Get(words, "en"));
            JsValue text = by == null ? words
                : own ? Words(zh + "。下手的是自己人" + StoryJs.ToStr(StoryJs.Get(attacker, "zh")), en + ", by one of his own, " + StoryJs.ToStr(StoryJs.Get(attacker, "en")))
                : Words(zh + "。下手的是" + StoryJs.ToStr(StoryJs.Get(attacker, "zh")), en + ", by " + StoryJs.ToStr(StoryJs.Get(attacker, "en")));
            string reason = found?.Effects != null && found.Effects.Count > 0 ? found.Effects[0] : null;
            return StoryJs.Obj(("kind", JsValue.Of(kind)), ("reason", reason == null ? JsValue.Null : JsValue.Of(reason)), ("by", attacker), ("text", text), ("time", JsValue.Of(found?.Time ?? world.Time)));
        }

        /// <summary>:422 storyFateOf: a man's fate in the battle: fell, fled, or lived (the beaten side's men still out of the fight at the end are finished by the winners).</summary>
        private JsValue FateOf(World world, StorySetup setup, int id)
        {
            if (id < 0 || id >= world.Fighters.Count) return JsValue.Null;
            Fighter fighter = world.Fighters[id];
            bool fled = fighter.Fled == true;
            Verdict verdict = BattleEnd.JudgeBattle(_k.Ai, world);
            bool beaten = verdict?.Winner != null && verdict.Winner != fighter.Corner;
            bool left = !fled && fighter.State != "out" && beaten && !IntentFns.InFight(fighter);
            bool fell = (fighter.State == "out" && !fled) || left;
            JsValue how = !fell ? JsValue.Null
                : left ? StoryJs.Obj(("kind", JsValue.Of("finished")), ("reason", JsValue.Null), ("by", JsValue.Null), ("text", Fall("finished")), ("time", JsValue.Of(world.Time)))
                : FallOf(world, setup, fighter);
            return StoryJs.Obj(("fell", JsValue.Of(fell)), ("fled", JsValue.Of(fled)), ("alive", JsValue.Of(!fell)), ("how", how), ("index", JsValue.Of(id)));
        }

        private static bool HeroKill(World world, Fighter hero, SimEvent e) =>
            e.Attacker.HasValue && e.Attacker.Value == hero.Id && e.Kind != null && IsOutKind(e.Kind) && e.Fighter.HasValue && e.Fighter.Value != hero.Id
            && !(e.Fighter.Value >= 0 && e.Fighter.Value < world.Fighters.Count && world.Fighters[(int)e.Fighter.Value].Corner == hero.Corner);

        /// <summary>:441 storyReadOutcome(world, setup, watch): the battle as the story reads it ({ hero, leftPlace, won, superiorFell, comrades, detail }).</summary>
        public JsValue ReadOutcome(World world, StorySetup setup, StoryWatch watch)
        {
            JsValue detail = ReadDetail(world, setup, watch);
            JsValue hero = StoryJs.Get(detail, "hero");
            JsValue comrades = StoryJs.Obj();
            foreach (var entry in EntriesOf(StoryJs.Get(detail, "comrades")))
            {
                bool fell = StoryJs.Truthy(StoryJs.Get(entry.Value, "fell"));
                string kind = StoryJs.Get(StoryJs.Get(entry.Value, "how"), "kind") is JsValue k && k.Kind == JsKind.String ? k.Text : null;
                StoryJs.Set(comrades, entry.Key, JsValue.Of(!fell ? "alive" : kind != null && Deaths.Contains(kind) ? "dead" : "out"));
            }
            JsValue superior = StoryJs.Get(detail, "superior");
            return StoryJs.Obj(
                ("hero", JsValue.Of(StoryJs.Truthy(StoryJs.Get(hero, "fled")) ? "fled" : StoryJs.Truthy(StoryJs.Get(hero, "fell")) ? "out" : "alive")),
                ("leftPlace", JsValue.Of(StoryJs.Truthy(StoryJs.Get(hero, "leftPlace")))),
                ("won", StoryJs.Get(detail, "won")),
                ("superiorFell", JsValue.Of(StoryJs.Truthy(StoryJs.Get(superior, "fell")))),
                ("comrades", comrades),
                ("detail", detail));
        }

        private JsValue ReadDetail(World world, StorySetup setup, StoryWatch watch)
        {
            Fighter hero = world.Fighters[setup.Player];
            JsValue fate = FateOf(world, setup, setup.Player);
            var killed = new HashSet<double>();
            foreach (SimEvent e in world.Events) if (HeroKill(world, hero, e)) killed.Add(e.Fighter.Value);
            Verdict verdict = BattleEnd.JudgeBattle(_k.Ai, world);
            JsValue comrades = StoryJs.Obj();
            foreach (var entry in setup.Comrades) StoryJs.Set(comrades, entry.Key, FateOf(world, setup, entry.Value));
            JsValue heroDetail = StoryJs.Spread(fate);
            StoryJs.Set(heroDetail, "kills", JsValue.Of(killed.Count));
            StoryJs.Set(heroDetail, "leftPlace", watch?.LeftPlace == null ? JsValue.Null
                : StoryJs.Obj(("way", JsValue.Of(watch.LeftPlace.Way)), ("seconds", JsValue.Of(watch.LeftPlace.Seconds)), ("metres", JsValue.Of(watch.LeftPlace.Metres)), ("at", JsValue.Of(watch.LeftPlace.At))));
            return StoryJs.Obj(
                ("hero", heroDetail),
                ("comrades", comrades),
                ("superior", setup.Superior.HasValue ? FateOf(world, setup, setup.Superior.Value) : JsValue.Null),
                ("won", verdict != null ? JsValue.Of(verdict.Winner == hero.Corner) : JsValue.Null),
                ("verdict", verdict != null ? StoryJs.Obj(("winner", JsValue.Of(verdict.Winner)), ("how", JsValue.Of(verdict.How))) : JsValue.Null),
                ("time", JsValue.Of(world.Time)));
        }

        /// <summary>:465 storyHeadsIn(world, hero, keep): the heads the hero has taken so far, read on from where the last call left off.</summary>
        public int HeadsIn(World world, Fighter hero, StoryHeadsKeep keep)
        {
            if (hero == null) return 0;
            keep.Seen ??= new HashSet<double>();
            if (keep.Cursor > world.Events.Count) keep.Cursor = 0;
            for (; keep.Cursor < world.Events.Count; keep.Cursor++)
            {
                SimEvent e = world.Events[keep.Cursor];
                if (HeroKill(world, hero, e)) keep.Seen.Add(e.Fighter.Value);
            }
            return keep.Seen.Count;
        }

        /// <summary>:499 storyBattleDone(run, outcome): the outcome into the life and the run (the dead, the hero's end, the judgement queue).</summary>
        public JsValue BattleDone(JsValue run, JsValue outcome)
        {
            StoryJs.Set(run, "outcome", outcome);
            JsValue life = StoryJs.Get(run, "life");
            JsValue chapter = StoryJs.Get(run, "chapter");
            JsValue detail = StoryJs.Get(outcome, "detail");
            JsValue hero = StoryJs.Get(detail, "hero");
            StoryJs.Set(life, "heads", StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(life, "heads"), JsValue.Of(0)), StoryJs.Coalesce(StoryJs.Get(hero, "kills"), JsValue.Of(0))));
            foreach (var entry in EntriesOf(StoryJs.Get(detail, "comrades")))
            {
                if (StoryJs.Truthy(StoryJs.Get(entry.Value, "fell")))
                    _k.Life.MarkDead(life, JsValue.Of(entry.Key), default, default, StoryJs.Obj(("how", StoryJs.Coalesce(StoryJs.Get(StoryJs.Get(entry.Value, "how"), "text"), JsValue.Null))));
            }
            if (StoryJs.Truthy(StoryJs.Get(hero, "fell")))
            {
                JsValue death = StoryJs.Obj(("kind", JsValue.Of("battle")), ("how", StoryJs.Coalesce(StoryJs.Get(StoryJs.Get(hero, "how"), "text"), JsValue.Null)),
                    ("text", StoryJs.Coalesce(StoryJs.Get(StoryJs.Get(chapter, "ending"), "text"), JsValue.Null)), ("where", StoryJs.Get(chapter, "title")));
                if (StoryJs.Truthy(StoryJs.Get(chapter, "finale")))
                {
                    StoryJs.Set(run, "dying", death);
                    StoryJs.Set(run, "phase", JsValue.Of("finale"));
                }
                else _seam.End(run, death);
                return _seam.Current(run);
            }
            _k.Life.CreditBattle(life, outcome);
            JsValue judgement = StoryJs.Assign(StoryJs.Spread(_seam.Judgement), StoryJs.Coalesce(StoryJs.Get(chapter, "judgement"), StoryJs.Obj()));
            bool own = false;
            List<JsValue> after = StoryJs.ListOf(StoryJs.Get(chapter, "after"));
            if (after != null) foreach (JsValue card in after) if (StoryJs.ToStr(StoryJs.Coalesce(StoryJs.Get(card, "id"), JsValue.Of(""))).EndsWith("-judgement", StringComparison.Ordinal)) own = true;
            var queue = new List<JsValue>();
            JsValue leftPlace = StoryJs.Get(hero, "leftPlace");
            if (StoryJs.Truthy(StoryJs.Get(hero, "fled"))) queue.Add(StoryJs.Get(judgement, "fled"));
            else if (StoryJs.Truthy(leftPlace) && !own)
            {
                JsValue chosen = StoryJs.Get(judgement, StoryJs.ToStr(StoryJs.Get(leftPlace, "way")));
                queue.Add(StoryJs.Truthy(chosen) ? chosen : StoryJs.Get(judgement, "back"));
            }
            StoryJs.Set(run, "queue", StoryJs.Arr(queue));
            StoryJs.Set(run, "phase", JsValue.Of("judged"));
            StoryJs.Set(run, "index", JsValue.Of(0));
            return _seam.Current(run);
        }

        /// <summary>:544 storyRunBattle(battle, life, seed, { step, seconds, deploy }): fight a chapter's battle headless as tools/levels.js steps a level; { world, setup, watch, outcome }.</summary>
        public StoryBattleRun RunBattle(Tables tables, StoryBattle battle, JsValue life, double seed = 1, double step = HeadlessStep, double? seconds = null, JsValue deploy = default)
        {
            StorySetup setup = BattleSetup(battle, life, seed, deploy);
            World world = BattleWorld(tables, setup, life);
            StoryWatch watch = Watch(setup);
            var still = new OrderedSet<double>();
            while (!BattleOver(world, setup, watch, battle, seconds ?? battle.Seconds))
            {
                Hacs.Sim.Engine.Sim.Advance(world, step, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(_k.Ai, current, dt, still));
                WatchStep(watch, world, setup, step);
            }
            return new StoryBattleRun { World = world, Setup = setup, Watch = watch, Outcome = ReadOutcome(world, setup, watch) };
        }
    }
}
