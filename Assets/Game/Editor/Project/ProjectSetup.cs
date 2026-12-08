using System.Collections.Generic;
using Game.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor.Project
{
   
    public static class ProjectSetup
    {
        private const string LogGroup = "Project";
        private const float SmallPropCull = 0.012f, CameraFar = 1500f;
        private static readonly string[] SmallPropGroups = { "Props/Fields", "Props/Streets/Kerbs", "Props/Wear/Dressing", "WorldEdge/Edges", "Water/RiverLife/StreamRocks", "Lighting/Lamps" };
        private static readonly string[] StaticRoots = { "Buildings", "Props", "WorldEdge/Edges", "Terrain" };
        private static readonly string[] OccluderRoots = { "Buildings" };

        [MenuItem("Tools/Thornwatch/Project/Apply PC Settings (L14)")]
        public static void ApplySettings()
        {
            UniversalRenderPipelineAsset rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            rp.shadowDistance = 93f;
            rp.shadowCascadeCount = 4;
            rp.msaaSampleCount = 2;
            rp.supportsHDR = true;
            rp.renderScale = 1f;
            rp.supportsCameraDepthTexture = true;
            SerializedObject so = new SerializedObject(rp);
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false; // lamps are baked
            SerializedProperty apv = so.FindProperty("m_ProbeVolumeMemoryBudget"), apvBlend = so.FindProperty("m_ProbeVolumeBlendingMemoryBudget");
            apv.enumValueIndex = System.Array.IndexOf(apv.enumNames, "MemoryBudgetHigh"); // the whole valley's probes fit (day and night)
            apvBlend.enumValueIndex = System.Array.IndexOf(apvBlend.enumNames, "MemoryBudgetHigh");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);

            QualitySettings.lodBias = 1.6f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.vSyncCount = 1;
            QualitySettings.skinWeights = SkinWeights.FourBones;
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.billboardsFaceCameraPosition = true;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.graphicsJobs = true;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, true);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, true);
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;

            Time.fixedDeltaTime = 0.02f;
            Physics.autoSyncTransforms = false;
            Physics.defaultContactOffset = 0.01f;

            foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.farClipPlane = CameraFar;
            foreach (Unity.Cinemachine.CinemachineCamera c in Object.FindObjectsByType<Unity.Cinemachine.CinemachineCamera>(FindObjectsSortMode.None))
            {
                Unity.Cinemachine.LensSettings lens = c.Lens;
                lens.FarClipPlane = CameraFar;
                c.Lens = lens;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            GameLog.Log("PC settings applied: URP shadows 93 m x4 cascades 2048, MSAA 2x, HDR, LOD bias 1.6, aniso on, vSync, linear, graphics jobs; camera far " + CameraFar + " m.", LogGroup);
        }

        [MenuItem("Tools/Thornwatch/Project/Performance Pass (L9)")]
        public static void PerformancePass()
        {
            string before = Report();
            int lods = 0, statics = 0;
            foreach (string path in SmallPropGroups)
            {
                GameObject root = GameObject.Find(path);
                if (root == null) continue;
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || t.GetComponent<LODGroup>() != null) continue;
                    Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0 || t.GetComponentInChildren<ParticleSystem>() != null) continue;
                    LODGroup group = t.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(SmallPropCull, renderers) });
                    group.RecalculateBounds();
                    lods++;
                }
            }

            foreach (string path in StaticRoots)
            {
                GameObject root = GameObject.Find(path);
                if (root == null) continue;
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                    statics++;
                }
            }

            foreach (string path in OccluderRoots)
            {
                foreach (MeshRenderer r in GameObject.Find(path).GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.bounds.size.y < 3f) continue; // only real walls and buildings hide things
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.OccluderStatic);
                }
            }

            GameObject terrain = Terrain.activeTerrain.gameObject;
            GameObjectUtility.SetStaticEditorFlags(terrain, GameObjectUtility.GetStaticEditorFlags(terrain) | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            StaticOcclusionCulling.smallestOccluder = 4.5f;
            StaticOcclusionCulling.smallestHole = 0.35f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            GameLog.Log("Performance pass: " + lods + " small props cull below " + (SmallPropCull * 100f).ToString("0.0") + "% screen height; " + statics + " renderers static-batched; occlusion culling baked.\nBefore: " + before + "\nAfter: " + Report(), LogGroup);
        }

        /// <summary>Counts what the scene asks the GPU for: renderers, triangles, materials, lights.</summary>
        public static string Report()
        {
            long tris = 0;
            int renderers = 0, culled = 0;
            HashSet<Material> materials = new HashSet<Material>();
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || !r.enabled) continue;
                renderers++;
                tris += f.sharedMesh.triangles.Length / 3;
                foreach (Material m in r.sharedMaterials) if (m != null) materials.Add(m);
                if (r.GetComponentInParent<LODGroup>() != null) culled++;
            }

            int lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
            TerrainData t = Terrain.activeTerrain.terrainData;
            return renderers + " mesh renderers (" + culled + " with distance cull), " + (tris / 1000) + "k triangles, " + materials.Count + " materials, " + lights + " lights, " + t.treeInstanceCount + " terrain trees";
        }
    }
}
