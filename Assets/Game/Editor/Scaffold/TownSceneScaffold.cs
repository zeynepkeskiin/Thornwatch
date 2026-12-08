using Game.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor.Scaffold
{
    
    public static class TownSceneScaffold
    {
        private const string LogGroup = "Scaffold";
        private const string ScenePath = "Assets/Game/Scenes/Town_Thornwatch.unity";
        private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        // A mid-morning sun from the south-east, so building faces read in the top-down captures.
        private static readonly Vector3 SunEuler = new Vector3(50f, -30f, 0f);

        // Starting pose of the plain scene camera: above the Waystone court looking at the square.
        // The player camera rig replaces it in S3.
        private static readonly Vector3 CameraPosition = new Vector3(0f, 25f, -60f);
        private static readonly Vector3 CameraEuler = new Vector3(25f, 0f, 0f);

        private static readonly string[] RootGroups =
        {
            "Terrain", "Water", "Buildings", "Props", "Vegetation", "Lighting", "Markers", "Colliders",
            "Gameplay", "Audio"
        };

        private static readonly string[] BuildingGroups =
        {
            "Plaza", "North_Garrison", "West_Thornside", "East_Riverside", "South_Kingsroad", "Walls_Gates"
        };

        private static readonly string[] PropGroups = { "Plaza", "Streets", "Districts" };
        private static readonly string[] ColliderGroups = { "Blockers_River", "Blockers_Gates", "OutOfBounds" };
        private static readonly string[] GameplayGroups = { "Cameras", "ExitZones" };

        [MenuItem("Tools/Thornwatch/Scaffold/S0 Town Scene")]
        private static void CreateTownScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorUtility.DisplayDialog("Scaffold refused",
                    ScenePath + " already exists. This scaffold only creates it once.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Transform buildings = null;
            Transform props = null;
            Transform lighting = null;
            Transform colliders = null;
            Transform gameplay = null;
            foreach (string groupName in RootGroups)
            {
                Transform group = new GameObject(groupName).transform;
                switch (groupName)
                {
                    case "Buildings": buildings = group; break;
                    case "Props": props = group; break;
                    case "Lighting": lighting = group; break;
                    case "Colliders": colliders = group; break;
                    case "Gameplay": gameplay = group; break;
                }
            }

            AddChildren(buildings, BuildingGroups);
            AddChildren(props, PropGroups);
            AddChildren(colliders, ColliderGroups);
            AddChildren(gameplay, GameplayGroups);

            CreateSun(lighting);
            CreateGlobalVolume(lighting);
            CreateCamera(gameplay.Find("Cameras"));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            GameLog.Log("Created and saved " + ScenePath + "; it is now the only scene in Build Settings.", LogGroup);
        }

        private static void AddChildren(Transform parent, string[] names)
        {
            foreach (string childName in names)
            {
                new GameObject(childName).transform.SetParent(parent, false);
            }
        }

        private static void CreateSun(Transform parent)
        {
            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(parent, false);
            sunObject.transform.rotation = Quaternion.Euler(SunEuler);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        private static void CreateGlobalVolume(Transform parent)
        {
            GameObject volumeObject = new GameObject("Global Volume");
            volumeObject.transform.SetParent(parent, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        }

        private static void CreateCamera(Transform parent)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(parent, false);
            cameraObject.transform.SetPositionAndRotation(CameraPosition, Quaternion.Euler(CameraEuler));
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
        }
    }
}
