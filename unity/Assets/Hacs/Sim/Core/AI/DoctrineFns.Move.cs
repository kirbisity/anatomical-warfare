// src/doctrine.js's part of `decide` (slice C8k, B5's that a foot fight reaches), line for line in the source's order: doctrineFocus
// (doctrine.js:433), doctrineMove (:685), doctrineHoldsFire (:705), fileBehindPikes (:728), unhorsedMove (:769), lineMove (:783),
// betaFallsBack (:863). doctrineKeepsPlace (:904) is C8b6's (CommandFns.Keep.cs), podNow (:170) too: it answers whether he has a pod
// (false where the source's is null) and throws on a side of pods (podOf), so every function here returns on its first lines for a side
// that does not fight by pods, as the source does, and stops at podNow for one that does. The rest is written against the census' types:
// the side's picture (world.doctrine[corner]: Doctrine), his pod's state (fighter.pod: Pod), the volleys (world.doctrineVolley: DoctrineVolley).
// What the census never saw is read as absent and throws where written (D19, needs/c8k.md; the tripwire in AiOrdersGoldenTests): the pod's
// `spot`, a volley made fresh ({ opened: -Infinity, rank: null }, no count: DoctrineVolley's doubles cannot hold it). The pod's `retargetAt`
// is the census' since CENSUS-3 (pods:gamma).
// podOf (:136), gammaPrey (:398) and lancerPrey (:361) are B5's (DoctrineFns.Ride.cs; the placeholders swapped).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class DoctrineFns
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>`x ?? fallback` on a table's number the generator types required (NaN: the key absent; JSON holds no NaN).</summary>
        private static double Or(double x, double fallback) => double.IsNaN(x) ? fallback : x;

        /// <summary>podNow's pod by its name: C8b6's PodNow answers false where the source's is null, and throws where it is a pod (podOf).</summary>
        private static string PodNowOf(AiData d, World world, Fighter fighter) => PodNow(d, world, fighter) ? PodOf(fighter) : null;

        /// <summary>doctrine.js:280 pictureOf: his side's picture of the field (keepDoctrine), or null.</summary>
        private static Doctrine PictureOf(World world, Fighter fighter) =>
            world.Doctrine != null && world.Doctrine.TryGetValue(fighter.Corner, out Doctrine picture) ? picture : null;

        /// <summary>`world.fighters[id]`: undefined (null) past the list.</summary>
        private static Fighter ManAt(World world, double id) => id >= 0 && id < world.Fighters.Count && id == System.Math.Floor(id) ? world.Fighters[(int)id] : null;

        /// <summary>`state.target === null ? null : world.fighters[state.target]`.</summary>
        private static Fighter PodTargetOf(World world, Pod state) => state.Target == null ? null : ManAt(world, state.Target.Value);

        /// <summary>`fighter.pod ??= { phase, since: world.time, target: null }`.</summary>
        private static Pod PodOrNew(World world, Fighter fighter, string phase)
        {
            if (fighter.Pod == null)
            {
                fighter.Pod = new Pod { Phase = phase, Since = world.Time, Target = null };
                fighter.Pod.JsKeysFrom("phase", "since", "target"); // doctrine.js:437 the literal's keys (Pod is key-logged: A5a-null)
                fighter.JsSet("pod");
            }
            return fighter.Pod;
        }

        // ---- the pod's keys the census never saw (D19) --------------------------------------------------------------------------------------

        /// <summary>`state.spot`: a key Pod does not declare (census), read as absent (D19).</summary>
        internal static double[] PodSpotOf(Pod state) => null;

        /// <summary>`state.retargetAt`: when a gamma or a lancer next picks his man afresh (absent: now).</summary>
        internal static double? PodRetargetAtOf(Pod state) => state.RetargetAt;

        /// <summary>`state.retargetAt = value`.</summary>
        private static void SetPodRetargetAt(Pod state, double value)
        {
            state.RetargetAt = value;
            state.JsSet("retargetAt");
        }

        /// <summary>`state.spot = value`: a key Pod cannot hold.</summary>
        private static void SetPodKey(string site, string key) =>
            throw new NotPortedException(site + ": fighter.pod." + key + ", a key the census never saw (needs/c8k.md)");

        private static void SetFeet(Fighter fighter, double[] goTo, double move, double strafe, bool running)
        {
            fighter.GoTo = goTo;
            fighter.JsSet("goTo");
            fighter.Move = move;
            fighter.JsSet("move");
            fighter.Strafe = strafe;
            fighter.JsSet("strafe");
            fighter.Running = running;
            fighter.JsSet("running");
        }

        private static void FocusOn(Fighter fighter, Fighter target)
        {
            fighter.Focus = target.Id;
            fighter.JsSet("focus");
        }

        // ---- doctrine.js:433 doctrineFocus -------------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:433 doctrineFocus(world, fighter, chosen, { fouled = null } = {}): the man he goes for under his pod's doctrine, after his
        /// own choice `chosen`: an alpha charging, his prize; a gamma, his prey; a lancer, the dearest rider; a gunner of delta, an enemy pinned
        /// by the epsilons or betas whose lane is clear (`fouled`: ai.js laneFouled); else `chosen`.
        /// </summary>
        public static Fighter DoctrineFocus(AiData d, World world, Fighter fighter, Fighter chosen, DoctrineFocusOptions options = null)
        {
            LaneFouledFn fouled = options?.Fouled;
            string pod = PodNowOf(d, world, fighter);
            Doctrine picture = !string.IsNullOrEmpty(pod) ? PictureOf(world, fighter) : null;
            if (picture == null) return chosen;
            Pod state = PodOrNew(world, fighter, pod == "alpha" ? "reserve" : pod == "gamma" ? "flank" : "free");
            var pods = d.Doctrine.Doctrine.Pods;
            if (pod == "alpha" && fighter.Mount != null)
            {
                Fighter target = PodTargetOf(world, state);
                if (state.Phase == "charge" && target != null && DocUp(target))
                {
                    FocusOn(fighter, target);
                    return target;
                }
                return chosen;
            }
            if (pod == "gamma" && fighter.Mount != null)
            {
                Fighter target = PodTargetOf(world, state);
                if (target == null || !DocUp(target) || world.Time >= (PodRetargetAtOf(state) ?? 0))
                {
                    Fighter prey = GammaPrey(d, world, fighter, picture);
                    SetPodRetargetAt(state, world.Time + pods.Gamma.Retarget);
                    if (prey != null && prey != target)
                    {
                        // A fresh prey far off: round his flank again; near, straight at him.
                        if (state.Phase != "withdraw" && (target == null || DocApart(DocAt(fighter), DocAt(prey)) > pods.Gamma.StrikeFrom * 2))
                        {
                            state.Phase = "flank";
                            state.Since = world.Time;
                        }
                        fighter.Ride = null;
                        fighter.JsSet("ride");
                        state.Target = prey.Id;
                    }
                    if (prey == null) state.Target = null;
                    target = prey;
                }
                if (target != null)
                {
                    FocusOn(fighter, target);
                    return target;
                }
                return chosen;
            }
            if (pod == "epsilonHorse" && fighter.Mount != null)
            {
                Fighter target = PodTargetOf(world, state);
                if (target == null || !DocUp(target) || world.Time >= (PodRetargetAtOf(state) ?? 0))
                {
                    Fighter prey = LancerPrey(d, world, fighter);
                    SetPodRetargetAt(state, world.Time + pods.EpsilonHorse.Retarget);
                    // (Kept while he still stands and is still the dearest: a fresh pick only when he is down or another is dearer.)
                    if (prey != null && prey != target)
                    {
                        fighter.Ride = null;
                        fighter.JsSet("ride");
                        state.Target = prey.Id;
                    }
                    if (prey == null) state.Target = null;
                    target = prey;
                }
                if (target != null)
                {
                    FocusOn(fighter, target);
                    return target;
                }
                return chosen;
            }
            if (pod == "deltaShot")
            {
                var spec = pods.DeltaShot;
                Weapon weapon = fighter.Weapon;
                if (weapon == null || !weapon.Held || weapon.Spec.Ranged != true || weapon.Spent == true || picture.Pinned.Length == 0) return chosen;
                double[] at = DocAt(fighter);
                if (chosen != null && DocApart(at, DocAt(chosen)) < spec.Self) return chosen;
                Fighter best = null;
                double least = Js.Min(spec.Within, chosen != null ? DocApart(at, DocAt(chosen)) * spec.Prefer : double.PositiveInfinity);
                for (int i = 0; i < picture.Pinned.Length; i++)
                {
                    Fighter man = ManAt(world, picture.Pinned[i]);
                    if (man == null || !DocUp(man)) continue;
                    double apart = DocApart(at, DocAt(man));
                    if (apart >= least || (fouled != null && fouled(world, fighter, man) != null)) continue;
                    best = man;
                    least = apart;
                }
                if (best != null)
                {
                    FocusOn(fighter, best);
                    return best;
                }
            }
            return chosen;
        }

        // ---- doctrine.js:685 doctrineMove --------------------------------------------------------------------------------------------------

        /// <summary>doctrine.js:683 LINE_PODS (`LINE_PODS.has(pod)`): the pods that keep the line on foot.</summary>
        private static bool LinePod(string pod) => pod == "beta" || pod == "delta" || pod == "deltaShot" || pod == "epsilon";

        /// <summary>
        /// doctrine.js:685 doctrineMove(world, fighter, opponent): what his pod's doctrine has him do on foot this tick: 'obeyed' (it has set his
        /// footwork), 'fight' (fight the man before him where he stands) or null.
        /// </summary>
        public static string DoctrineMove(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            if (PodNowOf(d, world, fighter) == "epsilonHorse" && fighter.Mount == null && opponent != null) return UnhorsedMove(d, world, fighter, opponent);
            string order = LineMove(d, world, fighter, opponent);
            if (order == "obeyed" || PodNowOf(d, world, fighter) != "deltaShot") return order;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null) return order;
            // The enemy close: filing back behind the pikes. Else, holding his fire for the volley: standing, his piece presented.
            bool pushing = PictureOf(world, fighter)?.Charge == true && PictureOf(world, fighter).HorseLoose != true;
            if (!pushing && FileBehindPikes(d, world, fighter, opponent)) return "obeyed";
            if (!DoctrineHoldsFire(d, world, fighter, opponent)) return order;
            SetFeet(fighter, null, 0, 0, false);
            return "obeyed";
        }

        // ---- doctrine.js:705 doctrineHoldsFire ---------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:705 doctrineHoldsFire(world, fighter, opponent): whether a delta shooter holds his loaded piece now: his man not yet within
        /// its effective range and no volley of his rank called, or his rank's volley not the one due. Opens his rank's volley when it is due.
        /// </summary>
        public static bool DoctrineHoldsFire(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            Weapon weapon = fighter.Weapon;
            WeaponShot shot = weapon != null && weapon.Held && weapon.Spent != true && weapon.Loaded ? weapon.Spec.Shot : null;
            Doctrine picture = PictureOf(world, fighter);
            if (shot == null || shot.Thrown == true || picture?.ShotRank == null || opponent == null) return false;
            var spec = d.Doctrine.Doctrine.Pods.DeltaShot;
            double distance = DocApart(DocAt(fighter), DocAt(opponent));
            if (distance < spec.Close) return false;
            // (`(world.doctrineVolley ??= {})[fighter.corner] ??= { opened: -Infinity, rank: null }`: a fresh one holds rank null and no count.)
            if (world.DoctrineVolley == null || !world.DoctrineVolley.TryGetValue(fighter.Corner, out DoctrineVolley volley) || volley == null)
                throw new NotPortedException("doctrine.js:713 doctrineHoldsFire: world.doctrineVolley[corner] made fresh ({ opened: -Infinity, rank: null }, no count), which DoctrineVolley's numbers cannot hold (needs/c8k.md)");
            double rank = picture.ShotRank.TryGetValue(fighter.Id, out double ranked) ? ranked : 0;
            if (world.Time < volley.Opened + spec.Window) return rank != volley.Rank;
            if (distance > d.Formation.Drill.HoldFire.HalfBreadth / Or(shot.Spread, 0.014)) return true;
            if (world.Time < volley.Opened + Or(shot.ReloadSeconds, 0) / Js.Max(1, N(picture.Ranks))) return true;
            volley.Opened = world.Time;
            volley.Rank = rank;
            volley.Count = volley.Count + 1;   // (`(volley.count ?? 0) + 1`: a volley opened before holds its count; a fresh one stops above)
            return false;
        }

        // ---- doctrine.js:728 fileBehindPikes -----------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:728 fileBehindPikes: pike and shot (DOCTRINE.pods.deltaShot `retire`): the enemy close on a shooter standing at or before
        /// the pikes near him, he files back between them to behind the nearest, and holds that spot. Whether he is on his way there.
        /// </summary>
        public static bool FileBehindPikes(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Doctrine.Doctrine.Pods.DeltaShot;
            Doctrine picture = PictureOf(world, fighter);
            Pod state = fighter.Pod;
            if (picture?.Axis == null || state == null || opponent == null) return false;
            double[] me = DocAt(fighter);
            bool RiderNear()
            {
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Mount != null && man.Corner != fighter.Corner && man.Corner != "grey" && DocUp(man) && DocApart(me, DocAt(man)) < spec.RetireHorse) return true;
                }
                return false;
            }
            if (state.Filed != true && (DocApart(me, DocAt(opponent)) < spec.Retire || RiderNear()))
            {
                Fighter pike = null;
                double least = spec.PikeWithin;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Corner != fighter.Corner || man.Mount != null || PodOf(man) != "delta" || !DocUp(man)) continue;
                    double[] at = DocAt(man);
                    double apart = DocApart(me, at);
                    if (apart >= least) continue;
                    // Only a pikeman standing level with him or behind him (a shooter already behind the pikes stays).
                    if ((me[0] - at[0]) * picture.Axis[0] + (me[1] - at[1]) * picture.Axis[1] < -0.5) continue;
                    pike = man;
                    least = apart;
                }
                if (pike != null)
                {
                    SetPodKey("doctrine.js:756 fileBehindPikes", "spot");   // (state.spot = behind the pike, `file` m to his side)
                    state.Phase = "line";
                }
                // (A rider seen far off with no pikeman near him: looked at again; his own man close, settled either way.)
                if (pike != null || DocApart(me, DocAt(opponent)) < spec.Retire)
                {
                    state.Filed = true;
                    state.JsSet("filed");   // (doctrine.js:756 a first write: the key joins the pod last, where the source adds it)
                }
            }
            double[] spot = PodSpotOf(state);
            if (state.Filed != true || spot == null) return false;
            double away = DocApart(me, spot);
            if (away < d.Doctrine.Doctrine.Line.Arrive) return false;
            SetFeet(fighter, new[] { spot[0], 0, spot[1] }, 1, 0, false);
            return true;
        }

        // ---- doctrine.js:769 unhorsedMove --------------------------------------------------------------------------------------------------

        /// <summary>doctrine.js:769 unhorsedMove: an epsilon lancer unhorsed goes back behind the line to the reserve, fighting only a man on him.</summary>
        public static string UnhorsedMove(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            Doctrine picture = PictureOf(world, fighter);
            if (picture?.Reserve == null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null) return null;
            double[] me = DocAt(fighter);
            double reach = (fighter.Weapon?.Spec.Length ?? 1) + (opponent.Weapon != null && opponent.Weapon.Held ? opponent.Weapon.Spec.Length ?? 1 : 1);
            if (opponent.State == "up" && DocApart(me, DocAt(opponent)) < reach + d.Doctrine.Doctrine.Line.Engage) return "fight";
            if (DocApart(me, picture.Reserve) < d.Doctrine.Doctrine.Pods.EpsilonHorse.Home) return null;
            SetFeet(fighter, new[] { picture.Reserve[0], 0, picture.Reserve[1] }, 1, 0, true);
            return "obeyed";
        }

        // ---- doctrine.js:783 lineMove ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:783 lineMove: a man of the line's pods on foot: in the push, in to contact as he would (a beta falling back when
        /// swarmed); the line going on, walking with the rest; halted, on the spot he stood on (an epsilon spent holds the spot he fired from).
        /// </summary>
        public static string LineMove(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            string pod = PodNowOf(d, world, fighter);
            if (!LinePod(pod) || fighter.Mount != null || fighter.Slot != null || opponent == null) return null;
            Weapon weapon = fighter.Weapon;
            bool spent = pod == "epsilon" && weapon?.Spec.FiresOnce == true && weapon.Spent == true;
            Doctrine picture = PictureOf(world, fighter);
            Pod state = PodOrNew(world, fighter, "free");
            var line = d.Doctrine.Doctrine.Line;
            if (!spent)
            {
                // The push: in to contact, fighting as he would, keeping with the rest (the pikes set while a loose rider is near).
                if (picture?.Charge == true && (pod != "delta" || picture.HorseLoose != true) && pod != "epsilon")
                {
                    if (state.Phase == "line")
                    {
                        state.Phase = "free";
                        SetPodKey("doctrine.js:796 lineMove", "spot");   // (state.spot = null)
                    }
                    state.Filed = false;
                    state.JsSet("filed");   // (doctrine.js:797 a first write: the key joins the pod before betaFallsBack's contactSince)
                    if (pod == "beta" && BetaFallsBack(d, world, fighter, opponent, state)) return "obeyed";
                    return null;
                }
                // The line: on the move, as he would; halted, on the spot he stood on when it halted.
                if (!(picture?.Hold == true) && !(pod == "delta" && picture?.Charge == true && picture.HorseLoose == true))
                {
                    if (state.Phase == "line")
                    {
                        state.Phase = "free";
                        SetPodKey("doctrine.js:807 lineMove", "spot");   // (state.spot = null)
                    }
                    // Going on: further than `halt` from his man, he walks on the way to the enemy with the rest; nearer, he fights as he would.
                    if (!line.Hold || picture?.Mid == null || DocApart(DocAt(fighter), DocAt(opponent)) <= line.Halt) return null;
                    double[] here = DocAt(fighter);
                    SetFeet(fighter, new[] { here[0] + picture.Axis[0] * 5, 0, here[1] + picture.Axis[1] * 5 }, 1, 0, false);
                    return "obeyed";
                }
                if (state.Phase != "line")
                {
                    state.Phase = "line";
                    state.Since = world.Time;
                    SetPodKey("doctrine.js:823 lineMove", "spot");   // (state.spot = docAt(fighter))
                }
            }
            else
            {
                if (state.Phase != "hold")
                {
                    state.Phase = "hold";
                    state.Since = world.Time;
                    SetPodKey("doctrine.js:830 lineMove", "spot");   // (state.spot = state.spot ?? docAt(fighter))
                }
            }
            var epsilon = d.Doctrine.Doctrine.Pods.Epsilon;
            double engage = spent ? epsilon.Engage : line.Engage;
            double leash = spent ? epsilon.Leash : line.Leash;
            double arrive = spent ? epsilon.Arrive : line.Arrive;
            double steer = spent ? epsilon.Steer : line.Steer;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null) return "fight";
            double[] me = DocAt(fighter);
            double[] spot = PodSpotOf(state);
            // (A phase of 'line' or 'hold' with no spot is a pod the census never saw: the spot is read only where it was written.)
            if (spot == null) throw new NotPortedException("doctrine.js:837 lineMove: fighter.pod.spot, a key the census never saw (needs/c8k.md)");
            double away = DocApart(me, spot);
            // A loaded shooter shoots from his spot (the gunfight's own), so long as it does not walk him off it.
            if (!spent && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true && away < leash) return "fight";
            double reach = (fighter.Weapon?.Spec.Length ?? 1) + (opponent.Weapon != null && opponent.Weapon.Held ? opponent.Weapon.Spec.Length ?? 1 : 1);
            if (opponent.State == "up" && DocApart(me, DocAt(opponent)) < reach + engage && away < leash) return "fight";
            // Back to (or standing on) his spot, facing his man.
            fighter.Running = false;
            fighter.JsSet("running");
            if (away < arrive)
            {
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 0;
                fighter.JsSet("move");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return "obeyed";
            }
            double[] him = DocAt(opponent);
            double[] toward = { him[0] - me[0], him[1] - me[1] };
            double length = JsMath.Hypot(toward[0], toward[1]);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double[] forward = { toward[0] / length, toward[1] / length };
            double[] left = { -forward[1], forward[0] };
            double[] offset = { spot[0] - me[0], spot[1] - me[1] };
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = Js.Max(-1, Js.Min(1, (offset[0] * forward[0] + offset[1] * forward[1]) / steer));
            fighter.JsSet("move");
            fighter.Strafe = Js.Max(-1, Js.Min(1, (offset[0] * left[0] + offset[1] * left[1]) / steer));
            fighter.JsSet("strafe");
            return "obeyed";
        }

        // ---- doctrine.js:863 betaFallsBack -------------------------------------------------------------------------------------------------

        /// <summary>
        /// doctrine.js:863 betaFallsBack: a beta in the push, outnumbered where he stands, or `stuck` s in contact, falls back behind the nearest
        /// pikeman for `rest` s. Whether he is on his way there.
        /// </summary>
        public static bool BetaFallsBack(AiData d, World world, Fighter fighter, Fighter opponent, Pod state)
        {
            var spec = d.Doctrine.Doctrine.Pods.Beta;
            Doctrine picture = PictureOf(world, fighter);
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || picture?.Axis == null) return false;
            double[] me = DocAt(fighter);
            double foes = 0;
            double friends = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man == fighter || man.Corner == "grey" || !DocUp(man) || DocApart(me, DocAt(man)) >= spec.Crowd) continue;
                if (man.Corner == fighter.Corner) friends += 1;
                else foes += 1;
            }
            state.ContactSince = foes != 0 ? state.ContactSince ?? world.Time : (double?)null;
            state.JsSet("contactSince");
            if (world.Time >= (state.BackUntil ?? double.NegativeInfinity))
            {
                bool swarmed = foes > friends + spec.Odds;
                bool stuck = state.ContactSince != null && world.Time - state.ContactSince.Value > spec.Stuck;
                if (!swarmed && !stuck) return false;
                state.BackUntil = world.Time + spec.Rest;
                state.JsSet("backUntil");
                state.ContactSince = null;
                state.JsSet("contactSince");
            }
            Fighter pike = null;
            double least = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != fighter.Corner || man.Mount != null || PodOf(man) != "delta" || !DocUp(man)) continue;
                double apart = DocApart(me, DocAt(man));
                if (apart < least)
                {
                    pike = man;
                    least = apart;
                }
            }
            double[] to = pike != null ? DocAt(pike) : picture.Mid;
            double[] spot = { to[0] - picture.Axis[0] * spec.Behind, to[1] - picture.Axis[1] * spec.Behind };
            if (DocApart(me, spot) < d.Doctrine.Doctrine.Line.Arrive) return false;
            SetFeet(fighter, new[] { spot[0], 0, spot[1] }, 1, 0, true);
            return true;
        }
    }
}
