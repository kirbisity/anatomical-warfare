using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>A battle card's works (<see cref="PlaceWorks"/>) stood in the scene: by a place's stage, or by the director on a ground that has none (Sekigahara's wood).</summary>
    public sealed class PlaceWorksStand : IDisposable
    {
        private readonly PlaceKit _kit = new PlaceKit();
        private GameObject _root;

        /// <summary>Stand <paramref name="card"/>'s works at <paramref name="place"/>, or null where it has none to draw.</summary>
        public static PlaceWorksStand Stand(string card, string place, double halfX, double halfZ, Func<double, double, double> ground, Transform parent)
        {
            if (!PlaceWorks.Draws(card)) return null;
            // (a breach is of the wall it is broken in: the coast's own stone; grey stone anywhere else)
            CoastPlace coast = CoastPlace.For(place, card);
            PlaceWorks.Laid laid = PlaceWorks.Lay(card, halfX, halfZ, ground, coast != null ? CoastPlace.StyleOf(coast.What).Wall : "citystone");
            if (laid.Vertices == 0) return null;
            var stand = new PlaceWorksStand { _root = new GameObject("Works " + card) { hideFlags = HideFlags.DontSave } };
            stand._root.transform.SetParent(parent, false);
            stand._kit.Lay("works", laid.Low, low: true);
            stand._kit.Lay("works water", laid.Water, low: true, cast: false);
            stand._kit.Lay("works walls", laid.Tall);
            stand._kit.Build(stand._root.transform);
            // (the meadow's variants: standing rain mirrors the frame, as the canal does; the camera keeps its opaque colour only while such a card stands)
            if (laid.Water.Parts.ContainsKey("puddle")) stand._root.AddComponent<WaterMirror>();
            Debug.Log("[places] " + card + "'s works at " + place + ": " + laid.Vertices + " vertices");
            return stand;
        }

        /// <summary>Keep the fight in view: a wall between the lens and it throws its shadow only (PlaceKit.ClearView).</summary>
        public void ClearView(Vector3 eye, Vector3 aim, PlaceDressing beside = null) => _kit.ClearView(eye, aim, 1.2f, 4f, beside?.Kit);

        public void Dispose()
        {
            _kit.Dispose();
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
        }
    }
}
