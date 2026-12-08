using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// Trigger that fills an enterable room. While the player is inside, the roof renderers are off so
    /// both cameras see into the room (from above it reads as a cut-away).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class InteriorVolume : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [SerializeField, Tooltip("Renderers hidden while the player is inside.\nOyuncu içerideyken gizlenen görseller.")]
        private Renderer[] _roofRenderers;

        public void Init()
        {
            SetRoofVisible(true);
        }

        public void DeInit()
        {
            SetRoofVisible(true);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(PlayerTag))
            {
                SetRoofVisible(false);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(PlayerTag))
            {
                SetRoofVisible(true);
            }
        }

        private void SetRoofVisible(bool visible)
        {
            foreach (Renderer roof in _roofRenderers)
            {
                roof.enabled = visible;
            }
        }
    }
}
