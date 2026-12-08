using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.LightingSystem;
using Game.Runtime.TownSystem;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Editor.Layout
{
  
    public static class LightingBuilder
    {
        private static Game.Editor.Layout.Settings.LightingBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/LightingBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.LightingBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.LightingBuilderSettings>("LightingBuilder");

        private const string LogGroup = "Lighting";
        private const string DataFolder = "Assets/Game/Data/Lighting";
        private const string Fk = "Assets/PolygonFantasyKingdom/Prefabs/";

        private static readonly Color LampColour = new Color(1f, 0.71f, 0.42f), TorchColour = new Color(1f, 0.58f, 0.29f), WindowColour = new Color(1f, 0.69f, 0.4f);

        private static Transform _lamps;
        private static List<Vector2> _placed;
        private static List<List<Vector2>> _roads;
        private static List<float> _roadHalf;
        private static System.Random _random;
        private static Material _flame;
        private static List<Vector2> _square;

        [MenuItem("Tools/Thornwatch/Layout/R9 Lighting And Lamps")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/Game/Data", "Lighting");
            DayNightSo settings = Settings();
            VolumeProfile day = Profile("DayProfile", true), night = Profile("NightProfile", false);
            Material sky = Sky();

            Transform lighting = GameObject.Find("Lighting").transform;
            lighting.Find("Global Volume").GetComponent<Volume>().sharedProfile = day;
            Transform nightVolumeT = lighting.Find("Night Volume");
            if (nightVolumeT == null)
            {
                nightVolumeT = new GameObject("Night Volume").transform;
                nightVolumeT.SetParent(lighting, false);
                nightVolumeT.gameObject.AddComponent<Volume>();
            }

            Volume nightVolume = nightVolumeT.GetComponent<Volume>();
            nightVolume.isGlobal = true;
            nightVolume.priority = 10f;
            nightVolume.weight = 0f;
            nightVolume.sharedProfile = night;

            Transform old = lighting.Find("Lamps");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            _lamps = new GameObject("Lamps").transform;
            _lamps.SetParent(lighting, false);
            _placed = new List<Vector2>();
            _random = new System.Random(3307);
            _flame = FlameMaterial();
            _roads = new List<List<Vector2>>();
            _roadHalf = new List<float>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                _roads.Add(LayoutBuilder.Sample(layout, 2f));
                _roadHalf.Add(layout.Width * 0.5f);
            }

            _square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), 1f);
            Physics.SyncTransforms();
            int lamps = StreetLamps() + SquareLamps();
            int torches = GateTorches();
            int windows = WindowLights();
            int outer = RoadTorches() + HutFires() + ForestCamps();
            int chimneys = Chimneys();
            List<Material> glass = WindowGlass();

            Light sun = lighting.Find("Sun").GetComponent<Light>();
            sun.shadows = LightShadows.Soft;
            DayNightController controller = lighting.GetComponent<DayNightController>();
            if (controller == null) controller = lighting.gameObject.AddComponent<DayNightController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("_settings").objectReferenceValue = settings;
            so.FindProperty("_sun").objectReferenceValue = sun;
            so.FindProperty("_nightVolume").objectReferenceValue = nightVolume;
            so.FindProperty("_lamps").objectReferenceValue = _lamps;
            so.FindProperty("_skyTemplate").objectReferenceValue = sky;
            SerializedProperty glassList = so.FindProperty("_windowGlass");
            glassList.arraySize = glass.Count;
            for (int i = 0; i < glass.Count; i++) glassList.GetArrayElementAtIndex(i).objectReferenceValue = glass[i];
            so.FindProperty("_clouds").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(BoundaryBuilder.CloudMaterialPath);
            SerializedProperty horizon = so.FindProperty("_horizon");
            horizon.arraySize = 3;
            for (int i = 0; i < 3; i++) horizon.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/Mountains_Ring" + (i + 1) + ".mat");
            so.ApplyModifiedPropertiesWithoutUndo();

            TownSceneManager manager = Object.FindAnyObjectByType<TownSceneManager>();
            SerializedObject mso = new SerializedObject(manager);
            mso.FindProperty("_dayNight").objectReferenceValue = controller;
            mso.ApplyModifiedPropertiesWithoutUndo();

            Button(controller);
            EditorStill(settings, sky);
            Ssao();

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GameLog.Log("Lighting: " + lamps + " street lamps, " + torches + " torches and braziers, " + windows + " window lights, " + outer + " road torches and camp fires, " + chimneys + " smoking chimneys, " + glass.Count + " glowing glass materials; day/night wired; scene saved.", LogGroup);
        }

        // ---------------------------------------------------------------- assets (created once)

        private static DayNightSo Settings()
        {
            string path = DataFolder + "/DayNight.asset";
            DayNightSo so = AssetDatabase.LoadAssetAtPath<DayNightSo>(path);
            if (so != null)
            {
                if (so.Day.CloudLit.a == 0f) CloudDefaults(new SerializedObject(so)); // asset made before the cloud colours existed
                return so;
            }

            so = ScriptableObject.CreateInstance<DayNightSo>();
            AssetDatabase.CreateAsset(so, path);
            SerializedObject s = new SerializedObject(so);
            Preset(s.FindProperty("_day"), new Vector3(47.3f, 331.4f, 0f), new Color(1f, 0.95f, 0.86f), 1.35f, 0.82f,
                new Color(0.55f, 0.63f, 0.72f), new Color(0.46f, 0.47f, 0.43f), new Color(0.24f, 0.22f, 0.19f),
                new Color(0.71f, 0.78f, 0.85f), 147f, 690f, new Color(0.5f, 0.55f, 0.62f), new Color(0.37f, 0.35f, 0.33f), 1.12f, 0.93f, 0.04f, 0f, 0f);
            Preset(s.FindProperty("_night"), new Vector3(36.8f, 141.7f, 0f), new Color(0.56f, 0.66f, 0.96f), 0.45f, 0.55f,
                new Color(0.17f, 0.21f, 0.33f), new Color(0.12f, 0.14f, 0.2f), new Color(0.07f, 0.07f, 0.09f),
                new Color(0.08f, 0.1f, 0.16f), 83f, 510f, new Color(0.08f, 0.1f, 0.2f), new Color(0.03f, 0.03f, 0.04f), 0.24f, 0.62f, 1f, 1f, 1f);
            s.FindProperty("_transitionSeconds").floatValue = 4.3f;
            CloudDefaults(s);
            s.ApplyModifiedPropertiesWithoutUndo();
            return so;
        }

        private static void CloudDefaults(SerializedObject s)
        {
            s.FindProperty("_day").FindPropertyRelative("CloudLit").colorValue = new Color(1f, 0.99f, 0.97f);
            s.FindProperty("_day").FindPropertyRelative("CloudShade").colorValue = new Color(0.63f, 0.68f, 0.76f);
            s.FindProperty("_night").FindPropertyRelative("CloudLit").colorValue = new Color(0.2f, 0.23f, 0.31f);
            s.FindProperty("_night").FindPropertyRelative("CloudShade").colorValue = new Color(0.08f, 0.09f, 0.13f);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(s.targetObject);
        }

        private static void Preset(SerializedProperty p, Vector3 sun, Color sunColour, float sunIntensity, float shadow, Color sky, Color equator, Color ground,
            Color fog, float fogStart, float fogEnd, Color skyTint, Color skyGround, float exposure, float atmosphere, float horizonToFog, float lamp, float nightWeight)
        {
            p.FindPropertyRelative("SunEuler").vector3Value = sun;
            p.FindPropertyRelative("SunColor").colorValue = sunColour;
            p.FindPropertyRelative("SunIntensity").floatValue = sunIntensity;
            p.FindPropertyRelative("ShadowStrength").floatValue = shadow;
            p.FindPropertyRelative("AmbientSky").colorValue = sky;
            p.FindPropertyRelative("AmbientEquator").colorValue = equator;
            p.FindPropertyRelative("AmbientGround").colorValue = ground;
            p.FindPropertyRelative("FogColor").colorValue = fog;
            p.FindPropertyRelative("FogStart").floatValue = fogStart;
            p.FindPropertyRelative("FogEnd").floatValue = fogEnd;
            p.FindPropertyRelative("SkyTint").colorValue = skyTint;
            p.FindPropertyRelative("SkyGround").colorValue = skyGround;
            p.FindPropertyRelative("SkyExposure").floatValue = exposure;
            p.FindPropertyRelative("AtmosphereThickness").floatValue = atmosphere;
            p.FindPropertyRelative("HorizonToFog").floatValue = horizonToFog;
            p.FindPropertyRelative("LampLevel").floatValue = lamp;
            p.FindPropertyRelative("NightVolumeWeight").floatValue = nightWeight;
        }

        /// <summary>L11: a gentle stylised grade for day; the night profile cools, darkens and lets lamps bloom.</summary>
        private static VolumeProfile Profile(string name, bool isDay)
        {
            string path = DataFolder + "/" + name + ".asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            if (isDay)
            {
                Tonemapping tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.05f);
                bloom.intensity.Override(0.32f);
                bloom.scatter.Override(0.64f);
                ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
                colour.postExposure.Override(0.14f);
                colour.contrast.Override(9f);
                colour.saturation.Override(7f);
                WhiteBalance balance = profile.Add<WhiteBalance>(true);
                balance.temperature.Override(5.3f);
                Vignette vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.18f);
                vignette.smoothness.Override(0.42f);
            }
            else
            {
                ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
                colour.postExposure.Override(-0.1f);
                colour.saturation.Override(-17f);
                colour.colorFilter.Override(new Color(0.8f, 0.87f, 1f));
                WhiteBalance balance = profile.Add<WhiteBalance>(true);
                balance.temperature.Override(-14f);
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(0.82f);
                bloom.intensity.Override(0.9f);
                Vignette vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.31f);
            }

            foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static Material Sky()
        {
            string path = DataFolder + "/Sky_Procedural.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Skybox/Procedural"));
            m.SetFloat("_SunSize", 0.037f);
            m.SetFloat("_SunSizeConvergence", 6.3f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material FlameMaterial()
        {
            string path = "Assets/Game/Art/Materials/Flame_URP.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            AssetDatabase.CopyAsset("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat", path);
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            m.SetColor("_BaseColor", new Color(1f, 0.56f, 0.21f, 1f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- lamps

        private static int StreetLamps()
        {
            int count = 0;
            List<Vector2> boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), 2f);
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet) continue;
                List<Vector2> line = LayoutBuilder.Sample(layout, 1f);
                float side = 1f;
                for (int i = 9; i < line.Count - 1; i += Mathf.RoundToInt(S.LampStepMin + (float)_random.NextDouble() * (S.LampStepMax - S.LampStepMin)))
                {
                    Vector2 dir = (line[Mathf.Min(i + 1, line.Count - 1)] - line[i - 1]).normalized;
                    Vector2 normal = new Vector2(-dir.y, dir.x) * side;
                    side = -side;
                    Vector2 p = line[i] + normal * (layout.Width * 0.5f + S.LampFromKerb);
                    if (LayoutBuilder.SignedDistance(boundary, p) > -2f || !Free(p, 0.45f)) continue;
                    Lamp("Lamp_" + layout.name.Replace("Road_", "") + "_" + i, Fk + "Props/SM_Prop_Street_Lamp_01", p, Yaw(normal), new Vector3(0f, 2.3f, -0.55f));
                    count++;
                }
            }

            return count;
        }

        private static int SquareLamps()
        {
            int count = 0;
            List<Vector2> square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), 1f);
            Vector2 centre = Vector2.zero;
            foreach (Vector2 v in square) centre += v;
            centre /= square.Count;
            for (int i = 0; i < square.Count; i += Mathf.RoundToInt(S.SquareLampStep))
            {
                Vector2 p = square[i] - (centre - square[i]).normalized * S.SquareLampInset; 
                if (!Free(p, 0.5f)) continue;
                Lamp("Lamp_Square_" + i, Fk + "Props/SM_Prop_Street_Lamp_02", p, Yaw(centre - p) + 90f, Vector3.up * 2.3f);
                count++;
            }

            return count;
        }

        private static int GateTorches()
        {
            int count = 0;
            foreach (string name in new[] { "Gate_West", "Gate_South", "Gate_East" })
            {
                Transform gate = GameObject.Find(name).transform;
                foreach (float x in new[] { -3.75f, 3.75f })
                {
                    foreach (float z in new[] { -1.62f, 1.62f })
                    {
                        Vector3 at = gate.TransformPoint(new Vector3(x, 3.2f, z));
                        Quaternion facing = gate.rotation * Quaternion.Euler(0f, z > 0f ? 0f : 180f, 0f);
                        GameObject torch = Instantiate(Fk + "Props/SM_Prop_Torch_01", at, facing, name + "_Torch");
                        Light(torch.transform, new Vector3(0f, 0.55f, 0.25f), TorchColour, S.TorchIntensity, S.TorchRange);
                        Flame(torch.transform, new Vector3(0f, 0.5f, 0.2f), "FX_Fire_01", 0.3f);
                        count++;
                    }
                }

                // A brazier just inside, beside the road.
                Vector2 g = new Vector2(gate.position.x, gate.position.z);
                Vector2 inward = -g.normalized;
                Vector2 right = new Vector2(-inward.y, inward.x);
                for (float s = 5.8f; s < 9.5f; s += 1.1f)
                {
                    Vector2 p = g + inward * 5.4f + right * s;
                    if (!Free(p, 0.5f)) continue;
                    GameObject brazier = Instantiate(Fk + "Props/BattleGround/SM_Prop_Camp_Brazier_01", Ground3(p), Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f), name + "_Brazier");
                    Light(brazier.transform, new Vector3(0f, 0.9f, 0f), TorchColour, S.BrazierIntensity, S.BrazierRange);
                    Flame(brazier.transform, new Vector3(0f, 0.55f, 0f), "FX_Fire_01", 0.55f);
                    count++;
                    break;
                }
            }

            return count;
        }

        /// <summary>A warm light just outside each building's street-facing side: lamplight from the windows.</summary>
        private static int WindowLights()
        {
            int count = 0;
            foreach (BlockoutVolume v in GameObject.Find("Buildings").GetComponentsInChildren<BlockoutVolume>())
            {
                if (v.Category != BlockoutCategory.House && v.Category != BlockoutCategory.Service && v.Category != BlockoutCategory.Civic && v.Category != BlockoutCategory.Military) continue;
                if (v.transform.parent.GetComponentInParent<BlockoutVolume>() != null || v.transform.parent.name == "Walls_Gates" || v.name.EndsWith("_Burnt")) continue;
                Transform t = v.transform;
                Vector2 c = new Vector2(t.position.x, t.position.z);
                Vector2 road = NearestRoad(c);
                Vector3 toRoad = t.InverseTransformDirection(new Vector3(road.x - c.x, 0f, road.y - c.y));
                Vector3 face = Mathf.Abs(toRoad.x) / Mathf.Max(v.Size.x, 0.1f) > Mathf.Abs(toRoad.z) / Mathf.Max(v.Size.z, 0.1f)
                    ? new Vector3(Mathf.Sign(toRoad.x) * (v.Size.x * 0.5f + S.WindowOut), 0f, 0f)
                    : new Vector3(0f, 0f, Mathf.Sign(toRoad.z) * (v.Size.z * 0.5f + S.WindowOut));
                Vector3 at = t.TransformPoint(face) + Vector3.up * Mathf.Min(S.WindowHeight, v.Size.y * 0.45f);
                GameObject holder = new GameObject("Window_" + v.name);
                holder.transform.SetParent(_lamps, false);
                holder.transform.position = at;
                Light(holder.transform, Vector3.zero, WindowColour, S.WindowIntensity, S.WindowRange);
                count++;
            }

            return count;
        }


        private static int RoadTorches()
        {
            int count = 0;
            List<Vector2> boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), 2f);
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                List<Vector2> line = LayoutBuilder.Sample(layout, 1f);
                float side = _random.NextDouble() < 0.5 ? -1f : 1f;
                for (int i = 6; i < line.Count - 1; i += Mathf.RoundToInt(S.RoadTorchStepMin + (float)_random.NextDouble() * (S.RoadTorchStepMax - S.RoadTorchStepMin)))
                {
                    if (LayoutBuilder.SignedDistance(boundary, line[i]) < 9f || line[i].magnitude > S.RoadTorchReach) continue;
                    Vector2 dir = (line[Mathf.Min(i + 1, line.Count - 1)] - line[i - 1]).normalized;
                    Vector2 p = line[i] + new Vector2(-dir.y, dir.x) * side * (layout.Width * 0.5f + 0.8f);
                    side = -side;
                    if (!Free(p, 0.35f)) continue;
                    GameObject torch = Instantiate("Assets/PolygonNature/Prefabs/Props/SM_Prop_TorchStick_01", Ground3(p), Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f), "RoadTorch_" + layout.name.Replace("Road_", "") + "_" + i);
                    Light(torch.transform, new Vector3(0f, 1.95f, 0f), TorchColour, S.TorchIntensity * 0.85f, S.TorchRange);
                    Flame(torch.transform, new Vector3(0f, 1.8f, 0f), "FX_Fire_01", 0.28f);
                    _placed.Add(p);
                    count++;
                }
            }

            return count;
        }

        /// <summary>A fire pit or brazier before each outskirts hut and farmhouse, on its road side.</summary>
        private static int HutFires()
        {
            int count = 0;
            foreach (BlockoutVolume v in GameObject.Find("Buildings").GetComponentsInChildren<BlockoutVolume>())
            {
                if (!(v.name.StartsWith("Hut_") || v.name.StartsWith("Farm_")) || v.name.Contains("Haystack") || v.name.Contains("LogPile") || v.name.Contains("Jetty") || v.name.Contains("Kiln")) continue;
                Vector2 c = new Vector2(v.transform.position.x, v.transform.position.z);
                Vector2 toRoad = (NearestRoad(c) - c).normalized;
                Vector2 p = c + toRoad * (Mathf.Max(v.Size.x, v.Size.z) * 0.5f + S.HutFireOut);
                if (!Free(p, 0.6f)) continue;
                bool farm = v.name.StartsWith("Farm_");
                ClearDetails(p, 1.6f);
                GameObject fire = Instantiate(farm ? Fk + "Props/BattleGround/SM_Prop_Camp_Brazier_01" : Fk + "Props/SM_Prop_FirePit_01", Ground3(p), Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f), "Fire_" + v.name);
                Light(fire.transform, new Vector3(0f, 0.9f, 0f), TorchColour, S.BrazierIntensity, S.BrazierRange);
                Flame(fire.transform, new Vector3(0f, farm ? 0.55f : 0.2f, 0f), "FX_Fire_01", farm ? 0.55f : 0.8f);
                _placed.Add(p);
                count++;
            }

            return count;
        }

        /// <summary>A few hunters' camp fires in forest clearings round the valley: a glow seen through the trees.</summary>
        private static int ForestCamps()
        {
            Terrain terrain = Terrain.activeTerrain;
            TerrainData data = terrain.terrainData;
            List<Vector2> trees = new List<Vector2>();
            foreach (TreeInstance t in data.treeInstances)
            {
                Vector3 w = Vector3.Scale(t.position, data.size) + terrain.transform.position;
                trees.Add(new Vector2(w.x, w.z));
            }

            int count = 0;
            for (int tries = 0; tries < 600 && count < S.ForestCampCount; tries++)
            {
                float angle = (float)_random.NextDouble() * Mathf.PI * 2f, radius = S.ForestCampRingMin + (float)_random.NextDouble() * (S.ForestCampRingMax - S.ForestCampRingMin);
                Vector2 p = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                int near = 0;
                bool clear = true;
                foreach (Vector2 t in trees)
                {
                    float d = Vector2.Distance(t, p);
                    if (d < S.ForestCampClear) { clear = false; break; }
                    if (d < 14f) near++;
                }

                if (!clear || near < 5 || !Free(p, 0.8f)) continue; // a clearing inside the forest, not open ground
                GameObject camp = Instantiate(Fk + "Props/BattleGround/SM_Prop_Camp_Firepit_01", Ground3(p), Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f), "ForestCamp_" + (count + 1));
                ClearDetails(p, 3.1f); // a trodden ring round the fire, so ferns do not grow through it
                Light(camp.transform, new Vector3(0f, 0.8f, 0f), TorchColour, S.BrazierIntensity * 1.15f, S.BrazierRange * 1.2f);
                Flame(camp.transform, new Vector3(0f, 0.25f, 0f), "FX_Fire_01", 0.85f);
                _placed.Add(p);
                count++;
            }

            return count;
        }



        private const float ChimneyTopBand = 0.35f, ChimneyMaxSpan = 1.7f;

        /// <summary>Light smoke from every chimney at night. FK house presets are single meshes, so the chimney is
        /// found as the model's highest point when that top is narrow (a roof ridge would be long).</summary>
        private static int Chimneys()
        {
            Material smoke = SmokeMaterial();
            int count = 0;
            foreach (BlockoutVolume v in GameObject.Find("Buildings").GetComponentsInChildren<BlockoutVolume>())
            {
                Transform model = v.transform.GetChild(0).Find("SyntyModel");
                if (model == null || v.name.EndsWith("_Burnt")) continue;
                MeshFilter mf = model.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue; // the editor can read vertices of any mesh
                Vector3[] verts = mf.sharedMesh.vertices;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                float top = float.MinValue;
                foreach (Vector3 vtx in verts) top = Mathf.Max(top, m.MultiplyPoint3x4(vtx).y);
                Bounds tip = new Bounds();
                bool init = false;
                foreach (Vector3 vtx in verts)
                {
                    Vector3 w = m.MultiplyPoint3x4(vtx);
                    if (w.y < top - ChimneyTopBand) continue;
                    if (!init) { tip = new Bounds(w, Vector3.zero); init = true; } else tip.Encapsulate(w);
                }

                if (Mathf.Max(tip.size.x, tip.size.z) > ChimneyMaxSpan) continue; // a ridge, not a chimney
                GameObject fx = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fk + "FX_Prefabs/FX_Smoke_Chimney_01.prefab"), _lamps);
                fx.name = "Smoke_" + v.name;
                fx.transform.position = new Vector3(tip.center.x, top + 0.15f, tip.center.z);
                foreach (ParticleSystemRenderer r in fx.GetComponentsInChildren<ParticleSystemRenderer>()) r.sharedMaterial = smoke;
                foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
                {
                    ParticleSystem.MainModule main = ps.main;
                    main.startColor = new Color(0.62f, 0.62f, 0.64f, 0.6f); // a light grey wisp, not a fire
                    main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.3f); // a short wisp over the pot
                }

                count++;
            }

            return count;
        }

        private static Material SmokeMaterial()
        {
            string path = "Assets/Game/Art/Materials/ChimneySmoke_URP.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            AssetDatabase.CopyAsset("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat", path);
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            m.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.82f, 0.85f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The URP glass materials of the buildings' window meshes; the controller warms them at night.</summary>
        private static List<Material> WindowGlass()
        {
            HashSet<Material> set = new HashSet<Material>();
            foreach (MeshRenderer r in GameObject.Find("Buildings").GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.name.Contains("Glass")) continue;
                foreach (Material mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    mat.SetColor("_EmissionColor", Color.black);
                    EditorUtility.SetDirty(mat);
                    set.Add(mat);
                }
            }

            return new List<Material>(set);
        }

        private static void Lamp(string name, string prefab, Vector2 p, float yaw, Vector3 lightLocal)
        {
            GameObject lamp = Instantiate(prefab, Ground3(p), Quaternion.Euler(0f, yaw, 0f), name);
            lamp.transform.localScale = Vector3.one * S.LampScale; 
            BoxCollider post = lamp.AddComponent<BoxCollider>(); // the post is solid; the arm and lantern are above heads
            post.center = new Vector3(0f, 1.2f, 0f);
            post.size = new Vector3(0.3f, 2.4f, 0.3f);
            Light(lamp.transform, lightLocal, LampColour, S.LampIntensity, S.LampRange);
            Flame(lamp.transform, lightLocal, "FX_CandleFlame_Single", 1.6f);
            _placed.Add(p);
        }

        /// <summary>Removes grass, ferns and weeds within the radius (the scatter runs before the lights).</summary>
        private static void ClearDetails(Vector2 p, float radius)
        {
            Terrain terrain = Terrain.activeTerrain;
            TerrainData data = terrain.terrainData;
            int res = data.detailResolution;
            float cell = data.size.x / res;
            int cx = Mathf.RoundToInt((p.x - terrain.transform.position.x) / cell), cz = Mathf.RoundToInt((p.y - terrain.transform.position.z) / cell);
            int r = Mathf.CeilToInt(radius / cell);
            int x0 = Mathf.Max(0, cx - r), z0 = Mathf.Max(0, cz - r), w = Mathf.Min(res - x0, r * 2 + 1), h = Mathf.Min(res - z0, r * 2 + 1);
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                int[,] map = data.GetDetailLayer(x0, z0, w, h, layer);
                for (int z = 0; z < h; z++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (new Vector2(x0 + x - cx, z0 + z - cz).magnitude * cell < radius) map[z, x] = 0;
                    }
                }

                data.SetDetailLayer(x0, z0, layer, map);
            }

            EditorUtility.SetDirty(data);
        }

        private static GameObject Instantiate(string prefabPath, Vector3 at, Quaternion rotation, string name)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath + ".prefab"), _lamps);
            instance.name = name;
            instance.transform.SetPositionAndRotation(at, rotation);
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            ModelSwap.Remap(instance);
            return instance;
        }

        private static void Light(Transform parent, Vector3 local, Color colour, float intensity, float range)
        {
            GameObject go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Baked; // mixed lighting: lamps live in the night APV scenario
        }

        private static void Flame(Transform parent, Vector3 local, string fx, float scale)
        {
            GameObject flame = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fk + "FX_Prefabs/" + fx + ".prefab"), parent);
            flame.transform.localPosition = local;
            flame.transform.localScale = Vector3.one * scale;
            foreach (ParticleSystemRenderer r in flame.GetComponentsInChildren<ParticleSystemRenderer>()) r.sharedMaterial = _flame;
        }

        // ---------------------------------------------------------------- UI and the editor still

        /// <summary>A small day/night button in the top-right corner of the HUD (needs a free cursor: Esc).</summary>
        private static void Button(DayNightController controller)
        {
            Transform hud = GameObject.Find("Gameplay/Hud").transform;
            Transform old = hud.Find("DayNightButton");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject button = new GameObject("DayNightButton");
            button.transform.SetParent(hud, false);
            RectTransform rect = button.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -22f);
            rect.sizeDelta = new Vector2(196f, 50f);
            Image image = button.AddComponent<Image>();
            image.color = new Color(0.12f, 0.1f, 0.08f, 0.72f);
            Button b = button.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(b.onClick, controller.Toggle);
            GameObject label = new GameObject("Label");
            label.transform.SetParent(button.transform, false);
            RectTransform lr = label.AddComponent<RectTransform>();
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;
            TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
            text.text = "Day / Night  [N]";
            text.fontSize = 22;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.96f, 0.9f, 0.78f);

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.transform.SetParent(GameObject.Find("Gameplay").transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
        }

        /// <summary>The scene as it looks in the editor (and in captures) is the day preset.</summary>
        private static void EditorStill(DayNightSo settings, Material sky)
        {
            DayNightSo.Preset d = settings.Day;
            RenderSettings.skybox = sky;
            sky.SetColor("_SkyTint", d.SkyTint);
            sky.SetColor("_GroundColor", d.SkyGround);
            sky.SetFloat("_Exposure", d.SkyExposure);
            sky.SetFloat("_AtmosphereThickness", d.AtmosphereThickness);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = d.AmbientSky;
            RenderSettings.ambientEquatorColor = d.AmbientEquator;
            RenderSettings.ambientGroundColor = d.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = d.FogColor;
            RenderSettings.fogStartDistance = d.FogStart;
            RenderSettings.fogEndDistance = d.FogEnd;
            Light sun = GameObject.Find("Lighting/Sun").GetComponent<Light>();
            sun.transform.rotation = Quaternion.Euler(d.SunEuler);
            sun.color = d.SunColor;
            sun.intensity = d.SunIntensity;
            sun.shadowStrength = d.ShadowStrength;
            RenderSettings.sun = sun;
            Material clouds = AssetDatabase.LoadAssetAtPath<Material>(BoundaryBuilder.CloudMaterialPath);
            clouds.SetColor("_CloudColor", d.CloudLit); // a night test can leave the shared material dark
            clouds.SetColor("_ShadeColor", d.CloudShade);
            foreach (Light l in _lamps.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (ParticleSystem p in _lamps.GetComponentsInChildren<ParticleSystem>()) p.gameObject.SetActive(false);
        }

        private static void Ssao()
        {
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            {
                if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                SerializedObject so = new SerializedObject(feature);
                SerializedProperty s = so.FindProperty("m_Settings");
                s.FindPropertyRelative("Intensity").floatValue = 0.9f;
                s.FindPropertyRelative("Radius").floatValue = 0.32f;
                s.FindPropertyRelative("Downsample").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(feature);
            }
        }

        // ---------------------------------------------------------------- helpers

        private static bool Free(Vector2 p, float radius)
        {
            foreach (Vector2 q in _placed) if (Vector2.Distance(p, q) < S.LampSpacing) return false;
            foreach (string g in new[] { "Gate_West", "Gate_South", "Gate_East" })
            {
                Transform gate = GameObject.Find(g).transform;
                if (Vector2.Distance(p, new Vector2(gate.position.x, gate.position.z)) < S.LampGateClear) return false;
            }

            for (int r = 0; r < _roads.Count; r++)
            {
                if (LayoutBuilder.Distance(_roads[r], p, false, out _, out _) < _roadHalf[r] + S.RoadKeepOut) return false;
            }

            if (LayoutBuilder.SignedDistance(_square, p) < S.PavingKeepOut) return false;
            if (Vector2.Distance(p, TownLayoutData.CourtCentre) < TownLayoutData.CourtRadius + S.PavingKeepOut) return false;

            Vector3 foot = Ground3(p);
            return !Physics.CheckCapsule(foot + Vector3.up * 0.4f, foot + Vector3.up * 2.6f, radius, LayerMask.GetMask("Blockout", "PlayerBlocker", "Interior", "Default"), QueryTriggerInteraction.Ignore);
        }

        private static Vector2 NearestRoad(Vector2 p)
        {
            Vector2 best = p + Vector2.up;
            float d = float.MaxValue;
            foreach (List<Vector2> road in _roads)
            {
                foreach (Vector2 q in road)
                {
                    float dq = Vector2.Distance(p, q);
                    if (dq < d) { d = dq; best = q; }
                }
            }

            return best;
        }

        private static Vector3 Ground3(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y, p.y);
        }

        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
    }
}
