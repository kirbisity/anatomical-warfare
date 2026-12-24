using System;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The simulated cloth looked at in whatever fight is open (each method a live tuner's "call", as <see cref="KitCheck"/>'s): the switch turned, what it is doing said, and the solver's
    /// figures set while it runs (they are the game's own, the same for every man and place: set here to find them, then written into <see cref="ClothPiece.Spec"/>).
    /// </summary>
    public static class ClothCheck
    {
        private static BattleViewer Viewer => Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no battle is open");

        public static void Off() => Mode(0);
        public static void One() => Mode(1);
        public static void Two() => Mode(2);

        public static void Mode(int mode)
        {
            ClothSwitch.Mode = mode;
            Debug.Log("[cloth] mode " + ClothSwitch.Mode + (ClothSwitch.Ready ? "" : " (no solver yet: it starts with the first frame drawn)"));
        }

        /// <summary>What the cloth is doing now.</summary>
        public static void Report() => Debug.Log("[cloth] " + Viewer.Bodies.ClothReport());

        /// <summary>A line in the log every so many seconds (0: none).</summary>
        public static void Log(double seconds) => BodyRenderer.ClothLogEvery = seconds;

        public static void Kits(bool on) { BodyRenderer.ClothKits = on; Remake(); }

        /// <summary>Every man's body made again: his cloth's tables with it (after a figure of <see cref="ClothGarment.Spec"/> is changed).</summary>
        public static void Remake()
        {
            BattleViewer viewer = Viewer;
            viewer.Rebuilder.RebuildFighter(viewer.Source, 0);
        }

        /// <summary>A figure by its name ("Steps", "Passes", "Drag", "Reach", "Stretch", ...), of the solver's or of the garment's (then <see cref="Remake"/>).</summary>
        public static void Set(string name, double value)
        {
            foreach (Type spec in new[] { typeof(ClothPiece.Spec), typeof(ClothGarment.Spec) })
            {
                System.Reflection.FieldInfo field = spec.GetField(name);
                if (field == null) continue;
                field.SetValue(null, Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
                Debug.Log("[cloth] " + spec.Name + "." + name + " = " + field.GetValue(null) + (spec == typeof(ClothGarment.Spec) ? " (Remake to take it)" : ""));
                return;
            }
            Debug.LogWarning("[cloth] no figure named " + name);
        }
    }
}
