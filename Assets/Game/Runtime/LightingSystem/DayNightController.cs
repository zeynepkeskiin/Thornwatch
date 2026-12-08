using System.Collections.Generic;
using Game.Runtime.Core;
using Game.Runtime.PlayerSystem;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Runtime.LightingSystem
{
    /// <summary>
    /// Day and night while playing (L10). N / pad Select / the corner button toggles; the two presets of
    /// <see cref="DayNightSo"/> blend over a few seconds: sun or moon, trilight ambient, linear fog, the
    /// procedural sky, the background mountains' tint, every lamp, torch and window light, flame effects
    /// and the night post-processing volume. Indirect light comes from the two baked APV lighting
    /// scenarios ("Day", "Night"), blended here; lamps are Baked lights, only their flames switch.
    /// </summary>
    public sealed class DayNightController : MonoBehaviour
    {
        private const string LogGroup = "DayNight";
        private const string DayScenario = "Day", NightScenario = "Night";

        [SerializeField] private DayNightSo _settings;
        [SerializeField] private Light _sun;
        [SerializeField] private Volume _nightVolume;
        [SerializeField, Tooltip("Parent of every lamp, torch and window light (and their flames).\nTüm lamba, meşale ve pencere ışıklarının (ve alevlerinin) parent'ı.")]
        private Transform _lamps;
        [SerializeField, Tooltip("Template of the procedural sky; a copy is used at runtime.\nProsedürel gökyüzü şablonu; oyunda kopyası kullanılır.")]
        private Material _skyTemplate;
        [SerializeField, Tooltip("The background mountain materials, nearest ring first.\nUzak dağ malzemeleri, en yakın halka önce.")]
        private Material[] _horizon;
        [SerializeField, Tooltip("Reflection probes re-rendered when day or night has fully set in.\nGündüz/gece tam oturunca yeniden çizilen yansıma probe'ları.")]
        private ReflectionProbe[] _probes;
        [SerializeField, Tooltip("The cloud dome material.\nBulut kubbesi malzemesi.")]
        private Material _clouds;
        [SerializeField, Tooltip("Window glass materials that glow warm at night.\nGece sıcak yanan pencere camı malzemeleri.")]
        private Material[] _windowGlass;
        [SerializeField, ColorUsage(false, true), Tooltip("Window glow at full night (HDR).\nTam gecede pencere parlaması (HDR).")]
        private Color _windowGlow = new Color(2.1f, 1.25f, 0.55f);

        private readonly List<Light> _lampLights = new List<Light>();
        private readonly List<float> _lampBase = new List<float>();
        private readonly List<GameObject> _flames = new List<GameObject>();
        private Color[] _horizonDay;
        private Material _sky;
        private PlayerInputReader _input;
        private float _blend, _target;
        private bool _ready;

        public bool IsNight => _target > 0.5f;

        /// <summary>0 = day, 1 = night, eased; sound and other listeners follow it.</summary>
        public float Blend => Mathf.SmoothStep(0f, 1f, _blend);

        public void Init(PlayerInputReader input)
        {
            _input = input;
            foreach (Light l in _lamps.GetComponentsInChildren<Light>(true))
            {
                _lampLights.Add(l);
                _lampBase.Add(l.intensity);
            }

            foreach (ParticleSystem p in _lamps.GetComponentsInChildren<ParticleSystem>(true)) _flames.Add(p.gameObject);
            _horizonDay = new Color[_horizon.Length];
            for (int i = 0; i < _horizon.Length; i++) _horizonDay[i] = _horizon[i].GetColor("_BaseColor");
            _sky = new Material(_skyTemplate);
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            if (ProbeReferenceVolume.instance.isInitialized) ProbeReferenceVolume.instance.lightingScenario = DayScenario;
            _blend = _target = _settings.StartAtNight ? 1f : 0f;
            Apply(_blend);
            RenderProbes();
            _ready = true;
        }

        public void DeInit()
        {
            _ready = false;
            for (int i = 0; i < _horizon.Length; i++) _horizon[i].SetColor("_BaseColor", _horizonDay[i]); // the assets are shared
            foreach (Material glass in _windowGlass) glass.SetColor("_EmissionColor", Color.black);
            _clouds.SetColor("_CloudColor", _settings.Day.CloudLit);
            _clouds.SetColor("_ShadeColor", _settings.Day.CloudShade);
            Destroy(_sky);
        }

        /// <summary>Switches toward the other mood (the corner button calls this too).</summary>
        public void Toggle()
        {
            _target = _target > 0.5f ? 0f : 1f;
            GameLog.Log(_target > 0.5f ? "Night falls" : "Day breaks", LogGroup);
        }

        private void Update()
        {
            if (!_ready) return;
            if (_input.DayNightTogglePressed) Toggle();
            if (Mathf.Approximately(_blend, _target)) return;
            _blend = Mathf.MoveTowards(_blend, _target, Time.deltaTime / _settings.TransitionSeconds);
            Apply(Mathf.SmoothStep(0f, 1f, _blend));
            if (Mathf.Approximately(_blend, _target)) RenderProbes();
        }

        private void RenderProbes()
        {
            foreach (ReflectionProbe probe in _probes) probe.RenderProbe();
        }

        private void Apply(float t)
        {
            DayNightSo.Preset d = _settings.Day, n = _settings.Night;
            _sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(d.SunEuler), Quaternion.Euler(n.SunEuler), t);
            _sun.color = Color.Lerp(d.SunColor, n.SunColor, t);
            _sun.intensity = Mathf.Lerp(d.SunIntensity, n.SunIntensity, t);
            _sun.shadowStrength = Mathf.Lerp(d.ShadowStrength, n.ShadowStrength, t);
            RenderSettings.ambientSkyColor = Color.Lerp(d.AmbientSky, n.AmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(d.AmbientEquator, n.AmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(d.AmbientGround, n.AmbientGround, t);
            Color fog = Color.Lerp(d.FogColor, n.FogColor, t);
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = Mathf.Lerp(d.FogStart, n.FogStart, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(d.FogEnd, n.FogEnd, t);
            _sky.SetColor("_SkyTint", Color.Lerp(d.SkyTint, n.SkyTint, t));
            _sky.SetColor("_GroundColor", Color.Lerp(d.SkyGround, n.SkyGround, t));
            _sky.SetFloat("_Exposure", Mathf.Lerp(d.SkyExposure, n.SkyExposure, t));
            _sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(d.AtmosphereThickness, n.AtmosphereThickness, t));
            float toFog = Mathf.Lerp(d.HorizonToFog, n.HorizonToFog, t);
            for (int i = 0; i < _horizon.Length; i++) _horizon[i].SetColor("_BaseColor", Color.Lerp(_horizonDay[i], fog.linear, toFog)); // HDR (linear) colour
            _clouds.SetColor("_CloudColor", Color.Lerp(d.CloudLit, n.CloudLit, t));
            _clouds.SetColor("_ShadeColor", Color.Lerp(d.CloudShade, n.CloudShade, t));
            float lamp = Mathf.Lerp(d.LampLevel, n.LampLevel, t);
            for (int i = 0; i < _lampLights.Count; i++)
            {
                _lampLights[i].intensity = _lampBase[i] * lamp;
                _lampLights[i].enabled = lamp > 0.01f;
            }

            foreach (GameObject flame in _flames) flame.SetActive(lamp > 0.25f);
            foreach (Material glass in _windowGlass) glass.SetColor("_EmissionColor", _windowGlow * Mathf.Clamp01(lamp));
            _nightVolume.weight = Mathf.Lerp(d.NightVolumeWeight, n.NightVolumeWeight, t);
            if (ProbeReferenceVolume.instance.isInitialized) ProbeReferenceVolume.instance.BlendLightingScenario(NightScenario, t);
        }
    }
}
