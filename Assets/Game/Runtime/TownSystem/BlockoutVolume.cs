using UnityEngine;

namespace Game.Runtime.TownSystem
{
    public enum BlockoutCategory
    {
        Landmark,
        Service,
        Inn,
        Military,
        Civic,
        House,
        Wall,
        Gate,
        Bridge,
        Prop
    }

    /// <summary>
    /// One blockout box. The pivot is the centre of the box's ground face; Size is the box above
    /// ground, FoundationDepth extends it below so slopes never show a gap. In the Editor it sizes its
    /// visual box and its BoxCollider and picks the category's shared material. It does nothing at
    /// runtime. In the model phase a mesh goes under the Model child and the box is switched off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BlockoutVolume : MonoBehaviour
    {
        [SerializeField, Tooltip("Width (x), height above ground (y) and depth (z) in metres. Drag the box handles in the Scene view or type here.\nGenişlik (x), yerden yükseklik (y), derinlik (z), metre. Sahnede kutunun kulplarından çekin ya da buraya yazın.")]
        private Vector3 _size = new Vector3(10f, 6f, 10f);

        [SerializeField, Tooltip("What the box stands for; picks its colour.\nKutunun neyi temsil ettiği; rengini belirler.")]
        private BlockoutCategory _category = BlockoutCategory.House;

        [SerializeField, Tooltip("Metres the box continues below its pivot, hiding gaps on slopes.\nKutunun pivotun altına uzandığı mesafe; eğimlerdeki boşlukları kapatır.")]
        private float _foundationDepth = 1f;

        [SerializeField, Tooltip("Off for parts the player walks through (trigger volumes, cut-outs).\nOyuncunun içinden geçtiği parçalar için kapalı.")]
        private bool _solid = true;

        [SerializeField, Tooltip("Category colours (Data/Gameplay/BlockoutPalette).\nKategori renkleri (Data/Gameplay/BlockoutPalette).")]
        private BlockoutPaletteSo _palette;

        [SerializeField] private Transform _box;
        [SerializeField] private BoxCollider _collider;

        public Vector3 Size => _size;
        public BlockoutCategory Category => _category;
        public float FoundationDepth => _foundationDepth;

        public void SetSize(Vector3 size)
        {
            _size = size;
            Apply();
        }

        public void Configure(Vector3 size, BlockoutCategory category, float foundationDepth)
        {
            _size = size;
            _category = category;
            _foundationDepth = foundationDepth;
            Apply();
        }

        public void Setup(Vector3 size, BlockoutCategory category, float foundationDepth, bool solid, BlockoutPaletteSo palette, Transform box, BoxCollider boxCollider)
        {
            _size = size;
            _category = category;
            _foundationDepth = foundationDepth;
            _solid = solid;
            _palette = palette;
            _box = box;
            _collider = boxCollider;
            Apply();
        }

        public void Apply()
        {
            float totalHeight = _size.y + _foundationDepth;
            Vector3 centre = new Vector3(0f, (_size.y - _foundationDepth) * 0.5f, 0f);
            Vector3 fullSize = new Vector3(_size.x, totalHeight, _size.z);

            _box.localPosition = centre;
            _box.localScale = fullSize;
            _collider.center = centre;
            _collider.size = fullSize;
            _collider.enabled = _solid;

            _box.GetComponent<Renderer>().sharedMaterial = _palette.MaterialFor(_category);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_box == null || _collider == null)
            {
                return;
            }

            // Transform writes are not allowed inside OnValidate; apply on the next editor tick.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null)
                {
                    Apply();
                }
            };
        }
#endif
    }
}
