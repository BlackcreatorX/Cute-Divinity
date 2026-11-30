using System;
using UnityEngine;
using UnityEngine.UI;

namespace CuteDivinity.UI
{
    /// <summary>
    /// Ajustes básicos del prototipo guardados en PlayerPrefs:
    ///  - Volumen maestro  → AudioListener.volume.
    ///  - Sensibilidad     → solo se guarda y se publica (SensitivityChanged / Sensitivity) para que
    ///                       cámara o input la lean cuando la necesiten. Este script no conoce a nadie.
    ///  - Brillo simulado  → alpha de una Image a pantalla completa (negra = más oscuro, blanca = más claro).
    ///
    /// IMPORTANTE: colócalo en un objeto SIEMPRE activo (p. ej. el Canvas raíz), no dentro del panel
    /// de Opciones, para que los valores se apliquen al cargar la escena aunque el panel esté oculto.
    /// Los Sliders se conectan solos por código: no hace falta configurar su On Value Changed.
    /// </summary>
    public class SettingsController : MonoBehaviour
    {
        const string VolumeKey = "settings.masterVolume";
        const string SensitivityKey = "settings.sensitivity";
        const string BrightnessKey = "settings.brightness";

        [Header("Sliders (opcionales)")]
        [SerializeField] Slider volumeSlider;
        [SerializeField] Slider sensitivitySlider;
        [SerializeField] Slider brightnessSlider;

        [Header("Rangos y valores por defecto")]
        [SerializeField, Range(0f, 1f)] float defaultVolume = 0.8f;
        [SerializeField] Vector2 sensitivityRange = new Vector2(0.1f, 3f);
        [SerializeField] float defaultSensitivity = 1f;
        [Tooltip("0.5 = muy oscuro, 1 = neutro, 1.5 = muy claro.")]
        [SerializeField] Vector2 brightnessRange = new Vector2(0.5f, 1.5f);
        [SerializeField] float defaultBrightness = 1f;

        [Header("Brillo simulado")]
        [Tooltip("Image a pantalla completa, último hijo del Canvas, Raycast Target desactivado.")]
        [SerializeField] Image brightnessOverlay;
        [Tooltip("Alpha máximo de la capa negra con brillo mínimo.")]
        [SerializeField, Range(0f, 1f)] float maxDarken = 0.7f;
        [Tooltip("Alpha máximo de la capa blanca con brillo máximo.")]
        [SerializeField, Range(0f, 1f)] float maxLighten = 0.25f;

        /// <summary>Valor actual de sensibilidad (legible desde cualquier script sin referencia).</summary>
        public static float Sensitivity { get; private set; } = 1f;
        public static event Action<float> SensitivityChanged;

        public float Volume { get; private set; }
        public float Brightness { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Sensitivity = 1f;
            SensitivityChanged = null;
        }

        void Awake()
        {
            if (brightnessOverlay != null) brightnessOverlay.raycastTarget = false;
            Load();
            ConfigureSlider(volumeSlider, 0f, 1f, Volume, SetVolume);
            ConfigureSlider(sensitivitySlider, sensitivityRange.x, sensitivityRange.y, Sensitivity, SetSensitivity);
            ConfigureSlider(brightnessSlider, brightnessRange.x, brightnessRange.y, Brightness, SetBrightness);
        }

        void OnDestroy()
        {
            if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(SetVolume);
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.RemoveListener(SetSensitivity);
            if (brightnessSlider != null) brightnessSlider.onValueChanged.RemoveListener(SetBrightness);
        }

        // Guardar en disco al cerrar el panel / salir, no en cada movimiento del slider.
        void OnDisable() => PlayerPrefs.Save();
        void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }

        // ================== API pública (también usable desde botones / UnityEvents) ==================

        public void SetVolume(float value)
        {
            Volume = Mathf.Clamp01(value);
            AudioListener.volume = Volume;
            PlayerPrefs.SetFloat(VolumeKey, Volume);
        }

        public void SetSensitivity(float value)
        {
            Sensitivity = Mathf.Clamp(value, sensitivityRange.x, sensitivityRange.y);
            PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
            SensitivityChanged?.Invoke(Sensitivity);
        }

        public void SetBrightness(float value)
        {
            Brightness = Mathf.Clamp(value, brightnessRange.x, brightnessRange.y);
            PlayerPrefs.SetFloat(BrightnessKey, Brightness);
            ApplyBrightness();
        }

        /// <summary>Botón "Restablecer".</summary>
        public void ResetToDefaults()
        {
            SetVolume(defaultVolume);
            SetSensitivity(defaultSensitivity);
            SetBrightness(defaultBrightness);
            SyncSliders();
            PlayerPrefs.Save();
        }

        /// <summary>Guarda inmediatamente (p. ej. botón "Aplicar" / "Volver").</summary>
        public void SaveNow() => PlayerPrefs.Save();

        // ================== Interno ==================

        void Load()
        {
            SetVolume(PlayerPrefs.GetFloat(VolumeKey, defaultVolume));
            SetSensitivity(PlayerPrefs.GetFloat(SensitivityKey, defaultSensitivity));
            SetBrightness(PlayerPrefs.GetFloat(BrightnessKey, defaultBrightness));
        }

        void ApplyBrightness()
        {
            if (brightnessOverlay == null) return;

            Color c;
            if (Brightness < 1f)
            {
                float k = Mathf.InverseLerp(1f, brightnessRange.x, Brightness);
                c = new Color(0f, 0f, 0f, k * maxDarken);
            }
            else
            {
                float k = Mathf.InverseLerp(1f, brightnessRange.y, Brightness);
                c = new Color(1f, 1f, 1f, k * maxLighten);
            }
            brightnessOverlay.color = c;
            brightnessOverlay.enabled = c.a > 0.001f;
        }

        void SyncSliders()
        {
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(Volume);
            if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(Sensitivity);
            if (brightnessSlider != null) brightnessSlider.SetValueWithoutNotify(Brightness);
        }

        static void ConfigureSlider(Slider slider, float min, float max, float value, UnityEngine.Events.UnityAction<float> callback)
        {
            if (slider == null) return;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(callback);
        }
    }
}
