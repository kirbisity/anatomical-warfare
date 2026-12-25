// duel-sight (the port's own; the web knows one arc to the sides for every head, WORLD.blindsideAngle, and a slit only for the helm bolted to the
// breast): a blow is seen through the opening of the head piece. The opening is the piece's own form, measured on the kit the man is drawn in
// (the content's tables/helmetheights.json: sightAcross, sightUp, sightDown, the angles the rays from between his eyes stay free of the piece). A man
// looks at the man he fights; a blow whose striking hand or foot begins outside the opening about that line is not seen until it comes into it,
// and his reaction counts from then. An open face, a helmet knocked off, or a piece nobody measured: seen as it always was.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public static class Sight
    {
        /// <summary>His head piece's opening { across, up, down } (rad), or null: his face is open, his helmet is off, or it is not measured.</summary>
        public static double[] Opening(World world, Fighter fighter)
        {
            if (world.HelmetSight == null || fighter.HelmetOff != null) return null;
            if (!ReferenceEquals(fighter.HelmSightFor, fighter.Body.Inputs))
            {
                fighter.HelmSightFor = fighter.Body.Inputs;
                fighter.HelmSight = world.HelmetSight(fighter.Body.Inputs);
            }
            return fighter.HelmSight;
        }

        /// <summary>
        /// Whether he sees `blow` of `striker` now: the limb that strikes (the hand on the weapon, the foot of a kick) within his head piece's
        /// opening, about the line from his eyes to the man he is turned to (level, where he is turned to nobody). True for an open face.
        /// </summary>
        public static bool SeesBlow(World world, Fighter fighter, Fighter striker, Punch blow)
        {
            double[] opening = Opening(world, fighter);
            if (opening == null) return true;
            double[] x = fighter.X;
            double ex = x[P.Head * 3], ey = x[P.Head * 3 + 1], ez = x[P.Head * 3 + 2];
            // (He is turned by his feet, his yaw; his eyes are on his man: the one he fights, else the one who strikes.)
            Fighter man = fighter.Focus != null && fighter.Focus.Value >= 0 && fighter.Focus.Value < world.Fighters.Count ? world.Fighters[(int)fighter.Focus.Value] : striker;
            double[] facing = Hacs.Sim.Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double fx = facing[0], fz = facing[2];
            double mx = man.X[P.Neck * 3] - ex, my = man.X[P.Neck * 3 + 1] - ey, mz = man.X[P.Neck * 3 + 2] - ez;
            double mFlat = System.Math.Sqrt(mx * mx + mz * mz);
            // (His man behind him or beside him, he looks level: his neck does not turn his eyes there.)
            double level = mFlat > 1e-6 && (mx * fx + mz * fz) / mFlat > 0 ? System.Math.Atan2(my, mFlat) : 0;
            int limb = blow.Limb.HasValue ? (int)blow.Limb.Value : P.RHand;
            double[] sx = striker.X;
            double px = sx[limb * 3] - ex, py = sx[limb * 3 + 1] - ey, pz = sx[limb * 3 + 2] - ez;
            double flat = System.Math.Sqrt(px * px + pz * pz);
            if (flat < 1e-6) return true;
            double across = System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, (px * fx + pz * fz) / flat)));
            double high = System.Math.Atan2(py, flat) - level;
            return across <= opening[0] && high <= opening[1] && -high <= opening[2];
        }
    }
}
