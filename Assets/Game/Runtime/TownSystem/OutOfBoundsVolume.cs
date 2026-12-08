using Game.Runtime.Core;
using Game.Runtime.PlayerSystem;
using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// Safety net under the whole map. It should never fire: when it does, the player got somewhere
    /// the boundary should have stopped them, so it logs a warning with the position before returning
    /// them to the spawn marker.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class OutOfBoundsVolume : MonoBehaviour
    {
        private const string LogGroup = "Bounds";

        private PlayerRespawn _respawn;
        private Transform _spawnPoint;

        public void Init(PlayerRespawn respawn, Transform spawnPoint)
        {
            _respawn = respawn;
            _spawnPoint = spawnPoint;
        }

        public void DeInit()
        {
            _respawn = null;
            _spawnPoint = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_respawn == null || other.gameObject != _respawn.gameObject)
            {
                return;
            }

            GameLog.Warning("Player fell out of bounds at " + other.transform.position + " — a boundary is leaking.", LogGroup);
            _respawn.Teleport(_spawnPoint);
        }
    }
}
