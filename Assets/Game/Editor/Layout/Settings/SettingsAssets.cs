using UnityEditor;
using UnityEngine;

namespace Game.Editor.Layout.Settings
{
    /// <summary>Loads a builder's settings asset from Game/Data/Builders, creating it with the defaults once.</summary>
    public static class SettingsAssets
    {
        public const string Folder = "Assets/Game/Data/Builders";

        public static T Load<T>(string name) where T : ScriptableObject
        {
            string path = Folder + "/" + name + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Data", "Builders");
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
