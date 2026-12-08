using Game.Runtime.TownSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Scaffold
{
    /// <summary>
    /// Creates the blockout kit once: one shared material per category, the palette, and one prefab per
    /// kind (single boxes, composites, blocker, signpost). Later calls return the existing assets.
    /// </summary>
    public static class BlockoutKit
    {
        public const string PaletteFolder = "Assets/Game/Art/Materials/Blockout";
        public const string PalettePath = "Assets/Game/Data/Gameplay/BlockoutPalette.asset";
        public const string PrefabFolder = "Assets/Game/Prefabs/Blockout";

        public const float DefaultFoundation = 1f;

        // Gate (4.7): opening 7 wide × 5 high, pylons 3 × 7 × 3, lintel across the top.
        public const float GateOpening = 7f, GateOpeningHeight = 5f, GatePylonWidth = 3f, GatePylonHeight = 7f;

        // Stall: four posts and a roof slab; the NPC stands in the open space under it.
        public const float StallPostWidth = 0.2f, StallRoofThickness = 0.3f, StallPostInset = 0.15f;

        // Bridge (4.7): deck 22 × 0.6 × 6, railings 1.1 high both sides.
        public const float BridgeLength = 22f, BridgeWidth = 6f, BridgeDeckThickness = 0.6f, RailingHeight = 1.1f, RailingThickness = 0.2f;

        // Signpost: a post and a board with the destination written on both faces.
        private const float SignPostHeight = 2.4f, SignPostWidth = 0.3f;
        private static readonly Vector3 SignBoardSize = new Vector3(1.8f, 0.7f, 0.12f);
        private const float SignBoardY = 1.8f, SignTextSize = 2.2f, SignTextOffset = 0.07f;
        private static readonly Vector2 SignTextArea = new Vector2(1.7f, 0.6f);

        private static readonly Color[] CategoryColors =
        {
            new Color(0.85f, 0.25f, 0.25f), // Landmark — the one red thing
            new Color(0.95f, 0.75f, 0.25f), // Service — gold
            new Color(0.95f, 0.50f, 0.20f), // Inn — orange
            new Color(0.45f, 0.52f, 0.62f), // Military — steel
            new Color(0.62f, 0.48f, 0.78f), // Civic — violet
            new Color(0.86f, 0.83f, 0.76f), // House — warm white
            new Color(0.55f, 0.52f, 0.48f), // Wall — stone
            new Color(0.33f, 0.29f, 0.27f), // Gate — dark
            new Color(0.55f, 0.40f, 0.25f), // Bridge — timber
            new Color(0.62f, 0.56f, 0.42f)  // Prop — tan
        };

        public static BlockoutPaletteSo Palette()
        {
            BlockoutPaletteSo palette = AssetDatabase.LoadAssetAtPath<BlockoutPaletteSo>(PalettePath);
            if (palette != null)
            {
                return palette;
            }

            string[] names = System.Enum.GetNames(typeof(BlockoutCategory));
            palette = ScriptableObject.CreateInstance<BlockoutPaletteSo>();
            palette.Materials = new Material[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", CategoryColors[i]);
                material.enableInstancing = true;
                AssetDatabase.CreateAsset(material, PaletteFolder + "/Mat_Blockout_" + names[i] + ".mat");
                palette.Materials[i] = material;
            }

            AssetDatabase.CreateAsset(palette, PalettePath);
            return palette;
        }

        /// <summary>Root (BlockoutVolume, BoxCollider) → NameModel → Box.</summary>
        public static GameObject CreatePart(string name, Vector3 size, BlockoutCategory category, float foundation, bool solid)
        {
            GameObject root = new GameObject(name);
            root.layer = LayerMask.NameToLayer("Blockout");
            BoxCollider collider = root.AddComponent<BoxCollider>();

            GameObject model = new GameObject(name + "Model");
            model.layer = root.layer;
            model.transform.SetParent(root.transform, false);

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Box";
            box.layer = root.layer;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(model.transform, false);

            BlockoutVolume volume = root.AddComponent<BlockoutVolume>();
            volume.Setup(size, category, foundation, solid, Palette(), box.transform, collider);
            return root;
        }

        public static GameObject SingleBoxPrefab(string kind, Vector3 size, BlockoutCategory category)
        {
            string path = PrefabFolder + "/" + kind + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject root = CreatePart(kind, size, category, DefaultFoundation, true);
            return Save(root, path);
        }

        public static GameObject GatePrefab()
        {
            string path = PrefabFolder + "/Gate.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject root = new GameObject("Gate");
            root.layer = LayerMask.NameToLayer("Blockout");
            float pylonOffset = (GateOpening + GatePylonWidth) * 0.5f;
            float lintelWidth = GateOpening + GatePylonWidth * 2f;
            AddPart(root, "Pylon_L", new Vector3(-pylonOffset, 0f, 0f), new Vector3(GatePylonWidth, GatePylonHeight, GatePylonWidth), BlockoutCategory.Gate, DefaultFoundation);
            AddPart(root, "Pylon_R", new Vector3(pylonOffset, 0f, 0f), new Vector3(GatePylonWidth, GatePylonHeight, GatePylonWidth), BlockoutCategory.Gate, DefaultFoundation);
            AddPart(root, "Lintel", new Vector3(0f, GateOpeningHeight, 0f), new Vector3(lintelWidth, GatePylonHeight - GateOpeningHeight, GatePylonWidth), BlockoutCategory.Gate, 0f);
            return Save(root, path);
        }

        public static GameObject StallPrefab()
        {
            string path = PrefabFolder + "/Stall.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject root = new GameObject("Stall");
            root.layer = LayerMask.NameToLayer("Blockout");
            for (int i = 0; i < 4; i++)
            {
                AddPart(root, "Post_" + i, Vector3.zero, Vector3.one, BlockoutCategory.Prop, DefaultFoundation);
            }

            AddPart(root, "Roof", Vector3.zero, Vector3.one, BlockoutCategory.Prop, 0f);
            LayoutStall(root, new Vector3(4f, 3f, 5f));
            return Save(root, path);
        }

        /// <summary>Places the four posts at the corners and the roof on top for a stall of this size.</summary>
        public static void LayoutStall(GameObject stall, Vector3 size)
        {
            float postHeight = size.y - StallRoofThickness;
            float x = size.x * 0.5f - StallPostInset;
            float z = size.z * 0.5f - StallPostInset;
            Vector3[] corners = { new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z) };
            for (int i = 0; i < 4; i++)
            {
                Transform post = stall.transform.Find("Post_" + i);
                post.localPosition = corners[i];
                post.GetComponent<BlockoutVolume>().Configure(new Vector3(StallPostWidth, postHeight, StallPostWidth), BlockoutCategory.Prop, DefaultFoundation);
            }

            Transform roof = stall.transform.Find("Roof");
            roof.localPosition = new Vector3(0f, postHeight, 0f);
            roof.GetComponent<BlockoutVolume>().Configure(new Vector3(size.x, StallRoofThickness, size.z), BlockoutCategory.Service, 0f);
        }

        public static GameObject BridgePrefab()
        {
            string path = PrefabFolder + "/Bridge.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            // Pivot = centre of the deck's top surface, so the walkable height is the root's y.
            GameObject root = new GameObject("Bridge");
            root.layer = LayerMask.NameToLayer("Blockout");
            AddPart(root, "Deck", new Vector3(0f, -BridgeDeckThickness, 0f), new Vector3(BridgeLength, BridgeDeckThickness, BridgeWidth), BlockoutCategory.Bridge, 0f);
            float railZ = (BridgeWidth - RailingThickness) * 0.5f;
            AddPart(root, "Railing_N", new Vector3(0f, 0f, railZ), new Vector3(BridgeLength, RailingHeight, RailingThickness), BlockoutCategory.Bridge, 0f);
            AddPart(root, "Railing_S", new Vector3(0f, 0f, -railZ), new Vector3(BridgeLength, RailingHeight, RailingThickness), BlockoutCategory.Bridge, 0f);
            return Save(root, path);
        }

        /// <summary>Invisible boundary: a BoxCollider on the PlayerBlocker layer, sized per instance.</summary>
        public static GameObject BlockerPrefab()
        {
            string path = PrefabFolder + "/Blocker.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject root = new GameObject("Blocker");
            root.layer = LayerMask.NameToLayer("PlayerBlocker");
            root.AddComponent<BoxCollider>();
            return Save(root, path);
        }

        public static GameObject SignpostPrefab()
        {
            string path = PrefabFolder + "/Signpost.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject root = new GameObject("Signpost");
            root.layer = LayerMask.NameToLayer("Blockout");
            AddPart(root, "Post", Vector3.zero, new Vector3(SignPostWidth, SignPostHeight, SignPostWidth), BlockoutCategory.Prop, DefaultFoundation);
            AddPart(root, "Board", new Vector3(0f, SignBoardY, 0f), SignBoardSize, BlockoutCategory.Gate, 0f);
            float textY = SignBoardY + SignBoardSize.y * 0.5f;
            AddSignText(root, "Text_Front", new Vector3(0f, textY, -(SignBoardSize.z * 0.5f + SignTextOffset)), 0f);
            AddSignText(root, "Text_Back", new Vector3(0f, textY, SignBoardSize.z * 0.5f + SignTextOffset), 180f);
            return Save(root, path);
        }

        private static void AddSignText(GameObject root, string name, Vector3 position, float yaw)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(root.transform, false);
            textObject.transform.localPosition = position;
            textObject.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.fontSize = SignTextSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMax = SignTextSize;
            text.fontSizeMin = SignTextSize * 0.25f;
            text.rectTransform.sizeDelta = SignTextArea;
            text.color = Color.white;
            text.text = "Destination";
        }

        public static void SetSignText(GameObject signpost, string text)
        {
            foreach (TextMeshPro label in signpost.GetComponentsInChildren<TextMeshPro>())
            {
                label.text = text;
            }
        }

        private static void AddPart(GameObject root, string name, Vector3 localPosition, Vector3 size, BlockoutCategory category, float foundation)
        {
            GameObject part = CreatePart(name, size, category, foundation, true);
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = localPosition;
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
