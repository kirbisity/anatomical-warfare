namespace Hacs.Sim
{
    /// <summary>
    /// How the simulation's space lies in the world that is drawn: the one place that says it. The simulation is x forward, y up, z to a man's LEFT, which is a left-handed space, and so is
    /// Unity's: a point of the simulation is drawn at (x, y, z) as it is, and its men hold their swords in their right hands. (The page drew the same numbers in a right-handed space, and Unity
    /// turned z over to show the same picture: every man was his own mirror image.)
    /// <para>The PLACES are plans from above in the page's axes (x east, z south), right-handed and true to the real ground: drawn at (x, y, -z), as ever. So the ground the simulation stands
    /// on, its walls, slopes, ditches, mud and edge, is turned over once as a world is made (<see cref="Physics.TurnedGround"/>), and lies where it is drawn.</para>
    /// <para>So: what comes from the simulation goes through <see cref="Z"/>; what comes from a place's plan is at -z. Nobody writes the first sign by hand (SimSpaceTests).</para>
    /// </summary>
    public static class SimSpace
    {
        /// <summary>The drawn z of the simulation's z, and back: 1. (-1 draws every man as his mirror image again, for a look at how it was; the ground follows.)</summary>
        public const int Side = 1;

        /// <summary>Whether men are drawn as they are (else as their mirror images).</summary>
        public const bool True = Side > 0;

        /// <summary>The simulation's z in the drawn world, or a drawn z in the simulation.</summary>
        public static double Z(double z) => Side * z;
        public static float Z(float z) => Side * z;

        /// <summary>The simulation's z in the axes of a place's plan (the page's), or back.</summary>
        public static double Plan(double z) => -Side * z;
        public static float Plan(float z) => -Side * z;
    }
}
