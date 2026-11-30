using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

namespace CuteDivinity.UI
{
    /// <summary>
    /// Componente reutilizable para CUALQUIER panel de UI (menú, HUD, pausa, popups...).
    ///
    /// Controla la visibilidad con un CanvasGroup (alpha + interactable + blocksRaycasts) y,
    /// opcionalmente, activa/desactiva el GameObject. Las transiciones usan tiempo NO escalado,
    /// así que funcionan con el juego en pausa (Time.timeScale = 0).
    ///
    /// Es heredable: sobrescribe OnBeforeShow / OnAfterHide para lógica específica de una vista
    /// sin tocar el resto del sistema. Los artistas pueden cambiar todo el contenido visual
    /// hijo del panel sin tocar código: este componente solo conoce su CanvasGroup.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public class UIView : MonoBehaviour
    {
        public enum VisibilityMode
        {
            /// <summary>Solo CanvasGroup (el objeto sigue activo; recomendado, permite fundidos).</summary>
            CanvasGroup,
            /// <summary>CanvasGroup + SetActive(false) al terminar de ocultarse (ahorra Update/Layout).</summary>
            CanvasGroupAndGameObject
        }

        [Header("Identidad")]
        [Tooltip("Id único usado por UIManager / UIEvents / botones. Ej: MainMenu, HUD, Pause, Options, Victory, Defeat.")]
        [SerializeField] string viewId = "NewView";

        [Header("Visibilidad")]
        [SerializeField] VisibilityMode mode = VisibilityMode.CanvasGroup;
        [Tooltip("Duración del fundido (segundos reales). 0 = instantáneo.")]
        [SerializeField, Min(0f)] float fadeDuration = 0.2f;
        [Tooltip("Estado inicial al cargar la escena (antes de que UIManager aplique sus vistas iniciales).")]
        [SerializeField] bool startVisible;

        [Header("Navegación (teclado / gamepad)")]
        [Tooltip("Elemento que recibe el foco al abrirse (p. ej. el primer botón). Opcional.")]
        [SerializeField] GameObject firstSelected;

        [Header("Eventos (opcional: audio, animaciones...)")]
        public UnityEvent onShow;
        public UnityEvent onHidden;

        CanvasGroup group;
        Coroutine fadeRoutine;

        public string ViewId => viewId;
        public bool IsVisible { get; private set; }

        bool initialized;

        protected virtual void Awake()
        {
            group = GetComponent<CanvasGroup>();
            // Si alguien llamó a Show()/Hide() antes de que este objeto despertara (estaba inactivo),
            // se respeta esa orden en lugar del estado inicial.
            if (initialized) return;
            initialized = true;
            ApplyImmediate(startVisible);
            if (!startVisible && mode == VisibilityMode.CanvasGroupAndGameObject)
                gameObject.SetActive(false);
        }

        // ================== API pública (también usable desde OnClick de un Button) ==================

        public void Show() => SetVisible(true, false);
        public void Hide() => SetVisible(false, false);
        public void Toggle() => SetVisible(!IsVisible, false);
        public void ShowInstant() => SetVisible(true, true);
        public void HideInstant() => SetVisible(false, true);

        public void SetVisible(bool visible, bool instant)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            bool firstCall = !initialized;
            initialized = true;
            if (!firstCall && visible == IsVisible && fadeRoutine == null) return;

            IsVisible = visible;
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            if (visible)
            {
                OnBeforeShow();
                if (mode == VisibilityMode.CanvasGroupAndGameObject && !gameObject.activeSelf)
                    gameObject.SetActive(true);
            }

            // Las corrutinas no pueden correr en objetos inactivos (p. ej. un padre apagado): fallback instantáneo.
            bool canAnimate = !instant && fadeDuration > 0f && isActiveAndEnabled;
            if (canAnimate)
            {
                fadeRoutine = StartCoroutine(FadeRoutine(visible));
            }
            else
            {
                ApplyImmediate(visible);
                Complete(visible);
            }
        }

        // ================== Extensión para subclases ==================

        /// <summary>Se llama justo antes de empezar a mostrarse.</summary>
        protected virtual void OnBeforeShow() { }
        /// <summary>Se llama cuando ya es visible e interactiva.</summary>
        protected virtual void OnAfterShow() { }
        /// <summary>Se llama cuando ya terminó de ocultarse.</summary>
        protected virtual void OnAfterHide() { }

        // ================== Interno ==================

        IEnumerator FadeRoutine(bool visible)
        {
            // Durante el fundido no se puede interactuar (evita doble click en "Reanudar").
            group.interactable = false;
            group.blocksRaycasts = visible;

            float from = group.alpha;
            float to = visible ? 1f : 0f;
            float t = 0f;
            float duration = fadeDuration * Mathf.Abs(to - from);

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }

            fadeRoutine = null;
            ApplyImmediate(visible);
            Complete(visible);
        }

        void ApplyImmediate(bool visible)
        {
            IsVisible = visible;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        void Complete(bool visible)
        {
            if (visible)
            {
                SelectFirst();
                OnAfterShow();
                onShow?.Invoke();
                UIEvents.NotifyShown(viewId);
            }
            else
            {
                if (mode == VisibilityMode.CanvasGroupAndGameObject) gameObject.SetActive(false);
                OnAfterHide();
                onHidden?.Invoke();
                UIEvents.NotifyHidden(viewId);
            }
        }

        void SelectFirst()
        {
            if (firstSelected == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(firstSelected);
        }
    }
}
