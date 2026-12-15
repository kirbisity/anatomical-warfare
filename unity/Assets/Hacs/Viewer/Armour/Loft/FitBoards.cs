using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// What is done to the fitted pieces after fitClothToBase (loftbody.js :6177-6180): the points that ride a piece go out with it (ridePieces
    /// :1651), the caps of the lofts follow their rings (capsFollow :1639), and the boards are laid on what is under them (clearBoards :1831).
    /// The decals are laid again on the fitted cloth between the riders and the caps (ArmourLoft.RelayDecals, :6178).
    /// </summary>
    public static class FitBoards
    {
        private static bool OnBoard(FitMesh mesh, int vertex)
        {
            foreach (FitBoard board in mesh.Boards) if (vertex >= board.From && vertex < board.To) return true;
            return false;
        }

        /// <summary>How far out from its ring's middle the piece lofted on `points` of a `ring` stands at `angle` round it (loftbody.js pieceRadius :1602).</summary>
        private static double PieceRadius(FitMesh mesh, FitRing ring, int[] points, double angle)
        {
            int before = -1, after = -1;
            double beforeTurn = 0, afterTurn = 0;
            // (The page's turn, atan2(sin, cos), is dear; the plain wrap is within rounding of it. So the nearest each side by the plain wrap is found
            // first, and the exact turn worked out only for the points that could still be nearest (within Near of it, or of zero, or of the half turn);
            // in the points' order, as before, so a tie goes the same way.)
            const double Near = 1e-9;
            double bestBelow = double.NegativeInfinity, bestAbove = double.PositiveInfinity;
            foreach (int vertex in points)
            {
                double w = Math.IEEERemainder(mesh.RingA[vertex] - angle, 2 * Math.PI);
                if (double.IsNaN(w)) { bestBelow = double.NegativeInfinity; bestAbove = double.PositiveInfinity; break; }
                // (only the points surely to one side: one within Near of zero may turn either way, and is always worked out exactly)
                if (w < -Near && w > bestBelow) bestBelow = w;
                if (w > Near && w < bestAbove) bestAbove = w;
            }
            foreach (int vertex in points)
            {
                double d = mesh.RingA[vertex] - angle;
                double w = Math.IEEERemainder(d, 2 * Math.PI);
                bool maybe = double.IsNaN(w) || Math.Abs(w) <= Near || Math.PI - Math.Abs(w) <= Near
                    || (w < 0 && w >= bestBelow - 2 * Near) || (w > 0 && w <= bestAbove + 2 * Near)
                    || double.IsNegativeInfinity(bestBelow) || double.IsPositiveInfinity(bestAbove);
                if (!maybe) continue;
                double turn = PageMath.Atan2(PageMath.Sin(d), PageMath.Cos(d));
                if (turn <= 0 && (before < 0 || turn > beforeTurn)) { before = vertex; beforeTurn = turn; }
                if (turn >= 0 && (after < 0 || turn < afterTurn)) { after = vertex; afterTurn = turn; }
            }
            double Radius(int vertex) => D3.Length(D3.Sub(mesh.P(vertex), ring.Center));
            if (before < 0 || after < 0) return Radius(before >= 0 ? before : after);
            double span = afterTurn - beforeTurn;
            return span < 1e-9 ? Radius(before) : Radius(before) + (Radius(after) - Radius(before)) * (-beforeTurn / span);
        }

        /// <summary>The points riding a piece moved out or in with it, once it is fitted: boards apart, which lie on the whole (clearBoards).</summary>
        public static void RidePieces(FitMesh mesh)
        {
            foreach (FitRider rider in mesh.Riders)
            {
                if (OnBoard(mesh, rider.Vertex)) continue;
                double moved = 0;
                for (int k = 0; k < rider.Rings.Length; k++)
                {
                    FitRing ring = mesh.Rings[rider.Rings[k]];
                    double was = rider.Was[k];
                    int[] points = rider.Points?[k] ?? mesh.RingPoints[ring.Id];
                    moved += rider.Weights[k] * (was > 1e-6 ? PieceRadius(mesh, ring, points, rider.Angle) / was : 1);
                }
                if (Math.Abs(moved - 1) < 1e-4) continue;
                D3 p = mesh.P(rider.Vertex), c = rider.Centre;
                mesh.SetP(rider.Vertex, new D3(c.X + (p.X - c.X) * moved, c.Y + (p.Y - c.Y) * moved, c.Z + (p.Z - c.Z) * moved));
            }
        }

        /// <summary>A loft's cap kept on its ring once the ring is fitted to a base body (loftbody.js capsFollow :1639).</summary>
        public static void CapsFollow(FitMesh mesh, FitSpec spec)
        {
            foreach (var (center, from, count, away) in mesh.Caps)
            {
                double mx = 0, my = 0, mz = 0;
                for (int vertex = from; vertex < from + count; vertex++)
                {
                    mx += mesh.Positions[vertex * 3] / count;
                    my += mesh.Positions[vertex * 3 + 1] / count;
                    mz += mesh.Positions[vertex * 3 + 2] / count;
                }
                var middle = new D3(mx, my, mz);
                double radius = 0;
                for (int vertex = from; vertex < from + count; vertex++) radius += D3.Length(D3.Sub(mesh.P(vertex), middle)) / count;
                mesh.SetP(center, D3.Add(middle, D3.Scale(away, radius * spec.CapDome)));
            }
        }

        /// <summary>The boards laid on what is under them (loftbody.js clearBoards :1831).</summary>
        public static void ClearBoards(FitMesh mesh)
        {
            foreach (FitBoard board in mesh.Boards)
            {
                // What lies under its face: [share down it, how far out the board must stand there].
                var shares = new List<double>();
                var outs = new List<double>();
                for (int vertex = 0; vertex < mesh.Count; vertex++)
                {
                    if (OnBoard(mesh, vertex)) continue;
                    D3 rel = D3.Sub(mesh.P(vertex), board.Origin);
                    double down = D3.Dot(rel, board.Axis);
                    double fore = D3.Dot(rel, board.Fore);
                    double outward = D3.Dot(rel, board.Out);
                    if (outward <= 0 || down < 0 || down > board.Length || Math.Abs(fore) > board.Half) continue;
                    shares.Add(down / board.Length);
                    outs.Add(outward + board.Over - board.Stand(fore / board.Half));
                }
                if (shares.Count == 0) continue;
                // How far out each of `rows` lines across it must stand, and no line more than `give` (m out per m down) off the next.
                const int rows = 8;
                var need = new double[rows + 1];
                for (int i = 0; i <= rows; i++) need[i] = double.NegativeInfinity;
                for (int i = 0; i < shares.Count; i++)
                {
                    int lo = (int)Math.Floor(shares[i] * rows), hi = (int)Math.Ceiling(shares[i] * rows);
                    need[lo] = Math.Max(need[lo], outs[i]);
                    need[hi] = Math.Max(need[hi], outs[i]);
                }
                double step = (board.Give * board.Length) / rows;
                for (int pass = 0; pass < rows; pass++)
                    for (int row = 0; row <= rows; row++)
                        need[row] = Math.Max(Math.Max(need[row], (row > 0 ? need[row - 1] : double.NegativeInfinity) - step), (row < rows ? need[row + 1] : double.NegativeInfinity) - step);
                for (int vertex = board.From; vertex < board.To; vertex++)
                {
                    double at = Math.Max(0, Math.Min(rows, (D3.Dot(D3.Sub(mesh.P(vertex), board.Origin), board.Axis) / board.Length) * rows));
                    int row = Math.Min(rows - 1, (int)Math.Floor(at));
                    double move = need[row] + (need[row + 1] - need[row]) * (at - row);
                    mesh.SetP(vertex, D3.Add(mesh.P(vertex), new D3(board.Out.X * move, board.Out.Y * move, board.Out.Z * move)));
                }
            }
        }
    }
}
