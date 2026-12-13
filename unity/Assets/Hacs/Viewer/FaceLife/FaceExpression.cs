using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The part of faceexpr.js the viewer keeps: the face's own hash, and what a man's seed decides (<c>createExpression</c>). The battle expression itself
    /// (<c>stepExpression</c>, which reads the simulation's state) is run by the recorder and read from the replay's EXPR block (<see cref="FaceExprFrame"/>).
    /// </summary>
    public static class FaceExpression
    {
        /// <summary>faceexpr.js expressionHash: a hash of a seed and a counter to [0, 1).</summary>
        public static double Hash(int seed, int counter)
        {
            uint h = unchecked(((uint)seed ^ 0x9e3779b9u) * 0x85ebca6bu) ^ unchecked((uint)counter * 0xc2b2ae35u);
            h ^= h >> 16;
            h = unchecked(h * 0x7feb352du);
            h ^= h >> 15;
            h = unchecked(h * 0x846ca68bu);
            h ^= h >> 16;
            return h / 4294967296.0;
        }

        /// <summary>What <c>createExpression(seed)</c> draws: his drift's waves (periods and phases, two for each of the five idle channels), his first micro-expression's time, how his fear sets his mouth.</summary>
        public sealed class Seed
        {
            public int Draws;
            public double MicroIn;
            public bool FearParts;
            public readonly double[] Periods = new double[10];
            public readonly double[] Phases = new double[10];
        }

        private static double Lerp(double from, double to, double share) => from + (to - from) * share;

        /// <summary>faceexpr.js createExpression's draws, in its order (FACE_EXPRESSION.drift.periods 4 to 13 s, micro.every 3 to 9 s, fearParts 0.5).</summary>
        public static Seed Create(int seed)
        {
            var state = new Seed();
            for (int wave = 0; wave < 10; wave++)
            {
                state.Periods[wave] = Lerp(4, 13, Hash(seed, state.Draws++));
                state.Phases[wave] = Hash(seed, state.Draws++) * Math.PI * 2;
            }
            state.MicroIn = Lerp(3, 9, Hash(seed, state.Draws++));
            state.FearParts = Hash(seed, state.Draws++) < 0.5;
            return state;
        }
    }

    /// <summary>One man's face at a frame as the replay's EXPR block has it (unity/Tools~/exprrecord.mjs): the ten weights and the rig's targets, as the format rounds them.</summary>
    public sealed class FaceExprFrame
    {
        public const int Bytes = 15;
        /// <summary>faceexpr.js EXPRESSION_CHANNELS order, each 0..1.</summary>
        public readonly double[] Weights = new double[10];
        /// <summary>The rig's targets (face.js update :720-:725, a blink left out): lid 0 open to 1 shut, mouth open 0..1, brow -1 raised to 1 down, flush 0..1; the head's damage 0..1.</summary>
        public double Lid, Mouth, Brow, Flush, Damage;
        /// <summary>(v13, K-ERA) The side of his head the last blow came from, his own (<see cref="EraExpr"/>: 0 none, 1 his left, 2 his right, 3 the front), and whether he is out (0, 1 knocked out, 2 dead). Both 0 in a v12 source.</summary>
        public int HeadSide, Out;

        /// <summary>The adapter from the hub's reader: a v13 record's two extra bytes onto this frame.</summary>
        public void SetEra(EraExpr era)
        {
            HeadSide = era.HeadSide;
            Out = era.Out;
        }

        /// <summary>Read a record at <paramref name="at"/> of <paramref name="raw"/>.</summary>
        public void Read(byte[] raw, int at)
        {
            for (int i = 0; i < 10; i++) Weights[i] = raw[at + i] / 255.0;
            Lid = raw[at + 10] / 255.0;
            Mouth = raw[at + 11] / 255.0;
            Brow = (sbyte)raw[at + 12] / 127.0;
            Flush = raw[at + 13] / 255.0;
            Damage = raw[at + 14] / 255.0;
        }
    }
}
