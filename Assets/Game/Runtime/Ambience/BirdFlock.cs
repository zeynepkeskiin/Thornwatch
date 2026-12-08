using UnityEngine;

namespace Game.Runtime.Ambience
{
    /// <summary>
    /// Birds wheeling over the land: each child circles its own centre at its own height and radius, bobbing
    /// and drifting a little, wings flapping by its own Animator if the model has one.
    /// </summary>
    public sealed class BirdFlock : MonoBehaviour
    {
        [SerializeField] private AmbienceSo _settings;

        private Vector3[] _centres;
        private float[] _radius, _angle, _phase, _direction;

        private void OnEnable()
        {
            int n = transform.childCount;
            _centres = new Vector3[n];
            _radius = new float[n];
            _angle = new float[n];
            _phase = new float[n];
            _direction = new float[n];
            for (int i = 0; i < n; i++)
            {
                Transform bird = transform.GetChild(i);
                _centres[i] = bird.localPosition;
                _radius[i] = Random.Range(24f, 61f);
                _angle[i] = Random.Range(0f, 360f);
                _phase[i] = Random.Range(0f, 10f);
                _direction[i] = i % 3 == 0 ? -1f : 1f;
            }
        }

        private void Update()
        {
            for (int i = 0; i < _centres.Length; i++)
            {
                _angle[i] += _settings.BirdTurnSpeed * _direction[i] * Time.deltaTime * (40f / _radius[i]);
                float a = _angle[i] * Mathf.Deg2Rad, t = Time.time + _phase[i];
                Vector3 wander = new Vector3(Mathf.Sin(t * 0.13f), 0f, Mathf.Cos(t * 0.11f)) * _settings.BirdWander;
                Vector3 p = _centres[i] + wander + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _radius[i] + Vector3.up * (Mathf.Sin(t * 0.7f) * _settings.BirdBob);
                Transform bird = transform.GetChild(i);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * _direction[i];
                bird.localPosition = p;
                bird.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, -14f * _direction[i]); // banked into the turn
            }
        }
    }
}
