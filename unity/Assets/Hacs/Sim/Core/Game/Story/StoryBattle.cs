// The story's battles (slice B3-S2): what battles/*.js hand the runner. A battle (`{ id, n, year, title, seconds, view?, deploy?, ends?, setup }`)
// is a StoryBattle; its `setup(life, seed, options)` is Setup, and the setup it returns (`{ fighters, options, view, player, comrades, slot,
// squad, superior, storm, names, deploy }`) a StorySetup. A life, a name and a view are the story's plain JS values (JsValue, StoryJs), as in
// StoryLife; the fighters, the world's options and the places are typed. A key a setup does not set is the source's undefined.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>One man of a setup's `fighters`: `{ inputs, corner }`.</summary>
    public sealed class StoryFighter
    {
        public BodyInputs Inputs;
        public string Corner;

        public StoryFighter(BodyInputs inputs, string corner)
        {
            Inputs = inputs;
            Corner = corner;
        }
    }

    /// <summary>What a battle's `setup(life, seed, options)` takes as its third argument: `{ deploy?, artillery? }`.</summary>
    public sealed class StorySetupOptions
    {
        /// <summary>`options.deploy`: `{ formation?, post? }` as the page's choice (JS value; undefined: none).</summary>
        public JsValue Deploy;

        /// <summary>`options.artillery === false`: the battle without its guns.</summary>
        public bool NoGuns;

        public static readonly StorySetupOptions None = new StorySetupOptions();
    }

    /// <summary>`setup.slot`: his place in his side's formation, `{ x, z }`.</summary>
    public readonly struct StorySlot
    {
        public readonly double X;
        public readonly double Z;

        public StorySlot(double x, double z)
        {
            X = x;
            Z = z;
        }
    }

    /// <summary>A battle's setup, as `battle.setup(life, seed)` returns it (runner.js storyBattleSetup adds `view` and the comrades' inputs).</summary>
    public sealed class StorySetup
    {
        public List<StoryFighter> Fighters;

        /// <summary>`options`: createWorld's second argument (seed, arena, place, climate, timeLimit, artillery, formation); KitLevel and PlaceLie are the caller's.</summary>
        public WorldOptions Options;

        /// <summary>`view`: how it is shown (`{ scene, weather, camera, roam?, day? }`, the presentation's own plain value); undefined where the setup gives none.</summary>
        public JsValue View;

        /// <summary>`player`: the index of the hero in `fighters`.</summary>
        public int Player;

        /// <summary>`comrades`: each comrade's id (and `brother`) to his index in `fighters`, in the order the setup gave them.</summary>
        public OrderedMap<string, int> Comrades = new OrderedMap<string, int>(true);

        /// <summary>`slot`: his place in the line as it was drawn up; null where the setup gives none.</summary>
        public StorySlot? Slot;

        /// <summary>`squad`: the men he would lead, as indices in `fighters`; null where none.</summary>
        public List<int> Squad;

        /// <summary>`superior`: the man over him (an index), null where none.</summary>
        public int? Superior;

        /// <summary>`storm`: a storm of walls (runner.js storyIsStorm); null where the setup does not say.</summary>
        public bool? Storm;

        /// <summary>`names[index]`: each man's name, `{ zh, en }` (a JS value), by his index in `fighters`.</summary>
        public List<JsValue> Names = new List<JsValue>();

        /// <summary>`deploy`: `{ formation, post }` as the battle was drawn up (north.js battles); undefined where the setup gives none.</summary>
        public JsValue Deploy;

        /// <summary>`setup.options.arena.works.ladders`: the ladders among the field's works (runner.js storyIsStorm's second reading).</summary>
        public int LadderCount => Options?.Arena?.Works?.Ladders?.Count ?? 0;
    }

    /// <summary>
    /// A story battle (battles/NN-*.js). `Deploy` is the battle's own plain value (StoryDeploy reads it); `Seconds` its own time (the headless run's limit);
    /// `Ends` its own end (suppression's: the column gone from the field), null where the battle is over when decided a while.
    /// </summary>
    public abstract class StoryBattle
    {
        public string Id;
        public double N;
        public double Year;
        public JsValue Title;
        public double Seconds;

        /// <summary>`view` (the battle's own, for every setup); undefined where the battle gives it per setup.</summary>
        public JsValue View;

        /// <summary>`deploy`: undefined where the battle has none.</summary>
        public JsValue Deploy;

        /// <summary>`ends(world)`, null where the battle has none.</summary>
        public Func<World, bool> Ends;

        public abstract StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null);

        /// <summary>The battle as a JS object, for the readers that take one (StoryDeploy: `battle.deploy`; the chapters' `battle.id`, `seconds`).</summary>
        public JsValue AsValue()
        {
            var entries = new List<(string, JsValue)>
            {
                ("id", JsValue.Of(Id)), ("n", JsValue.Of(N)), ("year", JsValue.Of(Year)), ("title", Title), ("seconds", JsValue.Of(Seconds)),
            };
            if (Deploy.Kind != JsKind.Undefined) entries.Add(("deploy", Deploy));
            return StoryJs.Obj(entries.ToArray());
        }
    }

    /// <summary>The source's `name` objects: `{ zh, en }`.</summary>
    public static class StoryName
    {
        public static JsValue Of(string zh, string en) => StoryJs.Obj(("zh", JsValue.Of(zh)), ("en", JsValue.Of(en)));

        /// <summary>`structuredClone(name)` (undefined stays undefined).</summary>
        public static JsValue Clone(JsValue name) => name.Kind == JsKind.Undefined ? name : StoryJs.Clone(name);
    }
}
