using System.Collections.Generic;
using System.Text;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Validation
{
    /// <summary>
    /// Runs the automatable checks of PLAN.md section 7 against the open scene and prints a pass/fail
    /// table. Read-only: it never changes the scene. Checks are added stage by stage.
    /// </summary>
    public static class TownValidator
    {
        private const string LogGroup = "Validate";
        private const int RequiredNpcCount = 6;
        private const int MinimumExitCount = 2;
        private const int MinimumPaintedLayers = 4;
        // A layer counts as painted when it covers at least this share of the terrain.
        private const float PaintedLayerMinShare = 0.001f;

        private static readonly string[] RootGroups = { "Terrain", "Buildings", "Props", "Vegetation", "Lighting", "Markers" };

        private static readonly string[] RequiredMarkers =
        {
            "Marker_Plaza", "Marker_Landmark", "Marker_Spawn", "Marker_NPC_QuestGiver", "Marker_NPC_Blacksmith",
            "Marker_NPC_Armorer", "Marker_NPC_Weaponsmith", "Marker_NPC_Alchemist", "Marker_NPC_Storage", "Marker_Inn",
            "Marker_Exit_South", "Marker_Exit_West", "Marker_Exit_East", "Marker_River", "Marker_Bridge",
            "Marker_ScaleReference"
        };

        // A3: free-ground grid over the square and the court (PLAN 4.5), 1 m cells, a 1.8 m capsule each.
        private const float SquareMinX = -40f, SquareMaxX = 40f, SquareMinZ = -62f, SquareMaxZ = 40f;
        private const float CellSize = 1f, CellProbeHeight = 1.8f, RequiredFreeArea = 2140f;
        private static readonly Vector2 SquareFloodStart = new Vector2(0f, -10f);

        // A4 / A5 (PLAN section 7).
        private const float LandmarkHeightRatio = 2f, LandmarkUpperThird = 2f / 3f, EyeHeight = 1.7f, TargetHeight = 1.6f, SightMaxAngle = 45f;
        private const string LandmarkName = "Tower_Watch";
        private const float ExitInnerOffset = 15.3f, LaneSampleStep = 12f, LandmarkViewShare = 0.6f;

        private static readonly string[] SightTargets =
        {
            "Marker_Plaza", "Marker_NPC_QuestGiver", "Marker_NPC_Blacksmith", "Marker_NPC_Armorer",
            "Marker_NPC_Weaponsmith", "Marker_NPC_Alchemist", "Marker_NPC_Storage"
        };

        private struct Result
        {
            public string Id;
            public bool Pass;
            public string Detail;
        }

        [MenuItem("Tools/Thornwatch/Validate Town")]
        public static bool Validate()
        {
            List<Result> results = new List<Result>
            {
                CheckMarkers(),
                CheckRootGroups(),
                CheckTerrainPaint(),
                CheckSquareSpace(),
                CheckLandmark(),
                CheckSpawnSightlines(),
                CheckColliders(),
                CheckPlacement(),
                CheckFloatingModels()
            };

            bool allPass = true;
            StringBuilder table = new StringBuilder("Validate Town — " + EditorSceneManager.GetActiveScene().name + "\n");
            foreach (Result result in results)
            {
                allPass &= result.Pass;
                table.Append(result.Pass ? "PASS " : "FAIL ").Append(result.Id).Append("  ").Append(result.Detail).Append('\n');
            }

            if (allPass)
            {
                GameLog.Log(table.ToString(), LogGroup);
            }
            else
            {
                GameLog.Error(table.ToString(), LogGroup);
            }

            return allPass;
        }

     
        private const float FloatGap = 0.35f;

        private static Result CheckFloatingModels()
        {
            Terrain terrain = Terrain.activeTerrain;
            List<Bounds> boxes = new List<Bounds>();
            List<string> names = new List<string>();
            List<Transform> roots = new List<Transform> { GameObject.Find("Buildings").transform, GameObject.Find("Props").transform };
            GameObject edges = GameObject.Find("WorldEdge/Edges");
            if (edges != null) roots.Add(edges.transform);
            foreach (Transform root in roots)
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || t.GetComponent<BlockoutVolume>() != null) continue;
                    Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0 || renderers[0].GetComponentInParent<TMPro.TMP_Text>() != null) continue;
                    Bounds b = renderers[0].bounds;
                    foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                    boxes.Add(b);
                    BlockoutVolume owner = t.GetComponentInParent<BlockoutVolume>();
                    names.Add((owner != null ? owner.name : t.parent.name) + "/" + t.name);
                }
            }

            List<string> floating = new List<string>();
            for (int i = 0; i < boxes.Count; i++)
            {
                Bounds b = boxes[i];
                float ground = float.MaxValue;
                foreach (Vector3 p in new[] { b.center, new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.max.z) })
                {
                    ground = Mathf.Min(ground, terrain.SampleHeight(p) + terrain.transform.position.y);
                }

                if (b.min.y - ground <= FloatGap) continue;
                bool supported = false;
                for (int j = 0; j < boxes.Count && !supported; j++)
                {
                    if (j == i) continue;
                    Bounds o = boxes[j];
                    bool overlap = o.min.x < b.max.x && o.max.x > b.min.x && o.min.z < b.max.z && o.max.z > b.min.z;
                    supported = overlap && o.min.y < b.min.y && o.max.y >= b.min.y - FloatGap;
                }

                if (!supported) floating.Add(names[i] + " +" + (b.min.y - ground).ToString("0.0"));
            }

            return new Result
            {
                Id = "A19 floating",
                Pass = floating.Count == 0,
                Detail = boxes.Count + " model pieces" + (floating.Count > 0 ? "; " + floating.Count + " in the air: " + string.Join("; ", floating.GetRange(0, Mathf.Min(16, floating.Count))) : "; all resting on ground or on another piece")
            };
        }

        private static Result CheckMarkers()
        {
            TownMarker[] markers = Object.FindObjectsByType<TownMarker>(FindObjectsSortMode.None);
            HashSet<string> names = new HashSet<string>();
            int npcs = 0, exits = 0;
            foreach (TownMarker marker in markers)
            {
                names.Add(marker.name);
                if (marker.Type == MarkerType.NpcService) npcs++;
                if (marker.Type == MarkerType.Exit) exits++;
            }

            List<string> missing = new List<string>();
            foreach (string required in RequiredMarkers)
            {
                if (!names.Contains(required))
                {
                    missing.Add(required);
                }
            }

            bool pass = missing.Count == 0 && npcs == RequiredNpcCount && exits >= MinimumExitCount;
            return new Result
            {
                Id = "A1 markers",
                Pass = pass,
                Detail = markers.Length + " markers, " + npcs + " NPC, " + exits + " exits" +
                         (missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "")
            };
        }

        private static Result CheckRootGroups()
        {
            HashSet<string> roots = new HashSet<string>();
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                roots.Add(root.name);
            }

            List<string> missing = new List<string>();
            foreach (string group in RootGroups)
            {
                if (!roots.Contains(group))
                {
                    missing.Add(group);
                }
            }

            return new Result { Id = "A2 groups", Pass = missing.Count == 0, Detail = missing.Count == 0 ? "all present" : "missing: " + string.Join(", ", missing) };
        }

        private static Result CheckTerrainPaint()
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                return new Result { Id = "A15 terrain", Pass = false, Detail = "no terrain" };
            }

            TerrainData data = terrain.terrainData;
            int res = data.alphamapResolution;
            float[,,] maps = data.GetAlphamaps(0, 0, res, res);
            int painted = 0;
            StringBuilder shares = new StringBuilder();
            for (int l = 0; l < data.alphamapLayers; l++)
            {
                double sum = 0;
                for (int z = 0; z < res; z++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        sum += maps[z, x, l];
                    }
                }

                float share = (float)(sum / (res * res));
                if (share >= PaintedLayerMinShare) painted++;
                shares.Append(data.terrainLayers[l].name).Append(' ').Append((share * 100f).ToString("F1")).Append("% ");
            }

            return new Result
            {
                Id = "A15 terrain",
                Pass = painted >= MinimumPaintedLayers,
                Detail = "heightmap " + data.heightmapResolution + ", " + painted + " painted layers: " + shares
            };
        }

        private static int SightMask()
        {
            return ~LayerMask.GetMask("PlayerBlocker", "Player", "Ignore Raycast");
        }

        private static Result CheckSquareSpace()
        {
            Physics.SyncTransforms();
            int mask = LayerMask.GetMask("Default", "Blockout", "Interior");
            int width = Mathf.RoundToInt((SquareMaxX - SquareMinX) / CellSize);
            int depth = Mathf.RoundToInt((SquareMaxZ - SquareMinZ) / CellSize);
            bool[,] free = new bool[width, depth];
            Terrain terrain = Terrain.activeTerrain;
            List<Vector2> squarePolygon = Game.Editor.Layout.LayoutBuilder.Sample(Game.Editor.Layout.LayoutBuilder.Find("Square"), CellSize);
            for (int ix = 0; ix < width; ix++)
            {
                for (int iz = 0; iz < depth; iz++)
                {
                    Vector3 c = new Vector3(SquareMinX + (ix + 0.5f) * CellSize, 0f, SquareMinZ + (iz + 0.5f) * CellSize);
                    c.y = terrain.SampleHeight(c) + terrain.transform.position.y + CellProbeHeight * 0.5f + 0.05f;
                    Vector2 flat = new Vector2(c.x, c.z);
                    bool onSquare = Game.Editor.Layout.LayoutBuilder.Inside(squarePolygon, flat) || Vector2.Distance(flat, Game.Editor.Layout.TownLayoutData.CourtCentre) < Game.Editor.Layout.TownLayoutData.CourtRadius;
                    free[ix, iz] = onSquare && !Physics.CheckBox(c, new Vector3(CellSize * 0.5f, CellProbeHeight * 0.5f, CellSize * 0.5f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
                }
            }

            // Flood fill from a free cell south of the well: the contiguous open ground.
            int sx = Mathf.FloorToInt((SquareFloodStart.x - SquareMinX) / CellSize), sz = Mathf.FloorToInt((SquareFloodStart.y - SquareMinZ) / CellSize);
            bool[,] seen = new bool[width, depth];
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(sx, sz));
            seen[sx, sz] = true;
            int count = 0;
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                if (!free[cell.x, cell.y]) continue;
                count++;
                foreach (Vector2Int step in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    Vector2Int next = cell + step;
                    if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= depth || seen[next.x, next.y]) continue;
                    seen[next.x, next.y] = true;
                    queue.Enqueue(next);
                }
            }

            float area = count * CellSize * CellSize;
            return new Result { Id = "A3 square", Pass = area >= RequiredFreeArea, Detail = area.ToString("0") + " m² contiguous free ground on square + court (need " + RequiredFreeArea + ")" };
        }

        private static Result CheckLandmark()
        {
            GameObject tower = GameObject.Find(LandmarkName);
            if (tower == null) return new Result { Id = "A4 landmark", Pass = false, Detail = LandmarkName + " missing" };

            BlockoutVolume towerVolume = tower.GetComponent<BlockoutVolume>();
            float tallestOther = 0f;
            string tallestName = "";
            foreach (BlockoutVolume volume in Object.FindObjectsByType<BlockoutVolume>(FindObjectsSortMode.None))
            {
                if (volume == towerVolume || volume.transform.parent == null || volume.GetComponentInParent<BlockoutVolume>() != volume) continue;
                if (!IsUnder(volume.transform, "Buildings")) continue;
                if (volume.transform.parent.name == "Outskirts") continue; // farms and huts outside the walls
                // Walls and their towers are the town's edge, not buildings competing with the landmark.
                if (volume.Category == BlockoutCategory.Wall || volume.Category == BlockoutCategory.Gate) continue;
                float top = volume.transform.position.y + volume.Size.y;
                if (top - towerVolume.transform.position.y > tallestOther) { tallestOther = top - towerVolume.transform.position.y; tallestName = volume.name; }
            }

            Physics.SyncTransforms();
            Vector3 basePoint = tower.transform.position;
            float upper = basePoint.y + towerVolume.Size.y * LandmarkUpperThird;
            float half = towerVolume.Size.x * 0.5f;
            Vector3[] targets =
            {
                new Vector3(basePoint.x, upper, basePoint.z), new Vector3(basePoint.x, basePoint.y + towerVolume.Size.y - 0.5f, basePoint.z),
                new Vector3(basePoint.x - half, upper, basePoint.z - half), new Vector3(basePoint.x + half, upper, basePoint.z - half),
                new Vector3(basePoint.x - half, upper, basePoint.z + half), new Vector3(basePoint.x + half, upper, basePoint.z + half)
            };

            // Every street and lane is walked in 12 m steps (inside the town); at each point the eye looks
            // for the tower's upper third. Wayfinding works by glimpses, so each lane needs at least one view
            // and the town as a whole a view from most points.
            List<string> blind = new List<string>();
            int points = 0, seenPoints = 0;
            List<Vector2> boundary = Game.Editor.Layout.LayoutBuilder.Sample(Game.Editor.Layout.LayoutBuilder.Find("Boundary"), 2f);
            Terrain terrain = Terrain.activeTerrain;
            foreach (LayoutSpline layout in Game.Editor.Layout.LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane) continue;
                int lanePoints = 0, laneSeen = 0;
                foreach (Vector2 p in Game.Editor.Layout.LayoutBuilder.Sample(layout, LaneSampleStep))
                {
                    if (Game.Editor.Layout.LayoutBuilder.SignedDistance(boundary, p) > 0f) continue;
                    Vector3 eye = new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y + EyeHeight, p.y);
                    lanePoints++;
                    foreach (Vector3 target in targets)
                    {
                        if (!Physics.Linecast(eye, target, out RaycastHit hit, SightMask(), QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(tower.transform))
                        {
                            laneSeen++;
                            break;
                        }
                    }
                }

                points += lanePoints;
                seenPoints += laneSeen;
                if (lanePoints > 0 && laneSeen == 0) blind.Add(layout.name.Replace("Road_", ""));
            }

            float share = points > 0 ? (float)seenPoints / points : 0f;
            bool tallEnough = towerVolume.Size.y >= tallestOther * LandmarkHeightRatio;
            return new Result
            {
                Id = "A4 landmark",
                Pass = tallEnough && blind.Count == 0 && share >= LandmarkViewShare,
                Detail = "tower " + towerVolume.Size.y + " m vs tallest other " + tallestOther.ToString("0.0") + " m above the tower's base (" + tallestName + "); seen from " + seenPoints + "/" + points + " lane points (" + (share * 100f).ToString("0") + "%, need " + (LandmarkViewShare * 100f).ToString("0") + "%)" +
                         (blind.Count > 0 ? "; lanes with no view: " + string.Join(", ", blind) : "; every lane has a view")
            };
        }

        private static Result CheckSpawnSightlines()
        {
            GameObject spawn = GameObject.Find("Marker_Spawn");
            Physics.SyncTransforms();
            Vector3 eye = spawn.transform.position + Vector3.up * EyeHeight;
            Vector3 forward = spawn.transform.forward;
            bool pass = true;
            StringBuilder detail = new StringBuilder();
            foreach (string name in SightTargets)
            {
                GameObject target = GameObject.Find(name);
                Vector3 point = target.transform.position + Vector3.up * TargetHeight;
                Vector3 to = point - eye;
                float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
                bool clear = !Physics.Linecast(eye, point, out RaycastHit hit, SightMask(), QueryTriggerInteraction.Ignore);
                bool ok = clear && Mathf.Abs(angle) <= SightMaxAngle;
                pass &= ok;
                detail.Append(name.Replace("Marker_", "").Replace("NPC_", "")).Append(' ').Append(angle.ToString("+0;-0")).Append("° ")
                      .Append(to.magnitude.ToString("0")).Append(" m").Append(ok ? "" : clear ? " (angle)" : " (blocked by " + hit.collider.name + ")").Append("; ");
            }

            return new Result { Id = "A5 spawn view", Pass = pass, Detail = detail.ToString() };
        }

        private static Result CheckColliders()
        {
            List<string> problems = new List<string>();
            int renderers = 0;
            foreach (string group in new[] { "Buildings", "Props" })
            {
                GameObject root = GameObject.Find(group);
                foreach (MeshCollider meshCollider in root.GetComponentsInChildren<MeshCollider>())
                {
                    // The enterable inn is the one place a detailed collider is needed (brief: "yalnız gerekiyorsa").
                    if (meshCollider.GetComponentInParent<InteriorVolume>(true) != null || meshCollider.transform.root.Find("Plaza/Inn_ThornAndTankard") != null && meshCollider.transform.IsChildOf(meshCollider.transform.root.Find("Plaza/Inn_ThornAndTankard"))) continue;
                    problems.Add(meshCollider.name + " has a MeshCollider");
                }

                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.GetComponent<TMPro.TMP_Text>() != null) continue;
                    // Kerbs are ground dressing 6–9 cm high: the controller steps over them, nothing to bump into.
                    if (renderer.transform.parent != null && renderer.transform.parent.name == "Kerbs") continue;
                    // Crops, soil rows, hay and open gates are field dressing: walked through or over by design.
                    if (group == "Props" && renderer.transform.IsChildOf(root.transform.Find("Fields"))) continue;
                    // Wear dressing (rock chunks, planks, a ladder, a crater) lies on the ground like the kerbs.
                    if (group == "Props" && root.transform.Find("Wear/Dressing") != null && renderer.transform.IsChildOf(root.transform.Find("Wear/Dressing"))) continue;
                    renderers++;
                    BlockoutVolume owner = renderer.GetComponentInParent<BlockoutVolume>();
                    // Composite prefabs (bridge, gate, stall): the model sits beside the part boxes that collide.
                    if (owner == null)
                    {
                        Transform item = renderer.transform;
                        while (item.parent != null && item.parent.parent != null && item.parent.parent.parent != null) item = item.parent;
                        BlockoutVolume part = item.GetComponentInChildren<BlockoutVolume>();
                        if (part != null && part.GetComponent<BoxCollider>() != null) continue;
                    }

                    if (owner == null || owner.GetComponent<BoxCollider>() == null)
                    {
                        problems.Add(renderer.name + " under " + renderer.transform.parent.name);
                    }
                }
            }

            return new Result
            {
                Id = "A11 colliders",
                Pass = problems.Count == 0,
                Detail = renderers + " renderers checked" + (problems.Count > 0 ? "; " + string.Join(", ", problems.GetRange(0, Mathf.Min(8, problems.Count))) : "; all on primitive colliders")
            };
        }

        // A18: every free-standing box sits on the ground (no float, not sunk), off roads and out of the river.
        private const float FloatTolerance = 0.05f, BuryShare = 0.35f, BuryMin = 0.6f, RoadInset = 0.3f, RiverInset = 0.3f;
        private const float PylonReach = Game.Editor.Scaffold.BlockoutKit.GateOpening * 0.5f + Game.Editor.Scaffold.BlockoutKit.GatePylonWidth + 0.4f;

        private static Result CheckPlacement()
        {
            Terrain terrain = Terrain.activeTerrain;
            List<List<Vector2>> roads = new List<List<Vector2>>();
            List<float> halves = new List<float>();
            List<string> names = new List<string>();
            foreach (LayoutSpline layout in Game.Editor.Layout.LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                roads.Add(Game.Editor.Layout.LayoutBuilder.Sample(layout, 2f));
                halves.Add(layout.Width * 0.5f);
                names.Add(layout.name.Replace("Road_", ""));
            }

            List<Vector2> river = Game.Editor.Layout.LayoutBuilder.Sample(Game.Editor.Layout.LayoutBuilder.Find("River"), 2f);
            float riverHalf = Game.Editor.Layout.LayoutBuilder.Find("River").Width * 0.5f;
            List<string> problems = new List<string>();
            List<Vector2> gates = new List<Vector2>();
            foreach (string gateName in new[] { "Gate_West", "Gate_South", "Gate_East" })
            {
                Transform gate = GameObject.Find(gateName).transform;
                gates.Add(new Vector2(gate.position.x, gate.position.z));
            }

            int checkedCount = 0;
            foreach (string group in new[] { "Buildings", "Props" })
            {
                foreach (BlockoutVolume volume in GameObject.Find(group).GetComponentsInChildren<BlockoutVolume>())
                {
                    Transform t = volume.transform;
                    bool part = t.parent.parent != null && t.parent.parent.parent != null;
                    if (part) continue;
                    if (volume.name.StartsWith("Bld_Mill") || volume.name.Contains("Jetty") || volume.name.StartsWith("Bld_FishShed")) continue;
                    checkedCount++;
                    float maxGap = 0f, maxBury = 0f;
                    string road = null;
                    bool wet = false;
                    for (int ix = -1; ix <= 1; ix++)
                    {
                        for (int iz = -1; iz <= 1; iz++)
                        {
                            Vector3 p = t.TransformPoint(new Vector3(ix * volume.Size.x * 0.5f, 0f, iz * volume.Size.z * 0.5f));
                            float g = terrain.SampleHeight(p) + terrain.transform.position.y;
                            maxGap = Mathf.Max(maxGap, t.position.y - volume.FoundationDepth - g);
                            maxBury = Mathf.Max(maxBury, g - t.position.y);
                            Vector2 q = new Vector2(p.x, p.z);
                            // A wall log cut back to a gate opening ends inside the gate pylon, which stands on the road edge by design.
                            bool inPylon = false;
                            if (volume.Category == BlockoutCategory.Wall)
                            {
                                foreach (Vector2 gate in gates) inPylon |= Vector2.Distance(gate, q) < PylonReach;
                            }

                            for (int r = 0; r < roads.Count && !inPylon; r++)
                            {
                                if (Game.Editor.Layout.LayoutBuilder.Distance(roads[r], q, false, out _, out _) < halves[r] - RoadInset) road = names[r];
                            }

                            wet |= Game.Editor.Layout.LayoutBuilder.Distance(river, q, false, out _, out _) < riverHalf - RiverInset;
                        }
                    }

                    string issue = "";
                    if (maxGap > FloatTolerance) issue += " floats " + maxGap.ToString("0.0");
                    // Ruins are meant to sink into their rubble.
                    if (maxBury > Mathf.Max(BuryMin, volume.Size.y * BuryShare) && !volume.name.Contains("Ruin")) issue += " sunk " + maxBury.ToString("0.0");
                    if (road != null) issue += " on " + road;
                    if (wet) issue += " in river";
                    if (issue.Length > 0) problems.Add(volume.name + issue);
                }
            }

            return new Result
            {
                Id = "A18 placement",
                Pass = problems.Count == 0,
                Detail = checkedCount + " boxes" + (problems.Count > 0 ? "; " + problems.Count + " problems: " + string.Join("; ", problems.GetRange(0, Mathf.Min(14, problems.Count))) : "; all grounded, off roads and river")
            };
        }

        private static bool IsUnder(Transform transform, string rootName)
        {
            return transform.root.name == rootName;
        }
    }
}
