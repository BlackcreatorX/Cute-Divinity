using System.Collections.Generic;
using CuteDivinity.Prototype;
using UnityEngine;
using UnityEngine.UI;

namespace CuteDivinity.UI
{
    /// <summary>
    /// HUD sin texto. Solo ESCUCHA GameEvents; no tiene referencias al jugador, al ojo ni a los puzzles.
    /// Si se borra este componente (o el Canvas entero), el gameplay sigue funcionando.
    ///
    /// Todos los campos son opcionales: deja vacío lo que no uses y el resto sigue funcionando.
    ///  - Cordura: Image (Filled) y/o Slider + Gradient de color + parpadeo con cordura baja.
    ///  - Pulsación: anillo radial que se llena hasta el umbral Tap→Hold (cian), y al pasar a Hold
    ///    cambia de color (naranja) y late. Un segundo anillo opcional muestra cuánto llevas en Hold.
    ///  - Ruido/oleaje: barra opcional.
    ///  - Ojo cósmico: icono que cambia color/escala según el estado más peligroso de todos los ojos,
    ///    con anillo radial de detección.
    ///  - Destello de pantalla al ser atrapado.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Cordura (Sanity)")]
        [Tooltip("Image con Image Type = Filled (Horizontal). Opcional.")]
        [SerializeField] Image sanityFill;
        [Tooltip("Slider alternativo (Interactable desactivado). Opcional.")]
        [SerializeField] Slider sanitySlider;
        [SerializeField] Gradient sanityGradient = DefaultSanityGradient();
        [SerializeField, Range(0f, 1f)] float lowSanityThreshold = 0.3f;
        [Tooltip("Velocidad con la que la barra alcanza el valor real.")]
        [SerializeField] float sanitySmoothing = 6f;

        [Header("Pulsación Tap / Hold")]
        [Tooltip("CanvasGroup del indicador de pulsación (se desvanece cuando no se pulsa). Opcional.")]
        [SerializeField] CanvasGroup pressGroup;
        [Tooltip("Image Filled (Radial 360) que va de 0 a 1 hasta el umbral de Hold.")]
        [SerializeField] Image pressFill;
        [Tooltip("Image Filled opcional: tiempo acumulado en Hold (0..Hold Visual Max).")]
        [SerializeField] Image holdOvertimeFill;
        [SerializeField] float holdVisualMax = 3f;
        [SerializeField] Color tapColor = new Color(0.4f, 0.95f, 1f);
        [SerializeField] Color holdColor = new Color(1f, 0.5f, 0.1f);
        [Tooltip("Color cuando la pulsación la captura un interactuable (pilar / altar).")]
        [SerializeField] Color pumpColor = new Color(1f, 0.9f, 0.2f);
        [SerializeField] float holdPulseAmount = 0.12f;

        [Header("Ruido / oleaje")]
        [SerializeField] Image noiseFill;
        [SerializeField] Gradient noiseGradient = DefaultNoiseGradient();

        [Header("Ojo cósmico")]
        [SerializeField] Image eyeIcon;
        [Tooltip("Image Filled (Radial 360) alrededor del icono: progreso de detección.")]
        [SerializeField] Image eyeDetectionFill;
        [SerializeField] Color eyeDormantColor = new Color(0.35f, 0.2f, 0.45f, 0.6f);
        [SerializeField] Color eyeAlertColor = new Color(1f, 0.85f, 0.15f);
        [SerializeField] Color eyeWatchingColor = new Color(1f, 0.1f, 0.08f);
        [SerializeField] float eyeDormantScale = 0.8f;
        [SerializeField] float eyeAlertScale = 1f;
        [SerializeField] float eyeWatchingScale = 1.25f;

        [Header("Destello al ser atrapado")]
        [Tooltip("Image a pantalla completa (Raycast Target desactivado). Opcional.")]
        [SerializeField] Image caughtFlash;
        [SerializeField] Color caughtFlashColor = new Color(0.8f, 0f, 0.05f, 0.6f);
        [SerializeField] float caughtFlashFade = 1.5f;

        // ---------- Estado ----------
        float sanityTarget = 1f;
        float sanityShown = 1f;

        PressSignal press;
        float pressAlpha;

        float noiseTarget;
        float noiseShown;

        readonly Dictionary<int, EyeSignal> eyes = new Dictionary<int, EyeSignal>();
        EyeState worstEye = EyeState.Dormant;
        float worstDetection;
        float eyeScaleShown = 1f;
        Color eyeColorShown;

        float flash;

        void Awake()
        {
            eyeColorShown = eyeDormantColor;
            if (sanitySlider != null)
            {
                sanitySlider.interactable = false;
                sanitySlider.minValue = 0f;
                sanitySlider.maxValue = 1f;
            }
            if (caughtFlash != null) caughtFlash.raycastTarget = false;
            ApplyAll(0f);
        }

        void OnEnable()
        {
            GameEvents.OnSanityChanged += HandleSanity;
            GameEvents.OnPressChanged += HandlePress;
            GameEvents.OnNoiseChanged += HandleNoise;
            GameEvents.OnEyeChanged += HandleEye;
            GameEvents.OnPlayerCaught += HandleCaught;
        }

        void OnDisable()
        {
            GameEvents.OnSanityChanged -= HandleSanity;
            GameEvents.OnPressChanged -= HandlePress;
            GameEvents.OnNoiseChanged -= HandleNoise;
            GameEvents.OnEyeChanged -= HandleEye;
            GameEvents.OnPlayerCaught -= HandleCaught;
        }

        // ================== Handlers (solo guardan datos; el dibujo va en Update) ==================

