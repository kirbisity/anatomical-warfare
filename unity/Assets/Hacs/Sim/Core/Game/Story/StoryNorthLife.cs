// tools/storynorth.js (slice B3-S2): the story's Liaodong battles fought headless over seeds, the hero AI-driven as every other man. The library half:
// storyNorthLife (a life to try a battle with) and storyNorthBattle (one battle of it at a seed, to its decision and the chase). The command-line half
// (the loop over seeds and its printed lines) is a tool, not the game's; the test reads these two.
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
    /// <summary>storyNorthBattle's result: { seed, seconds, winner, hero, comrades, red, blue, world, setup }.</summary>
    public sealed class StoryNorthResult
    {
        public double Seed;
        public double Seconds;
        public string Winner;
        public bool Hero;
        public int Comrades;
        public (int Men, int Dead) Red;
        public (int Men, int Dead) Blue;
        public World World;
        public StorySetup Setup;
    }

    public sealed class StoryNorthLife
    {
        // (A man is dead as battletally.js counts him: a death among the events; one down on the field alive is wounded, not dead.)
        private static readonly HashSet<string> Deaths = new HashSet<string> { "killed", "bledOut", "died", "drowned" };

        private readonly Tables _t;
        private readonly CastMakers _cast;
        private readonly AiData _ai;

        public StoryNorthLife(Tables tables, CastMakers cast, AiData ai)
        {
            _t = tables;
            _cast = cast;
            _ai = ai;
        }

        /// <summary>:15 storyNorthLife(battle, { rank, place }): a southern spearman born 1568 (the spec), three comrades of bond 3, 2, 1.</summary>
        public JsValue Life(StoryBattle battle, string rank = "squadLeader", string place = "front")
        {
            Rng random = Rng.Seeded(7);
            BodyInputs Man(string style, string name) => _cast.Normalise(_cast.With(_cast.MingSoldier(random, style, "garrison", "mingSouth"), ("name", name)));
            string[] styles = { "spear", "swordShield", "dao" };
            string[] ids = { "a", "b", "c" };
            var comrades = new List<JsValue>();
            for (int index = 0; index < 3; index++)
            {
                string id = ids[index];
                comrades.Add(StoryJs.Obj(
                    ("id", JsValue.Of(id)),
                    ("name", StoryJs.Obj(("zh", JsValue.Of("同袍" + id)), ("en", JsValue.Of("Comrade " + id)))),
                    ("inputs", StoryJs.Of(Man(styles[index], "Comrade " + id))),
                    ("born", JsValue.Of(1575)), ("rank", JsValue.Of("soldier")), ("alive", JsValue.True), ("bond", JsValue.Of(3 - index)), ("diedAt", JsValue.Null)));
            }
            string kit = rank == "soldier" ? "mingGarrison" : rank == "squadLeader" ? "mingBrigandine" : rank == "officer" ? "mingElite" : null;
            return StoryJs.Obj(
                ("hero", StoryJs.Obj(("name", StoryJs.Obj(("zh", JsValue.Of("吴二")), ("en", JsValue.Of("Wu Er")))), ("born", JsValue.Of(1568)), ("inputs", StoryJs.Of(Man("spear", "Wu Er"))))),
                ("rank", JsValue.Of(rank)), ("place", JsValue.Of(place)), ("kit", kit == null ? JsValue.Undefined : JsValue.Of(kit)), ("comrades", StoryJs.Arr(comrades)),
                ("year", JsValue.Of(battle.Year)), ("chapter", JsValue.Of(battle.N)), ("flags", StoryJs.Obj()), ("family", StoryJs.Obj()));
        }

        /// <summary>:25 storyNorthBattle(battle, life, { seed, seconds, step, setupOptions }): built from the setup as the engine would, fought to its decision and the chase.</summary>
        public StoryNorthResult Battle(StoryBattle battle, JsValue life, double seed = 1, double seconds = 240, double step = 0.1, StorySetupOptions setupOptions = null)
        {
            StorySetup setup = battle.Setup(life, seed, setupOptions ?? new StorySetupOptions());
            var entries = new List<WorldEntry>(setup.Fighters.Count);
            foreach (StoryFighter fighter in setup.Fighters) entries.Add(new WorldEntry { Inputs = _cast.Normalise(BodyInputsClone.Of(fighter.Inputs)), Corner = fighter.Corner });
            World world = Hacs.Sim.Engine.Sim.CreateWorld(_t, entries, setup.Options);
            // (Seen through the hero, as the game plays it: ai.js AI.perceive.)
            world.Perceiver = setup.Player;
            double time = 0;
            double? decided = null;
            var still = new OrderedSet<double>();
            while (time < seconds && !(decided != null && BattleEnd.ChaseOver(world)))
            {
                Hacs.Sim.Engine.Sim.Advance(world, step, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(_ai, current, dt, still));
                time += step;
                if (decided == null && BattleEnd.JudgeBattle(_ai, world) != null) decided = time;
            }
            var deaths = new HashSet<double>();
            foreach (SimEvent e in world.Events)
                if (e.Fighter.HasValue && (Deaths.Contains(e.Kind) || (e.Kind == "severed" && e.Joint == "neck"))) deaths.Add(e.Fighter.Value);
            (int, int) Side(string corner)
            {
                int men = 0, dead = 0;
                foreach (Fighter fighter in world.Fighters)
                {
                    if (fighter.Corner != corner) continue;
                    men++;
                    if (deaths.Contains(fighter.Id)) dead++;
                }
                return (men, dead);
            }
            int comrades = 0;
            foreach (var entry in setup.Comrades) if (deaths.Contains(entry.Value)) comrades++;
            return new StoryNorthResult
            {
                Seed = seed, Seconds = Math.Round(time * 10) / 10, Winner = world.Verdict?.Winner, Hero = deaths.Contains(setup.Player), Comrades = comrades,
                Red = Side("red"), Blue = Side("blue"), World = world, Setup = setup,
            };
        }
    }
}
