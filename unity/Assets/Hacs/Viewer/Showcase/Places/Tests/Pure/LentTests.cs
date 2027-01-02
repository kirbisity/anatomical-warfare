using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>What a story borrows of the shared settings is given back as one (Lent), and it borrows in no other way.</summary>
    public class LentTests
    {
        [Test]
        public void AStorysNightGivesTheCoastItsOwnNightBack()
        {
            PlaceWeatherLook own = PlaceWeatherLook.Nights["hospitallerFort"];
            Assert.That(own, Is.SameAs(PlaceWeatherLook.CoastNight));
            bool storm = PlaceWeatherLook.StormNights.ContainsKey("hospitallerFort");
            string hour = PlaceHours.Hour;
            var lent = new Lent();
            // (two runs, the second begun from the first with no menu between)
            for (int run = 0; run < 2; run++)
            {
                lent.GiveBack();
                lent.Row(PlaceWeatherLook.Nights, "hospitallerFort", PlaceWeatherLook.BlueHour.Copy());
                lent.Row(PlaceWeatherLook.StormNights, "hospitallerFort", PlaceWeatherLook.SeaSiege);
                lent.Put(() => PlaceHours.Hour, v => PlaceHours.Hour = v, "night");
                lent.Put(() => PlaceHours.Hour, v => PlaceHours.Hour = v, "dusk");
                Assert.That(PlaceWeatherLook.Nights["hospitallerFort"], Is.Not.SameAs(own));
                Assert.That(PlaceHours.Hour, Is.EqualTo("dusk"));
            }
            lent.GiveBack();
            lent.GiveBack();
            Assert.That(PlaceWeatherLook.Nights["hospitallerFort"], Is.SameAs(own));
            Assert.That(PlaceWeatherLook.StormNights.ContainsKey("hospitallerFort"), Is.EqualTo(storm));
            Assert.That(PlaceHours.Hour, Is.EqualTo(hour), "changed twice, back to the first");
            Assert.That(lent.Count, Is.Zero);
        }

        /// <summary>A setting of another class changed straight away in a story's own files is one that somebody must remember to put back: each goes through the loan.</summary>
        [Test]
        public void AStoryChangesNoSharedSettingButThroughItsLoan([Values("Player/Story/StoryHost.cs", "Player/Story/StoryLastNight.cs", "Viewer/Showcase/Places/GiwaNight.cs")] string file)
        {
            string at = TestContext.CurrentContext.TestDirectory;
            while (at != null && !Directory.Exists(Path.Combine(at, "unity", "Assets", "Hacs", "Player"))) at = Path.GetDirectoryName(at);
            if (at == null) Assert.Ignore("not run from the repository");
            var straight = new List<string>();
            foreach (string line in File.ReadAllLines(Path.Combine(at, "unity", "Assets", "Hacs", file.Replace('/', Path.DirectorySeparatorChar))))
            {
                string code = Regex.Replace(line, @"(^\s*//.*|\s//.*)$", "");
                // (a menu's own door and a run's own request are no settings of the picture)
                foreach (Match set in Regex.Matches(code, @"(v => )?\b([A-Z]\w+(\.[A-Z]\w+)+)(\[[^\]]*\])?\s*=(?![=>])"))
                    if (!set.Groups[1].Success && !Regex.IsMatch(set.Groups[2].Value, @"^(GameModeKeys\.|GameSession\.Current\.Request\.|StoryHost\.Settings$)")) straight.Add(line.Trim());
            }
            Assert.That(straight, Is.Empty);
        }
    }
}
