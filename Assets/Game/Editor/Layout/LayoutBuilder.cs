using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.TownSystem;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace Game.Editor.Layout
{
    /// <summary>
    /// R1: builds the scene's layout splines from TownLayoutData under the root "Layout". Refuses when the
    /// root already has children — after the first build the splines are edited by hand.
    /// Also the shared helpers that sample layout splines in world XZ.
    /// </summary>
    public static class LayoutBuilder
    {
        private const string LogGroup = "Layout";
        public const string RootName = "Layout";

        [MenuItem("Tools/Thornwatch/Layout/R1 Build Layout Splines")]
        private static void BuildFromMenu()
        {
            GameObject existing = FindOrCreateRoot();
            if (existing.transform.childCount > 0 && !EditorUtility.DisplayDialog("Layout exists",
                    "Layout splines already exist and may hold hand edits. Rebuild them from TownLayoutData?", "Rebuild", "Cancel"))
            {
                return;
            }

            Build();
        }

        /// <summary>Replaces every layout spline with the TownLayoutData shape (no dialog).</summary>
        public static void Build()
        {
            GameObject root = FindOrCreateRoot();
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            }

            Add(root, "Boundary", LayoutKind.Boundary, 0f, TownLayoutData.Boundary, true);
            Add(root, "Square", LayoutKind.Square, 0f, TownLayoutData.Square, true);
            Add(root, "River", LayoutKind.River, (TownLayoutData.RiverHalfWidthMin + TownLayoutData.RiverHalfWidthMax), TownLayoutData.River, false);
            Add(root, "OldWall", LayoutKind.OldWall, 4f, TownLayoutData.OldWall, false);
            Add(root, "Palisade", LayoutKind.Palisade, 1f, TownLayoutData.Palisade, false);
            foreach (TownLayoutData.Road road in TownLayoutData.Roads)
            {
                LayoutKind kind = road.Kind == TownLayoutData.Kind.Main ? LayoutKind.MainStreet : road.Kind == TownLayoutData.Kind.Path ? LayoutKind.Path : LayoutKind.Lane;
                Add(root, "Road_" + road.Name, kind, road.Width, road.Knots, false);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            GameLog.Log("Layout splines built; scene saved.", LogGroup);
        }

        private static GameObject FindOrCreateRoot()
        {
            foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == RootName) return go;
            }

            return new GameObject(RootName);
        }

        private static void Add(GameObject root, string name, LayoutKind kind, float width, Vector2[] knots, bool closed)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            SplineContainer container = go.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            // The square keeps its hand-placed corners (building fronts make straight edges); lines stay smooth.
            TangentMode mode = kind == LayoutKind.Square ? TangentMode.Linear : TangentMode.AutoSmooth;
            foreach (Vector2 k in knots)
            {
                spline.Add(new BezierKnot(new float3(k.x, 0f, k.y)), mode);
            }

            spline.Closed = closed;
            go.AddComponent<LayoutSpline>().Setup(kind, width, container);
        }

        public static List<LayoutSpline> All()
        {
            List<LayoutSpline> list = new List<LayoutSpline>(Object.FindObjectsByType<LayoutSpline>(FindObjectsSortMode.InstanceID));
            return list;
        }

        public static LayoutSpline Find(string name)
        {
            foreach (LayoutSpline s in All())
            {
                if (s.name == name) return s;
            }

            return null;
        }

        /// <summary>Samples a spline in world XZ at a fixed step (metres). Includes the end point.</summary>
        public static List<Vector2> Sample(LayoutSpline layout, float step)
        {
            Spline spline = layout.Spline;
            Transform t = layout.transform;
            float length = spline.GetLength();
            int count = Mathf.Max(2, Mathf.CeilToInt(length / step) + 1);
            List<Vector2> points = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                float u = spline.Closed ? (float)i / count : (float)i / (count - 1);
                Vector3 p = t.TransformPoint((Vector3)spline.EvaluatePosition(u));
                points.Add(new Vector2(p.x, p.z));
            }

            return points;
        }

        /// <summary>Distance from p to a polyline, the parameter along it (0..1) and the segment direction.</summary>
        public static float Distance(List<Vector2> line, Vector2 p, bool closed, out float along, out Vector2 direction)
        {
            float best = float.MaxValue;
            along = 0f;
            direction = Vector2.right;
            int segments = closed ? line.Count : line.Count - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % line.Count];
                Vector2 ab = b - a;
                float len2 = ab.sqrMagnitude;
                if (len2 < 1e-6f) continue;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best)
                {
                    best = d;
                    along = (i + t) / segments;
                    direction = ab / Mathf.Sqrt(len2);
                }
            }

            return best;
        }

        public static bool Inside(List<Vector2> polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }

            return inside;
        }

        /// <summary>Signed distance to a closed polygon: negative inside.</summary>
        public static float SignedDistance(List<Vector2> polygon, Vector2 p)
        {
            float d = Distance(polygon, p, true, out _, out _);
            return Inside(polygon, p) ? -d : d;
        }
    }
}
