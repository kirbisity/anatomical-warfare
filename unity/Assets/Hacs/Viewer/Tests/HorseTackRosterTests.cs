using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// GV-UNITS N2: every custom-battle horse wears its tack. The roster's templates (Resources/hacs-horsetack-roster.bytes, Viewer/Editor/Bake~/horsetack-roster.mjs)
    /// against the custom battle's own units (CustomBattles.CustomUnitsOf, each unit's men on horse, every coat of the breed, every seed, both corners), the pilot fights'
    /// horses still drawn with their own baked models, and a template made a pilot's horse drawing what the pilot's own model draws.
    /// </summary>
    public class HorseTackRosterTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static TackFile _pilots, _roster;
        private static TackFile Pilots() => _pilots ??= TackFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-horsetack.bytes")));
        private static TackFile Roster() => _roster ??= TackFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-horsetack-roster.bytes")));

        private sealed class Mount { public string Breed, Barding, Style, Unit; public int Men; }

        /// <summary>The (breed, barding, style) of every man on horse of every custom-battle unit (the first twelve men of each), as the sim's MountOf has them.</summary>
        private static List<Mount> RosterMounts(out Tables t)
        {
            LiveHostData data = CSharpSim.Data;
            t = data.T;
            var factions = new FactionBook(t, FactionsTables.Load());
            var roster = new RosterCards(t, factions, RosterCardsTables.Load(), data.ReadData);
            var themes = new ArmyThemes(t, ArmyThemesTables.Load());
            var cast = new CastMakers(t, CastTables.Load());
            var scenarios = new Scenarios(t, cast, ScenariosTables.Load(), themes);
            var cost = new ArmyCost(t, ArmyCostTables.Load());
            var muster = new Muster(t, factions, scenarios, themes, MusterTables.Load());
            var armies = new RandomArmy(t, factions, roster, scenarios, cost, themes, muster, RandomArmyTables.Load());
            var editor = new UnitEditor(t, cost, cast, UnitEditTables.Load());
            var custom = new CustomBattles(t, factions, roster, scenarios, cost, themes, muster, armies, editor, CustomBattleTables.Load());
            var memo = new MemoTables();
            var mounts = new Dictionary<string, Mount>();
            foreach (CustomFaction faction in custom.CustomFactions())
                foreach (SetupUnit unit in custom.CustomUnitsOf(faction.Key))
                {
                    if (!unit.Mounted) continue;
                    for (int i = 0; i < 12; i++)
                    {
                        BodyInputs inputs;
                        // (a unit the C# cannot make yet, NotPortedException, is left out here as UnitSheets leaves it out; the JS bake saw every unit)
                        try { inputs = unit.MakeAt(i); }
                        catch (NotPortedException) { break; }
                        if (!HorsesFns.IsMounted(t, memo, inputs)) continue;
                        MountKit kit = HorsesFns.MountOf(t, memo, inputs);
                        if (kit == null || JsObj.At(t.Horses.Horses, kit.Breed) == null) continue; // (a robot dog: no tack)
                        string style = kit.Barding == "plate" ? kit.Finish?.Style ?? "" : "";
                        string key = kit.Breed + "|" + kit.Barding + "|" + style;
                        if (!mounts.TryGetValue(key, out Mount m)) mounts[key] = m = new Mount { Breed = kit.Breed, Barding = kit.Barding, Style = style, Unit = unit.Id };
                        m.Men++;
                    }
                }
            return new List<Mount>(mounts.Values);
        }

        private static HorseInfo Horse(string breed, string barding, string style, string coat, int id, string corner) =>
            new HorseInfo { Id = id, Breed = breed, Barding = barding, CoatText = coat, Corner = corner, FinishStyle = style ?? "", Finished = true, HasPose = true };

        [Test]
        public void EveryCustomBattleHorseResolvesToTack_EveryCoatSeedAndCorner()
        {
            List<Mount> mounts = RosterMounts(out Tables t);
            Assert.GreaterOrEqual(mounts.Count, 10, "the roster's looks on horse");
            var tack = new HorseTackRenderer(Pilots(), null, Roster());
            int horses = 0, derived = 0;
            var missing = new List<string>();
            foreach (Mount m in mounts)
            {
                IBreed breed = HorsesFns.BreedOf(t, m.Breed);
                foreach (string corner in new[] { "red", "blue" })
                    foreach (string coat in breed.Coats)
                    {
                        var seeds = new HashSet<int>();
                        // (ids enough to give every seed of the breed and coat: horseSeed is 1 + a hash mod 12)
                        for (int id = 0; id < 400 && seeds.Count < HorseCoats.Variety; id++)
                        {
                            int seed = HorseCoats.Seed(id, m.Breed, coat);
                            if (!seeds.Add(seed)) continue;
                            HorseInfo h = Horse(m.Breed, m.Barding, m.Style, coat, id, corner);
                            TackModel model = tack.ModelOf(h);
                            horses++;
                            if (model == null) { missing.Add(m.Breed + "/" + m.Barding + "/" + m.Style + " " + coat + " seed " + seed + " " + corner + " (" + m.Unit + ")"); continue; }
                            if (Pilots().Find(model.Key) == null) derived++;
                            Assert.IsFalse(model.Template, "a model drawn is never the template itself");
                            Assert.IsTrue(model.ManeHidden || model.Tufts == 17, "the mane's tufts");
                            Assert.Greater(model.Pieces.Length, 6, "saddle, bridle, stirrups at least");
                        }
                        Assert.AreEqual(HorseCoats.Variety, seeds.Count, m.Breed + " " + coat + ": every seed tried");
                    }
            }
            Assert.IsEmpty(missing, missing.Count + " of " + horses + " horses with no tack: " + string.Join("; ", missing.GetRange(0, Math.Min(8, missing.Count))));
            Assert.Greater(derived, horses / 2, "the custom battle's horses come from the templates");
            Debug.Log("[N2] " + mounts.Count + " looks, " + horses + " horses, " + derived + " from templates");
        }

        [Test]
        public void ThePilotHorsesKeepTheirOwnBakedModels()
        {
            var tack = new HorseTackRenderer(Pilots(), null, Roster());
            int pilots = 0;
            foreach (string name in new[] { "mounted", "sarhu60" })
            {
                var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", name + ".bytes"));
                for (int i = 0; i < source.FighterCount; i++)
                {
                    HorseInfo h = source.Fighter(i).Horse;
                    if (h == null || h.Robot) continue;
                    string coat = h.CoatText ?? "";
                    int seed = HorseCoats.Seed(h.Id, h.Breed, coat);
                    bool caparison = HorseCoats.Caparison(h.Caparison, h.Breed, h.Barding, seed);
                    string style = h.Barding == "plate" ? (string.IsNullOrEmpty(h.FinishStyle) ? "plain" : h.FinishStyle) : null;
                    TackModel own = Pilots().Find(TackFile.KeyOf(h.Breed, h.Barding, style, coat, seed, caparison, h.Corner));
                    Assert.NotNull(own, name + " " + i);
                    Assert.AreSame(own, tack.ModelOf(h), name + " " + i + ": the pilot's own model, not a template's");
                    pilots++;
                }
            }
            Assert.Greater(pilots, 2);
        }

        [Test]
        public void ATemplateMadeAPilotsHorseDrawsWhatThePilotsModelDraws()
        {
            // every pilot model whose look the roster has: the template made its coat, seed and corner gives its pieces and numbers
            int compared = 0;
            foreach (TackModel own in Pilots().Models)
            {
                string[] k = own.Key.Split('|'); // breed, barding, style, coat, seed, caparison, detail, corner, base
                string style = k[2] == "-" ? null : k[2];
                TackModel template = Roster().Find(TackFile.SeedlessKeyOf(k[0], k[1], style, k[5] == "c"));
                if (template == null) continue;
                int rgb = Convert.ToInt32(k[3].Substring(1), 16);
                TackModel made = TackFile.Derive(template, own.Key, rgb, int.Parse(k[4]), k[7] == "-" ? "" : k[7]);
                Assert.AreEqual(own.Flags & ~4, made.Flags & ~4, own.Key + " flags");
                Assert.AreEqual(own.Numbers.Length, made.Numbers.Length, own.Key);
                // (a pilot's withers are its replay's float32, the template's the breed's double: the same to 1e-7 of their size)
                for (int n = 0; n < own.Numbers.Length; n++) Assert.AreEqual(own.Numbers[n], made.Numbers[n], 1e-6 * Math.Max(1, Math.Abs(own.Numbers[n])), own.Key + " number " + n);
                // (a caparisoned template has its trapper as one more piece, last)
                int extra = made.Trapper ? 1 : 0;
                Assert.AreEqual(own.Pieces.Length + extra, made.Pieces.Length, own.Key + " pieces");
                for (int p = 0; p < own.Pieces.Length; p++)
                {
                    TackPiece a = own.Pieces[p], b = made.Pieces[p];
                    Assert.AreEqual(a.Part, b.Part);
                    Assert.AreEqual(a.Tile, b.Tile);
                    CollectionAssert.AreEqual(a.Indices, b.Indices, own.Key + " piece " + p);
                    for (int v = 0; v < a.Positions.Length; v++) Assert.AreEqual(a.Positions[v], b.Positions[v], 1e-5f, own.Key + " piece " + p + " position");
                    for (int v = 0; v < a.Colours.Length; v++) Assert.AreEqual(a.Colours[v], b.Colours[v], 1e-6f, own.Key + " piece " + p + " colour " + v);
                }
                compared++;
            }
            Assert.Greater(compared, 0, "a pilot horse of a roster look");
        }

        [Test]
        public void TheTemplatesAreSane_HairAndCornerRecolourAndTheTrapperHangs()
        {
            TackFile roster = Roster();
            Assert.Greater(roster.Models.Length, 10);
            foreach (TackModel m in roster.Models)
            {
                Assert.IsTrue(m.Template, m.Key);
                bool blues = false;
                foreach (TackPiece p in m.Pieces) blues |= p.BlueVertices.Length > 0;
                Assert.IsTrue(blues, m.Key + ": the saddle cloth is the corner's");
                // the saddle sits on the back: the body's soft pieces reach above the withers' bar, the stirrup leathers start at the saddle's bar
                double top = double.NegativeInfinity;
                foreach (TackPiece p in m.Pieces) if (p.Part == TackFile.Body) for (int v = 0; v < p.Vertices; v++) top = Math.Max(top, p.Positions[v * 3 + 1]);
                Assert.Greater(top, m.Bar(1), m.Key + ": the saddle over its bar");
                Assert.Less(top, m.Withers * 1.25, m.Key + ": nothing floats far over the back");
            }
            // a bare horse has hair (the forelock, the ridge) that takes its coat's mane
            TackModel bare = roster.Find(TackFile.SeedlessKeyOf("warhorse", "bare", null, false));
            Assert.NotNull(bare);
            TackModel grey = TackFile.Derive(bare, "grey", 0x9a9a96, 3, "red");
            HorseCoat coat = HorseCoats.Coat(0x9a9a96, 3);
            int hair = 0;
            for (int p = 0; p < bare.Pieces.Length; p++)
            {
                TackPiece t = bare.Pieces[p];
                if (t.Hair == null) continue;
                for (int v = 0; v < t.Vertices; v++)
                    if (t.Hair[v] == 1) { Assert.AreEqual((float)coat.Mane[0], grey.Pieces[p].Colours[v * 3]); hair++; }
            }
            Assert.Greater(hair, 20, "the forelock's and the ridge's vertices");
            Assert.AreEqual(coat.Mane[0], grey.ManeColour(0));
            Assert.AreNotEqual(0, grey.ManeSide);
            // the caparisoned destrier: its trapper is cloth in the corner's colour, hung down from the barrel's top on both sides
            TackModel caparisoned = roster.Find(TackFile.SeedlessKeyOf("destrier", "bare", null, true));
            Assert.NotNull(caparisoned);
            Assert.IsTrue(caparisoned.Trapper);
            TackPiece trapper = caparisoned.Pieces[caparisoned.Pieces.Length - 1];
            Assert.AreEqual(9 * 5 * 2, trapper.Vertices);
            // (one white cloth the viewer colours, the page's fold shade only, no gold hem; at rest its hem even)
            Assert.AreEqual("trapper", trapper.Tile);
            Assert.AreEqual(0, trapper.BlueVertices.Length);
            for (int v = 0; v < trapper.Vertices; v++) Assert.GreaterOrEqual(trapper.Colours[v * 3 + 2], 0.9f, "white cloth");
            float pivotY = trapper.Positions[1], hemY = trapper.Positions[4 * 3 + 1];
            for (int c = 1; c < 18; c++)
            {
                // the hem levelled on each side (the page's alternating drops taken out)
                float hem = trapper.Positions[(c * 5 + 4) * 3 + 1], before = trapper.Positions[((c - 1) * 5 + 4) * 3 + 1];
                if (c != 9) Assert.AreEqual(before, hem, 0.002f, "an even hem, column " + c);
            }
            Assert.Greater(pivotY - hemY, 0.3f * (float)caparisoned.Withers, "it hangs down the horse's side");
        }
    }
}
