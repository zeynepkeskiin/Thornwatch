using Game.Runtime.LightingSystem;
using UnityEngine;

namespace Game.Runtime.Ambience
{
  
    public sealed class AmbienceAudio : MonoBehaviour
    {
        [SerializeField] private DayNightController _dayNight;
        [SerializeField] private AudioSource _day;
        [SerializeField] private AudioSource _night;
        [SerializeField, Range(0f, 1f), Tooltip("Loudness of the ambience beds.\nOrtam seslerinin yüksekliği.")]
        private float _volume = 0.55f;

        private void OnEnable()
        {
            _day.Play();
            _night.Play();
        }

        private void Update()
        {
            float night = _dayNight.Blend;
            _day.volume = _volume * Mathf.Sqrt(1f - night); // equal-power cross-fade
            _night.volume = _volume * Mathf.Sqrt(night);
        }
    }
}
