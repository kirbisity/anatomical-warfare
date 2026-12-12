// The object literals the story's battles hand createWorld (slice B3-S2), as typed: an arena with its works, a soft patch of ground, a side's order
// and its drill. Each literal's keys are logged in the order the source writes them (JsKeysFrom), as the scenario levels' are (Content/LevelWorld.cs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    public static class StoryWorldBits
    {
        /// <summary>`{ halfX, halfZ }` or `{ halfX, halfZ, works }`.</summary>
        public static Arena Arena(double halfX, double halfZ, Works works = null)
        {
            var arena = new Arena { HalfX = halfX, HalfZ = halfZ };
            if (works != null) arena.JsKeysFrom("halfX", "halfZ", "works");
            else arena.JsKeysFrom("halfX", "halfZ");
            if (works != null) arena.Works = works;
            return arena;
        }

        /// <summary>
        /// A soft patch of ground, `{ x: [x0, x1], z: [z0, z1], depth, firm, viscosity, footing, surface, edge, water }`, its keys in `order` (a literal
        /// that spreads a table's patch and sets `z` after it has `z` last).
        /// </summary>
        public static Soft Soft(double[] x, double[] z, double depth, double firm, double viscosity, double footing, string surface, double edge, double water, params string[] order)
        {
            var soft = new Soft { X = x, Z = z, Depth = depth, Firm = firm, Viscosity = viscosity, Footing = footing, Surface = surface, Edge = edge, Water = water };
            soft.JsKeysFrom(order.Length > 0 ? order : new[] { "x", "z", "depth", "firm", "viscosity", "footing", "surface", "edge", "water" });
            return soft;
        }

        /// <summary>`{ soft: [patch, ...] }`.</summary>
        public static Works SoftWorks(params Soft[] patches) => new Works { Soft = new List<Soft>(patches) };

        /// <summary>A drill literal: `{ advance, charge?, squad?, holdFire? }`, in that order, the ones given.</summary>
        public static Drill Drill(bool advance, double? charge = null, bool? squad = null, bool? holdFire = null)
        {
            var drill = new Drill { Advance = advance };
            var keys = new List<string> { "advance" };
            if (charge.HasValue) { drill.Charge = charge; keys.Add("charge"); }
            if (squad.HasValue) { drill.Squad = squad; keys.Add("squad"); }
            if (holdFire.HasValue) { drill.HoldFire = holdFire; keys.Add("holdFire"); }
            drill.JsKeysFrom(keys.ToArray());
            return drill;
        }

        /// <summary>`{ yaw, pitch, distance, maxDistance }` (the view's camera, the presentation's own plain value).</summary>
        public static JsValue Camera(double yaw, double pitch, double distance, double maxDistance) =>
            StoryJs.Obj(("yaw", JsValue.Of(yaw)), ("pitch", JsValue.Of(pitch)), ("distance", JsValue.Of(distance)), ("maxDistance", JsValue.Of(maxDistance)));

        /// <summary>`{ fog: [near, far], sky, pale, sun }` (the view's weather).</summary>
        public static JsValue Weather(double fogNear, double fogFar, double sky, double pale, double sun) =>
            StoryJs.Obj(("fog", StoryJs.Arr(JsValue.Of(fogNear), JsValue.Of(fogFar))), ("sky", JsValue.Of(sky)), ("pale", JsValue.Of(pale)), ("sun", JsValue.Of(sun)));

        /// <summary>`{ scene, weather, camera }`.</summary>
        public static JsValue View(string scene, JsValue weather, JsValue camera) => StoryJs.Obj(("scene", JsValue.Of(scene)), ("weather", weather), ("camera", camera));

        /// <summary>`formation: { red, blue }` from two orders.</summary>
        public static OrderedMap<string, SideOrder> Formation(SideOrder red, SideOrder blue)
        {
            var formation = new OrderedMap<string, SideOrder>(true);
            formation["red"] = red;
            formation["blue"] = blue;
            return formation;
        }
    }
}
