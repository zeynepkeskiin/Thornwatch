using Game.Runtime.CameraSystem;
using Game.Runtime.LightingSystem;
using Game.Runtime.PlayerSystem;
using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// The town scene's wiring table: starts and stops the scene's systems in order. No gameplay,
    /// no settings — each system holds its own.
    /// </summary>
    public sealed class TownSceneManager : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private PlayerMotor _motor;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private PlayerCameraRig _cameraRig;
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private OutOfBoundsVolume _outOfBounds;
        [SerializeField] private ExitHud _exitHud;
        [SerializeField] private ExitZone[] _exitZones;
        [SerializeField] private InteriorVolume[] _interiors;
        [SerializeField] private TownRecall _recall;
        [SerializeField] private DayNightController _dayNight;

        private void Awake()
        {
            _input.Init();
            _respawn.Teleport(_spawnPoint);
            _cameraRig.Init(_input, _spawnPoint.eulerAngles.y);
            _motor.Init(_input, _cameraRig.Heading);
            _outOfBounds.Init(_respawn, _spawnPoint);
            _exitHud.Init();
            _recall.Init(_input, _respawn);
            _dayNight.Init(_input);
            foreach (ExitZone zone in _exitZones)
            {
                zone.Init(_exitHud);
            }

            foreach (InteriorVolume interior in _interiors)
            {
                interior.Init();
            }
        }

        private void OnDestroy()
        {
            foreach (InteriorVolume interior in _interiors)
            {
                interior.DeInit();
            }

            foreach (ExitZone zone in _exitZones)
            {
                zone.DeInit();
            }

            _dayNight.DeInit();
            _recall.DeInit();
            _exitHud.DeInit();
            _outOfBounds.DeInit();
            _motor.DeInit();
            _cameraRig.DeInit();
            _input.DeInit();
        }
    }
}
