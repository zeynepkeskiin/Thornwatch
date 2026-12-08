using System.Collections.Generic;
using System.IO;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// R2: bakes the terrain from the layout splines (PLAN.md 12.2, 12.2a, 12.3a). Natural heights
    /// (mountain foot W/N, crag under the old wall, gentle tilted town terrace), droplet erosion on the
    /// hills only, the river carved along its spline, roads settled into the ground within ±0.3 m, then
    /// rule-based paint with ragged edges and wear. Re-runnable on purpose: move layout knots, bake again.
    /// It overwrites heights and paint, so hand sculpting is done after the last bake.
    /// </summary>
    public static class TerrainBaker
    {
        private static Game.Editor.Layout.Settings.TerrainBakerSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/TerrainBaker.asset).</summary>
        private static Game.Editor.Layout.Settings.TerrainBakerSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.TerrainBakerSettings>("TerrainBaker");

        private const string LogGroup = "Baker";
        private const string DataPath = "Assets/Game/Data/Terrain/TerrainData_Thornwatch_v2.asset";
        private const string LayerFolder = "Assets/Game/Data/Terrain";
        private const string TextureFolder = "Assets/Game/Art/Textures/Terrain";

        // Town terrace and mountain foot.
        private static readonly Vector2 MountainDirection = new Vector2(-0.6f, 0.8f);

        // Crag under the old wall.

        // River.

        // Roads.

        // Erosion (droplet model after SebLague/Hydraulic-Erosion, MIT), hills only.

        // Paint layers (order matters: saved in the TerrainData).
        private static readonly string[] Layers = { "S.Grass", "S.Dirt", "S.Cobble", "S.Gravel", "ForestFloor", "S.Mud", "Scorched", "S.GrassDark", "S.Rock" };
        private static readonly Color[] Tints =
        {
            new Color(0.42f, 0.56f, 0.30f), new Color(0.55f, 0.43f, 0.30f), new Color(0.70f, 0.68f, 0.62f),
            new Color(0.52f, 0.51f, 0.48f), new Color(0.26f, 0.34f, 0.20f), new Color(0.36f, 0.28f, 0.20f),
            new Color(0.17f, 0.15f, 0.13f), new Color(0.33f, 0.46f, 0.24f), new Color(0.46f, 0.45f, 0.43f)
        };

        private struct RoadInfo
        {
            public string Name;
            public LayoutKind Kind;
            public float Width;
            public List<Vector2> Points;
            public float[] Targets;   // smoothed ground height along the centreline
            public float[] Widths;    // breathing half-widths
        }

        private struct Hit
        {
            public int Road, Index;
            public float Distance;
        }

        [MenuItem("Tools/Thornwatch/Layout/R2 Bake Terrain From Layout")]
        public static void Bake()
        {
            Terrain terrain = Terrain.activeTerrain;
            List<Vector2> boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), S.SampleStep);
            List<Vector2> river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), S.SampleStep);
            List<Vector2> oldWall = LayoutBuilder.Sample(LayoutBuilder.Find("OldWall"), S.SampleStep);
            List<Vector2> square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), S.SampleStep);
            float riverWidth = LayoutBuilder.Find("River").Width;

            TerrainData data = EnsureData(terrain);
            float step = S.Size / (S.HeightRes - 1);
            float[,] h = new float[S.HeightRes, S.HeightRes];
            float[,] sdField = new float[S.HeightRes, S.HeightRes];
            float[,] riverDist = new float[S.HeightRes, S.HeightRes];
            float[,] riverHalf = new float[S.HeightRes, S.HeightRes];
            float[,] squareSd = new float[S.HeightRes, S.HeightRes];

            // 1. Natural ground.
            for (int iz = 0; iz < S.HeightRes; iz++)
            {
                for (int ix = 0; ix < S.HeightRes; ix++)
                {
                    Vector2 p = new Vector2(-S.Size * 0.5f + ix * step, -S.Size * 0.5f + iz * step);
                    float sd = LayoutBuilder.SignedDistance(boundary, p);
                    sdField[iz, ix] = sd;
                    h[iz, ix] = Ground(p, sd) + Crag(oldWall, p);
                }
            }

            // 2. Erosion on the hills.
            Erosion(h, sdField);

            // 3. River.
            for (int iz = 0; iz < S.HeightRes; iz++)
            {
                for (int ix = 0; ix < S.HeightRes; ix++)
                {
                    Vector2 p = new Vector2(-S.Size * 0.5f + ix * step, -S.Size * 0.5f + iz * step);
                    float d = LayoutBuilder.Distance(river, p, false, out float along, out _);
                    float half = RiverHalf(riverWidth, along);
                    riverDist[iz, ix] = d;
                    riverHalf[iz, ix] = half;
                    squareSd[iz, ix] = LayoutBuilder.SignedDistance(square, p);
                    h[iz, ix] = CarveRiver(h[iz, ix], d, half, sdField[iz, ix]);
                }
            }

            // 4. Roads settle into the ground.
            List<RoadInfo> roads = CollectRoads(h);
            Dictionary<Vector2Int, List<Hit>> grid = BuildGrid(roads);
            for (int iz = 0; iz < S.HeightRes; iz++)
            {
                for (int ix = 0; ix < S.HeightRes; ix++)
                {
                    Vector2 p = new Vector2(-S.Size * 0.5f + ix * step, -S.Size * 0.5f + iz * step);
                    if (!Nearest(grid, roads, p, out Hit hit)) continue;
                    RoadInfo road = roads[hit.Road];
                    float half = road.Widths[hit.Index];
                    float w = Mathf.Clamp01((half + S.RoadBand - hit.Distance) / S.RoadBand);
                    if (w <= 0f) continue;
                    float target = Mathf.Clamp(road.Targets[hit.Index], h[iz, ix] - S.RoadSettle, h[iz, ix] + S.RoadSettle);
                    h[iz, ix] = Mathf.Lerp(h[iz, ix], target, w);
                }
            }

            // 5. Bridge approaches to the deck height.
            RaiseBridge(h, roads, step, riverDist, riverHalf);

            float[,] normalised = new float[S.HeightRes, S.HeightRes];
            for (int iz = 0; iz < S.HeightRes; iz++)
            {
                for (int ix = 0; ix < S.HeightRes; ix++)
                {
                    normalised[iz, ix] = Mathf.Clamp01((h[iz, ix] - S.BaseY) / S.Height);
                }
            }

            Undo.RegisterCompleteObjectUndo(data, "Bake terrain");
            data.SetHeights(0, 0, normalised);
            Paint(data, sdField, riverDist, riverHalf, squareSd, roads, grid);
            data.SetTreeInstances(new TreeInstance[0], false);

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            EditorSceneManager.SaveScene(terrain.gameObject.scene);
            GameLog.Log("Terrain baked from layout (" + roads.Count + " roads); scene saved.", LogGroup);
        }

        // ---------------------------------------------------------------- heights

        private static float Ground(Vector2 p, float sd)
        {
            float townBase = Mathf.Max(S.TownFloor, Vector2.Dot(p, MountainDirection) * S.TiltPerMetre);
            float townNoise = (Mathf.PerlinNoise(p.x * S.TownNoiseScale + 11f, p.y * S.TownNoiseScale + 7f) - 0.5f) * 2f * S.TownNoiseAmp;

            Vector2 dir = p.sqrMagnitude > 1f ? p.normalized : Vector2.up;
            float mountainWeight = Mathf.Clamp(0.15f + 0.85f * Mathf.Clamp01(Vector2.Dot(dir, MountainDirection) * 0.8f + 0.45f), 0f, 1f);

            float warp = (Mathf.PerlinNoise(p.x * S.FootWarpScale + 3f, p.y * S.FootWarpScale + 19f) - 0.5f) * 2f * S.FootWarpAmp;
            float sdw = sd + warp;
            float foot = S.FootRise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-S.FootBand, 0f, sd));
            float rise = Mathf.Pow(Mathf.Clamp01((sdw - S.MountainStart) / S.MountainSpan), S.MountainPower);
            float mountain = S.MountainAmp * rise * (0.7f + 0.6f * Ridged(p * 0.008f));
            float eastHills = S.EastHillAmp * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(S.EastHillStartX, S.EastHillEndX, p.x)) * (0.6f + 0.4f * Fbm(p * 0.01f));
            float detail = (Fbm(p * S.DetailScale) - 0.5f) * 2f * S.DetailAmp * Mathf.Clamp01((sd - 15f) / 40f);

            return townBase + townNoise * Mathf.Clamp01(1f - sd / 30f) + mountainWeight * (foot + mountain) + eastHills + detail;
        }

        private static float Crag(List<Vector2> wall, Vector2 p)
        {
            Vector2 shifted = p - new Vector2(0f, S.CragNorthShift);
            float d = LayoutBuilder.Distance(wall, shifted, false, out _, out _);
            float gaussian = S.CragHeight * Mathf.Exp(-(d * d) / (S.CragSigma * S.CragSigma));
            return gaussian;
        }

        private static float RiverHalf(float width, float along)
        {
            float t = Mathf.PerlinNoise(along * 9f, 3.3f);
            return Mathf.Lerp(TownLayoutData.RiverHalfWidthMin, TownLayoutData.RiverHalfWidthMax, t) * (width / (TownLayoutData.RiverHalfWidthMin + TownLayoutData.RiverHalfWidthMax));
        }

        private static float CarveRiver(float ground, float d, float half, float sd)
        {
            if (d <= half - S.BankSlope) return S.BedY;
            if (d <= half) return Mathf.Lerp(S.BedY, S.BankTopY, (d - (half - S.BankSlope)) / S.BankSlope);
            float blend = Mathf.Min(S.RiverBlendMax, S.RiverBlend + S.RiverBlendGrowth * Mathf.Max(0f, sd));
            float target = Mathf.Max(ground, S.BankTopY);
            return Mathf.Lerp(S.BankTopY, target, Mathf.SmoothStep(0f, 1f, (d - half) / blend));
        }

        private static void RaiseBridge(float[,] h, List<RoadInfo> roads, float step, float[,] riverDist, float[,] riverHalf)
        {
            Vector2 bridge = TownLayoutData.BridgeCentre;
            foreach (RoadInfo road in roads)
            {
                if (road.Name != "BridgeStreet") continue;
                for (int iz = 0; iz < S.HeightRes; iz++)
                {
                    for (int ix = 0; ix < S.HeightRes; ix++)
                    {
                        Vector2 p = new Vector2(-S.Size * 0.5f + ix * step, -S.Size * 0.5f + iz * step);
                        if (riverDist[iz, ix] < riverHalf[iz, ix] + S.BridgeBankKeep) continue; // the river runs on under the span
                        float d = LayoutBuilder.Distance(road.Points, p, false, out _, out _);
                        if (d > road.Width * 0.5f + 1f) continue;
                        float fromBridge = Vector2.Distance(p, bridge);
                        float reach = 13f + S.BridgeApproach;
                        if (fromBridge > reach) continue;
                        float w = Mathf.Clamp01((reach - fromBridge) / S.BridgeApproach) * Mathf.Clamp01((road.Width * 0.5f + 1f - d));
                        h[iz, ix] = Mathf.Lerp(h[iz, ix], Mathf.Max(h[iz, ix], S.BridgeDeckY), w);
                    }
                }
            }
        }

        private static void Erosion(float[,] h, float[,] sd)
        {
            System.Random random = new System.Random(4242);
            int n = S.HeightRes;
            float[,] mask = new float[n, n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                    mask[z, x] = Mathf.Clamp01((sd[z, x] - S.ErosionMaskStart) / (S.ErosionMaskFull - S.ErosionMaskStart));

            for (int d = 0; d < S.Droplets; d++)
            {
                float px = (float)random.NextDouble() * (n - 2), pz = (float)random.NextDouble() * (n - 2);
                float dx = 0f, dz = 0f, speed = 1f, water = 1f, sediment = 0f;
                for (int life = 0; life < S.DropletLife; life++)
                {
                    int cx = (int)px, cz = (int)pz;
                    float ox = px - cx, oz = pz - cz;
                    Gradient(h, px, pz, out float height, out float gx, out float gz);
                    dx = dx * S.Inertia - gx * (1f - S.Inertia);
                    dz = dz * S.Inertia - gz * (1f - S.Inertia);
                    float len = Mathf.Sqrt(dx * dx + dz * dz);
                    if (len < 1e-6f) break;
                    dx /= len; dz /= len;
                    px += dx; pz += dz;
                    if (px < 0 || pz < 0 || px >= n - 1 || pz >= n - 1) break;
                    Gradient(h, px, pz, out float newHeight, out _, out _);
                    float delta = newHeight - height;
                    float capacity = Mathf.Max(-delta * speed * water * S.Capacity, S.MinCapacity);
                    float m = mask[cz, cx];
                    if (sediment > capacity || delta > 0f)
                    {
                        float amount = delta > 0f ? Mathf.Min(delta, sediment) : (sediment - capacity) * S.Deposit;
                        sediment -= amount;
                        Spread(h, cx, cz, ox, oz, amount * m);
                    }
                    else
                    {
                        float amount = Mathf.Min((capacity - sediment) * S.Erode, -delta);
                        sediment += amount;
                        Spread(h, cx, cz, ox, oz, -amount * m);
                    }

                    speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed + delta * S.Gravity));
                    water *= 1f - S.Evaporate;
                }
            }
        }

        private static void Gradient(float[,] h, float px, float pz, out float height, out float gx, out float gz)
        {
            int x = (int)px, z = (int)pz;
            float ox = px - x, oz = pz - z;
            float nw = h[z, x], ne = h[z, x + 1], sw = h[z + 1, x], se = h[z + 1, x + 1];
            gx = (ne - nw) * (1 - oz) + (se - sw) * oz;
            gz = (sw - nw) * (1 - ox) + (se - ne) * ox;
            height = nw * (1 - ox) * (1 - oz) + ne * ox * (1 - oz) + sw * (1 - ox) * oz + se * ox * oz;
        }

        private static void Spread(float[,] h, int x, int z, float ox, float oz, float amount)
        {
            h[z, x] += amount * (1 - ox) * (1 - oz);
            h[z, x + 1] += amount * ox * (1 - oz);
            h[z + 1, x] += amount * (1 - ox) * oz;
            h[z + 1, x + 1] += amount * ox * oz;
        }

        // ---------------------------------------------------------------- roads

        private static List<RoadInfo> CollectRoads(float[,] h)
        {
            List<RoadInfo> roads = new List<RoadInfo>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                List<Vector2> points = LayoutBuilder.Sample(layout, S.SampleStep);
                if (layout.Kind != LayoutKind.MainStreet)
                {
                    // Lanes run a little into the street they join, so no grass seam is left at the junction.
                    Vector2 startDir = (points[0] - points[1]).normalized, endDir = (points[points.Count - 1] - points[points.Count - 2]).normalized;
                    points.Insert(0, points[0] + startDir * S.JunctionOverlap);
                    points.Add(points[points.Count - 1] + endDir * S.JunctionOverlap);
                }

                // Gentle wander of the centreline, ±1 m, so even a two-knot lane is not a ruler line.
                float phase = layout.name.GetHashCode() % 100;
                bool kerbed = layout.Kind == LayoutKind.MainStreet; // cobbled streets keep an exact line for their kerbs
                for (int i = 1; i < points.Count - 1 && !kerbed; i++)
                {
                    Vector2 dir = (points[i + 1] - points[i - 1]).normalized;
                    Vector2 normal = new Vector2(-dir.y, dir.x);
                    float t = (float)i / points.Count;
                    float edgeFade = Mathf.Clamp01(Mathf.Min(i, points.Count - 1 - i) / 4f);
                    points[i] += normal * ((Mathf.PerlinNoise(i * S.WanderFrequency, phase) - 0.5f) * 2f * S.WanderAmplitude * edgeFade);
                }

                float[] raw = new float[points.Count];
                for (int i = 0; i < points.Count; i++) raw[i] = SampleGrid(h, points[i]);
                float[] targets = new float[points.Count];
                int window = Mathf.Max(1, Mathf.RoundToInt(S.RoadSmoothWindow / S.SampleStep / 2f));
                for (int i = 0; i < points.Count; i++)
                {
                    float sum = 0f; int count = 0;
                    for (int k = -window; k <= window; k++)
                    {
                        int j = Mathf.Clamp(i + k, 0, points.Count - 1);
                        sum += raw[j]; count++;
                    }

                    targets[i] = sum / count;
                }

                float[] widths = new float[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    widths[i] = layout.Width * 0.5f * (kerbed ? 1f : 1f + S.WidthBreath * Mathf.Sin(i * S.SampleStep / S.WidthBreathWavelength * Mathf.PI * 2f + phase));
                }

                roads.Add(new RoadInfo { Name = layout.name.Replace("Road_", ""), Kind = layout.Kind, Width = layout.Width, Points = points, Targets = targets, Widths = widths });
            }

            return roads;
        }

        private static float SampleGrid(float[,] h, Vector2 p)
        {
            float step = S.Size / (S.HeightRes - 1);
            float fx = Mathf.Clamp((p.x + S.Size * 0.5f) / step, 0, S.HeightRes - 1.001f), fz = Mathf.Clamp((p.y + S.Size * 0.5f) / step, 0, S.HeightRes - 1.001f);
            int x = (int)fx, z = (int)fz;
            float ox = fx - x, oz = fz - z;
            return Mathf.Lerp(Mathf.Lerp(h[z, x], h[z, x + 1], ox), Mathf.Lerp(h[z + 1, x], h[z + 1, x + 1], ox), oz);
        }

        private static Dictionary<Vector2Int, List<Hit>> BuildGrid(List<RoadInfo> roads)
        {
            Dictionary<Vector2Int, List<Hit>> grid = new Dictionary<Vector2Int, List<Hit>>();
            for (int r = 0; r < roads.Count; r++)
            {
                for (int i = 0; i < roads[r].Points.Count; i++)
                {
                    Vector2Int cell = Cell(roads[r].Points[i]);
                    if (!grid.TryGetValue(cell, out List<Hit> list)) grid[cell] = list = new List<Hit>();
                    list.Add(new Hit { Road = r, Index = i });
                }
            }

            return grid;
        }

        private static Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / S.CellSize), Mathf.FloorToInt(p.y / S.CellSize));

        /// <summary>Nearest road sample, preferring wider roads where bands overlap (measured to their edge).</summary>
        private static bool Nearest(Dictionary<Vector2Int, List<Hit>> grid, List<RoadInfo> roads, Vector2 p, out Hit best)
        {
            best = default;
            float bestEdge = float.MaxValue;
            Vector2Int c = Cell(p);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out List<Hit> list)) continue;
                    foreach (Hit hit in list)
                    {
                        float d = SegmentDistance(roads[hit.Road].Points, hit.Index, p);
                        // Main streets win inside their band, so a lane that runs into a street never leaves a blob on it.
                        float edge = d - roads[hit.Road].Widths[hit.Index] - (roads[hit.Road].Kind == LayoutKind.MainStreet ? S.MainStreetPriority : 0f);
                        if (edge < bestEdge)
                        {
                            bestEdge = edge;
                            best = new Hit { Road = hit.Road, Index = hit.Index, Distance = d };
                        }
                    }
                }
            }

            return bestEdge < float.MaxValue;
        }

        /// <summary>Distance to the two segments around sample i, so edges and ruts follow the curve, not the samples.</summary>
        private static float SegmentDistance(List<Vector2> points, int i, Vector2 p)
        {
            float best = Vector2.Distance(p, points[i]);
            for (int k = -1; k <= 0; k++)
            {
                int a = i + k, b = i + k + 1;
                if (a < 0 || b >= points.Count) continue;
                Vector2 ab = points[b] - points[a];
                float t = Mathf.Clamp01(Vector2.Dot(p - points[a], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, Vector2.Distance(p, points[a] + ab * t));
            }

            return best;
        }

        // ---------------------------------------------------------------- paint

        private static void Paint(TerrainData data, float[,] sdField, float[,] riverDist, float[,] riverHalf, float[,] squareSd, List<RoadInfo> roads, Dictionary<Vector2Int, List<Hit>> grid)
        {
            int res = S.AlphaRes, layers = Layers.Length;
            float[,,] maps = new float[res, res, layers];
            float step = S.Size / res;
            float[] w = new float[layers];
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    Vector2 p = new Vector2(-S.Size * 0.5f + (ix + 0.5f) * step, -S.Size * 0.5f + (iz + 0.5f) * step);
                    System.Array.Clear(w, 0, layers);
                    float nx = (p.x + S.Size * 0.5f) / S.Size, nz = (p.y + S.Size * 0.5f) / S.Size;
                    float height = data.GetInterpolatedHeight(nx, nz) + S.BaseY;
                    float slope = data.GetSteepness(nx, nz);
                    float sd = SampleGrid(sdField, p);
                    float n1 = Mathf.PerlinNoise(p.x * 0.05f, p.y * 0.05f), n2 = Mathf.PerlinNoise(p.x * 0.17f + 40f, p.y * 0.17f + 9f);

                    // Base: two grass tones, forest floor on the hills, rock on steep faces.
                    float dark = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n1 - 0.45f) * 3f)) * 0.7f;
                    w[S.Grass] = 1f - dark;
                    w[S.GrassDark] = dark;
                    float forest = Mathf.Clamp01((sd - 18f + (n1 - 0.5f) * 20f) / 20f) * Mathf.Clamp01((height - 2.5f) / 4f);
                    Mix(w, S.Forest, forest);
                    Mix(w, S.Rock, Mathf.Clamp01((slope - S.RockSlopeStart) / (S.RockSlopeFull - S.RockSlopeStart)) * (0.6f + 0.4f * n2));

                    // River banks: gravel with a ragged edge.
                    float dr = SampleGrid(riverDist, p);
                    float half = SampleGrid(riverHalf, p);
                    Mix(w, S.Gravel, Mathf.Clamp01((half + 1.5f + (n2 - 0.5f) * 2.5f - dr) / 1.2f));

                    // Square and court: cobble, with a few broken patches showing earth at the edges.
                    float sq = -SampleGrid(squareSd, p);
                    float court = TownLayoutData.CourtRadius - Vector2.Distance(p, TownLayoutData.CourtCentre);
                    float paved = Mathf.Clamp01(Mathf.Max(sq, court) / S.KerbEdge + 0.5f); // stone paving ends at its kerb, not in a fade
                    Mix(w, S.Cobble, paved);
                    if (paved > 0.5f && sq < 4.3f) Mix(w, S.Dirt, Mathf.Clamp01((Mathf.PerlinNoise(p.x * 0.11f + 70f, p.y * 0.11f) - 0.74f) * 5f) * 0.6f);

                    // Roads: ragged noisy edges; cobble for main streets inside town and a little beyond the gates.
                    if (Nearest(grid, roads, p, out Hit hit))
                    {
                        RoadInfo road = roads[hit.Road];
                        float halfW = road.Widths[hit.Index];
                        bool cobbled = road.Kind == LayoutKind.MainStreet && sd < S.CobbleRunOutside;
                        float edge = cobbled ? S.KerbEdge : 0.8f + 1.2f * n2;
                        float cover = Mathf.Clamp01((halfW - hit.Distance) / edge + 0.5f);
                        if (road.Kind == LayoutKind.Path) cover *= 0.75f;
                        cover *= Mathf.Clamp01((dr - half) / 1.2f); // no paving on the river bed under the bridge
                        Mix(w, cobbled ? S.Cobble : S.Dirt, cover);

                        // Wear: mud in dips, wheel ruts on the King's Road outside the square, grass creeping into paths.
                        float dip = road.Targets[hit.Index] - height;
                        if (cover > 0.3f && dip > 0.12f && slope < S.MudMaxSlope) Mix(w, S.Mud, Mathf.Clamp01(dip * 4f) * cover * 0.8f);
                        if (road.Name == "KingsRoad" && cover > 0.6f) Mix(w, S.Mud, S.RutStrength * Mathf.Clamp01(1f - Mathf.Abs(hit.Distance - S.RutOffset) / S.RutHalfWidth) * Mathf.Clamp01(n1 * 1.6f));
                        if (road.Kind == LayoutKind.Path && n2 > 0.6f) Mix(w, S.Grass, 0.4f * cover);
                    }

                    // Fields: ploughed rows (dirt / dark grass stripes) or a grazed meadow, soft-edged.
                    foreach (TownLayoutData.Field field in TownLayoutData.Fields)
                    {
                        float inside = -LayoutBuilder.SignedDistance(field.Polygon, p);
                        float fieldCover = Mathf.Clamp01(inside / 1.6f + 0.3f + (n2 - 0.5f) * 0.4f);
                        if (fieldCover <= 0f) continue;
                        if (!field.HasRows) { Mix(w, S.GrassDark, fieldCover * 0.8f); continue; }
                        // Ploughed earth under the FK soil rows; weedy dirt between them.
                        Vector2 across = new Vector2(Mathf.Cos(field.RowYaw * Mathf.Deg2Rad), -Mathf.Sin(field.RowYaw * Mathf.Deg2Rad));
                        bool furrow = Mathf.Repeat(Vector2.Dot(p, across), field.RowSpacing) > field.RowSpacing * 0.55f;
                        Mix(w, S.Dirt, fieldCover);
                        if (furrow) Mix(w, S.Mud, fieldCover * 0.45f * n2);
                    }

                    float total = 0f;
                    for (int l = 0; l < layers; l++) total += w[l];
                    for (int l = 0; l < layers; l++) maps[iz, ix, l] = w[l] / total;
                }
            }

            data.SetAlphamaps(0, 0, maps);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private static void Mix(float[] w, int layer, float amount)
        {
            if (amount <= 0f) return;
            amount = Mathf.Clamp01(amount);
            for (int l = 0; l < w.Length; l++) w[l] *= 1f - amount;
            w[layer] += amount;
        }

        // ---------------------------------------------------------------- data

        private static TerrainData EnsureData(Terrain terrain)
        {
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(DataPath);
            if (data == null)
            {
                data = new TerrainData();
                data.heightmapResolution = S.HeightRes;
                data.size = new Vector3(S.Size, S.Height, S.Size);
                data.alphamapResolution = S.AlphaRes;
                data.baseMapResolution = S.AlphaRes;
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.terrainLayers = LayersAssets();
            data.treePrototypes = terrain.terrainData.treePrototypes;
            terrain.terrainData = data;
            terrain.GetComponent<TerrainCollider>().terrainData = data;
            return data;
        }

        private static TerrainLayer[] LayersAssets()
        {
            TerrainLayer[] result = new TerrainLayer[Layers.Length];
            for (int i = 0; i < Layers.Length; i++)
            {
                string layerPath = LayerFolder + "/TL_" + Layers[i] + ".terrainlayer";
                TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
                if (layer == null)
                {
                    string texturePath = TextureFolder + "/Tint_" + Layers[i] + ".png";
                    Texture2D tint = new Texture2D(8, 8, TextureFormat.RGB24, false);
                    Color[] pixels = new Color[64];
                    for (int p = 0; p < 64; p++) pixels[p] = Tints[i];
                    tint.SetPixels(pixels);
                    File.WriteAllBytes(Path.GetFullPath(texturePath), tint.EncodeToPNG());
                    Object.DestroyImmediate(tint);
                    AssetDatabase.ImportAsset(texturePath);
                    layer = new TerrainLayer { diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath), tileSize = new Vector2(4f, 4f) };
                    AssetDatabase.CreateAsset(layer, layerPath);
                }

                ApplyLook(layer, Layers[i]);
                result[i] = layer;
            }

            return result;
        }

        // L1: real textures (Synty stylised ground) per layer; tile sizes set by eye at shoulder height.
        private const string Fk = "Assets/PolygonFantasyKingdom/Textures/Ground/", Nature = "Assets/PolygonNature/Textures/Ground_Textures/", Generic = "Assets/Synty/PolygonGeneric/Textures/";

        private struct Look
        {
            public string Albedo, Normal;
            public float Tile;
            public Color Tint;
            public Look(string albedo, string normal, float tile, Color tint) { Albedo = albedo; Normal = normal; Tile = tile; Tint = tint; }
        }

        private static Look LookFor(string layer)
        {
            switch (layer)
            {
                case "S.Grass": return new Look(Fk + "PFK_Texture_Ground_Grass_01.png", Fk + "PFK_Texture_Ground_Base_Normals.png", 9.3f, Color.white);
                case "S.GrassDark": return new Look(Fk + "PFK_Texture_Ground_Grass_02.png", Fk + "PFK_Texture_Ground_Grass_02_Normal.png", 8.7f, Color.white);
                case "ForestFloor": return new Look(Fk + "PFK_Texture_Ground_Grass_01_Dark.png", Fk + "PFK_Texture_Ground_Base_Normals.png", 10.6f, Color.white);
                case "S.Dirt": return new Look(Fk + "PFK_Texture_Ground_Mud_02.png", Fk + "PFK_Texture_Ground_Base_Normals.png", 6.1f, Color.white);
                case "S.Gravel": return new Look(Fk + "PFK_Texture_Ground_Sand_02.png", Fk + "PFK_Texture_Ground_Sand_02_Normal.png", 5.7f, new Color(0.86f, 0.84f, 0.8f));
                case "S.Mud": return new Look(Generic + "Generic_Dirt.png", Fk + "PFK_Texture_Ground_Base_Normals.png", 4.9f, Color.white);
                case "Scorched": return new Look(Fk + "PFK_Texture_Ground_Mud_02.png", Fk + "PFK_Texture_Ground_Base_Normals.png", 5.3f, new Color(0.31f, 0.28f, 0.26f));
                case "S.Rock": return new Look(Nature + "Rockwall.png", Nature + "Rockwall_Normal.png", 11.3f, Color.white);
                case "S.Cobble": return new Look(CobbleTextureGenerator.AlbedoPath, CobbleTextureGenerator.NormalPath, 4.7f, Color.white);
                default: return new Look(null, null, 4f, Color.white);
            }
        }

        /// <summary>Re-applies the layer textures without touching heights, paint or trees.</summary>
        [MenuItem("Tools/Thornwatch/Layout/Refresh Terrain Layer Looks")]
        public static void RefreshLayerLooks()
        {
            foreach (TerrainLayer layer in Terrain.activeTerrain.terrainData.terrainLayers)
            {
                ApplyLook(layer, layer.name.Replace("TL_", ""));
            }

            AssetDatabase.SaveAssets();
        }

        private static void ApplyLook(TerrainLayer layer, string name)
        {
            Look look = LookFor(name);
            Texture2D albedo = look.Albedo != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(look.Albedo) : null;
            if (albedo == null) return; // keep the flat tint until the texture exists
            layer.diffuseTexture = look.Tint == Color.white ? albedo : Tinted(look.Albedo, look.Tint, name);
            layer.normalMapTexture = look.Normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(look.Normal) : null;
            layer.normalScale = 0.8f;
            layer.tileSize = new Vector2(look.Tile, look.Tile);
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
        }

        /// <summary>URP's terrain shader ignores a layer's diffuse remap, so a tint is baked into a copy of the
        /// albedo (Assets/Game/Art/Textures/Terrain/&lt;Layer&gt;_Tinted.png).</summary>
        private static Texture2D Tinted(string sourcePath, Color tint, string name)
        {
            string path = "Assets/Game/Art/Textures/Terrain/" + name + "_Tinted.png";
            Texture2D source = new Texture2D(2, 2);
            source.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.GetFullPath(sourcePath)));
            Color[] pixels = source.GetPixels();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(pixels[i].r * tint.r, pixels[i].g * tint.g, pixels[i].b * tint.b, 1f);
            Texture2D tinted = new Texture2D(source.width, source.height, TextureFormat.RGB24, true);
            tinted.SetPixels(pixels);
            tinted.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(path), tinted.EncodeToPNG());
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(tinted);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- noise

        private static float Fbm(Vector2 p)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int o = 0; o < 5; o++)
            {
                sum += amp * Mathf.PerlinNoise(p.x * freq + 31.7f * o, p.y * freq + 17.3f * o);
                freq *= 2f;
                amp *= 0.5f;
            }

            return sum / 0.97f;
        }

        private static float Ridged(Vector2 p)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int o = 0; o < 5; o++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(p.x * freq + 5.1f * o, p.y * freq + 9.7f * o) * 2f - 1f);
                sum += amp * n * n;
                freq *= 2f;
                amp *= 0.5f;
            }

            return sum;
        }
    }
}
