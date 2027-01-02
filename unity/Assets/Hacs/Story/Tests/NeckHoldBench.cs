using System;
using System.IO;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    [Explicit("a measurement: run by name")]
    public class NeckHoldBench
    {
        [Test]
        public void WhoTheyAre()
        {
            foreach (string story in new[] { "dunnottar", "lastnight" })
            {
                StoryLevel level = StoryLevel.Load(StoryFiles.Content, story);
                if (story == "lastnight") level.Settings.Player = level.Settings.Players[0].Preset;
                StoryPlace place = StoryPlace.Load(StoryFiles.Content, story);
                var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
                if (story == "lastnight") StoryRun.Begin(level, stage, "father"); else StoryRun.Begin(level, stage);
                Tables t = StoryFiles.Tables;
                foreach (Fighter f in stage.World.Fighters)
                {
                    if (f.Body?.Gear == null || f.Body.StrikeForce == null) { TestContext.Out.WriteLine("WHO " + f.Id + " has no gear"); continue; }
                    GapsView g = Gaps.GapsOf(t, f.Body.Gear);
                    var trunk = Arms.ProtectionAt(t, f.Body.Gear, "trunk");
                    TestContext.Out.WriteLine("WHO " + (f.Id == 0 ? "player" : place.Men[(int)f.Id - 1].Id) + " " + f.Body.Inputs.Outfit?.Kind + " mass " + f.Body.MassKg?.ToString("0") + "/" + f.Body.BodyMassKg?.ToString("0") + " style " + f.Style + " skill " + f.Body.Skill + " grap " + Grappling.GrapplingOf(t, f).ToString("0.00")
                        + " strike " + f.Body.StrikeForce[P.LHand].ToString("0") + " motor " + f.Body.MotorForce[P.LHand].ToString("0") + " elbow " + f.Body.MotorForce[P.LElbow].ToString("0") + " pelvis " + f.Body.MotorForce[P.Pelvis].ToString("0") + " aer " + f.Body.Aerobic?.ToString("0.00")
                        + " trunk " + trunk.Cut + "/" + trunk.Stuff + " closed " + string.Join(",", g.Closed ?? new string[0]) + " mail " + (g.Mail.Object is string[] z ? string.Join(",", z) : g.Mail.Kind == JsKind.String ? g.Mail.Text : "-") + " wide " + string.Join(",", g.Wide ?? new string[0]) + " under " + string.Join(",", f.Body.Gear.Under?.Zones ?? new string[0])
                        + " weapon " + f.Weapon?.Kind + " side " + f.Body.Gear.Sidearm + " hard " + NeckHold.Hard(t, f));
                }
            }
        }
    }
}
