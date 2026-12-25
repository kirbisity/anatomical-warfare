using System;
using System.Collections;
using System.IO;
using Hacs.Menu;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
using PadKey = Hacs.Menu.PadKey;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// Photo mode: the fight held still, nothing of the interface drawn, and the camera free (<see cref="PhotoCam"/>), flown by the pad or by the keys and the mouse. The fight may be let
    /// run and held again from here; a picture is kept as a file in the game's own folder. One line at the foot says the buttons, hidden at a press and never in a picture.
    /// </summary>
    public sealed partial class BattleHud
    {
        private const float TurnSpeed = 1.7f, MouseTurn = 0.0032f, WheelZoom = 1.12f, HeldZoom = 1.9f;

        private readonly PhotoCam _cam = new PhotoCam();
        private VisualElement _photoBar;
        private bool _photoHeld, _photoWasPlaying, _photoBegun, _photoShooting, _photoQuiet;
        private float _photoFov;
        private Camera _photoLens;
        private bool? _photoPad;
        private Coroutine _photoSaid;

        /// <summary>The folder photo mode keeps its pictures in.</summary>
        public static string PhotoFolder => Path.Combine(Application.persistentDataPath, "Photos");

        private void PhotoBegin()
        {
            Playback playback = Watch != null && Watch.Viewer != null ? Watch.Viewer.Playback : null;
            _photoWasPlaying = _photoHeld = playback != null && playback.Playing;
            if (_photoHeld) playback.Playing = false;
            _photoBegun = false;
            _photoQuiet = false;
            _photoPad = null;
            // (a phone's photo mode has no hand for a camera: the interface away till a touch, as it was)
            if (!Touch) ShowcaseDirector.PhotoEye = PhotoPlace;
        }

        private void PhotoEnd()
        {
            Replay(false);
            ShowcaseDirector.PhotoEye = null;
            if (_photoLens != null && _photoBegun) _photoLens.fieldOfView = _photoFov;
            _photoLens = null;
            _photoBar?.RemoveFromHierarchy();
            _photoBar = null;
            Playback playback = Watch != null && Watch.Viewer != null ? Watch.Viewer.Playback : null;
            if (playback != null && _photoWasPlaying) playback.Playing = true;
            _photoWasPlaying = _photoHeld = false;
        }

        // The director's camera placed by this one, each frame.
        private bool PhotoPlace(Camera lens, Func<Vector3, float> ground)
        {
            if (!_photo) return false;
            if (!_photoBegun)
            {
                _photoLens = lens;
                _photoFov = lens.fieldOfView;
                Vector3 at = lens.transform.position, way = lens.transform.forward;
                _cam.Begin(at.x, at.y, at.z, way.x, way.y, way.z, _photoFov);
                _photoBegun = true;
            }
            if (ReplayPlace(lens, ground)) return true;
            PhotoFly((x, z) => ground(new Vector3((float)x, 0f, (float)z)));
            _cam.Forward(out double fx, out double fy, out double fz);
            lens.transform.position = new Vector3((float)_cam.X, (float)_cam.Y, (float)_cam.Z);
            lens.transform.rotation = Quaternion.LookRotation(new Vector3((float)fx, (float)fy, (float)fz), Vector3.up);
            lens.fieldOfView = (float)_cam.Fov;
            return true;
        }

        private void PhotoFly(Func<double, double, double> ground)
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            float ahead = 0f, right = 0f, up = 0f;
            bool fast = false;
#if ENABLE_INPUT_SYSTEM
            if (Application.isFocused)
            {
                PadReader pad = PadDevice.Reader;
                (float mx, float my, float _) = PadStick.Shape(pad.Now.LeftX, pad.Now.LeftY, PadDevice.Dead);
                (float lx, float ly, float _) = PadStick.Shape(pad.Now.RightX, pad.Now.RightY, PadDevice.Dead);
                ahead += my;
                right += mx;
                up += (pad.Held(PadKey.RT) ? 1f : 0f) - (pad.Held(PadKey.LT) ? 1f : 0f);
                fast |= pad.Held(PadKey.L3);
                float look = PadDevice.Settings.Look / 100f * TurnSpeed * dt;
                _cam.Turn(PadStick.Curve(lx) * look, (PadDevice.Settings.Invert ? -1f : 1f) * PadStick.Curve(ly) * look);
                if (pad.Held(PadKey.RB)) _cam.Zoom(Mathf.Pow(HeldZoom, dt));
                if (pad.Held(PadKey.LB)) _cam.Zoom(Mathf.Pow(HeldZoom, -dt));
                Keyboard keys = Keyboard.current;
                if (keys != null)
                {
                    float Two(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
                    ahead += Two(keys.wKey.isPressed, keys.sKey.isPressed);
                    right += Two(keys.dKey.isPressed, keys.aKey.isPressed);
                    up += Two(keys.eKey.isPressed, keys.qKey.isPressed);
                    fast |= keys.shiftKey.isPressed;
                    _cam.Turn(Two(keys.rightArrowKey.isPressed, keys.leftArrowKey.isPressed) * TurnSpeed * 0.7f * dt, Two(keys.upArrowKey.isPressed, keys.downArrowKey.isPressed) * TurnSpeed * 0.7f * dt);
                }
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    if (mouse.leftButton.isPressed || mouse.rightButton.isPressed)
                    {
                        Vector2 by = mouse.delta.ReadValue() * MouseTurn * (1080f / Mathf.Max(1, Screen.height));
                        _cam.Turn(-by.x, -by.y);   // (the scene is dragged, as the watching camera's is)
                    }
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel != 0f) _cam.Zoom(Mathf.Pow(WheelZoom, Mathf.Clamp(wheel, -3f, 3f)));
                }
            }
