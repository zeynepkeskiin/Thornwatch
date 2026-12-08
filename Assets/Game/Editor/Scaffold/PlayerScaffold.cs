using Game.Runtime.CameraSystem;
using Game.Runtime.Core;
using Game.Runtime.PlayerSystem;
using Game.Runtime.TownSystem;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Editor.Scaffold
{
    /// <summary>
    /// Stage S3: settings assets, the Player prefab, the two Cinemachine cameras, the camera rig, the
    /// out-of-bounds net and the TownSceneManager, all wired in the scene. Runs once: refuses when the
    /// Player prefab or a Player object already exists.
    /// </summary>
    public static class PlayerScaffold
    {
        private const string LogGroup = "Scaffold";
        private const string MotorSettingsPath = "Assets/Game/Data/Gameplay/PlayerMotor.asset";
        private const string CameraSettingsPath = "Assets/Game/Data/Gameplay/PlayerCamera.asset";
        private const string InputPath = "Assets/Game/Data/Input/GameInput.inputactions";
        private const string PlayerPrefabPath = "Assets/Game/Prefabs/Gameplay/Player.prefab";
        private const string PlayerMaterialPath = "Assets/Game/Art/Materials/Blockout/Mat_Player.mat";

        // Reference character of the brief: 1.8 m, radius 0.3, step 0.35, slope 40 (PLAN.md 4.3).
        private const float Height = 1.8f, Radius = 0.3f, StepOffset = 0.35f, SlopeLimit = 40f, SkinWidth = 0.03f;
        private const float PivotHeight = 1.6f;
        private const float PrimitiveCapsuleHeight = 2f;
        private static readonly Vector3 NoseSize = new Vector3(0.2f, 0.12f, 0.2f);
        private static readonly Vector3 NosePosition = new Vector3(0f, 1.5f, 0.3f);
        private static readonly Color PlayerColor = new Color(0.95f, 0.55f, 0.15f);

        // The net's top sits at y = -8, under every walkable surface (river bed -3.5).
        private static readonly Vector3 OutOfBoundsSize = new Vector3(600f, 10f, 600f);
        private const float OutOfBoundsCentreY = -13f;

        [MenuItem("Tools/Thornwatch/Scaffold/S3 Player")]
        private static void CreatePlayer()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) != null || GameObject.Find("Player") != null)
            {
                EditorUtility.DisplayDialog("Scaffold refused", "The Player already exists; this scaffold only runs once.", "OK");
                return;
            }

            PlayerMotorSo motorSettings = ScriptableObject.CreateInstance<PlayerMotorSo>();
            AssetDatabase.CreateAsset(motorSettings, MotorSettingsPath);
            PlayerCameraSo cameraSettings = ScriptableObject.CreateInstance<PlayerCameraSo>();
            cameraSettings.ShoulderObstacleLayers = LayerMask.GetMask("Default", "Ground", "Blockout", "Interior");
            AssetDatabase.CreateAsset(cameraSettings, CameraSettingsPath);

            GameObject prefab = CreatePlayerPrefab(motorSettings);

            Transform gameplay = GameObject.Find("Gameplay").transform;
            Transform cameras = gameplay.Find("Cameras");
            Transform spawn = GameObject.Find("Marker_Spawn").transform;

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gameplay);
            player.transform.position = spawn.position;
            Transform pivot = player.transform.Find("CameraPivot");

            GameObject mainCamera = cameras.Find("Main Camera").gameObject;
            CinemachineBrain brain = mainCamera.AddComponent<CinemachineBrain>();

            CinemachineCamera shoulder = CreateCamera("CM_Shoulder", cameras, pivot, out CinemachineThirdPersonFollow shoulderFollow);
            CinemachineCamera far = CreateCamera("CM_Far", cameras, pivot, out CinemachineThirdPersonFollow farFollow);

            GameObject rigObject = new GameObject("CameraRig");
            rigObject.transform.SetParent(cameras, false);
            PlayerCameraRig rig = rigObject.AddComponent<PlayerCameraRig>();
            rig.enabled = false;
            Wire(rig, ("_settings", cameraSettings), ("_pivot", pivot), ("_brain", brain), ("_shoulderCamera", shoulder),
                ("_shoulderFollow", shoulderFollow), ("_farCamera", far), ("_farFollow", farFollow));

            GameObject net = new GameObject("OutOfBoundsVolume");
            net.transform.SetParent(GameObject.Find("Colliders").transform.Find("OutOfBounds"), false);
            BoxCollider netCollider = net.AddComponent<BoxCollider>();
            netCollider.isTrigger = true;
            netCollider.size = OutOfBoundsSize;
            netCollider.center = Vector3.up * OutOfBoundsCentreY;
            OutOfBoundsVolume outOfBounds = net.AddComponent<OutOfBoundsVolume>();

            GameObject managerObject = new GameObject("TownSceneManager");
            managerObject.transform.SetParent(gameplay, false);
            managerObject.transform.SetAsFirstSibling();
            TownSceneManager manager = managerObject.AddComponent<TownSceneManager>();
            Wire(manager, ("_input", player.GetComponent<PlayerInputReader>()), ("_motor", player.GetComponent<PlayerMotor>()),
                ("_respawn", player.GetComponent<PlayerRespawn>()), ("_cameraRig", rig), ("_spawnPoint", spawn), ("_outOfBounds", outOfBounds));

            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorSceneManager.SaveScene(player.scene);
            AssetDatabase.SaveAssets();
            GameLog.Log("Player, cameras, rig, out-of-bounds net and TownSceneManager created; scene saved.", LogGroup);
        }

        private static GameObject CreatePlayerPrefab(PlayerMotorSo motorSettings)
        {
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", PlayerColor);
            AssetDatabase.CreateAsset(material, PlayerMaterialPath);

            GameObject root = new GameObject("Player");
            root.tag = "Player";
            root.layer = LayerMask.NameToLayer("Player");

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = Height;
            controller.radius = Radius;
            controller.center = Vector3.up * (Height * 0.5f);
            controller.stepOffset = StepOffset;
            controller.slopeLimit = SlopeLimit;
            controller.skinWidth = SkinWidth;

            GameObject model = new GameObject("PlayerModel");
            model.transform.SetParent(root.transform, false);
            model.layer = root.layer;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Capsule";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(model.transform, false);
            body.transform.localPosition = Vector3.up * (Height * 0.5f);
            body.transform.localScale = new Vector3(Radius * 2f, Height / PrimitiveCapsuleHeight, Radius * 2f);
            body.GetComponent<MeshRenderer>().sharedMaterial = material;
            body.layer = root.layer;

            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(model.transform, false);
            nose.transform.localPosition = NosePosition;
            nose.transform.localScale = NoseSize;
            nose.GetComponent<MeshRenderer>().sharedMaterial = material;
            nose.layer = root.layer;

            GameObject pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = Vector3.up * PivotHeight;

            PlayerInputReader input = root.AddComponent<PlayerInputReader>();
            Wire(input, ("_actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath)));

            PlayerMotor motor = root.AddComponent<PlayerMotor>();
            motor.enabled = false;
            Wire(motor, ("_settings", motorSettings), ("_controller", controller), ("_model", model.transform));

            PlayerRespawn respawn = root.AddComponent<PlayerRespawn>();
            Wire(respawn, ("_controller", controller), ("_model", model.transform));

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static CinemachineCamera CreateCamera(string name, Transform parent, Transform pivot, out CinemachineThirdPersonFollow follow)
        {
            GameObject cameraObject = new GameObject(name);
            cameraObject.transform.SetParent(parent, false);
            CinemachineCamera camera = cameraObject.AddComponent<CinemachineCamera>();
            camera.Follow = pivot;
            follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
            return camera;
        }

        private static void Wire(Object target, params (string field, Object value)[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            foreach ((string field, Object value) in values)
            {
                serialized.FindProperty(field).objectReferenceValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
