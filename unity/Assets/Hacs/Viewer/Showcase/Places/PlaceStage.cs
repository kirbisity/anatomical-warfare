using System;
using Hacs.Viewer.Env;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place the parity look does not draw, stood for the showcase (slice L0's first stage, for the contact sheet and the family slices to build on): the open
    /// air put on for a place it draws (EnvRig: the place's own day under its own weather, so the sun, the haze, the sky's light and the land's shading are the
    /// place's, and the director's look takes its sun from there as it does on the field), the place's land where the source has one (LandView: the height field
    /// with the fought floor's lie, the far disc and the near map, the parity look's own builder), and else a level floor of the page's hemisphere ground colour.
    /// Decoration only: nothing here is a solid (the plane's collider is taken off), and the sim is never asked. Trees, grass, the Unity Terrain of the plan's
    /// section 5 and the families' scanned layers are the next session's (L0 session 2).
    /// </summary>
    public sealed class PlaceStage : IDisposable
    {
        public readonly string Key;
        public EnvRig Rig { get; private set; }
        public LandView Land { get; private set; }
        private GameObject _floor;
        private Material _floorMaterial;
        private Camera _camera;

        /// <summary>The open air is on for the place (its sun and haze are the env's).</summary>
        public bool OpenAir => Rig != null && Rig.OpenAir;

        private PlaceStage(string key) => Key = key;

        /// <summary>Stand <paramref name="key"/> round a floor of half sizes (m), lit for <paramref name="camera"/> with <paramref name="sun"/>, under <paramref name="parent"/>.</summary>
        public static PlaceStage Stand(string key, double halfX, double halfZ, Camera camera, Light sun, Transform parent)
        {
            var stage = new PlaceStage(key) { _camera = camera };
            if (EnvPlaces.Place(key) != null)
            {
                stage.Rig = new EnvRig(Shader.Find("Hacs/SkyEnv"), Shader.Find("Hacs/SteelCube"));
                stage.Rig.Apply(key, camera, sun);
            }
            Shader landShader = ShaderLookup.Find("Hacs/Land");
            if (LandPlaces.Find(key) != null && landShader != null)
            {
                stage.Land = new LandView(key, LieArena.Of(halfX, halfZ), landShader, parent, stage.OpenAir ? stage.Rig.Air.Sun : null);
                stage.Land.Activate();
                return stage;
            }
            // (a level floor: the page's hemisphere ground colour, render.js createScene's; wide enough that the wide shot's frame is ground to the haze)
            stage._floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            stage._floor.name = "Place stage floor " + key;
            stage._floor.hideFlags = HideFlags.DontSave;
            if (stage._floor.TryGetComponent(out Collider collider)) UnityEngine.Object.DestroyImmediate(collider);
            stage._floor.transform.SetParent(parent, false);
            float side = (float)(2 * Math.Max(halfX, halfZ) + 400) / 10f;
            stage._floor.transform.localScale = new Vector3(side, 1f, side);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                int hex = PlaceRig.HemiGround;
                stage._floorMaterial = new Material(lit) { hideFlags = HideFlags.DontSave };
                stage._floorMaterial.SetColor("_BaseColor", new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f));
                stage._floorMaterial.SetFloat("_Smoothness", 0.1f);
                stage._floor.GetComponent<Renderer>().sharedMaterial = stage._floorMaterial;
            }
            return stage;
        }

        public void Dispose()
        {
            Land?.Dispose();
            Land = null;
            Rig?.Off(_camera);
            Rig = null;
            if (_floor != null) UnityEngine.Object.DestroyImmediate(_floor);
            if (_floorMaterial != null) UnityEngine.Object.DestroyImmediate(_floorMaterial);
        }
    }
}
