using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A shot fired, or where one came down, read from the frames' events (HRPL v14 of the C# host: the kinds <see cref="FightShots.ShotKind"/> and
    /// <see cref="FightShots.LandKind"/>; a v12 or v13 source has none). Positions are Unity world coordinates, as <see cref="FightEvent.Point"/>.
    /// </summary>
    public struct FightShot
    {
        /// <summary>The frame it happened in.</summary>
        public int Frame;
        /// <summary>The shooter's index (his fighter id).</summary>
        public int Shooter;
        /// <summary>A shot: the weapon's kind (<c>matchlock</c>, <c>cannon</c>, <c>bow</c>, ...). A landing: what it struck (a body part, <c>horse</c>, <c>works</c>) or <c>missed</c>.</summary>
        public string Text;
        /// <summary>A shot: the muzzle (a bow's: the drawing hand). A landing: where it came down.</summary>
        public Vector3 Point;
        /// <summary>A landing: the man it struck, or -1 (a miss, a horse, a wall, the ground).</summary>
        public int Struck;
    }

    /// <summary>Reads <see cref="FightShot"/>s out of a source's <see cref="IFrameSource.Events"/> (frame ordered).</summary>
    public static class FightShots
    {
        /// <summary>The event kind of a shot fired (HrplEvents.ShotKind).</summary>
        public const string ShotKind = "shot";
        /// <summary>The event kind of a shot's landing (HrplEvents.ShotLandKind).</summary>
        public const string LandKind = "shotLand";

        /// <summary>Append to <paramref name="into"/> the shots (or, with <paramref name="landings"/>, the landings) whose event is in <paramref name="frame"/>.</summary>
        public static void At(IReadOnlyList<FightEvent> events, int frame, bool landings, List<FightShot> into)
        {
            string kind = landings ? LandKind : ShotKind;
            int low = 0, high = events.Count;
            while (low < high)
            {
                int mid = (low + high) >> 1;
                if (events[mid].Frame < frame) low = mid + 1; else high = mid;
            }
            for (int i = low; i < events.Count && events[i].Frame == frame; i++)
            {
                FightEvent e = events[i];
                if (e.Kind != kind) continue;
                into.Add(new FightShot { Frame = e.Frame, Shooter = e.A, Text = e.Text, Point = e.Point, Struck = landings ? e.B : -1 });
            }
        }
    }
}