        void HandleSanity(float value01) => sanityTarget = Mathf.Clamp01(value01);
        void HandlePress(PressSignal signal) => press = signal;
        void HandleNoise(float value) => noiseTarget = Mathf.Clamp01(value);
        void HandleCaught() => flash = 1f;

        void HandleEye(EyeSignal signal)
        {
            eyes[signal.SourceId] = signal;

            // Mostrar el ojo más peligroso de la escena.
            worstEye = EyeState.Dormant;
            worstDetection = 0f;
            foreach (EyeSignal e in eyes.Values)
            {
                if (e.State > worstEye) worstEye = e.State;
                if (e.Detection01 > worstDetection) worstDetection = e.Detection01;
            }
        }

        // ================== Dibujo ==================

        void Update() => ApplyAll(Time.unscaledDeltaTime);

        void ApplyAll(float dt)
        {
            float t = Time.unscaledTime;
            UpdateSanity(dt, t);
            UpdatePress(dt, t);
            UpdateNoise(dt);
            UpdateEye(dt, t);
            UpdateFlash(dt);
        }

        void UpdateSanity(float dt, float t)
        {
            sanityShown = dt <= 0f ? sanityTarget : Mathf.Lerp(sanityShown, sanityTarget, 1f - Mathf.Exp(-sanitySmoothing * dt));

            Color c = sanityGradient.Evaluate(sanityShown);
            if (sanityShown < lowSanityThreshold)
            {
                // Parpadeo irregular: más intenso cuanto más baja la cordura.
                float danger = 1f - sanityShown / Mathf.Max(0.0001f, lowSanityThreshold);
                c.a *= Mathf.Lerp(1f, 0.35f, Mathf.PerlinNoise(t * 6f, 0f) * danger);
            }

            if (sanityFill != null)
            {
                sanityFill.fillAmount = sanityShown;
                sanityFill.color = c;
            }

            if (sanitySlider != null)
            {
                sanitySlider.SetValueWithoutNotify(sanityShown);
                if (sanitySlider.fillRect != null && sanitySlider.fillRect.TryGetComponent(out Image sliderFill))
                    sliderFill.color = c;
            }
        }

        void UpdatePress(float dt, float t)
        {
            float targetAlpha = press.IsPressed ? 1f : 0f;
            pressAlpha = dt <= 0f ? targetAlpha : Mathf.MoveTowards(pressAlpha, targetAlpha, dt * 6f);
            if (pressGroup != null) pressGroup.alpha = pressAlpha;

            Color c = press.IsPumping && press.IsHolding ? pumpColor : (press.IsHolding ? holdColor : tapColor);

            if (pressFill != null)
            {
                pressFill.fillAmount = press.IsPressed ? press.TapProgress01 : pressFill.fillAmount;
                pressFill.color = c;
                float scale = press.IsHolding ? 1f + holdPulseAmount * Mathf.Sin(t * 20f) : 1f;
                pressFill.rectTransform.localScale = Vector3.one * scale;
            }

            if (holdOvertimeFill != null)
            {
                float over = press.IsHolding ? (press.Duration - press.HoldThreshold) / Mathf.Max(0.01f, holdVisualMax) : 0f;
                holdOvertimeFill.fillAmount = Mathf.Clamp01(over);
                holdOvertimeFill.color = c;
            }
        }

        void UpdateNoise(float dt)
        {
            if (noiseFill == null) return;
            noiseShown = dt <= 0f ? noiseTarget : Mathf.MoveTowards(noiseShown, noiseTarget, dt * 4f);
            noiseFill.fillAmount = noiseShown;
            noiseFill.color = noiseGradient.Evaluate(noiseShown);
        }

        void UpdateEye(float dt, float t)
        {
            Color targetColor;
            float targetScale;
            switch (worstEye)
            {
                case EyeState.Alert:
                    targetColor = eyeAlertColor;
                    targetScale = eyeAlertScale;
                    break;
                case EyeState.Watching:
                    targetColor = eyeWatchingColor;
                    targetScale = eyeWatchingScale * (1f + 0.08f * Mathf.Sin(t * 12f));
                    break;
                default:
                    targetColor = eyeDormantColor;
                    targetScale = eyeDormantScale;
                    break;
            }

            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-10f * dt);
            eyeColorShown = Color.Lerp(eyeColorShown, targetColor, k);
            eyeScaleShown = Mathf.Lerp(eyeScaleShown, targetScale, k);

            if (eyeIcon != null)
            {
                eyeIcon.color = eyeColorShown;
                eyeIcon.rectTransform.localScale = Vector3.one * eyeScaleShown;
            }

            if (eyeDetectionFill != null)
            {
                eyeDetectionFill.fillAmount = worstDetection;
                eyeDetectionFill.color = Color.Lerp(eyeWatchingColor, Color.white, worstDetection);
            }
        }

        void UpdateFlash(float dt)
        {
            if (caughtFlash == null) return;
            flash = Mathf.MoveTowards(flash, 0f, dt / Mathf.Max(0.01f, caughtFlashFade));
            Color c = caughtFlashColor;
            c.a *= flash;
            caughtFlash.color = c;
        }

        // ================== Gradientes por defecto ==================

        static Gradient DefaultSanityGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.35f, 0.1f, 0.45f), 0f),  // locura: púrpura oscuro
                    new GradientColorKey(new Color(0.9f, 0.3f, 0.5f), 0.4f),
                    new GradientColorKey(new Color(1f, 0.62f, 0.82f), 1f),    // calma: rosa "cute"
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        static Gradient DefaultNoiseGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.3f, 0.7f, 1f), 0f),
                    new GradientColorKey(new Color(1f, 0.25f, 0.1f), 1f),
                },
                new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
