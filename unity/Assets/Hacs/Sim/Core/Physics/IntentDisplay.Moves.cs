// Slice C8m (A10, for C7.3b's src/physics/display.js): displayMoves (display.js:46), the display's movement for the AI, which decide and
// showOff call (ai.js:4591, :4907). The rest of display.js is C7.3b's (IntentDisplay.cs). Strafe and running are keys the census has as able
// to hold undefined: each write is logged (JsKeyLogs.JsSet), as the AI's writers do; move and faceAt are createFighter's literal's.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class DisplayFns
    {
        /// <summary>
        /// display.js:46 displayMoves(world, fighter, opponent): the display's movement (fighter.move, faceAt): a chest-beat stands where he is; a
        /// strut walks across in front of his man, turned `turn` off him, at `pace` of his footwork, turning back the other way halfway.
        /// </summary>
        public static void DisplayMoves(World world, Fighter fighter, Fighter opponent)
        {
            Display display = fighter.Display;
            // (STYLES[fighter.style].display[display.kind]: read before anything is written, as the source reads it, and throwing where it
            // throws; the beat's is not used after.)
            StyleDisplay displays = Arms.StyleOf(world.Tables, fighter.Style).Display;
            if (display.Kind == "beat") _ = displays.Beat;
            StyleDisplayStrut strut = display.Kind == "strut" ? displays.Strut : null;
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
            if (display.Kind == "beat")
            {
                fighter.Move = 0;
                return;
            }
            double back = display.T > display.Seconds / 2 ? -1 : 1;
            double[] from = Fighters.Point(fighter.X, P.Pelvis);
            double[] to = Fighters.Point(opponent.X, P.Pelvis);
            double toward = JsMath.Atan2(-(to[2] - from[2]), to[0] - from[0]);
            double heading = toward + display.Side * back * N(strut.Turn);
            double[] way = Yaw.Rotate(new double[] { 3, 0, 0 }, heading);
            fighter.FaceAt = new FaceAt { At = new[] { from[0] + way[0], from[1], from[2] + way[2] }, Until = world.Time + 0.2 };
            fighter.Move = N(strut.Pace);
        }
    }
}
