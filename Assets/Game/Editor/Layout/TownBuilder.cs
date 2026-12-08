using System.Collections.Generic;
using Game.Editor.Scaffold;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor.Layout
{
    /// <summary>
    /// R3 (PLAN.md 12.3–12.3c): builds the town on the layout splines. Hand-picked anchors first
    /// (tower, services and stalls around the square, inn, garrison, chapel, granary, mill), then houses
    /// along every street and lane, facing it, detached with 5.2–7.9 m gaps (pairs touch only along main
    /// streets). Walls and palisade follow their splines in short turning segments; gates, bridge,
    /// blockers, exit zones and markers are derived from the splines. Re-runnable while the layout is being
    /// tuned: it clears and rebuilds only what it generated and re-wires the TownSceneManager.
    /// </summary>
    public static class TownBuilder
    {
        private static Game.Editor.Layout.Settings.TownBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/TownBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.TownBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.TownBuilderSettings>("TownBuilder");

        private const string LogGroup = "TownBuilder";

        // Spacing (12.3b).

        // Walls.

        private const float GateOpeningClip = BlockoutKit.GateOpening * 0.5f + 0.2f; // palisade logs are cut back to the opening, so they run into the pylons with no slit

        // Tower and plots.

        // Boundary.

        private struct Plot
        {
            public string Name;
            public Vector2 Centre;
            public Vector2 Size;   // x = frontage, y = depth
            public float Height, Yaw;
            public BlockoutCategory Category;
        }

        private static readonly List<Plot> Placed = new List<Plot>();
        private static List<List<Vector2>> _roads;
        private static List<float> _roadHalf;
        private static List<Vector2> _boundary, _square, _river;
        private static float _riverHalf;
        private static System.Random _random;
        private static BlockoutPaletteSo _palette;
        private static GameObject _building, _tower, _prop, _wall, _stall, _gate, _bridge, _blocker, _sign, _marker;

        [MenuItem("Tools/Thornwatch/Layout/R3 Build Town On Layout")]
        public static void Build()
        {
            Prepare();
            Clear();

            Transform plaza = Group("Buildings/Plaza"), north = Group("Buildings/North_Garrison"), west = Group("Buildings/West_Thornside");
            Transform east = Group("Buildings/East_Riverside"), south = Group("Buildings/South_Kingsroad"), walls = Group("Buildings/Walls_Gates");
            Transform props = Group("Props/Plaza"), streetProps = Group("Props/Streets"), districtProps = Group("Props/Districts");

            // --- Tower on its rise, quest giver at its foot.
            PlaceBox(_tower, "Tower_Watch", TownLayoutData.TowerCentre, new Vector2(S.TowerWidth, S.TowerWidth), S.TowerHeight, 7.3f, BlockoutCategory.Landmark, plaza, force: true);

            // --- Services around the square: building behind, stall in front, NPC marker under the stall.
            QuestGiverAtTower(props);
            SquareService("Bld_BlacksmithForge", "Blacksmith", 7, 8, 11.6f, 10.3f, 6.2f, BlockoutCategory.Service, plaza, props);
            SquareService("Bld_Armorer", "Armorer", 6, 7, 11.3f, 9.8f, 7.6f, BlockoutCategory.Service, plaza, props);
            SquareService("Bld_Weaponsmith", "Weaponsmith", 5, 6, 12.9f, 10.4f, 8.7f, BlockoutCategory.Service, plaza, props);
            SquareService("Bld_Alchemist", "Alchemist", 1, 2, 11.4f, 10.2f, 8.3f, BlockoutCategory.Service, plaza, props);
            SquareService("Bld_Storehouse", "Storage", 2, 3, 13.1f, 10.6f, 6.9f, BlockoutCategory.Service, plaza, props);
            SquareService("Bld_CustomsHouse", null, 0, 1, 12.6f, 9.7f, 7.9f, BlockoutCategory.Military, plaza, props, stall: false);
            GameObject inn = PlaceInn(plaza);

            // --- Square props: the fountain circle (teleport arrival) in the middle, two market stalls off the
            // spawn sightlines, waystone.
            PlaceFountainCircle(props);
            PlaceStall("Prop_MarketStall_1", new Vector2(-12.6f, 14.3f), new Vector3(4.3f, 3.1f, 2.9f), 21.7f, props);
            PlaceStall("Prop_MarketStall_2", new Vector2(13.4f, -16.8f), new Vector3(3.8f, 2.9f, 3.2f), -33.4f, props);
            Vector2 spawn = TownLayoutData.CourtCentre + new Vector2(-1.9f, 3.6f);
            float spawnYaw = Yaw(Vector2.zero + new Vector2(-1.3f, 4.7f) - spawn);

            // --- District anchors (hand-placed; numbers chosen on the map).
            PlaceBox(_building, "Bld_BarracksA", new Vector2(-36.4f, 54.9f), new Vector2(21.4f, 11.8f), 7.1f, -12.6f, BlockoutCategory.Military, north);
            PlaceBox(_building, "Bld_BarracksB", new Vector2(43.1f, 41.7f), new Vector2(17.3f, 10.9f), 6.8f, 31.4f, BlockoutCategory.Military, north);
            PlaceBox(_building, "Bld_Chapel", new Vector2(-66.9f, 40.6f), new Vector2(7.9f, 12.6f), 9.1f, 8.4f, BlockoutCategory.Civic, west);
            PlaceBox(_tower, "Bld_Chapel_Spire", new Vector2(-67.9f, 30.4f), new Vector2(3.9f, 3.9f), 16.3f, 8.4f, BlockoutCategory.Civic, west);
            PlaceBox(_building, "Bld_Mill", new Vector2(90.6f, 27.2f), new Vector2(8.3f, 11.6f), 9.7f, -68.9f, BlockoutCategory.Civic, east, force: true);
            PlaceBox(_building, "Bld_FishShed", new Vector2(94.1f, -31.2f), new Vector2(5.8f, 9.6f), 4.1f, 12.7f, BlockoutCategory.Civic, east, force: true);
            PlaceBox(_building, "Bld_Tannery", new Vector2(-48.6f, -46.9f), new Vector2(13.4f, 8.7f), 5.8f, 36.2f, BlockoutCategory.House, west);
            PlaceBox(_building, "Bld_Stable", new Vector2(-19.7f, -69.4f), new Vector2(16.3f, 8.7f), 5.1f, -9.3f, BlockoutCategory.Civic, south);
            PlaceBox(_building, "Bld_Guardhouse_S", new Vector2(-9.3f, -74.6f), new Vector2(8.3f, 7.7f), 5.9f, -9.2f, BlockoutCategory.Military, south);
            PlaceBox(_building, "Bld_TollBooth", new Vector2(24.3f, -77.9f), new Vector2(5.7f, 6.1f), 3.9f, 14.6f, BlockoutCategory.Military, south);

            // --- Houses along every street and lane.
            int houses = FillStreets(Group("Buildings/Houses"));

            // --- Outskirts: farms, huts and fenced fields outside the walls.
            BuildOutskirts(Group("Buildings/Outskirts"), Group("Props/Outskirts"));

            // --- Walls, gates, bridge, boundary.
            BuildOldWall(walls);
            List<GameObject> gates = BuildPalisadeAndGates(walls, streetProps);
            BuildBridgeAndBridgehead(east, walls, streetProps, gates);
            BuildRiverBlockers(Group("Colliders/Blockers_River"));
            List<ExitZone> zones = BuildExits(gates);

            // --- Spawn: face the middle of the six services; step back until they all fit in ±44°.
            AimSpawn(ref spawn, ref spawnYaw);
            PlaceBox(_prop, "Prop_Waystone", spawn - Dir(spawnYaw) * 3.4f, new Vector2(1.2f, 1.2f), 3.1f, spawnYaw, BlockoutCategory.Landmark, props, force: true);

            // --- Markers, settle the ground under every plot, wire the scene manager.
            PlaceMarkers(spawn, spawnYaw, inn);
            SettleTerrain();
            DropToGround();
            FitToGround();
            LevelJetty();
            Wire(zones, inn);

            string rejects = "";
            foreach (KeyValuePair<string, int> kv in RejectCounts) rejects += kv.Key + "=" + kv.Value + " ";
            Finish("Town built on layout: " + Placed.Count + " plots (" + houses + " houses). Rejections: " + rejects);
        }

        // ================================================================ setup

        private static void Prepare()
        {
            Placed.Clear();
            NpcSpots.Clear();
            RejectCounts.Clear();
            _random = new System.Random(S.Seed);
            _palette = BlockoutKit.Palette();
            _building = BlockoutKit.SingleBoxPrefab("Building", Vector3.one * 10f, BlockoutCategory.House);
            _tower = BlockoutKit.SingleBoxPrefab("Tower", new Vector3(8, 14, 8), BlockoutCategory.Wall);
            _prop = BlockoutKit.SingleBoxPrefab("Prop", Vector3.one, BlockoutCategory.Prop);
            _wall = BlockoutKit.SingleBoxPrefab("Wall", new Vector3(20, 5, 1), BlockoutCategory.Wall);
            _stall = BlockoutKit.StallPrefab();
            _gate = BlockoutKit.GatePrefab();
            _bridge = BlockoutKit.BridgePrefab();
            _blocker = BlockoutKit.BlockerPrefab();
            _sign = BlockoutKit.SignpostPrefab();
            _marker = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Markers/Marker.prefab");

            _boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), 2f);
            _square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), 1f);
            _river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            _riverHalf = LayoutBuilder.Find("River").Width * 0.5f;
            _roads = new List<List<Vector2>>();
            _roadHalf = new List<float>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                _roads.Add(LayoutBuilder.Sample(layout, 2f));
                _roadHalf.Add(layout.Width * 0.5f * 1.13f); // the baker lets widths breathe +13%
            }
        }

        private static void Clear()
        {
            string[] groups =
            {
                "Buildings/Plaza", "Buildings/North_Garrison", "Buildings/West_Thornside", "Buildings/East_Riverside", "Buildings/South_Kingsroad",
                "Buildings/Walls_Gates", "Buildings/Houses", "Buildings/Outskirts", "Props/Outskirts", "Props/Plaza", "Props/Streets", "Props/Districts", "Markers",
                "Colliders/Blockers_River", "Colliders/Blockers_Gates", "Gameplay/ExitZones"
            };
            foreach (string path in groups)
            {
                Transform group = Group(path);
                for (int i = group.childCount - 1; i >= 0; i--) Object.DestroyImmediate(group.GetChild(i).gameObject);
            }

            Transform hud = Group("Gameplay").Find("Hud");
            if (hud != null) Object.DestroyImmediate(hud.gameObject);
        }

        // ================================================================ anchors

        private static void SquareService(string building, string npc, int a, int b, float front, float depth, float height, BlockoutCategory category, Transform parent, Transform props, bool stall = true)
        {
            Vector2 pa = TownLayoutData.Square[a], pb = TownLayoutData.Square[b];
            Vector2 mid = (pa + pb) * 0.5f, along = (pb - pa).normalized;
            Vector2 outward = new Vector2(along.y, -along.x);
            if (Vector2.Dot(outward, mid) < 0f) outward = -outward;
            float yaw = Yaw(-outward);
            float stallDepth = stall ? 4.3f : 0f;
            Vector2 centre = mid + outward * (stallDepth + depth * 0.5f + 0.6f);
            Plot plot = TryPlace(building, centre, new Vector2(front, depth), height, yaw, category, slide: along, push: outward);
            if (plot.Name == null) { GameLog.Warning("Could not place " + building + " (" + _reject + ")", LogGroup); return; }
            Spawn(_building, plot, parent);

            Vector2 front2 = plot.Centre - outward * (depth * 0.5f + stallDepth * 0.5f + 0.3f);
            if (stall)
            {
                PlaceStall("Stall_" + npc, front2, new Vector3(Mathf.Min(front - 3.2f, 5.9f), 3.2f, 3.9f), yaw, props);
            }
            else if (npc != null)
            {
                PlaceBox(_prop, "Stall_QuestBoard", front2 + along * 2.6f, new Vector2(2.9f, 0.9f), 2.4f, yaw, BlockoutCategory.Service, props, force: true);
            }

            if (npc != null)
            {
                Vector2 npcPoint = plot.Centre - outward * (depth * 0.5f + (stall ? 2.1f : 1.9f));
                NpcSpots[npc] = new KeyValuePair<Vector2, float>(npcPoint, yaw);
            }
        }

        /// <summary>The tower is the guard tower: the quest giver stands at its foot by a board, facing the square.</summary>
        private static void QuestGiverAtTower(Transform props)
        {
            Vector2 toSquare = (Vector2.zero - TownLayoutData.TowerCentre).normalized;
            float yaw = Yaw(toSquare);
            Vector2 npc = TownLayoutData.TowerCentre + toSquare * (S.TowerWidth * 0.5f + 3.4f);
            PlaceBox(_prop, "Stall_QuestBoard", npc + Dir(yaw + 90f) * 2.3f - toSquare * 0.9f, new Vector2(2.9f, 0.9f), 2.4f, yaw, BlockoutCategory.Service, props, force: true);
            NpcSpots["QuestGiver"] = new KeyValuePair<Vector2, float>(npc, yaw);
        }

        private static readonly Dictionary<string, KeyValuePair<Vector2, float>> NpcSpots = new Dictionary<string, KeyValuePair<Vector2, float>>();

        private static void PlaceStall(string name, Vector2 centre, Vector3 size, float yaw, Transform parent)
        {
            GameObject stall = Instantiate(_stall, name, parent, centre, yaw, Ground(centre, new Vector2(size.x, size.z), yaw));
            BlockoutKit.LayoutStall(stall, size);
            Placed.Add(new Plot { Name = name, Centre = centre, Size = new Vector2(size.x, size.z), Height = size.y, Yaw = yaw, Category = BlockoutCategory.Prop });
        }

        private static GameObject PlaceInn(Transform parent)
        {
            Vector2 pa = TownLayoutData.Square[3], pb = TownLayoutData.Square[4];
            Vector2 mid = (pa + pb) * 0.5f, along = (pb - pa).normalized;
            Vector2 outward = new Vector2(along.y, -along.x);
            if (Vector2.Dot(outward, mid) < 0f) outward = -outward;
            // Sit toward the Bridge Street end of the edge so the court opens wide onto the square.
            Vector2 centre = mid + outward * (8.9f + 1.3f) - along * 2.3f;
            Vector2 toSquare = -outward;
            // Prefab: main door on its local −X face. Turn it so that face looks at the square.
            float yaw = Mathf.Atan2(toSquare.y, -toSquare.x) * Mathf.Rad2Deg;
            Plot plot = TryPlace("Inn_ThornAndTankard", centre, new Vector2(18f, 16f), 4.5f, yaw, BlockoutCategory.Inn, along, outward);
            if (plot.Name == null) { GameLog.Warning("Inn has no clear spot (" + _reject + "); placed at the edge anyway", LogGroup); plot = new Plot { Name = "Inn_ThornAndTankard", Centre = centre, Size = new Vector2(18f, 16f), Height = 4.5f, Yaw = yaw, Category = BlockoutCategory.Inn }; }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlockoutKit.PrefabFolder + "/Inn_ThornAndTankard.prefab");
            GameObject inn = Instantiate(prefab, "Inn_ThornAndTankard", parent, plot.Centre, yaw, Ground(plot.Centre, plot.Size, yaw));
            Placed.Add(plot);
            return inn;
        }

        // ================================================================ houses

        private static int FillStreets(Transform parent)
        {
            int count = 0;
            for (int r = 0; r < _roads.Count; r++)
            {
                List<Vector2> line = _roads[r];
                bool main = _roadHalf[r] > 3.5f;
                foreach (float side in new[] { -1f, 1f })
                {
                    float s = (float)_random.NextDouble() * 4f;
                    float length = PolylineLength(line);
                    while (s < length)
                    {
                        Point(line, s, out Vector2 p, out Vector2 t);
                        Vector2 normal = new Vector2(-t.y, t.x) * side;
                        float front = Range(S.HouseFrontMin, S.HouseFrontMax), depth = Range(S.HouseDepthMin, S.HouseDepthMax);
                        float setback = Range(S.SetbackMin, S.SetbackMax);
                        float yaw = Yaw(-normal) + Range(-S.PlotYawJitter, S.PlotYawJitter);
                        Vector2 centre = p + normal * (_roadHalf[r] + setback + depth * 0.5f);
                        Plot plot = TryPlace("Bld_House_" + (count + 1), centre, new Vector2(front, depth), Range(S.HouseHeightMin, S.HouseHeightMax), yaw, BlockoutCategory.House, Vector2.zero, Vector2.zero);
                        if (plot.Name == null)
                        {
                            s += S.ProbeStep;
                            continue;
                        }

                        Spawn(_building, plot, parent);
                        count++;
                        s += front * 0.5f;

                        // Occasionally a second house shares the wall (main streets only, never more than two).
                        if (main && _random.NextDouble() < S.RowPairChance)
                        {
                            float front2 = Range(S.HouseFrontMin, S.HouseFrontMax);
                            Vector2 along = Dir(plot.Yaw + 90f) * Mathf.Sign(Vector2.Dot(Dir(plot.Yaw + 90f), t));
                            Vector2 c2 = plot.Centre + along * ((front + front2) * 0.5f - 0.15f);
                            Plot pair = TryPlace("Bld_House_" + (count + 1), c2, new Vector2(front2, plot.Size.y), Range(S.HouseHeightMin, S.HouseHeightMax), plot.Yaw, BlockoutCategory.House, Vector2.zero, Vector2.zero, partner: plot.Name);
                            if (pair.Name != null)
                            {
                                Spawn(_building, pair, parent);
                                count++;
                                s += front2;
                            }
                        }

                        s += front * 0.5f + Range(S.GapMin, S.GapMax);
                    }
                }
            }

            return count;
        }

        private static bool OnRoadOrRiver(Plot plot)
        {
            foreach (Plot other in Placed)
            {
                if (Gap(plot, other) < S.FieldClear) return true;
            }

            foreach (Vector2 c in Sample(Corners(plot, 0.6f)))
            {
                if (LayoutBuilder.Distance(_river, c, false, out _, out _) < _riverHalf + 1.5f) return true;
                foreach (TownLayoutData.Field field in TownLayoutData.Fields)
                {
                    if (LayoutBuilder.SignedDistance(field.Polygon, c) < S.FieldClear) return true;
                }
                for (int r = 0; r < _roads.Count; r++)
                {
                    if (LayoutBuilder.Distance(_roads[r], c, false, out _, out _) < _roadHalf[r] + 0.4f) return true;
                }
            }

            return false;
        }

        private static void BuildOutskirts(Transform buildings, Transform props)
        {
            foreach (TownLayoutData.Hut hut in TownLayoutData.Huts)
            {
                if (hut.Name.EndsWith("_Jetty")) { PlaceJetty(hut, props); continue; }
                bool small = hut.Height < 2.6f || hut.Name.Contains("LogPile") || hut.Name.Contains("Jetty") || hut.Name.Contains("Haystack");
                GameObject prefab = small ? _prop : _building;
                BlockoutCategory category = small ? BlockoutCategory.Prop : hut.Name.StartsWith("Post") ? BlockoutCategory.Military : BlockoutCategory.House;
                Plot plot = new Plot { Name = hut.Name, Centre = hut.Centre, Size = hut.Size, Height = hut.Height, Yaw = hut.Yaw, Category = category };
                // Outside the walls only the roads and the river matter; slide off them if needed.
                // Each try is measured from the authored spot (sideways, then back/forth), never accumulated.
                Vector2 origin = plot.Centre;
                for (int k = 0; k < 48 && OnRoadOrRiver(plot); k++)
                {
                    float step = 1.7f * (k / 4 + 1);
                    float angle = hut.Yaw + 90f * (k % 4);
                    plot.Centre = origin + Dir(angle) * step;
                }

                if (OnRoadOrRiver(plot))
                {
                    GameLog.Warning(hut.Name + " found no clear ground near " + origin + "; skipped", LogGroup);
                    continue;
                }

                Spawn(prefab, plot, small ? props : buildings);
            }

            // Field fences (L6): FK rail fences along each outline, one gap for the gate on the side facing
            // the farm; a few panels missing. The lean, sink and variant of each panel are set by ModelSwap.
            foreach (TownLayoutData.Field field in TownLayoutData.Fields)
            {
                Vector2[] ring = field.Outline;
                int gateEdge = 0;
                float gateBest = float.MaxValue;
                for (int e = 0; e < ring.Length; e++)
                {
                    float d = Vector2.Distance((ring[e] + ring[(e + 1) % ring.Length]) * 0.5f, field.GateToward);
                    if (d < gateBest) { gateBest = d; gateEdge = e; }
                }

                for (int e = 0; e < ring.Length; e++)
                {
                    Vector2 a = ring[e], b = ring[(e + 1) % ring.Length];
                    int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / S.FieldFenceSegment));
                    for (int i = 0; i < n; i++)
                    {
                        if (e == gateEdge && i == n / 2) continue; // the gate opening
                        int hash = Hash(field.Name, e, i);
                        if (hash % 100 < S.FieldFenceMissingPercent && i != 0 && i != n - 1) continue; // a fallen panel, never at a corner
                        Vector2 p = Vector2.Lerp(a, b, (float)i / n), q = Vector2.Lerp(a, b, (float)(i + 1) / n);
                        Spawn(_prop, new Plot { Name = "Fence_" + field.Name + "_" + e + "_" + i, Centre = (p + q) * 0.5f, Size = new Vector2(Vector2.Distance(p, q), S.FieldFenceThickness), Height = S.FieldFenceHeight, Yaw = Yaw(q - p) - 90f, Category = BlockoutCategory.Prop }, props);
                    }
                }
            }
        }

        // The fisher's jetty starts on the bank nearest the hut and runs out over the water. It is not a plot:
        // the ground under it must not be levelled (that would fill the river), and its deck height is set
        // after the grounding passes, from the bank top.

        private static GameObject _jetty;
        private static Vector2 _jettyBank;

        private static void PlaceJetty(TownLayoutData.Hut hut, Transform parent)
        {
            Vector2 home = TownLayoutData.Huts[0].Centre;
            foreach (TownLayoutData.Hut h in TownLayoutData.Huts) if (h.Name == hut.Name.Replace("_Jetty", "")) home = h.Centre;
            Vector2 river = Nearest(_river, home);
            Vector2 dir = (river - home).normalized;
            Vector2 edge = river - dir * _riverHalf;
            Vector2 centre = edge + dir * (hut.Size.x * 0.5f - S.JettyOnLand);
            _jettyBank = edge - dir * 1f;
            _jetty = Instantiate(_prop, hut.Name, parent, centre, Yaw(dir) - 90f, Sample(_jettyBank));
            _jetty.GetComponent<BlockoutVolume>().Configure(new Vector3(hut.Size.x, hut.Height, hut.Size.y), BlockoutCategory.Prop, BlockoutKit.DefaultFoundation);
        }

        private static void LevelJetty()
        {
            Vector3 p = _jetty.transform.position;
            p.y = Sample(_jettyBank) + S.JettyAboveBank;
            _jetty.transform.position = p;
            BlockoutVolume volume = _jetty.GetComponent<BlockoutVolume>();
            volume.Configure(volume.Size, volume.Category, p.y - Sample(new Vector2(p.x, p.z)) + 0.4f); // posts down to the river bed
        }

        /// <summary>A stable small number per fence panel, so the same panel is always missing or leaning.</summary>
        public static int Hash(string name, int a, int b)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in name) h = h * 31 + c;
                h = h * 31 + a * 7919;
                h = h * 31 + b * 104729;
                return Mathf.Abs(h);
            }
        }

        // ================================================================ placement rules

        private static Plot TryPlace(string name, Vector2 centre, Vector2 size, float height, float yaw, BlockoutCategory category, Vector2 slide, Vector2 push, string partner = null)
        {
            float[] slides = slide == Vector2.zero ? new[] { 0f } : new[] { 0f, 1.7f, -1.7f, 3.4f, -3.4f, 5.1f, -5.1f, 6.8f, -6.8f, 8.5f, -8.5f };
            float[] pushes = push == Vector2.zero ? new[] { 0f } : new[] { 0f, 1.4f, 2.8f, 4.2f, -1.4f, 5.6f, -2.8f };
            foreach (float pu in pushes)
            {
                foreach (float sl in slides)
                {
                    Plot plot = new Plot { Name = name, Centre = centre + slide * sl + push * pu, Size = size, Height = height, Yaw = yaw, Category = category };
                    if (Fits(plot, partner)) return plot;
                }
            }

            return default;
        }

        private static string _reject;
        private static readonly Dictionary<string, int> RejectCounts = new Dictionary<string, int>();

        private static bool Reject(string why)
        {
            _reject = why;
            string key = why.Split(' ')[0];
            RejectCounts[key] = RejectCounts.TryGetValue(key, out int n) ? n + 1 : 1;
            return false;
        }

        /// <summary>Diagnostics: why would a box of this size fail here (after a Build).</summary>
        public static string Probe(Vector2 centre, Vector2 size, float yaw)
        {
            _reject = "fits";
            Fits(new Plot { Name = "Probe", Centre = centre, Size = size, Height = 6f, Yaw = yaw, Category = BlockoutCategory.House }, null);
            return _reject;
        }

        /// <summary>Nearest fitting spot around an authored anchor position (rings of 1.7 m up to 14.3 m).</summary>
        private static Plot SpiralSearch(string name, Vector2 centre, Vector2 size, float height, float yaw, BlockoutCategory category)
        {
            for (float r = S.SpiralStep; r <= S.SpiralRadius; r += S.SpiralStep)
            {
                int steps = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * r / S.SpiralStep));
                for (int i = 0; i < steps; i++)
                {
                    Vector2 c = centre + Dir(360f * i / steps) * r;
                    Plot plot = new Plot { Name = name, Centre = c, Size = size, Height = height, Yaw = yaw, Category = category };
                    if (Fits(plot, null)) return plot;
                }
            }

            return default;
        }

        private static bool Fits(Plot plot, string partner)
        {
            Vector2[] corners = Corners(plot, 0f);
            foreach (Vector2 c in Sample(corners))
            {
                if (LayoutBuilder.SignedDistance(_boundary, c) > -S.BoundaryMargin) return Reject("boundary");
                if (LayoutBuilder.SignedDistance(_square, c) < 0.4f) return Reject("square");
                if (LayoutBuilder.Distance(_river, c, false, out _, out _) < _riverHalf + 3.1f) return Reject("river");
                for (int r = 0; r < _roads.Count; r++)
                {
                    if (LayoutBuilder.Distance(_roads[r], c, false, out _, out _) < _roadHalf[r] + S.RoadClear) return Reject("road " + r);
                }
            }

            if (Vector2.Distance(plot.Centre, TownLayoutData.CourtCentre) < TownLayoutData.CourtRadius + Mathf.Max(plot.Size.x, plot.Size.y) * 0.5f + 1f) return Reject("court");

            foreach (Plot other in Placed)
            {
                float gap = Gap(plot, other);
                if (other.Name == partner) { if (gap > 0.3f) return Reject("partner"); continue; }
                if (gap < S.GapMin) return Reject("gap " + other.Name);
            }

            return true;
        }

        /// <summary>Smallest distance between two rotated rectangles (0 when they overlap).</summary>
        private static float Gap(Plot a, Plot b)
        {
            Vector2[] ca = Corners(a, 0f), cb = Corners(b, 0f);
            if (Overlap(ca, cb)) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    best = Mathf.Min(best, SegSeg(ca[i], ca[(i + 1) % 4], cb[j], cb[(j + 1) % 4]));
                }
            }

            return best;
        }

        private static bool Overlap(Vector2[] a, Vector2[] b)
        {
            foreach (Vector2[] poly in new[] { a, b })
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector2 edge = poly[(i + 1) % 4] - poly[i];
                    Vector2 axis = new Vector2(-edge.y, edge.x);
                    float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                    foreach (Vector2 p in a) { float d = Vector2.Dot(p, axis); minA = Mathf.Min(minA, d); maxA = Mathf.Max(maxA, d); }
                    foreach (Vector2 p in b) { float d = Vector2.Dot(p, axis); minB = Mathf.Min(minB, d); maxB = Mathf.Max(maxB, d); }
                    if (maxA < minB || maxB < minA) return false;
                }
            }

            return true;
        }

        private static float SegSeg(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            return Mathf.Min(Mathf.Min(PointSeg(a, c, d), PointSeg(b, c, d)), Mathf.Min(PointSeg(c, a, b), PointSeg(d, a, b)));
        }

        private static float PointSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        private static Vector2[] Corners(Plot plot, float grow)
        {
            Vector2 right = Dir(plot.Yaw + 90f), forward = Dir(plot.Yaw);
            float hx = plot.Size.x * 0.5f + grow, hz = plot.Size.y * 0.5f + grow;
            return new[]
            {
                plot.Centre - right * hx - forward * hz, plot.Centre + right * hx - forward * hz,
                plot.Centre + right * hx + forward * hz, plot.Centre - right * hx + forward * hz
            };
        }

        private static IEnumerable<Vector2> Sample(Vector2[] corners)
        {
            for (int i = 0; i < 4; i++)
            {
                yield return corners[i];
                yield return (corners[i] + corners[(i + 1) % 4]) * 0.5f;
            }
        }

        // ================================================================ walls, gates, bridge

        private static void BuildOldWall(Transform parent)
        {
            List<Vector2> line = LayoutBuilder.Sample(LayoutBuilder.Find("OldWall"), 0.5f);
            float length = PolylineLength(line);
            int segments = Mathf.CeilToInt(length / S.OldWallSegment);
            float step = length / segments;
            for (int i = 0; i < segments; i++)
            {
                Point(line, i * step, out Vector2 a, out _);
                Point(line, (i + 1) * step, out Vector2 b, out _);
                Vector2 mid = (a + b) * 0.5f;
                // The east end crumbles toward the river: the last segments step down, one is broken through.
                int fromEnd = segments - 1 - i;
                float height = fromEnd < S.RuinSegments ? S.OldWallHeight * (0.27f + 0.21f * fromEnd) : S.OldWallHeight;
                Plot plot = new Plot { Name = (fromEnd < S.RuinSegments ? "Wall_Old_Ruin_" : "Wall_Old_") + (i + 1), Centre = mid, Size = new Vector2(Vector2.Distance(a, b) + 0.6f, S.OldWallThickness), Height = height, Yaw = Yaw(b - a) - 90f, Category = BlockoutCategory.Wall };
                Spawn(_wall, plot, parent);
            }

            // Towers where the wall bends (the inner knots).
            Vector2[] knots = TownLayoutData.OldWall;
            for (int k = 1; k < knots.Length - 1; k++)
            {
                Vector2 near = Nearest(line, knots[k]);
                Spawn(_tower, new Plot { Name = "Tower_Wall_" + k, Centre = near, Size = new Vector2(S.WallTowerSize, S.WallTowerSize), Height = S.WallTowerHeight, Yaw = Yaw(knots[k + 1] - knots[k - 1]) - 90f, Category = BlockoutCategory.Wall }, parent);
            }

            // The crumbled end gets an invisible top-up so a jump cannot clear it.
            Point(line, length - step * S.RuinSegments * 0.5f, out Vector2 ruinMid, out Vector2 ruinDir);
            PlaceBlocker("Blocker_Wall_Ruins", Group("Colliders/Blockers_Gates"), ruinMid, Yaw(ruinDir) - 90f, new Vector3(step * S.RuinSegments + 1f, S.BlockerHeight + 2f, S.OldWallThickness), 0f);
        }

        private static List<GameObject> BuildPalisadeAndGates(Transform parent, Transform signs)
        {
            List<GameObject> gates = new List<GameObject>();
            List<Vector2> line = LayoutBuilder.Sample(LayoutBuilder.Find("Palisade"), 0.5f);
            Vector2[] gatePoints = { TownLayoutData.GateWest, TownLayoutData.GateSouth };
            string[] gateNames = { "Gate_West", "Gate_South" };
            float length = PolylineLength(line);
            int segments = Mathf.CeilToInt(length / S.PalisadeSegment);
            float step = length / segments;
            for (int i = 0; i < segments; i++)
            {
                Point(line, i * step, out Vector2 a, out _);
                Point(line, (i + 1) * step, out Vector2 b, out _);
                bool open = false;
                foreach (Vector2 g in gatePoints) open |= !ClipAtGate(ref a, ref b, g, Tangent(line, Nearest(line, g)));
                if (open) continue;
                Vector2 mid = (a + b) * 0.5f;
                if (LayoutBuilder.Distance(_river, mid, false, out _, out _) < _riverHalf + 0.6f) continue; // the bank blockers take over
                // A few logs lean: the frontier is not freshly built (12.4).
                Plot plot = new Plot { Name = "Palisade_" + (i + 1), Centre = mid, Size = new Vector2(Vector2.Distance(a, b) + 0.3f, S.PalisadeThickness), Height = S.PalisadeHeight, Yaw = Yaw(b - a) - 90f, Category = BlockoutCategory.Wall };
                GameObject segment = Spawn(_wall, plot, parent);
                if (i % 11 == 7) segment.transform.rotation *= Quaternion.Euler(0f, 0f, 4.6f);
            }

            for (int g = 0; g < gatePoints.Length; g++)
            {
                Vector2 near = Nearest(line, gatePoints[g]);
                Vector2 tangent = Tangent(line, near);
                gates.Add(PlaceGate(gateNames[g], near, Yaw(tangent) - 90f, parent));
            }

            // North-east: the palisade stub from the wall's crumbled end down to the river bank.
            Vector2 wallEnd = TownLayoutData.OldWall[TownLayoutData.OldWall.Length - 1];
            Vector2 bank = Nearest(_river, wallEnd);
            Vector2 toBank = (bank - wallEnd).normalized;
            Vector2 bankTop = bank - toBank * (_riverHalf + 0.3f);
            int stubCount = Mathf.CeilToInt(Vector2.Distance(wallEnd, bankTop) / S.PalisadeSegment);
            for (int i = 0; i < stubCount; i++)
            {
                Vector2 a = Vector2.Lerp(wallEnd, bankTop, (float)i / stubCount), b = Vector2.Lerp(wallEnd, bankTop, (float)(i + 1) / stubCount);
                Spawn(_wall, new Plot { Name = "Palisade_NE_" + (i + 1), Centre = (a + b) * 0.5f, Size = new Vector2(Vector2.Distance(a, b) + 0.3f, S.PalisadeThickness), Height = S.PalisadeHeight, Yaw = Yaw(b - a) - 90f, Category = BlockoutCategory.Wall }, parent);
            }

            return gates;
        }

        /// <summary>Cuts a wall segment back to the gate opening's edges (measured along the wall). False when
        /// the whole segment lies in the opening; a segment far from the gate comes back unchanged.</summary>
        private static bool ClipAtGate(ref Vector2 a, ref Vector2 b, Vector2 gate, Vector2 along)
        {
            float ta = Vector2.Dot(a - gate, along), tb = Vector2.Dot(b - gate, along);
            if (Vector2.Distance((a + b) * 0.5f, gate) > GateOpeningClip + S.PalisadeSegment * 2f) return true;
            bool aIn = Mathf.Abs(ta) < GateOpeningClip, bIn = Mathf.Abs(tb) < GateOpeningClip;
            if (aIn && bIn) return false;
            if (Mathf.Sign(ta) != Mathf.Sign(tb) && !aIn && !bIn) return false; // spans the whole opening
            if (aIn) a = Vector2.Lerp(a, b, Mathf.InverseLerp(ta, tb, Mathf.Sign(tb) * GateOpeningClip));
            if (bIn) b = Vector2.Lerp(a, b, Mathf.InverseLerp(ta, tb, Mathf.Sign(ta) * GateOpeningClip));
            return true;
        }

        private static GameObject PlaceGate(string name, Vector2 centre, float yaw, Transform parent)
        {
            Plot plot = new Plot { Name = name, Centre = centre, Size = new Vector2(BlockoutKit.GateOpening + BlockoutKit.GatePylonWidth * 2f, BlockoutKit.GatePylonWidth), Height = BlockoutKit.GatePylonHeight, Yaw = yaw, Category = BlockoutCategory.Gate };
            Placed.Add(plot);
            return Instantiate(_gate, name, parent, centre, yaw, Ground(centre, plot.Size, yaw));
        }

        private static void BuildBridgeAndBridgehead(Transform east, Transform walls, Transform signs, List<GameObject> gates)
        {
            List<Vector2> street = _roads[RoadIndex("Road_BridgeStreet")];
            Vector2 crossing = Nearest(street, TownLayoutData.BridgeCentre);
            Vector2 riverPoint = Nearest(_river, crossing);
            float half = _riverHalf;
            Vector2 dir = Tangent(street, crossing);
            float length = (half + S.BridgeOverhang) * 2f;

            GameObject bridge = Instantiate(_bridge, "Bridge_Ford", east, riverPoint, Yaw(dir) - 90f, S.BridgeTopY);
            bridge.transform.Find("Deck").GetComponent<BlockoutVolume>().Configure(new Vector3(length, BlockoutKit.BridgeDeckThickness, BlockoutKit.BridgeWidth), BlockoutCategory.Bridge, 0f);
            foreach (string rail in new[] { "Railing_N", "Railing_S" })
            {
                bridge.transform.Find(rail).GetComponent<BlockoutVolume>().Configure(new Vector3(length, BlockoutKit.RailingHeight, BlockoutKit.RailingThickness), BlockoutCategory.Bridge, 0f);
            }

            Vector2 side = new Vector2(-dir.y, dir.x);
            foreach (float s in new[] { -1f, 1f })
            {
                PlaceBlocker(s < 0 ? "Blocker_Bridge_S" : "Blocker_Bridge_N", Group("Colliders/Blockers_River"), riverPoint + side * (s * BlockoutKit.BridgeWidth * 0.5f), Yaw(dir) - 90f,
                    new Vector3(length, S.BlockerHeight, BlockoutKit.RailingThickness), S.BridgeTopY);
            }

            // Bridgehead on the far bank: a small palisade court with the East Gate.
            Vector2 farBank = riverPoint + dir * (half + 0.4f);
            Vector2 gatePoint = farBank + dir * 17.3f;
            float courtHalf = 11.4f;
            Vector2[] ring = { farBank + side * courtHalf, gatePoint + side * courtHalf, gatePoint - side * courtHalf, farBank - side * courtHalf };
            for (int e = 0; e < 3; e++)
            {
                Vector2 a = ring[e], b = ring[e + 1];
                int n = Mathf.CeilToInt(Vector2.Distance(a, b) / S.PalisadeSegment);
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)i / n), q = Vector2.Lerp(a, b, (float)(i + 1) / n);
                    if (e == 1 && !ClipAtGate(ref p, ref q, gatePoint, (ring[2] - ring[1]).normalized)) continue;
                    Vector2 mid = (p + q) * 0.5f;
                    if (LayoutBuilder.Distance(_river, mid, false, out _, out _) < _riverHalf + 0.6f) continue;
                    Spawn(_wall, new Plot { Name = "Palisade_Bridgehead_" + e + "_" + i, Centre = mid, Size = new Vector2(Vector2.Distance(p, q) + 0.3f, S.PalisadeThickness), Height = S.PalisadeHeight, Yaw = Yaw(q - p) - 90f, Category = BlockoutCategory.Wall }, walls);
                }
            }

            gates.Add(PlaceGate("Gate_East", gatePoint, Yaw(dir) - 90f + 90f, walls));
            Spawn(_building, new Plot { Name = "Bld_GuardHut_E", Centre = farBank + dir * 6.2f + side * (courtHalf - 3.4f), Size = new Vector2(4.7f, 4.9f), Height = 3.9f, Yaw = Yaw(dir), Category = BlockoutCategory.Military }, east);
            // A repaired breach: one pale, newer section with a scaffold beside it (12.4).
            Vector2 breach = Vector2.Lerp(ring[2], ring[3], 0.46f);
            Spawn(_prop, new Plot { Name = "Prop_BreachScaffold", Centre = breach - (ring[3] - ring[2]).normalized.Perp() * 1.6f, Size = new Vector2(3.6f, 1.2f), Height = 3.9f, Yaw = Yaw(ring[3] - ring[2]) - 90f, Category = BlockoutCategory.Prop }, Group("Props/Districts"));
        }

        private static void BuildRiverBlockers(Transform parent)
        {
            Vector2 bridge = Nearest(_river, TownLayoutData.BridgeCentre);
            float gapHalf = BlockoutKit.BridgeWidth * 0.5f + 0.2f;
            int index = 0;
            for (int i = 0; i < _river.Count - 1; i++)
            {
                Vector2 a = _river[i], b = _river[i + 1];
                Vector2 dir = (b - a).normalized, normal = new Vector2(-dir.y, dir.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 pa = a + normal * s * (_riverHalf + S.BankOffset), pb = b + normal * s * (_riverHalf + S.BankOffset);
                    Vector2 mid = (pa + pb) * 0.5f;
                    bool townSide = mid.x < (a.x + b.x) * 0.5f;
                    bool inTownRange = townSide ? LayoutBuilder.SignedDistance(_boundary, mid) < 14f : Vector2.Distance(mid, bridge) < 24f;
                    if (!inTownRange) continue;
                    if (Vector2.Distance((a + b) * 0.5f, bridge) < gapHalf) continue;
                    index++;
                    PlaceBlocker("Blocker_River_" + (townSide ? "West_" : "East_") + index, parent, mid, Yaw(pb - pa) - 90f, new Vector3(Vector2.Distance(pa, pb) + 0.8f, S.BlockerHeight, S.BlockerThickness), -1.9f);
                }
            }
        }

        private static List<ExitZone> BuildExits(List<GameObject> gates)
        {
            List<ExitZone> zones = new List<ExitZone>();
            string[] destinations = { "Thornwood (Lv 20–27)", "King's Road — Aldermere", "Greymarch (Lv 28–35)" };
            string[] roadNames = { "Road_ThornStreet", "Road_KingsRoad", "Road_BridgeStreet" };
            Transform exits = Group("Gameplay/ExitZones"), blockers = Group("Colliders/Blockers_Gates"), signs = Group("Props/Streets");
            for (int g = 0; g < gates.Count; g++)
            {
                Vector2 gate = new Vector2(gates[g].transform.position.x, gates[g].transform.position.z);
                List<Vector2> road = _roads[RoadIndex(roadNames[g])];
                Vector2 near = Nearest(road, gate);
                Vector2 outward = Tangent(road, near);
                if (LayoutBuilder.SignedDistance(_boundary, near + outward * 5f) < LayoutBuilder.SignedDistance(_boundary, near - outward * 5f)) outward = -outward;
                if (g == 2) outward = Tangent(road, near).x > 0 ? Tangent(road, near) : -Tangent(road, near);
                Vector2 side = new Vector2(-outward.y, outward.x);

                // Vestibule: the road outside is walkable for ~21 m inside a corridor of blockers.
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 c = gate + outward * (S.VestibuleLength * 0.5f) + side * (s * S.VestibuleHalf);
                    PlaceBlocker("Blocker_Vestibule_" + gates[g].name + (s < 0 ? "_A" : "_B"), blockers, c, Yaw(outward), new Vector3(S.BlockerThickness, S.BlockerHeight + 2f, S.VestibuleLength + 1f), Sample(c) - 1f);
                }

                Vector2 end = gate + outward * S.VestibuleLength;
                PlaceBlocker("Blocker_Vestibule_" + gates[g].name + "_End", blockers, end, Yaw(outward), new Vector3(S.VestibuleHalf * 2f + 1f, S.BlockerHeight + 2f, S.BlockerThickness), Sample(end) - 1f);

                Vector2 zonePoint = gate + outward * S.ExitOffset;
                GameObject zoneObject = new GameObject("ExitZone_" + gates[g].name.Replace("Gate_", ""));
                zoneObject.transform.SetParent(exits, false);
                zoneObject.transform.SetPositionAndRotation(new Vector3(zonePoint.x, Sample(zonePoint) + 2f, zonePoint.y), Quaternion.Euler(0f, Yaw(outward), 0f));
                BoxCollider trigger = zoneObject.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(S.VestibuleHalf * 2f, 4f, 4.3f);
                ExitZone zone = zoneObject.AddComponent<ExitZone>();
                SerializedObject so = new SerializedObject(zone);
                so.FindProperty("_destination").stringValue = destinations[g];
                so.ApplyModifiedPropertiesWithoutUndo();
                zones.Add(zone);

                // Signpost just inside, beside the road, readable when walking out.
                Vector2 signPoint = gate + outward * 4.3f + side * (_roadHalf[RoadIndex(roadNames[g])] + 1.3f);
                GameObject sign = Instantiate(_sign, "Sign_" + gates[g].name.Replace("Gate_", ""), signs, signPoint, Yaw(outward), Sample(signPoint));
                BlockoutKit.SetSignText(sign, destinations[g]);
            }

            return zones;
        }

        // ================================================================ markers, terrain, wiring

        public static readonly Vector2 FountainCentre = new Vector2(4.3f, 1.9f);

        private static void PlaceFountainCircle(Transform props)
        {
            Vector2 toTower = (TownLayoutData.TowerCentre - FountainCentre).normalized;
            float towerYaw = Yaw(toTower);
            PlaceBox(_prop, "Prop_Fountain", FountainCentre, new Vector2(S.FountainBox, S.FountainBox), S.FountainHeight, towerYaw, BlockoutCategory.Landmark, props, force: true);
            for (int i = 0; i < 6; i++)
            {
                float yaw = towerYaw + 30f + i * 60f + (i % 2 == 0 ? 3.7f : -2.9f);
                PlaceBox(_prop, "Prop_RuneStone_" + (i + 1), FountainCentre + Dir(yaw) * S.RuneRing, new Vector2(S.RuneBox, S.RuneBox), S.RuneHeight, yaw, BlockoutCategory.Prop, props, force: true);
            }
        }

        private static void PlaceMarkers(Vector2 spawn, float spawnYaw, GameObject inn)
        {
            Transform parent = Group("Markers");
            Marker("Marker_Plaza", MarkerType.Plaza, Vector2.zero, float.NaN, parent);
            Vector2 toTower = (TownLayoutData.TowerCentre - FountainCentre).normalized;
            Marker("Marker_Fountain", MarkerType.Teleport, FountainCentre + toTower * S.ArrivalRing, Yaw(toTower), parent);
            Marker("Marker_Landmark", MarkerType.Landmark, TownLayoutData.TowerCentre, float.NaN, parent);
            Marker("Marker_Spawn", MarkerType.Spawn, spawn, spawnYaw, parent);
            foreach (KeyValuePair<string, KeyValuePair<Vector2, float>> npc in NpcSpots)
            {
                Marker("Marker_NPC_" + npc.Key, MarkerType.NpcService, npc.Value.Key, npc.Value.Value, parent);
            }

            Transform innT = inn.transform;
            Vector3 door = innT.TransformPoint(new Vector3(-9f - 2.3f, 0f, 2f));
            Marker("Marker_Inn", MarkerType.Inn, new Vector2(door.x, door.z), innT.eulerAngles.y + 90f, parent);
            Marker("Marker_Inn_Interior", MarkerType.InnInterior, new Vector2(innT.position.x, innT.position.z), float.NaN, parent, innT.position.y + 0.2f);

            string[] exits = { "West", "South", "East" };
            foreach (string e in exits)
            {
                Transform zone = Group("Gameplay/ExitZones").Find("ExitZone_" + e);
                Marker("Marker_Exit_" + e, MarkerType.Exit, new Vector2(zone.position.x, zone.position.z), zone.eulerAngles.y, parent);
            }

            Transform bridge = GameObject.Find("Bridge_Ford").transform;
            Marker("Marker_Bridge", MarkerType.Bridge, new Vector2(bridge.position.x, bridge.position.z), float.NaN, parent, S.BridgeTopY);
            Point(_river, PolylineLength(_river) * 0.31f, out Vector2 riverMark, out _);
            Marker("Marker_River", MarkerType.River, riverMark, float.NaN, parent);

            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane) continue;
                List<Vector2> line = LayoutBuilder.Sample(layout, 2f);
                Vector2 p = line[0];
                for (float s = PolylineLength(line) * 0.45f; s < PolylineLength(line); s += 2f)
                {
                    Point(line, s, out p, out _);
                    if (LayoutBuilder.SignedDistance(_boundary, p) < -3f) break;
                }

                string name = layout.name.Replace("Road_", "");
                Marker(layout.Kind == LayoutKind.MainStreet ? "Marker_Street_" + name : "Marker_Alley_" + name, layout.Kind == LayoutKind.MainStreet ? MarkerType.Street : MarkerType.Alley, p, float.NaN, parent);
            }

            GameObject scale = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Markers/ScaleReference.prefab");
            GameObject scaleInstance = (GameObject)PrefabUtility.InstantiatePrefab(scale, parent);
            scaleInstance.name = "Marker_ScaleReference";
            Vector2 sp = spawn + Dir(spawnYaw + 90f) * 6.3f + Dir(spawnYaw) * 2.1f;
            scaleInstance.transform.position = new Vector3(sp.x, Sample(sp), sp.y);
        }

        private static void AimSpawn(ref Vector2 spawn, ref float yaw)
        {
            for (float back = 0f; back <= S.SpawnMaxBack; back += S.SpawnStepBack)
            {
                Vector2 eye = spawn - Dir(yaw) * back;
                float min = float.MaxValue, max = float.MinValue;
                foreach (KeyValuePair<string, KeyValuePair<Vector2, float>> npc in NpcSpots)
                {
                    float a = Yaw(npc.Value.Key - eye);
                    float rel = Mathf.DeltaAngle(yaw, a);
                    min = Mathf.Min(min, rel); max = Mathf.Max(max, rel);
                }

                float centred = yaw + (min + max) * 0.5f;
                if ((max - min) * 0.5f <= S.SpawnHalfView)
                {
                    spawn = eye;
                    yaw = centred;
                    return;
                }
            }

            GameLog.Warning("Spawn cannot see all six services within ±" + S.SpawnHalfView + "°", LogGroup);
        }

        private static void Marker(string name, MarkerType type, Vector2 p, float yaw, Transform parent, float y = float.NaN)
        {
            GameObject marker = (GameObject)PrefabUtility.InstantiatePrefab(_marker, parent);
            marker.name = name;
            marker.transform.SetPositionAndRotation(new Vector3(p.x, float.IsNaN(y) ? Sample(p) : y, p.y), Quaternion.Euler(0f, float.IsNaN(yaw) ? 0f : yaw, 0f));
            SerializedObject so = new SerializedObject(marker.GetComponent<TownMarker>());
            so.FindProperty("_type").enumValueIndex = (int)type;
            so.FindProperty("_showFacing").boolValue = !float.IsNaN(yaw);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Levels the ground under each plot to its mean height, with a soft falloff; raises the tower's knoll.</summary>
        private static void SettleTerrain()
        {
            Terrain terrain = Terrain.activeTerrain;
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            float size = data.size.x, height = data.size.y, baseY = terrain.transform.position.y, step = size / (res - 1);
            float[,] h = data.GetHeights(0, 0, res, res);
            foreach (Plot plot in Placed)
            {
                if (plot.Category == BlockoutCategory.Wall) continue;
                float level = 0f; int n = 0;
                foreach (Vector2 c in Sample(Corners(plot, 0f))) { level += Sample(c); n++; }
                level /= n;
                if (plot.Name == "Tower_Watch") level += TownLayoutData.TowerRise;
                Vector2[] outer = Corners(plot, S.SettleFalloff);
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (Vector2 c in outer) { minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x); minZ = Mathf.Min(minZ, c.y); maxZ = Mathf.Max(maxZ, c.y); }
                Vector2 right = Dir(plot.Yaw + 90f), forward = Dir(plot.Yaw);
                for (int iz = Mathf.Max(0, (int)((minZ + size * 0.5f) / step)); iz <= Mathf.Min(res - 1, (int)((maxZ + size * 0.5f) / step) + 1); iz++)
                {
                    for (int ix = Mathf.Max(0, (int)((minX + size * 0.5f) / step)); ix <= Mathf.Min(res - 1, (int)((maxX + size * 0.5f) / step) + 1); ix++)
                    {
                        Vector2 p = new Vector2(-size * 0.5f + ix * step, -size * 0.5f + iz * step) - plot.Centre;
                        float dx = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(p, right)) - plot.Size.x * 0.5f);
                        float dz = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(p, forward)) - plot.Size.y * 0.5f);
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        float w = 1f - Mathf.SmoothStep(0f, 1f, d / S.SettleFalloff);
                        if (w <= 0f) continue;
                        float target = (level - baseY) / height;
                        h[iz, ix] = Mathf.Lerp(h[iz, ix], target, w);
                    }
                }
            }

            data.SetHeights(0, 0, h);
            EditorUtility.SetDirty(data);
        }

        private static void DropToGround()
        {
            foreach (string path in new[] { "Buildings", "Props" })
            {
                foreach (Transform group in Group(path))
                {
                    foreach (Transform item in group)
                    {
                        if (item.name == "Bridge_Ford") continue;
                        Vector3 p = item.position;
                        p.y = Sample(new Vector2(p.x, p.z)) - (item.name.StartsWith("Wall_Old") || item.name.StartsWith("Palisade") || item.name.StartsWith("Tower_Wall") ? 0.4f : 0f);
                        item.position = p;
                    }
                }
            }

            foreach (Transform marker in Group("Markers"))
            {
                if (marker.name == "Marker_Bridge" || marker.name == "Marker_Inn_Interior") continue;
                Vector3 p = marker.position;
                p.y = Sample(new Vector2(p.x, p.z));
                marker.position = p;
            }

            Transform inn = GameObject.Find("Inn_ThornAndTankard").transform;
            GameObject.Find("Marker_Inn_Interior").transform.position = inn.position + Vector3.up * 0.2f;
        }

        /// <summary>
        /// Every free-standing box sits on its footprint's mean ground height (walls, fences, props) or its
        /// lowest (buildings, already on levelled plots); its foundation reaches 0.4 m below the lowest
        /// corner, so nothing floats and slopes never open a gap.
        /// </summary>
        private static void FitToGround()
        {
            foreach (string path in new[] { "Buildings", "Props" })
            {
                foreach (BlockoutVolume volume in Group(path).GetComponentsInChildren<BlockoutVolume>())
                {
                    Transform t = volume.transform;
                    if (t.parent.GetComponent<BlockoutVolume>() != null || t.parent.GetComponentInParent<BlockoutVolume>() != null) continue;
                    if (t.parent.parent != null && t.parent.parent.parent != null) continue; // a part of a composite prefab
                    float min = float.MaxValue, max = float.MinValue, sum = 0f; int n = 0;
                    for (int ix = -1; ix <= 1; ix++)
                    {
                        for (int iz = -1; iz <= 1; iz++)
                        {
                            Vector3 p = t.TransformPoint(new Vector3(ix * volume.Size.x * 0.5f, 0f, iz * volume.Size.z * 0.5f));
                            float g = Sample(new Vector2(p.x, p.z));
                            min = Mathf.Min(min, g); max = Mathf.Max(max, g); sum += g; n++;
                        }
                    }

                    bool linear = volume.Category == BlockoutCategory.Wall || volume.Category == BlockoutCategory.Prop;
                    Vector3 position = t.position;
                    position.y = linear ? sum / n : min;
                    t.position = position;
                    volume.Configure(volume.Size, volume.Category, Mathf.Max(BlockoutKit.DefaultFoundation, position.y - min + 0.4f));
                }
            }
        }

        private static void Wire(List<ExitZone> zones, GameObject inn)
        {
            ExitHud hud = CreateHud();
            TownSceneManager manager = Object.FindAnyObjectByType<TownSceneManager>();
            SerializedObject so = new SerializedObject(manager);
            so.FindProperty("_spawnPoint").objectReferenceValue = GameObject.Find("Marker_Spawn").transform;
            so.FindProperty("_exitHud").objectReferenceValue = hud;
            SerializedProperty zoneArray = so.FindProperty("_exitZones");
            zoneArray.arraySize = zones.Count;
            for (int i = 0; i < zones.Count; i++) zoneArray.GetArrayElementAtIndex(i).objectReferenceValue = zones[i];
            SerializedProperty interiors = so.FindProperty("_interiors");
            interiors.arraySize = 1;
            interiors.GetArrayElementAtIndex(0).objectReferenceValue = inn.GetComponentInChildren<InteriorVolume>();
            TownRecall recall = manager.GetComponent<TownRecall>();
            if (recall == null) recall = manager.gameObject.AddComponent<TownRecall>();
            SerializedObject recallSo = new SerializedObject(recall);
            recallSo.FindProperty("_arrival").objectReferenceValue = GameObject.Find("Marker_Fountain").transform;
            recallSo.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("_recall").objectReferenceValue = recall;
            so.ApplyModifiedPropertiesWithoutUndo();

            Transform player = GameObject.FindGameObjectWithTag("Player").transform;
            player.position = GameObject.Find("Marker_Spawn").transform.position;
        }

        private static ExitHud CreateHud()
        {
            GameObject canvasObject = new GameObject("Hud");
            canvasObject.transform.SetParent(Group("Gameplay"), false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            GameObject panel = new GameObject("ExitPanel");
            panel.transform.SetParent(canvasObject.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.82f);
            panelRect.sizeDelta = new Vector2(640, 72);
            panel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(panel.transform, false);
            RectTransform labelRect = labelObject.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 34;
            label.color = Color.white;
            panel.SetActive(false);
            ExitHud hud = canvasObject.AddComponent<ExitHud>();
            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("_label").objectReferenceValue = label;
            so.FindProperty("_panel").objectReferenceValue = panel;
            so.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        // ================================================================ helpers

        private static void PlaceBox(GameObject prefab, string name, Vector2 centre, Vector2 size, float height, float yaw, BlockoutCategory category, Transform parent, bool force = false)
        {
            Plot plot = new Plot { Name = name, Centre = centre, Size = size, Height = height, Yaw = yaw, Category = category };
            if (!force)
            {
                plot = TryPlace(name, centre, size, height, yaw, category, Dir(yaw + 90f), -Dir(yaw));
                if (plot.Name == null) plot = SpiralSearch(name, centre, size, height, yaw, category);
                if (plot.Name == null) { GameLog.Warning("Could not place " + name + " near " + centre + " (" + _reject + ")", LogGroup); return; }
            }

            Spawn(prefab, plot, parent);
        }

        private static GameObject Spawn(GameObject prefab, Plot plot, Transform parent)
        {
            GameObject instance = Instantiate(prefab, plot.Name, parent, plot.Centre, plot.Yaw, Ground(plot.Centre, plot.Size, plot.Yaw));
            instance.GetComponent<BlockoutVolume>().Configure(new Vector3(plot.Size.x, plot.Height, plot.Size.y), plot.Category, BlockoutKit.DefaultFoundation + (plot.Category == BlockoutCategory.Wall ? 1.3f : 0f));
            Placed.Add(plot);
            return instance;
        }

        private static GameObject Instantiate(GameObject prefab, string name, Transform parent, Vector2 centre, float yaw, float y)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.SetPositionAndRotation(new Vector3(centre.x, y, centre.y), Quaternion.Euler(0f, yaw, 0f));
            return instance;
        }

        private static void PlaceBlocker(string name, Transform parent, Vector2 centre, float yaw, Vector3 size, float baseY)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(_blocker, parent);
            instance.name = name;
            instance.transform.SetPositionAndRotation(new Vector3(centre.x, baseY + size.y * 0.5f, centre.y), Quaternion.Euler(0f, yaw, 0f));
            BoxCollider collider = instance.GetComponent<BoxCollider>();
            collider.size = size;
            collider.center = Vector3.zero;
        }

        private static float Ground(Vector2 centre, Vector2 size, float yaw)
        {
            float min = float.MaxValue;
            Plot probe = new Plot { Centre = centre, Size = size, Yaw = yaw };
            foreach (Vector2 c in Sample(Corners(probe, 0f))) min = Mathf.Min(min, Sample(c));
            return Mathf.Min(min, Sample(centre));
        }

        private static float Sample(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        }

        private static float Yaw(Vector2 direction) => Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        private static Vector2 Dir(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        private static float Range(float a, float b) => Mathf.Round(Mathf.Lerp(a, b, (float)_random.NextDouble()) * 10f) / 10f;

        private static int RoadIndex(string name)
        {
            int i = 0;
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                if (layout.name == name) return i;
                i++;
            }

            throw new System.ArgumentException("No road " + name);
        }

        private static float PolylineLength(List<Vector2> line)
        {
            float length = 0f;
            for (int i = 0; i < line.Count - 1; i++) length += Vector2.Distance(line[i], line[i + 1]);
            return length;
        }

        private static void Point(List<Vector2> line, float s, out Vector2 point, out Vector2 tangent)
        {
            for (int i = 0; i < line.Count - 1; i++)
            {
                float seg = Vector2.Distance(line[i], line[i + 1]);
                if (s <= seg || i == line.Count - 2)
                {
                    tangent = (line[i + 1] - line[i]).normalized;
                    point = line[i] + tangent * Mathf.Clamp(s, 0f, seg);
                    return;
                }

                s -= seg;
            }

            point = line[0];
            tangent = Vector2.right;
        }

        private static Vector2 Nearest(List<Vector2> line, Vector2 p)
        {
            float best = float.MaxValue;
            Vector2 result = line[0];
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 ab = line[i + 1] - line[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - line[i], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                Vector2 q = line[i] + ab * t;
                float d = Vector2.Distance(p, q);
                if (d < best) { best = d; result = q; }
            }

            return result;
        }

        private static Vector2 Tangent(List<Vector2> line, Vector2 p)
        {
            LayoutBuilder.Distance(line, p, false, out _, out Vector2 direction);
            return direction;
        }

        private static Transform Group(string path)
        {
            string[] parts = path.Split('/');
            Transform current = null;
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == parts[0]) current = root.transform;
            }

            for (int i = 1; i < parts.Length; i++)
            {
                Transform child = current.Find(parts[i]);
                if (child == null)
                {
                    child = new GameObject(parts[i]).transform;
                    child.SetParent(current, false);
                }

                current = child;
            }

            return current;
        }

        private static void Finish(string message)
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GameLog.Log(message + " Scene saved.", LogGroup);
        }
    }

    internal static class Vector2Extensions
    {
        public static Vector2 Perp(this Vector2 v) => new Vector2(-v.y, v.x);
    }
}
