using Hacs.Viewer.Env;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // (12-21) The page's sun over its sky on level ground (EnvAir.SunOverSky), the balance the director keeps where its probe takes the open air's dome.
    // No Unity: runs in dotnet (unity/dotnet-places) and in the editor.
    public class SunOverSkyTests
    {
        private static double Of(string level)
        {
            PlaceData d = PlaceLookResolver.ResolveLevel(level).Data;
            return EnvAir.SunOverSky(EnvAir.State(d.Day, d.Weather), d.Day.MeterSky ?? 1);
        }

        [Test]
        public void AClearHighSunOutshinesItsSkyAndAClosedSkyHasNoSun()
        {
            double canton = Of("canton"), pavia = Of("pavia"), sanyuanli = Of("sanyuanli");
            Assert.That(canton, Is.InRange(0.9, 1.6), "Canton's clear forenoon");
            Assert.That(pavia, Is.InRange(0.3, 0.9), "Pavia's mist");
            Assert.That(sanyuanli, Is.LessThan(0.1), "Sanyuanli's rain");
            Assert.That(canton, Is.GreaterThan(pavia));
        }
    }
}
