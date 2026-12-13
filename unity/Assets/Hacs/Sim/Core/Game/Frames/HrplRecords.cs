// Slice B2: the records of HRPL v12 and of the live packets that the frame producer has not ported yet, one entry each, so the harness
// (Sim/Tests/Frames) lists every record and finds each one either byte-equal or stopped here with its source site.
using Hacs.Sim.Engine;

namespace Hacs.Game.Frames
{
    /// <summary>A horse's keys the recorder reads that the census never holds (D19): read as the source's absent value.</summary>
    public static class MountCensusGap
    {
        /// <summary>`horse.caparison` (horserecord.mjs: 255 unset): set only by the page's horse view (horseview.js horseCaparison), never by the simulation.</summary>
        public static int Caparison(IMountView horse) => 255;
    }

    /// <summary>The header's records ported (hrpl.mjs writeHeader).</summary>
    public static class HrplHeader
    {
        /// <summary>hrpl.mjs:512: the fighter count.</summary>
        public static void WriteCount(HrplWriter out_, IBoutView bout) => out_.U16(bout.Men.Count);

        /// <summary>horserecord.mjs horseRecord, written as hrpl.mjs:538-547 writes it (a fighter given a horse when the fight was made).</summary>
        public static void WriteHorse(HrplWriter out_, IMountView horse) => WriteHorse(out_, horse, MountCensusGap.Caparison(horse));

        /// <summary>WriteHorse with the caparison byte given (K-ERA, v13: the rider's kit says it, <see cref="HrplEra.Caparison"/>).</summary>
        public static void WriteHorse(HrplWriter out_, IMountView horse, int caparison)
        {
            out_.U16(horse.MountId);
            out_.Str(horse.Breed ?? "");
            out_.Str(horse.Barding ?? "");
            out_.Str(horse.Coat ?? "");
            out_.U8(caparison);
            out_.U8(horse.Robot ? 1 : 0);
            out_.F32(horse.Gallop ?? 10);
        }

        /// <summary>
        /// horsetackrecord.mjs tackRecord then writeTack: the cloth's side, then (a finish) its style and each part's value, tagged (0 none, 2 a
        /// string: the census holds each as a string; a number, tag 1, is never seen there).
        /// </summary>
        public static void WriteTack(HrplWriter out_, IMountView horse)
        {
            out_.Str(horse.ClothSide ?? "");
            out_.U8(horse.Finished ? 1 : 0);
            if (!horse.Finished) return;
            out_.Str(horse.FinishStyle ?? "");
            string[] parts = { "steel", "lace", "cloth", "gold" };
            for (int i = 0; i < parts.Length; i++)
            {
                string value = horse.FinishOf(parts[i]);
                if (value == null) out_.U8(0);
                else
                {
                    out_.U8(2);
                    out_.Str(value);
                }
            }
        }
    }

    /// <summary>The record kinds of the harness, in the viewer's read order (B2's brief): the header's, the frame's, the events', the packets'.</summary>
    public static class HrplRecords
    {
        /// <summary>The header's records: the arena, the tables, and each fighter's blocks.</summary>
        /// <remarks>(Methods, not static arrays: game code holds no static but a const, ENGINE-ARCHITECTURE rule 4.)</remarks>
        public static string[] Header() => new[] { "ARENA", "WEAPONS", "SHIELDS", "COUNT", "FIGHTER", "BODY", "BASE", "HORSE", "OUTFIT", "FACE", "TACK", "CROWD" };

        /// <summary>A frame's records: each fighter's head and sections, then the EXPR block.</summary>
        public static string[] Frame() => new[] { "HEAD", "PARTICLES", "HELD", "SHIELD", "MOUNT", "ARMS", "EXPR" };

        /// <summary>The records of a frame's new events: EVENTS and IMPACT (HRPL), WNDS (woundrecord.mjs), and the live feel and look packets.</summary>
        public static string[] Events() => new[] { "EVENTS", "IMPACT", "WNDS", "FEEL", "LOOK" };

        /// <summary>The source site of a record not ported yet, or null for one that is.</summary>
        /// <remarks>None now: BASE and CROWD's base records, the last, are made since B2b (Game/Shape). A record found unported again is listed
        /// here with its source site, and the tripwire (FrameRecordTests.TheKindsNotPortedArePinned) names it.</remarks>
        public static string NotPortedSite(string kind)
        {
            switch (kind)
            {
                default: return null;
            }
        }

        /// <summary>Throws the record's NotPortedException if it is not ported.</summary>
        public static void Ported(string kind)
        {
            string site = NotPortedSite(kind);
            if (site != null) throw new NotPortedException(site);
        }
    }
}