#endif
            _cam.Fly(Mathf.Clamp(ahead, -1f, 1f), Mathf.Clamp(right, -1f, 1f), Mathf.Clamp(up, -1f, 1f), fast, dt, ground);
        }

        // The mode's own presses: leave, take, let run and hold, the line away.
        private void PhotoKeys(bool clicked)
        {
#if ENABLE_INPUT_SYSTEM
            if (_photoFor++ < 2 || _photoShooting) { PhotoBar(); return; }   // (the press that chose the mode is not its own)
            Keyboard keys = Application.isFocused ? Keyboard.current : null;
            PadReader pad = PadDevice.Reader;
            if (Touch) { if (clicked || keys != null && keys.anyKey.wasPressedThisFrame) Photo = false; return; }
            bool Key(UnityEngine.InputSystem.Controls.KeyControl key) => key != null && key.wasPressedThisFrame;
            if (pad.Pressed(PadKey.B) || pad.Pressed(PadKey.Menu) || keys != null && (Key(keys.escapeKey) || Key(keys.f2Key)))
            {
                PadScreens.PressedAt = Time.frameCount;
                Photo = false;
                return;
            }
            if (ReplayKeys(keys, pad)) { PhotoBar(); return; }
            if (pad.Pressed(PadKey.X) || keys != null && Key(keys.spaceKey)) PhotoRun();
            if (pad.Pressed(PadKey.Y) || keys != null && Key(keys.hKey)) { _photoQuiet = !_photoQuiet; _photoPad = null; }
            if (pad.Pressed(PadKey.A) || keys != null && (Key(keys.enterKey) || Key(keys.numpadEnterKey))) { StartCoroutine(PhotoTake()); return; }
            PhotoBar();
#endif
        }

        private void PhotoRun()
        {
            Playback playback = Watch != null && Watch.Viewer != null ? Watch.Viewer.Playback : null;
            if (playback == null) return;
            _photoHeld = playback.Playing;
            playback.Playing = !playback.Playing;
            _photoWasPlaying = true;
            _photoPad = null;
        }

        private IEnumerator PhotoTake()
        {
            _photoShooting = true;
            if (_photoBar != null) _photoBar.style.display = DisplayStyle.None;
            yield return null;
            string path = null;
            try
            {
                Directory.CreateDirectory(PhotoFolder);
                path = Path.Combine(PhotoFolder, "anatomical-warfare-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture) + ".png");
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception e) { Debug.LogWarning("[photo] " + e.Message); path = null; }
            // (it is taken at the end of a frame, and written on another thread)
            yield return null;
            yield return null;
            for (int i = 0; path != null && i < 60 && !File.Exists(path); i++) yield return null;
            _photoShooting = false;
            if (!_photo) yield break;
            bool kept = path != null && File.Exists(path);
            _photoQuiet = false;
            PhotoBarMake(kept ? W("photo.saved").Replace("{path}", path) : W("photo.failed"));
            _photoPad = PadDevice.Using;
            if (_photoSaid != null) StopCoroutine(_photoSaid);
            _photoSaid = StartCoroutine(PhotoSaid(3.5f));
        }

        private IEnumerator PhotoSaid(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _photoPad = null;
            _photoSaid = null;
        }

        // The line at the foot, made again when the hand changes.
        private void PhotoBar()
        {
            if (Touch || !_photo) return;
            if (_photoQuiet) { _photoBar?.RemoveFromHierarchy(); _photoBar = null; return; }
            if (_photoPad == PadDevice.Using && _photoBar != null) { _photoBar.style.display = DisplayStyle.Flex; return; }
            _photoPad = PadDevice.Using;
            PhotoBarMake(null);
        }

        private void PhotoBarMake(string said)
        {
            _photoBar?.RemoveFromHierarchy();
            _photoBar = new VisualElement { name = "photo-bar", pickingMode = PickingMode.Ignore };
            _photoBar.style.position = Position.Absolute;
            _photoBar.style.left = _photoBar.style.right = 0;
            _photoBar.style.bottom = 18;
            _photoBar.style.flexDirection = FlexDirection.Row;
            _photoBar.style.flexWrap = Wrap.Wrap;
            _photoBar.style.justifyContent = Justify.Center;
            _doc.rootVisualElement.Add(_photoBar);
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.style.flexDirection = FlexDirection.Row;
            plate.style.flexWrap = Wrap.Wrap;
            plate.style.justifyContent = Justify.Center;
            plate.style.backgroundColor = new Color(0.047f, 0.043f, 0.035f, 0.78f);
            plate.style.paddingLeft = plate.style.paddingRight = 14;
            plate.style.paddingTop = plate.style.paddingBottom = 8;
            _photoBar.Add(plate);
            Label Words(string text, bool cap)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.style.color = new Color(0.925f, 0.898f, 0.827f);
                label.style.fontSize = 14;
                label.style.marginLeft = label.style.marginRight = 0;
                if (cap)
                {
                    label.style.fontSize = 12;
                    label.style.marginRight = 5;
                    label.style.paddingLeft = label.style.paddingRight = 6;
                    label.style.paddingTop = label.style.paddingBottom = 2;
                    label.style.backgroundColor = new Color(1f, 1f, 1f, 0.12f);
                }
                return label;
            }
            if (said != null) { plate.Add(Words(said, false)); return; }
            void One(string words, string cap, params PadKey[] keys)
            {
                var one = new VisualElement { pickingMode = PickingMode.Ignore };
                one.style.flexDirection = FlexDirection.Row;
                one.style.alignItems = Align.Center;
                one.style.marginLeft = one.style.marginRight = 9;
                if (_onPad) foreach (PadKey key in keys) one.Add(new PadGlyph(key, PadDevice.Family, 20f));
                else one.Add(Words(cap, true));
                one.Add(Words(W(words), false));
                plate.Add(one);
            }
            // (a pad's two sticks have no picture unpressed: said in words)
            if (_onPad) { One("photo.sticks", null); One("photo.height", null, PadKey.LT, PadKey.RT); One("photo.zoom", null, PadKey.LB, PadKey.RB); }
            else { One("photo.move", "W A S D"); One("photo.height", "Q E"); One("photo.turn", W("photo.drag")); One("photo.zoom", W("photo.wheel")); }
            if (_replaying)
            {
                One("replay.wind", ", .", PadKey.Left, PadKey.Right);
                One(_replay.Running ? "photo.hold" : "replay.run", KeyCapWord("space"), PadKey.X);
                if (!_onPad) { One("replay.slower", "V"); One("replay.follow", "F"); }
                One("replay.key", "K", PadKey.Up);
                One("replay.untake", KeyCapWord("backspace"), PadKey.Down);
                One("replay.play", "P", PadKey.Y);
                One("photo.take", "Enter", PadKey.A);
                if (ClothSwitch.Ready) One("cloth.change", "C", PadKey.R3);
                One("replay.end", "R", PadKey.View);
                return;
            }
            One(_photoHeld ? "photo.run" : "photo.hold", KeyCapWord("space"), PadKey.X);
            if (CanReplay) One("replay.begin", "R", PadKey.View);
            if (ClothSwitch.Ready) One("cloth.change", "C", PadKey.R3);
            One("photo.take", "Enter", PadKey.A);
            One("photo.hide", "H", PadKey.Y);
            One("photo.leave", "Esc", PadKey.B);
        }

        private string KeyCapWord(string key) => key == "space" ? _lang == Lang.Zh ? "空格" : "Space" : key == "backspace" ? _lang == Lang.Zh ? "退格" : "Backspace" : key;
    }
}
