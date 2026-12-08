using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.LightingSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor.Layout
{
    
    public static class ApvBaker
    {
        private const string LogGroup = "Bake";
        public const string Day = "Day", Night = "Night";
        private const string BakingSetPath = "Assets/Game/Data/Lighting/ThornwatchBakingSet.asset";
        private static readonly string[] StaticRoots = { "Terrain", "Buildings", "Props", "WorldEdge/Edges", "Water" };

        private static ProbeVolumeBakingSet _set;
        private static DayNightSo _settings;
        private static string _baking;

        [MenuItem("Tools/Thornwatch/Lighting/Bake Day And Night (APV)")]
        public static void Bake()
        {
            EnableApv();
            Setup();
            BakeScenario(Day);
        }

        /// <summary>URP asset: probe volumes on, with lighting scenarios and blending.</summary>
        private static void EnableApv()
        {
            UniversalRenderPipelineAsset rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            SerializedObject so = new SerializedObject(rp);
            so.FindProperty("m_LightProbeSystem").intValue = 1; // Adaptive Probe Volumes
            so.FindProperty("m_SupportProbeVolumeScenarios").boolValue = true;
            so.FindProperty("m_SupportProbeVolumeScenarioBlending").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
        }

        private static void Setup()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            Transform lighting = GameObject.Find("Lighting").transform;
            Transform volumeT = lighting.Find("Adaptive Probe Volume");
            if (volumeT == null)
            {
                volumeT = new GameObject("Adaptive Probe Volume").transform;
                volumeT.SetParent(lighting, false);
                volumeT.gameObject.AddComponent<ProbeVolume>();
            }

            ProbeVolume volume = volumeT.GetComponent<ProbeVolume>();
            volume.mode = ProbeVolume.Mode.Global;

            _set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(BakingSetPath);
            if (_set == null)
            {
                _set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();
                AssetDatabase.CreateAsset(_set, BakingSetPath);
            }

            Call(_set, "TryAddScene", AssetDatabase.AssetPathToGUID(scene.path));
            Call(_set, "TryAddScenario", Day);
            Call(_set, "TryAddScenario", Night);
            EditorUtility.SetDirty(_set);

            if (!Lightmapping.TryGetLightingSettings(out LightingSettings lighting2) || lighting2 == null) // the getter throws when unset
            {
                lighting2 = new LightingSettings { name = "ThornwatchLighting" };
                AssetDatabase.CreateAsset(lighting2, "Assets/Game/Data/Lighting/ThornwatchLighting.lighting");
                Lightmapping.lightingSettings = lighting2;
            }

            lighting2.bakedGI = true;
            lighting2.realtimeGI = false;
            lighting2.mixedBakeMode = MixedLightingMode.IndirectOnly;
            lighting2.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            lighting2.autoGenerate = false;

            // Static, GI-contributing geometry that takes its GI from the probes (no lightmaps to swap).
            int flagged = 0;
            foreach (string path in StaticRoots)
            {
                GameObject root = GameObject.Find(path);
                if (root == null) continue;
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ContributeGI);
                    r.receiveGI = ReceiveGI.LightProbes;
                    flagged++;
                }
            }

            GameObject terrain = Terrain.activeTerrain.gameObject;
            GameObjectUtility.SetStaticEditorFlags(terrain, GameObjectUtility.GetStaticEditorFlags(terrain) | StaticEditorFlags.ContributeGI);

            lighting.Find("Sun").GetComponent<Light>().lightmapBakeType = LightmapBakeType.Mixed;
            foreach (Light l in lighting.Find("Lamps").GetComponentsInChildren<Light>(true)) l.lightmapBakeType = LightmapBakeType.Baked;
            _settings = AssetDatabase.LoadAssetAtPath<DayNightSo>("Assets/Game/Data/Lighting/DayNight.asset");
            EditorSceneManager.MarkSceneDirty(scene);
            GameLog.Log("APV set up: " + flagged + " static renderers contribute GI; baking set " + BakingSetPath, LogGroup);
        }

        private static void BakeScenario(string scenario)
        {
            _baking = scenario;
            Mood(scenario == Night);
            ProbeReferenceVolume.instance.lightingScenario = scenario;
            Call(_set, "SetActiveScenario", scenario, true);
            GameLog.Log("Baking APV scenario " + scenario + "…", LogGroup);
            AdaptiveProbeVolumes.BakeAsync();
            EditorApplication.update += Wait;
        }

        private static void Wait()
        {
            if (AdaptiveProbeVolumes.isRunning || Lightmapping.isRunning) return;
            EditorApplication.update -= Wait;
            GameLog.Log("Baked APV scenario " + _baking, LogGroup);
            if (_baking == Day)
            {
                BakeScenario(Night);
                return;
            }

            Mood(false);
            ProbeReferenceVolume.instance.lightingScenario = Day;
            Call(_set, "SetActiveScenario", Day, true);
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GameLog.Log("Day and night lighting baked; scene saved.", LogGroup);
        }

        /// <summary>Puts the scene into one mood for baking: sun/moon, ambient, sky, and the lamps on at night.</summary>
        private static void Mood(bool night)
        {
            DayNightSo.Preset p = night ? _settings.Night : _settings.Day;
            Light sun = GameObject.Find("Lighting/Sun").GetComponent<Light>();
            sun.transform.rotation = Quaternion.Euler(p.SunEuler);
            sun.color = p.SunColor;
            sun.intensity = p.SunIntensity;
            RenderSettings.ambientMode = AmbientMode.Skybox; // the bake reads the sky; at runtime the trilight takes over
            Material sky = RenderSettings.skybox;
            sky.SetColor("_SkyTint", p.SkyTint);
            sky.SetColor("_GroundColor", p.SkyGround);
            sky.SetFloat("_Exposure", p.SkyExposure);
            sky.SetFloat("_AtmosphereThickness", p.AtmosphereThickness);
            foreach (Light l in GameObject.Find("Lighting/Lamps").GetComponentsInChildren<Light>(true))
            {
                l.enabled = night;
            }
        }

        private static void Call(object target, string method, params object[] args)
        {
            foreach (System.Reflection.MethodInfo m in target.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
            {
                System.Reflection.ParameterInfo[] ps = m.GetParameters();
                if (m.Name != method || ps.Length != args.Length) continue;
                bool fits = true;
                for (int i = 0; i < ps.Length; i++) fits &= args[i] == null || ps[i].ParameterType.IsInstanceOfType(args[i]);
                if (!fits) continue;
                m.Invoke(target, args);
                return;
            }

            GameLog.Warning("Baking set has no " + method + "(" + args.Length + ")", LogGroup);
        }
    }
}
