// The bridge between a man as the sim holds him (BodyInputs) and as a saved setup holds him (SetupValue, plain JSON), for the saved setups' screens
// (Menu/Setup): a side's men and a lone fighter go to a code or the store and come back as bodies. A roster fighter becomes a SavedFighter.
using System;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    public static class SavedFighters
    {
        /// <summary>The man as plain JSON (what a saved setup keeps of him).</summary>
        public static SetupValue ValueOf(BodyInputs inputs)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            return SetupValue.Parse(BodyInputsJson.Of(inputs));
        }

        /// <summary>The man a saved setup's JSON holds; a value that is no man is thrown.</summary>
        public static BodyInputs InputsOf(SetupValue value)
        {
            if (value == null || !value.IsPlain) throw new ArgumentException("a saved man is a JSON object");
            return BodyInputs.Read(Data.ParseJson(value.Stringify(), "inputs"), new TableLinks());
        }

        /// <summary>The roster's warrior <paramref name="key"/> as a saved fighter (his title, faction and whether he rides); an unknown key is thrown.</summary>
        public static SavedFighter OfRoster(GameContent content, string key)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            RosterCard card = content.Roster.Warrior(key) ?? content.Roster.CardByKey(key);
            if (card == null) throw new ArgumentException("no roster warrior '" + key + "'");
            BodyInputs inputs = content.Warrior(key);
            return new SavedFighter { Inputs = ValueOf(inputs), Title = card.Title, Faction = card.Faction, Mounted = content.IsMounted(inputs) };
        }

        /// <summary>The fighter's inputs as JSON text (what a versus request carries for him).</summary>
        public static string JsonOf(SavedFighter fighter)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            return fighter.Inputs.Stringify();
        }
    }
}
