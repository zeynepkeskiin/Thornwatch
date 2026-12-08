using UnityEngine;

namespace Game.Runtime.PlayerSystem
{
    /// <summary>
    /// Puts the player on a marker. The CharacterController is switched off for the move, because
    /// it overwrites a transform change made while it is active.
    /// </summary>
    public sealed class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private CharacterController _controller;
        [SerializeField, Tooltip("The visual that faces the marker's forward after a respawn.\nYeniden doğunca marker yönüne bakan görsel.")]
        private Transform _model;

        public void Teleport(Transform marker)
        {
            _controller.enabled = false;
            transform.position = marker.position;
            _model.rotation = Quaternion.Euler(0f, marker.eulerAngles.y, 0f);
            _controller.enabled = true;
        }
    }
}
