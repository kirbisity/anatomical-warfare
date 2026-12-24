using System;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using UnityEngine;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The way from Settings (and from a fighter's creator) to the face customiser: the menu (which cannot see the viewer's head renderer) raises
    /// <see cref="MenuRouter.FaceRequested"/> or <see cref="MenuRouter.FaceEditRequested"/>; this, hooked before any scene loads (as LiveGameFlow is), builds the screen and
    /// pushes it on the router's stack. Back pops it and frees the preview.
    /// </summary>
    public static class FaceLauncher
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            MenuRouter.FaceRequested -= Open;
            MenuRouter.FaceRequested += Open;
            MenuRouter.FaceEditRequested -= OpenFor;
            MenuRouter.FaceEditRequested += OpenFor;
            VersusCreatorPanel.HeadPicture = Head;
            VersusCreatorPanel.HeadDone = Done;
        }

        private static FacePreview _maker;
        private static bool _none;
        private static string _shown;

        // The fighter creator's live head: this screen's own preview, kept while the creator is open.
        private static Texture Head(CustomFace face, float yaw)
        {
            if (_none) return null;
            if (_maker == null)
            {
                _maker = FacePreview.TryCreate();
                _shown = null;
                if (_maker == null) { _none = true; return null; }
            }
            _maker.Yaw = yaw;
            string now = face.ToJson();
            if (now == _shown) _maker.Render();
            else { _maker.Show(face); _shown = now; }
            return _maker.Texture;
        }

        private static void Done()
        {
            _maker?.Dispose();
            _maker = null;
        }

        /// <summary>Pushes the customiser on <paramref name="router"/>: the player's own face.</summary>
        public static void Open(MenuRouter router) => Push(router, null, null);

        /// <summary>Pushes the customiser on a fighter's face (<paramref name="start"/>); "Use this face" calls <paramref name="done"/> with the face shaped and goes back.</summary>
        public static void OpenFor(MenuRouter router, CustomFace start, Action<CustomFace> done) => Push(router, start ?? new CustomFace(), done ?? (_ => { }));

        private static void Push(MenuRouter router, CustomFace start, Action<CustomFace> done)
        {
            FacePreview preview = FacePreview.TryCreate();
            var screen = new FaceScreen(router.Strings, MenuRouter.FaceStore(), preview, start, done);
            screen.Back += router.Back;
            // (Copy to a new fighter: Deadliest Warrior is pushed over this screen; its Back comes here again)
            screen.NewFighterRequested += face => router.OpenFighterMaker(face);
            router.Push(screen.Root, HomeScreen.PosterGroup, screen);
        }
    }
}
