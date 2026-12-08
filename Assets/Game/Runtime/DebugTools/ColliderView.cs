using System.Collections.Generic;
using UnityEngine;

namespace Game.Runtime.DebugTools
{
   
    [ExecuteAlways]
    public sealed class ColliderView : MonoBehaviour
    {
        [SerializeField, Tooltip("Show every collider as a transparent shape.\nTüm collider'ları saydam şekil olarak göster.")]
        private bool _show;
        [SerializeField] private ColliderViewSo _settings;

        private readonly List<GameObject> _shapes = new List<GameObject>();
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private bool _shown;
        private Mesh _cube, _sphere, _capsule;

        private void OnEnable() => _shown = false;

        private void OnDisable() => Clear();

#if UNITY_EDITOR
        // In edit mode Update only runs when the scene changes; ask for one after the box is ticked.
        private void OnValidate() => UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif

        private void Update()
        {
            if (_show == _shown) return;
            Clear();
            if (_show) Build();
            _shown = _show;
        }

        private void Build()
        {
            _cube = Primitive(PrimitiveType.Cube);
            _sphere = Primitive(PrimitiveType.Sphere);
            _capsule = Primitive(PrimitiveType.Capsule);
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c is TerrainCollider) continue;
                Color colour = c.isTrigger ? _settings.TriggerColour : _settings.ColourFor(c.gameObject.layer);
                colour.a = _settings.Alpha;
                switch (c)
                {
                    case BoxCollider b: Shape(c.transform, _cube, b.center, b.size, colour); break;
                    case SphereCollider s: Shape(c.transform, _sphere, s.center, Vector3.one * s.radius * 2f, colour); break;
                    case CapsuleCollider k: Shape(c.transform, _capsule, k.center, new Vector3(k.radius * 2f, k.height * 0.5f, k.radius * 2f), colour, k.direction); break;
                    case MeshCollider m when m.sharedMesh != null: Shape(c.transform, m.sharedMesh, Vector3.zero, Vector3.one, colour); break;
                    case CharacterController cc: Shape(c.transform, _capsule, cc.center, new Vector3(cc.radius * 2f, cc.height * 0.5f, cc.radius * 2f), colour); break;
                }
            }
        }

        private void Shape(Transform owner, Mesh mesh, Vector3 centre, Vector3 size, Color colour, int axis = 1)
        {
            GameObject shape = new GameObject("ColliderView") { hideFlags = HideFlags.HideAndDontSave };
            shape.transform.SetParent(owner, false);
            shape.transform.localPosition = centre;
            shape.transform.localRotation = axis == 0 ? Quaternion.Euler(0f, 0f, 90f) : axis == 2 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            shape.transform.localScale = size;
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = shape.AddComponent<MeshRenderer>();
            r.sharedMaterial = Material(colour);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _shapes.Add(shape);
        }

        private Material Material(Color colour)
        {
            if (_materials.TryGetValue(colour, out Material m)) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", colour);
            _materials[colour] = m;
            return m;
        }

        private void Clear()
        {
            foreach (GameObject s in _shapes) if (s != null) DestroyImmediate(s);
            _shapes.Clear();
            foreach (Material m in _materials.Values) DestroyImmediate(m);
            _materials.Clear();
        }

        private static Mesh Primitive(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
            return mesh;
        }
    }
}
