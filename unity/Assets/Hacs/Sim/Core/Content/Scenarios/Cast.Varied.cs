// src/cast.js (slice B6d): variedMan (:93), a card's man made his own for a custom battle's unit, and weightOf (:208), a fighter's own weight;
// the custom battle's card units read them (custombattle.js customUnitsOf). buildBody's memos are this object's own (the source's module memos:
// what it gives is the same whatever they hold).
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class CastMakers
    {
        private MemoTables _bodyMemo;

        /// <summary>cast.js:208 weightOf(inputs): a fighter's own weight (kg), without his kit (`body.bodyMassKg ?? body.massKg`).</summary>
        public double WeightOf(BodyInputs inputs)
        {
            _bodyMemo ??= new MemoTables();
            BodyModel body = Bodies.BuildBody(_t, _t.Moves, _bodyMemo, Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs)), _settled);
            return body.BodyMassKg ?? body.MassKg ?? double.NaN;
        }

        /// <summary>
        /// cast.js:93 variedMan(inputs, random): a unit's man made his own (unitVariation) from a finished man: his height and weight scaled, his
        /// skill's share (`aptitude`) his own. (atWeight's man is a clone: no unit mean rides on.)
        /// </summary>
        public BodyInputs VariedMan(BodyInputs inputs, Rng random)
        {
            UnitVary vary = UnitVariation(random);
            double kg = WeightOf(inputs) * vary.Weight;
            BodyInputs fed = AtWeight(With(inputs, ("heightCm", Js.Round(inputs.HeightCm * vary.Height))), kg);
            return With(fed, ("aptitude", vary.Skill));
        }
    }
}
