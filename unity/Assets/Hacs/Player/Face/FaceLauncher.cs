using Hacs.Menu.UI;
using UnityEngine;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The way from Settings to the face customiser: the menu (which cannot see the viewer's head renderer) raises <see cref="MenuRouter.FaceRequested"/>;
    /// this, hooked before any scene loads (as LiveGameFlow is), builds the screen and pushes it on the router's stack. Back pops it and frees the preview.
    /// </summary>
    public static class FaceLauncher
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            MenuRouter.FaceRequested -= Open;
            MenuRouter.FaceRequested += Open;
        }

        /// <summary>Pushes the customiser on <paramref name="router"/>.</summary>
        public static void Open(MenuRouter router)
        {
            FacePreview preview = FacePreview.TryCreate();
            var screen = new FaceScreen(router.Strings, MenuRouter.FaceStore(), preview);
            screen.Back += router.Back;
            router.Push(screen.Root, HomeScreen.PosterGroup, screen);
        }
    }
}
