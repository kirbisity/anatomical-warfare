// Slice U-PLACEFX: the soft ground and fire points a fight's place holds, read out of the world as plain records the viewer may name
// (Engine/PlaceFxViews.cs, Game/Host/PlaceFxReader.cs): agincourt's ploughed mud, nagashino's ford, Dunnottar's braziers and torches.
using System;
using System.IO;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class PlaceFxTests
    {
        private static PlaceFxView Of(string level) => PlaceFxReader.Of(LevelWorld0Tests.Run(level, 1).World, SoftPresets.Load());

        [Test]
        public void AgincourtReportsItsPloughedMud()
        {
            PlaceFxView fx = Of("agincourt");
            Assert.That(fx.Soft.Count, Is.EqualTo(1));
            SoftGroundView mud = fx.Soft[0];
            Assert.That(mud.Preset, Is.EqualTo("ploughed-mud"));
            Assert.That(mud.Surface, Is.EqualTo("mud"));
            Assert.That(mud.Ford, Is.False);
            Assert.That(mud.MinX, Is.LessThan(mud.MaxX));
            Assert.That(mud.MinZ, Is.LessThan(mud.MaxZ));
            Assert.That(mud.Ellipse, Is.False);
            Assert.That(fx.Fires.Count, Is.EqualTo(0));
        }

        [Test]
        public void NagashinoReportsItsFord()
        {
            PlaceFxView fx = Of("nagashino");
            Assert.That(fx.Soft.Count, Is.EqualTo(1));
            Assert.That(fx.Soft[0].Preset, Is.EqualTo("ford"));
            Assert.That(fx.Soft[0].Ford, Is.True);
            Assert.That(fx.Soft[0].Water, Is.GreaterThan(0f));
        }

        [Test]
        public void ThePresetKeyIsEmptyForAnAreaWithNumbersOfItsOwn()
        {
            Soft own = SoftPresets.Load().Of("mud", new[] { -1.0, 1.0 }, new[] { -2.0, 2.0 });
            own.Depth = 0.5;
            Assert.That(SoftPresets.Load().NameOf(own), Is.EqualTo(""));
            own.Depth = 0.12;
            Assert.That(SoftPresets.Load().NameOf(own), Is.EqualTo("mud"));
        }

        [Test]
        public void TheAreaIsInUnityAxesTheSimsZNegated()
        {
            World world = LevelWorld0Tests.Run("nagashino", 1).World;
            Soft sim = world.Arena.Works.Soft[0];
            SoftGroundView view = PlaceFxReader.Of(world, null).Soft[0];
            Assert.That(view.Preset, Is.EqualTo(""), "no presets given, no key");
            Assert.That(view.MinZ, Is.EqualTo((float)-sim.Z[1]));
            Assert.That(view.MaxZ, Is.EqualTo((float)-sim.Z[0]));
            Assert.That(view.MinX, Is.EqualTo((float)sim.X[0]));
        }

        [Test]
        public void DunnottarReportsItsBraziersAndTorches()
        {
            // (the stage's def alone: its world needs the level cast, not ported)
            var list = new System.Collections.Generic.List<FirePointView>();
            PlaceFxReader.AddFires(LevelHarness.Dunnottar, list);
            PlaceFxView fx = new PlaceFxView(new System.Collections.Generic.List<SoftGroundView>(), list);
            int braziers = 0, torches = 0;
            for (int i = 0; i < fx.Fires.Count; i++)
            {
                if (fx.Fires[i].Kind == "brazier") braziers++;
                else if (fx.Fires[i].Kind == "torch") torches++;
                else Assert.Fail("a fire of kind " + fx.Fires[i].Kind);
                Assert.That(fx.Fires[i].Section, Is.Not.Empty);
            }
            Assert.That(braziers, Is.GreaterThan(0));
            Assert.That(torches, Is.GreaterThan(0));
        }

        [Test]
        public void NoWorldHasNoPlaceFx()
        {
            PlaceFxView fx = PlaceFxReader.Of(null, null);
            Assert.That(fx.Soft.Count, Is.EqualTo(0));
            Assert.That(fx.Fires.Count, Is.EqualTo(0));
        }
    }
}
