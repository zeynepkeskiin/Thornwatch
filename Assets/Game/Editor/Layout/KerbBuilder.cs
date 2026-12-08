using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor.Layout
{
  
    public static class KerbBuilder
    {
        private static Game.Editor.Layout.Settings.KerbBuilderSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/KerbBuilder.asset).</summary>
        private static Game.Editor.Layout.Settings.KerbBuilderSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.KerbBuilderSettings>("KerbBuilder");

        private const string LogGroup = "Kerbs";
        private const string GroupPath = "Props/Streets";
        private const string GroupName = "Kerbs";
        private static readonly string[] Stones = { "SM_Prop_Path_Step_01", "SM_Prop_Path_Step_02", "SM_Prop_Path_Step_03" };

        [MenuItem("Tools/Thornwatch/Layout/R5 Lay Kerbs")]
        public static void Build()
        {
            Transform parent = GameObject.Find(GroupPath).transform;
            Transform old = parent.Find(GroupName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform group = new GameObject(GroupName).transform;
            group.SetParent(parent, false);

            System.Random random = new System.Random(6151);
            List<Vector2> boundary = LayoutBuilder.Sample(LayoutBuilder.Find("Boundary"), 2f);
            List<Vector2> square = LayoutBuilder.Sample(LayoutBuilder.Find("Square"), 0.5f);
            List<List<Vector2>> roads = new List<List<Vector2>>();
            List<float> halves = new List<float>();
            List<bool> main = new List<bool>();
            foreach (LayoutSpline layout in LayoutBuilder.All())
            {
                if (layout.Kind != LayoutKind.MainStreet && layout.Kind != LayoutKind.Lane && layout.Kind != LayoutKind.Path) continue;
                roads.Add(LayoutBuilder.Sample(layout, 2f));
                halves.Add(layout.Width * 0.5f);
                main.Add(layout.Kind == LayoutKind.MainStreet);
            }

            List<Vector2> gates = new List<Vector2>();
            foreach (string g in new[] { "Gate_West", "Gate_South", "Gate_East", "Bridge_Ford" })
            {
                GameObject go = GameObject.Find(g);
                if (go != null) gates.Add(new Vector2(go.transform.position.x, go.transform.position.z));
            }

            List<Vector2> river = LayoutBuilder.Sample(LayoutBuilder.Find("River"), 2f);
            float riverHalf = LayoutBuilder.Find("River").Width * 0.5f;
            int laid = 0;
            // Street edges.
            for (int r = 0; r < roads.Count; r++)
            {
                if (!main[r]) continue;
                List<Vector2> line = roads[r];
                foreach (float side in new[] { -1f, 1f })
                {
                    List<Vector2> edge = new List<Vector2>();
                    for (int i = 0; i < line.Count; i++)
                    {
                        Vector2 dir = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                        edge.Add(line[i] + new Vector2(-dir.y, dir.x) * side * (halves[r] + S.StoneDepth * 0.5f));
                    }

                    laid += LayAlong(edge, false, group, random, p =>
                        LayoutBuilder.SignedDistance(boundary, p) < S.CobbleRunOutside
                        && Open(p, roads, halves, r, square, gates) == false
                        && LayoutBuilder.Distance(river, p, false, out _, out _) > riverHalf + S.RiverClear);
                }
            }

            // Square and court rims.
            List<Vector2> rim = new List<Vector2>();
            Vector2 centre = Vector2.zero;
            foreach (Vector2 p in square) centre += p;
            centre /= square.Count;
            foreach (Vector2 p in square) rim.Add(p + (p - centre).normalized * (S.StoneDepth * 0.5f));
            laid += LayAlong(rim, true, group, random, p => !InAnyRoad(p, roads, halves, -1) && !InCourt(p, 0.2f));

            List<Vector2> courtRim = new List<Vector2>();
            for (int i = 0; i < 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2f;
                courtRim.Add(TownLayoutData.CourtCentre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (TownLayoutData.CourtRadius + S.StoneDepth * 0.5f));
            }

            laid += LayAlong(courtRim, true, group, random, p => !InAnyRoad(p, roads, halves, -1) && LayoutBuilder.SignedDistance(square, p) > 0.4f);

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            GameLog.Log("Kerbs laid: " + laid + " stones; scene saved.", LogGroup);
        }

        private delegate bool Keep(Vector2 p);

        private static int LayAlong(List<Vector2> line, bool closed, Transform group, System.Random random, Keep keep)
        {
            int count = 0;
            float length = 0f;
            int segments = closed ? line.Count : line.Count - 1;
            for (int i = 0; i < segments; i++) length += Vector2.Distance(line[i], line[(i + 1) % line.Count]);
            for (float s = S.StoneLength * 0.5f; s < length; s += S.StoneLength * 1.01f)
            {
                Point(line, closed, s, out Vector2 p, out Vector2 t);
                if (!keep(p)) continue;
                string name = Stones[random.Next(Stones.Length)];
                GameObject prefab = FindPrefab(name);
                GameObject stone = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                Vector2 n = new Vector2(-t.y, t.x);
                p += n * (((float)random.NextDouble() * 2f - 1f) * S.OffsetJitter);
                float low = Mathf.Min(Ground(p - t * (S.StoneLength * 0.5f)), Ground(p + t * (S.StoneLength * 0.5f)), Ground(p)); // both ends touch on a slope
                float y = low + Mathf.Lerp(S.ProudMin, S.ProudMax, (float)random.NextDouble()) - S.StoneHeight * 0.5f; // the stone's pivot is its centre
                float yaw = Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg - 90f + ((float)random.NextDouble() * 2f - 1f) * S.YawJitter;
                stone.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, yaw, 0f));
                foreach (Collider c in stone.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                RemapToUrp(stone);
                count++;
            }

            return count;
        }

        private static bool Open(Vector2 p, List<List<Vector2>> roads, List<float> halves, int self, List<Vector2> square, List<Vector2> gates)
        {
            if (InAnyRoad(p, roads, halves, self)) return true;
            if (LayoutBuilder.SignedDistance(square, p) < 0.3f || InCourt(p, 0.3f)) return true;
            foreach (Vector2 g in gates) if (Vector2.Distance(p, g) < S.GateClear) return true;
            return false;
        }

        private static bool InAnyRoad(Vector2 p, List<List<Vector2>> roads, List<float> halves, int self)
        {
            for (int r = 0; r < roads.Count; r++)
            {
                if (r == self) continue;
                if (LayoutBuilder.Distance(roads[r], p, false, out _, out _) < halves[r] + S.OpeningClear) return true;
            }

            return false;
        }

        private static bool InCourt(Vector2 p, float grow) => Vector2.Distance(p, TownLayoutData.CourtCentre) < TownLayoutData.CourtRadius + grow;

        private static void Point(List<Vector2> line, bool closed, float s, out Vector2 point, out Vector2 tangent)
        {
            int segments = closed ? line.Count : line.Count - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % line.Count];
                float seg = Vector2.Distance(a, b);
                if (s <= seg || i == segments - 1)
                {
                    tangent = (b - a).normalized;
                    point = a + tangent * Mathf.Clamp(s, 0f, seg);
                    return;
                }

                s -= seg;
            }

            point = line[0];
            tangent = Vector2.right;
        }

        private static float Ground(Vector2 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y;
        }

        private static readonly Dictionary<string, GameObject> Cache = new Dictionary<string, GameObject>();

        private static GameObject FindPrefab(string name)
        {
            if (Cache.TryGetValue(name, out GameObject cached) && cached != null) return cached;
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/PolygonFantasyKingdom/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return Cache[name] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            return null;
        }

        private static void RemapToUrp(GameObject stone)
        {
            foreach (Renderer renderer in stone.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || materials[i].shader.name != "Standard") continue;
                    Material copy = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/Synty/" + materials[i].name + "_URP.mat");
                    if (copy != null) materials[i] = copy;
                }

                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
