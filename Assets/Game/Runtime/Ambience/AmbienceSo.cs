using UnityEngine;

namespace Game.Runtime.Ambience
{
    /// <summary>Life in the scenery: how often fish leap and how the birds fly. Tuned here, not in code.</summary>
    [CreateAssetMenu(menuName = "Thornwatch/Ambience Settings", fileName = "Ambience")]
    public sealed class AmbienceSo : ScriptableObject
    {
        [Header("Fish")]
        [SerializeField, Min(0.5f), Tooltip("Shortest wait between two leaps (s).\nİki sıçrama arasındaki en kısa bekleme (sn).")]
        private float _leapWaitMin = 3.7f;
        [SerializeField, Min(0.5f), Tooltip("Longest wait between two leaps (s).\nİki sıçrama arasındaki en uzun bekleme (sn).")]
        private float _leapWaitMax = 9.3f;
        [SerializeField, Min(0.1f)] private float _leapSeconds = 0.83f;
        [SerializeField, Min(0.1f)] private float _leapHeight = 0.74f;
        [SerializeField, Min(0.1f)] private float _leapLength = 1.9f;

        [Header("Birds")]
        [SerializeField, Min(1f), Tooltip("Degrees per second round their circle.\nDairelerinde saniyede kaç derece dönerler.")]
        private float _birdTurnSpeed = 13.7f;
        [SerializeField, Min(0f)] private float _birdBob = 1.9f;
        [SerializeField, Min(0f)] private float _birdWander = 7.3f;

        public float LeapWaitMin => _leapWaitMin;
        public float LeapWaitMax => _leapWaitMax;
        public float LeapSeconds => _leapSeconds;
        public float LeapHeight => _leapHeight;
        public float LeapLength => _leapLength;
        public float BirdTurnSpeed => _birdTurnSpeed;
        public float BirdBob => _birdBob;
        public float BirdWander => _birdWander;
    }
}
