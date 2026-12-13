// K-ERA: what the Mac's looks lanes asked of the hub (unity/Docs~/lead/needs/mac-units-looks.md, mac-faces.md), carried to the viewer as HRPL v13.
// Drawn only: nothing here changes what the simulation does. The page's records (v12) are untouched and still byte-equal to the page's; v13 is the
// same file with a few bytes more, written only when the host is asked for it (LiveHost's wire version), so a viewer that reads v12 goes on as it was.
//
//   per fighter, after his CROWD block (tables/horses.json RIDER_ERA, the era of his kit):   u32 faceColor (an opaque ARGB, 0: none)   [u8 stirrups, only for a man who rides: 1 drawn, 0 left out]
//   per man in each frame's EXPR block, after his 15 bytes:   u8 headSide (0 none, 1 left, 2 right, 3 front)   u8 out (0 in the fight, 1 knocked out, 2 dead)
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

        /// <summary>The bytes each man's EXPR block grows by in v13: the side of the last head blow and the kind of his being out.</summary>
        public const int ExprExtra = 2;

        /// <summary>The side of his head the last blow came from (his own left and right), as written.</summary>
        public const int SideNone = 0, SideLeft = 1, SideRight = 2, SideFront = 3;

        /// <summary>How he is out, as written: still in the fight, knocked out (or held down, or bled to a collapse), dead.</summary>
        public const int OutNone = 0, OutKnockedOut = 1, OutDead = 2;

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

        /// <summary>How he is out: knocked out (state `out`) or dead (his DiedAt is set: killed, drowned or bled out), or still in it.</summary>
        public static int OutKind(IFighterView man)
        {
            if (man.Condition != "out") return OutNone;
            return man.DiedAt.HasValue ? OutDead : OutKnockedOut;
        }

        /// <summary>
        /// Which side of his head a blow from <paramref name="from"/> (the unit vector from him toward the blow's maker, as a landed event's normal
        /// points; null: no blow yet) struck, in his own left and right: within sixty degrees of the way he faces, the front; else the side the blow came
        /// from. He faces by his yaw (0: +x; his left is +z, Yaw.Rotate).
        /// </summary>
        public static int HeadSide(IFighterView man, double[] from)
        {
            if (from == null || from.Length < 3) return SideNone;
            double flat = JsMath.Sqrt(from[0] * from[0] + from[2] * from[2]);
            if (!(flat > 1e-9)) return SideFront;
            double hx = from[0] / flat;
            double hz = from[2] / flat;
            // (Yaw.Rotate: ahead = (cos, 0, -sin), his left = (sin, 0, cos))
            double cos = JsMath.Cos(man.Yaw);
            double sin = JsMath.Sin(man.Yaw);
            if (hx * cos - hz * sin > 0.5) return SideFront;
            return hx * sin + hz * cos >= 0 ? SideLeft : SideRight;
        }

        /// <summary>The v13 block after a fighter's CROWD block: his own face colour, and for a rider whether the stirrups are drawn.</summary>
        public static void WriteFighter(HrplWriter out_, Tables t, RiderEra era, IFighterView man, HrplFaceRecord face, IMountView horse)
        {
            out_.U32(face.FaceColor);
            if (horse != null) out_.U8(Stirrups(t, era, man));
        }

        /// <summary>The two bytes after a man's EXPR record in v13.</summary>
        public static void WriteExpr(HrplWriter out_, IFighterView man, double[] headBlowFrom)
        {
            out_.U8(HeadSide(man, headBlowFrom));
            out_.U8(OutKind(man));
        }
    }
}
