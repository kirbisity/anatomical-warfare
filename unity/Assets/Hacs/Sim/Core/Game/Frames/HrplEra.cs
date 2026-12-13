// K-ERA: what the Mac's looks lanes asked of the hub (unity/Docs~/lead/needs/mac-units-looks.md, mac-faces.md), carried to the viewer as HRPL v13.
// Drawn only: nothing here changes what the simulation does. The page's records (v12) are untouched and still byte-equal to the page's; v13 is the
// same file with a few bytes more, written only when the host is asked for it (LiveHost's wire version), so a viewer that reads v12 goes on as it was.
//
//   per fighter, after his CROWD block (tables/horses.json RIDER_ERA, the era of his kit):   u32 faceColor (an opaque ARGB, 0: none)   [u8 stirrups, only for a man who rides: 1 drawn, 0 left out]
//   a horse's HORSE record's caparison byte (255 unset, 0 bare, 1 trapper), given by the rider's kit, in v13 only.
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    public static class HrplEra
    {
        /// <summary>The HRPL version that adds these (the page's own is <see cref="HrplHeaderRecords.Version"/>).</summary>
        public const int Version = 13;

        private static object At(TableRecord record, string key) => JsWalk.Plain(JsRecord.At(record, key));

        /// <summary>The rider's outfit kind and his kit's faction (outfits.json), either null.</summary>
        private static void KitOf(Tables t, IFighterView rider, out string kind, out string faction)
        {
            kind = At(JsRecord.Record(rider.Rig.Inputs, "outfit"), "kind") as string;
            faction = kind == null ? null : At(JsRecord.Record(t.Outfits.Outfits, kind), "faction") as string;
        }

        /// <summary>The era's say on the stirrups (tables/horses.json RIDER_ERA: false for a rider before the stirrup): 0 left out, 1 drawn. Drawn only: the seat is the physics'.</summary>
        public static int Stirrups(Tables t, RiderEra era, IFighterView rider)
        {
            KitOf(t, rider, out string kind, out string faction);
            return era.Stirrups(kind, faction);
        }

        /// <summary>The era's say on a trapper (tables/horses.json RIDER_ERA: 0 bare, 1 a trapper, absent: the viewer's own say): 0, 1 or 255.</summary>
        public static int Caparison(Tables t, RiderEra era, IFighterView rider)
        {
            KitOf(t, rider, out string kind, out string faction);
            return era.Caparison(kind, faction);
        }

        /// <summary>The v13 block after a fighter's CROWD block: his own face colour, and for a rider whether the stirrups are drawn.</summary>
        public static void WriteFighter(HrplWriter out_, Tables t, RiderEra era, IFighterView man, HrplFaceRecord face, IMountView horse)
        {
            out_.U32(face.FaceColor);
            if (horse != null) out_.U8(Stirrups(t, era, man));
        }
    }
}
