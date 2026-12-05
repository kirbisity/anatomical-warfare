// src/physics/hilt.js (slice C3b): a sword's guard (a weapon's `crossGuard`, weapons.js) and where its bars catch another blade. Pure; no
// module state in the source (HILT is a constant). A stroke is read through IStroke (physics.js strokeOf: a punch or its `with`).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// A stroke as hilt.js and polegrip.js read it (physics.js strokeOf: the punch, or its `with`): `stroke.t` and `stroke.spec`. Compared by
    /// reference (polegrip.js:86 `weapon.gripStroke === stroke`).
    /// </summary>
    // SEAM (C7.1): the engine's Punch implements this as it is (its own T and Spec, a MoveSpec).
    public interface IStroke
    {
        double T { get; }
        MoveSpec Spec { get; }
    }

    /// <summary>A guard part as guardBars gives it (hilt.js:39): `{ at, reach }`, a fresh object (never stored in state). Reach null where guardPartReach is undefined.</summary>
    public sealed class GuardBar
    {
        public readonly double At;
        public readonly double? Reach;

        public GuardBar(double at, double? reach)
        {
            At = at;
            Reach = reach;
        }
    }

    /// <summary>guardCatch's result (hilt.js:58): `{ along, onFirst, onSecond, t, distance, reach }`, a fresh object (never stored: physics.js hiltMeeting repacks it).</summary>
    public sealed class GuardCatchResult
    {
        public readonly double Along;
        public readonly double[] OnFirst;
        public readonly double[] OnSecond;
        public readonly double T;
        public readonly double Distance;
        public readonly double Reach;

        public GuardCatchResult(double along, double[] onFirst, double[] onSecond, double t, double distance, double reach)
        {
            Along = along;
            OnFirst = onFirst;
            OnSecond = onSecond;
            T = t;
            Distance = distance;
            Reach = reach;
        }
    }

    public static class Hilt
    {
        /// <summary>HILT.plane: 2/π, the mean of |cos θ| over the turns of the grip.</summary>
        public const double Plane = 2 / Math.PI;

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>
        /// guardPartReach(part): how far out from the blade's line a part of a guard catches (m): a disc or cup (`round`) its radius, else
        /// 2/π √(half² + flat²). Null where the source's is undefined (a round part with no radius).
        /// </summary>
        public static double? GuardPartReach(WeaponGuardPart part)
        {
            if (part.Round == true) return part.Radius;
            return Plane * JsMath.Hypot(part.Half ?? 0, part.Flat ?? 0);
        }

        /// <summary>guardBars(spec): a weapon's guard parts, each `{ at, reach }`, in its `crossGuard`'s key order; empty for none (or a null spec).</summary>
        public static List<GuardBar> GuardBars(WeaponSpec spec)
        {
            TableMap<WeaponGuardPart> guard = spec?.CrossGuard;
            var bars = new List<GuardBar>();
            if (guard == null) return bars;
            for (int i = 0; i < guard.Count; i++)
            {
                WeaponGuardPart part = guard.ValueAt(i);
                bars.Add(new GuardBar(part.At, GuardPartReach(part)));
            }
            return bars;
        }

        /// <summary>
        /// guardCatch(spec, hand, dir, from, to, radius): the nearest bar of the blade's guard within its reach of the other blade's segment
        /// (`from`-`to`, its own `radius`), or null.
        /// </summary>
        public static GuardCatchResult GuardCatch(WeaponSpec spec, double[] hand, double[] dir, double[] from, double[] to, double radius)
        {
            GuardCatchResult best = null;
            double[] span = V3.Sub(to, from);
            double lengthSq = Js.Max(1e-12, V3.Dot(span, span));
            List<GuardBar> bars = GuardBars(spec);
            for (int i = 0; i < bars.Count; i++)
            {
                GuardBar bar = bars[i];
                double[] centre = V3.Add(hand, V3.Scale(dir, bar.At));
                double t = Js.Min(1, Js.Max(0, V3.Dot(V3.Sub(centre, from), span) / lengthSq));
                double[] onSecond = V3.Add(from, V3.Scale(span, t));
                double distance = V3.Length(V3.Sub(centre, onSecond));
                double reach = N(bar.Reach) + N(spec.Radius) + radius;
                if (distance < reach && distance > 1e-9 && (best == null || distance - reach < best.Distance - best.Reach)) best = new GuardCatchResult(bar.At, centre, onSecond, t, distance, reach);
            }
            return best;
        }

        /// <summary>guardShelters(spec, hand, dir, from, to, radius): whether some part of the guard reaches the other blade (guardCatch is not null).</summary>
        public static bool GuardShelters(WeaponSpec spec, double[] hand, double[] dir, double[] from, double[] to, double radius) => GuardCatch(spec, hand, dir, from, to, radius) != null;

        /// <summary>
        /// gatheredPast(stroke, liveUntil): whether a stroke (null: a blade held still) is in its wind-up (before `windup`) or coming back (past
        /// `liveUntil(stroke.spec)`, physics.js strikeLiveUntil). An undefined `windup` compares false, as the source's.
        /// </summary>
        public static bool GatheredPast(IStroke stroke, Func<MoveSpec, double> liveUntil) =>
            stroke != null && (stroke.T < N(stroke.Spec.Windup) || stroke.T > liveUntil(stroke.Spec));
    }
}
