// src/physics.js:7973-8576 (slice C7.4a): the substep's contacts. Who can touch whom (all pairs in a small fight, a grid's
// candidates in a big one), what of a man can hit (his strikers), and a striker meeting a body, a shield or a blade.
// The rest of the slice's range is in Contacts.Bodies.cs (:8578-8752, bodies pushed apart and trodden on),
// Contacts.Crashes.cs (:8754-9154, bodies meeting) and Contacts.Blows.cs (:9156-9696, a blunt blow and what it does);
// the range ends at :9696, the end of pushBack: :9698 "Blades and points" (SEVER_PARTS :9704 on) is C7.4b's wound code.
// Calls into other slices' lines are placeholders in Contacts.Pending.cs.
//
// Module state: physics.js:8010-8014 (crowdHipX/Z, crowdBeyond, crowdNeighbours, contactGrid) and :8201 segmentPair are
// world.Engine.Physics's (EngineState.cs); :8147 handStrikerCache is a transparent memo, world.Memo.Contacts (ContactsMemo).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// physics.js:8128 strikerOf: `{ key, weapon, haft, bash, shin, a, b, pa, pb, radius, side, span }`, what of a man can hit.
    /// Made per substep by strikers() and never stored on the world, so not a census kind. `a`/`b` are particles; `pa`/`pb`,
    /// where set, the segment's ends (a blade's head and tip, a shield's face), else the particles'. Unset fields are JS undefined:
    /// null, false.
    /// </summary>
    public sealed class Striker
    {
        public string Key;
        public Weapon Weapon;
        public bool Haft;
        public bool Bash;
        public bool Shin;
        public int A;
        public int B;
        public double[] Pa;
        public double[] Pb;
        public double Radius;
        public string Side;
        /// <summary>The striking span along the weapon (physics/arts.js strikeSpan), m from the main hand: `[from, to]`.</summary>
        public double[] Span;
        // A blade's striker is a slot of the world's pool (PhysicsState.StrikerPool): its own arrays, laid again each time it is handed out.
        internal double[] OwnPa, OwnPb, OwnSpan;
    }

    /// <summary>physics.js:8320 closestBetween's `{ s, t, onFirst, onSecond }` (callers scale `t`, :8519).</summary>
    public sealed class Closest
    {
        public double S;
        public double T;
        public double[] OnFirst;
        public double[] OnSecond;
    }

    /// <summary>
    /// physics.js:8147 handStrikerCache: the two hand strikers by fist radius. A transparent memo (design 1.4, verdict C7.4a):
    /// strikers are never written (collideStriker and its callees only read them; strikers() copies the list before it
    /// replaces the left hand for a bash), stored or compared, so a fresh pair would do the same.
    /// </summary>
    public sealed class ContactsMemo
    {
        public readonly OrderedMap<double, List<Striker>> HandStrikers = new OrderedMap<double, List<Striker>>();
    }

    public static partial class Contacts
    {
        // physics.js:8361 REACH_MARGIN: ReachMargin, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs); IntentFns reads it too.

        // JS arithmetic on a number field that may be undefined (an optional table number): undefined is NaN.
        private static double N(double? x) => x ?? double.NaN;

        private static CfgWorld W(World world) => world.Tables.Config.World;

        /// <summary>physics.js:7973 collideFighters: the substep's contacts (Stepping's Contacts phase, :5159).</summary>
        public static void CollideFighters(World world, double h, double time, int substep = 0)
        {
            CfgWorld cfg = W(world);
            List<Fighter> fighters = world.Fighters;
            if (fighters.Count > cfg.Tiers.Full)
            {
                CollideCrowd(world, h, time, substep);
                return;
            }
            // Two bodies whose hips are further apart than a kick and a body can
            // span cannot touch: skip them. In a crowd most pairs are like that.
            int count = fighters.Count;
            var hips = new double[count][];
            for (int at = 0; at < count; at += 1) hips[at] = Fighters.Point(fighters[at].X, P.Pelvis);
            for (int at = 0; at < fighters.Count; at += 1) fighters[at].ReachBound = ReachBound(world, fighters[at]); // js-for-of
            // A weapon reaching past what a body can (a lance's point, ~2.8 m out) widens the range by as much:
            // otherwise its point could never meet a man before he was inside it.
            var beyond = new double[count];
            for (int at = 0; at < count; at += 1)
            {
                Fighter fighter = fighters[at];
                beyond[at] = fighter.Weapon != null && fighter.Weapon.Held ? Js.Max(0, (fighter.ReachBound ?? 0) - ReachMargin - cfg.BodyReach) : 0;
            }
            for (int a = 0; a < count; a += 1)
            {
                Fighter attacker = fighters[a];
                if (attacker.Dormant == true) continue;
                List<Striker> limbs = Strikers(world, attacker);
                for (int d = 0; d < count; d += 1)
                {
                    Fighter defender = fighters[d];
                    if (attacker == defender || !Near(cfg, fighters, hips, beyond, a, d)) continue;
                    // A man's blows meet his own side's men only when aimed at one (the player may strike anyone: control.js attackMark):
                    // drilled men in a line cut past each other (a stroke going astray into the man beside him wounded more of a close
                    // line than of the enemy: the user's call, 2026-11-23). Bodies still push.
                    if (attacker.Corner == defender.Corner && !(attacker.Punch != null && attacker.Punch.Target == defender.Id)) continue;
                    for (int k = 0; k < limbs.Count; k += 1) CollideStriker(world, attacker, defender, limbs[k], time, h); // js-for-of
                }
            }
            for (int first = 0; first < fighters.Count; first += 1)
            {
                for (int second = first + 1; second < fighters.Count; second += 1)
                {
                    if (!Near(cfg, fighters, hips, beyond, first, second)) continue;
                    PushApart(world, fighters[first], fighters[second]);
                    if (fighters[first].Corner != fighters[second].Corner) Wounding.ClashBlades(world, fighters[first], fighters[second]);
                }
            }
        }

        // physics.js:7986 `near`.
        private static bool Near(CfgWorld cfg, List<Fighter> fighters, double[][] hips, double[] beyond, int a, int b) =>
            fighters[a].Dormant != true && fighters[b].Dormant != true && JsMath.Hypot(hips[a][0] - hips[b][0], hips[a][2] - hips[b][2]) < cfg.ContactRange + beyond[a] + beyond[b];

        /// <summary>physics.js:8017 beyondBody: how far (m) the weapon he holds reaches past what a body can, as his last reachBound has it.</summary>
        private static double BeyondBody(CfgWorld cfg, Fighter fighter) =>
            fighter.Weapon != null && fighter.Weapon.Held ? Js.Max(0, (fighter.ReachBound ?? 0) - ReachMargin - cfg.BodyReach) : 0;

        /// <summary>
        /// physics.js:8026 collideCrowd: a big fight's contacts. Near pairs are found through a grid, in the same order as the
        /// all-pairs test of a small one; a proxy (posed, not simulated) touches nothing.
        /// </summary>
        private static void CollideCrowd(World world, double h, double time, int substep)
        {
            CfgWorld cfg = W(world);
            PhysicsState state = world.Engine.Physics;
            List<Fighter> bodies = state.Bodies;
            List<int> bodyIndex = state.BodyIndex;
            byte[] posed = state.Posed;
            byte[] stepEvery = state.StepEvery;
            List<Fighter> fighters = world.Fighters;
            int count = fighters.Count;
            if (state.CrowdHipX.Length < count)
            {
                state.CrowdHipX = new double[count * 2];
                state.CrowdHipZ = new double[count * 2];
                state.CrowdBeyond = new double[count * 2];
            }
            double[] hipX = state.CrowdHipX;
            double[] hipZ = state.CrowdHipZ;
            double[] beyond = state.CrowdBeyond;
            // (Only the bodies': a pose touches nothing, so nothing asks where its hips are or how far it reaches.)
            for (int at = 0; at < bodies.Count; at += 1)
            {
                int index = bodyIndex[at];
                if (posed[index] != 0) continue;
                Fighter fighter = bodies[at];
                hipX[index] = fighter.X[P.Pelvis * 3];
                hipZ[index] = fighter.X[P.Pelvis * 3 + 2];
                fighter.ReachBound = ReachBound(world, fighter);
                // A weapon reaching past what a body can (a lance's point, ~2.8 m out) widens the range by as much:
                // otherwise its point could never meet a man before he was inside it.
                beyond[index] = BeyondBody(cfg, fighter);
            }
            // Candidates once a step (the grid, its lookups and sorts were a tenth of
            // a big fight's step when made every substep); the exact range each substep.
            if (world.ContactCache == null || world.ContactCache.Time != world.Time || world.ContactCache.Count != count)
            {
                if (state.ContactGrid == null) state.ContactGrid = Timers.NewFloorGrid();
                FloorGrid grid = Timers.FillGrid(state.ContactGrid, fighters, cfg.ContactRange + cfg.ContactMargin);
                // (Its lists kept and refilled: footDown reads them, the step after, as they were left.)
                if (world.ContactCache == null)
                {
                    world.ContactCache = new ContactCache { Time = world.Time, Count = count, Near = new List<List<double>>() };
                    // physics.js:8054 `??=`, the key's first write
                }
                ContactCache cache = world.ContactCache;
                cache.Time = world.Time;
                cache.Count = count;
                // (`near.length = count`: cut short, or lengthened with holes the loop below fills.)
                if (cache.Near.Count > count) cache.Near.RemoveRange(count, cache.Near.Count - count);
                while (cache.Near.Count < count) cache.Near.Add(null);
                for (int index = 0; index < count; index += 1)
                {
                    if (cache.Near[index] == null) cache.Near[index] = new List<double>();
                    List<double> list = cache.Near[index];
                    if (fighters[index].Detail == "proxy") list.Clear();
                    else Timers.GridNear(grid, index, list);
                }
            }
            List<List<double>> candidates = world.ContactCache.Near;
            // Two coarse fighters move only on their substeps: they are tested then.
            double stride = CoarseStride(world);
            bool coarseSubstep = substep % stride == stride - 1;
            // In a big fight a hand or blade not striking (guarding, hanging) is
            // tested on every other substep; the strike in flight on every one.
            int idleEvery = FightTier(world) >= 3 ? 2 : 1;
            List<List<int>> neighbours = state.CrowdNeighbours;
            for (int at = 0; at < bodies.Count; at += 1)
            {
                int a = bodyIndex[at];
                while (neighbours.Count <= a) neighbours.Add(null);
                if (neighbours[a] == null) neighbours[a] = new List<int>();
                List<int> list = neighbours[a];
                list.Clear();
                if (posed[a] != 0) continue;
                List<double> mine = candidates[a];
                int everyA = stepEvery[a];
                bool steppingA = everyA != 0 && substep % everyA == everyA - 1;
                // (Among the grid's candidates: a long weapon's extra reach counts out to contactMargin.)
                for (int k = 0; k < mine.Count; k += 1)
                {
                    int b = (int)mine[k];
                    if (posed[b] != 0) continue;
                    if (!(JsMath.Pow(hipX[a] - hipX[b], 2) + JsMath.Pow(hipZ[a] - hipZ[b], 2) < JsMath.Pow(cfg.ContactRange + beyond[a] + beyond[b], 2))) continue;
                    // (On the substeps either of them moves: two coarse men's, an unseen pair's, every one with a man in full.)
                    int everyB = stepEvery[b];
                    if (coarseSubstep || steppingA || (everyB != 0 && substep % everyB == everyB - 1)) list.Add(b);
                }
            }
            for (int at = 0; at < bodies.Count; at += 1)
            {
                int a = bodyIndex[at];
                List<int> list = neighbours[a];
                if (list.Count == 0) continue;
                Fighter attacker = fighters[a];
                List<Striker> limbs = Strikers(world, attacker);
                // (An unseen man's on the substeps he moves on: one in two already, and not the even ones the others' are tested on.)
                bool idleTested = attacker.Detail == "unseen" ? stepEvery[a] != 0 && substep % stepEvery[a] == stepEvery[a] - 1 : substep % idleEvery == 0;
                for (int k = 0; k < list.Count; k += 1)
                {
                    Fighter defender = fighters[list[k]];
                    // (His own side's men only when aimed at: as above.)
                    if (attacker.Corner == defender.Corner && !(attacker.Punch != null && attacker.Punch.Target == defender.Id)) continue;
                    // With no strike in flight nothing of his is striking: on a substep the idle ones are not tested, none is.
                    if (!idleTested && attacker.Punch == null) continue;
                    for (int index = 0; index < limbs.Count; index += 1)
                    {
                        Striker striker = limbs[index];
                        // (Whether it strikes is asked only on the substeps it decides anything.)
                        if (idleTested || StrikingNow(attacker, striker)) CollideStriker(world, attacker, defender, striker, time, h);
                    }
                }
            }
            for (int at = 0; at < bodies.Count; at += 1)
            {
                int a = bodyIndex[at];
                List<int> list = neighbours[a];
                for (int k = 0; k < list.Count; k += 1)
                {
                    int b = list[k];
                    if (b <= a) continue;
                    PushApart(world, fighters[a], fighters[b]);
                    if (fighters[a].Corner != fighters[b].Corner) Wounding.ClashBlades(world, fighters[a], fighters[b]);
                }
            }
        }

        /// <summary>physics.js:8123 strikingNow: whether a striker is the one a strike in flight is made with (a blade's own stroke, or the punch's limb).</summary>
        private static bool StrikingNow(Fighter attacker, Striker striker) =>
            striker.Weapon != null ? Arms.StrokeOf(attacker, striker.Weapon) != null : attacker.Punch != null && attacker.Punch.Spec.Limb == striker.Key;

        /// <summary>physics.js:8128 strikerOf: a striker with every field set (unset ones undefined), so all strikers share one shape.</summary>
        private static Striker StrikerOf(string key, int a, int b, double radius, string side, Weapon weapon = null, bool haft = false, bool bash = false, bool shin = false, double[] pa = null, double[] pb = null, double[] span = null) =>
            new Striker { Key = key, Weapon = weapon, Haft = haft, Bash = bash, Shin = shin, A = a, B = b, Pa = pa, Pb = pb, Radius = radius, Side = side, Span = span };

        /// <summary>physics.js:8133 hasHaft: whether a weapon has a haft that strikes (WORLD.haft): a shaft at least `shortest` long between the hand and the head.</summary>
        public static bool HasHaft(Config config, WeaponSpec spec) =>
            spec.Rope == null && N(spec.StrikeFrom) < N(spec.Length) && N(spec.StrikeFrom) - config.World.Haft.From >= config.World.Haft.Shortest;

        /// <summary>physics.js:8138 strikerDistance: how far along a weapon (m from the main hand) a weapon striker is touched at `s` (0..1) of it: its haft, or its head.</summary>
        public static double StrikerDistance(Config config, Striker striker, double s)
        {
            WeaponSpec spec = striker.Weapon.Spec;
            if (striker.Haft) return config.World.Haft.From + s * (N(spec.StrikeFrom) - config.World.Haft.From);
            // (Its striking span: the head to the tip, or the pommel behind the hand for a blow with the hilt, physics/arts.js strikeSpan.)
            double from = striker.Span != null ? striker.Span[0] : N(spec.StrikeFrom);
            double to = striker.Span != null ? striker.Span[1] : N(spec.Length);
            return from + s * (to - from);
        }

        /// <summary>The next striker of the world's pool (made with its own arrays when the pool has none to give).</summary>
        private static Striker NextBladeStriker(PhysicsState physics)
        {
            if (physics.StrikerUsed == physics.StrikerPool.Count) physics.StrikerPool.Add(new Striker { OwnPa = new double[3], OwnPb = new double[3], OwnSpan = new double[2] });
            return physics.StrikerPool[physics.StrikerUsed++];
        }

        /// <summary>StrikerOf's fields on a pooled striker (every one set, as StrikerOf sets them).</summary>
        private static void LayBladeStriker(Striker s, string key, int hand, double radius, string side, Weapon weapon, bool haft, double[] pa, double[] pb, double[] span)
        {
            s.Key = key; s.Weapon = weapon; s.Haft = haft; s.Bash = false; s.Shin = false; s.A = hand; s.B = hand; s.Pa = pa; s.Pb = pb; s.Radius = radius; s.Side = side; s.Span = span;
        }

        /// <summary>physics.js:8148 handStrikers: the two hands as strikers, by fist radius (gloved or bare), made once.</summary>
        private static List<Striker> HandStrikers(World world, double fist)
        {
            OrderedMap<double, List<Striker>> cache = world.Memo.Contacts.HandStrikers;
            if (!cache.TryGetValue(fist, out List<Striker> hands)) hands = null;
            if (hands == null)
            {
                hands = new List<Striker> { StrikerOf("lHand", P.LHand, P.LHand, fist, "l"), StrikerOf("rHand", P.RHand, P.RHand, fist, "r") };
                cache[fist] = hands;
            }
            return hands;
        }

        /// <summary>
        /// GlovedFistsCached for his kit, as last answered when the kit is as it was: with no `gloves` of his own, the answer is the kit's kind and design's
        /// (the text by reference, the design by value), nothing else of his; a NaN design is never the same, and asks again.
        /// </summary>
        private static bool FistsGloved(World world, Fighter fighter)
        {
            IOutfitInputs inputs = fighter.Body.Inputs;
            if (inputs.Gloves.Kind == JsKind.Undefined)
            {
                Hacs.Sim.Body.BodyOutfit outfit = inputs.Outfit;
                string kind = outfit?.Kind;
                double design = outfit?.Design ?? 0;
                if (fighter.FistsKnown && ReferenceEquals(kind, fighter.FistsKind) && design == fighter.FistsDesign) return fighter.FistsGloved;
                bool gloved = Outfits.GlovedFistsCached(world.Tables, world.Memo, inputs, world.Engine.Physics.FistsSeen);
                fighter.FistsKnown = true;
                fighter.FistsKind = kind;
                fighter.FistsDesign = design;
                fighter.FistsGloved = gloved;
                return gloved;
            }
            return Outfits.GlovedFistsCached(world.Tables, world.Memo, inputs, world.Engine.Physics.FistsSeen);
        }

        /// <summary>
        /// physics.js:8162 strikers: what of the attacker can hit. Both gloves always (they block and push), and the limb of a
        /// strike in flight: an elbow or knee as a ball, a kick as the shin from knee to foot.
        /// </summary>
        private static List<Striker> Strikers(World world, Fighter fighter)
        {
            CfgWorld cfg = W(world);
            // (fistsOf(body).radius: the gloved or the bare radius, which the kit's set says, remembered per kit.)
            double fist = FistsGloved(world, fighter) ? cfg.Fists.Gloved.Radius : cfg.Fists.Bare.Radius;
            // (The list is the world's scratch: refilled per attacker, read by the loop that asked, never kept.)
            List<Striker> list = world.Engine.Physics.StrikerList;
            list.Clear();
            PhysicsState physics = world.Engine.Physics;
            physics.StrikerUsed = 0;
            List<Striker> twoHands = HandStrikers(world, fist);
            for (int hand = 0; hand < twoHands.Count; hand += 1) list.Add(twoHands[hand]);
            // A shield bash: the left hand's blow lands with the shield's face, a broad capsule up its middle.
            if (fighter.Punch != null && fighter.Punch.Spec.Bash == true && fighter.Shield != null)
            {
                ShieldDisc shield = WeaponPose.ShieldDisc(world.Tables, fighter, world.Engine.Physics.Vec);
                ShieldSpec spec = fighter.Shield.Spec;
                double reach = (spec.Shape != null ? N(spec.Height) / 2 : N(spec.Radius)) * 0.75;
                double[] face = V3.Add(shield.Centre, V3.Scale(shield.Normal, 0.02));
                list[0] = StrikerOf("lHand", P.LHand, P.LHand, spec.Shape != null ? N(spec.Width) * 0.4 : N(spec.Radius) * 0.75, "l", bash: true, pa: V3.Sub(face, V3.Scale(shield.Up, reach)), pb: V3.Add(face, V3.Scale(shield.Up, reach)));
            }
            // Each blade in his hands (two blades: the off hand's too, `offWeapon`).
            // (heldBlades, without its list: the weapon, then the off hand's, each if held.)
            Weapon mainBlade = Arms.HeldMain(fighter);
            Weapon offBlade = Arms.HeldOff(fighter);
            int bladeCount = (mainBlade != null ? 1 : 0) + (offBlade != null ? 1 : 0);
            V3Pool pool = world.Engine.Physics.Vec;
            for (int k = 0; k < bladeCount; k += 1) // js-for-of
            {
                Weapon weapon = k == 0 ? mainBlade ?? offBlade : offBlade;
                // (A whip's handle strikes nothing: its thong's tip does, in physics/whip.js.)
                if (weapon.Spec.Rope != null) continue;
                // The weapon, from where it starts to strike to its tip.
                int hand = HandOf(weapon.Main);
                bool mainKey = weapon == fighter.Weapon;
                string key = mainKey ? "weapon" : "offWeapon";
                int mark = pool.Mark();
                double[] grip = pool.Point(fighter.X, hand);
                // (A blow with the hilt strikes with the pommel behind the hand: physics/arts.js strikeSpan.)
                // (The striker's arrays are its own, laid here: head and end, the haft's ends, the span; the scaled temporaries are the pool's.)
                Striker blade = NextBladeStriker(physics);
                double[] span = blade.OwnSpan;
                Arts.StrikeSpanInto(span, weapon, Arms.StrokeOf(fighter, weapon));
                double[] head = blade.OwnPa;
                double[] scaled = pool.Scale(weapon.Dir, span[0]);
                head[0] = grip[0] + scaled[0]; head[1] = grip[1] + scaled[1]; head[2] = grip[2] + scaled[2];
                double[] end = weapon.Tip;
                if (!(span[1] == N(weapon.Spec.Length)))
                {
                    end = blade.OwnPb;
                    scaled = pool.Scale(weapon.Dir, span[1]);
                    end[0] = grip[0] + scaled[0]; end[1] = grip[1] + scaled[1]; end[2] = grip[2] + scaled[2];
                }
                // (The pommel is a knob of its own size, not the blade's: ART_MECHANICS.hilt.knob.)
                LayBladeStriker(blade, key, hand, span[0] < 0 ? Js.Max(N(weapon.Spec.Radius), HiltKnob()) : N(weapon.Spec.Radius), weapon.Main, weapon, false, head, end, span);
                list.Add(blade);
                // Its haft, short of the head (WORLD.haft): a man inside the head meets the wood (not when the pommel is what strikes).
                if (HasHaft(world.Tables.Config, weapon.Spec) && span[0] > cfg.Haft.From)
                {
                    Striker haft = NextBladeStriker(physics);
                    double[] start = haft.OwnPa;
                    scaled = pool.Scale(weapon.Dir, cfg.Haft.From);
                    start[0] = grip[0] + scaled[0]; start[1] = grip[1] + scaled[1]; start[2] = grip[2] + scaled[2];
                    LayBladeStriker(haft, mainKey ? "weaponHaft" : "offWeaponHaft", hand, Js.Min(cfg.Haft.Radius, N(weapon.Spec.Radius)), weapon.Main, weapon, true, start, head, null);
                    list.Add(haft);
                }
                pool.Release(mark);
            }
            Punch punch = fighter.Punch;
            if (punch == null || punch.T > N(punch.Spec.ExtendUntil) + 0.06) return list;
            string limb = punch.Spec.Limb;
            string side = limb.Substring(0, 1);
            if (limb.EndsWith("Elbow", System.StringComparison.Ordinal)) list.Add(StrikerOf(limb, ParticleOf(limb), ParticleOf(limb), 0.05, side));
            else if (limb.EndsWith("Knee", System.StringComparison.Ordinal)) list.Add(StrikerOf(limb, ParticleOf(limb), ParticleOf(limb), 0.07, side));
            else if (limb.EndsWith("Foot", System.StringComparison.Ordinal)) list.Add(StrikerOf(limb, ParticleOf(side + "Knee"), ParticleOf(limb), 0.05, side, shin: true));
            return list;
        }

        /// <summary>physics.js:8204 writeCapsuleEnds: the end points of a capsule's axis (capsuleEnds' arithmetic) written into `into` at `at`.</summary>
        private static void WriteCapsuleEnds(double[] into, int at, Fighter fighter, CapsuleCacheList capsule) =>
            WriteCapsuleEnds(into, at, fighter, (int)capsule.A, (int)capsule.B, capsule.BLength);

        private static void WriteCapsuleEnds(double[] into, int at, Fighter fighter, int capsuleA, int capsuleB, double? bLength)
        {
            double[] x = fighter.X;
            int aAt = capsuleA * 3;
            int bAt = capsuleB * 3;
            double ax = x[aAt];
            double ay = x[aAt + 1];
            double az = x[aAt + 2];
            into[at] = ax;
            into[at + 1] = ay;
            into[at + 2] = az;
            if (bLength.HasValue && bLength.Value != 0 && !double.IsNaN(bLength.Value))
            {
                double along = bLength.Value;
                into[at + 3] = ax + (x[bAt] - ax) * along;
                into[at + 4] = ay + (x[bAt + 1] - ay) * along;
                into[at + 5] = az + (x[bAt + 2] - az) * along;
            }
            else
            {
                into[at + 3] = x[bAt];
                into[at + 4] = x[bAt + 1];
                into[at + 5] = x[bAt + 2];
            }
        }

        /// <summary>
        /// physics.js:8231 segmentsGap: the distance between the segments in `segmentPair` (twelve numbers, p1 q1 p2 q2): the length
        /// of closestBetween's onFirst minus onSecond, in numbers rather than vectors (a crowd asks it of thousands of pairs a
        /// substep, nearly all of them clear).
        /// </summary>
        public static double SegmentsGap(double[] pair)
        {
            double d1x = pair[3] - pair[0];
            double d1y = pair[4] - pair[1];
            double d1z = pair[5] - pair[2];
            double d2x = pair[9] - pair[6];
            double d2y = pair[10] - pair[7];
            double d2z = pair[11] - pair[8];
            double rx = pair[0] - pair[6];
            double ry = pair[1] - pair[7];
            double rz = pair[2] - pair[8];
            double a = d1x * d1x + d1y * d1y + d1z * d1z;
            double e = d2x * d2x + d2y * d2y + d2z * d2z;
            double f = d2x * rx + d2y * ry + d2z * rz;
            double s;
            double t;
            if (a < 1e-12 && e < 1e-12)
            {
                s = 0;
                t = 0;
            }
            else if (a < 1e-12)
            {
                s = 0;
                t = Js.Max(0, Js.Min(1, f / e));
            }
            else
            {
                double c = d1x * rx + d1y * ry + d1z * rz;
                if (e < 1e-12)
                {
                    t = 0;
                    s = Js.Max(0, Js.Min(1, -c / a));
                }
                else
                {
                    double b = d1x * d2x + d1y * d2y + d1z * d2z;
                    double denominator = a * e - b * b;
                    s = denominator > 1e-12 ? Js.Max(0, Js.Min(1, (b * f - c * e) / denominator)) : 0;
                    t = (b * s + f) / e;
                    if (t < 0)
                    {
                        t = 0;
                        s = Js.Max(0, Js.Min(1, -c / a));
                    }
                    else if (t > 1)
                    {
                        t = 1;
                        s = Js.Max(0, Js.Min(1, (b - c) / a));
                    }
                }
            }
            double ox = pair[0] + d1x * s - (pair[6] + d2x * t);
            double oy = pair[1] + d1y * s - (pair[7] + d2y * t);
            double oz = pair[2] + d1z * s - (pair[8] + d2z * t);
            return JsMath.Sqrt(ox * ox + oy * oy + oz * oz);
        }

        /// <summary>physics.js:8279 closestBetween: closest points between two segments: parameters s on the first, t on the second.</summary>
        public static Closest ClosestBetween(double[] p1, double[] q1, double[] p2, double[] q2) =>
            ClosestBetweenInto(new Closest { OnFirst = new double[3], OnSecond = new double[3] }, p1, q1, p2, q2);

        /// <summary>ClosestBetween's answer laid in <paramref name="into"/> (its two arrays are kept and written over).</summary>
        public static Closest ClosestBetweenInto(Closest into, double[] p1, double[] q1, double[] p2, double[] q2)
        {
            // (The segments' directions and offset in numbers: only the two closest points are made.)
            double d1x = q1[0] - p1[0];
            double d1y = q1[1] - p1[1];
            double d1z = q1[2] - p1[2];
            double d2x = q2[0] - p2[0];
            double d2y = q2[1] - p2[1];
            double d2z = q2[2] - p2[2];
            double rx = p1[0] - p2[0];
            double ry = p1[1] - p2[1];
            double rz = p1[2] - p2[2];
            double a = d1x * d1x + d1y * d1y + d1z * d1z;
            double e = d2x * d2x + d2y * d2y + d2z * d2z;
            double f = d2x * rx + d2y * ry + d2z * rz;
            double s;
            double t;
            if (a < 1e-12 && e < 1e-12)
            {
                s = 0;
                t = 0;
            }
            else if (a < 1e-12)
            {
                s = 0;
                t = ClampShare(f / e);
            }
            else
            {
                double c = d1x * rx + d1y * ry + d1z * rz;
                if (e < 1e-12)
                {
                    t = 0;
                    s = ClampShare(-c / a);
                }
                else
                {
                    double b = d1x * d2x + d1y * d2y + d1z * d2z;
                    double denominator = a * e - b * b;
                    s = denominator > 1e-12 ? ClampShare((b * f - c * e) / denominator) : 0;
                    t = (b * s + f) / e;
                    if (t < 0)
                    {
                        t = 0;
                        s = ClampShare(-c / a);
                    }
                    else if (t > 1)
                    {
                        t = 1;
                        s = ClampShare((b - c) / a);
                    }
                }
            }
            into.S = s;
            into.T = t;
            double[] onFirst = into.OnFirst;
            onFirst[0] = p1[0] + d1x * s; onFirst[1] = p1[1] + d1y * s; onFirst[2] = p1[2] + d1z * s;
            double[] onSecond = into.OnSecond;
            onSecond[0] = p2[0] + d2x * t; onSecond[1] = p2[1] + d2y * t; onSecond[2] = p2[2] + d2z * t;
            return into;
        }

        /// <summary>physics.js:8323 clampShare.</summary>
        private static double ClampShare(double value) => Js.Max(0, Js.Min(1, value));

        /// <summary>
        /// physics.js:8332 reachBound: how far from his hips anything of a fighter a strike can meet reaches: his body, his shield,
        /// his blade. Taken once a substep, with room for the pushes the substep's contacts can give him.
        /// </summary>
        private static double ReachBound(World world, Fighter fighter)
        {
            CfgWorld cfg = W(world);
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] hips = v.Point(fighter.X, P.Pelvis);
            // His body as it lies now: its furthest particle, and the fattest capsule
            // round it (a standing man reaches far less than bodyReach allows).
            double furthest = 0;
            for (int index = 0; index < fighter.X.Length / 3; index += 1)
            {
                double dx = fighter.X[index * 3] - hips[0];
                double dy = fighter.X[index * 3 + 1] - hips[1];
                double dz = fighter.X[index * 3 + 2] - hips[2];
                furthest = Js.Max(furthest, dx * dx + dy * dy + dz * dz);
            }
            double fattest = 0;
            List<CapsuleCacheList> all = Capsules.Of(world.Tables, fighter);
            for (int k = 0; k < all.Count; k += 1) fattest = Js.Max(fattest, all[k].Radius); // js-for-of
            double bound = Js.Min(cfg.BodyReach, JsMath.Sqrt(furthest) + fattest);
            if (fighter.Shield != null && fighter.State != "out")
            {
                ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, fighter, world.Engine.Physics.Vec);
                bound = Js.Max(bound, From(disc.Centre, hips) + N(disc.Radius) + 0.012);
            }
            if (fighter.State == "up")
            {
                // (heldBlades, without its list: the weapon, then the off hand's, each if held.)
                Weapon mainBlade = Arms.HeldMain(fighter);
                Weapon offBlade = Arms.HeldOff(fighter);
                int bladeCount = (mainBlade != null ? 1 : 0) + (offBlade != null ? 1 : 0);
                for (int k = 0; k < bladeCount; k += 1) // js-for-of
                {
                    Weapon weapon = k == 0 ? mainBlade ?? offBlade : offBlade;
                    int inner = v.Mark();
                    double[] hilt = v.Add(v.Point(fighter.X, HandOf(weapon.Main)), v.Scale(weapon.Dir, N(weapon.Spec.StrikeFrom)));
                    bound = Js.Max(bound, Js.Max(From(v, hilt, hips), From(v, weapon.Tip, hips)) + N(weapon.Spec.Radius));
                    v.Release(inner);
                }
            }
            v.Release(mark);
            return bound + ReachMargin;
        }

        // physics.js:8334 `from`: how far a point is from his hips.
        private static double From(double[] at, double[] hips) => V3.Length(V3.Sub(at, hips));

        // (From over the pool's slot.)
        private static double From(V3Pool v, double[] at, double[] hips)
        {
            int mark = v.Mark();
            double length = V3.Length(v.Sub(at, hips));
            v.Release(mark);
            return length;
        }

        /// <summary>physics.js:8364 bladeKeyOf: the contact key for a defender's blade met by a limb: `blade`, or `offBlade` for the off hand's.</summary>
        private static string BladeKeyOf(Fighter defender, Weapon weapon) => weapon == defender.OffWeapon ? "offBlade" : "blade";

        /// <summary>physics.js:8369 guardKey: whether a contact key is with something held before the body (a shield or a blade), not the body.</summary>
        private static bool GuardKey(string key) =>
            key.EndsWith(":shield", System.StringComparison.Ordinal) || key.EndsWith(":blade", System.StringComparison.Ordinal) || key.EndsWith(":offBlade", System.StringComparison.Ordinal);

        // Forget his contacts with this limb on the man, but those with what he holds before him (:8396, :8420, :8475).
        private static void ForgetBodyContacts(Fighter attacker, string prefix)
        {
            foreach (string key in attacker.Contacts) if (key.StartsWith(prefix, System.StringComparison.Ordinal) && !GuardKey(key)) attacker.Contacts.Remove(key); // js-for-of
        }

        /// <summary>
        /// Whether any contact the man remembers could be with this defender: a key starts with the defender's id and a colon (`id:limb:part`). Where none does,
        /// what is asked of his contacts with him (a key to remove, the keys to search) finds nothing and changes nothing, and its key is not made. True
        /// (it may) for an id that is not a whole number below 2^53, and for a long run of digits.
        /// </summary>
        private static bool MayRemember(OrderedSet<string> contacts, double id)
        {
            if (!(id >= 0 && id < 9007199254740992.0 && System.Math.Floor(id) == id)) return true;
            long want = (long)id;
            for (int slot = 0; slot < contacts.Slots; slot += 1)
            {
                if (!contacts.TryAt(slot, out string key) || key == null) continue;
                long digits = 0;
                int at = 0;
                while (at < key.Length && key[at] >= '0' && key[at] <= '9' && at < 16) { digits = digits * 10 + (key[at] - '0'); at += 1; }
                if (at == 0) continue;
                if (at == 16 || (at < key.Length && key[at] == ':' && digits == want)) return true;
            }
            return false;
        }

        private static double[] PointInto(double[] into, double[] x, int index)
        {
            into[0] = x[index * 3];
            into[1] = x[index * 3 + 1];
            into[2] = x[index * 3 + 2];
            return into;
        }

        /// <summary>physics.js:8373 collideStriker: one striker of the attacker against the defender.</summary>
        private static void CollideStriker(World world, Fighter attacker, Fighter defender, Striker striker, double time, double h)
        {
            CfgWorld cfg = W(world);
            // A haft among his own side's men is carried past them (over a shoulder, between files): the ranks are not drawn man by man.
            if (striker.Haft && attacker.Corner == defender.Corner) return;
            // A point that is in him stays in him, through the place it went in at, until it is drawn.
            if (!striker.Haft && striker.Weapon != null && striker.Weapon.WoundThrust && striker.Weapon.WoundIn == defender.Id) HoldPoint(world, attacker, defender, striker, time, h, cfg.ContactStep);
            double[] from = striker.Pa;
            double[] to = striker.Pb;
            // Out of reach of all of him, shield and blade too (most pairs in a
            // crowd): nothing to test, only contacts to forget, as below.
            if (defender.ReachBound != null)
            {
                double[] ends = attacker.X;
                int aAt = striker.A * 3;
                int bAt = striker.B * 3;
                int hipsAt = P.Pelvis * 3;
                double gap = Capsules.GapToSegment(
                    defender.X[hipsAt], defender.X[hipsAt + 1], defender.X[hipsAt + 2],
                    from != null ? from[0] : ends[aAt], from != null ? from[1] : ends[aAt + 1], from != null ? from[2] : ends[aAt + 2],
                    to != null ? to[0] : ends[bAt], to != null ? to[1] : ends[bAt + 1], to != null ? to[2] : ends[bAt + 2]);
                if (gap - striker.Radius > defender.ReachBound.Value)
                {
                    if (attacker.Contacts.Count != 0 && MayRemember(attacker.Contacts, defender.Id))
                    {
                        string prefixOut = world.Engine.Ai.Scratch.IdTexts.Of(defender.Id) + ":" + striker.Key + ":";
                        if (defender.Shield != null && defender.State != "out") attacker.Contacts.Remove(prefixOut + "shield");
                        bool shieldArmOut = attacker.Shield != null && (striker.Key == "lHand" || striker.Key == "lForearm");
                        if (striker.Weapon == null && !shieldArmOut && defender.State == "up")
                        {
                            Arms.HeldPair(defender, out Weapon heldFirst, out Weapon heldSecond);
                            if (heldFirst != null) attacker.Contacts.Remove(prefixOut + BladeKeyOf(defender, heldFirst));
                            if (heldSecond != null) attacker.Contacts.Remove(prefixOut + BladeKeyOf(defender, heldSecond));
                        }
                        ForgetBodyContacts(attacker, prefixOut);
                    }
                    return;
                }
            }
            double[] sa = from ?? PointInto(world.Engine.Physics.StrikerA, attacker.X, striker.A);
            double[] sb = to ?? PointInto(world.Engine.Physics.StrikerB, attacker.X, striker.B);
            // Whether he has any contact with this limb to forget: the keys are only
            // built when he does (most tests touch nothing and remember nothing).
            // (The prefix is a string made of numbers and names, with no side effect: made when first asked, and at once when he remembers anything to search.)
            string prefix = null;
            bool touching = false;
            if (attacker.Contacts.Count != 0 && MayRemember(attacker.Contacts, defender.Id))
            {
                prefix = world.Engine.Ai.Scratch.IdTexts.Of(defender.Id) + ":" + striker.Key + ":";
                foreach (string key in attacker.Contacts) // js-for-of
                {
                    if (key.StartsWith(prefix, System.StringComparison.Ordinal))
                    {
                        touching = true;
                        break;
                    }
                }
            }
            // The stroke this striker is making (a blade's own, with two), if any.
            Punch stroke = striker.Weapon != null ? Arms.StrokeOf(attacker, striker.Weapon) : attacker.Punch != null && attacker.Punch.Spec.Limb == striker.Key ? attacker.Punch : null;
            bool striking = stroke != null;
            // A haft not striking strikes nobody: no blow of it is told, and none once its blow is struck (or the stroke is spent). But
            // wood does not lie inside a man: it is a solid against him still (`solid`), and the two are parted as bodies are, the hands
            // on the shaft giving by far the most (their mass against his trunk's), with no speed made of it for either: a held polearm
            // is not braced against every touch, so it neither shoves him nor is jammed back into its holder.
            bool solid = striker.Haft && (!striking || stroke.Landed || stroke.Stopped == true || stroke.T > Wounding.StrikeLiveUntil(stroke.Spec));
            // (Its contacts forgotten, as they were: the next blow of it counts from its first touch.)
            if (solid && touching) { ForgetBodyContacts(attacker, prefix); touching = false; }
            // A shield the strike has met: what lies behind its face is out of reach.
            ShieldDisc shadow = null;
            if (defender.Shield != null && defender.State != "out" && !solid)
            {
                ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, defender, world.Engine.Physics.Vec);
                ShieldContactResult hit = Weapons.ShieldContact(sa, sb, disc, striker.Radius + 0.012);
                if (hit != null)
                {
                    string shieldKey = (prefix ??= world.Engine.Ai.Scratch.IdTexts.Of(defender.Id) + ":" + striker.Key + ":") + "shield";
                    double[] away = hit.Away;
                    if (!attacker.Contacts.Contains(shieldKey))
                    {
                        attacker.Contacts.Add(shieldKey);
                        Wounding.RegisterShieldImpact(world, attacker, defender, striker, disc, hit, away);
                    }
                    else if (striking && stroke.Drove == true && stroke.Stopped != true && V3.Length(V3.Sub(Wounding.StrikerVelocity(world.Tables, attacker, striker, hit.Along), Fighters.Point(defender.V, P.LHand))) < cfg.MinImpactSpeed)
                    {
                        // A blow that drove on into a shield that gave is spent once it comes to rest on it.
                        stroke.Landed = true;
                        stroke.Stopped = true;
                        if (stroke.T < N(stroke.Spec.ExtendUntil)) stroke.T = N(stroke.Spec.ExtendUntil);
                    }
                    Wounding.PressOnShield(world.Tables, attacker, defender, striker, hit, away, hit.Depth);
                    // A shield in the way takes the blow: nothing behind is touched. A blow
                    // that glanced off its face goes on, round the rim if it was going there.
                    if (!striking || stroke.Stopped == true) return;
                    shadow = disc;
                }
                else if (touching) attacker.Contacts.Remove(prefix + "shield");
            }
            // The hand and forearm in a shield's grip are behind it: a blade meets the shield.
            bool shieldArm = attacker.Shield != null && (striker.Key == "lHand" || striker.Key == "lForearm");
            if (striker.Weapon == null && !shieldArm && defender.State == "up")
            {
                // A blade in the way (either of two): a fist, shin, elbow or knee that comes on meets its edge.
                Arms.HeldPair(defender, out Weapon heldFirst, out Weapon heldSecond);
                for (int k = 0; k < 2; k += 1) // js-for-of
                {
                    Weapon weapon = k == 0 ? heldFirst : heldSecond;
                    if (weapon == null) break;
                    // (The hilt is the world's pool's, done with once the closest points are made; the offset between them is in numbers.)
                    V3Pool bladeVec = world.Engine.Physics.Vec;
                    int bladeMark = bladeVec.Mark();
                    double[] hilt = bladeVec.Add(bladeVec.Point(defender.X, HandOf(weapon.Main)), bladeVec.Scale(weapon.Dir, N(weapon.Spec.StrikeFrom)));
                    Closest closest = ClosestBetweenInto(world.Engine.Physics.LookClosest, sa, sb, hilt, weapon.Tip);
                    bladeVec.Release(bladeMark);
                    double offsetX = closest.OnFirst[0] - closest.OnSecond[0];
                    double offsetY = closest.OnFirst[1] - closest.OnSecond[1];
                    double offsetZ = closest.OnFirst[2] - closest.OnSecond[2];
                    double distance = JsMath.Sqrt(offsetX * offsetX + offsetY * offsetY + offsetZ * offsetZ);
                    if (distance < striker.Radius + N(weapon.Spec.Radius))
                    {
                        string bladeKey = (prefix ??= world.Engine.Ai.Scratch.IdTexts.Of(defender.Id) + ":" + striker.Key + ":") + BladeKeyOf(defender, weapon);
                        double[] away = distance > 1e-6 ? new[] { offsetX * (1 / distance), offsetY * (1 / distance), offsetZ * (1 / distance) } : Yaw.Rotate(new double[] { -1, 0, 0 }, defender.Yaw);
                        if (!attacker.Contacts.Contains(bladeKey))
                        {
                            attacker.Contacts.Add(bladeKey);
                            // (The block's own closest points: it may keep them.)
                            Wounding.RegisterBladeBlock(world, attacker, defender, striker, new Closest { S = closest.S, T = closest.T, OnFirst = (double[])closest.OnFirst.Clone(), OnSecond = (double[])closest.OnSecond.Clone() }, away, weapon);
                        }
                        double push = Js.Min(striker.Radius + N(weapon.Spec.Radius) - distance, cfg.ContactStep);
                        // (`new Set([striker.a, striker.b])`: each particle once.)
                        for (int axis = 0; axis < 3; axis += 1) attacker.X[striker.A * 3 + axis] += away[axis] * push;
                        if (striker.B != striker.A) for (int axis = 0; axis < 3; axis += 1) attacker.X[striker.B * 3 + axis] += away[axis] * push;
                        return;
                    }
                    if (touching) attacker.Contacts.Remove(prefix + BladeKeyOf(defender, weapon));
                }
            }
            // Nowhere near him: no part of his body can be touched (a crowd is mostly
            // this). Forget any contact with him, so the next real one counts.
            int hipsOf = P.Pelvis * 3;
            if (Capsules.GapToSegment(defender.X[hipsOf], defender.X[hipsOf + 1], defender.X[hipsOf + 2], sa[0], sa[1], sa[2], sb[0], sb[1], sb[2]) > cfg.BodyReach + striker.Radius)
            {
                if (touching) ForgetBodyContacts(attacker, prefix);
                return;
            }
            // One push out of the body per substep, however many parts it touches
            // (a long weapon can lie across several at once).
            double pushBudget = cfg.ContactStep;
            // (One push a hand a substep, whatever parts of him it lies on.)
            bool driven = false;
            // The striker as a ball round its middle: a part further than both
            // half-lengths and the reach from it cannot be touched (the closest test skipped).
            double middleX = (sa[0] + sb[0]) / 2;
            double middleY = (sa[1] + sb[1]) / 2;
            double middleZ = (sa[2] + sb[2]) / 2;
            double halfX = sb[0] - sa[0];
            double halfY = sb[1] - sa[1];
            double halfZ = sb[2] - sa[2];
            double strikerHalf = JsMath.Sqrt(halfX * halfX + halfY * halfY + halfZ * halfZ) / 2;
            List<CapsuleCacheList> parts = striker.Weapon != null ? Capsules.BladeCapsules(world.Tables, defender) : Capsules.Of(world.Tables, defender);
            for (int p = 0; p < parts.Count; p += 1) // js-for-of
            {
                CapsuleCacheList capsule = parts[p];
                // Kicks and weapons hit legs and bodies; gloves only collide above the waist.
                if (!striker.Shin && capsule.Leg == true && !striking) continue;
                double reach = capsule.Radius + striker.Radius;
                // Whether the part is clear is worked in numbers; the vectors are made only for one in reach.
                double[] pair = world.Engine.Physics.SegmentPair;
                pair[0] = sa[0];
                pair[1] = sa[1];
                pair[2] = sa[2];
                pair[3] = sb[0];
                pair[4] = sb[1];
                pair[5] = sb[2];
                WriteCapsuleEnds(pair, 6, defender, capsule);
                double offsetX = (pair[6] + pair[9]) / 2 - middleX;
                double offsetY = (pair[7] + pair[10]) / 2 - middleY;
                double offsetZ = (pair[8] + pair[11]) / 2 - middleZ;
                double apart = JsMath.Sqrt(offsetX * offsetX + offsetY * offsetY + offsetZ * offsetZ);
                double lengthX = pair[9] - pair[6];
                double lengthY = pair[10] - pair[7];
                double lengthZ = pair[11] - pair[8];
                bool clear = apart - strikerHalf - JsMath.Sqrt(lengthX * lengthX + lengthY * lengthY + lengthZ * lengthZ) / 2 >= reach;
                if ((clear ? double.PositiveInfinity : SegmentsGap(pair)) >= reach)
                {
                    if (touching)
                    {
                        string forget = prefix + (capsule.Contact ?? capsule.Key);
                        attacker.Contacts.Remove(forget);
                        attacker.Contacts.Remove(forget + ":through");
                    }
                    // (Out of the part it wounded: the wound is shut to it. A point on its line is HoldPoint's to let go.)
                    Weapon left = striker.Haft ? null : striker.Weapon;
                    if (left != null && left.WoundIn == defender.Id && !left.WoundThrust && left.WoundDepth > 0 && left.WoundPart == (capsule.Contact ?? capsule.Key)) left.WoundDepth = 0;
                    continue;
                }
                // (CapsuleEnds' two ends, in the world's pool and given back once the closest points are made.)
                V3Pool endsVec = world.Engine.Physics.Vec;
                int endsMark = endsVec.Mark();
                double[] endA = endsVec.Point(defender.X, (int)capsule.A);
                double[] endB = endsVec.Point(defender.X, (int)capsule.B);
                double endLength = capsule.BLength ?? 0;
                if (endLength != 0 && !double.IsNaN(endLength)) endB = endsVec.Lerp(endA, endB, endLength);
                // (The closest points are the world's scratch, read here; a blow registered keeps copies of them, as it kept its own before.)
                Closest closest = world.Engine.Physics.ClosestScratch;
                ClosestBetweenInto(closest, sa, sb, endA, endB);
                endsVec.Release(endsMark);
                closest.T *= capsule.BLength ?? 1;
                double nearX = closest.OnFirst[0] - closest.OnSecond[0];
                double nearY = closest.OnFirst[1] - closest.OnSecond[1];
                double nearZ = closest.OnFirst[2] - closest.OnSecond[2];
                double distance = JsMath.Sqrt(nearX * nearX + nearY * nearY + nearZ * nearZ);
                // Past a shield's rim the blow finds him; through its face it does not.
                if (shadow != null && Weapons.BehindShield(closest.OnFirst, shadow)) continue;
                // A blade come onto the hand that holds a sword meets the sword's guard first where the guard reaches it (physics/hilt.js
                // guardShelters): the clash finds it there (clashWeapons), not the fingers.
                if (striker.Weapon != null && Wounding.HiltShelters(world.Tables, defender, capsule, closest.T, sa, sb, striker.Radius)) continue;
                string contactKey = (prefix ??= world.Engine.Ai.Scratch.IdTexts.Of(defender.Id) + ":" + striker.Key + ":") + (capsule.Contact ?? capsule.Key);
                double[] normal = world.Engine.Physics.NormalScratch;
                if (distance > 1e-9) { normal[0] = nearX * (1 / distance); normal[1] = nearY * (1 / distance); normal[2] = nearZ * (1 / distance); }
                else { normal[0] = 0; normal[1] = 1; normal[2] = 0; }
                if (!solid && !attacker.Contacts.Contains(contactKey))
                {
                    attacker.Contacts.Add(contactKey);
                    // (What a registered blow is given is its own: new arrays, as the closest points and the normal were made before.)
                    closest = new Closest { S = closest.S, T = closest.T, OnFirst = new[] { closest.OnFirst[0], closest.OnFirst[1], closest.OnFirst[2] }, OnSecond = new[] { closest.OnSecond[0], closest.OnSecond[1], closest.OnSecond[2] } };
                    normal = new[] { normal[0], normal[1], normal[2] };
                    if (striker.Weapon != null)
                    {
                        bool? landed = Wounding.RegisterWeaponImpact(world, attacker, defender, striker, closest, capsule, normal, time);
                        if (landed == true) attacker.Contacts.Add(contactKey + ":through");
                        // Touching him before the blow is struck (its windup), or too slowly to count yet (a point laid on
                        // him as the drive begins): not a blow, so not remembered as one, and tested again while it stays.
                        else if (landed == null) attacker.Contacts.Remove(contactKey);
                    }
                    else RegisterImpact(world, attacker, defender, striker, closest, capsule, normal, time);
                }
                // A blade that went through is not held back by what it cut.
                if (!solid && attacker.Contacts.Contains(contactKey + ":through")) continue;
                // A blade that landed is in him as deep as its wound and no deeper (`held`, Weapon.WoundDepth: what the blow told), for as
                // long as it stays in that part (`WoundSeen`). A point is kept on its own line instead (HoldPoint), and a cut as deep as
                // the part is thick is not held by it.
                Weapon made = striker.Haft ? null : striker.Weapon;
                bool inWound = made != null && made.WoundIn == defender.Id && made.WoundPart == (capsule.Contact ?? capsule.Key);
                // (The wound is the blade's until its next stroke: that one is laid on him and driven as any stroke is, and tells its own.
                // A point held in him is HoldPoint's to let go.)
                Punch making = inWound ? Arms.StrokeOf(attacker, made) : null;
                if (inWound && !made.WoundThrust && making != null && making != made.WoundStroke)
                {
                    made.WoundIn = -1;
                    made.WoundStroke = null;
                    inWound = false;
                }
                // (Gone from the part and come again, the wound has shut: it is stopped at the skin.)
                if (inWound && !made.WoundThrust && time - made.WoundSeen > WoundShuts) made.WoundDepth = 0;
                // (The stroke that made it still going: it carries the blade on, and he is not struck again by it each substep. That over,
                // the blade still lies no deeper than its wound, and he is parted from it as bodies are.)
                bool carried = inWound && making != null;
                double held = 0;
                if (inWound)
                {
                    made.WoundSeen = time;
                    if (made.WoundThrust || !(made.WoundDepth < reach)) continue;
                    held = made.WoundDepth;
                }
                // A sumo push: while the palms are on his trunk, the legs keep driving.
                bool pushing = attacker.Punch != null && Truthy(attacker.Punch.Spec.Shove) && striker.Weapon == null && striker.Key.EndsWith("Hand", System.StringComparison.Ordinal) && attacker.Punch.T <= N(attacker.Punch.Spec.ExtendUntil) + 0.1;
                // (Unity's own: on the arms he holds before him as well, a guard's: they are driven in against his chest, and he goes back with them. A guard stops a blade; a shove was stopped by it too.)
                if (pushing && !driven && (capsule.Key == "trunk" || Arms.Blocking(capsule.Key)))
                {
                    driven = true;
                    // (Of one pair of legs: on his arms each of two hands bears half the push.)
                    Grappling.Drive(world, attacker, defender, V3.Scale(normal, -1), N(attacker.Punch.Spec.Shove) * (capsule.Key != "trunk" && attacker.Punch.Spec.Path == "pushBoth" ? 0.5 : 1));
                }
                // Separate them, sharing the push by inverse mass; a limb that starts a
                // strike already inside a body is eased out over a few substeps, not
                // thrown clear in one.
                // (A blade at its wound's depth is stopped there, all of it at once. He is moved by it no faster than any touch moves him,
                // the substep's push; what is over that is the weapon's alone to give: `stopped`, below.)
                double within = inWound ? reach - held - distance : 0;
                double penetration = Js.Min(inWound ? within : reach - distance, pushBudget);
                // (The substep's push spent on his other parts, the blade is stopped at its wound all the same.)
                if (penetration <= 0 && !(within > 0)) continue;
                if (penetration < 0) penetration = 0;
                pushBudget -= penetration;
                // (`[[attacker, a, share, 1], [attacker, b, ...], [defender, a, ...], [defender, b, ...]].filter(share > 0)`.)
                double shareA = striker.A == striker.B ? 1 : 1 - closest.S;
                double shareB = striker.A == striker.B ? 0 : closest.S;
                double shareC = capsule.A == capsule.B ? 1 : 1 - closest.T;
                double shareD = capsule.A == capsule.B ? 0 : closest.T;
                double total = 0;
                if (shareA > 0) total += attacker.InvMass[striker.A] * shareA;
                if (shareB > 0) total += attacker.InvMass[striker.B] * shareB;
                if (shareC > 0) total += defender.InvMass[(int)capsule.A] * shareC;
                if (shareD > 0) total += defender.InvMass[(int)capsule.B] * shareD;
                // (Only once the stroke has landed: its blow reckoned, the weapon carried on into him by the rest of the stroke. A
                // weapon held against him with no stroke going, or a point laid on him before its drive, parts them as bodies do.)
                bool struck = solid || carried || (striker.Weapon != null && attacker.Punch != null && attacker.Punch.Landed);
                // (A haft held off him, or a blade stopped at its wound, turns in the hands as well as moving them: TurnHaftOff, its share by the same sum.)
                if (solid || inWound) total += TurnHaftOff(attacker, striker, closest.OnFirst, normal, penetration, total);
                if (shareA > 0) Separate(attacker, striker.A, shareA, 1, penetration, total, normal, striker.Weapon != null, struck, true);
                if (shareB > 0) Separate(attacker, striker.B, shareB, 1, penetration, total, normal, striker.Weapon != null, struck, true);
                if (shareC > 0) Separate(defender, (int)capsule.A, shareC, -1, penetration, total, normal, striker.Weapon != null, struck, false);
                if (shareD > 0) Separate(defender, (int)capsule.B, shareD, -1, penetration, total, normal, striker.Weapon != null, struck, false);
                if (inWound && within > penetration)
                {
                    double stopped = within - penetration;
                    double mine = attacker.InvMass[striker.A];
                    double both = mine + TurnHaftOff(attacker, striker, closest.OnFirst, normal, stopped, mine);
                    if (both > 0) Separate(attacker, striker.A, 1, 1, stopped, both, normal, true, true, true);
                }
                // (Stopped: the hand goes no further into him than the part itself is going. Along him, the edge drawn, it goes on.)
                if (inWound) StopHand(attacker, striker.A, defender, (int)capsule.A, (int)capsule.B, closest.T, normal);
            }
        }

        /// <summary>
        /// A blade stopped at its wound's depth: the hand that carries it loses what speed it had into the part, measured against the
        /// part's own there (`normal` out of him). What it has along him, it keeps.
        /// </summary>
        private static void StopHand(Fighter attacker, int hand, Fighter defender, int a, int b, double t, double[] normal)
        {
            int at = hand * 3;
            double inward = 0;
            for (int axis = 0; axis < 3; axis += 1)
            {
                double partA = defender.X[a * 3 + axis] - defender.Prev[a * 3 + axis], partB = defender.X[b * 3 + axis] - defender.Prev[b * 3 + axis];
                inward -= (attacker.X[at + axis] - attacker.Prev[at + axis] - (partA + (partB - partA) * t)) * normal[axis];
            }
            if (!(inward > 0)) return;
            for (int axis = 0; axis < 3; axis += 1) attacker.Prev[at + axis] -= normal[axis] * inward;
        }

        /// <summary>
        /// A point that went into a man is in him through the place it went in at, which is the part's now and goes where the part goes:
        /// no deeper past it than the wound was told (Weapon.WoundDepth), and back out through it no faster than his hands draw it
        /// (Weapon.WoundDraw, Lodge.DrawSpeed), which is the time a thrust costs. The blade does not sweep out through him: it lies from
        /// the hand through that place, turning about it as the hand moves across (the flesh holds the place, not the angle), its spin
        /// none; along that line the hand is where the depth puts it, he and the bearer each giving by his mass (the part's particles
        /// against the hand), and its speed there is the part's and the point's, no more: nothing winds up against the hold. Once the
        /// point is back at the skin the wound is told as shut: the blade lies on him as any solid.
        /// </summary>
        private static void HoldPoint(World world, Fighter attacker, Fighter defender, Striker striker, double time, double h, double step)
        {
            Weapon weapon = striker.Weapon;
            // (The hands of a man on his feet keep it there. Off his feet he has not the hold of it: it comes out of the wound as he
            // goes, parted from the man as any weapon lying in him is.)
            if (attacker.State != FighterStates.Up)
            {
                weapon.WoundThrust = false;
                weapon.WoundIn = -1;
                return;
            }
            int a = weapon.WoundA, b = weapon.WoundB;
            double[] dir = weapon.Dir, tip = weapon.Tip;
            int hand = striker.A * 3;
            double length = N(weapon.Spec.Length);
            double inX = 0, inY = 0, inZ = 0;
            bool placed = dir != null && tip != null && Lodge.PartPlace(defender, a, b, weapon.WoundRef, weapon.WoundAtA, weapon.WoundAtB, weapon.WoundAtC, false, out inX, out inY, out inZ);
            // (The line: from the hand through where it went in. The flesh holds the place, not the angle against a man's two hands.)
            double lineX = inX - attacker.X[hand], lineY = inY - attacker.X[hand + 1], lineZ = inZ - attacker.X[hand + 2];
            double lineLength = placed ? JsMath.Sqrt(lineX * lineX + lineY * lineY + lineZ * lineZ) : 0;
            if (!(lineLength > 1e-9))
            {
                weapon.WoundThrust = false;
                weapon.WoundDepth = 0;
                return;
            }
            lineX /= lineLength; lineY /= lineLength; lineZ /= lineLength;
            double along = length - lineLength;
            double since = Js.Max(0, time - weapon.WoundTime);
            weapon.WoundTime = time;
            double t = weapon.WoundT;
            // (What the wound holds back is the hands' pull. A man going from the point, falling or thrown back, comes off it as he
            // goes: `away`, the part's own way along the line this substep.)
            double away = 0;
            for (int axis = 0; axis < 3; axis += 1)
            {
                double partA = defender.X[a * 3 + axis] - defender.Prev[a * 3 + axis], partB = defender.X[b * 3 + axis] - defender.Prev[b * 3 + axis];
                away += (partA + (partB - partA) * (a == b ? 0 : t)) * (axis == 0 ? lineX : axis == 1 ? lineY : lineZ);
            }
            double sunk = Js.Min(weapon.WoundDepth, Js.Max(weapon.WoundSunk - weapon.WoundDraw * since - (since > 0 ? Js.Max(0, away) : 0), along));
            if (!(sunk > 0))
            {
                // Drawn: the point is at the skin again.
                weapon.WoundThrust = false;
                weapon.WoundDepth = 0;
                return;
            }
            double moved = since > 0 ? (sunk - weapon.WoundSunk) * Js.Min(1, h / since) : 0;
            weapon.WoundSunk = sunk;
            dir[0] = lineX; dir[1] = lineY; dir[2] = lineZ;
            if (weapon.Spin != null) { weapon.Spin[0] = 0; weapon.Spin[1] = 0; weapon.Spin[2] = 0; }
            double giveX = inX + lineX * (sunk - length) - attacker.X[hand], giveY = inY + lineY * (sunk - length) - attacker.X[hand + 1], giveZ = inZ + lineZ * (sunk - length) - attacker.X[hand + 2];
            double mine = attacker.InvMass[striker.A], hisA = a == b ? defender.InvMass[a] : defender.InvMass[a] * (1 - t), hisB = a == b ? 0 : defender.InvMass[b] * t;
            double total = mine + hisA + hisB;
            if (total > 0)
            {
                double my = mine / total, shareA = hisA / total, shareB = hisB / total;
                // (Held back from drawing faster: that is the hand's alone, he is not drawn after it.)
                if (along < sunk) { my = 1; shareA = 0; shareB = 0; }
                // (He is moved by it no faster than any touch moves him, `step` a substep: the hand gives what is over.)
                double his = (shareA + shareB) * JsMath.Sqrt(giveX * giveX + giveY * giveY + giveZ * giveZ);
                if (his > step)
                {
                    shareA *= step / his; shareB *= step / his;
                    my = 1 - shareA - shareB;
                }
                // (A man lying on the floor has it under him, as a blow finds him backed by it (BackedMass): he is not pressed into it, the hand gives that too.)
                bool floored = giveY > 0 && defender.State != FighterStates.Up && LyingOnFloor(world.Tables.Config, world.Memo, defender, weapon.WoundPart == "head" ? "head" : "trunk");
                double down = floored ? 0 : 1;
                attacker.X[hand] += giveX * my; attacker.X[hand + 1] += giveY * (floored ? 1 : my); attacker.X[hand + 2] += giveZ * my;
                // (He is drawn with it as bodies are parted, with no speed made of it.)
                Shift(defender, a, -giveX * shareA, -giveY * shareA * down, -giveZ * shareA);
                if (a != b) Shift(defender, b, -giveX * shareB, -giveY * shareB * down, -giveZ * shareB);
            }
            tip[0] = attacker.X[hand] + lineX * length; tip[1] = attacker.X[hand + 1] + lineY * length; tip[2] = attacker.X[hand + 2] + lineZ * length;
            // (Along the line the hand goes as the part goes there and the point with it, no more: nothing winds up against the hold.
            // Across it the hand is its own, and the weapon turns about the wound as it moves.)
            double closing = 0;
            for (int axis = 0; axis < 3; axis += 1)
            {
                double partA = defender.X[a * 3 + axis] - defender.Prev[a * 3 + axis], partB = defender.X[b * 3 + axis] - defender.Prev[b * 3 + axis];
                double line = axis == 0 ? lineX : axis == 1 ? lineY : lineZ;
                closing += (attacker.X[hand + axis] - attacker.Prev[hand + axis] - (partA + (partB - partA) * (a == b ? 0 : t))) * line;
            }
            attacker.Prev[hand] += lineX * (closing - moved); attacker.Prev[hand + 1] += lineY * (closing - moved); attacker.Prev[hand + 2] += lineZ * (closing - moved);
        }

        private static void Shift(Fighter fighter, int index, double x, double y, double z)
        {
            int at = index * 3;
            fighter.X[at] += x; fighter.X[at + 1] += y; fighter.X[at + 2] += z;
            fighter.Prev[at] += x; fighter.Prev[at + 1] += y; fighter.Prev[at + 2] += z;
        }

        /// <summary>
        /// A haft lying against a man is turned off him in the hands that hold it, about the grip: the weapon's own freedom, which the
        /// hands' places do not have. What the turn takes of the `penetration` goes by inverse mass with the particles' shares (`total`,
        /// theirs summed): the weapon's about its grip is the square of the arm to the touch over its inertia there (as TurnLimit's). The
        /// direction is turned by that much, the tip with it, and the spin that was carrying the wood on into him is taken off: it is
        /// stopped at him, not swung through. Returns the turn's inverse mass, for the particles' shares to be the less by (0: no turn,
        /// the touch too near the hand to turn about, or along the shaft).
        /// </summary>
        private static double TurnHaftOff(Fighter attacker, Striker striker, double[] touch, double[] normal, double penetration, double total)
        {
            Weapon weapon = striker.Weapon;
            if (weapon == null || weapon.Dir == null || weapon.Tip == null) return 0;
            int hand = striker.A * 3;
            double[] dir = weapon.Dir;
            double armX = touch[0] - attacker.X[hand], armY = touch[1] - attacker.X[hand + 1], armZ = touch[2] - attacker.X[hand + 2];
            double arm = armX * dir[0] + armY * dir[1] + armZ * dir[2];
            if (!(arm > HaftTurnArm)) return 0;
            // (The way out, square to the shaft: what a turn about the grip can give.)
            double along = normal[0] * dir[0] + normal[1] * dir[1] + normal[2] * dir[2];
            double outX = normal[0] - dir[0] * along, outY = normal[1] - dir[1] * along, outZ = normal[2] - dir[2] * along;
            double square = JsMath.Sqrt(outX * outX + outY * outY + outZ * outZ);
            if (!(square > 0.2)) return 0;
            outX /= square; outY /= square; outZ /= square;
            WeaponSpec spec = weapon.Spec;
            double reach = N(spec.Length) + N(spec.Handle);
            double inertia = N(spec.Mass) * ((reach * reach) / 12 + N(spec.Balance) * N(spec.Balance));
            if (!(inertia > 1e-6)) return 0;
            double inverse = arm * arm / inertia;
            double angle = (penetration * inverse) / (total + inverse) / arm;
            double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
            dir[0] = dir[0] * cos + outX * sin;
            dir[1] = dir[1] * cos + outY * sin;
            dir[2] = dir[2] * cos + outZ * sin;
            double length = N(spec.Length);
            weapon.Tip[0] = attacker.X[hand] + dir[0] * length;
            weapon.Tip[1] = attacker.X[hand + 1] + dir[1] * length;
            weapon.Tip[2] = attacker.X[hand + 2] + dir[2] * length;
            // (The spin about the axis that carries the touch along the way out, dir x out: less than nothing, it was going in.)
            double[] spin = weapon.Spin;
            if (spin != null)
            {
                double axisX = dir[1] * outZ - dir[2] * outY, axisY = dir[2] * outX - dir[0] * outZ, axisZ = dir[0] * outY - dir[1] * outX;
                double going = spin[0] * axisX + spin[1] * axisY + spin[2] * axisZ;
                if (going < 0) { spin[0] -= axisX * going; spin[1] -= axisY * going; spin[2] -= axisZ * going; }
            }
            return inverse;
        }

        /// <summary>How long (s) a blade may be out of the part it wounded before its wound is shut to it: back on him after that, it lies on his skin.</summary>
        private const double WoundShuts = 0.05;

        /// <summary>The least arm from the grip to a touch for the weapon to be turned off it (m): nearer the hand, it is the hand that gives.</summary>
        private const double HaftTurnArm = 0.2;

        // physics.js:8560-8574, one share: the particle moved out by its part of the penetration.
        private static void Separate(Fighter fighter, int index, double share, double sign, double penetration, double total, double[] normal, bool weapon, bool struck, bool isAttacker)
        {
            double amount = (penetration * fighter.InvMass[index] * share) / total;
            for (int axis = 0; axis < 3; axis += 1)
            {
                fighter.X[index * 3 + axis] += sign * normal[axis] * amount;
                // A weapon resting in a body is held off it at the hand, far from
                // where it touches: move the hand without making that a speed, or
                // the push repeated each substep winds the arm up into a fling.
                // Nor, once the stroke has landed (`struck`), the man it is carried on into: the blow's momentum was his once, at the
                // impact (registerWeaponImpact, pushBack), and the club or haft going on after it is kept out of him, not struck
                // again each substep. (Made a speed, the push
                // repeated 240 times a second drove a man a kanabo had dropped into the floor at 10-17 m/s, faster than the club
                // itself was going: his shoulders and hands hit the ground at a fall's three times, "hand broken in the fall".)
                if (weapon && (isAttacker || struck)) fighter.Prev[index * 3 + axis] += sign * normal[axis] * amount;
            }
        }

        // JS truthiness of a value the census types loosely (punch.drove: true, or a number).
        private static bool Truthy(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return value.Bool;
                case JsKind.Number: return value.Number != 0 && !double.IsNaN(value.Number);
                case JsKind.String: return value.Text.Length != 0;
                default: return true;
            }
        }

        // JS truthiness of an optional number.
        private static bool Truthy(double? value) => value.HasValue && value.Value != 0 && !double.IsNaN(value.Value);

        /// <summary>P[`${side}Hand`].</summary>
        private static int HandOf(string side) => side == "l" ? P.LHand : side == "r" ? P.RHand : throw new System.InvalidOperationException("no hand " + side);

        /// <summary>P[name] (body.js:14), by the particle's name.</summary>
        private static int ParticleOf(string name)
        {
            switch (name)
            {
                case "head": return P.Head;
                case "neck": return P.Neck;
                case "lShoulder": return P.LShoulder;
                case "rShoulder": return P.RShoulder;
                case "lElbow": return P.LElbow;
                case "rElbow": return P.RElbow;
                case "lHand": return P.LHand;
                case "rHand": return P.RHand;
                case "pelvis": return P.Pelvis;
                case "lHip": return P.LHip;
                case "rHip": return P.RHip;
                case "lKnee": return P.LKnee;
                case "rKnee": return P.RKnee;
                case "lFoot": return P.LFoot;
                case "rFoot": return P.RFoot;
                default: throw new System.InvalidOperationException("no particle " + name);
            }
        }
    }
}
