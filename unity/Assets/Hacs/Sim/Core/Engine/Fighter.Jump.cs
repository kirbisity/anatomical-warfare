// The engine's Fighter as physics/jump.js reads and writes him (Physics/Jump.cs's seam IJumpFighter; C7.1, built by A8b-1 after REVIEW-5
// 4.2): explicit members over the census fields, a bool the field's truth as `if (fighter.x)` reads it, so jumpOf, jumpLanding, jumpBlocked
// and jumpBodyOf take the man himself and `fighter.jumpBody = cache` (jump.js:39) is a write to him.
//
// Two keys the census never saw are read as absent, each with its tripwire (FighterSeamTests; needs/a8a.md, needs/a8b1.md):
//  - `fighter.kneel` (jump.js:125; a scene's, levelmode/ending.js): false, as IntentFns.OnKnees reads it (Intent.Poses.cs KneelOf).
//  - `fighter.wading.jump` (jump.js:52 `typeof wading.jump === 'number'`; levelmode/level.js wadeGear): not a number, so WORLD.jump.wade.
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter : IJumpFighter
    {
        BodyModel IJumpFighter.Body => Body;

        /// <summary>`fighter.jumpBody = cache` (jump.js:39): the field, and its key logged as holding a value.</summary>
        JumpBody IJumpFighter.JumpBody
        {
            get => JumpBody;
            set
            {
                JumpBody = value;
                if (value == null) this.JsSetUndefined("jumpBody");
                else this.JsSet("jumpBody");
            }
        }

        IJumpWading IJumpFighter.Wading => Wading;
        string IJumpFighter.State => State;
        bool IJumpFighter.Jump => Jump != null;
        bool IJumpFighter.Air => Air == true;
        bool IJumpFighter.Crawling => Crawling == true;
        bool IJumpFighter.Mount => Mount != null;
        bool IJumpFighter.Netted => Netted != null;
        bool IJumpFighter.Pain => Pain != null;
        bool IJumpFighter.Clinch => Clinch != null;
        bool IJumpFighter.Pin => Pin != null;
        bool IJumpFighter.Pickup => Pickup != null;
        bool IJumpFighter.Finisher => Finisher != null;
        /// <summary>`fighter.kneel`: a key the census never saw, read as absent (D19; the tripwires: IntentStandInTests, FighterSeamTests).</summary>
        bool IJumpFighter.Kneel => false;
        bool IJumpFighter.Tending => JsTruth.Of(Tending);
        bool IJumpFighter.Punch => Punch != null;
        double? IJumpFighter.Stagger => Stagger;
        double? IJumpFighter.Dazed => Dazed;
        double? IJumpFighter.JumpReadyAt => JumpReadyAt;
    }

    public sealed partial class Wading : IJumpWading
    {
        /// <summary>`wading.jump`: a key the census never saw on a wading (its six: gear, base, set, drag, act, mud), read as absent (D19; FighterSeamTests).</summary>
        double? IJumpWading.Jump => null;
    }
}
