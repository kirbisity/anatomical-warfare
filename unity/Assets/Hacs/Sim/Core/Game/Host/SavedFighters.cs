// The bridge between a man as the sim holds him (BodyInputs) and as a saved setup holds him (SetupValue, plain JSON), for the saved setups' screens
// (Menu/Setup): a side's men and a lone fighter go to a code or the store and come back as bodies. A roster fighter becomes a SavedFighter.
using System;
using Hacs.Content;
using Hacs.Sim;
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
            return BodyInputs.Read(Data.ParseJson(Plain(value).Stringify(), "inputs"), new TableLinks());
        }

        /// <summary>The men's own inputs as plain JSON, in order (a man with none is made of his unit, as a cost or a drawing up makes him).</summary>
        public static System.Collections.Generic.List<SetupValue> ValuesOf(System.Collections.Generic.IReadOnlyList<SetupUnit> units, System.Collections.Generic.List<MusterMan> men)
        {
            var values = new System.Collections.Generic.List<SetupValue>();
            foreach (BodyInputs inputs in SetupMen.InputsOf(units, men)) values.Add(ValueOf(inputs)); // js-for-of
            return values;
        }

        /// <summary>A saved man as a man on the setup sheet at (x, z); null where his inputs will not read.</summary>
        public static MusterMan Man(Hacs.Content.SetupMan saved, double x, double z, int serial)
        {
            try { return new MusterMan { Unit = saved.Unit, X = x, Z = z, Serial = serial, Inputs = InputsOf(saved.Inputs) }; }
            catch (Exception) { return null; }
        }

        /// <summary>The roster's warrior <paramref name="key"/> as a saved fighter (his title, faction and whether he rides); an unknown key is thrown.</summary>
        public static SavedFighter OfRoster(GameContent content, string key)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            RosterCard card = content.Roster.Warrior(key) ?? content.Roster.CardByKey(key);
            if (card == null) throw new ArgumentException("no roster warrior '" + key + "'");
            BodyInputs inputs = content.Warrior(key);
            SetupValue value = ValueOf(inputs);
            value.Members.Remove("leads"); // (as a fighter's code leaves them out: which man is played is the bout's choice, not the fighter's)
            value.Members.Remove("saved");
            return new SavedFighter { Inputs = value, Title = card.Title, Faction = card.Faction, Mounted = content.IsMounted(inputs) };
        }

        /// <summary>The fighter's inputs as JSON text (what a versus request carries for him).</summary>
        public static string JsonOf(SavedFighter fighter)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            return Plain(fighter.Inputs).Stringify();
        }

        // What the creator keeps beside a man that the fight does not read: the face he shaped (`look.faceCustom`, the customiser's record) and the cloth colours he
        // picked by hand (`outfit.handColors`, as the web's wizard marks them). The body's own record has no such keys, so a man is read without them.
        private const string FaceKey = "faceCustom", HandKey = "handColors";

        /// <summary>The man's inputs without what only the creator keeps (the value itself where there is none).</summary>
        public static SetupValue Plain(SetupValue value)
        {
            if (value == null || !value.IsPlain) return value;
            SetupValue look = value.Get("look"), outfit = value.Get("outfit");
            bool face = look != null && look.IsPlain && look.Get(FaceKey) != null, hand = outfit != null && outfit.IsPlain && outfit.Get(HandKey) != null;
            if (!face && !hand) return value;
            SetupValue plain = value.Clone();
            if (face) plain.Get("look").Members.Remove(FaceKey);
            if (hand) plain.Get("outfit").Members.Remove(HandKey);
            return plain;
        }

        /// <summary>
        /// The face the man shaped (the face customiser's record as a JSON object, one that names its face: `faceId`), or null where he has none (a face the web's
        /// customiser shaped is another record: it is kept in his code but is not read here).
        /// </summary>
        public static SetupValue FaceOf(SetupValue value)
        {
            SetupValue look = value?.Get("look");
            SetupValue face = look != null && look.IsPlain ? look.Get(FaceKey) : null;
            return face != null && face.IsPlain && face.TextOf("faceId") != null ? face : null;
        }

        /// <summary>Keeps with the man what the creator kept beside <paramref name="old"/> (his face, his cloth picks while his outfit stays of the same kind) in <paramref name="into"/>.</summary>
        public static void CarryOver(SetupValue old, SetupValue into)
        {
            if (old == null || into == null || !into.IsPlain) return;
            SetupValue face = FaceOf(old);
            if (face != null)
            {
                SetupValue look = into.Get("look");
                if (look == null || !look.IsPlain) { look = SetupValue.NewObject(); into.Set("look", look); }
                look.Set(FaceKey, face);
            }
            SetupValue was = old.Get("outfit"), now = into.Get("outfit");
            if (was != null && was.IsPlain && was.Get(HandKey) != null && now != null && now.IsPlain && was.TextOf("kind") == now.TextOf("kind")) now.Set(HandKey, was.Get(HandKey));
        }
    }
}
