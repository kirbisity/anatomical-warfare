// HRPL v15 (the made face's sculpt): the face customiser's sliders and makeup (Menu.Setup FaceSculpt's JSON, which a made face carries as its
// `sculpt` text: HrplFaceRecords.CustomPhotoCast reads it into HrplCast.Sculpt), carried to the viewer, which shapes the head's lattice and paints
// its makeup by it. Drawn only: nothing here changes what the simulation does. v15 is v14 with one block more, written only when the host is asked
// for it (LiveHost's wire version), so v12, v13 and v14 are written as before.
//
//   per fighter, after v13's ERA block:   u32 length   the sculpt's UTF-8 bytes (0: no made face, or a made face with no sculpt)
using System.Text;

namespace Hacs.Game.Frames
{
    public static class HrplSculpt
    {
        /// <summary>The HRPL version that adds the sculpt block (opt-in, as <see cref="HrplEra.Version"/> and <see cref="HrplRebuilt.Version"/> are).</summary>
        public const int Version = 15;

        /// <summary>The longest sculpt carried (bytes): a face's JSON is about 1.5 KB; anything past this is a mistake and is not sent.</summary>
        public const int Most = 64 * 1024;

        /// <summary>The v15 block after a fighter's ERA block: his made face's sculpt, or nothing.</summary>
        public static void WriteFighter(HrplWriter out_, HrplFaceRecord face)
        {
            string sculpt = face?.Cast?.Sculpt;
            byte[] bytes = sculpt != null ? Encoding.UTF8.GetBytes(sculpt) : null;
            if (bytes == null || bytes.Length > Most)
            {
                out_.U32(0);
                return;
            }
            out_.U32(bytes.Length);
            out_.Bytes(bytes);
        }
    }
}
