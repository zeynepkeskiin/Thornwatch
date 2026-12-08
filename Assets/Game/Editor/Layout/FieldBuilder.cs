using System.Collections.Generic;
using Game.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
   
    public static class FieldBuilder
    {
        private static Game.Editor.Layout.Settings.FieldBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/FieldBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.FieldBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.FieldBuilderSettings>("FieldBuilder");

        private const string LogGroup = "Fields";
        private const string GroupPath = "Props";
        private const string GroupName = "Fields";
        private const string NaturePlants = "Assets/PolygonNature/Prefabs/Plants";

        private const string SoilMaterialPath = "Assets/Game/Art/Materials/Field_Soil_URP.mat";
        public const string WeatheredWoodPath = "Assets/Game/Art/Materials/Wood_Weathered_URP.mat";
        private static readonly Color SoilTint = new Color(0.47f, 0.41f, 0.37f);
        public static readonly Color WeatheredWoodTint = new Color(0.66f, 0.57f, 0.48f);

        [MenuItem("Tools/Thornwatch/Layout/R6 Plant Fields")]
        public static void Build()
        {
            Transform parent = GameObject.Find(GroupPath).transform;
            Transform old = parent.Find(GroupName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform group = new GameObject(GroupName).transform;
            group.SetParent(parent, false);

            System.Random random = new System.Random(5503);
            int crops = 0, soil = 0;
            foreach (TownLayoutData.Field field in TownLayoutData.Fields)
            {
                Transform fieldGroup = new GameObject(field.Name).transform;
                fieldGroup.SetParent(group, false);
                Transform cropGroup = new GameObject("Crops").transform;
                cropGroup.SetParent(fieldGroup, false);
                if (field.HasRows)
                {
                    List<float> rows = FieldRows.Rows(field);
                    for (int r = 0; r < rows.Count; r++)
                    {
                        TownLayoutData.Crop crop = FieldRows.CropOf(field, r, rows.Count);
                        foreach (Vector2 span in FieldRows.Spans(field, rows[r]))
                        {
                            if (crop != TownLayoutData.Crop.Wheat) soil += LaySoil(field, rows[r], span, cropGroup);
                            crops += Plant(field, crop, rows[r], span, cropGroup, random);
                        }
                    }
                }

                Dress(field, fieldGroup, random);
                OpenGate(field, fieldGroup);
            }

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            GameLog.Log("Fields planted: " + soil + " soil rows, " + crops + " plants; scene saved.", LogGroup);
        }

        // Soil ridges: FK farm rows, stretched to the span, tilted with the ground.
        private static int LaySoil(TownLayoutData.Field field, float c, Vector2 span, Transform parent)
        {
            float length = span.y - span.x;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / S.SoilPieceLength));
            float piece = length / pieces;
            GameObject prefab = ModelSwap.Prefab("SM_Env_Ground_Farm_Row_02");
            for (int i = 0; i < pieces; i++)
            {
                Vector2 a = FieldRows.Point(field, c, span.x + i * piece), b = FieldRows.Point(field, c, span.x + (i + 1) * piece);
                Vector2 mid = (a + b) * 0.5f;
                float pitch = -Mathf.Atan2(Ground(b) - Ground(a), piece) * Mathf.Rad2Deg;
                GameObject row = Place(prefab, parent, mid, Ground(mid) - S.SoilSink, Quaternion.Euler(pitch, field.RowYaw, 0f));
                row.transform.localScale = new Vector3(1f, 1f, piece / S.SoilPieceLength);
                foreach (Renderer r in row.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Tinted(SoilMaterialPath, SoilTint);
            }

            return pieces;
        }

        private static int Plant(TownLayoutData.Field field, TownLayoutData.Crop crop, float c, Vector2 span, Transform parent, System.Random random)
        {
            string[] prefabs;
            float step;
            switch (crop)
            {
                case TownLayoutData.Crop.Cabbage: prefabs = new[] { "SM_Prop_Cabbage_01", "SM_Prop_Cabbage_02" }; step = S.CabbageStep; break;
                case TownLayoutData.Crop.Pumpkin: prefabs = new[] { "SM_Prop_Pumpkin_Plant_01", "SM_Prop_Pumpkin_Plant_02" }; step = S.PumpkinStep; break;
                case TownLayoutData.Crop.Sunflower: prefabs = new[] { "SM_Env_Sunflower_01", "SM_Env_Sunflower_02", "SM_Env_Sunflower_03" }; step = S.SunflowerStep; break;
                case TownLayoutData.Crop.Fallow: prefabs = null; step = S.WeedStep; break;
                default: return 0; // wheat is a terrain detail
            }

            int count = 0;
            for (float t = span.x + step * 0.5f; t < span.y; t += step)
            {
                Vector2 p = FieldRows.Point(field, c + ((float)random.NextDouble() * 2f - 1f) * S.SideJitter, t);
                float patch = Mathf.PerlinNoise(p.x * S.PatchScale + 31f, p.y * S.PatchScale + 7f);
                bool fallow = crop == TownLayoutData.Crop.Fallow;
                if (!fallow && (patch < S.PatchGap || random.NextDouble() < S.RandomGap)) continue;
                if (fallow && random.NextDouble() > 0.55 * patch + 0.2) continue;

                GameObject prefab = fallow ? NaturePlant(random.NextDouble() < 0.6 ? "SM_Plant_02" : "SM_Plant_Grass_04") : ModelSwap.Prefab(prefabs[random.Next(prefabs.Length)]);
                float yaw = crop == TownLayoutData.Crop.Sunflower ? S.SunflowerFacing + ((float)random.NextDouble() * 2f - 1f) * S.SunflowerFacingJitter : (float)random.NextDouble() * 360f;
                GameObject plant = Place(prefab, parent, p, Ground(p) + S.RidgeTop - S.SoilSink, Quaternion.Euler(0f, yaw, 0f));
                plant.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.18f, (float)random.NextDouble()) * (fallow ? 0.8f : 1f);
                count++;

                // Ripe pumpkins lie beside some plants.
                if (crop == TownLayoutData.Crop.Pumpkin && random.NextDouble() < 0.45)
                {
                    Vector2 q = p + FieldRows.Across(field) * (0.55f * (random.NextDouble() < 0.5 ? -1f : 1f));
                    GameObject pumpkin = Place(ModelSwap.Prefab("SM_Prop_Pumpkin_0" + (1 + random.Next(3))), parent, q, Ground(q) + S.RidgeTop - S.SoilSink - 0.05f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                    pumpkin.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.25f, (float)random.NextDouble());
                    count++;
                }
            }

            return count;
        }

        // Hay bales on the meadow and by the wheat, a plough left at a fallow or cabbage field.
        private static void Dress(TownLayoutData.Field field, Transform parent, System.Random random)
        {
            Vector2 centre = Vector2.zero;
            foreach (Vector2 v in field.Outline) centre += v;
            centre /= field.Outline.Length;
            List<Vector2> polygon = field.Polygon;

            int bales = field.Main == TownLayoutData.Crop.Meadow ? 7 : field.Main == TownLayoutData.Crop.Wheat ? 3 : 0;
            for (int i = 0, tries = 0; i < bales && tries < 200; tries++)
            {
                Vector2 p = centre + new Vector2((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f) * 14f;
                float inside = -LayoutBuilder.SignedDistance(polygon, p);
                if (field.Main == TownLayoutData.Crop.Meadow ? inside < 2.5f : inside > -1.2f || inside < -3.4f) continue;
                string name = random.NextDouble() < S.LooseHayShare ? "SM_Prop_Hay_Pile_0" + (1 + random.Next(3)) : "SM_Prop_Hay_Bale_01";
                Place(ModelSwap.Prefab(name), parent, p, Ground(p) - 0.04f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                i++;
            }

            if (field.Second == TownLayoutData.Crop.Fallow || field.Main == TownLayoutData.Crop.Pumpkin)
            {
                // At the outline's first corner, just inside, tipped on its side.
                Vector2 corner = field.Outline[0] + (centre - field.Outline[0]).normalized * 2.3f;
                Place(ModelSwap.Prefab("SM_Prop_Plow_0" + (field.Main == TownLayoutData.Crop.Pumpkin ? 2 : 1)), parent, corner, Ground(corner) - 0.06f, Quaternion.Euler(0f, field.RowYaw + 23.6f, 71.2f));
            }
        }

        // The gate swung open at the gap TownBuilder left on the edge facing the farm.
        private static void OpenGate(TownLayoutData.Field field, Transform parent)
        {
            Vector2[] ring = field.Outline;
            int gateEdge = 0;
            float best = float.MaxValue;
            for (int e = 0; e < ring.Length; e++)
            {
                float d = Vector2.Distance((ring[e] + ring[(e + 1) % ring.Length]) * 0.5f, field.GateToward);
                if (d < best) { best = d; gateEdge = e; }
            }

            Vector2 a = ring[gateEdge], b = ring[(gateEdge + 1) % ring.Length];
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 2.47f));
            Vector2 p = Vector2.Lerp(a, b, (float)(n / 2) / n), q = Vector2.Lerp(a, b, (float)(n / 2 + 1) / n);
            Vector2 dir = (q - p).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg - 90f;
            Transform gates = new GameObject("Gate").transform;
            gates.SetParent(parent, false);
            GameObject gate = Place(ModelSwap.Prefab("SM_Prop_Fence_Gate_01"), gates, q, Ground(q) - 0.05f, Quaternion.Euler(0f, yaw + S.GateSwing, 0f));
            foreach (Renderer r in gate.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Tinted(WeatheredWoodPath, WeatheredWoodTint);
        }

        /// <summary>A darker copy of the FK atlas material (ploughed soil, weathered fence wood).</summary>
        public static Material Tinted(string path, Color tint)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/Synty/PolygonFantasyKingdom_Mat_01_A_URP.mat")) { enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector2 p, float y, Quaternion rotation)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), rotation);
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            ModelSwap.Remap(instance);
            return instance;
        }

        private static readonly Dictionary<string, GameObject> NatureCache = new Dictionary<string, GameObject>();

        private static GameObject NaturePlant(string name)
        {
            if (NatureCache.TryGetValue(name, out GameObject cached) && cached != null) return cached;
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { NaturePlants }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return NatureCache[name] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            return null;
        }

        private static float Ground(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        }
    }
}
