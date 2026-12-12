using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A6b: the body's input keys the world-0 corpus carries (scratchpad needs/c7-1-world0-body-keys.md) where the C# reads them, against the
    /// JS on the frozen source. `makes` (physics.js:390-394 weaponMakeFor, `inputs.makes?.[kind]`: Arms.MakesOf) through createFighter's
    /// arming: a JS plain object of weapon kind to make key, any kind, its keys in insertion order (a TableMap, as a shield's makes is),
    /// kept by normaliseInputs's spread by reference, and a fresh object in structuredClone's copy (BodyInputsClone). `aerobic` (body.js:1292
    /// `build?.aerobic ?? inputs.aerobic ?? ...`: Bodies.BuildBody) on the two level bosses and under a build that sets its own. `pistol`
    /// (outfits.js:4519 gearTraits, `!== undefined`: IOutfitInputs.Pistol), a weapon key, null and absent told apart. structuredClone of
    /// inputs that carry every key the corpus brought (BodyInputsClone).
    /// The JS's values are written beside each case, as `node` gave them on the source (`createFighter(raw, { id: 0, corner: 'red', x: 0,
    /// facing: 0, random: () =&gt; 0.5 }).weapon`, `buildBody(raw).aerobic`, `gearTraits(raw).pistol`).
    /// </summary>
    public class BodyInputKeysTests
    {
        private static Tables T => BodyFixture.T;

        private static BodyInputs With(BodyInputs a, params (string Key, object Value)[] changes) => BodyInputs.JsWith(a, changes);

        /// <summary>
        /// A JS plain object of weapon kind to make key, its keys in the order given (`{ matchlock: 'manchu', ... }`), read from its JSON as a
        /// table dictionary is (TableMap&lt;string&gt;.Read, as OutfitsFakes reads a shield's makes).
        /// </summary>
        private static TableMap<string> Makes(params (string Kind, string Make)[] entries)
        {
            var json = new List<string>();
            for (int i = 0; i < entries.Length; i++) json.Add("\"" + entries[i].Kind + "\":\"" + entries[i].Make + "\"");
            DataNode node = Data.Parse("{\"version\":1,\"value\":{" + string.Join(",", json) + "}}", "makes")["value"];   // (Data's envelope, as OutfitsFakes.Plain)
            return TableMap<string>.Read(node, new TableLinks(), (e, l) => e.IsNull ? null : e.Text());
        }

        /// <summary>`Object.entries(o)` of a JS plain object held as a TableMap, `key:value` in its order.</summary>
        private static string KeysOf(TableMap<string> map)
        {
            var keys = new List<string>();
            for (int i = 0; i < map.Count; i++) keys.Add(map.KeyAt(i) + ":" + map.ValueAt(i));
            return string.Join(",", keys);
        }

        // ---- makes (physics.js:390 weaponMakeFor) --------------------------------------------------------------------------------------------

        /// <summary>
        /// A man's own make by weapon kind before his kit's and his people's (cast.js:1149 orderMan's Plumb Line arquebus): PRESETS.matchlock (an
        /// ashigaru gunner) with `makes` of one kind, of two kinds (the other's make his for the other weapon), of the other kind only, of a make
        /// the weapon has no entry for. A make key the weapon lists is his; any other leaves the kit's and his people's, none here (the JS: null).
        /// </summary>
        [TestCase("none", "matchlock", null, null)]
        [TestCase("manchu", "matchlock", "matchlock:manchu", "manchu")]
        [TestCase("twoKinds", "matchlock", "flintlock:imperialArmy,matchlock:plumbLine", "plumbLine")]
        [TestCase("otherKindOnly", "matchlock", "flintlock:imperialArmy", null)]
        [TestCase("unknownMake", "matchlock", "matchlock:nope", null)]
        [TestCase("flintlockMan", "flintlock", "matchlock:manchu,flintlock:imperialArmy", "imperialArmy")]
        [TestCase("flintlockNone", "flintlock", null, null)]
        public void AMansOwnMakeIsHisByWeaponKind(string name, string style, string makes, string wantMake)
        {
            BodyInputs raw = With(T.Body.Presets["matchlock"], ("style", style));
            TableMap<string> given = null;
            if (makes != null)
            {
                var entries = new List<(string, string)>();
                foreach (string pair in makes.Split(',')) entries.Add((pair.Split(':')[0], pair.Split(':')[1])); // js-for-of
                given = Makes(entries.ToArray());
                // (Given as the object it is: the generated JsWith casts it to the field's type.)
                raw = With(raw, ("makes", (object)given));
            }
            var memo = new MemoTables();
            Fighter fighter = Fighters.CreateFighter(T, memo, raw, 0, "red", 0, 0, new Rng(1));
            Assert.That(fighter.Weapon?.Kind, Is.EqualTo(style), name + ": his weapon");
            Assert.That(fighter.Weapon.Make, Is.EqualTo(wantMake), name + ": weapon.make (the JS's)");
            if (wantMake != null) Assert.That(fighter.Weapon.Spec, Is.SameAs(memo.MadeSpecs[style + "/" + wantMake]), name + ": his weapon as that make (madeSpec)");
            // normaliseInputs's `{ ...DEFAULT_INPUTS, ...raw }`: `makes` is the raw's object itself, its keys in their order.
            object kept = fighter.Body.Inputs.Get("makes");
            if (given == null)
            {
                Assert.That(fighter.Body.Inputs.Has("makes"), Is.False, name + ": no makes key");
                return;
            }
            Assert.That(kept, Is.SameAs(given), name + ": body.inputs.makes is the raw's object (the spread keeps it by reference)");
            Assert.That(kept, Is.InstanceOf<TableMap<string>>(), name + ": a dictionary of make keys (TableMap: saved as an object row)");
            Assert.That(KeysOf((TableMap<string>)kept), Is.EqualTo(makes), name + ": its keys in insertion order");
        }

        /// <summary>structuredClone of inputs with `makes`: a fresh object, its keys and values the same in the same order.</summary>
        [Test]
        public void StructuredCloneCopiesMakesAsAFreshObject()
        {
            TableMap<string> makes = Makes(("flintlock", "imperialArmy"), ("matchlock", "plumbLine"));
            BodyInputs raw = With(T.Body.Presets["matchlock"], ("makes", (object)makes));
            BodyInputs copy = BodyInputsClone.Of(raw);
            object copied = copy.Get("makes");
            Assert.That(copied, Is.Not.Null.And.Not.SameAs(makes), "a fresh object");
            Assert.That(copied, Is.InstanceOf<TableMap<string>>(), "a dictionary of make keys (TableMap: saved as an object row)");
            Assert.That(KeysOf((TableMap<string>)copied), Is.EqualTo("flintlock:imperialArmy,matchlock:plumbLine"), "its keys and values in order");
            Assert.That(string.Join(",", copy.Keys), Is.EqualTo(string.Join(",", raw.Keys)), "the inputs' keys in order");
        }

        // ---- aerobic (body.js:1292) ------------------------------------------------------------------------------------------------------------

        /// <summary>levelmode/presets.js:182-187 LEVEL_PRESETS.noname (the cesspool's champion), as the source writes it.</summary>
        private static BodyInputs Noname() => BodyInputs.JsLiteral(
            ("name", "Noname"), ("style", "longsword"), ("sex", "male"), ("heightCm", 178.0), ("frame", "medium"), ("age", 24.0), ("exercise", 0.88), ("calories", 4800.0), ("skill", 0.9),
            ("outfit", BodyOutfit.JsLiteral(("kind", "scissor"), ("design", 4.0), ("courage", 1.0), ("balance", 2.5), ("poise", 0.6))), ("accessories", new string[0]),
            ("helmetOffOnDeath", true), ("relentless", true), ("aerobic", 2.0), ("temperament", BodyInputsTemperament.JsLiteral(("work", 1.4), ("burst", 1.3))),
            ("look", BodyLook.JsLiteral(("skinTone", "porcelain"), ("hairStyle", "long"), ("hairColor", "#16110d"), ("facialHair", "none"), ("eyeColor", "grey"))));

        /// <summary>levelmode/presets.js:198-202 LEVEL_PRESETS.vaelen (Lord Vaelen, the boss), as the source writes it.</summary>
        private static BodyInputs Vaelen() => BodyInputs.JsLiteral(
            ("name", "Lord Vaelen"), ("style", "warhammer"), ("sex", "male"), ("heightCm", 210.0), ("frame", "large"), ("age", 38.0), ("exercise", 0.35), ("calories", 5515.0), ("skill", 0.9),
            ("outfit", BodyOutfit.JsLiteral(("kind", "tournament"), ("design", 1.0), ("extraMass", 0.165), ("balance", 1.5), ("poise", 0.5))), ("accessories", new string[0]),
            ("relentless", true), ("aerobic", 1.8),
            ("look", BodyLook.JsLiteral(("skinTone", "light"), ("hairStyle", "buzz"), ("hairColor", "#1c1c20"), ("facialHair", "beard"), ("eyeColor", "grey"))));

        private static string Bits(double? x) => x.HasValue ? BitConverter.DoubleToInt64Bits(x.Value).ToString("x16") : "null";

        /// <summary>
        /// `build?.aerobic ?? inputs.aerobic ?? clamp(...)` times his own weight's share of what he carries (no pack: 1): a level boss's own wind
        /// (presets.js:184 noname 2, :200 vaelen 1.8). The JS's `buildBody(LEVEL_PRESETS.x).aerobic`: 2 (4000000000000000), 1.8 (3ffccccccccccccd);
        /// noname without the key, his trained wind: 0.978 (3fef4bc6a7ef9db2).
        /// </summary>
        [Test]
        public void TheLevelBossesWindIsTheirOwn()
        {
            Assert.That(Bits(BodyFixture.Build(Noname()).Aerobic), Is.EqualTo("4000000000000000"), "noname: inputs.aerobic 2");
            Assert.That(Bits(BodyFixture.Build(Vaelen()).Aerobic), Is.EqualTo("3ffccccccccccccd"), "vaelen: inputs.aerobic 1.8");
            // (Without the key, his trained wind, the source's chain through the ageing's `**`: the body golden's tolerance, BodyFixture.)
            BodyInputs without = BodyInputs.JsWith(Noname());
            without.JsDelete("aerobic");
            double trained = BitConverter.Int64BitsToDouble(0x3fef4bc6a7ef9db2);
            Assert.That(BodyFixture.Build(without).Aerobic, Is.EqualTo(trained).Within(1e-9 * trained), "noname without the key: his trained wind, the JS's 0.978");
        }

        /// <summary>
        /// A build that sets its own (body.js:997 PRESETS.humanoid, a battery: build.aerobic 1.1) still wins over the inputs': the JS's
        /// `buildBody({ ...PRESETS.humanoid, aerobic: 2 }).aerobic` is 1.1 (3ff199999999999a), and with `aerobic: null` too.
        /// </summary>
        [Test]
        public void ABuildsOwnWindWinsOverTheInputs()
        {
            BodyInputs humanoid = T.Body.Presets["humanoid"];
            Assert.That(Bits(BodyFixture.Build(With(humanoid, ("aerobic", 2.0))).Aerobic), Is.EqualTo("3ff199999999999a"), "build.aerobic 1.1 over inputs.aerobic 2");
            Assert.That(Bits(BodyFixture.Build(With(humanoid, ("aerobic", (object)null))).Aerobic), Is.EqualTo("3ff199999999999a"), "build.aerobic 1.1, inputs.aerobic null");
        }

        // ---- pod (doctrine.js:144 doctrineOfInputs) --------------------------------------------------------------------------------------

        /// <summary>
        /// `inputs?.doctrine ?? (inputs?.pod ? 'pods' : null)`: a man of a pod (cast.js:1149 ORDER_PODS) is of the pods' doctrine; an empty pod
        /// or none, of none (DoctrineFns.InputsPodOf). The JS (`doctrineOfInputs({ pod })`): 'pods', 'pods', null, null.
        /// </summary>
        [TestCase("beta", "pods")]
        [TestCase("deltaShot", "pods")]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void AManOfAPodIsOfThePodsDoctrine(string pod, string want)
        {
            BodyInputs inputs = pod == null ? new BodyInputs() : BodyInputs.JsLiteral(("pod", pod));
            Assert.That(DoctrineFns.DoctrineOfInputs(inputs), Is.EqualTo(want), "doctrineOfInputs({ pod: '" + pod + "' })");
        }

        /// <summary>
        /// B-CEN: his army's `doctrine` (randomarmy.js:133 rankMan, ARMIES.optimal's 'pods') before his pod's, by `??`: a doctrine of his army's
        /// wins, null or absent falls to the pod, and '' (not nullish) is his. The JS (`doctrineOfInputs(inputs)`) for each case below.
        /// </summary>
        [TestCase("pods", null, "pods")]
        [TestCase("drill", "beta", "drill")]
        [TestCase(null, "beta", "pods")]
        [TestCase(null, null, null)]
        [TestCase("", "beta", "")]
        public void HisArmysDoctrineComesBeforeHisPods(string doctrine, string pod, string want)
        {
            var keys = new System.Collections.Generic.List<(string, object)> { ("doctrine", doctrine) };
            if (pod != null) keys.Add(("pod", pod));
            Assert.That(DoctrineFns.DoctrineOfInputs(BodyInputs.JsLiteral(keys.ToArray())), Is.EqualTo(want), "doctrineOfInputs({ doctrine: " + doctrine + ", pod: " + pod + " })");
        }

        // ---- pistol (outfits.js:4519 gearTraits) -----------------------------------------------------------------------------------------

        /// <summary>
        /// `inputs.pistol !== undefined ? inputs.pistol : spec.pistol ?? null`: his own belt pistol (cast.js:1118-1126, the beta's and the
        /// pike's wheellock), none (null), or the kit's (absent, or a key holding undefined; no kit has one). The seam (IOutfitInputs.Pistol)
        /// keeps the three apart; the gear's pistol is his own, else none. The JS (`gearTraits({ ...PRESETS.knight, pistol }).pistol`):
        /// 'wheellockPistol', null, null, null.
        /// </summary>
        [Test]
        public void APistolIsHisOwnNoneOrTheKits()
        {
            BodyInputs knight = T.Body.Presets["knight"];
            var cases = new (string Name, BodyInputs Inputs, JsKind Seam, string Gear)[]
            {
                ("own", With(knight, ("pistol", JsValue.Of("wheellockPistol"))), JsKind.String, "wheellockPistol"),
                ("null", With(knight, ("pistol", JsValue.Null)), JsKind.Null, null),
                ("absent", knight, JsKind.Undefined, null),
                ("undefined", With(knight, ("pistol", JsValue.Undefined)), JsKind.Undefined, null),
            };
            for (int i = 0; i < cases.Length; i++)
            {
                (string name, BodyInputs inputs, JsKind seam, string gear) = cases[i];
                JsValue read = ((IOutfitInputs)inputs).Pistol;
                Assert.That(read.Kind, Is.EqualTo(seam), name + ": inputs.pistol at the seam");
                if (seam == JsKind.String) Assert.That(read.Text, Is.EqualTo(gear), name + ": the weapon key");
                Assert.That(BodyFixture.Build(inputs).Gear.Pistol, Is.EqualTo(gear), name + ": gear.pistol (the JS's)");
            }
        }

        // ---- structuredClone (BodyInputsClone) ------------------------------------------------------------------------------------------------

        /// <summary>
        /// structuredClone of inputs that carry every key the world-0 corpus brought (noname's, with the order's `pod`, `makes`, `pistol`, kirbis's
        /// `facialHair` and the look's `hairNatural` and `faceId`): each key kept, in its place, with its value; `makes`, `temperament` and the look
        /// fresh objects with their own keys in order. A pistol held as null stays null (not absent).
        /// </summary>
        [Test]
        public void StructuredCloneCarriesEveryKeyOfTheCorpus()
        {
            BodyInputs noname = Noname();
            TableMap<string> makes = Makes(("matchlock", "plumbLine"));
            BodyLook look = BodyLook.JsWith(noname.Look, ("hairNatural", "#16110d"), ("faceId", "pyFather"));
            BodyInputs raw = With(noname, ("pod", "beta"), ("makes", (object)makes), ("pistol", JsValue.Null), ("facialHair", "beard"), ("look", look));
            BodyInputs copy = BodyInputsClone.Of(raw);
            Assert.That(string.Join(",", copy.Keys), Is.EqualTo(string.Join(",", raw.Keys)), "the keys in order");
            Assert.That(copy.Pod, Is.EqualTo("beta"), "pod");
            Assert.That(copy.FacialHair, Is.EqualTo("beard"), "facialHair");
            Assert.That(copy.Relentless, Is.True, "relentless");
            Assert.That(copy.HelmetOffOnDeath, Is.True, "helmetOffOnDeath");
            Assert.That(Bits(copy.Aerobic), Is.EqualTo(Bits(2)), "aerobic");
            Assert.That(copy.Has("pistol") && copy.Pistol.Kind == JsKind.Null, Is.True, "pistol: null, kept");
            Assert.That(copy.Get("makes"), Is.Not.SameAs(makes), "makes: a fresh object");
            Assert.That(KeysOf((TableMap<string>)copy.Get("makes")), Is.EqualTo("matchlock:plumbLine"), "makes: its keys");
            Assert.That(copy.Temperament, Is.Not.Null.And.Not.SameAs(noname.Temperament), "temperament: a fresh object");
            Assert.That(string.Join(",", copy.Temperament.Keys), Is.EqualTo("work,burst"), "temperament: its keys");
            Assert.That(Bits(copy.Temperament.Work) + " " + Bits(copy.Temperament.Burst), Is.EqualTo(Bits(1.4) + " " + Bits(1.3)), "temperament: its numbers");
            Assert.That(copy.Temperament.Has("move"), Is.False, "temperament: no move (giveTemper fills it)");
            Assert.That(copy.Look, Is.Not.SameAs(look), "look: a fresh object");
            Assert.That(string.Join(",", copy.Look.Keys), Is.EqualTo(string.Join(",", look.Keys)), "look: its keys in order");
            Assert.That(copy.Look.HairNatural + " " + copy.Look.FaceId, Is.EqualTo("#16110d pyFather"), "look: hairNatural and faceId");
        }
    }
}
