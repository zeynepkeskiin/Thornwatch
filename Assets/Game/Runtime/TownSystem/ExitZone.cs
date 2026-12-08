using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// Trigger just outside a gate. While the player is inside it shows where the road leads, which is
    /// how the exits are made readable without building the hunting grounds.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ExitZone : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [SerializeField, Tooltip("Destination shown on screen, e.g. \"Thornwood (Lv 20–27)\".\nEkranda gösterilen hedef, ör. \"Thornwood (Sv 20–27)\".")]
        private string _destination;

        private ExitHud _hud;

        public string Destination => _destination;

        public void Init(ExitHud hud)
        {
            _hud = hud;
        }

        public void DeInit()
        {
            _hud = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_hud != null && other.CompareTag(PlayerTag))
            {
                _hud.Show(_destination);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (_hud != null && other.CompareTag(PlayerTag))
            {
                _hud.Hide(_destination);
            }
        }
    }
}
