using System;
using System.Globalization;
using Hacs.Game.Frames;
using Hacs.Menu.Setup;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// A live 3D head of the player's made face, drawn with the viewer's own head renderer (<see cref="HeadRenderer.Studio"/>, the face studio's path: the
    /// mesh, property block, face rig and shader a fight's close-up uses) into a render texture the screen shows. The record it draws is the one the fight's
    /// would be: <see cref="FaceStudio.Record"/> for the face, its cast then set to the made face's colours, jitter and detail as
    /// <c>HrplFaceRecords.CustomPhotoCast</c> sets them. Expressions are the studio's poses, settled through the rig (with the rig's own gain, <see cref="HeadRenderer.Gained"/>).
    /// The rig (a camera, a light) is built far above the world's origin and freed with <see cref="Dispose"/>.
    /// </summary>
    public sealed class FacePreview : IDisposable
    {
        /// <summary>The studio's head size (FaceCapture.StudioRadius), a woman's a little less.</summary>
        private const double Radius = 0.0955;
        public const int Size = 512;

        private readonly FaceData _data;
        private readonly HrplFaceManifest _manifest;
        private readonly Material _material;
        private readonly HeadRenderer _heads;
        private readonly GameObject _rig;
        private readonly Camera _camera;
        private readonly RenderTexture _target;
        private readonly Light _light;
        private HeadRenderer.StudioHead _head;
        private FaceStudio.Pose _pose = FaceStudio.Expressions()[0];
        private bool _female;
        private int _seed = 1;
        /// <summary>What the head drawn was built of but its paint (the face without its sculpt's surface and makeup, the sculpt's shape key, the pose): the same, a change repaints it.</summary>
        private string _built;

        /// <summary>The head's turn about the vertical, degrees: 0 front, positive to the player's right.</summary>
        public float Yaw = 20f;

        private FacePreview(FaceData data, HrplFaceManifest manifest, Material material)
        {
            _data = data;
            _manifest = manifest;
            _material = material;
            _heads = new HeadRenderer(material, material);
            _target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "face preview" };
            _rig = new GameObject("Face preview rig") { hideFlags = HideFlags.HideAndDontSave };
            _rig.transform.position = Origin;
            _camera = _rig.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.11f, 0.095f, 0.08f, 1f);
            _camera.fieldOfView = 30f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 20f;
            _camera.allowHDR = false;
            _camera.targetTexture = _target;
            // (a sun from the front and right and above, as the studio sheets light a head: 35 degrees off his front)
            var sun = new GameObject("Face preview sun") { hideFlags = HideFlags.HideAndDontSave };
            sun.transform.SetParent(_rig.transform, false);
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3(0.9f, 0.7f, -0.55f).normalized);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            // (on only while the head is drawn: a directional light lights every camera's scene, the menu's backdrop too)
            light.enabled = false;
            _light = light;
        }

        private static readonly Vector3 Origin = new Vector3(0f, 5000f, 0f);

        /// <summary>The picture the head is drawn into.</summary>
        public RenderTexture Texture => _target;

        /// <summary>The face data the game draws heads from (Resources hacs-faces), or null where the build has none.</summary>
        public FaceData Data => _data;

        /// <summary>The faces' manifest (their skin and hair), as the sim reads it.</summary>
        public HrplFaceManifest Manifest => _manifest;

        /// <summary>
        /// A preview, or null where the build lacks what a head needs (the face data, the face shader's material, the manifest): the screen then
        /// shows its sliders without a head. The material is the face material kept in Resources ("FacePreview", the viewer's HacsFace.mat), else the shader by name.
        /// </summary>
        public static FacePreview TryCreate()
        {
            try
            {
                FaceData data = FaceData.Shared();
                if (data == null) return null;
                // (a made face's sculpt drawn: the viewer's heads read it through this)
                MadeFaceReader.Install();
                // (the head is drawn by the pipeline in force: the built-in pipeline's Hacs/Face, a surface shader, draws nothing under URP, where only the hair
                // was drawn and the face screen showed a dark smear of the hair's inside (the Windows player, whose menu runs under the Showcase level's URP);
                // under URP the showcase's own face shader, as a fight's close-up draws it)
                Material material = GraphicsSettings.currentRenderPipeline != null ? UrpMaterial() : Resources.Load<Material>("FacePreview");
                if (material == null)
                {
                    Shader shader = Shader.Find("Hacs/Face");
                    if (shader == null) return null;
                    material = new Material(shader);
                }
                else if (material.name != "face preview (URP)") material = new Material(material);
                HrplFaceManifest manifest = HrplFaceManifest.Read(CSharpSim.PackFile);
                return new FacePreview(data, manifest, material);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[face] no head preview: " + e.Message);
                return null;
            }
        }

        /// <summary>The URP face's material (Hacs/Showcase/Face, plain: no _PAINTED), or null where the build lacks the shader.</summary>
        private static Material UrpMaterial()
        {
            Shader shader = Shader.Find(UrpFaceShader);
            return shader == null ? null : new Material(shader) { name = "face preview (URP)" };
        }

        public const string UrpFaceShader = "Hacs/Showcase/Face";

        /// <summary>The expression poses the studio has, by name, that a face is worth seeing in.</summary>
        public static readonly string[] PoseNames = { "neutral", "smirk", "fury", "shout", "pain", "fear" };

        /// <summary>Draws <paramref name="face"/>, in the pose of that name (neutral for a name the studio lacks).</summary>
        public void Show(CustomFace face, string pose = "neutral")
        {
            FaceStudio.Pose chosen = _pose;
            foreach (FaceStudio.Pose p in FaceStudio.Expressions()) if (p.Name == pose) chosen = p; // js-for-of
            _pose = chosen;
            FaceRecord record = RecordOf(face, out _female);
            string built = BuiltKey(face, chosen.Name);
            if (record != null && _head != null && built == _built)
            {
                // (only the sculpt's surface or makeup changed: the head's paint again, no head built)
                _heads.RepaintStudio(_head, record, _female);
                Render();
                return;
            }
            _head?.Dispose();
            _head = null;
            _built = null;
            if (record == null) return;
            _head = _heads.Studio(record, _female, _female ? Radius * 0.95 : Radius, _seed);
            _head?.Settle(_pose.Frame());
            if (_head != null) _built = built;
            Render();
        }

        /// <summary>The face as its head is built (every field but the sculpt's paint: its shape key stands for the sculpt), and the pose.</summary>
        private static string BuiltKey(CustomFace face, string pose)
        {
            CustomFace plain = face.Copy();
            plain.Sculpt = null;
            return plain.ToJson() + "|" + (face.Sculpt?.ShapeKey() ?? "") + "|" + pose;
        }

        /// <summary>
        /// The FACE record of a made face: the studio's for its face, the cast then the made face's own (the skin and hair of the choice or the manifest's, the
        /// jitter and detail the sim's CustomPhotoCast would give, the look's facial hair and hair style).
        /// </summary>
        public FaceRecord RecordOf(CustomFace face, out bool female)
        {
            female = false;
            int index = _data.IndexOf(face.FaceId);
            if (index < 0) return null;
            female = _data.FaceFemale[index];
            HrplFaceEntry entry = _manifest.Of(face.FaceId);
            var subject = new FaceStudio.Subject { FaceId = face.FaceId, Female = female, Age = 30, FacialHair = face.FacialHair.Length > 0 ? face.FacialHair : "none" };
            if (entry != null) { subject.Skin = Hex(entry.Skin); subject.Hair = Hex(entry.Hair); }
            if (face.Skin.Length > 0) subject.Skin = Hex(face.Skin);
            if (face.Hair.Length > 0) { subject.Hair = Hex(face.Hair); subject.LookHair = Hex(face.Hair); }
            FaceRecord record = FaceStudio.Record(_data, subject);
            if (record == null) return null;
            FaceCast cast = record.Cast;
            cast.Jitter[0] = face.Width * HrplFaceTables.VaryWidth;
            cast.Jitter[1] = face.EyeRow * HrplFaceTables.VaryEyeRow;
            cast.Jitter[2] = face.MouthRow * HrplFaceTables.VaryMouthRow;
            cast.Detail[1] = female ? 0 : face.Stubble;
            cast.Detail[2] = face.Freckles;
            cast.Detail[3] = face.Moles;
            cast.Detail[4] = face.Redness;
            cast.Detail[5] = face.Wrinkles;
            string style = face.HairStyle.Length > 0 ? face.HairStyle : female ? "long" : "cleanShort";
            HrplHairShape shape = HrplCrowdKeys.ShapeOf(style);
            cast.HairStyle = style;
            cast.HairLength = shape?.Length ?? "short";
            cast.HairScalp = shape?.Scalp ?? "";
            cast.HairStubble = shape?.Stubble ?? -1;
            // (the sculpt the fight carries too, HRPL v15: the head shaped and painted by it)
            cast.Sculpt = face.Sculpt?.ToJson();
            return record;
        }

        private static Color32 Hex(string text)
        {
            string digits = text.TrimStart('#');
            if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return new Color32(0xb3, 0x86, 0x76, 255);
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }

        /// <summary>Draws the head once more (a turn, a new pose): the camera's picture of it.</summary>
        public void Render()
        {
            if (_head == null) return;
            Quaternion turn = Quaternion.identity;
            var matrix = Matrix4x4.TRS(Origin, turn, Vector3.one);
            double r = _female ? Radius * 0.95 : Radius;
            Vector3 aim = Origin + new Vector3(0f, (float)(-0.3 * r), 0f);
            Vector3 look = Quaternion.AngleAxis(Yaw, Vector3.up) * Vector3.right;
            _camera.transform.position = aim + look * (float)(r * 5.2) + new Vector3(0f, (float)(0.05 * r), 0f);
            _camera.transform.rotation = Quaternion.LookRotation(aim - _camera.transform.position, Vector3.up);
            _heads.DrawStudio(_head, matrix, _camera);
            // (URP lights a surface by its main light, RenderSettings.sun where one is set: the menu's backdrop sun, not the preview's. The preview's is the sun
            // for its own picture, the backdrop's put back after)
            Light sun = RenderSettings.sun;
            RenderSettings.sun = _light;
            _light.enabled = true;
            try { _camera.Render(); }
            finally { RenderSettings.sun = sun; _light.enabled = false; }
        }

        public void Dispose()
        {
            _head?.Dispose();
            _head = null;
            _heads?.Dispose();
            if (_rig != null) Destroy(_rig);
            if (_target != null) { _target.Release(); Destroy(_target); }
            if (_material != null) Destroy(_material);
        }

        // (an editor tool's preview, FaceHeadShots, is freed out of play mode, where Destroy is not allowed)
        private static void Destroy(UnityEngine.Object thing)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
