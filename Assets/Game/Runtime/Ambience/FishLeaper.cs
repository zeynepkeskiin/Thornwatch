using UnityEngine;

namespace Game.Runtime.Ambience
{
    /// <summary>
    /// Now and then a fish leaps out of the river at one of the spots (children of this object, placed on the
    /// town and bridge reaches) and drops back with a splash. One fish, reused.
    /// </summary>
    public sealed class FishLeaper : MonoBehaviour
    {
        [SerializeField] private AmbienceSo _settings;
        [SerializeField] private Transform _fish;
        [SerializeField] private ParticleSystem _splash;

        private float _wait, _time;
        private Transform _spot;
        private Vector3 _from, _to;
        private bool _leaping;

        private void OnEnable()
        {
            _fish.gameObject.SetActive(false);
            _wait = Random.Range(_settings.LeapWaitMin, _settings.LeapWaitMax);
        }

        private void Update()
        {
            if (!_leaping)
            {
                _wait -= Time.deltaTime;
                if (_wait > 0f || transform.childCount < 3) return;
                Begin();
                return;
            }

            _time += Time.deltaTime / _settings.LeapSeconds;
            float t = Mathf.Clamp01(_time);
            Vector3 p = Vector3.Lerp(_from, _to, t) + Vector3.up * (4f * _settings.LeapHeight * t * (1f - t));
            Vector3 ahead = Vector3.Lerp(_from, _to, t + 0.05f) + Vector3.up * (4f * _settings.LeapHeight * (t + 0.05f) * (0.95f - t));
            _fish.SetPositionAndRotation(p, Quaternion.LookRotation(ahead - p));
            if (t < 1f) return;
            Splash(_to);
            _fish.gameObject.SetActive(false);
            _leaping = false;
            _wait = Random.Range(_settings.LeapWaitMin, _settings.LeapWaitMax);
        }

        private void Begin()
        {
            // Children 0 and 1 are the fish and the splash; the rest are spots.
            _spot = transform.GetChild(Random.Range(2, transform.childCount));
            Vector2 dir = Random.insideUnitCircle.normalized;
            _from = _spot.position - new Vector3(dir.x, 0f, dir.y) * (_settings.LeapLength * 0.5f);
            _to = _spot.position + new Vector3(dir.x, 0f, dir.y) * (_settings.LeapLength * 0.5f);
            _time = 0f;
            _leaping = true;
            _fish.gameObject.SetActive(true);
            Splash(_from);
        }

        private void Splash(Vector3 at)
        {
            _splash.transform.position = at;
            _splash.Play(true);
        }
    }
}
