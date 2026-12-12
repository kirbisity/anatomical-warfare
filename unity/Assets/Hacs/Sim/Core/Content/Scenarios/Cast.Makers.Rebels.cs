// src/cast.js (slice B3-S), line for line: the two makers the modes deal their men from that B6a left (Cast.Makers.cs's head): the starving
// rebel (cast.js:288 starvedRebel: the Last Gate's horde, the story's suppression and its scenes, a level's spawns) and the sōhei (cast.js:449
// soheiMonk: the Last Gate's monks). Each in the source's order of draws (an object literal's values in their order, left to right; a `&&`
// that stops short draws nothing). The machinery is Cast.Core.cs.
using System;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class CastMakers
    {
        /// <summary>
        /// cast.js:288 starvedRebel(random): a starving rebel (built on the Starved Rebel, PRESETS.starved): anyone from a lad of eighteen to a
        /// greybeard of sixty, 160–175 cm, starved to a BMI of 14–15.5 (fed the calories that settle there), with next to no drill; in his own
        /// rags (the shirt's faded colour, how much of it is torn away and which sleeve is gone, bare or rag-wrapped feet); long unkempt hair
        /// (grey with the years, or gone), a beard or a few days' growth.
        /// </summary>
        public BodyInputs StarvedRebel(Rng random)
        {
            DataNode starved = _d["STARVED"];
            BodyInputs b = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(Preset("starved")));
            double age = Js.Round(Span(starved["age"], random));
            double heightCm = Js.Round(Span(starved["height"], random));
            double bmi = Span(starved["bmi"], random);
            bool grey = random.Next() < (age - 40) / 25;
            string name = PickOne(Strings(starved["first"]), random) + " " + PickOne(Strings(starved["by"]), random);
            double exercise = Js.Round(Span(starved["exercise"], random) * 100) / 100;
            double skill = Js.Round(Span(starved["skill"], random) * 100) / 100;
            // outfit: { kind, design, colors, tear: { seed, amount, sleeve } }, drawn in that order.
            double design = random.Next() < starved["wrappedFeet"].Number() ? 1 : 0;
            BodyOutfitColors colors = Outfits.RandomColors(_t, "rags", random);
            double seed = Math.Floor(random.Next() * 1000);
            double amount = Js.Round(Span(starved["tear"], random) * 100) / 100;
            string sleeve = PickOne(Strings(starved["sleeve"]), random);
            BodyOutfit outfit = Outfit(("kind", "rags"), ("design", design), ("colors", colors),
                ("tear", RagsPlain.JsLiteral(("seed", seed), ("amount", amount), ("sleeve", sleeve))));
            string[] accessories = random.Next() < starved["headWrap"].Number() ? new[] { "headWrap" } : new string[0];
            // look: { ...base.look, skinTone, hairColor, hairStyle, facialHair, eyeColor }, drawn in that order.
            string skinTone = PickOne(Strings(starved["skinTone"]), random);
            string hairColor = PickOne(Strings(grey ? starved["greyHair"] : starved["hairColor"]), random);
            string hairStyle = age > 40 && random.Next() < 0.25 ? "bald" : PickOne(Strings(starved["hair"]), random);
            string facialHair = PickOne(Strings(starved["facialHair"]), random);
            string eyeColor = PickOne(Strings(_d["CAST"]["looks"]["eyeColor"]), random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", hairColor), ("hairStyle", hairStyle), ("facialHair", facialHair), ("eyeColor", eyeColor));
            BodyInputs man = Normalise(With(b, ("name", name), ("age", age), ("heightCm", heightCm), ("exercise", exercise), ("skill", skill),
                ("outfit", outfit), ("accessories", accessories), ("look", look)));
            // `man.calories = Math.round(caloriesForWeight(man, bmi * (heightCm / 100) ** 2, (FRAMES[man.frame] ?? FRAMES.medium).lean))`.
            man.Calories = Js.Round(Physiology.CaloriesForWeight(_t, man, bmi * JsMath.Pow(heightCm / 100, 2), FrameLean(man)));
            man.SetKey("calories");
            return man;
        }

        /// <summary>starvedRebel's `span([low, high])`: low + random() × (high − low).</summary>
        private static double Span(DataNode range, Rng random)
        {
            double low = range[0].Number();
            double high = range[1].Number();
            return low + random.Next() * (high - low);
        }

        /// <summary>
        /// cast.js:449 soheiMonk(random): a sōhei, an armed monk of the great temples in his kesa and the hood over a dō, with the naginata;
        /// built as a fed, hard-worked man of the period (PERIOD_BUILD.japanese.sohei).
        /// </summary>
        public BodyInputs SoheiMonk(Rng random)
        {
            BodyInputs b = VaryCharacter(Preset("sohei"), random, "male");
            string name = PickOne(new[] { "Jōmyō", "Raigō", "Kakuban", "Ichirai", "Shinsai", "Ryōen", "Gyōnen", "Kenshin", "Dōkyō", "Shūen" }, random) + " "
                + PickOne(new[] { "Hōshi", "Ajari", "Bō", "Hōin", "Risshi" }, random);
            double design = Outfits.RandomDesign(_t, "sohei", random);
            BodyLook look = BodyLook.JsWith(b.Look, ("hairStyle", "bald"), ("facialHair", "none"));
            BodyInputs monk = With(b, ("sex", "male"), ("name", name), ("style", "naginata"), ("outfit", Outfit(("kind", "sohei"), ("design", design))),
                ("accessories", new string[0]), ("look", look));
            return BuiltLike(monk, PeriodBuild("japanese", "sohei"), random);
        }
    }
}
