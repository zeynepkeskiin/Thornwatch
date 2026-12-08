using System;
using UnityEngine;

namespace Game.Runtime.LightingSystem
{
    /// <summary>
    /// The two lighting moods of the town and how long the change between them takes. Everything the
    /// DayNightController blends lives here, so a lighting artist tunes this asset, not code.
    /// </summary>
    [CreateAssetMenu(menuName = "Thornwatch/Day Night Settings", fileName = "DayNight")]
    public sealed class DayNightSo : ScriptableObject
    {
        [Serializable]
        public struct Preset
        {
            [Tooltip("Sun (or moon) rotation in degrees.\nGüneşin (ya da ayın) açısı, derece.")]
            public Vector3 SunEuler;
            public Color SunColor;
            [Min(0f)] public float SunIntensity;
            [Tooltip("Shadow strength of the sun/moon, 0–1.\nGüneş/ay gölgesinin gücü, 0–1.")]
            [Range(0f, 1f)] public float ShadowStrength;
            [Header("Ambient (trilight)")]
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            [Header("Distance fog (linear, cheap)")]
            public Color FogColor;
            [Min(0f)] public float FogStart;
            [Min(0f)] public float FogEnd;
            [Header("Procedural sky")]
            public Color SkyTint;
            public Color SkyGround;
            [Min(0f)] public float SkyExposure;
            [Min(0f)] public float AtmosphereThickness;
            [Tooltip("How far the background mountain cards blend toward the fog colour, 0–1.\nUzak dağ kartlarının sis rengine ne kadar yaklaşacağı, 0–1.")]
            [Range(0f, 1f)] public float HorizonToFog;
            [Tooltip("Sunlit and shaded colour of the sky's clouds.\nBulutların aydınlık ve gölge rengi.")]
            public Color CloudLit;
            public Color CloudShade;
            [Header("Lamps and post effects")]
            [Tooltip("Lamp, torch and window light multiplier (0 = off).\nLamba, meşale ve pencere ışığı çarpanı (0 = kapalı).")]
            [Min(0f)] public float LampLevel;
            [Tooltip("Weight of the night post-processing volume, 0–1.\nGece post-processing volume ağırlığı, 0–1.")]
            [Range(0f, 1f)] public float NightVolumeWeight;
        }

        [SerializeField] private Preset _day;
        [SerializeField] private Preset _night;
        [SerializeField, Min(0.1f), Tooltip("Seconds the change between day and night takes.\nGündüz-gece geçişinin süresi (saniye).")]
        private float _transitionSeconds = 4.3f;
        [SerializeField, Tooltip("Start the scene at night.\nSahne gece başlasın.")]
        private bool _startAtNight;

        public Preset Day => _day;
        public Preset Night => _night;
        public float TransitionSeconds => _transitionSeconds;
        public bool StartAtNight => _startAtNight;
    }
}
