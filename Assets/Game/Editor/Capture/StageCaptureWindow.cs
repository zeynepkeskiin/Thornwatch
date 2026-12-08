using System.Collections.Generic;
using System.IO;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Capture
{
    /// <summary>
    /// Renders the stage capture set of PLAN.md section 6 with a temporary camera into
    /// Docs/Captures/&lt;stage&gt;/. A folder that already exists is never written into, so a redo after
    /// feedback has to get a new name (S05b_...).
    /// </summary>
    public sealed class StageCaptureWindow : EditorWindow
    {
        private const string LogGroup = "Capture";
        private const string DefaultStageName = "S00_Project";
        private const string PlayerTag = "Player";

        private const int TopResolution = 2048;
        private const int WideWidth = 1920;
        private const int WideHeight = 1080;
        private const int DepthBits = 24;

        private const float TopCameraHeight = 300f;
        private const float FarClip = 2000f;
        private const float NearClip = 0.1f;
        private const float TownSpan = 220f;
        private const float TerrainSpan = 512f;
        private const float PlazaSpan = 80f;

        // The far-camera pose of PLAN.md 6: distance 40, pitch 60, FOV 40.
        private const float FarDistance = 40f;
        private const float FarPitch = 60f;
        private const float FarFov = 40f;

        // Shoulder-camera eye: marker + 1.7 m, FOV 55.
        private const float EyeHeight = 1.7f;
        private const float EyeFov = 55f;

        // Labels float above every roof and are sized so a 220 m capture stays readable.
        private const float LabelHeightAboveMarker = 60f;
        // World-space TMP: font size 10 is about 1 m of cap height, so 220 m span -> ~4 m letters.
        private const float LabelFontSizePerMetreOfSpan = 0.12f;
        private const string LabelBackingColor = "#000000B0";
        // Stand-in for the 1.8 m reference character (a Unity capsule is 1 wide and 2 tall).
        private const float StandInHeight = 1.8f;
        private const float StandInWidth = 0.6f;

        private string _stageName = DefaultStageName;

        [MenuItem("Tools/Thornwatch/Capture Stage...")]
        private static void Open()
        {
            GetWindow<StageCaptureWindow>(true, "Capture Stage");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Folder under Docs/Captures (e.g. S01_Terrain)");
            _stageName = EditorGUILayout.TextField("Stage", _stageName);
            if (GUILayout.Button("Capture"))
            {
                CaptureStage(_stageName);
            }
        }

        public static void CaptureStage(string stageName)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Captures", stageName));
            if (Directory.Exists(folder))
            {
                EditorUtility.DisplayDialog("Capture refused",
                    folder + " already exists. Captures are never overwritten — pick a new stage name.", "OK");
                return;
            }

            Directory.CreateDirectory(folder);
            List<string> skipped = new List<string>();

            // The player stands on the spawn marker; hide it so it does not fill the eye-level view.
            List<Renderer> hidden = new List<Renderer>();
            foreach (GameObject player in GameObject.FindGameObjectsWithTag(PlayerTag))
            {
                foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.enabled)
                    {
                        renderer.enabled = false;
                        hidden.Add(renderer);
                    }
                }
            }

            RenderTop(folder, "top_town.png", TownSpan, false);
            RenderTop(folder, "top_town_labeled.png", TownSpan, true);
            RenderTop(folder, "top_terrain.png", TerrainSpan, false);
            RenderTop(folder, "top_plaza.png", PlazaSpan, false);
            RenderTop(folder, "top_plaza_labeled.png", PlazaSpan, true);

            RenderFar(folder, "far_N.png", 180f);
            RenderFar(folder, "far_E.png", 270f);
            RenderFar(folder, "far_S.png", 0f);
            RenderFar(folder, "far_W.png", 90f);

            RenderEye(folder, "eye_spawn.png", "Marker_Spawn", false, skipped);
            RenderEye(folder, "eye_gate_south.png", "Marker_Exit_South", true, skipped);
            RenderEye(folder, "eye_gate_west.png", "Marker_Exit_West", true, skipped);
            RenderEye(folder, "eye_gate_east.png", "Marker_Exit_East", true, skipped);

            foreach (Renderer renderer in hidden)
            {
                renderer.enabled = true;
            }

            string note = skipped.Count == 0 ? "" : " Skipped (marker missing): " + string.Join(", ", skipped) + ".";
            GameLog.Log("Captures written to " + folder + "." + note, LogGroup);
        }

        private static void RenderTop(string folder, string fileName, float span, bool labeled)
        {
            List<GameObject> labels = labeled ? CreateLabels(span) : null;

            Camera camera = CreateCamera();
            camera.orthographic = true;
            camera.orthographicSize = span * 0.5f;
            camera.transform.SetPositionAndRotation(Vector3.up * TopCameraHeight, Quaternion.Euler(90f, 0f, 0f));
            Render(camera, Path.Combine(folder, fileName), TopResolution, TopResolution);

            if (labels != null)
            {
                foreach (GameObject label in labels)
                {
                    DestroyImmediate(label);
                }
            }
        }

        // yaw is the camera's heading: 0 looks north (so it stands south of the square).
        private static void RenderFar(string folder, string fileName, float yaw)
        {
            Camera camera = CreateCamera();
            camera.fieldOfView = FarFov;
            Quaternion rotation = Quaternion.Euler(FarPitch, yaw, 0f);
            camera.transform.SetPositionAndRotation(Vector3.zero - rotation * Vector3.forward * FarDistance, rotation);
            Render(camera, Path.Combine(folder, fileName), WideWidth, WideHeight);
        }

        // Exit markers face out of town; entering through the gate means looking the other way.
        private static void RenderEye(string folder, string fileName, string markerName, bool lookBack, List<string> skipped)
        {
            GameObject marker = GameObject.Find(markerName);
            if (marker == null)
            {
                skipped.Add(fileName);
                return;
            }

            Vector3 forward = marker.transform.forward;
            forward.y = 0f;
            if (lookBack)
            {
                forward = -forward;
            }

            Camera camera = CreateCamera();
            camera.fieldOfView = EyeFov;
            camera.transform.SetPositionAndRotation(marker.transform.position + Vector3.up * EyeHeight,
                Quaternion.LookRotation(forward.normalized, Vector3.up));
            Render(camera, Path.Combine(folder, fileName), WideWidth, WideHeight);
        }

        private static List<GameObject> CreateLabels(float span)
        {
            List<GameObject> labels = new List<GameObject>();
            foreach (TownMarker marker in FindObjectsByType<TownMarker>(FindObjectsSortMode.None))
            {
                GameObject labelObject = new GameObject("CaptureLabel_" + marker.name);
                labelObject.hideFlags = HideFlags.HideAndDontSave;
                labelObject.transform.SetPositionAndRotation(
                    marker.transform.position + Vector3.up * LabelHeightAboveMarker, Quaternion.Euler(90f, 0f, 0f));

                TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
                // <mark> draws a dark plate behind the letters so names read on cobble and grass alike.
                text.text = "<mark=" + LabelBackingColor + ">" + ShortName(marker.name) + "</mark>";
                text.fontSize = span * LabelFontSizePerMetreOfSpan;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.color = Color.white;
                // An editor-only object never gets a frame before the render below; build its mesh now.
                text.ForceMeshUpdate();
                labels.Add(labelObject);

                // Gizmos never reach a camera render; people-shaped markers get a stand-in capsule.
                if (marker.Type == MarkerType.NpcService || marker.Type == MarkerType.Spawn)
                {
                    labels.Add(CreateStandIn(marker.transform.position));
                }
            }

            return labels;
        }

        private static GameObject CreateStandIn(Vector3 foot)
        {
            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "CaptureStandIn";
            capsule.hideFlags = HideFlags.HideAndDontSave;
            DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.transform.position = foot + Vector3.up * (StandInHeight * 0.5f);
            capsule.transform.localScale = new Vector3(StandInWidth, StandInHeight * 0.5f, StandInWidth);
            return capsule;
        }

        private static string ShortName(string markerName)
        {
            return markerName.Replace("Marker_", "").Replace("NPC_", "").Replace("Alley_", "").Replace("Street_", "");
        }

        private static Camera CreateCamera()
        {
            GameObject cameraObject = new GameObject("CaptureCamera");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = NearClip;
            camera.farClipPlane = FarClip;
            return camera;
        }

        private static void Render(Camera camera, string path, int width, int height)
        {
            RenderTexture target = new RenderTexture(width, height, DepthBits, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;

            File.WriteAllBytes(path, image.EncodeToPNG());

            camera.targetTexture = null;
            DestroyImmediate(image);
            DestroyImmediate(target);
            DestroyImmediate(camera.gameObject);
        }
    }
}
