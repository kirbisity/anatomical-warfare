using System;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The three roster pages' data (armour, weapons, units), each made from the content the first time it is asked for. The screen holds this and no
    /// engine type: <see cref="Load"/> makes the content from the sim's data files as the live host does, and the notes from roster-notes.json.
    /// </summary>
    public sealed class MenuRosters
    {
        private readonly GameContent _content;
        private readonly RosterNotes _notes;
        private RosterView<ArmourCard> _armour;
        private RosterView<WeaponCard> _weapons;
        private RosterView<UnitCard> _units;

        private MenuRosters(GameContent content, RosterNotes notes)
        {
            _content = content;
            _notes = notes;
        }

        /// <summary>The rosters of <paramref name="content"/>, their descriptions from <paramref name="notes"/> (RosterNotes.None for cards without them).</summary>
        public static MenuRosters Of(GameContent content, RosterNotes notes)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            return new MenuRosters(content, notes ?? throw new ArgumentNullException(nameof(notes)));
        }

        /// <summary>The rosters from the sim's data (<paramref name="readData"/>: a file of Sim/Data by its name) and roster-notes.json's text.</summary>
        public static MenuRosters Load(Func<string, string> readData, string notesJson) =>
            new MenuRosters(GameContent.FromData(readData), RosterNotes.FromJson(notesJson));

        /// <summary>How everything picked is grouped (PickBook).</summary>
        public PickBook Picks => PickBook.Of(_content);

        public RosterView<ArmourCard> Armour => _armour ??= ArmourRosterView.Of(_content);
        public RosterView<WeaponCard> Weapons => _weapons ??= WeaponRosterView.Of(_content, _notes);
        public RosterView<UnitCard> Units => _units ??= UnitRosterView.Of(_content, _notes);
    }
}
