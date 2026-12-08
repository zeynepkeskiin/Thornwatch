using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// R4 (PLAN.md 12.1): rule-based terrain trees and bushes from the Synty Nature Pack. Each Synty tree
    /// is used through our own prefab variant that adds a trunk capsule (the Synty prefabs are not edited).
    /// Biomes: Thornwood pines up the west and north slopes, mixed deciduous lower down and on the east
    /// hills, birch along the river, hedgerows and lone trees by the fields, a few garden trees inside the
    /// walls. Keeps clear of roads, river, fields, buildings and the palisade's outer strip. Re-runnable.
    /// </summary>
    public static class VegetationScatter
    {
        private static Game.Editor.Layout.Settings.VegetationScatterSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/VegetationScatter.asset).</summary>
        private static Game.Editor.Layout.Settings.VegetationScatterSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.VegetationScatterSettings>("VegetationScatter");

        private const string LogGroup = "Vegetation";
        private const string SourceFolder = "Assets/PolygonNature/Prefabs";
        private const string VariantFolder = "Assets/Game/Prefabs/Vegetation";

        private struct Species
        {
            public string Prefab;
            public float ScaleMin, ScaleMax;
            public bool Collider;
            public float TrunkRadius;
            public Species(string prefab, float min, float max, bool collider = true, float radius = 0.17f)
            {
                Prefab = prefab; ScaleMin = min; ScaleMax = max; Collider = collider; TrunkRadius = radius;
            }
        }

        // Scales lift the small Synty trees to 8–20 m.
        private static readonly Species[] Pines =
        {
            new Species("SM_Tree_Pine_01", 2.1f, 3.3f), new Species("SM_Tree_Pine_02", 2.1f, 3.2f),
            new Species("SM_Tree_Pine_Large_01", 1.9f, 2.7f), new Species("SM_Tree_Pine_Large_02", 1.9f, 2.6f),
            new Species("SM_Tree_Pine_Small_01", 1.8f, 2.6f), new Species("SM_Tree_PolyPine_01", 2.2f, 3.1f)
        };

        private static readonly Species[] Broadleaf =
        {
            new Species("SM_Tree_Round_01", 2.4f, 3.4f), new Species("SM_Tree_Round_02", 2.4f, 3.3f),
            new Species("SM_Tree_Round_04", 2.3f, 3.2f), new Species("SM_Tree_Generic_01", 2.1f, 2.9f),
            new Species("SM_Tree_01", 1.8f, 2.6f), new Species("SM_Tree_02", 1.8f, 2.5f), new Species("SM_Tree_TallRound_01", 1.7f, 2.3f)
        };

        private static readonly Species[] Birches =
        {
            new Species("SM_Tree_Birch_01", 2.3f, 3.1f), new Species("SM_Tree_Birch_02", 2.3f, 3.0f), new Species("SM_Tree_Birch_03", 2.2f, 2.9f)
        };

        private static readonly Species[] Snags = { new Species("SM_Tree_Dead_01", 2.1f, 2.8f), new Species("SM_Tree_Stump_01", 1.3f, 1.8f, false) };

        private static readonly Species[] Bushes =
        {
            new Species("SM_Plant_Bush_01", 1.4f, 2.1f, false), new Species("SM_Plant_Bush_02", 1.4f, 2.2f, false),
            new Species("SM_Plant_Bush_03", 1.3f, 2.0f, false), new Species("SM_Plant_Fern_01", 1.6f, 2.3f, false)
        };

        // Spacing (metres between candidates) per biome; acceptance comes from a noise field so forests
        // have clearings and edges instead of an even carpet.

        private static System.Random _random;
        private static List<List<Vector2>> _roads;
        private static List<float> _roadHalf;
        private static List<Vector2> _boundary, _river, _square, _palisade;
        private static float _riverHalf;

        [MenuItem("Tools/Thornwatch/Layout/R4 Scatter Vegetation")]
        public static void Scatter()
        {
            _random = new System.Random(S.Seed);
            Prepare();
            Terrain terrain = Terrain.activeTerrain;
            TerrainData data = terrain.terrainData;
            Physics.SyncTransforms();

            List<Species> all = new List<Species>();
            all.AddRange(Pines); all.AddRange(Broadleaf); all.AddRange(Birches); all.AddRange(Snags); all.AddRange(Bushes);
            List<TreePrototype> prototypes = new List<TreePrototype>();
            Dictionary<string, int> index = new Dictionary<string, int>();
            foreach (Species s in all)
            {
                GameObject variant = Variant(s);
                if (variant == null) continue;
                index[s.Prefab] = prototypes.Count;
                prototypes.Add(new TreePrototype { prefab = variant });
            }

            data.treePrototypes = prototypes.ToArray();
            List<TreeInstance> trees = new List<TreeInstance>();
            int bushes = 0;

            float half = data.size.x * 0.5f;
            // Pass 1: trees on a jittered grid per biome.
            for (float z = -half + 2f; z < half - 2f; z += S.ForestCell * 0.5f)
            {
                for (float x = -half + 2f; x < half - 2f; x += S.ForestCell * 0.5f)
                {
                    Vector2 p = new Vector2(x + Jitter(S.ForestCell * 0.5f), z + Jitter(S.ForestCell * 0.5f));
                    float sd = LayoutBuilder.SignedDistance(_boundary, p);
                    float height = Height(terrain, p);
                    Species[] pool;
                    float cell;
                    Biome(p, sd, height, out pool, out cell);
                    if (pool == null) continue;
                    // Thin the fine grid to the biome's spacing, then let the forest noise make clearings.
                    float keep = (S.ForestCell * 0.5f * S.ForestCell * 0.5f) / (cell * cell);
                    float forest = Mathf.PerlinNoise(p.x * 0.017f + 300f, p.y * 0.017f + 120f);
                    if (_random.NextDouble() > keep * Mathf.SmoothStep(0.15f, 1f, forest * 1.35f)) continue;
                    if (!Clear(p, sd, 1f)) continue;
                    Add(trees, data, index, pool[_random.Next(pool.Length)], p);
                }
            }

        

            data.SetTreeInstances(trees.ToArray(), true);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            EditorSceneManager.SaveScene(terrain.gameObject.scene);
            GameLog.Log("Vegetation: " + (trees.Count - bushes) + " trees, " + bushes + " bushes, " + prototypes.Count + " prototypes; scene saved.", LogGroup);
        }

        private static void Biome(Vector2 p, float sd, float height, out Species[] pool, out float cell)
        {
            pool = null;
            cell = 0f;
            float riverDistance = LayoutBuilder.Distance(_river, p, false, out _, out _);
            if (sd < 0f)
            {
                // Inside the walls: a few garden trees only.
                pool = Broadleaf; cell = S.TownCell;
                return;
            }

            if (riverDistance < _riverHalf + 16f) { pool = Birches; cell = S.RiverCell; return; }
            if (p.y < -95f && p.x > -110f && p.x < 150f && height < 6f) { pool = Broadleaf; cell = S.OpenCell; return; } // southern fields: lone trees
            if (p.x > 120f && height < 4f) { pool = Broadleaf; cell = S.OpenCell; return; }                               // Greymarch meadows
            if (height > S.PineAbove) { pool = _random.NextDouble() < 0.06 ? Snags : Pines; cell = S.ForestCell; return; }
            if (height > S.PineAbove - S.MixedBand) { pool = _random.NextDouble() < 0.5 ? Pines : Broadleaf; cell = S.ForestCell; return; }
            pool = _random.NextDouble() < 0.18 ? Birches : Broadleaf;
            cell = S.MixedCell;
        }

        private static bool Clear(Vector2 p, float sd, float scale, bool hedgeOk = false)
        {
            if (sd > -0.5f && sd < S.PalisadeOuterStrip) return false; // the strip outside the palisade stays open
            if (LayoutBuilder.Distance(_river, p, false, out _, out _) < _riverHalf + S.RiverClear) return false;
            for (int r = 0; r < _roads.Count; r++)
            {
                if (LayoutBuilder.Distance(_roads[r], p, false, out _, out _) < _roadHalf[r] + S.RoadClear) return false;
            }

            if (sd < 0f && LayoutBuilder.SignedDistance(_square, p) < 4f) return false;
            if (!hedgeOk && InField(p, S.FieldClear)) return false;
            Terrain terrain = Terrain.activeTerrain;
            Vector3 foot = new Vector3(p.x, Height(terrain, p), p.y);
            int mask = LayerMask.GetMask("Blockout", "PlayerBlocker", "Default", "Interior");
            if (Physics.CheckCapsule(foot + Vector3.up * 0.6f, foot + Vector3.up * 6f, S.BuildingClear * scale, mask, QueryTriggerInteraction.Collide)) return false;
            return true;
        }

        private static bool InField(Vector2 p, float grow)
        {
            foreach (TownLayoutData.Field field in TownLayoutData.Fields)
            {
                if (LayoutBuilder.SignedDistance(field.Polygon, p) < grow) return true;
            }

            return false;
        }

        private static bool NearFieldEdge(Vector2 p)
        {
            return InField(p, 3.4f) && !InField(p, 1.6f);
        }

        private static void Add(List<TreeInstance> trees, TerrainData data, Dictionary<string, int> index, Species s, Vector2 p)
        {
            if (!index.TryGetValue(s.Prefab, out int prototype)) return;
            float scale = Mathf.Lerp(s.ScaleMin, s.ScaleMax, (float)_random.NextDouble());
            trees.Add(new TreeInstance
            {
                prototypeIndex = prototype,
                position = new Vector3((p.x + data.size.x * 0.5f) / data.size.x, 0f, (p.y + data.size.z * 0.5f) / data.size.z),
                widthScale = scale * Mathf.Lerp(0.9f, 1.1f, (float)_random.NextDouble()),
                heightScale = scale,
                rotation = (float)(_random.NextDouble() * Mathf.PI * 2.0),
                color = Color.Lerp(Color.white, new Color(0.85f, 0.92f, 0.8f), (float)_random.NextDouble()),
                lightmapColor = Color.white
            });
        }

        /// <summary>Our variant of a Synty tree: same model, plus a trunk capsule for the terrain's tree colliders.</summary>
        private static GameObject Variant(Species s)
        {
            string path = VariantFolder + "/TV_" + s.Prefab + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && existing.GetComponent<LODGroup>() != null) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(path); // an older variant of ours without a LODGroup

            GameObject source = null;
            foreach (string guid in AssetDatabase.FindAssets(s.Prefab + " t:Prefab", new[] { SourceFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(p) == s.Prefab) source = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }

            if (source == null)
            {
                GameLog.Warning("Synty prefab " + s.Prefab + " not found", LogGroup);
                return null;
            }

            if (!AssetDatabase.IsValidFolder(VariantFolder)) AssetDatabase.CreateFolder("Assets/Game/Prefabs", "Vegetation");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            if (s.Collider)
            {
                CapsuleCollider capsule = instance.AddComponent<CapsuleCollider>();
                capsule.radius = s.TrunkRadius;
                capsule.height = 2.6f;
                capsule.center = Vector3.up * 1.3f;
            }

            // Terrain trees without a LODGroup are treated as billboard trees and want the Soft Occlusion
            // shader; a single-level LODGroup keeps them mesh trees with their own URP shader.
            if (instance.GetComponent<LODGroup>() == null)
            {
                LODGroup lod = instance.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(S.SingleLodCull, instance.GetComponentsInChildren<Renderer>()) });
            }

            GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return variant;
        }

        private static void Prepare()
        {
            _boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), 2f);
            _river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            _riverHalf = LayoutBuilder.Find("River").Width * 0.5f;
            _square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), 2f);
            _palisade = LayoutBuilder.Sample(LayoutBuilder.Find("Palisade"), 2f);
            _roads = new List<List<Vector2>>();
            _roadHalf = new List<float>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                _roads.Add(LayoutBuilder.Sample(layout, 2f));
                _roadHalf.Add(layout.Width * 0.5f * 1.13f);
            }
        }

        private static float Height(Terrain terrain, Vector2 p) => terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        private static float Jitter(float range) => ((float)_random.NextDouble() * 2f - 1f) * range;
    }
}
