using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// L1: a tileable, stylised cobblestone texture and normal map in the Synty low-poly look (flat-shaded
    /// stones of slightly different tones, dark joints). No owned pack has a cobble terrain texture; this
    /// fills the gap until a painted one replaces it.
    /// </summary>
    public static class CobbleTextureGenerator
    {
        public const string AlbedoPath = "Assets/Game/Art/Textures/Terrain/Cobble_Albedo.png";
        public const string NormalPath = "Assets/Game/Art/Textures/Terrain/Cobble_Normal.png";

        private const int Size = 1024, Cells = 11, Seed = 3371;
        private const float JointWidth = 0.055f, NormalStrength = 2.3f;
        private static readonly Color StoneA = new Color(0.62f, 0.60f, 0.55f), StoneB = new Color(0.50f, 0.48f, 0.45f), StoneC = new Color(0.66f, 0.61f, 0.52f);
        private static readonly Color Joint = new Color(0.30f, 0.27f, 0.23f);

        [MenuItem("Tools/Thornwatch/Layout/Generate Cobble Texture")]
        public static void Generate()
        {
            System.Random random = new System.Random(Seed);
            Vector2[,] points = new Vector2[Cells, Cells];
            Color[,] tones = new Color[Cells, Cells];
            for (int y = 0; y < Cells; y++)
            {
                for (int x = 0; x < Cells; x++)
                {
                    points[x, y] = new Vector2(x + 0.15f + (float)random.NextDouble() * 0.7f, y + 0.15f + (float)random.NextDouble() * 0.7f);
                    float t = (float)random.NextDouble();
                    tones[x, y] = t < 0.45f ? Color.Lerp(StoneA, StoneB, (float)random.NextDouble() * 0.5f) : t < 0.8f ? Color.Lerp(StoneB, StoneA, (float)random.NextDouble()) : StoneC;
                }
            }

            float[] height = new float[Size * Size];
            Color[] albedo = new Color[Size * Size];
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    Vector2 p = new Vector2((px + 0.5f) / Size * Cells, (py + 0.5f) / Size * Cells);
                    float d1 = float.MaxValue, d2 = float.MaxValue;
                    Vector2Int best = Vector2Int.zero;
                    Vector2 bestPoint = Vector2.zero;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int cx = Mathf.FloorToInt(p.x) + ox, cy = Mathf.FloorToInt(p.y) + oy;
                            int wx = (cx % Cells + Cells) % Cells, wy = (cy % Cells + Cells) % Cells;
                            Vector2 q = points[wx, wy] + new Vector2(cx - wx, cy - wy);
                            float d = Vector2.Distance(p, q);
                            if (d < d1) { d2 = d1; d1 = d; best = new Vector2Int(wx, wy); bestPoint = q; }
                            else if (d < d2) d2 = d;
                        }
                    }

                    // Edge distance ≈ (d2 − d1) / 2; joints where it is small. Stones are faceted domes.
                    float edge = (d2 - d1) * 0.5f;
                    float stone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(JointWidth * 0.5f, JointWidth * 1.6f, edge));
                    Vector2 local = p - bestPoint;
                    float facet = Mathf.Floor((Mathf.Atan2(local.y, local.x) + Mathf.PI) / (Mathf.PI / 3f));
                    float shade = 0.94f + 0.06f * Mathf.Sin(facet * 2.1f + best.x * 1.7f + best.y * 0.9f);
                    height[py * Size + px] = stone * Mathf.Clamp01(edge * 4f) * 0.8f + stone * 0.2f;
                    albedo[py * Size + px] = Color.Lerp(Joint, tones[best.x, best.y] * shade, stone);
                }
            }

            Color[] normal = new Color[Size * Size];
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float l = height[py * Size + (px - 1 + Size) % Size], r = height[py * Size + (px + 1) % Size];
                    float d = height[((py - 1 + Size) % Size) * Size + px], u = height[((py + 1) % Size) * Size + px];
                    Vector3 n = new Vector3((l - r) * NormalStrength, (d - u) * NormalStrength, 1f).normalized;
                    normal[py * Size + px] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            Write(AlbedoPath, albedo, false);
            Write(NormalPath, normal, true);
        }

        private static void Write(string path, Color[] pixels, bool isNormal)
        {
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
    }
}
