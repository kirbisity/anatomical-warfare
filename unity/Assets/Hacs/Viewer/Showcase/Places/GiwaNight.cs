using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The town in its burnt state, for a story (12-25, The Last Night: the south quarter of Pyongyang the night after it burnt). A state of its own: while it is
    /// <see cref="On"/> the town's own drawing leaves the yards the story's file stands again (<see cref="GiwaPlace.Replaced"/>), no window is lit, no lantern burns
    /// and no house blazes (it burnt yesterday: smoke stands over it and no flame), and the place's night is this one's (<see cref="Burnt"/>). <see cref="Off"/> puts
    /// the siege's night back: the town's battles by day and by night are as they were.
    /// </summary>
    public static class GiwaNight
    {
        /// <summary>The town's things left to the story's own drawing while it is on; null when off.</summary>
        public static Func<TownSolid, bool> Leave { get; private set; }
        public static bool Is => Leave != null;
        /// <summary>The ground the story walks, in the town's plan (x0, x1, z0, z1): the town is drawn in full by the distance from it, not from the battle's square.</summary>
        public static double[] Walk { get; private set; }
        /// <summary>
        /// How far (m) past the walked ground the town stands in full, then as across-the-street, and throws shadows. Short: this night shows nothing past twenty metres but
        /// a roof line against the sky, and the only shadows are a torch's. Live knobs.
        /// </summary>
        public static double Full = 14, Middle = 45, Shadows = 12;

        /// <summary>The town's settings in this state, for a town moved <paramref name="shift"/> east in the picture (Unity x = plan x - shift, z = -plan z).</summary>
        public static KoreaTown.Settings Settings(double snow, double shift) => new KoreaTown.Settings
        {
            Snow = snow, Lit = 0, Lanterns = false, Sooted = true, Leave = Leave, Full = Full, Middle = Middle, Shadows = Shadows,
            Walk = Walk == null ? null : new[] { Walk[0] - shift, Walk[1] - shift, -Walk[3], -Walk[2] },
        };
        private const string Place = "pyongyangtown";
        /// <summary>The night's finish while the state is on: a static object, so the live tuner's knobs reach it (Places.GiwaNight.Night.Exposure=..., then retune). What is kept goes into <see cref="Burnt"/>.</summary>
        public static PlaceWeatherLook Night;
        /// <summary>The exposure key of the burnt night (EV over the finish's own: what the meter gave by the coals, 12-25) and a flake's light in it.</summary>
        public static float Key = 0.5f, FlakeLight = 0.2f;   // (the flake's light is ADDED here, WeatherFx.NightAdded: at 0.12 laid over, the flakes were black dots on the lit snow)
        private static float[] _flakes, _tracks;
        private static bool _added;
        /// <summary>
        /// A footprint in this night: its floor darker than by day (one of the searchers goes by them, and so must the player be able to) and its shade without the day
        /// sky's blue, for the light here is a coal's or a torch's. Live knobs; what the shared prints had is put back in <see cref="Off"/>.
        /// </summary>
        public static float PrintShade = 0.8f, PrintRelief = 0.8f, PrintCool = 0f;

        /// <summary>How high over the ground the sky's fill is taken while this night stands: over the eaves (3 m) and the ridges, in the open. NOT SEEN YET.</summary>
        public static float ProbeOver = 7f; public static int ProbeMan = 0;
        /// <summary>(12-26) How frozen the night's hung cloth is (the washing on its frame, the banners): half stiff. UNSEEN.</summary>
        public static float ClothFrost = 0.5f;
        /// <summary>The most light this night's open sky and haze may have (ShowcaseDirector.NightSkyMost, the sky lane's cap): the light of the horizon's own colour, so the
        /// sky toward the moon's place is dull ember red and nowhere white. Seen 12-26: neither the glare's switch nor the clouds' share took the white blot behind the wall's
        /// sentry; this is the next to try. NOT SEEN YET; live the knob ShowcaseDirector.NightSkyMost.</summary>
        public static float SkyMost = 0.04f;
        /// <summary>(12-26, seen from the yard and the wall) The sky near black overhead, the low cloud in the night's red: a town burning under its own smoke.</summary>
        public static float SkyOver = 0.12f, CloudLow = 0.6f;

        public static void On(DataNode file)
        {
            Leave = GiwaPlace.Replaced(file);
            Walk = GiwaPlace.Walked(file);
            PlaceWeatherLook.Nights[Place] = Night = Burnt();
            PlaceHours.ClosedSky = true;
            // (no moon behind this smoke: at the night's exposure the light's glare in the sky was a blown white disc over the west wall; and the sky's fill is taken
            // over the roofs, not under them: taken in the room he wakes in, 2.5 m over its floor, it halved the whole picture, the lane seen through the door too,
            // some 15 s after the start)
            ShowcaseDirector.NightGlareOff = 1f; ShowcaseDirector.ProbeOver = ProbeOver; ShowcaseDirector.ProbeMan = ProbeMan; ShowcaseLeaves.None = true; global::Hacs.Viewer.FlagCloths.Frost = ClothFrost; ShowcaseDirector.NightSkyMost = SkyMost; ShowcaseDirector.NightSkyOver = SkyOver; ShowcaseDirector.NightCloudLow = CloudLow;
            PlaceLookApplier.KeyFixed = Key;
            // (the shared snow's flakes by night are three quarters of white, a town's lamps on them; here nothing lights them and they read as stars: dark, small and few, as ash)
            // (kept once: a night begun again from the pause comes here without an Off, and its own values would be kept as the battles')
            if (_flakes == null) { _added = WeatherFx.NightAdded; }
            _flakes ??= new[] { WeatherFx.NightLight, WeatherFx.BigShare, WeatherFx.FarShare, WeatherFx.NearShare };
            TownPlan.Settings.Paths = GiwaPlace.Paths(file);
            _tracks ??= new[] { GroundTracks.Shade, GroundTracks.Relief, GroundTracks.Cool };
            GroundTracks.Shade = PrintShade; GroundTracks.Relief = PrintRelief; GroundTracks.Cool = PrintCool;
            WeatherFx.NightAdded = true;
            WeatherFx.NightLight = FlakeLight; WeatherFx.BigShare = 0.02f; WeatherFx.FarShare = 0.7f; WeatherFx.NearShare = 0.8f;
        }

        public static void Off()
        {
            Leave = null; Walk = null;
            PlaceWeatherLook.Nights[Place] = PlaceWeatherLook.SiegeNight;
            PlaceHours.ClosedSky = false;
            ShowcaseDirector.NightGlareOff = 0f; ShowcaseDirector.ProbeOver = 2.5f; ShowcaseDirector.ProbeMan = -1; ShowcaseLeaves.None = false; global::Hacs.Viewer.FlagCloths.Frost = 0f; ShowcaseDirector.NightSkyMost = 0f; ShowcaseDirector.NightSkyOver = 0f; ShowcaseDirector.NightCloudLow = 0f;
            PlaceLookApplier.KeyFixed = null;
            TownPlan.Settings.Paths = null;
            if (_tracks != null) { GroundTracks.Shade = _tracks[0]; GroundTracks.Relief = _tracks[1]; GroundTracks.Cool = _tracks[2]; _tracks = null; }
            if (_flakes != null) { WeatherFx.NightLight = _flakes[0]; WeatherFx.BigShare = _flakes[1]; WeatherFx.FarShare = _flakes[2]; WeatherFx.NearShare = _flakes[3]; WeatherFx.NightAdded = _added; _flakes = null; }
        }

        /// <summary>
        /// The night after the fire. FIRST VALUES, not yet seen in Unity. The siege's night taken down: no moon to speak of under the smoke, the sky hardly lighter than the
        /// roofs and without blue, no fill on walls or men (what is not near a fire is a shape), the colour left in the frame the coals' and a torch's. The coals bloom;
        /// the haze is not lit.
        /// </summary>
        public static PlaceWeatherLook Burnt()
        {
            PlaceWeatherLook night = PlaceWeatherLook.SiegeNight.Copy();
            night.Name = "burntnight";
            // (lead, 12-25, after the first build: the night is lifted by the exposure as a whole, a stop and a quarter (in force 0.05 to 1.30, ev -2.80 to
            // -1.55), and every fire held back by as much (x0.42: Torches and Glow here, the story's own Ember, Torch and Sky in StoryLastNight, PlaceKit.EmberGain),
            // so that a torch is the same shock on a picture one can read. Dark is what lies in shadow. NOT SEEN: set without the editor.)
            night.Exposure = 2.8f;                 // (the siege's 1.9 shows a street by the moon; here a street is seen by its fires)
            night.SunGain = 0.35f;                 // (the moon behind smoke: enough to part a roof from the sky, no shadow worth the name)
            night.FillGain *= 0.78f;   // (0.6 with the coals and torches right read half a step under the first look's snow: lead, 12-25) night.FigureFill = 1f;
            night.NightZenith = 0x070505; night.NightHorizon = 0x7a2a12;   // (the horizon a shade warm: a town still glowing under its smoke)
            night.NightHazeLight = 0.6f;
            night.Saturation = -24f; night.Contrast += 8f;   // (-8 left the snow a pure blue: lead, 12-25)
            night.Lift = 0f; night.FigureFill = 1.6f;   // (a trace of form in plaster and in a man's back; at 0.03 the lift is a grey veil)
            night.Lamps = 0f; night.Glow = 0.42f;
            night.Torches = 1.26f; night.TorchReach = 4.0f;
            night.Bloom = 0.7f; night.BloomThreshold = 0.9f; night.BloomScatter = 0.7f;
            night.HighlightsWarm = 1.0f; night.ShadowsCool = 0f;
            return night;
        }

        /// <summary>The smoke by night, unlit: near black with a little brown, so a bank is a darkness in front of what glows and never a grey sheet.</summary>
        public static Color Smoke = new Color(0.035f, 0.031f, 0.028f, 1f);
        /// <summary>
        /// The smoke where a bed of coals lights it from below: a dull dark red, far under the coals themselves and under the night's bloom. Without it the banks were
        /// black before black. A bank over a bed takes it whole in its foot; the one that has drifted off the bed (<see cref="DriftLit"/>) a third of it.
        /// </summary>
        public static Color SmokeLit = new Color(0.176f, 0.059f, 0.034f, 1f);   // (0.42, 0.14, 0.08 at exposure 1.25; x0.42 with the night lifted to 2.5: the smoke is unlit, its colour is emitted)
        public static float DriftLit = 0.35f;
        /// <summary>A bank's height against the file's box (its foot stays): low, under the eaves. And its sight against the file's: thin. Live knobs, taken when the air is next stood.</summary>
        public static float BankHigh = 0.8f, BankSight = 1.3f;

        /// <summary>
        /// The quarter's air, from the file: a low bank for each of its "smoke" boxes (those over a bed lit red in the foot), and a thin thread of smoke climbing from each
        /// bed of coals. <paramref name="at"/>: the file's plan (x, y, z) in the world. Nothing here is a light.
        /// </summary>
        public static int Air(FireFx fire, DataNode file, Func<double, double, double, Vector3> at)
        {
            int made = 0;
            if (file.Has("smoke"))
                foreach (DataNode box in file["smoke"].Items)
                {
                    double[] p = { box["at"][0].Number(), box["at"][1].Number() }, size = { box["size"][0].Number(), box["size"][1].Number() }, y = { box["y"][0].Number(), box["y"][1].Number() };
                    bool overBed = box["id"].Text().EndsWith("-reek");
                    double top = y[0] + (y[1] - y[0]) * BankHigh;
                    fire.AddBank(at(p[0], (y[0] + top) / 2, p[1]), new Vector3((float)size[0], (float)(top - y[0]), (float)size[1]), (float)box["sight"].Number() * BankSight, Smoke, overBed ? 1f : DriftLit, SmokeLit);
                    made++;
                }
            if (file.Has("dress"))
                foreach (DataNode piece in file["dress"].Items)
                {
                    if (piece["kind"].Text() != "embers" || !piece.Has("reek")) continue;
                    float reek = (float)piece["reek"].Number();
                    if (reek <= 0f) continue;
                    fire.AddPlace(at(piece["at"][0].Number(), piece["y"].Number() + 0.2, piece["at"][1].Number()), 0f, 0.22f + 0.2f * reek, new Color(Smoke.r, Smoke.g, Smoke.b, 0.4f));
                    made++;
                }
            return made;
        }
    }
}
