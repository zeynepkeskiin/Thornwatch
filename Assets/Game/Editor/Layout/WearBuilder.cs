using System.Collections.Generic;
using Game.Editor.Scaffold;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// 12.4 "safe, but on the edge": a handful of hand-placed damage stories, each next to the thing it
    /// belongs to. A burnt-out house on the eastern edge with scorched ground; the old wall's collapse
    /// spilling rubble toward the river; stake barricades outside the West Gate; a broken cart left by the
    /// King's Road; ladders and planks at the repaired breach; arrow barrels at the barracks. Anything a
    /// player could bump into is a Prop box (collider, validator); loose bits are dressing. Re-runnable.
    /// </summary>
    public static class WearBuilder
    {
        private static Game.Editor.Layout.Settings.WearBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/WearBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.WearBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.WearBuilderSettings>("WearBuilder");

        private const string LogGroup = "Wear";
        private const string GroupName = "Wear";
        private const string FkPrefabs = "Assets/PolygonFantasyKingdom/Prefabs";

        // Hand-set spots and sizes.
        private static readonly Vector2 BurntHouseNear = new Vector2(64.7f, -55.3f);

        private static Transform _solid, _dressing;
        private static GameObject _prop;
        private static List<List<Vector2>> _roads;
        private static List<float> _roadHalf;
        private static List<Vector2> _river;
        private static float _riverHalf;
        private static System.Random _random;
        private static int _placed, _skipped;

        [MenuItem("Tools/Thornwatch/Layout/R7 Wear And Damage")]
        public static void Build()
        {
            Transform props = GameObject.Find("Props").transform;
            Transform old = props.Find(GroupName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform group = new GameObject(GroupName).transform;
            group.SetParent(props, false);
            _solid = new GameObject("Solid").transform;
            _solid.SetParent(group, false);
            _dressing = new GameObject("Dressing").transform;
            _dressing.SetParent(group, false);
            _prop = BlockoutKit.SingleBoxPrefab("Prop", Vector3.one, BlockoutCategory.Prop);
            _random = new System.Random(1209);
            _placed = 0;
            _skipped = 0;

            _roads = new List<List<Vector2>>();
            _roadHalf = new List<float>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                _roads.Add(LayoutBuilder.Sample(layout, 2f));
                _roadHalf.Add(layout.Width * 0.5f);
            }

            _river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            _riverHalf = LayoutBuilder.Find("River").Width * 0.5f;

            TrampledEarth();
            BurntHouse();
            WallCollapse();
            GateBarricades();
            BrokenCart();
            BreachRepair();
            BarracksArrows();

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            GameLog.Log("Wear placed: " + _placed + " pieces, " + _skipped + " skipped (road or river); scene saved.", LogGroup);
        }

        // ---------------------------------------------------------------- stories

        private static void TrampledEarth()
        {
            TerrainData data = Terrain.activeTerrain.terrainData;
            Vector3 origin = Terrain.activeTerrain.transform.position;
            int res = data.alphamapResolution;
            float cell = data.size.x / res;
            float[,,] maps = data.GetAlphamaps(0, 0, res, res);
            int layers = maps.GetLength(2);
            int painted = 0;
            foreach (BlockoutVolume v in GameObject.Find("Buildings").GetComponentsInChildren<BlockoutVolume>())
            {
                if (v.Category != BlockoutCategory.House && v.Category != BlockoutCategory.Service && v.Category != BlockoutCategory.Military && v.Category != BlockoutCategory.Civic) continue;
                if (v.transform.parent.GetComponentInParent<BlockoutVolume>() != null) continue;
                Transform t = v.transform;
                float hx = v.Size.x * 0.5f, hz = v.Size.z * 0.5f, reach = Mathf.Max(hx, hz) + S.EarthBand;
                Vector2 c = Flat(t.position);
                int x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - reach - origin.x) / cell)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((c.x + reach - origin.x) / cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((c.y - reach - origin.z) / cell)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((c.y + reach - origin.z) / cell));
                for (int iz = z0; iz <= z1; iz++)
                {
                    for (int ix = x0; ix <= x1; ix++)
                    {
                        if (maps[iz, ix, S.CobbleLayer] > 0.4f || maps[iz, ix, S.ScorchedLayer] > 0.3f) continue;
                        Vector2 p = new Vector2(origin.x + (ix + 0.5f) * cell, origin.z + (iz + 0.5f) * cell);
                        Vector3 local = t.InverseTransformPoint(new Vector3(p.x, t.position.y, p.y));
                        float dx = Mathf.Max(0f, Mathf.Abs(local.x) - hx), dz = Mathf.Max(0f, Mathf.Abs(local.z) - hz);
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > S.EarthBand) continue;
                        float near = 1f - Mathf.SmoothStep(0f, 1f, d / S.EarthBand);
                        float patch = Mathf.PerlinNoise(p.x * 0.37f + 11f, p.y * 0.37f + 5f) * 0.6f + Mathf.PerlinNoise(p.x * 0.11f + 3f, p.y * 0.11f + 19f) * 0.55f;
                        float w = Mathf.Clamp01(near * 1.3f - (1f - patch) * 0.75f) * S.EarthStrength;
                        if (w <= maps[iz, ix, S.DirtLayer]) continue;
                        float add = w - maps[iz, ix, S.DirtLayer];
                        for (int l = 0; l < layers; l++) maps[iz, ix, l] *= 1f - add;
                        maps[iz, ix, S.DirtLayer] += add;
                        painted++;
                    }
                }
            }

            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
            GameLog.Log("Trampled earth round buildings: " + painted + " cells.", LogGroup);
        }

        /// <summary>The house nearest the hand-set spot burns out: charred walls without a roof, debris
        /// inside, scorched ground round it. Its box stays as the collider, cut down to the walls' height.</summary>
        private static void BurntHouse()
        {
            BlockoutVolume house = null;
            float best = float.MaxValue;
            foreach (BlockoutVolume v in GameObject.Find("Buildings").GetComponentsInChildren<BlockoutVolume>())
            {
                if (!v.name.StartsWith("Bld_House_")) continue;
                float d = Vector2.Distance(Flat(v.transform.position), BurntHouseNear);
                if (d < best) { best = d; house = v; }
            }

            Transform model = house.transform.GetChild(0);
            for (int i = model.childCount - 1; i >= 0; i--)
            {
                if (model.GetChild(i).name.StartsWith("SyntyModel")) Object.DestroyImmediate(model.GetChild(i).gameObject);
            }

            house.SetSize(new Vector3(house.Size.x, S.BurntHouseHeight, house.Size.z));
            house.name += "_Burnt";
            Transform ruin = new GameObject("SyntyModel_Ruin").transform;
            ruin.SetParent(model, false);
            float x = house.Size.x * 0.5f, z = house.Size.z * 0.5f;
            Piece("Buildings/SM_Prop_Destroyed_House_Piece_05_Burnt", ruin, new Vector3(-x + 0.45f, 0f, -z + 0.4f), 0f, new Vector3(1f, 1f, house.Size.z / 8.4f));
            Piece("Buildings/SM_Prop_Destroyed_House_Piece_06_Burnt", ruin, new Vector3(x - 0.45f, 0f, -z + 0.4f), 0f, Vector3.one);
            Piece("Buildings/SM_Prop_Destroyed_House_Piece_07_Burnt", ruin, new Vector3(-x + 0.4f, 0f, -z + 0.45f), 90f, new Vector3(1f, 1f, house.Size.x / 5.4f * 0.72f));
            Piece("Buildings/SM_Prop_Destroyed_House_Piece_01_Burnt", ruin, new Vector3(x - 0.6f, 0f, z - 0.5f), 180f, Vector3.one);
            Piece("Buildings/SM_Prop_Destroyed_House_Debris_01", ruin, new Vector3(0.8f, 0f, 0.6f), 23.4f, Vector3.one);
            Piece("Buildings/SM_Prop_Destroyed_House_Debris_02", ruin, new Vector3(-1.7f, 0f, -1.3f), -61.8f, Vector3.one * 0.86f);
            _placed += 6;

            // Spilled outside: a charred beam pile and a burn pit by the wall that fell outward.
            Vector2 c = Flat(house.transform.position);
            Vector2 outward = Flat(house.transform.right);
            Dressing("Environments/SM_Env_Ground_Crater_01", c + outward * (x + 1.9f), (float)_random.NextDouble() * 360f, Vector3.zero, 1.3f, 0.12f);
            Dressing("Props/SM_Prop_Ground_Logs_01", c + outward * (x + 1.4f) + Flat(house.transform.forward) * 2.3f, 37.2f, new Vector3(0f, 0f, 4f), 1f, 0.05f);
            Scorch(c, Mathf.Max(x, z) + S.ScorchMargin);
        }

        /// <summary>The old wall's crumbled end: rubble heaps fanning from the last ruin toward the river.</summary>
        private static void WallCollapse()
        {
            List<Transform> ruins = new List<Transform>();
            foreach (Transform t in GameObject.Find("Buildings").GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("Wall_Old_Ruin_")) ruins.Add(t);
            }

            ruins.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            Vector2 end = Flat(ruins[ruins.Count - 1].position);
            Vector2 dir = (end - Flat(ruins[ruins.Count - 2].position)).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            for (int i = 1; i <= 3; i++)
            {
                Vector2 p = end + dir * (S.RubbleStep * i) + side * (((float)_random.NextDouble() * 2f - 1f) * 1.4f);
                Solid("Wear_Rubble_" + i, "Castle/SM_Bld_Castle_DestroyedWall_RubblePile_01", p, Yaw(dir) + (float)_random.NextDouble() * 40f - 20f, Vector3.zero, 1f - i * 0.12f);
            }

            for (int i = 0; i < 9; i++)
            {
                Vector2 p = end + dir * (2f + (float)_random.NextDouble() * 9f) + side * (((float)_random.NextDouble() * 2f - 1f) * 4.3f);
                Dressing("Environments/SM_Env_Rock_Chunk_0" + (1 + _random.Next(3)), p, (float)_random.NextDouble() * 360f, Vector3.zero, Mathf.Lerp(0.6f, 1.2f, (float)_random.NextDouble()), 0.1f);
            }
        }

        /// <summary>Stake barricades in two staggered lines either side of the West Gate road, outside.</summary>
        private static void GateBarricades()
        {
            Transform gate = GameObject.Find("Gate_West").transform;
            Vector2 g = Flat(gate.position);
            Vector2 outside = g.normalized; // away from the plaza origin
            Vector2 right = new Vector2(-outside.y, outside.x);
            int n = 0;
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 3; k++)
                {
                    Vector2 p = g + outside * (3.7f + k * 2.6f) + right * s * (6.4f + k * 1.3f + (float)_random.NextDouble() * 0.6f);
                    Solid("Wear_Barricade_W_" + (++n), "Props/BattleGround/SM_Prop_Spike_Fortification_0" + (1 + _random.Next(3)), p, Yaw(outside) + s * (12f + (float)_random.NextDouble() * 9f), Vector3.zero, 1.15f);
                }
            }

            Vector2 inside = g - outside * 4.6f + right * 5.1f;
            Solid("Wear_ArrowBarrel_W", "Props/SM_Prop_Barrel_Arrows_01", inside, (float)_random.NextDouble() * 360f, Vector3.zero, 1f);
        }

        /// <summary>A damaged cart left on the King's Road verge outside the South Gate, its load spilled.</summary>
        private static void BrokenCart()
        {
            List<Vector2> road = LayoutBuilder.Sample(LayoutBuilder.Find("Road_KingsRoad"), 1f);
            Vector2 gate = Flat(GameObject.Find("Gate_South").transform.position);
            Vector2 target = gate + (gate - Vector2.zero).normalized * S.CaravanOut;
            int bestIndex = 0;
            for (int i = 0; i < road.Count; i++)
            {
                if (Vector2.Distance(road[i], target) < Vector2.Distance(road[bestIndex], target)) bestIndex = i;
            }

            Vector2 on = road[bestIndex];
            Vector2 tangent = (road[Mathf.Min(bestIndex + 1, road.Count - 1)] - road[Mathf.Max(bestIndex - 1, 0)]).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            float half = LayoutBuilder.Find("Road_KingsRoad").Width * 0.5f;
            Vector2 cart = on + normal * (half + S.CartOffRoad);
            Solid("Wear_BrokenCart", "Vehicles/SM_Veh_Cart_Damaged_01", cart, Yaw(tangent) + 13.6f, new Vector3(0f, 0f, 5.8f), 1f);
            Solid("Wear_SpilledCrates", "Props/SM_Prop_Crate_Stack_02", cart + normal * 2.3f - tangent * 1.6f, Yaw(tangent) - 31f, Vector3.zero, 0.9f);
            Dressing("Props/SM_Prop_Barrel_01", cart + normal * 1.2f + tangent * 2.4f, Yaw(tangent) + 70f, new Vector3(90f, 0f, 0f), 1f, -0.32f);
            Dressing("Props/SM_Prop_Ground_Planks_01", cart + normal * 0.9f - tangent * 2.7f, Yaw(tangent) + 8f, Vector3.zero, 1f, 0.03f);
        }

        /// <summary>The repaired breach by the bridge: a ladder against the scaffold, planks and a barrow.</summary>
        private static void BreachRepair()
        {
            Transform scaffold = GameObject.Find("Prop_BreachScaffold").transform;
            Vector2 c = Flat(scaffold.position), along = Flat(scaffold.right), away = -Flat(scaffold.forward);
            Dressing("Props/SM_Prop_Ladder_Tied_01", c + along * 1.2f + away * 0.9f, Yaw(away) + 180f, new Vector3(-14f, 0f, 0f), 1f, 0f);
            Solid("Wear_Barrow", "Vehicles/SM_Veh_Wheelbarrow_01", c + along * 3.4f + away * 2.6f, Yaw(along) + 21f, Vector3.zero, 1f);
            for (int i = 0; i < 4; i++)
            {
                Dressing("Props/SM_Prop_Plank_0" + (1 + _random.Next(3)), c - along * 2.8f + away * (2.1f + i * 0.09f), Yaw(along) + (float)_random.NextDouble() * 8f, Vector3.zero, 1f, -0.02f + i * 0.08f);
            }

            Dressing("Props/SM_Prop_Ground_Planks_02", c + away * 3.6f, Yaw(along) + 4f, Vector3.zero, 1f, 0.03f);
        }

        /// <summary>The garrison is ready: arrow barrels and a weapon rack on the barracks' town side.</summary>
        private static void BarracksArrows()
        {
            BlockoutVolume barracks = GameObject.Find("Bld_BarracksA").GetComponent<BlockoutVolume>();
            Transform t = barracks.transform;
            Vector2 toTown = (-Flat(t.position)).normalized;
            Vector2 front = Vector2.Dot(Flat(t.forward), toTown) > 0f ? Flat(t.forward) : -Flat(t.forward);
            Vector2 along = new Vector2(-front.y, front.x);
            Vector2 c = Flat(t.position) + front * (barracks.Size.z * 0.5f + 2.3f);
            Solid("Wear_WeaponRack", "Props/BattleGround/SM_Prop_Camp_Weapon_Rack_01", c - along * 3.1f, Yaw(front) + 180f, Vector3.zero, 1f);
            Solid("Wear_ArrowBarrel_B1", "Props/SM_Prop_Barrel_Arrows_01", c + along * 2.7f, 33f, Vector3.zero, 1f);
            Solid("Wear_ArrowBarrel_B2", "Props/SM_Prop_Barrel_Arrows_01", c + along * 3.6f + front * 0.6f, 151f, Vector3.zero, 1f);
        }

        // ---------------------------------------------------------------- placing

        private static void Piece(string prefabPath, Transform parent, Vector3 local, float yaw, Vector3 scale)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(Load(prefabPath), parent);
            instance.transform.localPosition = local;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = scale;
            Clean(instance);
        }

        /// <summary>A prop the player can bump into: a Prop box sized to the model, model inside, grounded.</summary>
        private static void Solid(string name, string prefabPath, Vector2 p, float yaw, Vector3 tilt, float scale)
        {
            if (Blocked(p)) { _skipped++; return; }
            GameObject prefab = Load(prefabPath);
            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            probe.transform.localScale = Vector3.one * scale;
            Bounds b = Bounds(probe);
            Object.DestroyImmediate(probe);

            GameObject box = (GameObject)PrefabUtility.InstantiatePrefab(_prop, _solid);
            box.name = name;
            float ground = MeanGround(p, b.size, yaw);
            box.transform.SetPositionAndRotation(new Vector3(p.x, ground, p.y), Quaternion.Euler(0f, yaw, 0f));
            BlockoutVolume volume = box.GetComponent<BlockoutVolume>();
            volume.Configure(new Vector3(Mathf.Max(0.4f, b.size.x), Mathf.Max(0.4f, b.max.y), Mathf.Max(0.4f, b.size.z)), BlockoutCategory.Prop, ground - MinGround(p, b.size, yaw) + 0.4f);
            Transform model = box.transform.GetChild(0);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = "SyntyModel";
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.localPosition = new Vector3(-b.center.x, 0f, -b.center.z);
            instance.transform.localRotation = Quaternion.Euler(tilt);
            model.Find("Box").GetComponent<Renderer>().enabled = false;
            Clean(instance);
            _placed++;
        }

        /// <summary>Loose ground dressing: no collider; sink lowers it into the ground (negative lifts it).</summary>
        private static void Dressing(string prefabPath, Vector2 p, float yaw, Vector3 tilt, float scale, float sink)
        {
            if (Blocked(p)) { _skipped++; return; }
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(Load(prefabPath), _dressing);
            instance.transform.SetPositionAndRotation(new Vector3(p.x, Ground(p) - sink, p.y), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt));
            instance.transform.localScale = Vector3.one * scale;
            Clean(instance);
            _placed++;
        }

        private static bool Blocked(Vector2 p)
        {
            for (int r = 0; r < _roads.Count; r++)
            {
                if (LayoutBuilder.Distance(_roads[r], p, false, out _, out _) < _roadHalf[r] + S.RoadKeep) return true;
            }

            return LayoutBuilder.Distance(_river, p, false, out _, out _) < _riverHalf + 0.6f;
        }

        private static void Clean(GameObject instance)
        {
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            ModelSwap.Remap(instance);
        }

        private static void Scorch(Vector2 centre, float radius)
        {
            TerrainData data = Terrain.activeTerrain.terrainData;
            Vector3 origin = Terrain.activeTerrain.transform.position;
            int res = data.alphamapResolution;
            float cell = data.size.x / res;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((centre.x - radius - origin.x) / cell)), z0 = Mathf.Max(0, Mathf.FloorToInt((centre.y - radius - origin.z) / cell));
            int n = Mathf.CeilToInt(radius * 2f / cell) + 1;
            n = Mathf.Min(n, res - Mathf.Max(x0, z0));
            float[,,] maps = data.GetAlphamaps(x0, z0, n, n);
            int layers = maps.GetLength(2);
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    Vector2 p = new Vector2(origin.x + (x0 + ix + 0.5f) * cell, origin.z + (z0 + iz + 0.5f) * cell);
                    float ragged = radius * (0.78f + 0.3f * Mathf.PerlinNoise(p.x * 0.31f, p.y * 0.31f));
                    float w = S.ScorchStrength * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ragged * S.ScorchCore, ragged, Vector2.Distance(p, centre)))); // full inside the core, fading to the ragged edge
                    if (w <= 0f) continue;
                    for (int l = 0; l < layers; l++) maps[iz, ix, l] *= 1f - w;
                    maps[iz, ix, S.ScorchedLayer] += w;
                }
            }

            data.SetAlphamaps(x0, z0, maps);
            EditorUtility.SetDirty(data);
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject Load(string prefabPath) => AssetDatabase.LoadAssetAtPath<GameObject>(FkPrefabs + "/" + prefabPath + ".prefab");

        private static Bounds Bounds(GameObject instance)
        {
            Bounds b = new Bounds();
            bool init = false;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
            {
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
            }

            return b;
        }

        private static float Ground(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        }

        private static float MeanGround(Vector2 p, Vector3 size, float yaw)
        {
            float sum = 0f;
            foreach (Vector2 c in Corners(p, size, yaw)) sum += Ground(c);
            return sum / 4f;
        }

        private static float MinGround(Vector2 p, Vector3 size, float yaw)
        {
            float min = float.MaxValue;
            foreach (Vector2 c in Corners(p, size, yaw)) min = Mathf.Min(min, Ground(c));
            return min;
        }

        private static IEnumerable<Vector2> Corners(Vector2 p, Vector3 size, float yaw)
        {
            Vector2 right = Dir(yaw + 90f) * size.x * 0.5f, forward = Dir(yaw) * size.z * 0.5f;
            yield return p - right - forward;
            yield return p + right - forward;
            yield return p + right + forward;
            yield return p - right + forward;
        }

        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        private static Vector2 Dir(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
    }
}
