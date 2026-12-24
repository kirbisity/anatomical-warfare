// What a piece of armour stops of a point, from what it is: its thickness, its metal, how many plates lie over each other there and what is quilted behind it (Unity's own: the web gave
// each kit one figure by eye). Everything that asks what armour stops (arrows, thrusts, lances, the AI's judgement) reads the one `pierce` this comes to, so one truth serves them all.
//
// Sources. A. Williams, "The Knight and the Blast Furnace" (2003), ch. 9, and his later papers: an arrowhead square on flat mild steel goes 40 mm through 1 mm at 55 J, 1.5 at 110, 2 at 175,
// 3 at 300, 4 at 475 (his thickness to the power 1.6); by metal, against that steel: munition iron 0.5, low-carbon steel 0.75, medium-carbon 1.1, hardened 1.5; his 1.9 mm wrought iron
// failed at 75-80 J (here 77). Riveted mail alone 80 J, over a quilted jack 100 (modern) to 120 (a 15th-century shirt); sixteen layers of linen about 50 J against a lance, buff leather
// of 5 mm 30 J against an arrowhead. P. Jones's bodkins on flat 1.5 mm sheet (in Hardy, Longbow): through at 45 degrees off square, partly at 60, skidding at 70.
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class ArmourProof
    {
        /// <summary>What an arrowhead (10 mm) needs to go through 1 mm of flat mild steel, square on (J), and how that grows with the thickness.</summary>
        public const double SheetJoules = 55, ThickPower = 1.6;

        /// <summary>A layer of riveted mail (J): 75, between his 80 for modern rings alone and what is left of the 120 J shirt over its jack; butted Japanese rings, that open instead of breaking, half (an estimate).</summary>
        public const double MailJoules = 75, ButtedJoules = 35;

        /// <summary>Leather and lacquered hide (buff leather's 30 J for 5 mm; hide of the game's helms a little harder: an estimate), and pressed paper lacquered hard (an estimate), J a mm.</summary>
        public const double LeatherPerMm = 6, PaperPerMm = 4;

        /// <summary>Quilted linen or cotton, J a mm: 16 layers, some 8 mm, add 25-40 J behind mail and stop about 50 alone.</summary>
        public const double QuiltPerMm = 4.5;

        /// <summary>A metal's resistance to a point against mild steel's (Williams). Poor bloomery iron, more slag than his: 0.4, an estimate; bronze as good iron: an estimate.</summary>
        public static double Toughness(string metal)
        {
            switch (metal)
            {
                case "poorIron": return 0.4;
                case "iron": return 0.5;
                case "bronze": return 0.5;
                case "lowSteel": return 0.75;
                case "steel": return 1.1;
                case "hardenedSteel": return 1.5;
                default: return 0;
            }
        }

        /// <summary>The energy a 10 mm point needs, square on, to go through a piece <paramref name="mm"/> thick of <paramref name="metal"/>, <paramref name="overlap"/> plates deep on the mean, over <paramref name="quiltMm"/> of quilting.</summary>
        public static double PointJoules(double mm, string metal, double overlap, double quiltMm)
        {
            double quilt = QuiltPerMm * quiltMm;
            switch (metal)
            {
                case null: return quilt;
                case "mail": return MailJoules * overlap + quilt;
                case "butted": return ButtedJoules * overlap + quilt;
                case "leather": return LeatherPerMm * mm * overlap + quilt;
                case "paper": return PaperPerMm * mm * overlap + quilt;
                // (Plates lapped are each gone through in turn, so they add; they do not stiffen each other as one thicker plate.)
                default: return SheetJoules * JsMath.Pow(mm, ThickPower) * Toughness(metal) * overlap + quilt;
            }
        }

        /// <summary>
        /// What of a point's energy counts against armour met off square: the way through is longer as one over the cosine (Williams), so the armour asks that much more; the
        /// same as the energy times the cosine. Never under a fifth (a graze).
        /// </summary>
        public static double Square(double cosine) => Js.Max(0.2, Js.Min(1, cosine));

        /// <summary>
        /// Whether a point skids along bare plate instead of biting: never within 50 degrees of square, always past 70, more and more often between (Jones's sheet); on steel hardened past the
        /// arrowhead's own iron, which it cannot mark, 10 degrees sooner (an estimate). <paramref name="roll"/> 0..1, the arrow's own draw (how it was turning, the edge of its point).
        /// </summary>
        public static bool Skids(double cosine, bool hardened, double roll)
        {
            double off = JsMath.Acos(Js.Max(0, Js.Min(1, cosine))) * 180 / System.Math.PI + (hardened ? 10 : 0);
            return off >= SkidFrom + (SkidAlways - SkidFrom) * roll;
        }

        private const double SkidFrom = 50, SkidAlways = 70;

        /// <summary>From this share of what would take it through, a point stopped by plate leaves a dent (an estimate).</summary>
        public const double DentsFrom = 0.4;
    }
}
