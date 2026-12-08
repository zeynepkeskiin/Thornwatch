using System.Collections.Generic;
using Game.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
   
    public static class BoundaryBuilder
    {
        private static Game.Editor.Layout.Settings.BoundaryBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/BoundaryBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.BoundaryBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.BoundaryBuilderSettings>("BoundaryBuilder");

        private const string LogGroup = "Boundary";
        private const string RootName = "WorldEdge"; // not "Boundary": that is the layout spline's name
        private const string Fk = "Assets/PolygonFantasyKingdom/Prefabs/";
        private const string Nature = "Assets/PolygonNature/Prefabs/";
        private const string Generic = "Assets/Synty/PolygonGeneric/Prefabs/Environment/";

        private static readonly string[] Boulders = { Nature + "Rocks/SM_Rock_01", Nature + "Rocks/SM_Rock_02", Nature + "Rocks/SM_Rock_03" };
        private static readonly string[] Stakes = { Fk + "Props/BattleGround/SM_Prop_Spike_Fortification_01", Fk + "Props/BattleGround/SM_Prop_Spike_Fortification_02", Fk + "Props/BattleGround/SM_Prop_Spike_Fortification_03" };

   
        private static readonly float[] RingRadius = { 437f, 643f, 871f };
        private static readonly float[] RingScale = { 4.3f, 6.1f, 8.2f };
        private static readonly float[] RingSink = { 6f, 4f, 3f };
        private static readonly Color[] RingTint =
        {
            new Color(0.23f, 0.31f, 0.28f, 1f), 
            new Color(0.29f, 0.37f, 0.43f, 1f),
            new Color(0.39f, 0.47f, 0.57f, 1f)
        };

        private static System.Random _random;
        private static Transform _edges;
        private static int _pieces;

        [MenuItem("Tools/Thornwatch/Layout/R8 Visible Boundaries")]
        public static void Build()
        {
           
            foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == RootName) Object.DestroyImmediate(go);
            }

            Transform root = new GameObject(RootName).transform;
            _edges = new GameObject("Edges").transform;
            _edges.SetParent(root, false);
            _random = new System.Random(7741);
            _pieces = 0;

            foreach (BoxCollider blocker in GameObject.Find("Colliders/Blockers_Gates").GetComponentsInChildren<BoxCollider>())
            {
                if (blocker.name.EndsWith("_End")) RoadBarricade(blocker);
                else if (blocker.name.StartsWith("Blocker_Vestibule_")) Thicket(blocker);
            }

            foreach (BoxCollider blocker in GameObject.Find("Colliders/Blockers_River").GetComponentsInChildren<BoxCollider>())
            {
                if (blocker.name.StartsWith("Blocker_River_")) Bank(blocker);
                else Cut(blocker, Ground(Flat(blocker.transform.position)) + S.RiverBlockerAbove); // bridge sides: just above the rail
            }

            Distant(root);
            Clouds(root);

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            GameLog.Log("Boundaries dressed: " + _pieces + " pieces; background mountains in " + RingRadius.Length + " rings; scene saved.", LogGroup);
        }

        // ---------------------------------------------------------------- edges

        /// <summary>The sides of a gate approach: a ragged line of boulders, logs and the odd stake.</summary>
        private static void Thicket(BoxCollider blocker)
        {
            Transform t = blocker.transform;
            float length = blocker.size.z; // vestibule sides run along their local z
            Vector2 along = Flat(t.forward), across = Flat(t.right);
            Vector2 start = Flat(t.position) - along * (length * 0.5f);
            Vector2 awayFromRoad = Vector2.Dot(across, Flat(t.position) - RoadCentre(t)) > 0f ? across : -across;
            for (float s = Range(0.2f, 1f); s < length; s += Range(S.SideStepMin, S.SideStepMax))
            {
                Vector2 p = start + along * s + awayFromRoad * Range(-0.3f, S.SideJitter);
                double pick = _random.NextDouble();
                if (pick < 0.42) Place(Boulders, p, Range(S.BoulderMin, S.BoulderMax), RandomTurn());
                else if (pick < 0.82) Place(Boulders, p + awayFromRoad * 0.5f, Range(S.BoulderMin * 0.7f, S.BoulderMax * 0.8f), RandomTurn()); 
                else if (pick < 0.93) Place(new[] { Fk + "Props/SM_Prop_Log_01" }, p + awayFromRoad * 0.6f, Range(0.8f, 1.1f), Quaternion.Euler(Range(-6f, 6f), Yaw(along) + Range(-35f, 35f), Range(-8f, 8f)));
                else Place(Stakes, p, Range(1f, 1.25f), Quaternion.Euler(0f, Yaw(-awayFromRoad) + Range(-25f, 25f), 0f));
            }

            Cut(blocker, Ground(Flat(t.position)) + S.GateBlockerAbove);
        }

        /// <summary>Across the road's end: an overturned cart, two staggered rows of stakes, a log pile, crates.</summary>
        private static void RoadBarricade(BoxCollider blocker)
        {
            Transform t = blocker.transform;
            float width = blocker.size.x;
            Vector2 across = Flat(t.right), outward = Flat(t.forward);
            Vector2 c = Flat(t.position);
            Place(new[] { Fk + "Vehicles/SM_Veh_Cart_Damaged_01" }, c + across * Range(-1.6f, -0.6f) - outward * 0.8f, 1f, Quaternion.Euler(Range(-4f, 4f), Yaw(across) + Range(-18f, 18f), Range(62f, 81f)));
            for (int row = 0; row < 2; row++)
            {
                for (float s = -width * 0.5f + Range(0.2f, 0.9f); s < width * 0.5f; s += Range(1.3f, 1.9f))
                {
                    Vector2 p = c + across * s - outward * (row == 0 ? Range(2.1f, 2.9f) : Range(-0.2f, 0.7f));
                    Place(Stakes, p, Range(1.05f, 1.3f), Quaternion.Euler(0f, Yaw(-outward) + Range(-21f, 21f), 0f));
                }
            }

            Place(new[] { Fk + "Props/SM_Prop_Wood_Pile_02" }, c + across * Range(1.8f, 3.1f) + outward * 0.6f, Range(1.1f, 1.3f), Quaternion.Euler(0f, Yaw(across) + Range(-12f, 12f), 0f));
            Place(new[] { Fk + "Props/SM_Prop_Crate_Stack_03" }, c + across * (width * 0.5f - Range(0.6f, 1.4f)) + outward * 0.4f, 1f, Quaternion.Euler(0f, Range(0f, 360f), 0f));
            foreach (float side in new[] { -1f, 1f })
            {
                Place(Boulders, c + across * side * (width * 0.5f + Range(0.4f, 1.6f)), Range(S.BoulderMin * 1.4f, S.BoulderMax * 1.2f), RandomTurn());
            }

            Cut(blocker, Ground(c) + S.GateBlockerAbove);
        }

        /// <summary>The river bank: boulders sitting on the bank line, some half in the water, sizes varying.</summary>
        private static void Bank(BoxCollider blocker)
        {
            Transform t = blocker.transform;
            float length = blocker.size.x;
            Vector2 along = Flat(t.right), across = Flat(t.forward);
            Vector2 start = Flat(t.position) - along * (length * 0.5f);
            for (float s = Range(0f, 0.8f); s < length; s += Range(S.BankStepMin, S.BankStepMax))
            {
                Vector2 p = start + along * s + across * Range(-S.BankJitter, S.BankJitter);
                Place(Boulders, p, Range(S.BoulderMin * 0.8f, S.BoulderMax * 0.85f), RandomTurn());
            }

            Cut(blocker, Ground(Flat(t.position)) + S.RiverBlockerAbove);
        }

        /// <summary>Lowers a blocker so its top sits <paramref name="top"/> (world y), keeping its bottom.</summary>
        private static void Cut(BoxCollider blocker, float top)
        {
            Transform t = blocker.transform;
            float bottom = t.position.y + blocker.center.y - blocker.size.y * 0.5f;
            Vector3 size = blocker.size;
            size.y = Mathf.Max(1f, top - bottom);
            blocker.size = size;
            blocker.center = new Vector3(blocker.center.x, bottom + size.y * 0.5f - t.position.y, blocker.center.z);
        }

        private static void Place(string[] pool, Vector2 p, float scale, Quaternion rotation)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pool[_random.Next(pool.Length)] + ".prefab");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _edges);
            instance.transform.SetPositionAndRotation(new Vector3(p.x, Ground(p) - 0.12f * scale * 0.3f, p.y), rotation);
            instance.transform.localScale = Vector3.one * scale;
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // the blocker collides
            ModelSwap.Remap(instance);
            _pieces++;
        }

        private static Vector2 RoadCentre(Transform blocker)
        {
            // The vestibule's two sides face each other across the road; the road is between their mid points.
            string pair = blocker.name.EndsWith("_A") ? blocker.name.Replace("_A", "_B") : blocker.name.Replace("_B", "_A");
            return (Flat(blocker.position) + Flat(GameObject.Find(pair).transform.position)) * 0.5f;
        }

        // ---------------------------------------------------------------- horizon

        private static void Distant(Transform root)
        {
            Transform distant = new GameObject("Distant").transform;
            distant.SetParent(root, false);
            string[] cards = { Generic + "SM_Gen_Env_Background_Mountain_01", Generic + "SM_Gen_Env_Background_Mountain_02", Generic + "SM_Gen_Env_Background_Mountain_03" };
            Material source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonGeneric/Materials/Generic_Mountains.mat");
            for (int ring = 0; ring < RingRadius.Length; ring++)
            {
                Material tint = RingMaterial(source, ring);
                float width = 100f * RingScale[ring];
                int count = Mathf.CeilToInt(2f * Mathf.PI * RingRadius[ring] / (width * 0.72f)); // overlap so the skyline has no gaps
                float offset = Range(0f, 360f);
                for (int i = 0; i < count; i++)
                {
                    float angle = offset + i * 360f / count + Range(-4f, 4f);
                    float radius = RingRadius[ring] * Range(0.94f, 1.06f);
                    Vector2 dir = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                    GameObject card = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(cards[_random.Next(cards.Length)] + ".prefab"), distant);
                    card.name = "Mountains_Ring" + (ring + 1) + "_" + (i + 1);
                    float scale = RingScale[ring] * Range(0.85f, 1.2f);
                    card.transform.SetPositionAndRotation(new Vector3(dir.x * radius, -RingSink[ring] * scale, dir.y * radius), Quaternion.Euler(0f, angle + 180f, 0f));
                    card.transform.localScale = new Vector3(scale * (_random.NextDouble() < 0.5 ? -1f : 1f), scale * Range(0.8f, 1.15f), scale);
                    foreach (Renderer r in card.GetComponentsInChildren<Renderer>())
                    {
                        r.sharedMaterial = tint;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }

                    foreach (Collider c in card.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                }
            }
        }



        public const string CloudMaterialPath = "Assets/Game/Art/Materials/Cloud_Dome.mat";

        private static void Clouds(Transform root)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "CloudDome";
            sphere.transform.SetParent(root, false);
            sphere.transform.localScale = Vector3.one * S.CloudDomeRadius * 2f;
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            MeshRenderer r = sphere.GetComponent<MeshRenderer>();
            r.sharedMaterial = CloudMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }

        private static Material CloudMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(CloudMaterialPath);
            if (m != null) return m;
            m = new Material(Shader.Find("Thornwatch/CloudDome"));
            AssetDatabase.CreateAsset(m, CloudMaterialPath);
            return m;
        }

        private static Material RingMaterial(Material source, int ring)
        {
            string path = "Assets/Game/Art/Materials/Mountains_Ring" + (ring + 1) + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(source);
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetColor("_BaseColor", RingTint[ring].linear); // the shader's _BaseColor is an HDR (linear) property
            m.renderQueue = 2990 - ring; // far rings draw first among the transparents
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- helpers

        private static float Range(float a, float b) => a + (float)_random.NextDouble() * (b - a);
        private static Quaternion RandomTurn() => Quaternion.Euler(Range(-12f, 12f), Range(0f, 360f), Range(-12f, 12f));
        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        private static float Ground(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        }
    }
}
