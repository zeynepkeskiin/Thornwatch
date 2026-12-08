using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// L2/L3/L7 (PLAN.md 13): grass, flowers, reeds and weeds as instanced terrain details.
    /// - Cheap grass (42 tris) carries the density; heavier clumps and flowers stay sparse.
    /// - Weeds grow along road edges and at building bases; reeds line the river; ferns fringe the forest.
    /// - Roads, the square, the court, the fields and the building footprints stay clear.
    /// Our detail variants use instancing-enabled copies of the Synty materials (Synty assets untouched).
    /// </summary>
    public static class DetailScatter
    {
        private static Game.Editor.Layout.Settings.DetailScatterSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/DetailScatter.asset).</summary>
        private static Game.Editor.Layout.Settings.DetailScatterSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.DetailScatterSettings>("DetailScatter");

        private const string LogGroup = "Details";
        private const string Source = "Assets/PolygonNature/Prefabs/Plants";
        private const string VariantFolder = "Assets/Game/Prefabs/Vegetation/Details";
        private const string MaterialFolder = "Assets/Game/Art/Materials/Synty/Details";

        private enum Kind { Grass, Clump, Flowers, Reeds, Weeds, Fern, Wheat, WheatEar }

        private struct Spec
        {
            public Kind Kind;
            public string Prefab;
            public float Min, Max;
            public Spec(Kind kind, string prefab, float min, float max) { Kind = kind; Prefab = prefab; Min = min; Max = max; }
        }

        private static readonly Spec[] Specs =
        {
            new Spec(Kind.Grass, "SM_Plant_Grass_01", 0.8f, 1.35f),
            new Spec(Kind.Clump, "SM_Plant_Grass_04", 0.55f, 0.9f),
            new Spec(Kind.Flowers, "SM_Plant_Flowers_01", 0.5f, 0.8f),
            new Spec(Kind.Reeds, "SM_Plant_Reeds_01", 0.8f, 1.3f),
            new Spec(Kind.Weeds, "SM_Plant_02", 0.55f, 0.85f),
            new Spec(Kind.Fern, "SM_Plant_Fern_02", 1.1f, 1.7f),
            new Spec(Kind.Wheat, "SM_Plant_Grass_01", 1.05f, 1.45f),
            new Spec(Kind.WheatEar, "SM_Prop_Wheat_Bunch_01", 0.9f, 1.25f)
        };

        // Wheat (L8): the meadow grass ripened to straw, with FK wheat ears among it, only on wheat row ridges.
        private const string FkProps = "Assets/PolygonFantasyKingdom/Prefabs/Props";
        private static readonly Color WheatTint = new Color(0.83f, 0.68f, 0.36f, 1f);

        private const double WheatEarChance = 0.58;

        // Terrain layer indices (TerrainBaker order).

        [MenuItem("Tools/Thornwatch/Layout/R4b Scatter S.Grass And Details")]
        public static void Scatter()
        {
            Terrain terrain = Terrain.activeTerrain;
            TerrainData data = terrain.terrainData;
            System.Random random = new System.Random(S.Seed);
            Physics.SyncTransforms();

            List<DetailPrototype> prototypes = new List<DetailPrototype>();
            foreach (Spec spec in Specs)
            {
                GameObject variant = spec.Kind == Kind.Wheat ? Variant(spec.Prefab, "_Wheat", WheatTint) : spec.Kind == Kind.WheatEar ? FkVariant(spec.Prefab) : Variant(spec.Prefab);
                prototypes.Add(new DetailPrototype
                {
                    prototype = variant,
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    useInstancing = true,
                    minWidth = spec.Min, maxWidth = spec.Max, minHeight = spec.Min, maxHeight = spec.Max,
                    noiseSpread = 0.37f,
                    alignToGround = 0.6f,
                    density = 1f
                });
            }

            // Values below are instance counts per cell; Unity 6 defaults to coverage mode (0–255 = share).
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.SetDetailResolution(S.DetailResolution, S.PatchResolution);
            data.detailPrototypes = prototypes.ToArray();
            terrain.detailObjectDistance = S.DetailDistance;
            terrain.detailObjectDensity = 1f;

            int res = S.DetailResolution;
            int[][,] layers = new int[Specs.Length][,];
            for (int i = 0; i < Specs.Length; i++) layers[i] = new int[res, res];

            int alphaRes = data.alphamapResolution;
            float[,,] alpha = data.GetAlphamaps(0, 0, alphaRes, alphaRes);
            List<List<Vector2>> roads = new List<List<Vector2>>();
            List<float> halves = new List<float>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                roads.Add(LayoutBuilder.Sample(layout, 2f));
                halves.Add(layout.Width * 0.5f * 1.13f);
            }

            List<Vector2> river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            float riverHalf = LayoutBuilder.Find("River").Width * 0.5f;

            // Spatial hash of road and river samples (8 m cells) so each detail cell looks only nearby.
            Dictionary<Vector2Int, List<Vector3>> roadGrid = new Dictionary<Vector2Int, List<Vector3>>(); // x, z, half width
            for (int r = 0; r < roads.Count; r++)
            {
                foreach (Vector2 q in roads[r]) Add(roadGrid, q, halves[r]);
            }

            Dictionary<Vector2Int, List<Vector3>> riverGrid = new Dictionary<Vector2Int, List<Vector3>>();
            foreach (Vector2 q in river) Add(riverGrid, q, riverHalf);
       
            Dictionary<Vector2Int, List<Vector3>> treeGrid = new Dictionary<Vector2Int, List<Vector3>>();
            foreach (TreeInstance tree in data.treeInstances)
            {
                Vector3 w = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
                Add(treeGrid, new Vector2(w.x, w.z), 0f);
            }

            // No grass through the bridge deck: the bank under its ends is close to deck height.
            Transform bridge = GameObject.Find("Bridge_Ford").transform;
            Vector3 deckSize = bridge.Find("Deck").GetComponent<BlockoutVolume>().Size;
            Vector2 bridgeHalf = new Vector2(deckSize.x * 0.5f + S.BridgeClear, deckSize.z * 0.5f + S.BridgeClear);

            // Wall feet: palisade and old wall lines, for a band of tall grass, weeds and ferns along them.
            Dictionary<Vector2Int, List<Vector3>> wallGrid = new Dictionary<Vector2Int, List<Vector3>>();
            foreach (string wall in new[] { "Palisade", "OldWall" })
            {
                foreach (Vector2 q in LayoutBuilder.Sample(LayoutBuilder.Find(wall), 1f)) Add(wallGrid, q, 0f);
            }

            int blockMask = LayerMask.GetMask("Blockout", "Interior");
            float size = data.size.x, step = size / res;
            int[] count = new int[Specs.Length];

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    Vector2 p = new Vector2(-size * 0.5f + (x + 0.5f) * step, -size * 0.5f + (z + 0.5f) * step);
                    int ax = Mathf.Min(alphaRes - 1, x * alphaRes / res), az = Mathf.Min(alphaRes - 1, z * alphaRes / res);
                    float grass = alpha[az, ax, S.Grass], meadow = alpha[az, ax, S.GrassDark], forest = alpha[az, ax, S.Forest];
                    float bare = alpha[az, ax, S.Dirt] + alpha[az, ax, S.Cobble] + alpha[az, ax, S.Gravel] + alpha[az, ax, S.Rock] + alpha[az, ax, S.Scorched];
                    Vector3 onBridge = bridge.InverseTransformPoint(new Vector3(p.x, bridge.position.y, p.y));
                    if (Mathf.Abs(onBridge.x) < bridgeHalf.x && Mathf.Abs(onBridge.z) < bridgeHalf.y) continue;
                    if (FieldRows.CropAt(p, false, out TownLayoutData.Crop crop) && crop == TownLayoutData.Crop.Wheat)
                    {
                        layers[(int)Kind.Wheat][z, x] = S.WheatStraw;
                        if (random.NextDouble() < WheatEarChance) layers[(int)Kind.WheatEar][z, x] = 1;
                        continue;
                    }

                    float riverDistance = NearestEdge(riverGrid, p) + riverHalf; // distance to the centreline

                    // Reeds on the river's banks.
                    if (riverDistance > riverHalf - 0.6f && riverDistance < riverHalf + S.RiverReedBand)
                    {
                        if (random.NextDouble() < 0.55) layers[(int)Kind.Reeds][z, x] = 1;
                        continue;
                    }

                    if (riverDistance < riverHalf + 0.4f) continue;
                    if (bare > 0.45f)
                    {
                      
                        if (alpha[az, ax, S.Cobble] > 0.4f || alpha[az, ax, S.Scorched] > 0.3f || NearestEdge(roadGrid, p) < 0.2f) continue;
                        float h = terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
                        Vector3 f = new Vector3(p.x, h, p.y);
                        if (Physics.CheckBox(f + Vector3.up * 1.1f, new Vector3(step * 0.5f, 1f, step * 0.5f), Quaternion.identity, blockMask, QueryTriggerInteraction.Ignore)) continue;
                        if (!Physics.CheckSphere(f + Vector3.up * 0.8f, S.BareFootBand, blockMask, QueryTriggerInteraction.Ignore)) continue;
                    
                        if (random.NextDouble() < 0.14) layers[(int)Kind.Clump][z, x] = 1;
                        if (random.NextDouble() < 0.1) layers[(int)Kind.Weeds][z, x] = 1;
                        continue;
                    }

                    float roadEdge = NearestEdge(roadGrid, p);

                    if (roadEdge < 0.2f) continue;
                    float height = terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
                    Vector3 foot = new Vector3(p.x, height, p.y);
                    if (Physics.CheckBox(foot + Vector3.up * 1.1f, new Vector3(step * 0.5f, 1f, step * 0.5f), Quaternion.identity, blockMask, QueryTriggerInteraction.Ignore)) continue;
                    bool nearBuilding = Physics.CheckSphere(foot + Vector3.up * 0.8f, S.BuildingBand, blockMask, QueryTriggerInteraction.Ignore);
                    float noise = Mathf.PerlinNoise(p.x * 0.09f + 17f, p.y * 0.09f + 3f);

        
                    float wallDistance = NearestEdge(wallGrid, p);
                    if (wallDistance < S.WallFootBand)
                    {
                        float near = 1f - wallDistance / S.WallFootBand;
                        if (random.NextDouble() < 0.35 + 0.35 * near) layers[(int)Kind.Clump][z, x] = 1;
                        if (random.NextDouble() < 0.3 + 0.3 * near) layers[(int)Kind.Weeds][z, x] = 1;
                        if (random.NextDouble() < 0.12 + 0.2 * near) layers[(int)Kind.Fern][z, x] = 1;
                        if (random.NextDouble() < 0.03) layers[(int)Kind.Flowers][z, x] = 1;
                        layers[(int)Kind.Grass][z, x] = 2;
                        continue;
                    }

                    // Undergrowth at tree feet; thicker on the forest floor, lighter on open grass.
                    float treeDistance = NearestEdge(treeGrid, p);
                    if (treeDistance < S.TreeBaseBand)
                    {
                        float near = 1f - treeDistance / S.TreeBaseBand;
                        if (random.NextDouble() < 0.25 + 0.4 * near) layers[(int)Kind.Clump][z, x] = 1;
                        if (random.NextDouble() < 0.2 + 0.35 * near) layers[(int)Kind.Weeds][z, x] = 1;
                        if (random.NextDouble() < (forest > 0.5f ? 0.45 : 0.18) * (0.5 + near)) layers[(int)Kind.Fern][z, x] = 1;
                        if (meadow > 0.5f && random.NextDouble() < 0.08) layers[(int)Kind.Flowers][z, x] = 1;
                        layers[(int)Kind.Grass][z, x] = forest > 0.5f ? 1 : 2;
                        continue;
                    }

                    // Weeds and tall grass at building bases and road edges (L2, L7).
                    if (nearBuilding || roadEdge < S.RoadEdgeBand)
                    {
                        if (random.NextDouble() < 0.42) layers[(int)Kind.Weeds][z, x] = 1;
                        if (random.NextDouble() < 0.5) layers[(int)Kind.Clump][z, x] = 1;
                        layers[(int)Kind.Grass][z, x] = 1;
                        continue;
                    }

                    // S.Forest floor: ferns, little grass.
                    if (forest > 0.5f)
                    {
                        if (random.NextDouble() < 0.22 * forest) layers[(int)Kind.Fern][z, x] = 1;
                        continue;
                    }

                    // Open ground: dense cheap grass shaped by noise; flowers in the meadow paint; clumps sparse.
                    float g = (grass + meadow) * Mathf.SmoothStep(0.2f, 0.9f, noise);
                    layers[(int)Kind.Grass][z, x] = Mathf.RoundToInt(g * 2.4f);
                    if (meadow > 0.5f && noise > 0.62f && random.NextDouble() < 0.05) layers[(int)Kind.Flowers][z, x] = 1;
                    if (random.NextDouble() < 0.06 * g) layers[(int)Kind.Clump][z, x] = 1;
                }
            }

            for (int i = 0; i < Specs.Length; i++)
            {
                data.SetDetailLayer(0, 0, i, layers[i]);
                foreach (int v in layers[i]) count[i] += v;
            }

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            EditorSceneManager.SaveScene(terrain.gameObject.scene);
            string summary = "";
            for (int i = 0; i < Specs.Length; i++) summary += Specs[i].Kind + "=" + count[i] + " ";
            GameLog.Log("Details scattered: " + summary + "; scene saved.", LogGroup);
        }

        private static void Add(Dictionary<Vector2Int, List<Vector3>> grid, Vector2 point, float half)
        {
            Vector2Int key = new Vector2Int(Mathf.FloorToInt(point.x / S.GridCell), Mathf.FloorToInt(point.y / S.GridCell));
            if (!grid.TryGetValue(key, out List<Vector3> list)) grid[key] = list = new List<Vector3>();
            list.Add(new Vector3(point.x, point.y, half));
        }

        /// <summary>Distance from p to the nearest sampled edge (centre distance minus half width); far = large.</summary>
        private static float NearestEdge(Dictionary<Vector2Int, List<Vector3>> grid, Vector2 p)
        {
            Vector2Int c = new Vector2Int(Mathf.FloorToInt(p.x / S.GridCell), Mathf.FloorToInt(p.y / S.GridCell));
            float best = 1000f;
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out List<Vector3> list)) continue;
                    foreach (Vector3 q in list) best = Mathf.Min(best, Vector2.Distance(p, new Vector2(q.x, q.y)) - q.z);
                }
            }

            return best;
        }

        /// <summary>Ripe straw: the grass blades on a plain URP Lit in one straw colour, both faces drawn.</summary>
        private static Material Straw(Color tint)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetColor("_BaseColor", tint); // flat straw: the grass texture is green and would turn any tint olive
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Cull", 0f);
            return m;
        }

        /// <summary>An FK prop as a detail: its URP Lit copy (already instanced), no collider, no shadow.</summary>
        private static GameObject FkVariant(string prefabName)
        {
            string path = VariantFolder + "/DV_" + prefabName + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FkProps + "/" + prefabName + ".prefab"));
            ModelSwap.Remap(instance);
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return variant;
        }

        private static GameObject Variant(string prefabName) => Variant(prefabName, "", Color.clear);

        private static GameObject Variant(string prefabName, string suffix, Color tint)
        {
            string path = VariantFolder + "/DV_" + prefabName + suffix + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(VariantFolder)) AssetDatabase.CreateFolder("Assets/Game/Prefabs/Vegetation", "Details");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Game/Art/Materials/Synty", "Details");

            GameObject source = null;
            foreach (string guid in AssetDatabase.FindAssets(prefabName + " t:Prefab", new[] { Source }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(p) == prefabName) source = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string copyPath = MaterialFolder + "/" + materials[i].name + suffix + "_Instanced.mat";
                    Material copy = AssetDatabase.LoadAssetAtPath<Material>(copyPath);
                    if (copy == null)
                    {
                        copy = tint == Color.clear ? new Material(materials[i]) { enableInstancing = true } : Straw(tint);
                        AssetDatabase.CreateAsset(copy, copyPath);
                    }

                    materials[i] = copy;
                }

                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // details never cast shadows
            }

            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return variant;
        }
    }
}
