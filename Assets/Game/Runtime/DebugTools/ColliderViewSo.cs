using System;
using UnityEngine;

namespace Game.Runtime.DebugTools
{
    /// <summary>Colours and opacity of the collider view, per physics layer.</summary>
    [CreateAssetMenu(menuName = "Thornwatch/Collider View Settings", fileName = "ColliderView")]
    public sealed class ColliderViewSo : ScriptableObject
    {
        [Serializable]
        public struct LayerColour
        {
            public string Layer;
            public Color Colour;
        }

        [SerializeField, Range(0.02f, 0.6f), Tooltip("Opacity of the collider shapes.\nCollider şekillerinin saydamlığı (opaklık).")]
        private float _alpha = 0.16f;
        [SerializeField, Tooltip("Colour of colliders on layers not listed below.\nAşağıda olmayan katmanlardaki collider'ların rengi.")]
        private Color _otherColour = new Color(1f, 1f, 1f);
        [SerializeField] private LayerColour[] _layers =
        {
            new LayerColour { Layer = "Blockout", Colour = new Color(1f, 0.55f, 0.1f) },
            new LayerColour { Layer = "PlayerBlocker", Colour = new Color(1f, 0.15f, 0.2f) },
            new LayerColour { Layer = "Interior", Colour = new Color(0.3f, 0.6f, 1f) },
            new LayerColour { Layer = "Default", Colour = new Color(0.35f, 1f, 0.45f) }
        };
        [SerializeField, Tooltip("Colour of trigger volumes (exit zones, out-of-bounds).\nTrigger hacimlerinin rengi (çıkış, sınır dışı).")]
        private Color _triggerColour = new Color(0.85f, 0.3f, 1f);

        public float Alpha => _alpha;
        public Color TriggerColour => _triggerColour;

        public Color ColourFor(int layer)
        {
            string name = LayerMask.LayerToName(layer);
            foreach (LayerColour l in _layers) if (l.Layer == name) return l.Colour;
            return _otherColour;
        }
    }
}
