using Game.Runtime.Core;
using Game.Runtime.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>Puts the test tools in the scene: Gameplay/ColliderView (tick Show to see every collider).</summary>
    public static class DebugToolsBuilder
    {
        private const string SettingsPath = "Assets/Game/Data/Debug/ColliderView.asset";

        [MenuItem("Tools/Thornwatch/Layout/R11 Debug Tools")]
        public static void Build()
        {
            Transform gameplay = GameObject.Find("Gameplay").transform;
            Transform view = gameplay.Find("ColliderView");
            if (view == null)
            {
                view = new GameObject("ColliderView").transform;
                view.SetParent(gameplay, false);
                view.gameObject.AddComponent<ColliderView>();
            }

            ColliderViewSo settings = AssetDatabase.LoadAssetAtPath<ColliderViewSo>(SettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Game/Data/Debug")) AssetDatabase.CreateFolder("Assets/Game/Data", "Debug");
                settings = ScriptableObject.CreateInstance<ColliderViewSo>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            SerializedObject so = new SerializedObject(view.GetComponent<ColliderView>());
            so.FindProperty("_settings").objectReferenceValue = settings;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            GameLog.Log("Collider view ready at Gameplay/ColliderView (tick Show).", "Debug");
        }
    }
}
