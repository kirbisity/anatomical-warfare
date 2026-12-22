using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>
    /// Every place, battle card, mode and custom weather keeps the look it had before the hour and the weather became settings (12-22): with neither picked, what each resolves to
    /// is, value for value, what it was at commit 6205a5273 (PlaceDefaults.txt, written by this test's own <see cref="Lines"/> there; HACS_WRITE_DEFAULTS=1 writes it again).
    /// Left out by the owner's calls: Pyongyang, moved to the open air's sky (PlaceHoursTests), and the one Jiangnan town with its two cards (CanalTownTests).
    /// </summary>
    public sealed class PlaceDefaultsTests
    {
        private static bool Moved(string key) => key != null && (key.StartsWith("pyongyang", StringComparison.Ordinal) || Hacs.Prefs.PlaceAlias.Of(key) == "canaltown");

        public static List<string> Lines()
        {
            var lines = new List<string>();
            void Add(string what, ResolvedLook r)
            {
                PlaceData d = r.Data;
                PlaceDeltas m = r.Deltas;
                var b = new StringBuilder(what);
                void N(string name, double v) => b.Append(' ').Append(name).Append('=').Append(v.ToString("G9", CultureInfo.InvariantCulture));
                b.Append(" family=").Append(r.Family).Append(" root=").Append(r.Root).Append(" source=").Append(d.Source).Append(" weather=").Append(d.WeatherName ?? "-").Append(" variant=").Append(d.Variant ?? "-");
                b.Append(" flags=").Append(r.IsRoot ? "R" : "").Append(r.Brought ? "B" : "").Append(r.OwnWeather ? "O" : "").Append(d.Open ? "A" : "").Append(d.Night ? "N" : "").Append(d.HasSun ? "S" : "");
                N("sunAz", d.SunAzimuth); N("sunEl", d.SunElevation); N("vis", d.Visibility); N("haze", d.HazeHeight); N("ev", d.Ev); N("con", d.Contrast); N("sat", d.Saturation); N("warm", d.Warmth);
                N("cover", d.Cover); N("lid", d.Lid); N("wet", d.Wet); N("snow", d.Snow); N("meter", d.MeterStops);
                b.Append(" fall=").Append(d.FallKind ?? "-");
                N("dEl", m.SunElevation); N("dAz", m.SunTurn); N("dSun", m.SunGain); N("dFog", m.FogGain); N("dEv", m.Ev);
                // (which finish the weather gives it, not its numbers: those are tuned)
                PlaceWeatherLook f = d.Source == PlaceSource.OpenAir && !r.IsRoot ? PlaceWeatherLook.For(r.Key, d.WeatherName, r.OwnWeather, r.Planned == PlaceFamilies.Dust, d.Night) : null;
                b.Append(" finish=").Append(f?.Name ?? "-");
                lines.Add(b.ToString());
            }
            foreach (string key in PlaceLevels.Keys)
            {
                if (Moved(key)) continue;
                Add("place " + key, PlaceLookResolver.Resolve(key));
                foreach (string weather in WeatherPresets.Keys(key)) Add("place " + key + "/" + weather, PlaceLookResolver.ResolvePreset(key, WeatherPresets.For(key, weather)));
            }
            foreach (LevelEntry level in PlaceLevels.Levels) if (!Moved(level.Scene)) Add("card " + level.Key, PlaceLookResolver.ResolveLevel(level.Key));
            foreach (ModeEntry mode in PlaceLevels.Modes) if (!Moved(mode.Place)) Add("mode " + mode.Key, PlaceLookResolver.ResolveMode(mode.Key));
            return lines;
        }

        private static string FilePath([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "PlaceDefaults.txt");

        [Test]
        public void EveryPlaceAndBattleCardKeepsItsLookWhenNoHourOrWeatherIsPicked()
        {
            List<string> now = Lines();
            if (Environment.GetEnvironmentVariable("HACS_WRITE_DEFAULTS") == "1") File.WriteAllText(FilePath(), string.Join("\n", now) + "\n");
            string[] before = File.ReadAllText(FilePath()).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            Assert.That(now.Count, Is.EqualTo(before.Length));
            Assert.That(now.Count, Is.GreaterThan(50));
            for (int i = 0; i < before.Length; i++) Assert.That(now[i], Is.EqualTo(before[i]));
        }
    }
}
