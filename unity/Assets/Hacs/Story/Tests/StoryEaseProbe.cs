// A probe, not a proof (Explicit): how the men of Dunnottar's first minute stand, from the simulation alone. For the motion lane's pictures.
using System;
using System.Globalization;
using System.Text;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryEaseProbe
    {
        [Test, Explicit]
        public void HowTheMenOfTheFirstMinuteStand()
        {
            StoryLevel level = StorySeaTests.LevelOnce.Value;
            var stage = new StoryStage(StoryFiles.Tables, level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage);
            var text = new StringBuilder();
            World world = stage.World;
            Fighter me = world.Fighters[0];
            double seconds = double.Parse(Environment.GetEnvironmentVariable("HACS_SECONDS") ?? "8", CultureInfo.InvariantCulture);
            for (double t = 0; t < seconds; t += 0.25)
            {
                Hacs.Sim.Engine.Sim.Advance(world, 0.25, stage.Thinker(run, null));
                foreach (Fighter man in world.Fighters)
                {
                    double apart = Math.Sqrt(Math.Pow(man.X[P.Pelvis * 3] - me.X[P.Pelvis * 3], 2) + Math.Pow(man.X[P.Pelvis * 3 + 2] - me.X[P.Pelvis * 3 + 2], 2));
                    if (apart > 12) continue;
                    text.Append(world.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(man.Id).Append(',').Append(man.Weapon?.Kind).Append(',').Append(man.State).Append(',')
                        .Append(StageCalm.AtEase(man).ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append((man.Carry ?? 0).ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                        .Append(man.Move.ToString(CultureInfo.InvariantCulture)).Append(',').Append(man.Yaw.ToString("0.000", CultureInfo.InvariantCulture)).Append(',').Append(((double)man.Body.HeightM).ToString("0.000", CultureInfo.InvariantCulture))
                        .Append(',').Append((man.Intent?.Stance?.Crouch ?? -1).ToString("0.000", CultureInfo.InvariantCulture)).Append(',').Append((man.Intent?.Dip ?? 0).ToString("0.000", CultureInfo.InvariantCulture))
                        .Append(',').Append((man.Intent?.Lean ?? 0).ToString("0.000", CultureInfo.InvariantCulture));
                    for (int i = 0; i < 45; i++) text.Append(',').Append(man.X[i].ToString("0.0000", CultureInfo.InvariantCulture));
                    for (int p = 0; p < 15; p++) for (int k = 0; k < 3; k++) text.Append(',').Append(man.Desired != null ? man.Desired[p][k].ToString("0.0000", CultureInfo.InvariantCulture) : "0");
                    foreach (double v in new[] { man.Lift ?? 0, man.Targets[P.Pelvis][1], man.Targets[P.LFoot][1], man.Targets[P.RFoot][1], man.Feet.L.Floor ?? -99, man.Feet.R.Floor ?? -99, man.MotorScale, man.Stamina, man.Root[0], man.Root[1] })
                        text.Append(',').Append(v.ToString("0.0000", CultureInfo.InvariantCulture));
                    text.Append('\n');
                }
            }
            string to = Environment.GetEnvironmentVariable("HACS_DUMP_OUT");
            if (to != null) System.IO.File.WriteAllText(to, text.ToString());
            TestContext.Out.WriteLine(text.Length + " characters");
        }
    }
}
