using System;
using UnityEngine;

namespace CuteDivinity.UI
{
    /// <summary>
    /// Canal de peticiones de navegación de UI. Cualquier sistema (flujo de juego, triggers,
    /// cinemáticas) pide "muestra la vista X" sin tener referencia al UIManager.
    /// Si no hay UIManager en escena, las peticiones simplemente se ignoran.
    /// </summary>
    public static class UIEvents
    {
        public static event Action<string> ShowRequested;
        public static event Action<string> HideRequested;
        /// <summary>Apila una vista modal (Pausa, Opciones...) sobre la actual.</summary>
        public static event Action<string> PushRequested;
        /// <summary>Cierra la vista superior de la pila.</summary>
        public static event Action BackRequested;
        /// <summary>Cierra TODAS las vistas y muestra solo esta (Menú principal, Victoria, Derrota).</summary>
        public static event Action<string> ShowOnlyRequested;
        /// <summary>Cierra todas las vistas apiladas (vuelve al juego).</summary>
        public static event Action ClearStackRequested;

        /// <summary>Lo provee el UIManager activo. Sin UIManager la profundidad es 0.</summary>
        public static Func<int> StackDepthProvider;

        /// <summary>Se notifica cuando una vista termina de mostrarse / ocultarse (id).</summary>
        public static event Action<string> ViewShown;
        public static event Action<string> ViewHidden;

        public static int StackDepth => StackDepthProvider?.Invoke() ?? 0;

        public static void RequestShow(string id) => ShowRequested?.Invoke(id);
        public static void RequestHide(string id) => HideRequested?.Invoke(id);
        public static void RequestPush(string id) => PushRequested?.Invoke(id);
        public static void RequestBack() => BackRequested?.Invoke();
        public static void RequestShowOnly(string id) => ShowOnlyRequested?.Invoke(id);
        public static void RequestClearStack() => ClearStackRequested?.Invoke();

        internal static void NotifyShown(string id) => ViewShown?.Invoke(id);
        internal static void NotifyHidden(string id) => ViewHidden?.Invoke(id);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ShowRequested = null;
            HideRequested = null;
            PushRequested = null;
            BackRequested = null;
            ShowOnlyRequested = null;
            ClearStackRequested = null;
            StackDepthProvider = null;
            ViewShown = null;
            ViewHidden = null;
        }
    }

    /// <summary>Ids de vista por defecto. Son solo strings: puedes usar los tuyos en el Inspector.</summary>
    public static class UIViewIds
    {
        public const string MainMenu = "MainMenu";
        public const string HUD = "HUD";
        public const string Pause = "Pause";
        public const string Options = "Options";
        public const string Victory = "Victory";
        public const string Defeat = "Defeat";
    }
}
