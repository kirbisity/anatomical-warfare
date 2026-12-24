using System;
using System.Globalization;
using System.IO;
using Hacs.Menu;
using Hacs.Viewer;
using UnityEngine;
using PadKey = Hacs.Menu.PadKey;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// Photo mode's replay (a duel, whose every frame is held): the fight wound back, run slowly, and the camera's places put down and played as one move (<see cref="ReplayCam"/>). What is
    /// drawn is the fight as it was fought. A shot played is kept as a small text file (ShotList) in the game's own folder.
    /// </summary>
    public sealed partial class BattleHud
    {
        private readonly ReplayCam _replay = new ReplayCam();
        private ReplayTrack _replayTrack;
        private bool _replaying;

        /// <summary>The folder the shots are kept in.</summary>
        public static string ShotFolder => Path.Combine(Application.persistentDataPath, "Shots");

        /// <summary>The replay's camera and moment while it is on; else null.</summary>
        public ReplayCam ReplayShown => _replaying ? _replay : null;

        private bool CanReplay => Watch != null && Watch.Shown != null && Watch.Shown.Whole;

        /// <summary>Turns photo mode's replay on or off; false where the fight is not held whole.</summary>
        public bool Replay(bool on)
        {
            if (on == _replaying) return true;
            if (!on)
            {
                _replaying = false;
                _replayTrack = null;
                if (Watch != null) Watch.Replay = null;
                _photoPad = null;
                return true;
            }
            if (!_photo || !CanReplay) return false;
            _replayTrack = new ReplayTrack(Watch.Shown);
            _replay.Begin(0, (Watch.Shown.FrameCount - 1) * Watch.Shown.FrameSeconds);
            _replaying = true;
            Playback playback = Watch.Viewer.Playback;
            if (playback.Playing) { playback.Playing = false; _photoWasPlaying = _photoHeld = true; }
            Watch.Replay = () => _replay.At;
            _photoPad = null;
            return true;
        }

        /// <summary>Plays a shot from <paramref name="lead"/> seconds before it (the film recorder; the player's own by the key).</summary>
        public void PlayShot(Shot shot, double lead) => _replay.Play(shot, lead);

        // Each frame in the camera's own step: the shot's camera where one is played. Returns whether it placed the camera.
        private bool ReplayPlace(Camera lens, Func<Vector3, float> ground)
        {
            Shot shot = _replaying ? _replay.Film : null;
            if (shot == null) return false;
            _replayTrack.Camera(shot, _replay.FilmAt, ground, out Vector3 eye, out Vector3 aim, out float fov);
            lens.transform.position = eye;
            lens.transform.rotation = Quaternion.LookRotation(aim - eye, Vector3.up);
            lens.fieldOfView = fov;
            Vector3 way = (aim - eye).normalized;
            // (the free camera stands where the shot leaves it)
            _cam.Begin(eye.x, eye.y, eye.z, way.x, way.y, way.z, fov);
            return true;
        }

        private void ReplayStep()
        {
            if (!_replaying) return;
            double dt = Watch != null && Watch.FixedDt > 0 ? Watch.FixedDt : Mathf.Min(0.1f, Time.unscaledDeltaTime);
#if ENABLE_INPUT_SYSTEM
            if (Application.isFocused && !_photoShooting)
            {
                PadReader pad = PadDevice.Reader;
                Keyboard keys = Keyboard.current;
                double way = (pad.Held(PadKey.Right) ? 1 : 0) - (pad.Held(PadKey.Left) ? 1 : 0);
                bool fast = pad.Held(PadKey.L3);
                if (keys != null)
                {
                    way += (keys.periodKey.isPressed ? 1 : 0) - (keys.commaKey.isPressed ? 1 : 0);
                    fast |= keys.shiftKey.isPressed;
                }
                _replay.Turn(Math.Max(-1, Math.Min(1, way)), fast, dt);
            }
#endif
            bool filmed = _replay.Film != null, ran = _replay.Running;
            _replay.Frame(dt);
            if (filmed && _replay.Film == null || ran && !_replay.Running) _photoPad = null;
        }

#if ENABLE_INPUT_SYSTEM
        // The replay's presses, and the cloth's; true where one was theirs.
        private bool ReplayKeys(Keyboard keys, PadReader pad)
        {
            bool Key(UnityEngine.InputSystem.Controls.KeyControl key) => key != null && key.wasPressedThisFrame;
            if (ClothSwitch.Ready && (Key(keys?.cKey) || pad.Pressed(PadKey.R3)))
            {
                ClothSwitch.Mode = (ClothSwitch.Mode + 1) % 3;
                Said(W(ClothSwitch.Mode == 0 ? "cloth.today" : ClothSwitch.Mode == 1 ? "cloth.one" : "cloth.two"));
                return true;
            }
            if (Key(keys?.rKey) || pad.Pressed(PadKey.View))
            {
                if (!Replay(!_replaying)) Said(W("replay.none"));
                return true;
            }
            if (!_replaying) return false;
            string Count(string words) => W(words).Replace("{n}", _replay.Keys.ToString(CultureInfo.InvariantCulture));
            if (pad.Pressed(PadKey.X) || Key(keys?.spaceKey)) { _replay.Run(); _photoPad = null; return true; }
            if (Key(keys?.vKey))
            {
                _replay.Faster(_replay.SpeedAt == 0 ? ReplayCam.Speeds.Length : -1);
                Said(W("replay.speed").Replace("{x}", _replay.Speed.ToString("0.##", CultureInfo.InvariantCulture)));
                return true;
            }
            if (Key(keys?.fKey))
            {
                string man = _replay.Beside == ReplayCam.Both ? null : _replay.Beside != null ? ReplayCam.Both : "number " + _replayTrack.Nearest(new Vector3((float)_cam.X, (float)_cam.Y, (float)_cam.Z) + CameraWay() * 4f, _replay.At).ToString(CultureInfo.InvariantCulture);
                Said(W(!_replay.Follow(man) ? "replay.keysDown" : man == ReplayCam.Both ? "replay.both" : man != null ? "replay.beside" : "replay.standing"));
                return true;
            }
            if (Key(keys?.kKey) || pad.Pressed(PadKey.Up)) { PutKey(); Said(Count("replay.keyed")); return true; }
            if (Key(keys?.backspaceKey) || pad.Pressed(PadKey.Down)) { if (_replay.TakeUp()) Said(Count("replay.keyed")); return true; }
            if (Key(keys?.pKey) || pad.Pressed(PadKey.Y)) { PlayKeys(); return true; }
            return false;
        }

        private void PlayKeys()
        {
            Shot shot = _replay.Made("shot-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            if (shot == null) { Said(W("replay.twoKeys")); return; }
            GameRequest request = GameSession.Current.Request;
            shot.Seed = request?.Seed ?? 1;
            if (request != null && request.Mode == GameModeKeys.Versus && request.Red.Count > 0 && request.Blue.Count > 0) { shot.Red = request.Red[0]; shot.Blue = request.Blue[0]; shot.Place = request.Place; }
            else shot.Level = request?.Key ?? request?.Mode ?? "duel";
            shot.Weather = Hacs.Prefs.BattleSky.WeatherFor(request?.Place);
            shot.Hour = Hacs.Prefs.BattleSky.HourFor(request?.Place);
            _replay.Play(shot);
            try
            {
                Directory.CreateDirectory(ShotFolder);
                File.WriteAllText(Path.Combine(ShotFolder, shot.Name + ".txt"), shot.Text());
            }
            catch (Exception e) { Debug.LogWarning("[replay] " + e.Message); }
            _photoPad = null;
        }
#endif

        private Vector3 CameraWay()
        {
            _cam.Forward(out double x, out double y, out double z);
            return new Vector3((float)x, (float)y, (float)z);
        }

        // The camera as it stands, as a key: on the ground, or beside the man it goes with.
        private void PutKey()
        {
            Vector3 middle = Vector3.zero, ahead = Vector3.forward, eye = new Vector3((float)_cam.X, (float)_cam.Y, (float)_cam.Z);
            if (_replay.Beside != null)
                _replayTrack.Frame(new Shot { Frame = _replay.Beside == ReplayCam.Both ? ReplayCam.Both : "with", Man = _replay.Beside, Start = _replay.At }, _replay.At, Hacs.Viewer.Showcase.ShowcaseDirector.GroundAt, out middle, out ahead);
            Quaternion turned = Quaternion.Inverse(Quaternion.LookRotation(ahead, Vector3.up));
            eye = turned * (eye - middle);
            Vector3 aim = eye + turned * CameraWay() * 4f;
            _replay.Key(new ShotKey { A = eye.x, B = eye.y, C = eye.z, AimX = aim.x, AimY = aim.y, AimZ = aim.z, Fov = _cam.Fov });
        }

        // A line at the foot for a moment, then the buttons again.
        private void Said(string words)
        {
            _photoQuiet = false;
            PhotoBarMake(words);
            _photoPad = PadDevice.Using;
            if (_photoSaid != null) StopCoroutine(_photoSaid);
            _photoSaid = StartCoroutine(PhotoSaid(1.6f));
        }

        /// <summary>Photo mode's camera put somewhere (our own walks'; the player flies it).</summary>
        public void PhotoStand(Vector3 eye, Vector3 aim, float fov)
        {
            Vector3 way = (aim - eye).normalized;
            _cam.Begin(eye.x, eye.y, eye.z, way.x, way.y, way.z, fov);
        }

        /// <summary>Photo mode's line put away, as H does (the film recorder).</summary>
        public void Quiet() { _photoQuiet = true; PhotoBar(); }
    }
}
