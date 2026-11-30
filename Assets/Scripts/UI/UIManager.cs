using System.Collections.Generic;
using UnityEngine;

namespace CuteDivinity.UI
{
    /// <summary>
    /// Gestor centralizado del flujo de vistas (UIView).
    ///
    ///  - Registro: diccionario id → UIView (se autodescubren entre sus hijos, incluso inactivos).
    ///  - Vistas "sueltas" (HUD): Show / Hide / Toggle, no afectan a la pila.
    ///  - Vistas modales (Pausa → Opciones): Push / Back usando una pila; al apilar se oculta
    ///    la anterior y al volver se reabre.
    ///  - Pantallas exclusivas (Menú principal, Victoria, Derrota): ShowOnly cierra todo lo demás.
    ///
    /// No conoce puzzles, jugador ni Time.timeScale: solo muestra/oculta vistas.
    /// Se controla de tres formas equivalentes:
    ///  1) OnClick de un Button → UIManager.Push("Options") / Back() / ShowOnly("MainMenu")...
    ///  2) Código sin referencia directa → UIEvents.RequestPush("Options")...
    ///  3) Código con referencia → uiManager.Push("Options").
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class UIManager : MonoBehaviour
    {
        [Tooltip("Vacío = busca automáticamente todos los UIView hijos (incluidos inactivos).")]
        [SerializeField] List<UIView> views = new List<UIView>();

        [Tooltip("Vistas que se muestran al iniciar la escena (el resto se oculta).")]
        [SerializeField] string[] initialViews = { UIViewIds.HUD };

        [Tooltip("Al apilar una vista modal, ocultar la que estaba arriba (Pausa se oculta al abrir Opciones).")]
        [SerializeField] bool hidePreviousOnPush = true;

        [SerializeField] bool logWarnings = true;

        readonly Dictionary<string, UIView> registry = new Dictionary<string, UIView>();
        readonly List<UIView> stack = new List<UIView>(); // List usada como pila (permite Remove).

        public int StackDepth => stack.Count;
        public UIView Top => stack.Count > 0 ? stack[stack.Count - 1] : null;

        void Awake()
        {
            if (views.Count == 0) GetComponentsInChildren(true, views);
            foreach (UIView v in views) Register(v);
        }

        void OnEnable()
        {
            UIEvents.ShowRequested += Show;
            UIEvents.HideRequested += Hide;
            UIEvents.PushRequested += Push;
            UIEvents.BackRequested += Back;
            UIEvents.ShowOnlyRequested += ShowOnly;
            UIEvents.ClearStackRequested += ClearStack;
            UIEvents.StackDepthProvider = () => StackDepth;
        }

        void OnDisable()
        {
            UIEvents.ShowRequested -= Show;
            UIEvents.HideRequested -= Hide;
            UIEvents.PushRequested -= Push;
            UIEvents.BackRequested -= Back;
            UIEvents.ShowOnlyRequested -= ShowOnly;
            UIEvents.ClearStackRequested -= ClearStack;
            UIEvents.StackDepthProvider = null;
        }

        void Start()
        {
            var initial = new HashSet<string>(initialViews);
            foreach (UIView v in registry.Values)
                v.SetVisible(initial.Contains(v.ViewId), true);
        }

        // ================== Registro ==================

        /// <summary>Permite registrar vistas creadas en runtime (prefabs instanciados).</summary>
        public void Register(UIView view)
        {
            if (view == null) return;
            if (registry.TryGetValue(view.ViewId, out UIView existing) && existing != view)
            {
                if (logWarnings) Debug.LogWarning($"[UIManager] Id de vista duplicado '{view.ViewId}' ({view.name}). Se ignora.", view);
                return;
            }
            registry[view.ViewId] = view;
        }

        public void Unregister(UIView view)
        {
            if (view == null) return;
            if (registry.TryGetValue(view.ViewId, out UIView existing) && existing == view)
                registry.Remove(view.ViewId);
            stack.Remove(view);
        }

        public bool TryGetView(string id, out UIView view) => registry.TryGetValue(id, out view);

        public bool IsVisible(string id) => registry.TryGetValue(id, out UIView v) && v.IsVisible;

        // ================== Vistas sueltas ==================

        public void Show(string id)
        {
            if (Find(id, out UIView v)) v.Show();
        }

        public void Hide(string id)
        {
            if (!Find(id, out UIView v)) return;
            v.Hide();
            stack.Remove(v);
        }

        public void Toggle(string id)
        {
            if (!Find(id, out UIView v)) return;
            if (v.IsVisible) Hide(id);
            else v.Show();
        }

        // ================== Pila modal ==================

        public void Push(string id)
        {
            if (!Find(id, out UIView v)) return;
            if (Top == v) return;

            stack.Remove(v); // si ya estaba más abajo, la subimos
            if (hidePreviousOnPush && Top != null) Top.Hide();
            stack.Add(v);
            v.Show();
        }

        /// <summary>Cierra la vista superior y reabre la anterior. Para botones "Volver".</summary>
        public void Back()
        {
            if (stack.Count == 0) return;
            UIView top = Top;
            stack.RemoveAt(stack.Count - 1);
            top.Hide();
            if (Top != null) Top.Show();
        }

        public void ClearStack()
        {
            for (int i = stack.Count - 1; i >= 0; i--) stack[i].Hide();
            stack.Clear();
        }

        // ================== Pantallas exclusivas ==================

        /// <summary>Oculta todo y muestra solo esta vista como base de la pila.</summary>
        public void ShowOnly(string id)
        {
            if (!Find(id, out UIView target)) return;
            stack.Clear();
            foreach (UIView v in registry.Values)
                if (v != target) v.Hide();
            stack.Add(target);
            target.Show();
        }

        public void HideAll()
        {
            stack.Clear();
            foreach (UIView v in registry.Values) v.Hide();
        }

        bool Find(string id, out UIView view)
        {
            if (!string.IsNullOrEmpty(id) && registry.TryGetValue(id, out view) && view != null) return true;
            view = null;
            if (logWarnings) Debug.LogWarning($"[UIManager] No existe ninguna vista con id '{id}'.", this);
            return false;
        }
    }
}
