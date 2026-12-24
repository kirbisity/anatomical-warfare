// Slice C7.3b (intent): each man's detail and the step's men (src/physics.js:5257-5302 stepEveryOf, physicalMen; :5880-6203 coarseStride,
// fightTier, chooseDetail and its exchanges, holdPoseVelocity, the proxies' beat and pose, carryProxyRider), the step's Proxies phase
// (:5195-5207) and the blocks paid for (:3213-3244 blockerOf, payForBlocks: the Blocks phase, :5236). The source's module-level
// detailBefore, detailGrid, targetedIds, seenExchanges and watchX/Z/Far (:5902-5904, :6018-6023) are the engine's PhysicsState fields.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        private static CfgWorld Cw(World world) => world.Tables.Config.World;

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>`new Float32Array(count)`: `count` zeros.</summary>
        private static float[] NewF32(int count)
        {
            float[] zerosF32 = null;
            System.Array.Resize(ref zerosF32, count);
            return zerosF32;
        }

        // ---- the step's men (physics.js:5257-5302) ----------------------------------------------------------------------------------------

        /// <summary>:5257 stepEveryOf(detail, stride): the substeps between a man's steps by his detail.</summary>
        private static double StepEveryOf(World world, string detail, double stride) =>
            detail == FighterDetails.Full ? 1 : detail == FighterDetails.Coarse ? stride : detail == FighterDetails.Unseen ? Cw(world).Tiers.Unseen.Stride : 0;

        /// <summary>A Uint8Array element store (ToUint8: truncated, modulo 256).</summary>
        private static byte ToUint8(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
            double whole = value < 0 ? Math.Ceiling(value) : Math.Floor(value);
            double wrapped = whole % 256;
            if (wrapped < 0) wrapped += 256;
            return (byte)wrapped;
        }

        /// <summary>
        /// :5262 physicalMen(world, stride): the step's flat arrays (stepEvery, posed, bodies, bodyIndex) from each man's detail as chooseDetail
        /// left it, and the step's counts (world.stepLoad); returns `bodies`.
        /// </summary>
        public static List<Fighter> PhysicalMen(World world, double stride)
        {
            PhysicsState state = world.Engine.Physics;
            List<Fighter> fighters = world.Fighters;
            int count = fighters.Count;
            if (state.StepEvery.Length < count)
            {
                state.StepEvery = new byte[count * 2];
                state.Posed = new byte[count * 2];
            }
            state.Bodies.Clear();
            state.BodyIndex.Clear();
            // The step's counts, for the cost model (detailload.js modelledCost): how many men of each rate, how many horses of each.
            if (world.StepLoad == null)
            {
                world.StepLoad = new StepLoad();
            }
            StepLoad load = world.StepLoad;
            load.Full = 0;
            load.Unseen = 0;
            load.Coarse = 0;
            load.Pose = 0;
            load.HorseFull = 0;
            load.HorseCoarse = 0;
            List<Horse> horses = world.Horses;
            for (int i = 0; i < horses.Count; i++) // js-for-of
            {
                Horse horse = horses[i];
                if (horse.Detail == "coarse") load.HorseCoarse += 1;
                else if (horse.State != "down") load.HorseFull += 1;
            }
            List<List<int>> crowdNeighbours = state.CrowdNeighbours;
            for (int index = 0; index < count; index += 1)
            {
                Fighter fighter = fighters[index];
                bool pose = fighter.Detail == FighterDetails.Proxy;
                state.Posed[index] = pose ? (byte)1 : (byte)0;
                state.StepEvery[index] = ToUint8(StepEveryOf(world, fighter.Detail, stride));
                // (A man left lying, or of a level's sleeping section, costs nothing.)
                if (!Solver.Gone(world.Tables, fighter))
                {
                    if (pose) load.Pose += 1;
                    else if (fighter.Detail == FighterDetails.Full) load.Full += 1;
                    else if (fighter.Detail == FighterDetails.Unseen) load.Unseen += 1;
                    else load.Coarse += 1;
                }
                // (The contacts' lists of a man not among the bodies are left empty: collideCrowd fills only the bodies'.)
                if (index < crowdNeighbours.Count && crowdNeighbours[index] != null) crowdNeighbours[index].Clear();
                if (pose && fighter.Halves == null && fighter.Clinch == null && fighter.Pin == null) continue;
                state.Bodies.Add(fighter);
                state.BodyIndex.Add(index);
            }
            return state.Bodies;
        }

        /// <summary>The PhysicalMen phase (physics.js:5120-5123): `h`, the coarse stride, then physicalMen; h and stride kept for the substeps.</summary>
        public static void PhysicalMenPhase(World world, double dt)
        {
            PhysicsState state = world.Engine.Physics;
            state.H = dt / Cw(world).Substeps;
            state.Stride = (int)CoarseStride(world);
            PhysicalMen(world, state.Stride.Value);
        }

        // ---- the fight's tier and each man's detail (physics.js:5880-6203) ----------------------------------------------------------------

        /// <summary>:5880 coarseStride(world): WORLD.tiers.stride[fightTier(world)] ?? 1.</summary>
        public static double CoarseStride(World world)
        {
            double tier = FightTier(world);
            CfgWorldTiersStride stride = Cw(world).Tiers.Stride;
            return tier == 3 ? stride.K3 : tier == 4 ? stride.K4 : 1;
        }

        /// <summary>:5885 fightTier(world): which tier of detail the fight is in, by its size: 1 (a one-on-one's) to 4.</summary>
        public static double FightTier(World world)
        {
            // In a level, only the men awake count (world.awake, kept by levelmode/stage.js).
            double count = world.Awake ?? world.Fighters.Count;
            CfgWorldTiers tiers = Cw(world).Tiers;
            return count <= tiers.Full ? 1 : count <= tiers.Grid ? 2 : count <= tiers.Coarse ? 3 : 4;
        }

        /// <summary>
        /// :5906 chooseDetail(world): each fighter's detail this step ('full', 'unseen', 'coarse' or 'proxy'), then the horses' after their riders,
        /// and a man come back into the physics from a pose given his previous places and the pose's velocity.
        /// </summary>
        public static void ChooseDetail(World world)
        {
            PhysicsState state = world.Engine.Physics;
            CfgWorldTiers tiers = Cw(world).Tiers;
            TableDuelTable table = world.Tables.Config.TableDuel;
            List<Fighter> fighters = world.Fighters;
            double tier = FightTier(world);
            List<string> previous = state.DetailBefore;
            previous.Clear();
            for (int i = 0; i < fighters.Count; i++) previous.Add(fighters[i].Detail); // js-for-of
            if (tier < 3)
            {
                for (int i = 0; i < fighters.Count; i++) SetDetail(fighters[i], FighterDetails.Full); // js-for-of
            }
            else
            {
                FloorGrid grid = Timers.FillGrid(state.DetailGrid, fighters, tiers.EngageRange);
                OrderedSet<int> targeted = state.TargetedIds;
                targeted.Clear();
                // Played as one man (ai.js AI.perceive sets each man's `unperceived` at his think): the exchanges he perceives.
                // (Or watched, in a large battle, from what the camera looks at: tableduel.js watchPlace.)
                bool played = TableDuelFns.WatchPlace(world) != null;
                if (played) MarkSeenExchanges(world);
                // A large battle's shots from afar (TABLE_DUEL shotPose): see farShot.
                bool shotPose = played && TableDuelFns.TableOn(world) && table.ShotPose;
                for (int i = 0; i < fighters.Count; i++) // js-for-of
                {
                    Fighter fighter = fighters[i];
                    if (fighter.Punch == null) continue;
                    // (A man shot at from afar whom the player does not perceive is struck at by nothing yet: the arrow strikes him where
                    // he stands, pose or not, physics/ranged.js flyArrows, and from the hit he is in the physics, `hitMemory`.)
                    if (shotPose && fighter.Punch.Spec.Path == "aim" && FighterAt(world, fighter.Punch.Target)?.Unperceived == true) continue;
                    // (targeted.add(null) for a stroke at a place: no man's id, so has() never finds it.)
                    if (fighter.Punch.Target.HasValue) targeted.Add((int)fighter.Punch.Target.Value);
                }
                for (int index = 0; index < fighters.Count; index += 1)
                {
                    Fighter fighter = fighters[index];
                    if (fighter.Dormant == true) continue;
                    if (Solver.Gone(world.Tables, fighter))
                    {
                        SetDetail(fighter, FighterDetails.Coarse);
                        continue;
                    }
                    // An exchange decided by the table, and a ghost (tableduel.js): poses.
                    if (fighter.TableDuel != null || fighter.Ghost == true)
                    {
                        SetDetail(fighter, FighterDetails.Proxy);
                        continue;
                    }
                    double lastHit = double.NegativeInfinity;
                    double[] hitAt = fighter.HitAt;
                    for (int k = 0; k < hitAt.Length; k++) lastHit = Js.Max(lastHit, hitAt[k]); // js-for-of
                    // In an exchange now: striking, struck at, just hit, holding or held, getting up.
                    bool exchanging = (world.KeepFull != null && world.KeepFull.Contains(fighter.Id)) || (fighter.Punch != null && !(shotPose && FarShot(world, fighter)))
                        || fighter.Rush != null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null
                        || targeted.Contains(fighter.Id) || lastHit > world.Time - tiers.HitMemory || fighter.State == FighterStates.Rising;
                    // (A rider whose horse is going down or is in the air is in full: he may be thrown.)
                    bool unsteady = fighter.Mount != null && (fighter.Mount.State != "up" || fighter.Mount.Air != null);
                    // An exchange at hand neither man of which the player perceives, or perceives within WORLD.tiers.unseen.far of him, is
                    // stepped at the coarser rate (WORLD.tiers.unseen).
                    if (exchanging || unsteady) SetDetail(fighter, played && !unsteady && UnseenExchange(world, fighter) ? FighterDetails.Unseen : FighterDetails.Full);
                    // A man standing in the ranks behind the front (formation.js) is only a pose, enemy near or not.
                    else if (fighter.Slot != null && fighter.InFront != true && fighter.State == FighterStates.Up && FormationOf(world, fighter) != null) SetDetail(fighter, FighterDetails.Proxy);
                    else if (tier == 3 || fighter.State != FighterStates.Up) SetDetail(fighter, FighterDetails.Coarse);
                    else if (fighter.Mount != null) SetDetail(fighter, FoeWithin(world, grid, index, tiers.EngageRange + tiers.RiderLead * Math.Abs(fighter.Mount.Speed)) ? FighterDetails.Coarse : FighterDetails.Proxy);
                    else SetDetail(fighter, EnemyNear(world, Timers.GridNear(grid, index), fighter) ? FighterDetails.Coarse : FighterDetails.Proxy);
                }
            }
            // A dormant man is a pose that is never worked out: out of the contacts like any proxy, and not drawn.
            if (world.Awake.HasValue) for (int i = 0; i < fighters.Count; i++) if (fighters[i].Dormant == true) SetDetail(fighters[i], FighterDetails.Proxy); // js-for-of
            // A large battle played as one man (the table on): a pose on foot the player does not perceive is worked out on the ghosts'
            // beat (TABLE_DUEL `poseFar`; proxyEveryOf), and a horse he does not watch close to steps with the coarse men whatever is
            // near it (`horseFar`; physics/mounted.js chooseHorseDetail).
            bool lean = tier >= 3 && TableDuelFns.TableOn(world) && TableDuelFns.WatchPlace(world) != null;
            for (int i = 0; i < fighters.Count; i++) // js-for-of
            {
                Fighter fighter = fighters[i];
                // (`(...) || undefined`: true, or the key holding undefined.)
                if (lean && table.PoseFar && fighter.Detail == FighterDetails.Proxy && fighter.Unperceived == true && fighter.Mount == null)
                {
                    fighter.PoseFar = true;
                    fighter.JsSet("poseFar");
                }
                else
                {
                    fighter.PoseFar = null;
                    fighter.JsSetUndefined("poseFar");
                }
            }
            // (The horses after their riders: a horse goes by its rider's detail, and by the enemy near it.)
            if (world.Horses.Count > 0) Mounted.ChooseHorseDetail(world, tier, lean && table.HorseFar ? HorseWatched : (Func<World, Horse, bool>)null);
            // Back into the physics from a pose: moving as the pose was. (A pose touches no one: a man may have walked into it. This
            // step that overlap is put right as a placement, not a speed: pushApart.)
            for (int index = 0; index < fighters.Count; index += 1)
            {
                Fighter fighter = fighters[index];
                if (previous[index] == FighterDetails.Proxy && fighter.Detail != FighterDetails.Proxy)
                {
                    double h = world.LastDt / Cw(world).Substeps;
                    for (int at = 0; at < fighter.X.Length; at += 1) fighter.Prev[at] = fighter.X[at] - fighter.V[at] * h;
                    fighter.UnposedAt = world.Steps;
                    float[] poseF32 = NewF32(fighter.V.Length);
                    for (int at = 0; at < poseF32.Length; at += 1) poseF32[at] = JsMath.Fround(fighter.V[at]);
                    fighter.PoseVelocityF32 = poseF32;
                }
            }
        }

        /// <summary>`fighter.detail = value` (a key of createFighter's literal, so never a new one).</summary>
        private static void SetDetail(Fighter fighter, string detail) => fighter.Detail = detail;

        /// <summary>`world.fighters[index]` for an index that may be null (a stroke at a place): undefined there.</summary>
        private static Fighter FighterAt(World world, double? index)
        {
            if (!index.HasValue) return null;
            double at = index.Value;
            return at >= 0 && at < world.Fighters.Count && at == Math.Floor(at) ? world.Fighters[(int)at] : null;
        }

        /// <summary>`world.formations?.[fighter.formation]`: his formation, or null.</summary>
        private static Formation FormationOf(World world, Fighter fighter)
        {
            if (world.Formations == null || fighter.Formation == null) return null;
            return world.Formations.TryGetValue(fighter.Formation, out Formation formation) ? formation : null;
        }

        /// <summary>
        /// :5990 holdPoseVelocity(world, fighter, span): the step a man comes back into the physics from a pose inside another man, his parts go on
        /// as the pose was moving (a placement, not a speed); any other step the pose's velocity is let go.
        /// </summary>
        public static void HoldPoseVelocity(World world, Fighter fighter, double span)
        {
            float[] poseF32 = fighter.PoseVelocityF32;
            if (fighter.UnposedAt != world.Steps)
            {
                fighter.PoseVelocityF32 = null;
                fighter.JsSet("poseVelocity");
                return;
            }
            if (fighter.PoseOverlapAt != world.Steps) return;
            for (int index = 0; index < fighter.V.Length; index += 1)
            {
                fighter.V[index] = poseF32[index];
                fighter.Prev[index] = fighter.X[index] - poseF32[index] * span;
            }
        }

        /// <summary>:6013 farShot(fighter): a man's stroke an aimed shot on foot, himself not watched close to.</summary>
        private static bool FarShot(World world, Fighter fighter) => fighter.Punch.Spec.Path == "aim" && fighter.Mount == null && !Watched(world, fighter);

        /// <summary>:6029 watched(fighter): perceived, and within WORLD.tiers.unseen.far of the man played (markSeenExchanges' place).</summary>
        private static bool Watched(World world, Fighter fighter)
        {
            if (fighter.Unperceived == true) return false;
            PhysicsState state = world.Engine.Physics;
            int pelvis = P.Pelvis * 3;
            return JsMath.Pow(fighter.X[pelvis] - state.WatchX, 2) + JsMath.Pow(fighter.X[pelvis + 2] - state.WatchZ, 2) < state.WatchFar * state.WatchFar;
        }

        /// <summary>:6045 markSeenExchanges(world): who must be stepped in full for the man he is in an exchange with.</summary>
        private static void MarkSeenExchanges(World world)
        {
            PhysicsState state = world.Engine.Physics;
            state.SeenExchanges.Clear();
            List<Fighter> fighters = world.Fighters;
            // (Where he stands, or what the camera looks at with nobody in the fight to stand: tableduel.js watchPlace.)
            double[] place = TableDuelFns.WatchPlace(world);
            // (In a large battle the reach he watches exchanges within shrinks with the circle of men in full: tableduel.js fullCircle.)
            state.WatchFar = place != null ? (TableDuelFns.TableOn(world) ? TableDuelFns.FullCircleOf(world).Watch : Cw(world).Tiers.Unseen.Far) : double.PositiveInfinity;
            if (place != null)
            {
                state.WatchX = place[0];
                state.WatchZ = place[1];
            }
            for (int i = 0; i < fighters.Count; i++) // js-for-of
            {
                Fighter fighter = fighters[i];
                if (fighter.Punch != null) MarkExchange(world, fighters, fighter, fighter.Punch.Target);
                MarkExchange(world, fighters, fighter, fighter.Focus);
                if (fighter.Clinch != null) state.SeenExchanges.Add((int)fighter.Clinch.Target);
                if (fighter.Pin != null) state.SeenExchanges.Add((int)fighter.Pin.Target);
            }
        }

        /// <summary>:6069 markExchange(fighters, fighter, other): one pair within reach of each other, each in full if the other is watched.</summary>
        private static void MarkExchange(World world, List<Fighter> fighters, Fighter fighter, double? other)
        {
            if (!other.HasValue) return;
            Fighter them = FighterAt(world, other);
            if (them == null) return;
            CfgWorld cfg = Cw(world);
            double reach = cfg.ContactRange + cfg.ContactMargin + BeyondBody(cfg, fighter) + BeyondBody(cfg, them);
            int pelvis = P.Pelvis * 3;
            if (JsMath.Pow(fighter.X[pelvis] - them.X[pelvis], 2) + JsMath.Pow(fighter.X[pelvis + 2] - them.X[pelvis + 2], 2) > reach * reach) return;
            PhysicsState state = world.Engine.Physics;
            if (Watched(world, fighter)) state.SeenExchanges.Add((int)other.Value);
            if (Watched(world, them)) state.SeenExchanges.Add(fighter.Id);
        }

        /// <summary>:6084 unseenExchange(world, fighter): an exchange the player does not perceive, or only far off, that may step coarser.</summary>
        private static bool UnseenExchange(World world, Fighter fighter) =>
            !Watched(world, fighter) && (fighter.State == FighterStates.Up || fighter.State == FighterStates.Rising) && fighter.Mount == null && fighter.Clinch == null
            && fighter.Pin == null && fighter.Pickup == null && !(world.KeepFull != null && world.KeepFull.Contains(fighter.Id)) && !world.Engine.Physics.SeenExchanges.Contains(fighter.Id);

        /// <summary>:6090 enemyNear(world, near, fighter): any of `near` (indices) an enemy of his corner still in it.</summary>
        private static bool EnemyNear(World world, List<double> near, Fighter fighter)
        {
            for (int k = 0; k < near.Count; k += 1)
            {
                Fighter other = world.Fighters[(int)near[k]];
                if (other.Corner != fighter.Corner && other.State != FighterStates.Out) return true;
            }
            return false;
        }

        /// <summary>:6099 foeWithin(world, grid, index, range): a man not of his side and not out within `range` m of fighter `index`.</summary>
        private static bool FoeWithin(World world, FloorGrid grid, int index, double range)
        {
            Fighter fighter = world.Fighters[index];
            double x = grid.X[index];
            double z = grid.Z[index];
            for (int at = 0; at < world.Fighters.Count; at += 1)
            {
                Fighter other = world.Fighters[at];
                if (other.Corner != fighter.Corner && other.State != FighterStates.Out && JsMath.Pow(grid.X[at] - x, 2) + JsMath.Pow(grid.Z[at] - z, 2) < range * range) return true;
            }
            return false;
        }

        /// <summary>:6158 horseWatched(world, horse): its rider watched, or, loose, the horse itself within WORLD.tiers.unseen.far of him.</summary>
        private static bool HorseWatched(World world, Horse horse)
        {
            Fighter rider = horse.Rider.HasValue ? FighterAt(world, horse.Rider) : null;
            if (rider != null && rider.Mount == horse) return Watched(world, rider);
            PhysicsState state = world.Engine.Physics;
            return JsMath.Pow(horse.At[0] - state.WatchX, 2) + JsMath.Pow(horse.At[1] - state.WatchZ, 2) < state.WatchFar * state.WatchFar;
        }

        /// <summary>
        /// physics.js:8017 beyondBody(fighter): how far (m) the weapon he holds reaches past what a body can, as his last reachBound has it.
        /// A verbatim copy of Contacts.BeyondBody (C7.4a, private there): I1 shares one.
        /// </summary>
        private static double BeyondBody(CfgWorld cfg, Fighter fighter) =>
            fighter.Weapon != null && fighter.Weapon.Held ? Js.Max(0, (fighter.ReachBound ?? 0) - Contacts.ReachMargin - cfg.BodyReach) : 0;

        // physics.js:8361 REACH_MARGIN is Contacts.ReachMargin (generated: Tools~/gen-physicsconsts.mjs), one constant for both.

        // ---- the proxies (physics.js:5195-5207, :6116-6203) -------------------------------------------------------------------------------

        /// <summary>
        /// The Proxies phase (physics.js:5195-5207): each pose (not dormant, not cut in two) carried by his horse, or on his beat posed again
        /// where his muscles would take him, the pose he leaves kept for the drawing.
        /// </summary>
        public static void Proxies(World world, double dt)
        {
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i++) // js-for-of
            {
                Fighter fighter = fighters[i];
                if (fighter.Detail != FighterDetails.Proxy || fighter.Dormant == true || fighter.Halves != null) continue;
                if (fighter.Mount != null) CarryProxyRider(world, fighter, dt);
                else if (ProxyBeat(world, fighter))
                {
                    // The pose he is leaving, and when: drawn between it and the new one until the next beat (main.js smoothProxies), so on
                    // screen he moves every frame though he is posed every `proxyEvery` steps.
                    if (fighter.ProxyFromF32 == null)
                    {
                        fighter.ProxyFromF32 = NewF32(fighter.X.Length);
                        fighter.JsSet("proxyFrom");
                    }
                    float[] fromF32 = fighter.ProxyFromF32;
                    for (int at = 0; at < fighter.X.Length; at += 1) fromF32[at] = JsMath.Fround(fighter.X[at]);
                    // (His own list and its arrays, written over each beat: read by the drawing between beats.)
                    List<double[]> dirs = fighter.ProxyDirs;
                    if (dirs == null || dirs.Count != 2) fighter.ProxyDirs = new List<double[]>(2) { Copy(fighter.Weapon?.Dir), Copy(fighter.OffWeapon?.Dir) };
                    else
                    {
                        dirs[0] = CopyInto(dirs[0], fighter.Weapon?.Dir);
                        dirs[1] = CopyInto(dirs[1], fighter.OffWeapon?.Dir);
                    }
                    fighter.ProxyAt = world.Steps;
                    fighter.JsSet("proxyAt");
                    fighter.ProxyEvery = ProxyEveryOf(world, fighter);
                    PoseProxy(world, fighter, dt * fighter.ProxyEvery.Value);
                }
            }
        }

        private static double[] Copy(double[] a) => a == null ? null : (double[])a.Clone();

        private static double[] CopyInto(double[] into, double[] a)
        {
            if (a == null || into == null || into.Length != a.Length) return Copy(a);
            System.Array.Copy(a, into, a.Length);
            return into;
        }

        /// <summary>
        /// :6116 carryProxyRider(world, fighter, dt): a rider who is a pose, carried by his horse as one piece (his seat where the saddle is),
        /// posed again on his beat, all of him at the saddle's speed.
        /// </summary>
        private static void CarryProxyRider(World world, Fighter fighter, double dt)
        {
            int pelvis = P.Pelvis * 3;
            double[] before = { fighter.X[pelvis], fighter.X[pelvis + 1], fighter.X[pelvis + 2] };
            Mounted.SeatRider(world, fighter, dt);
            double[] shift = { fighter.X[pelvis] - before[0], fighter.X[pelvis + 1] - before[1], fighter.X[pelvis + 2] - before[2] };
            for (int index = 0; index < P.Count; index += 1)
            {
                if (Mounted.IsSeatedParticle(index)) continue;
                for (int axis = 0; axis < 3; axis += 1) fighter.X[index * 3 + axis] += shift[axis];
            }
            CarryTip(fighter.Weapon, shift);
            CarryTip(fighter.OffWeapon, shift);
            if (ProxyBeat(world, fighter))
            {
                PoseProxy(world, fighter, dt * Cw(world).Tiers.ProxyEvery);
                Mounted.SeatRider(world, fighter, dt);
            }
            double[] carrier = fighter.Carrier;
            for (int index = 0; index < P.Count; index += 1)
            {
                for (int axis = 0; axis < 3; axis += 1)
                {
                    fighter.V[index * 3 + axis] = carrier[axis];
                    fighter.Prev[index * 3 + axis] = fighter.X[index * 3 + axis] - carrier[axis] * dt;
                }
            }
            // (The same array as his carrier, as the source's `weapon.tipVelocity = carrier`.)
            if (fighter.Weapon != null && fighter.Weapon.Held) fighter.Weapon.TipVelocity = carrier;
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held) fighter.OffWeapon.TipVelocity = carrier;
        }

        /// <summary>
        /// X1 (PARITY Deviations; not the source's): a pose on foot carried as his stance went over the span `dt`, before it is eased. His
        /// muscles drive every part above his feet at its anchor's speed, down to the pelvis's, which is his stance's (standingTarget's
        /// velocity): so all of him but his feet (which go where his steps put them) moves by his stance's velocity over the span, and no
        /// further along it than his pelvis has to go to stand where his stance puts it (a stance stopped by a wall, an edge or a crowd
        /// carries him only as far as it went). The source eased the travel with the shape, each part from where its anchor stood before
        /// this pose (physics.js:6168 poses them in PARTICLES' order, the head before the neck before the pelvis): every part lagged its
        /// anchor by its own ease, the lags added up the chain, and a running man's trunk and head fell back by his speed (a pose every two
        /// steps at 5 m/s: the neck some 0.4 m behind his hips).
        /// </summary>
        private static void CarryProxy(World world, Fighter fighter, double dt)
        {
            double vx = fighter.RootVelocity[0], vz = fighter.RootVelocity[1];
            double pace = vx * vx + vz * vz;
            if (!(pace > 1e-12) || !(dt > 0)) return;
            // (Where his stance puts his pelvis now: its muscle's target, as the pose below reads it.)
            Motors.MotorTarget(world, fighter, P.Pelvis);
            double[] aim = world.Engine.Physics.MotorAim;
            int pelvis = P.Pelvis * 3;
            double share = ((aim[0] - fighter.X[pelvis]) * vx + (aim[2] - fighter.X[pelvis + 2]) * vz) / (pace * dt);
            share = Js.Max(0, Js.Min(1, share));
            if (!(share > 0)) return;
            double cx = vx * dt * share, cz = vz * dt * share;
            ParticleInfo[] info = world.Tables.ParticleInfo;
            for (int index = 0; index < P.Count; index += 1)
            {
                if (info[index].Foot) continue;
                fighter.X[index * 3] += cx;
                fighter.X[index * 3 + 2] += cz;
            }
        }

        /// <summary>:6127 `if (weapon?.held && weapon.tip) weapon.tip = vec.add(weapon.tip, shift)`.</summary>
        private static void CarryTip(Weapon weapon, double[] shift)
        {
            if (weapon != null && weapon.Held && weapon.Tip != null) weapon.Tip = V3.Add(weapon.Tip, shift);
        }

        /// <summary>:6141 proxyBeat(world, fighter): whether this step is a proxy's beat (each on his own, spread by his id).</summary>
        public static bool ProxyBeat(World world, Fighter fighter) => (N(world.Steps) + fighter.Id) % ProxyEveryOf(world, fighter) == 0;

        /// <summary>:6149 proxyEveryOf(fighter): how many steps apart a proxy is posed (a ghost on foot, or a far pose on foot: ghostEvery).</summary>
        public static double ProxyEveryOf(World world, Fighter fighter) =>
            (fighter.Ghost == true || fighter.PoseFar == true) && fighter.Mount == null ? (world.Engine.Pace.Level > 0 ? world.Engine.Pace.PoseEvery : Cw(world).Tiers.GhostEvery) : Cw(world).Tiers.ProxyEvery;

        /// <summary>
        /// :6168 poseProxy(fighter, dt): each part eased to where its muscles would take it, no dynamics; the feet kept off relief; the weapons
        /// follow. A man on foot is first carried as his stance went over the span (CarryProxy: X1, PARITY Deviations), so the ease is of
        /// his pose's shape, not of his travel.
        /// </summary>
        private static void PoseProxy(World world, Fighter fighter, double dt)
        {
            // Eased towards the pose, not snapped to it: he came from wherever the physics left him.
            double follow = Js.Min(1, dt * Cw(world).Tiers.ProxyFollow);
            double[] motorAim = world.Engine.Physics.MotorAim;
            for (int at = 0; at < P.Count * 3; at += 1) fighter.Prev[at] = fighter.X[at];
            // (A rider is carried by his horse already, carryProxyRider.)
            if (fighter.Mount == null) CarryProxy(world, fighter, dt);
            for (int index = 0; index < P.Count; index += 1)
            {
                Motors.MotorTarget(world, fighter, index);
                double[] target = fighter.Targets[index];
                target[0] = motorAim[0];
                target[1] = motorAim[1];
                target[2] = motorAim[2];
                for (int axis = 0; axis < 3; axis += 1)
                {
                    int at = index * 3 + axis;
                    fighter.X[at] += (target[axis] - fighter.X[at]) * follow;
                    fighter.V[at] = (fighter.X[at] - fighter.Prev[at]) / dt;
                }
            }
            Solver.SolveConstraints(fighter, dt);
            // On relief his feet are not left under the ground: eased after his pose, he lags it up a slope. Only a lag (the ground
            // within a step over the foot): a foot against a face (a rampart's, a bank's) is not lifted up it.
            GridWorks works = FieldWorks.WorksOf(world.Memo, fighter.Arena);
            if (works != null && works.Relief)
            {
                for (int k = 0; k < 2; k++) // js-for-of
                {
                    int index = k == 0 ? P.LFoot : P.RFoot;
                    double floor = fighter.Radius[index] + FieldWorks.ReliefAt(works, fighter.X[index * 3], fighter.X[index * 3 + 2]);
                    double under = floor - fighter.X[index * 3 + 1];
                    if (under > 0 && under < Cw(world).Terrain.StepUp) fighter.X[index * 3 + 1] = floor;
                }
            }
            if (fighter.Weapon != null && fighter.Weapon.Held) WeaponPose.UpdateWeapon(world, fighter, dt, fighter.Weapon);
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held) WeaponPose.UpdateWeapon(world, fighter, dt, fighter.OffWeapon);
        }

        // ---- the blocks paid for (physics.js:3221-3244) -----------------------------------------------------------------------------------

        /// <summary>:3221 blockerOf(event): the man whose block took the blow, or null (undefined).</summary>
        private static double? BlockerOf(SimEvent simEvent)
        {
            if (simEvent.Kind == "blocked") return simEvent.Defender;
            if (simEvent.Kind == "bladeBlock") return simEvent.Attacker;
            if (simEvent.Kind == "parry" || simEvent.Kind == "beatenThrough") return simEvent.Fighter;
            // A deflect's meeting is paid by the man deflected, not the man who deflected it (WORLD.deflect).
            if (simEvent.Kind == "deflect") return simEvent.Attacker;
            return null;
        }

        /// <summary>The Blocks phase, :3231 payForBlocks(world): each blow taken on a block this step costs its blocker stamina by its energy.</summary>
        public static void PayForBlocks(World world)
        {
            List<SimEvent> events = world.Events;
            CfgWorld cfg = Cw(world);
            if ((world.BlockCursor ?? 0) > events.Count) SetBlockCursor(world, events.Count);
            for (double index = world.BlockCursor ?? 0; index < events.Count; index += 1)
            {
                SimEvent simEvent = events[(int)index];
                Fighter blocker = FighterAt(world, BlockerOf(simEvent));
                if (blocker == null || blocker.Body.Gear.Machine) continue;
                // (A shield's block has its impulse and closing speed: the energy is half their product over 1 + restitution.)
                double energy = simEvent.Energy ?? 0.5 * (simEvent.Impulse ?? 0) * (simEvent.Speed ?? 0) / (1 + cfg.Restitution);
                if (energy > 0) DrawStamina(world, blocker, energy * cfg.GuardHeld.PerJoule / N(blocker.Body.Aerobic));
            }
            SetBlockCursor(world, events.Count);
        }

        private static void SetBlockCursor(World world, double at)
        {
            bool fresh = !world.BlockCursor.HasValue;
            world.BlockCursor = at;
            if (fresh) world.JsSet("blockCursor");
        }
    }
}
