// physics/blunt.js whole (slice C7.4b): a blunt blow on a body, what lies between the striking face and the bone, how far that draws the
// blow out, and how much the part takes of it. BLUNT is Tables.Blunt (Tables.Wounds.cs). The result is C7.4a's BluntMeets (Contacts.Pending.cs),
// so its calls swap to these unchanged.
//
// Memos (ENGINE-DESIGN 1.4): `bluntParts` (:120, a WeakMap by body) is transparent: what it keeps is read and never written (every
// reader in src takes .depth, .stretch, .pad, .toll, .size off it, or spreads it into a new object, guardMeets), and what it is made from
// (the body's segments: kind, radii, tissue, length, mass; body.bone.toughness; body.inputs.build) is written only by buildBody. So each
// call works it out afresh: the same numbers, by the same sums. `referenceMan` (:110) is the reference body (BLUNT.reference) built by
// buildBody (C6b.3): BluntReference below, kept once a world in world.Memo.Blunt (transparent: Engine/MemoTables.Blunt.cs; I1a).
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Blunt
    {
        private static bool Rigid(BodyModel body) => body.Inputs?.Build?.Rigid == true;

        /// <summary>blunt.js:92 bluntFlesh(body, key): the soft tissue (m, as fat) between a blow and the bone on this body's part `key`.</summary>
        public static double BluntFlesh(Tables t, BodyModel body, string key)
        {
            if (Rigid(body)) return 0;
            Segment segment = body.Segments[key];
            string kind = segment.Kind;
            BluntCover cover = kind != null && t.Blunt.Cover.TryGetValue(kind, out BluntCover own) ? own : t.Blunt.Cover["trunk"];
            double fat = Js.Max(0, segment.SkinRadius - segment.MuscleRadius);
            // A limb's muscle wraps its bone. The trunk's is a shell round its organs: its volume over the trunk's surface.
            double muscle = kind == "trunk" || kind == "head"
                ? segment.Tissue.Muscle / 1060 / (2 * System.Math.PI * Js.Max(1e-3, segment.MuscleRadius) * Js.Max(1e-3, segment.Length))
                : Js.Max(0, segment.MuscleRadius - segment.BoneRadius);
            return cover.Skin + cover.Fat * fat + cover.Muscle * t.Blunt.Muscle * muscle;
        }

        /// <summary>
        /// blunt.js:110 bluntReference(): the reference man (BLUNT.reference) built once: `const { kg, ...inputs } = BLUNT.reference;
        /// buildBody({ ...inputs, calories: Math.round(caloriesForWeight(inputs, kg, FRAMES[inputs.frame].lean)) })`. Kept in world.Memo.Blunt.
        /// </summary>
        public static BodyModel BluntReference(World world)
        {
            BluntMemo memo = world.Memo.Blunt;
            if (memo.Reference != null) return memo.Reference;
            Tables t = world.Tables;
            BluntTable spec = t.Blunt;
            BodyInputs inputs = BodyInputs.JsLiteral(("sex", spec.ReferenceSex), ("heightCm", spec.ReferenceHeightCm), ("frame", spec.ReferenceFrame),
                ("age", spec.ReferenceAge), ("exercise", spec.ReferenceExercise));
            double calories = Js.Round(Physiology.CaloriesForWeight(t, inputs, spec.ReferenceKg, t.Body.Frames[inputs.Frame].Lean));
            memo.Reference = Bodies.BuildBody(t, t.Moves, world.Memo, BodyInputs.JsWith(inputs, ("calories", calories)));
            return memo.Reference;
        }

        /// <summary>blunt.js:106 fleshStretch(depth): how much longer a blow's contact lasts through `depth` m of soft tissue than on bare bone.</summary>
        public static double FleshStretch(Tables t, double depth) => JsMath.Sqrt(1 + Js.Max(0, depth) / t.Blunt.Give);

        /// <summary>
        /// blunt.js:131 bluntPart(body, key): this body's part `key` under a blunt blow, `{ depth, stretch, pad, toll, size }` (Region null:
        /// undefined; Edge NaN: undefined). Worked out afresh each call (the memo is transparent: see the head of this file).
        /// </summary>
        public static BluntMeets BluntPart(World world, BodyModel body, string key)
        {
            Tables t = world.Tables;
            double depth = BluntFlesh(t, body, key);
            double stretch = FleshStretch(t, depth);
            bool rigid = Rigid(body);
            // (The reference man is his own reference; a machine has no flesh and no bone to differ by.)
            BodyModel man = rigid ? null : BluntReference(world);
            bool same = rigid || ReferenceEquals(body, man) || man.Segments == null || !man.Segments.ContainsKey(key);
            BodyModel reference = same ? null : man;
            double pad = same ? 1 : FleshStretch(t, BluntFlesh(t, reference, key)) / stretch;
            string kind = body.Segments[key].Kind;
            double bony = kind != null && t.Blunt.Bony.TryGetValue(kind, out double ownBony) ? ownBony : 0.5;
            double tough = rigid ? 1 : Js.Max(0.05, body.Bone?.Toughness ?? 1);
            double least = t.Blunt.Toll[0], most = t.Blunt.Toll[1];
            double toll = Js.Max(least, Js.Min(most, pad * (1 - bony + bony / tough)));
            double size = same ? 1 : body.Segments[key].Mass / reference.Segments[key].Mass;
            return new BluntMeets { Depth = depth, Stretch = stretch, Pad = pad, Toll = toll, Size = size, Region = null, Edge = double.NaN };
        }

        private static BluntMeets With(BluntMeets part, double depth, double stretch, double pad, double toll, string region, double edge) =>
            new BluntMeets { Depth = depth, Stretch = stretch, Pad = pad, Toll = toll, Size = part.Size, Region = region, Edge = edge };

        /// <summary>
        /// blunt.js:157 guardMeets(body, key, at, normal, { elbow, hand, shoulder }, gloved = false, gloveStretch = 1, handFrom = 0.85): what a
        /// blow on a forearm meets, by where along it and how it faces the blow; on any other part, the part as bluntPart has it.
        /// </summary>
        public static BluntMeets GuardMeets(World world, BodyModel body, string key, double[] at, double[] normal, double[] elbow, double[] hand, double[] shoulder,
            bool gloved = false, double gloveStretch = 1, double handFrom = 0.85)
        {
            Tables t = world.Tables;
            BluntMeets part = BluntPart(world, body, key);
            Segment own = body.Segments.TryGetValue(key, out Segment found) ? found : null;
            if (own?.Kind != "forearm" || Rigid(body)) return With(part, part.Depth, part.Stretch, part.Pad, part.Toll, "part", part.Edge);
            BluntTable spec = t.Blunt;
            double[] span = { hand[0] - elbow[0], hand[1] - elbow[1], hand[2] - elbow[2] };
            double length = Js.Or(JsMath.Hypot(span[0], span[1], span[2]), 1e-6);
            double[] axis = { span[0] / length, span[1] / length, span[2] / length };
            double along = ((at[0] - elbow[0]) * axis[0] + (at[1] - elbow[1]) * axis[1] + (at[2] - elbow[2]) * axis[2]) / length;
            double from = handFrom - (gloved ? spec.MeetsCuff / Js.Max(0.05, own.Length) : 0);
            if (along >= from)
            {
                double fistStretch = FleshStretch(t, spec.MeetsFist);
                double fistPad = (part.Pad * part.Stretch) / fistStretch;
                double fistToll = part.Toll * (part.Stretch / fistStretch);
                if (!gloved) return With(part, spec.MeetsFist, fistStretch, fistPad, fistToll, "hand", part.Edge);
                return With(part, spec.MeetsFist, fistStretch * gloveStretch, fistPad / gloveStretch, fistToll / gloveStretch, "hand", part.Edge);
            }
            // The back of the forearm: the way the elbow points, square to the forearm (the upper arm's line run on past the elbow).
            double[] upper = { elbow[0] - shoulder[0], elbow[1] - shoulder[1], elbow[2] - shoulder[2] };
            double lean = upper[0] * axis[0] + upper[1] * axis[1] + upper[2] * axis[2];
            double[] back = { upper[0] - lean * axis[0], upper[1] - lean * axis[1], upper[2] - lean * axis[2] };
            double backLength = JsMath.Hypot(back[0], back[1], back[2]);
            // (A straight arm has no back to say: half way between.)
            double square = backLength > 1e-3 ? System.Math.Abs((back[0] * normal[0] + back[1] * normal[1] + back[2] * normal[2]) / backLength) : Sqrt1_2;
            double share = spec.MeetsEdge + (spec.MeetsFlat - spec.MeetsEdge) * (1 - square * square);
            BluntCover cover = t.Blunt.Cover["forearm"];
            double depth = cover.Skin + cover.Fat * Js.Max(0, own.SkinRadius - own.MuscleRadius) + share * t.Blunt.Muscle * Js.Max(0, own.MuscleRadius - own.BoneRadius);
            double stretch = FleshStretch(t, depth);
            return With(part, depth, stretch, (part.Pad * part.Stretch) / stretch, part.Toll * (part.Stretch / stretch), "forearm", square);
        }

        /// <summary>Math.SQRT1_2.</summary>
        private const double Sqrt1_2 = 0.7071067811865476;

        /// <summary>blunt.js:190 faceThrough(face, depth): a striking face of radius `face` (null: undefined, a broad one) spread wider by the flesh.</summary>
        public static double? FaceThrough(double? face, double depth) => face > 0 ? face.Value + depth : face;

        /// <summary>blunt.js:199 guardGives(impulse, mass, force, gap): the share of a blow's momentum that comes through a guard held at `gap`.</summary>
        public static GuardGiven GuardGives(Tables t, double impulse, double mass, double force, double gap)
        {
            double brought = (impulse * impulse) / (2 * Js.Max(1e-6, mass));
            double work = Js.Max(0, force) * Js.Max(t.Blunt.GuardLeast, gap);
            double through = brought > work ? JsMath.Sqrt(1 - work / brought) : 0;
            return new GuardGiven { Through = through, Holds = JsMath.Sqrt(2 * mass * work), Taken = Js.Min(brought, work) };
        }

        /// <summary>blunt.js:211 bendShare(body, key, face, depth): of a blow's force on a limb, the share that bends its long bone.</summary>
        public static double BendShare(Tables t, BodyModel body, string key, double? face, double depth)
        {
            double broad = t.Blunt.BendBroad;
            double width = 2 * ((face > 0 ? face.Value : broad) + depth);
            return Js.Min(1, Span(width, body.Segments[key].Length) / Span(2 * broad, t.Blunt.BendThigh));
        }

        private static double Span(double width, double length) => Js.Max(0, 1 - width / Js.Max(1e-3, length));

        /// <summary>BLUNT.guard[key] (blunt.js:69), by name: C7.4a's BluntGuard placeholder reads it so.</summary>
        public static double Guard(Tables t, string key)
        {
            switch (key)
            {
                case "hold": return t.Blunt.GuardHold;
                case "unset": return t.Blunt.GuardUnset;
                case "least": return t.Blunt.GuardLeast;
                case "upperArm": return t.Blunt.GuardUpperArm;
                case "shown": return t.Blunt.GuardShown;
                case "beaten": return t.Blunt.GuardBeaten;
                default: return double.NaN;
            }
        }
    }

    /// <summary>blunt.js:110 `referenceMan`: the reference man's body, once built (world.Memo.Blunt).</summary>
    public sealed class BluntMemo
    {
        public BodyModel Reference;
    }
}
