using System.Collections.Generic;
using Game.Runtime.Ambience;
using Game.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
   
    public static class WaterBuilder
    {
        private static Game.Editor.Layout.Settings.WaterBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/WaterBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.WaterBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.WaterBuilderSettings>("WaterBuilder");

        private const string LogGroup = "Water";
        private const string MaterialPath = "Assets/Game/Art/Materials/River_Water.mat";
        private const string AmbiencePath = "Assets/Game/Data/Ambience/Ambience.asset";
        private const string Nature = "Assets/PolygonNature/Prefabs/";

        private static System.Random _random;

        [MenuItem("Tools/Thornwatch/Layout/R10 Water And Wildlife")]
        public static void Build()
        {
            _random = new System.Random(9127);
            Transform water = GameObject.Find("Water").transform;
            Renderer surface = water.GetComponentInChildren<Renderer>();
            surface.sharedMaterial = WaterMaterial();
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float level = surface.bounds.center.y;

            Transform old = water.Find("RiverLife");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform life = new GameObject("RiverLife").transform;
            life.SetParent(water, false);

            List<Vector2> river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            float half = LayoutBuilder.Find("River").Width * 0.5f;
            Vector2 bridge = new Vector2(GameObject.Find("Bridge_Ford").transform.position.x, GameObject.Find("Bridge_Ford").transform.position.z);

            Probes(life, river, level);
            Game.Runtime.LightingSystem.DayNightController controller = GameObject.Find("Lighting").GetComponent<Game.Runtime.LightingSystem.DayNightController>();
            SerializedObject cso = new SerializedObject(controller);
            ReflectionProbe[] probes = life.GetComponentsInChildren<ReflectionProbe>();
            SerializedProperty list = cso.FindProperty("_probes");
            list.arraySize = probes.Length;
            for (int i = 0; i < probes.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = probes[i];
            cso.ApplyModifiedPropertiesWithoutUndo();
            int rocks = Rocks(life, river, half, bridge, level);
            Flecks(life, river, half, level);
            Fish(life, river, half, bridge, level);
            BirdsOver(GameObject.Find("WorldEdge").transform);
            Sound(controller);

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GameLog.Log("Water: shader on, 2 reflection probes, " + rocks + " stream rocks, " + S.FleckEmitters + " foam emitters, fish and " + S.Birds + " birds; scene saved.", LogGroup);
        }

        private static Material WaterMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m != null) return m;
            m = new Material(Shader.Find("Thornwatch/StylisedWater"));
            AssetDatabase.CreateAsset(m, MaterialPath);
            return m;
        }

        /// <summary>Two box probes over the reaches the player sees; they render once, and again when day turns.</summary>
        private static void Probes(Transform life, List<Vector2> river, float level)
        {
            foreach (Vector2 p in new[] { Near(river, new Vector2(108f, -5f)), Near(river, new Vector2(86f, 40f)) })
            {
                GameObject go = new GameObject("ReflectionProbe_River");
                go.transform.SetParent(life, false);
                go.transform.position = new Vector3(p.x, level + 3.1f, p.y);
                ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.size = new Vector3(83f, 31f, 83f);
                probe.resolution = 128;
                probe.boxProjection = true;
            }
        }

        private static int Rocks(Transform life, List<Vector2> river, float half, Vector2 bridge, float level)
        {
            Transform group = new GameObject("S.StreamRocks").transform;
            group.SetParent(life, false);
            Terrain terrain = Terrain.activeTerrain;
            int count = 0;
            for (int tries = 0; tries < 400 && count < S.StreamRocks; tries++)
            {
                int i = _random.Next(river.Count - 1);
                Vector2 a = river[i], b = river[i + 1];
                Vector2 dir = (b - a).normalized, normal = new Vector2(-dir.y, dir.x);
                Vector2 p = Vector2.Lerp(a, b, (float)_random.NextDouble()) + normal * (((float)_random.NextDouble() * 2f - 1f) * (half - 1.4f));
                if (Vector2.Distance(p, bridge) < S.RockClearBridge || p.magnitude > S.TownReach * 1.6f) continue;
                float bed = terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Nature + "Rocks/SM_Rock_0" + (1 + _random.Next(3)) + ".prefab");
                GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                float scale = 3.1f + (float)_random.NextDouble() * 4.3f;
                rock.transform.SetPositionAndRotation(new Vector3(p.x, Mathf.Lerp(bed, level, 0.55f), p.y), Quaternion.Euler(((float)_random.NextDouble() * 2f - 1f) * 14f, (float)_random.NextDouble() * 360f, ((float)_random.NextDouble() * 2f - 1f) * 14f));
                rock.transform.localScale = Vector3.one * scale;
                foreach (Collider c in rock.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                count++;
            }

            return count;
        }

        /// <summary>Small white flecks riding the current: emitters spaced along the river near the town.</summary>
        private static void Flecks(Transform life, List<Vector2> river, float half, float level)
        {
            Material fleck = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/Fountain_Spray_URP.mat");
            float run = 0f;
            int placed = 0;
            for (int i = 1; i < river.Count && placed < S.FleckEmitters; i++)
            {
                run += Vector2.Distance(river[i - 1], river[i]);
                if (run < S.FleckSpacing || river[i].magnitude > S.TownReach) continue;
                run = 0f;
                Vector2 dir = (river[i] - river[i - 1]).normalized;
                GameObject go = new GameObject("FoamFlecks");
                go.transform.SetParent(life, false);
                go.transform.SetPositionAndRotation(new Vector3(river[i].x, level + 0.04f, river[i].y), Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)));
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.26f);
                main.startColor = new Color(1f, 1f, 1f, 0.55f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 120;
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 7f;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(half * 1.5f, 0.01f, 3f);
                ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                r.sharedMaterial = fleck;
                placed++;
            }
        }

        /// <summary>Leap spots on the town and bridge reaches, one fish reused, a splash burst.</summary>
        private static void Fish(Transform life, List<Vector2> river, float half, Vector2 bridge, float level)
        {
            GameObject root = new GameObject("Fish");
            root.transform.SetParent(life, false);
            GameObject fish = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFantasyKingdom/Prefabs/Items/SM_Item_Meat_Fish_01.prefab"), root.transform);
            fish.name = "Fish";
            fish.transform.localScale = Vector3.one * 1.6f;
            foreach (Collider c in fish.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            ModelSwap.Remap(fish);

            GameObject splashGo = new GameObject("Splash");
            splashGo.transform.SetParent(root.transform, false);
            ParticleSystem splash = splashGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = splash.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.gravityModifier = 1.1f;
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.85f);
            ParticleSystem.EmissionModule emission = splash.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            ParticleSystem.ShapeModule shape = splash.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.15f;
            splashGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            splashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/Fountain_Spray_URP.mat");

            int spots = 0;
            for (int tries = 0; tries < 300 && spots < S.FishSpots; tries++)
            {
                int i = _random.Next(river.Count - 1);
                Vector2 p = river[i] + new Vector2(-(river[i + 1] - river[i]).normalized.y, (river[i + 1] - river[i]).normalized.x) * (((float)_random.NextDouble() * 2f - 1f) * (half - 2.3f));
                bool nearTown = p.magnitude < S.TownReach * 0.75f, nearBridge = Vector2.Distance(p, bridge) < 45f;
                if (!nearTown && !nearBridge || Vector2.Distance(p, bridge) < 7f) continue;
                GameObject spot = new GameObject("LeapSpot_" + (++spots));
                spot.transform.SetParent(root.transform, false);
                spot.transform.position = new Vector3(p.x, level, p.y);
            }

            FishLeaper leaper = root.AddComponent<FishLeaper>();
            SerializedObject so = new SerializedObject(leaper);
            so.FindProperty("_settings").objectReferenceValue = Ambience();
            so.FindProperty("_fish").objectReferenceValue = fish.transform;
            so.FindProperty("_splash").objectReferenceValue = splash;
            so.ApplyModifiedPropertiesWithoutUndo();
            fish.SetActive(false);
        }

        private static void BirdsOver(Transform worldEdge)
        {
            Transform old = worldEdge.Find("S.Birds");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject root = new GameObject("S.Birds");
            root.transform.SetParent(worldEdge, false);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PSXForestBird/Bird/bird.fbx");
            Vector2[] centres = { new Vector2(-61f, 83f), new Vector2(97f, 21f), new Vector2(-27f, -124f) }; // over the hills, the river, the farms
            for (int i = 0; i < S.Birds; i++)
            {
                Vector2 c = centres[i % centres.Length];
                GameObject bird = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                bird.name = "Bird_" + (i + 1);
                bird.transform.localPosition = new Vector3(c.x + ((float)_random.NextDouble() * 2f - 1f) * 12f, 47f + (float)_random.NextDouble() * 31f, c.y + ((float)_random.NextDouble() * 2f - 1f) * 12f);
                bird.transform.localScale = Vector3.one * 1.4f;
                foreach (Renderer r in bird.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterial = BirdMaterial();
                }
            }

            BirdFlock flock = root.AddComponent<BirdFlock>();
            SerializedObject so = new SerializedObject(flock);
            so.FindProperty("_settings").objectReferenceValue = Ambience();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The ambience beds under the Audio root (2D, looping, cross-faded by day and night).</summary>
        private static void Sound(Game.Runtime.LightingSystem.DayNightController controller)
        {
            Transform audio = GameObject.Find("Audio").transform;
            Transform old = audio.Find("Ambience");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject root = new GameObject("Ambience");
            root.transform.SetParent(audio, false);
            AudioSource day = Bed(root.transform, "Day", "Assets/ThirdParty/GaiaAmbience/Gaia Ambient Audio Day.mp3");
            AudioSource night = Bed(root.transform, "Night", "Assets/ThirdParty/GaiaAmbience/Gaia Ambient Audio Night.mp3");
            AmbienceAudio a = root.AddComponent<AmbienceAudio>();
            SerializedObject so = new SerializedObject(a);
            so.FindProperty("_dayNight").objectReferenceValue = controller;
            so.FindProperty("_day").objectReferenceValue = day;
            so.FindProperty("_night").objectReferenceValue = night;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioSource Bed(Transform parent, string name, string clipPath)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        /// <summary>The bird's own colour map on URP Lit (the FBX comes with a plain default material).</summary>
        private static Material BirdMaterial()
        {
            string path = "Assets/Game/Art/Materials/Bird_URP.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PSXForestBird/Bird/base.png"));
            m.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static AmbienceSo Ambience()
        {
            AmbienceSo so = AssetDatabase.LoadAssetAtPath<AmbienceSo>(AmbiencePath);
            if (so != null) return so;
            if (!AssetDatabase.IsValidFolder("Assets/Game/Data/Ambience")) AssetDatabase.CreateFolder("Assets/Game/Data", "Ambience");
            so = ScriptableObject.CreateInstance<AmbienceSo>();
            AssetDatabase.CreateAsset(so, AmbiencePath);
            return so;
        }

        private static Vector2 Near(List<Vector2> line, Vector2 p)
        {
            Vector2 best = line[0];
            foreach (Vector2 q in line) if (Vector2.Distance(q, p) < Vector2.Distance(best, p)) best = q;
            return best;
        }
    }
}
