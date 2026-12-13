// HRPL v14 (the REBUILT packet): a man's kit changed in a bout (the tutorial's remake: armour put on, the knight swapped in, the bow handed over;
// the page's `Rebuilt` hook, main.js rebuildFighterView), and the stream says so. A v13 stream writes each man's record (look, kit, gear, horse, face)
// once, in the header; v14 adds one live packet kind, REBUILT (LivePackets.Rebuilt), that carries a man's header record again:
//   u32 frame  the first frame that is drawn with the new record (the next frame packet's number)
//   u16 who    the fighter's index
//   ...        the fighter's block exactly as the header writes it (FIGHTER, BODY, BASE, HORSE, OUTFIT, FACE, TACK, CROWD, ERA), version 13's layout
// What cannot change with it: the layout of the frames (a man's channels: no horse gained or lost) and whether he has an EXPR record. The writer
// refuses (InvalidOperationException) a rebuild that would change either. Everything else about the stream is v13's, and v12 and v13 are written as before.
namespace Hacs.Game.Frames
{
    public static class HrplRebuilt
    {
        /// <summary>The HRPL version that adds the REBUILT packet (opt-in, as <see cref="HrplEra.Version"/> is; the default stays the page's 12).</summary>
        public const int Version = 14;
    }
}
