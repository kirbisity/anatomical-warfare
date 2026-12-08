// physics/armourwear.js whole (slice C7.4b): armour that wears out where it is struck. Each blow that lands on a piece leaves its mark on the
// spot it met, kept for the bout in fighter.armourWear (the census's Engine.ArmourWear); how it shows comes from the armour's construction
// (ARMOUR_WEAR, Tables.ArmourWear in Tables.Wounds.cs). The static type is ArmourWearFns: ArmourWear is the census's kind.
//
// A piece's `gone` and `debris`, the wear's `fallenRow`, and a fallen piece's debris keys (`piece`, `construction`, `width`) no corpus fight
// shows (no corpus fight drops a hung piece): E4a declares them (shape-overrides ADDED, needs/c7-4b.md).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>armourwear.js:161 armourSpotAt's `{ spot, piece, row, construction }`: where on his armour a blow lands.</summary>
    public sealed class ArmourSpot
    {
        public string Spot;
        /// <summary>The hanging piece it is part of ('neck:2', 'shoulder:l', 'skirt:front'), or null.</summary>
        public string Piece;
        /// <summary>A neck guard's row; null (undefined) elsewhere.</summary>
        public double? Row;
        public string Construction;
    }

    /// <summary>armourwear.js:218 armourWornAt's `{ keep, gape, gone }`: what a place on him has left.</summary>
    public sealed class ArmourLeft
    {
        public double Keep;
        public double Gape;
        public bool Gone;
    }

    /// <summary>wearArmour's `place`: `{ point, velocity, along }`, the blow's place, the part's speed and the blade's way (each may be null).</summary>
    public sealed class WearPlace
    {
        public double[] Point;
        public double[] Velocity;
        public double[] Along;
    }

    public static class ArmourWearFns
    {
        /// <summary>`P[name]`: the particle's index (-1: undefined, whose point is NaN).</summary>
        internal static int Particle(Tables t, string name) => System.Array.IndexOf(t.Body.Particles, name);

        private static double[] AwPoint(Tables t, Fighter fighter, string name)
        {
            int index = Particle(t, name);
            return index >= 0 ? RootsFeetPlaceholders.Point(fighter.X, index) : new[] { double.NaN, double.NaN, double.NaN };
        }

        /// <summary>armourwear.js:121 armourConstructionOf(gear, stuff): the construction of the armour at a place, or null (plate, cloth, none).</summary>
        public static string ArmourConstructionOf(Tables t, GearTraits gear, string stuff)
        {
            ArmourWearTable rule = t.ArmourWear;
            string armor = gear?.Cover?.Armor;
            OrderedMap<string, string> own = armor != null && rule.Kits.TryGetValue(armor, out OrderedMap<string, string> kit) ? kit : null;
            string name = null;
            if (own != null && stuff != null && own.TryGetValue(stuff, out string byStuff)) name = byStuff;
            if (name == null && own != null && own.TryGetValue("all", out string all)) name = all;
            if (name == null && stuff != null && rule.ByStuff.TryGetValue(stuff, out string plain)) name = plain;
            return !string.IsNullOrEmpty(name) && rule.Constructions.ContainsKey(name) ? name : null;
        }

        /// <summary>armourwear.js:128 awNeckGuardOf(gear): the neck guard of the helmet he wears, or null.</summary>
        private static NeckGuardSpec NeckGuardOf(Tables t, GearTraits gear)
        {
            string head = gear?.Cover?.Head;
            if (string.IsNullOrEmpty(head)) return null;
            if (t.ArmourWear.Helmets.TryGetValue(head, out NeckGuardSpec guard)) return guard;
            // (`helmets.aventail` is the map of aventails, not a guard: a helmet kind named so would read it as one. None is.)
            if (head == "aventail") throw new NotPortedException("physics/armourwear.js:131 ARMOUR_WEAR.helmets['aventail'] read as a neck guard");
            string aventail = gear.Cover.Aventail;
            return aventail != null && t.ArmourWear.Aventails.TryGetValue(aventail, out NeckGuardSpec byAventail) ? byAventail : null;
        }

        /// <summary>armourwear.js:136 awSectorOf(normal, axis, forward, count): which way a surface faces round a part, as one of `count` sectors.</summary>
        private static double SectorOf(double[] normal, double[] axis, double[] forward, double count)
        {
            double[] flat = V3.Sub(normal, V3.Scale(axis, V3.Dot(normal, axis)));
            double[] ahead = V3.Sub(forward, V3.Scale(axis, V3.Dot(forward, axis)));
            if (V3.Length(ahead) < 1e-6 || V3.Length(flat) < 1e-6) return 0;
            ahead = V3.Normalize(ahead);
            double[] left = V3.Cross(axis, ahead);
            double angle = JsMath.Atan2(V3.Dot(flat, left), V3.Dot(flat, ahead));
            return ((Js.Round((angle / (System.Math.PI * 2)) * count) % count) + count) % count;
        }

        /// <summary>armourwear.js:147 awTrunk(fighter): his trunk's up, left and forward from his own landmarks.</summary>
        private static double[][] Trunk(Tables t, Fighter fighter)
        {
            double[] pelvis = AwPoint(t, fighter, "pelvis");
            double[] up = V3.Normalize(V3.Sub(AwPoint(t, fighter, "neck"), pelvis));
            double[] across = V3.Add(V3.Sub(AwPoint(t, fighter, "lShoulder"), AwPoint(t, fighter, "rShoulder")), V3.Sub(AwPoint(t, fighter, "lHip"), AwPoint(t, fighter, "rHip")));
            double[] left = V3.Normalize(V3.Sub(across, V3.Scale(up, V3.Dot(across, up))));
            return new[] { up, left, V3.Cross(up, left) };
        }

        private static bool SidePrefixed(string key) => key.Length >= 2 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z';

        /// <summary>
        /// armourwear.js:161 armourSpotAt(fighter, key, along, normal, piece, radius): where on his armour a blow lands, or null where nothing
        /// there wears. `pieceSlot`, `pieceMaterial`: physics.js armourPieceAt's `{ slot, material }` (null: no piece, or the key undefined).
        /// </summary>
        public static ArmourSpot ArmourSpotAt(Tables t, Fighter fighter, string key, double? along, double[] normal, bool hasPiece, string pieceSlot, string pieceMaterial, double radius)
        {
            ArmourWearTable rule = t.ArmourWear;
            GearTraits gear = fighter.Body.Gear;
            double[][] trunk = Trunk(t, fighter);
            double[] trunkUp = trunk[0], trunkLeft = trunk[1], trunkForward = trunk[2];
            if (key == "head")
            {
                NeckGuardSpec guard = fighter.HelmetOff != null ? null : NeckGuardOf(t, gear);
                if (guard == null) return null;
                double[] up = V3.Normalize(V3.Sub(AwPoint(t, fighter, "head"), AwPoint(t, fighter, "neck")));
                double rise = V3.Dot(normal, up);
                double headSector = SectorOf(normal, up, trunkForward, 12);
                double round = Js.Min(headSector, 12 - headSector) * 30;
                if (rise >= guard.Rise || round < guard.Round) return null;
                double headRow = Js.Max(0, Js.Min(guard.Rows - 1, System.Math.Floor(((guard.Rise - rise) / guard.Span) * guard.Rows)));
                return new ArmourSpot
                {
                    Spot = "head|" + Js.NumberToString(headRow) + "|" + Js.NumberToString(headSector), Piece = "neck:" + Js.NumberToString(headRow), Row = headRow,
                    Construction = guard.Construction,
                };
            }
            bool prefixed = SidePrefixed(key);
            string part = prefixed ? key.Substring(1) : key;
            string side = prefixed ? key.Substring(0, 1) : null;
            string name = part == "trunk" ? "trunk" : char.ToLowerInvariant(part[0]) + part.Substring(1);
            // (A kit drawn without a coverage table: its slot by the part, its stuff its own.)
            string slot = hasPiece && pieceSlot != null ? pieceSlot : name == "thigh" ? "skirt" : name;
            string construction = ArmourConstructionOf(t, gear, hasPiece && pieceMaterial != null ? pieceMaterial : "unknown");
            if (construction == null) return null;
            SegmentSpec segment = t.Body.Segments[key];
            double[] axis = key == "trunk" || segment == null ? trunkUp : V3.Normalize(V3.Sub(AwPoint(t, fighter, segment.To), AwPoint(t, fighter, segment.From)));
            double length = key == "trunk" || segment == null
                ? V3.Length(V3.Sub(AwPoint(t, fighter, "neck"), AwPoint(t, fighter, "pelvis")))
                : V3.Length(V3.Sub(AwPoint(t, fighter, segment.To), AwPoint(t, fighter, segment.From)));
            double rows = Js.Max(1, Js.Round(length / rule.Spot));
            double roundCount = Js.Max(4, Js.Round((System.Math.PI * 2 * radius) / rule.Spot));
            double sector = SectorOf(normal, axis, trunkForward, roundCount);
            double row = Js.Max(0, Js.Min(rows - 1, System.Math.Floor((along ?? 0.5) * rows)));
            string spot = key + "|" + slot + "|" + Js.NumberToString(row) + "|" + Js.NumberToString(sector);
            string hangs = rule.Hanging.TryGetValue(slot, out string hung) ? hung : null;
            if (hangs == null) return new ArmourSpot { Spot = spot, Piece = null, Construction = construction };
            if (hangs == "shoulder") return new ArmourSpot { Spot = spot, Piece = "shoulder:" + (side ?? "l"), Construction = construction };
            // A skirt's panel: the front, the back, or his left or right side, by the way the struck surface faces.
            double ahead = V3.Dot(normal, trunkForward);
            string panel = ahead > Sqrt1_2 ? "front" : ahead < -Sqrt1_2 ? "back" : V3.Dot(normal, trunkLeft) >= 0 ? "l" : "r";
            return new ArmourSpot { Spot = spot, Piece = "skirt:" + panel, Construction = construction };
        }

        /// <summary>Math.SQRT1_2.</summary>
        private const double Sqrt1_2 = 0.7071067811865476;

        /// <summary>armourwear.js:200 armourWearOf(fighter): his armour's wear, made the first time it is asked for.</summary>
        public static ArmourWear ArmourWearOf(Fighter fighter)
        {
            if (fighter.ArmourWear == null)
            {
                fighter.ArmourWear = new ArmourWear { Spots = new OrderedMap<string, Spot>(true), Pieces = new OrderedMap<string, Piece>(true), Version = 0 };
                fighter.JsSet("armourWear"); // armourwear.js:201 `fighter.armourWear ??= ...` (a first write: the key goes last)
            }
            return fighter.ArmourWear;
        }

        /// <summary>armourwear.js:206 armourStageAt(construction, wear): the last stage reached with `wear`, or null short of the first.</summary>
        public static WearStage ArmourStageAt(Tables t, string construction, double wear)
        {
            if (construction == null || !t.ArmourWear.Constructions.TryGetValue(construction, out WearConstruction spec)) return null;
            WearStage reached = null;
            for (int i = 0; i < spec.Stages.Count; i++) if (wear >= spec.Stages[i].At) reached = spec.Stages[i];
            return reached;
        }

        /// <summary>A piece's `gone`, truthy.</summary>
        private static bool PieceGone(Piece piece) => piece.Gone == true;

        /// <summary>armourwear.js:218 armourWornAt(fighter, at): what a place on him has left before a blow there is weighed.</summary>
        public static ArmourLeft ArmourWornAt(Tables t, Fighter fighter, ArmourSpot at)
        {
            if (at == null || fighter.ArmourWear == null) return new ArmourLeft { Keep = 1, Gape = 0, Gone = false };
            ArmourWear wear = fighter.ArmourWear;
            Piece piece = !string.IsNullOrEmpty(at.Piece) && wear.Pieces.TryGetValue(at.Piece, out Piece found) ? found : null;
            if (piece != null && PieceGone(piece)) return new ArmourLeft { Keep = 0, Gape = 0, Gone = true };
            // (A row of the neck guard hangs from the rows above it: any of them gone, it is gone with them.)
            if (at.Row.HasValue && at.Piece != null && at.Piece.StartsWith("neck:", System.StringComparison.Ordinal))
            {
                for (double row = 0; row < at.Row.Value; row += 1)
                    if (wear.Pieces.TryGetValue("neck:" + Js.NumberToString(row), out Piece above) && PieceGone(above)) return new ArmourLeft { Keep = 0, Gape = 0, Gone = true };
            }
            if (!wear.Spots.TryGetValue(at.Spot, out Spot spot) || spot == null) return new ArmourLeft { Keep = 1, Gape = 0, Gone = false };
            WearConstruction spec = t.ArmourWear.Constructions[at.Construction];
            if (spec.Layers.HasValue) return new ArmourLeft { Keep = 1 - (1 - spec.Layers.Value) * Js.Min(1, spot.Wear), Gape = 0, Gone = false };
            WearStage stage = ArmourStageAt(t, at.Construction, spot.Wear);
            if (stage == null) return new ArmourLeft { Keep = 1, Gape = 0, Gone = false };
            return new ArmourLeft { Keep = stage.Keep, Gape = stage.Gape ?? 0, Gone = stage.Gone };
        }

        /// <summary>
        /// armourwear.js:242 wearWork(construction, { edge = 0, point = 0, blunt = 0, travel = null, up = null }): the work a blow does on the
        /// armour at a spot (J), before the threshold.
        /// </summary>
        public static double WearWork(Tables t, string construction, double edge = 0, double point = 0, double blunt = 0, double[] travel = null, double[] up = null)
        {
            if (construction == null || !t.ArmourWear.Constructions.TryGetValue(construction, out WearConstruction spec)) return 0;
            bool rising = travel != null && up != null && point > 0 && V3.Length(travel) > 1e-6 ? V3.Dot(V3.Normalize(travel), up) > 0.35 : false;
            return edge * spec.ExposureCut + point * spec.ExposurePierce * (rising ? spec.Below : 1) + blunt * spec.ExposureBlunt;
        }

        /// <summary>armourwear.js:250 wearFrom(construction, work): the wear (of 1) a blow's work adds to a spot; none below the threshold, at most the cap.</summary>
        public static double WearFrom(Tables t, string construction, double work)
        {
            if (construction == null || !t.ArmourWear.Constructions.TryGetValue(construction, out WearConstruction spec) || work <= spec.Threshold) return 0;
            return Js.Min(spec.Cap, (work - spec.Threshold) / spec.Strength);
        }

        /// <summary>
        /// armourwear.js:262 wearArmour(world, fighter, at, work, place): a blow has met the armour at `at` with `work`: its spot wears, a hanging
        /// piece takes the worst of its spots. Returns the new stage reached (or null).
        /// </summary>
        public static WearStage WearArmour(World world, Fighter fighter, ArmourSpot at, double work, WearPlace place)
        {
            if (at == null) return null;
            Tables t = world.Tables;
            WearConstruction spec = at.Construction != null && t.ArmourWear.Constructions.TryGetValue(at.Construction, out WearConstruction own) ? own : null;
            double added = WearFrom(t, at.Construction, work);
            if (spec == null || !(added > 0)) return null;
            ArmourWear wear = ArmourWearOf(fighter);
            if (!wear.Spots.TryGetValue(at.Spot, out Spot spot) || spot == null)
            {
                spot = new Spot { Wear = 0, Blows = 0, Construction = at.Construction, Piece = at.Piece };
                wear.Spots[at.Spot] = spot;
            }
            if (spot.Wear >= spec.Max) return null;
            WearStage before = ArmourStageAt(t, at.Construction, spot.Wear);
            spot.Wear = Js.Min(spec.Max, spot.Wear + added);
            spot.Blows += 1;
            wear.Version += 1;
            WearStage after = ArmourStageAt(t, at.Construction, spot.Wear);
            if (!string.IsNullOrEmpty(at.Piece))
            {
                if (!wear.Pieces.TryGetValue(at.Piece, out Piece piece) || piece == null)
                {
                    piece = new Piece { Wear = 0, Blows = 0, Construction = at.Construction, Stage = null };
                    wear.Pieces[at.Piece] = piece;
                }
                piece.Blows += 1;
                piece.Wear = Js.Max(piece.Wear, spot.Wear);
                WearStage stage = ArmourStageAt(t, at.Construction, piece.Wear);
                piece.Stage = stage?.Name;
                piece.Loose = stage != null && (stage.Loose || stage.Gone);
                if (stage != null && stage.Gone && !PieceGone(piece))
                {
                    piece.Gone = true;
                    DropArmourPiece(world, fighter, at, piece, place);
                    // (The rows of a neck guard below a row that falls hang from it: they go with it.)
                    if (at.Row != null)
                    {
                        foreach (KeyValuePair<string, Piece> entry in wear.Pieces) // js-for-of: Object.entries(wear.pieces)
                            if (entry.Key.StartsWith("neck:", System.StringComparison.Ordinal) && Js.ToNumber(entry.Key.Substring(5)) > at.Row.Value)
                            {
                                entry.Value.Loose = true;
                                entry.Value.Gone = true;
                            }
                        wear.FallenRow = Js.Min(wear.FallenRow ?? double.PositiveInfinity, at.Row.Value);
                    }
                }
            }
            if (after != null && after != before)
            {
                world.Events.Add(new SimEvent
                {
                    Time = world.Time, Kind = "armourWear", Fighter = fighter.Id, Spot = at.Spot, Piece = at.Piece != null ? JsValue.Of(at.Piece) : JsValue.Undefined, Construction = at.Construction, Stage = after.Name,
                    Blows = spot.Blows, Point = place?.Point,
                    Effects = new List<string> { (!string.IsNullOrEmpty(at.Piece) ? ReplaceFirstColon(at.Piece) : "armour") + " " + after.Name },
                });
            }
            return after != before ? after : null;
        }

        /// <summary>armourwear.js:300 dropArmourPiece: a hung piece whose cords are cut through falls (the debris system, physics.js moveDebris): a board of its size, thrown off.</summary>
        private static void DropArmourPiece(World world, Fighter fighter, ArmourSpot at, Piece piece, WearPlace place)
        {
            Tables t = world.Tables;
            string kind = at.Piece.Split(':')[0];
            // (Its size, m: a sode ~30 × 36 cm, a skirt panel ~35 × 36, a row of the neck guard ~40 × 6.)
            double width = kind == "shoulder" ? 0.3 : kind == "skirt" ? 0.35 : 0.4;
            double length = kind == "shoulder" ? 0.36 : kind == "skirt" ? 0.36 : 0.06;
            double[] v = V3.Add(place?.Velocity ?? new double[] { 0, 0, 0 }, V3.Scale(place?.Along != null ? V3.Normalize(place.Along) : new double[] { 0, 0, 0 }, t.ArmourWear.Throw));
            piece.Debris = world.Debris.Count;
            double[] from = place?.Point ?? AwPoint(t, fighter, "pelvis");
            world.Debris.Add(new Debris
            {
                Id = world.Debris.Count, Kind = "armour", Piece = at.Piece, Construction = at.Construction, Owner = fighter.Id, X = new[] { from[0], from[1], from[2] }, V = v,
                Q = new double[] { 0, 0, 0, 1 }, Spin = new[] { (world.Rng.Next() - 0.5) * 6, (world.Rng.Next() - 0.5) * 4, (world.Rng.Next() - 0.5) * 6 }, Radius = 0.015,
                Axis = new double[] { 0, 1, 0 }, Half = length / 2, Width = width, Plate = true, Resting = false,
            });
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "armourFell", Fighter = fighter.Id, Piece = JsValue.Of(at.Piece), Construction = at.Construction, Debris = piece.Debris, Point = place?.Point,
                Effects = new List<string> { ReplaceFirstColon(at.Piece) + " falls" },
            });
        }

        /// <summary>`text.replace(':', ' ')`: the first colon only.</summary>
        private static string ReplaceFirstColon(string text)
        {
            int at = text.IndexOf(':');
            return at < 0 ? text : text.Substring(0, at) + " " + text.Substring(at + 1);
        }
    }
}
