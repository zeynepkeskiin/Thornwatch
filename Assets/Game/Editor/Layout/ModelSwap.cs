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
    /// S6 (PLAN.md 11.2, MODEL_MAPPING.md): puts a Synty Fantasy Kingdom model under each blockout box's
    /// Model child and switches the box's renderer off. Position, collider and hierarchy slot stay as they
    /// are. Synty materials (Built-in Standard) are used through URP Lit copies under
    /// Assets/Game/Art/Materials/Synty; the Synty folders themselves are never edited. Re-runnable: it
    /// removes the models it added before placing them again.
    /// </summary>
    public static class ModelSwap
    {
        private static Game.Editor.Layout.Settings.ModelSwapSettings _settings;
        /// <summary>Tunable numbers of this builder (Game/Data/Builders/ModelSwap.asset).</summary>
        private static Game.Editor.Layout.Settings.ModelSwapSettings S => _settings != null ? _settings : _settings = Game.Editor.Layout.Settings.SettingsAssets.Load<Game.Editor.Layout.Settings.ModelSwapSettings>("ModelSwap");

        private const string LogGroup = "ModelSwap";
        private const string FkPrefabs = "Assets/PolygonFantasyKingdom/Prefabs";
        private const string GwcPrefabs = "Assets/Synty/PolygonGoblinWarCamp/Prefabs";
        private const string MaterialFolder = "Assets/Game/Art/Materials/Synty";
        private const string ModelChild = "SyntyModel";

        private static readonly float[] BridgeBents = { -0.21f, 0f, 0.21f }; // share of the deck length from its centre

        private static readonly string[] HousePresets =
        {
            "SM_Bld_Preset_House_01_A_Optimized", "SM_Bld_Preset_House_02_A_Optimized", "SM_Bld_Preset_House_03_Optimized",
            "SM_Bld_Preset_House_04_Optimized", "SM_Bld_Preset_House_05_Optimized", "SM_Bld_Preset_House_06_Optimized",
            "SM_Bld_Preset_House_07_Optimized", "SM_Bld_Preset_House_08_Optimized", "SM_Bld_Preset_House_09_A_Optimized",
            "SM_Bld_Preset_House_09_B_Optimized", "SM_Bld_Preset_House_09_C_Optimized", "SM_Bld_Preset_House_10_Optimized",
            "SM_Bld_Preset_House_Archway_02_Optimized"
        };

        private static readonly string[] SmallPresets = { "SM_Bld_Preset_Hut_01_Optimized", "SM_Bld_Preset_Shelter_01_Optimized", "SM_Bld_Preset_Shelter_02_Optimized" };

        private static readonly Dictionary<string, Bounds> BoundsCache = new Dictionary<string, Bounds>();
        private static readonly Dictionary<Material, Material> MaterialMap = new Dictionary<Material, Material>();
        private static int _placed, _skipped;

        [MenuItem("Tools/Thornwatch/Models/S6 Swap Blockout To Synty")]
        public static void Swap()
        {
            _placed = 0;
            _skipped = 0;
            MaterialMap.Clear();
            foreach (string path in new[] { "Buildings", "Props" })
            {
                GameObject root = GameObject.Find(path);
                foreach (BlockoutVolume volume in root.GetComponentsInChildren<BlockoutVolume>(true))
                {
                    Transform t = volume.transform;
                    bool part = t.parent.parent != null && t.parent.parent.parent != null;
                    if (part) continue;
                    SwapOne(volume);
                }

                foreach (Transform group in root.transform)
                {
                    foreach (Transform item in group)
                    {
                        if ((item.name.StartsWith("Stall_") || item.name.StartsWith("Prop_MarketStall")) && item.Find("Roof") != null) SwapStall(item);
                        if (item.name == "Bridge_Ford") SwapBridge(item);
                        if (item.name == "Inn_ThornAndTankard") SwapInn(item);
                        if (item.name.StartsWith("Gate_") && item.Find("Lintel") != null) SwapGate(item);
                        if (item.name.StartsWith("Sign_") && item.Find("Board") != null) SwapSign(item);
                    }
                }
            }

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            GameLog.Log("Models placed on " + _placed + " boxes (" + _skipped + " kept as boxes); scene saved.", LogGroup);
        }

        private static void SwapOne(BlockoutVolume volume)
        {
            string n = volume.name;
            Vector3 size = volume.Size;
            if (n == "Tower_Watch") { Tower(volume); return; }
            if (n.StartsWith("Wall_Old")) { TileWall(volume); return; }
            if (n.StartsWith("Palisade")) { LogWall(volume); return; }
            if (n.StartsWith("Tower_Wall")) { Fit(volume, "SM_Bld_Castle_Wall_Tower_L_01", stretchHeight: true); return; }
            if (n == "Bld_BlacksmithForge") { Fit(volume, "SM_Bld_Preset_Blacksmith_01_Optimized"); return; }
            if (n == "Bld_Chapel") { Fit(volume, "SM_Bld_Preset_Church_01_B_Optimized"); return; }
            if (n == "Bld_Chapel_Spire") { Hide(volume); return; }
            if (n == "Bld_Stable" || n.EndsWith("_Barn") || n == "Farm_Granary") { Fit(volume, "SM_Bld_Preset_Stables_01_Optimized"); return; }
            if (n.StartsWith("Fence_")) { FieldFence(volume); return; }
            if (n.Contains("Haystack")) { Stretch(volume, "SM_Prop_Hay_Pile_0" + (1 + TownBuilder.Hash(n, 1, 1) % 3), null); return; }
            if (n.Contains("LogPile")) { Stretch(volume, "SM_Prop_Wood_Pile_0" + (1 + TownBuilder.Hash(n, 1, 1) % 3), null); return; }
            if (n.EndsWith("_Jetty")) { Stretch(volume, "SM_Bld_Bridge_01", null); JettyPosts(volume); return; }
            if (n.EndsWith("_Kiln")) { Stretch(volume, "SM_Prop_Hay_Pile_02", FieldBuilder.Tinted(KilnMaterialPath, KilnTint)); return; }
            if (n == "Prop_BreachScaffold") { Stretch(volume, "SM_Bld_Castle_Hoarding_Wood_Beams_01", null); return; }
            if (n == "Prop_Waystone") { Waystone(volume); return; }
            if (n == "Prop_Fountain") { Fountain(volume); return; }
            if (n.StartsWith("Prop_RuneStone")) { RuneStone(volume); return; }
            if (n == "Stall_QuestBoard") { Fit(volume, "SM_Prop_Quest_Board_01", stretchHeight: false, keepSize: true); return; }
            if (volume.Category == BlockoutCategory.House || volume.Category == BlockoutCategory.Service || volume.Category == BlockoutCategory.Military || volume.Category == BlockoutCategory.Civic)
            {
                if (volume.transform.parent.name == "Walls_Gates") { _skipped++; return; }
                string[] pool = size.x * size.z < 50f || n.StartsWith("Hut_") || n.Contains("Shed") || n.StartsWith("Post_") ? SmallPresets : HousePresets;
                Fit(volume, BestFit(pool, size, n));
                return;
            }

            _skipped++;
        }

        // ---------------------------------------------------------------- road signs

        private const string SignFontMaterialPath = "Assets/Game/Art/Materials/SignInk_SDF.mat";
        private static readonly Color SignInk = new Color(0.14f, 0.09f, 0.05f), SignInkEdge = new Color(0.86f, 0.76f, 0.56f, 0.55f);

      
        private static void SwapSign(Transform sign)
        {
            Transform board = sign.Find("Board"), post = sign.Find("Post");
            foreach (Transform t in new[] { board, post })
            {
                Transform old = t.Find(ModelChild);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }

            BlockoutVolume boardBox = board.GetComponent<BlockoutVolume>();
            GameObject plank = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("SM_Prop_Plank_Wall_01"), board);
            plank.name = ModelChild;
            Bounds pb = ModelBounds(Prefab("SM_Prop_Plank_Wall_01"));
            Vector3 size = boardBox.Size;
            plank.transform.localScale = new Vector3(size.x / pb.size.x, size.y / pb.size.y, size.z / pb.size.z);
            plank.transform.localPosition = new Vector3(-pb.center.x * size.x / pb.size.x, size.y * 0.5f - pb.center.y * size.y / pb.size.y, -pb.center.z * size.z / pb.size.z);

            GameObject log = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("SM_Prop_Log_02"), post);
            log.name = ModelChild;
            float postTop = board.localPosition.y; // the board's lower edge
            log.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            log.transform.localScale = new Vector3(0.44f, 0.44f, (postTop + 0.4f) / S.BridgeLogLength);
            log.transform.localPosition = new Vector3(0f, (postTop - 0.4f) * 0.5f, 0f);

            foreach (GameObject g in new[] { plank, log })
            {
                Remap(g);
                foreach (Collider c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }

            Material ink = SignInkMaterial();
            foreach (TMPro.TextMeshPro text in sign.GetComponentsInChildren<TMPro.TextMeshPro>())
            {
                text.fontSharedMaterial = ink;
                text.color = SignInk;
                text.fontStyle = TMPro.FontStyles.SmallCaps | TMPro.FontStyles.Bold;
                text.characterSpacing = 3.5f;
            }

            _placed++;
        }

        private static Material SignInkMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(SignFontMaterialPath);
            if (m != null) return m;
            m = new Material(TMPro.TMP_Settings.defaultFontAsset.material);
            m.EnableKeyword("OUTLINE_ON");
            m.SetFloat("_OutlineWidth", 0.11f);
            m.SetColor("_OutlineColor", SignInkEdge);
            m.SetFloat("_FaceDilate", 0.05f);
            AssetDatabase.CreateAsset(m, SignFontMaterialPath);
            return m;
        }

        // ---------------------------------------------------------------- small outskirts props

        private const string KilnMaterialPath = "Assets/Game/Art/Materials/Kiln_Earth_URP.mat";
        private static readonly Color KilnTint = new Color(0.27f, 0.23f, 0.2f); // a turf-and-earth charcoal clamp

        /// <summary>Fits a model to its box on all three axes (props whose own proportions do not matter),
        /// optionally with one material over the whole model.</summary>
        private static void Stretch(BlockoutVolume volume, string prefabName, Material material)
        {
            GameObject prefab = Prefab(prefabName);
            Bounds b = ModelBounds(prefab);
            Vector3 size = volume.Size;
            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            Vector3 scale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            instance.transform.localScale = scale;
            instance.transform.localPosition = new Vector3(-b.center.x * scale.x, -b.min.y * scale.y, -b.center.z * scale.z);
            Finish(volume, instance);
            if (material == null) return;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        }

        /// <summary>Log posts under the jetty, from the river bed up to the deck, in pairs along its length.</summary>
        private static void JettyPosts(BlockoutVolume volume)
        {
            Transform model = volume.transform.GetChild(0);
            GameObject log = Prefab("SM_Prop_Log_02");
            Terrain terrain = Terrain.activeTerrain;
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(-volume.Size.x * 0.42f, volume.Size.x * 0.42f, i / 2f);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 local = new Vector3(x, 0f, side * (volume.Size.z * 0.5f - 0.15f));
                    Vector3 world = volume.transform.TransformPoint(local);
                    float bed = terrain.SampleHeight(world) + terrain.transform.position.y - S.BridgePostSink - volume.transform.position.y;
                    float top = 0.05f;
                    if (top - bed < 0.3f) continue;
                    GameObject post = (GameObject)PrefabUtility.InstantiatePrefab(log, model);
                    post.name = ModelChild + "_Post";
                    post.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    post.transform.localScale = new Vector3(S.BridgeLogThickness * 0.7f, S.BridgeLogThickness * 0.7f, (top - bed) / S.BridgeLogLength);
                    post.transform.localPosition = new Vector3(local.x, (top + bed) * 0.5f, local.z);
                    foreach (Collider c in post.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // the jetty box collides
                    Remap(post);
                }
            }
        }

        /// <summary>The Waystone behind the spawn: a tall FK plinth crowned with a glowing crystal, the same
        /// language as the rune stones round the fountain (both are teleport places).</summary>
        private static void Waystone(BlockoutVolume volume)
        {
            Transform model = Clear(volume);
            GameObject plinth = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("SM_Prop_Statue_Plinth_04"), model);
            plinth.name = ModelChild;
            float s = volume.Size.y / S.WaystonePlinthHeight;
            plinth.transform.localScale = new Vector3(s, s, s);
            Finish(volume, plinth);
            Bounds pb = ModelBounds(Prefab("SM_Prop_Statue_Plinth_04"));
            GameObject crystal = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("SM_Prop_Crystal_01"), model);
            crystal.name = ModelChild + "_Crystal";
            crystal.transform.localScale = Vector3.one * S.WaystoneCrystalScale;
            crystal.transform.localPosition = new Vector3(0f, pb.max.y * s - 0.06f, 0f);
            foreach (Collider c in crystal.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer r in crystal.GetComponentsInChildren<Renderer>()) r.sharedMaterial = CrystalMaterial();
        }

        // ---------------------------------------------------------------- field fences (L6)

        private static readonly string[] FencePanels = { "SM_Prop_Fence_01", "SM_Prop_Fence_02", "SM_Prop_Fence_03", "SM_Prop_Fence_04" };

        /// <summary>A neglected rail panel: FK variant by panel, some leaning out of line, some sunk at one end
        /// (L6). The model moves inside its box, so the box stays grounded and keeps the collider.</summary>
        private static void FieldFence(BlockoutVolume volume)
        {
            int hash = TownBuilder.Hash(volume.name, 3, 5);
            GameObject prefab = Prefab(FencePanels[hash % FencePanels.Length]);
            Transform model = Clear(volume);
            GameObject panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            panel.name = ModelChild;
            float stretch = volume.Size.x / S.FencePanelLength;
            panel.transform.localScale = new Vector3(stretch, 1f, 1f);
            float lean = 0f, sag = 0f, sink = 0f;
            float r1 = (hash / 7 % 1000) / 1000f, r2 = (hash / 7000 % 1000) / 1000f;
            if (hash / 13 % 100 < S.FenceLeanPercent) lean = Mathf.Lerp(S.FenceLeanMin, S.FenceLeanMax, r1) * (r2 < 0.5f ? -1f : 1f);
            if (hash / 29 % 100 < S.FenceSunkPercent)
            {
                sink = Mathf.Lerp(S.FenceSinkMin, S.FenceSinkMax, r2);
                sag = S.FenceSagMax * (r1 - 0.5f) * 2f;
            }

            float yaw = S.FenceYawJitter * (r1 + r2 - 1f);
            panel.transform.localRotation = Quaternion.Euler(lean, yaw, sag);
            panel.transform.localPosition = new Vector3(0f, -sink, 0f);
            Finish(volume, panel);
            Material wood = FieldBuilder.Tinted(FieldBuilder.WeatheredWoodPath, FieldBuilder.WeatheredWoodTint);
            foreach (Renderer r in panel.GetComponentsInChildren<Renderer>()) r.sharedMaterial = wood;
        }

        // ---------------------------------------------------------------- fountain circle

        private static readonly Color FountainLight = new Color(0.55f, 0.82f, 1f);
        private static readonly Color CrystalGlow = new Color(0.35f, 0.75f, 1.6f);
        private static readonly Color WaterTint = new Color(0.36f, 0.62f, 0.74f, 0.72f);
        private static readonly Color SprayTint = new Color(0.78f, 0.9f, 1f, 0.42f);
        private const string WaterMaterialPath = "Assets/Game/Art/Materials/Fountain_Water_URP.mat";
        private const string SprayMaterialPath = "Assets/Game/Art/Materials/Fountain_Spray_URP.mat";
        private const string CrystalMaterialPath = "Assets/Game/Art/Materials/RuneCrystal_Glow_URP.mat";
        private const string UrpParticlesUnlit = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

        /// <summary>FK fountain at its own scale, transparent water, a spray jet and a soft cold light. The
        /// box keeps the collider; a second box turned 45° makes the footprint an octagon like the basin.</summary>
        private static void Fountain(BlockoutVolume volume)
        {
            GameObject prefab = Prefab("SM_Env_Fountain_01");
            Bounds b = ModelBounds(prefab);
            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            instance.transform.localScale = Vector3.one * S.FountainScale;
            instance.transform.localPosition = new Vector3(-b.center.x, 0f, -b.center.z) * S.FountainScale;
            Finish(volume, instance);
            Material water = WaterMaterial();
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
            {
                if (r.name.Contains("Water")) { r.sharedMaterial = water; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }

            GameObject spray = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FkPrefabs + "/FX_Prefabs/FX_Fountain_01.prefab"), model);
            spray.name = ModelChild + "_Spray";
            spray.transform.localPosition = new Vector3(0f, b.max.y * S.FountainScale * 0.86f, 0f);
            spray.GetComponent<ParticleSystemRenderer>().sharedMaterial = SprayMaterial();

            GameObject lightObject = new GameObject(ModelChild + "_Light");
            lightObject.transform.SetParent(model, false);
            lightObject.transform.localPosition = new Vector3(0f, S.FountainLightHeight, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FountainLight;
            light.range = S.FountainLightRange;
            light.intensity = S.FountainLightIntensity;
            light.shadows = LightShadows.None;

            Transform root = volume.transform;
            Transform turned = root.Find("Collider_45");
            if (turned == null)
            {
                turned = new GameObject("Collider_45").transform;
                turned.SetParent(root, false);
                turned.gameObject.AddComponent<BoxCollider>();
            }

            turned.localRotation = Quaternion.Euler(0f, 45f, 0f);
            BoxCollider rootCollider = root.GetComponent<BoxCollider>();
            BoxCollider turnedCollider = turned.GetComponent<BoxCollider>();
            turnedCollider.center = rootCollider.center;
            turnedCollider.size = rootCollider.size;
        }

        /// <summary>A short FK plinth with a glowing crystal on top: one of the six stones round the fountain.</summary>
        private static void RuneStone(BlockoutVolume volume)
        {
            GameObject plinthPrefab = Prefab("SM_Prop_Statue_Plinth_01");
            Bounds pb = ModelBounds(plinthPrefab);
            Transform model = Clear(volume);
            GameObject plinth = (GameObject)PrefabUtility.InstantiatePrefab(plinthPrefab, model);
            plinth.name = ModelChild;
            plinth.transform.localScale = Vector3.one * S.RunePlinthScale;
            Finish(volume, plinth);

            GameObject crystal = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("SM_Prop_Crystal_01"), model);
            crystal.name = ModelChild + "_Crystal";
            crystal.transform.localScale = Vector3.one * S.RuneCrystalScale;
            crystal.transform.localPosition = new Vector3(0f, pb.max.y * S.RunePlinthScale - 0.04f, 0f);
            crystal.transform.localRotation = Quaternion.Euler(0f, volume.transform.eulerAngles.y * 1.7f, 0f);
            foreach (Collider c in crystal.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer r in crystal.GetComponentsInChildren<Renderer>()) r.sharedMaterial = CrystalMaterial();
        }

        private static Material WaterMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", WaterTint);
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, WaterMaterialPath);
            return m;
        }

        private static Material SprayMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(SprayMaterialPath);
            if (m != null) return m;
            AssetDatabase.CopyAsset(UrpParticlesUnlit, SprayMaterialPath);
            m = AssetDatabase.LoadAssetAtPath<Material>(SprayMaterialPath);
            m.SetColor("_BaseColor", SprayTint);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CrystalMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(CrystalMaterialPath);
            if (m != null) return m;
            Material atlas = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PolygonFantasyKingdom_Mat_01_A_URP.mat");
            m = new Material(atlas);
            m.SetTexture("_EmissionMap", atlas.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", CrystalGlow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(m, CrystalMaterialPath);
            return m;
        }

        // ---------------------------------------------------------------- fitting

        /// <summary>Uniformly scales a model to the box footprint, centres it, aligns its front with the box.</summary>
        private static void Fit(BlockoutVolume volume, string prefabName, bool stretchHeight = false, bool keepSize = false)
        {
            GameObject prefab = Prefab(prefabName);
            if (prefab == null) { _skipped++; return; }
            Bounds b = ModelBounds(prefab);
            Vector3 size = volume.Size;
            bool turn = (size.x > size.z) != (b.size.x > b.size.z) && Mathf.Abs(b.size.x - b.size.z) > 1f;
            float bx = turn ? b.size.z : b.size.x, bz = turn ? b.size.x : b.size.z;
            float s = keepSize ? 1f : Mathf.Clamp(Mathf.Min(size.x / bx, size.z / bz), S.FitMinScale, S.FitMaxScale);
            float sy = stretchHeight ? size.y / b.size.y : s;

            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            Quaternion rotation = Quaternion.Euler(0f, turn ? 90f : 0f, 0f);
            instance.transform.localRotation = rotation;
            instance.transform.localScale = new Vector3(s, sy, s);
            Vector3 centre = rotation * Vector3.Scale(new Vector3(b.center.x, 0f, b.center.z), new Vector3(s, 1f, s));
            instance.transform.localPosition = new Vector3(-centre.x, 0f, -centre.z);
            Finish(volume, instance);
        }

        private static string BestFit(string[] pool, Vector3 size, string seed)
        {
            // Rank by footprint mismatch; pick among the three closest by the box's name so neighbours vary.
            List<KeyValuePair<float, string>> ranked = new List<KeyValuePair<float, string>>();
            foreach (string name in pool)
            {
                GameObject prefab = Prefab(name);
                if (prefab == null) continue;
                Bounds b = ModelBounds(prefab);
                float a = Mathf.Max(b.size.x, b.size.z), c = Mathf.Min(b.size.x, b.size.z);
                float A = Mathf.Max(size.x, size.z), C = Mathf.Min(size.x, size.z);
                float mismatch = Mathf.Abs(Mathf.Log(A / a)) + Mathf.Abs(Mathf.Log(C / c));
                ranked.Add(new KeyValuePair<float, string>(mismatch, name));
            }

            ranked.Sort((x, y) => x.Key.CompareTo(y.Key));
            int pick = Mathf.Abs(seed.GetHashCode()) % Mathf.Min(3, ranked.Count);
            return ranked[pick].Value;
        }

        private static void Tower(BlockoutVolume volume)
        {
            // A stone plinth (the box itself, kept visible with a stone look) carries the FK tower on top.
            GameObject prefab = Prefab("SM_Bld_Preset_Tower_01_Optimized");
            Bounds b = ModelBounds(prefab);
            float s = volume.Size.x / Mathf.Max(b.size.x, b.size.z);
            float topHeight = b.size.y * s;
            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            instance.transform.localScale = Vector3.one * s;
            instance.transform.localPosition = new Vector3(-b.center.x * s, volume.Size.y - topHeight - b.min.y * s, -b.center.z * s);
            Remap(instance);
            // A castle tower piece, stretched, carries the tower model up to the landmark's full height.
            float shaft = volume.Size.y - topHeight + 0.6f;
            GameObject shaftPrefab = Prefab("SM_Bld_Castle_Wall_Tower_L_01");
            Bounds sb = ModelBounds(shaftPrefab);
            GameObject shaftInstance = (GameObject)PrefabUtility.InstantiatePrefab(shaftPrefab, model);
            shaftInstance.name = ModelChild + "_Shaft";
            float sw = volume.Size.x * 0.92f / Mathf.Max(sb.size.x, sb.size.z);
            float sh = (shaft + volume.FoundationDepth) / sb.size.y;
            shaftInstance.transform.localScale = new Vector3(sw, sh, sw);
            shaftInstance.transform.localPosition = new Vector3(-sb.center.x * sw, -volume.FoundationDepth - sb.min.y * sh, -sb.center.z * sw);
            Remap(shaftInstance);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            BoxOf(volume).GetComponent<Renderer>().enabled = false;
            _placed++;
        }

        private static readonly string[] StoneWalls = { "SM_Bld_Castle_Wall_01", "SM_Bld_Castle_Wall_02", "SM_Bld_Castle_Wall_03", "SM_Bld_Castle_Wall_04", "SM_Bld_Castle_Wall_05" };
        private static readonly string[] BrokenWalls = { "SM_Bld_Castle_DestroyedWall_Top_01", "SM_Bld_Castle_DestroyedWall_Top_02", "SM_Bld_Castle_DestroyedWall_Middle_01" };

        /// <summary>
        /// The old wall, one piece per ~5 m: mostly mixed stone faces, now and then a broken top or a timber
        /// patch where the garrison repaired it; each piece a little higher or lower, turned and pushed so the
        /// line is not ruler-straight. Stretched to the wall's thickness so both faces show stone.
        /// </summary>

        private static void TileWall(BlockoutVolume volume)
        {
            Transform model = Clear(volume);
            GameObject holder = new GameObject(ModelChild);
            holder.transform.SetParent(model, false);
            int count = Mathf.Max(1, Mathf.RoundToInt(volume.Size.x / S.WallTile));
            float sx = volume.Size.x / (count * S.WallTile);
            System.Random random = new System.Random(volume.name.GetHashCode());
            bool ruin = volume.name.Contains("Ruin");
            for (int i = 0; i < count; i++)
            {
                double roll = random.NextDouble();
                string name = ruin || roll < S.BrokenShare ? BrokenWalls[random.Next(BrokenWalls.Length)] : StoneWalls[random.Next(StoneWalls.Length)];
                bool timber = !ruin && roll > 1.0 - S.TimberShare;
                GameObject prefab = Prefab(name) ?? Prefab("SM_Bld_Castle_Wall_04");
                Bounds b = ModelBounds(prefab);
                float sz = volume.Size.z / Mathf.Max(b.size.z, 0.1f);
                float sy = volume.Size.y / Mathf.Max(b.size.y, 0.1f) * (1f + ((float)random.NextDouble() * 2f - 1f) * S.WallHeightJitter);
                GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                float x = -volume.Size.x * 0.5f + (i + 0.5f) * S.WallTile * sx;
                tile.transform.localPosition = new Vector3(x - b.center.x * sx, -volume.FoundationDepth * 0.5f - b.min.y * sy, -b.center.z * sz + ((float)random.NextDouble() * 2f - 1f) * S.WallOffsetJitter);
                tile.transform.localRotation = Quaternion.Euler(0f, ((float)random.NextDouble() * 2f - 1f) * S.WallYawJitter, 0f);
                tile.transform.localScale = new Vector3(sx * 1.02f, sy + volume.FoundationDepth * 0.5f / Mathf.Max(b.size.y, 0.1f), sz);
                SinkToGround(tile, volume.transform, x, S.WallTile * sx, volume.Size.z);
                GameObject patchPrefab = timber ? Prefab("SM_Bld_Castle_Hoarding_Wood_Wall_01") : null;
                if (patchPrefab != null)
                {
                    // A timber repair: the castle's wooden hoarding set into the broken stretch.
                    // It stands on the ground (its own lowest point at the box's floor) and is centred in the wall's
                    // thickness, so it never hangs in the air above a broken or short stone piece.
                    GameObject patch = (GameObject)PrefabUtility.InstantiatePrefab(patchPrefab, holder.transform);
                    Bounds pb = ModelBounds(patchPrefab);
                    float px = S.WallTile * sx / Mathf.Max(pb.size.x, 0.1f);
                    float py = volume.Size.y * S.TimberPatchHeight / Mathf.Max(pb.size.y, 0.1f);
                    float pz = volume.Size.z * 1.05f / Mathf.Max(pb.size.z, 0.1f);
                    patch.transform.localScale = new Vector3(px, py, pz);
                    patch.transform.localPosition = new Vector3(x - pb.center.x * px, -pb.min.y * py, -pb.center.z * pz);
                }
            }

            Remap(holder);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            BoxOf(volume).GetComponent<Renderer>().enabled = false;
            _placed++;
        }

        /// <summary>On a slope the wall box sits on its mean ground, so a tile's downhill end can hang above the
        /// ground. Stretch the tile down until its bottom reaches 0.3 m under the lowest ground of its own span.</summary>
        private static void SinkToGround(GameObject tile, Transform wall, float x, float width, float depth)
        {
            Terrain terrain = Terrain.activeTerrain;
            float lowest = float.MaxValue;
            foreach (float u in new[] { -0.62f, -0.3f, 0f, 0.3f, 0.62f })
            {
                foreach (float v in new[] { -0.7f, 0f, 0.7f })
                {
                    Vector3 p = wall.TransformPoint(new Vector3(x + u * width, 0f, v * depth));
                    lowest = Mathf.Min(lowest, terrain.SampleHeight(p) + terrain.transform.position.y);
                }
            }

            Bounds b = new Bounds();
            bool init = false;
            foreach (Renderer r in tile.GetComponentsInChildren<Renderer>())
            {
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
            }

            float target = lowest - 0.3f;
            if (b.min.y <= target) return;
            float grow = (b.max.y - target) / Mathf.Max(b.size.y, 0.01f); // keep the top, extend the bottom
            Vector3 s = tile.transform.localScale;
            tile.transform.localScale = new Vector3(s.x, s.y * grow, s.z);
            tile.transform.position += Vector3.up * (b.max.y - (b.max.y - tile.transform.position.y) * grow - tile.transform.position.y);
        }

        private const string SpikeWall = "SM_Prop_Spike_Wall_02";
        private static readonly string[] Fortifications = { "SM_Prop_Spike_Fortification_01", "SM_Prop_Spike_Fortification_02", "SM_Prop_Spike_Fortification_03" };

       

        private static void LogWall(BlockoutVolume volume)
        {
         
            foreach (string gateName in new[] { "Gate_West", "Gate_South", "Gate_East" })
            {
                GameObject gate = GameObject.Find(gateName);
                if (gate != null && Vector3.Distance(gate.transform.position, volume.transform.position) < S.GateStoneReach)
                {
                    StoneFlank(volume);
                    return;
                }
            }

            System.Random random = new System.Random(volume.name.GetHashCode() ^ (int)(volume.transform.position.x * 13f));
            GameObject prefab = Prefab(SpikeWall);
            if (prefab == null) { _skipped++; return; }
            Bounds b = ModelBounds(prefab);
            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            float sx = (volume.Size.x + 0.2f) / b.size.x;
            float sy = (volume.Size.y + 0.4f) / b.size.y * (1f + ((float)random.NextDouble() * 2f - 1f) * S.PalisadeHeightJitter);
            instance.transform.localScale = new Vector3(sx, sy, 1.4f);
            instance.transform.localPosition = new Vector3(-b.center.x * sx, -0.4f - b.min.y * sy, -b.center.z * 1.4f);
            if (random.NextDouble() < S.FortificationChance)
            {
                GameObject spikes = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(Fortifications[random.Next(Fortifications.Length)]), model);
                spikes.name = ModelChild + "_Spikes";
                spikes.transform.localPosition = new Vector3(((float)random.NextDouble() - 0.5f) * volume.Size.x * 0.7f, 0f, 1.9f);
                spikes.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 24f - 12f, 0f);
                Remap(spikes);
                foreach (Collider c in spikes.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }

            Finish(volume, instance);
        }

        private static void StoneFlank(BlockoutVolume volume)
        {
            GameObject prefab = Prefab("SM_Bld_Castle_Wall_04");
            Bounds b = ModelBounds(prefab);
            Transform model = Clear(volume);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
            instance.name = ModelChild;
            float sx = (volume.Size.x + 0.3f) / b.size.x, sy = (volume.Size.y + 1.1f) / b.size.y, sz = 1.4f / Mathf.Max(b.size.z, 0.1f);
            instance.transform.localScale = new Vector3(sx, sy, sz);
            instance.transform.localPosition = new Vector3(-b.center.x * sx, -0.5f - b.min.y * sy, -b.center.z * sz);
            Finish(volume, instance);
        }

        private static void SwapGate(Transform gate)
        {
            GameObject prefab = Prefab("SM_Bld_Castle_Wall_Archway_02");
            if (prefab == null) return;
            Bounds b = ModelBounds(prefab);
            for (int i = gate.childCount - 1; i >= 0; i--)
            {
                if (gate.GetChild(i).name.StartsWith(ModelChild)) Object.DestroyImmediate(gate.GetChild(i).gameObject);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gate);
            instance.name = ModelChild;
            float width = BlockoutKit.GateOpening + BlockoutKit.GatePylonWidth * 2f;
            float sx = width / b.size.x, sy = BlockoutKit.GatePylonHeight / b.size.y, sz = BlockoutKit.GatePylonWidth / Mathf.Max(b.size.z, 0.1f);
            instance.transform.localScale = new Vector3(sx, sy, sz);
            instance.transform.localPosition = new Vector3(-b.center.x * sx, -0.3f - b.min.y * sy, -b.center.z * sz);
            Remap(instance);
            foreach (string pylon in new[] { "Pylon_L", "Pylon_R" })
            {
                // A squat stone tower on each pylon frames the arch and carries the stone into the wall.
                GameObject towerPrefab = Prefab("SM_Bld_Castle_Wall_Tower_M_01");
                if (towerPrefab == null) continue;
                Bounds tb = ModelBounds(towerPrefab);
                GameObject tower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab, instance.transform.parent);
                tower.name = ModelChild + "_" + pylon;
                Transform p = gate.Find(pylon);
                float ts = BlockoutKit.GatePylonWidth * 1.15f / Mathf.Max(tb.size.x, tb.size.z);
                tower.transform.localScale = new Vector3(ts, (BlockoutKit.GatePylonHeight + 1.6f) / tb.size.y, ts);
                tower.transform.localPosition = new Vector3(p.localPosition.x - tb.center.x * ts, -0.4f - tb.min.y * tower.transform.localScale.y, -tb.center.z * ts);
                Remap(tower);
                foreach (Collider c in tower.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }

            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer r in gate.GetComponentsInChildren<Renderer>())
            {
                if (!r.transform.name.StartsWith("Box")) continue;
                r.enabled = false;
            }

            _placed++;
        }

        private static readonly string[] InnProps = { "SM_Prop_Table_Wood_01", "SM_Prop_Table_Wood_02", "SM_Prop_Bench_Seat_01", "SM_Prop_Barrel_01", "SM_Prop_Bar_01" };

        /// <summary>
        /// L12: the Fantasy Kingdom tavern on the inn's footprint. Its own mesh collider is the wall (an
        /// enterable building is the one place a detailed collider is needed); the blockout walls and roof
        /// stop colliding and rendering. The model is turned so its doorway faces the square, found by
        /// probing for the gap in its collider; the inn marker moves to that door.
        /// </summary>
        private static void SwapInn(Transform inn)
        {
            GameObject prefab = Prefab("SM_Bld_Preset_Tavern_01_Optimized");
            if (prefab == null) return;
            for (int i = inn.childCount - 1; i >= 0; i--)
            {
                if (inn.GetChild(i).name.StartsWith(ModelChild)) Object.DestroyImmediate(inn.GetChild(i).gameObject);
            }

            Bounds b = ModelBounds(prefab);
            float s = Mathf.Min(18f / b.size.x, 16f / b.size.z);
            GameObject holder = new GameObject(ModelChild);
            holder.transform.SetParent(inn, false);
            GameObject tavern = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            tavern.transform.localScale = Vector3.one * s;
            tavern.transform.localPosition = new Vector3(-b.center.x * s, 0f, -b.center.z * s); // FK presets: pivot at floor level, foundation below
            Remap(tavern);

            // Door: probe inward from the outside at chest height; the direction with the deepest free run is the doorway.
            Physics.SyncTransforms();
            Vector3 centre = holder.transform.position + Vector3.up * S.InnProbeHeight;
            float bestDepth = -1f;
            Vector3 doorWorld = inn.forward;
            for (float a = 0f; a < 360f; a += S.InnProbeStep)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 from = centre + dir * 14f;
                float depth = Physics.Raycast(from, -dir, out RaycastHit hit, 14f) ? hit.distance : 14f;
                if (depth > bestDepth) { bestDepth = depth; doorWorld = dir; }
            }

            // Turn the model about the inn's centre so the door faces the square (the inn's local −X).
            Vector3 wanted = -inn.right;
            float turn = Vector3.SignedAngle(new Vector3(doorWorld.x, 0f, doorWorld.z), new Vector3(wanted.x, 0f, wanted.z), Vector3.up);
            holder.transform.RotateAround(holder.transform.position, Vector3.up, turn);

            foreach (BlockoutVolume part in inn.GetComponentsInChildren<BlockoutVolume>())
            {
                bool floor = part.name == "Floor";
                part.GetComponentInChildren<Renderer>().enabled = false;
                if (!floor && part.transform.parent.name != "Interior") part.GetComponent<BoxCollider>().enabled = false;
            }

            // Interior: FK furniture on the blockout table and counter spots.
            Transform interior = inn.Find("Interior");
            foreach (Transform spot in interior)
            {
                string propName = spot.name.StartsWith("Table") ? InnProps[Mathf.Abs(spot.name.GetHashCode()) % 2] : spot.name == "Counter" ? "SM_Prop_Bar_01" : spot.name == "Kegs" ? "SM_Prop_Barrel_01" : null;
                if (propName == null) continue;
                GameObject propPrefab = Prefab(propName);
                if (propPrefab == null) continue;
                GameObject prop = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, holder.transform);
                prop.transform.position = spot.position;
                prop.transform.rotation = spot.rotation;
                Remap(prop);
                foreach (Collider c in prop.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }

            GameObject marker = GameObject.Find("Marker_Inn");
            if (marker != null)
            {
                Vector3 door = holder.transform.position + wanted.normalized * (bestDepth > 0f ? 9.6f : 9f);
                Terrain terrain = Terrain.activeTerrain;
                door.y = terrain.SampleHeight(door) + terrain.transform.position.y;
                marker.transform.SetPositionAndRotation(door, Quaternion.LookRotation(-wanted, Vector3.up));
            }

            _placed++;
        }

        private static void SwapStall(Transform stall)
        {
            Transform roof = stall.Find("Roof");
            BlockoutVolume roofVolume = roof.GetComponent<BlockoutVolume>();
            string[] stalls = { "SM_Prop_Market_Stall_02", "SM_Prop_Market_Stall_03", "SM_Prop_Market_Stall_05", "SM_Prop_Market_Stall_06" };
            GameObject prefab = Prefab(stalls[Mathf.Abs(stall.name.GetHashCode()) % stalls.Length]);
            Bounds b = ModelBounds(prefab);
            Transform old = stall.Find(ModelChild);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stall);
            instance.name = ModelChild;
            Vector3 size = roofVolume.Size;
            bool turn = (size.x > size.z) != (b.size.x > b.size.z);
            float s = Mathf.Clamp(Mathf.Min(size.x / (turn ? b.size.z : b.size.x), size.z / (turn ? b.size.x : b.size.z)), 0.8f, 1.4f);
            instance.transform.localRotation = Quaternion.Euler(0f, turn ? 90f : 0f, 0f);
            instance.transform.localScale = Vector3.one * s;
            Remap(instance);
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // the stall's post and roof boxes collide
            foreach (Renderer r in stall.GetComponentsInChildren<Renderer>())
            {
                if (!r.transform.IsChildOf(instance.transform)) r.enabled = false;
            }

            _placed++;
        }

        private static void SwapBridge(Transform bridge)
        {
            Transform deck = bridge.Find("Deck");
            float length = deck.GetComponent<BlockoutVolume>().Size.x;
            GameObject prefab = Prefab("SM_Bld_Bridge_01");
            Bounds tileBounds = ModelBounds(prefab);
            Transform old = bridge.Find(ModelChild);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject holder = new GameObject(ModelChild);
            holder.transform.SetParent(bridge, false);
            int count = Mathf.CeilToInt(length / S.BridgeTile);
            float sx = length / (count * S.BridgeTile);
            for (int i = 0; i < count; i++)
            {
                GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                float sz = BlockoutKit.BridgeWidth / tileBounds.size.z;
                tile.transform.localPosition = new Vector3(-length * 0.5f + (i + 1) * S.BridgeTile * sx, 0f, -tileBounds.center.z * sz); // centred: the tile's pivot is not
                tile.transform.localScale = new Vector3(sx, 1f, sz);
            }

       
            GameObject rail = Prefab("SM_Bld_Bridge_Railing_01");
            float railRun = length - S.BridgeRailInset * 2f; // the rail stops short of the deck's ends
            int railCount = Mathf.CeilToInt(railRun / S.BridgeRailTile);
            float railScale = railRun / (railCount * S.BridgeRailTile);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < railCount; i++)
                {
                    GameObject piece = (GameObject)PrefabUtility.InstantiatePrefab(rail, holder.transform);
                    piece.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    piece.transform.localPosition = new Vector3(-railRun * 0.5f + i * S.BridgeRailTile * railScale, 0f, side * (BlockoutKit.BridgeWidth * 0.5f - S.BridgeRailInset));
                    piece.transform.localScale = new Vector3(1f, S.BridgeRailScaleY, railScale);
                }

                Transform railing = bridge.Find(side < 0f ? "Railing_S" : "Railing_N");
                BlockoutVolume railVolume = railing.GetComponent<BlockoutVolume>();
                railVolume.SetSize(new Vector3(railVolume.Size.x, S.BridgeRailHeight, railVolume.Size.z));
                railing.GetComponentInChildren<Renderer>().enabled = false;
            }

          
            GameObject log = Prefab("SM_Prop_Log_02");
            Terrain terrain = Terrain.activeTerrain;
            float deckUnder = -S.BridgeDeckUnderside;
            foreach (float x in BridgeBents)
            {
                float bx = x * length;
                Vector3 capLocal = new Vector3(bx, deckUnder - S.BridgeLogRadius, 0f);
                GameObject cap = (GameObject)PrefabUtility.InstantiatePrefab(log, holder.transform);
                cap.transform.localPosition = capLocal;
                cap.transform.localRotation = Quaternion.identity; // the log lies along local z, across the deck
                cap.transform.localScale = new Vector3(S.BridgeLogThickness, S.BridgeLogThickness, (BlockoutKit.BridgeWidth + S.BridgeCapOverhang) / S.BridgeLogLength);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 foot = bridge.TransformPoint(new Vector3(bx, 0f, side * (BlockoutKit.BridgeWidth * 0.5f - S.BridgePostInset)));
                    float bed = terrain.SampleHeight(foot) + terrain.transform.position.y - S.BridgePostSink - bridge.position.y;
                    float top = deckUnder - S.BridgeLogRadius * 2f;
                    GameObject post = (GameObject)PrefabUtility.InstantiatePrefab(log, holder.transform);
                    post.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    post.transform.localScale = new Vector3(S.BridgeLogThickness, S.BridgeLogThickness, (top - bed) / S.BridgeLogLength);
                    post.transform.localPosition = new Vector3(bx, (top + bed) * 0.5f, side * (BlockoutKit.BridgeWidth * 0.5f - S.BridgePostInset));
                }
            }

            Remap(holder);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // deck and railing boxes collide
            deck.GetComponentInChildren<Renderer>().enabled = false;
            _placed++;
        }

        private static Transform BoxOf(BlockoutVolume volume)
        {
            return volume.transform.GetChild(0).Find("Box");
        }

        private static void Hide(BlockoutVolume volume)
        {
            BoxOf(volume).GetComponent<Renderer>().enabled = false;
        }

        private static Transform Clear(BlockoutVolume volume)
        {
            Transform model = volume.transform.GetChild(0); // Root → <Kind>Model → Box
            for (int i = model.childCount - 1; i >= 0; i--)
            {
                if (model.GetChild(i).name.StartsWith(ModelChild)) Object.DestroyImmediate(model.GetChild(i).gameObject);
            }

            return model;
        }

        /// <summary>A box sits on its footprint's mean ground; on a slope a model's downhill edge then hangs.
        /// Lower the model by that gap (within reason) so it rests on its lowest ground.</summary>
        private static void SettleModel(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            Terrain terrain = Terrain.activeTerrain;
            float lowest = float.MaxValue;
            foreach (Vector3 p in new[] { b.center, new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.max.z) })
            {
                lowest = Mathf.Min(lowest, terrain.SampleHeight(p) + terrain.transform.position.y);
            }

            float gap = b.min.y - lowest;
            if (gap > S.SettleGapMin && gap < S.SettleGapMax) instance.transform.position -= Vector3.up * (gap - 0.08f);
        }

        private static void Finish(BlockoutVolume volume, GameObject instance)
        {
            SettleModel(instance);
            Remap(instance);
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // the box's collider stays the truth
            Transform box = BoxOf(volume);
            if (box != null) box.GetComponent<Renderer>().enabled = false;
            _placed++;
        }

        // ---------------------------------------------------------------- assets

        internal static GameObject Prefab(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { FkPrefabs, GwcPrefabs }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            GameLog.Warning("Prefab not found: " + name, LogGroup);
            return null;
        }

        private static Bounds ModelBounds(GameObject prefab)
        {
            if (BoundsCache.TryGetValue(prefab.name, out Bounds cached)) return cached;
            Bounds b = new Bounds();
            bool init = false;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                Matrix4x4 m = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Bounds mb = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint(corner);
                    if (!init) { b = new Bounds(p, Vector3.zero); init = true; } else b.Encapsulate(p);
                }
            }

            BoundsCache[prefab.name] = b;
            return b;
        }

        /// <summary>Swaps every Built-in Standard material on the instance for its URP Lit copy.</summary>
        internal static void Remap(GameObject instance)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || materials[i].shader.name != "Standard") continue;
                    materials[i] = UrpCopy(materials[i]);
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static Material UrpCopy(Material source)
        {
            if (MaterialMap.TryGetValue(source, out Material copy)) return copy;
            string path = MaterialFolder + "/" + source.name + "_URP.mat";
            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (copy == null)
            {
                if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Game/Art/Materials", "Synty");
                copy = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                Texture main = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                copy.SetTexture("_BaseMap", main);
                copy.SetColor("_BaseColor", source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
                copy.SetFloat("_Smoothness", source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") * 0.5f : 0.1f);
                copy.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
                if (source.HasProperty("_Cutoff") && source.IsKeywordEnabled("_ALPHATEST_ON"))
                {
                    copy.SetFloat("_AlphaClip", 1f);
                    copy.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
                    copy.EnableKeyword("_ALPHATEST_ON");
                }

                copy.enableInstancing = true;
                AssetDatabase.CreateAsset(copy, path);
            }

            MaterialMap[source] = copy;
            return copy;
        }

        private static Material StoneMaterial()
        {
            const string path = MaterialFolder + "/M_Stone_Plinth.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Game/Art/Materials", "Synty");
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.56f, 0.54f, 0.5f));
            m.SetFloat("_Smoothness", 0.08f);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
