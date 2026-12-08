using Game.Runtime.Core;
using Game.Runtime.PlayerSystem;
using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// The town's teleport point: the Recall key (T / pad d-pad up) puts the player on the fountain
    /// circle in the middle of the square, facing out from the fountain.
    /// </summary>
    public sealed class TownRecall : MonoBehaviour
    {
        private const string LogGroup = "Recall";

        [SerializeField, Tooltip("Where Recall lands: the arrival point on the fountain circle.\nRecall'un indiği yer: fıskiye çemberindeki varış noktası.")]
        private Transform _arrival;

        private PlayerInputReader _input;
        private PlayerRespawn _respawn;
        private bool _ready;

        public void Init(PlayerInputReader input, PlayerRespawn respawn)
        {
            _input = input;
            _respawn = respawn;
            _ready = true;
        }

        public void DeInit()
        {
            _ready = false;
        }

        private void Update()
        {
            if (!_ready || !_input.RecallPressed) return;
            _respawn.Teleport(_arrival);
            GameLog.Log("Recalled to the fountain", LogGroup);
        }
    }
}
