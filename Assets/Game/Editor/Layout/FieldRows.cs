using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// Row geometry of a field, shared by the field builder (soil rows, crops) and the detail scatter
    /// (wheat): rows run along <c>RowYaw</c> (compass), spaced <c>RowSpacing</c> apart, and the last
    /// <c>SecondShare</c> of them carry the second crop.
    /// </summary>
    public static class FieldRows
    {
        public const float RidgeHalfWidth = 0.62f, EdgeInset = 1.1f;

        public static Vector2 Along(TownLayoutData.Field field) => new Vector2(Mathf.Sin(field.RowYaw * Mathf.Deg2Rad), Mathf.Cos(field.RowYaw * Mathf.Deg2Rad));

        public static Vector2 Across(TownLayoutData.Field field) => new Vector2(Mathf.Cos(field.RowYaw * Mathf.Deg2Rad), -Mathf.Sin(field.RowYaw * Mathf.Deg2Rad));

        /// <summary>Across-coordinates of every row centre that keeps <see cref="EdgeInset"/> from the outline's sides.</summary>
        public static List<float> Rows(TownLayoutData.Field field)
        {
            Vector2 across = Across(field);
            float min = float.MaxValue, max = float.MinValue;
            foreach (Vector2 v in field.Outline)
            {
                float c = Vector2.Dot(v, across);
                min = Mathf.Min(min, c);
                max = Mathf.Max(max, c);
            }

            List<float> rows = new List<float>();
            for (float c = min + EdgeInset + field.RowSpacing * 0.5f; c < max - EdgeInset; c += field.RowSpacing) rows.Add(c);
            return rows;
        }

        public static TownLayoutData.Crop CropOf(TownLayoutData.Field field, int row, int rowCount) =>
            row >= Mathf.RoundToInt(rowCount * (1f - field.SecondShare)) ? field.Second : field.Main;

        /// <summary>The stretches of the row line inside the outline, as (start, end) along the row, shrunk at both ends.</summary>
        public static List<Vector2> Spans(TownLayoutData.Field field, float rowCentre)
        {
            Vector2 across = Across(field), along = Along(field);
            List<float> hits = new List<float>();
            Vector2[] ring = field.Outline;
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
                float da = Vector2.Dot(a, across) - rowCentre, db = Vector2.Dot(b, across) - rowCentre;
                if (da * db >= 0f) continue;
                Vector2 hit = Vector2.Lerp(a, b, da / (da - db));
                hits.Add(Vector2.Dot(hit, along));
            }

            hits.Sort();
            List<Vector2> spans = new List<Vector2>();
            for (int i = 0; i + 1 < hits.Count; i += 2)
            {
                float s = hits[i] + EdgeInset, e = hits[i + 1] - EdgeInset;
                if (e - s > 1.5f) spans.Add(new Vector2(s, e));
            }

            return spans;
        }

        /// <summary>Point on a row: across-coordinate c, along-coordinate t.</summary>
        public static Vector2 Point(TownLayoutData.Field field, float c, float t) => Across(field) * c + Along(field) * t;

        /// <summary>Which crop grows at p inside a field (on a ridge only, or anywhere on its row band); false off fields.</summary>
        public static bool CropAt(Vector2 p, bool ridgeOnly, out TownLayoutData.Crop crop)
        {
            crop = TownLayoutData.Crop.Meadow;
            foreach (TownLayoutData.Field field in TownLayoutData.Fields)
            {
                if (!field.HasRows || LayoutBuilder.SignedDistance(field.Polygon, p) > -EdgeInset) continue;
                List<float> rows = Rows(field);
                float c = Vector2.Dot(p, Across(field));
                for (int r = 0; r < rows.Count; r++)
                {
                    if (Mathf.Abs(c - rows[r]) > (ridgeOnly ? RidgeHalfWidth : field.RowSpacing * 0.5f)) continue;
                    crop = CropOf(field, r, rows.Count);
                    return true;
                }
            }

            return false;
        }
    }
}
