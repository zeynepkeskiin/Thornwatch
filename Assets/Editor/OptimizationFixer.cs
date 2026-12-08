using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class OptimizationFixer
{
    [MenuItem("Tools/Thornwatch/Enable GPU Instancing")]
    public static void EnableGPUInstancing()
    {
        HashSet<Material> materials = new HashSet<Material>();

        foreach (Renderer renderer in
            Object.FindObjectsByType<Renderer>(
                FindObjectsSortMode.None))
        {
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat != null)
                    materials.Add(mat);
            }
        }

        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            foreach (TreePrototype tree in
                terrain.terrainData.treePrototypes)
            {
                if (tree.prefab == null)
                    continue;

                foreach (Renderer renderer in
                    tree.prefab.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material mat in renderer.sharedMaterials)
                    {
                        if (mat != null)
                            materials.Add(mat);
                    }
                }
            }
        }

        int updated = 0;

        foreach (Material mat in materials)
        {
            if (!mat.name.StartsWith("PolygonNature"))
                continue;

            if (mat.enableInstancing)
                continue;

            if (!AssetDatabase.Contains(mat))
                continue;

            Undo.RecordObject(mat, "Enable GPU Instancing");

            mat.enableInstancing = true;

            EditorUtility.SetDirty(mat);

            updated++;

            Debug.Log("GPU Instancing ENABLED: " + mat.name, mat);
        }

        AssetDatabase.SaveAssets();

        Debug.Log("OPTIMIZATION COMPLETED. Updated materials: " + updated);
    }
}