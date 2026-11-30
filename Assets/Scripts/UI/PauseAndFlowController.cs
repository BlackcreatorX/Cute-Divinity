using CuteDivinity.Prototype;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CuteDivinity.UI
{
    public enum GameFlowState { MainMenu, Playing, Paused, GameOver }

    /// <summary>
    /// Estado global de la partida: Time.timeScale, tecla de Pausa, reinicio y navegación entre escenas.
    ///
    /// Soporta dos montajes:
    ///  A) UNA escena: Start Mode = MainMenu y Gameplay Scene vacío. "Jugar" cierra el menú y empieza.
    ///  B) DOS escenas: escena de menú (Start Mode = MainMenu, Gameplay Scene = "Luis") y escena de juego
    ///     (Start Mode = Gameplay, Main Menu Scene = "MainMenu").
    ///
    /// Comunicación:
    ///  - Escucha GameEvents.OnVictory / OnDefeat (no conoce puzzles).
    ///  - Pide vistas por UIEvents (no tiene referencia al UIManager; funciona aunque no exista).
    ///  - Expone UnityEvents para conectar en el Inspector lo que deba reaccionar
    ///    (p. ej. desactivar PlayerPressureController mientras hay menús).
    /// </summary>
    public class PauseAndFlowController : MonoBehaviour
    {
        public enum StartMode { MainMenu, Gameplay }

        [Header("Inicio")]
        [SerializeField] StartMode startMode = StartMode.Gameplay;

        [Header("Escenas (deben estar en File > Build Profiles > Scene List)")]
        [Tooltip("Vacío = el juego está en esta misma escena.")]
        [SerializeField] string gameplaySceneName = "";
        [Tooltip("Vacío = el menú principal está en esta misma escena (se recarga la escena).")]
        [SerializeField] string mainMenuSceneName = "";

        [Header("Ids de vistas")]
        [SerializeField] string mainMenuViewId = UIViewIds.MainMenu;
        [SerializeField] string hudViewId = UIViewIds.HUD;
        [SerializeField] string pauseViewId = UIViewIds.Pause;
        [SerializeField] string victoryViewId = UIViewIds.Victory;
        [SerializeField] string defeatViewId = UIViewIds.Defeat;

        [Header("Opciones")]
        [SerializeField] bool hideHudWhilePaused = false;
        [Tooltip("Segundos reales antes de mostrar Victoria/Derrota (deja ver el último momento).")]
        [SerializeField, Min(0f)] float gameOverDelay = 0.75f;
        [Tooltip("Mostrar y liberar el cursor en menús; ocultarlo durante el juego.")]
        [SerializeField] bool manageCursor = false;

        [Header("Eventos (conectar en el Inspector)")]
        [Tooltip("true = el gameplay debe recibir input. Conéctalo a PlayerPressureController.enabled (Dynamic bool).")]
        public UnityEvent<bool> onGameplayActiveChanged;
        public UnityEvent onGameStarted;
        public UnityEvent onPaused;
        public UnityEvent onResumed;
        public UnityEvent onVictory;
        public UnityEvent onDefeat;

        /// <summary>Notificación global de cambio de estado (para audio, cámara, etc.).</summary>
        public static event System.Action<GameFlowState> StateChanged;

        public GameFlowState State { get; private set; }

        // Al pulsar "Reiniciar" en modo una-escena, la recarga debe saltarse el menú.
        static bool skipMenuOnNextLoad;

        InputAction pauseAction;
        float pendingGameOverAt = -1f;
        bool pendingVictory;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            skipMenuOnNextLoad = false;
            StateChanged = null;
        }

        void Awake()
        {
            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
        }

        void OnEnable()
        {
            pauseAction.Enable();
            GameEvents.OnVictory += HandleVictory;
            GameEvents.OnDefeat += HandleDefeat;
        }

        void OnDisable()
        {
            pauseAction.Disable();
            GameEvents.OnVictory -= HandleVictory;
            GameEvents.OnDefeat -= HandleDefeat;
        }

        void OnDestroy()
        {
            pauseAction?.Dispose();
            // Nunca dejar el juego congelado al salir de la escena.
            Time.timeScale = 1f;
        }

        void Start()
        {
            bool startInMenu = startMode == StartMode.MainMenu && !skipMenuOnNextLoad;
            skipMenuOnNextLoad = false;

            if (startInMenu) EnterMainMenu();
            else BeginGameplay();
        }

        void Update()
        {
            if (pauseAction.WasPressedThisFrame()) HandleBackInput();

            // Retardo de Victoria/Derrota con tiempo real (funciona aunque timeScale cambie).
            if (pendingGameOverAt >= 0f && Time.unscaledTime >= pendingGameOverAt)
            {
                pendingGameOverAt = -1f;
                ShowGameOverScreen(pendingVictory);
            }
        }

        // ================== API pública (OnClick de botones) ==================

        /// <summary>Botón "Jugar" del menú principal.</summary>
        public void PlayGame()
        {
            if (!string.IsNullOrEmpty(gameplaySceneName) && gameplaySceneName != SceneManager.GetActiveScene().name)
            {
                LoadScene(gameplaySceneName);
                return;
            }
            BeginGameplay();
        }

        public void Pause()
        {
            if (State != GameFlowState.Playing) return;
            SetState(GameFlowState.Paused);
            Time.timeScale = 0f;
            SetGameplayActive(false);
            if (hideHudWhilePaused) UIEvents.RequestHide(hudViewId);
            UIEvents.RequestPush(pauseViewId);
            onPaused?.Invoke();
        }

        /// <summary>Botón "Reanudar".</summary>
        public void Resume()
        {
            if (State != GameFlowState.Paused) return;
            UIEvents.RequestClearStack();
            UIEvents.RequestShow(hudViewId);
            Time.timeScale = 1f;
            SetState(GameFlowState.Playing);
            SetGameplayActive(true);
            onResumed?.Invoke();
        }

        public void TogglePause()
        {
            if (State == GameFlowState.Playing) Pause();
            else if (State == GameFlowState.Paused) Resume();
        }

        /// <summary>Botón "Reiniciar": recarga la escena actual directamente en modo juego.</summary>
        public void RestartLevel()
        {
            skipMenuOnNextLoad = true;
            LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>Botón "Menú principal".</summary>
        public void GoToMainMenu()
        {
            skipMenuOnNextLoad = false;
            string target = string.IsNullOrEmpty(mainMenuSceneName) ? SceneManager.GetActiveScene().name : mainMenuSceneName;
            LoadScene(target);
        }

        /// <summary>Botón "Salir".</summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ================== Flujo interno ==================

        void EnterMainMenu()
        {
            SetState(GameFlowState.MainMenu);
            Time.timeScale = 0f; // el mundo de fondo queda congelado detrás del menú
            SetGameplayActive(false);
            UIEvents.RequestShowOnly(mainMenuViewId);
        }

        void BeginGameplay()
        {
            UIEvents.RequestClearStack();
            UIEvents.RequestHide(mainMenuViewId);
            UIEvents.RequestShow(hudViewId);
            Time.timeScale = 1f;
            SetState(GameFlowState.Playing);
            SetGameplayActive(true);
            onGameStarted?.Invoke();
        }

        void HandleBackInput()
        {
            switch (State)
            {
                case GameFlowState.Playing:
                    Pause();
                    break;
                case GameFlowState.Paused:
                    // Si hay un submenú encima de Pausa (Opciones), Escape vuelve atrás; si no, reanuda.
                    if (UIEvents.StackDepth > 1) UIEvents.RequestBack();
                    else Resume();
                    break;
                case GameFlowState.MainMenu:
                    if (UIEvents.StackDepth > 1) UIEvents.RequestBack();
                    break;
                // GameOver: se ignora, hay que elegir un botón.
            }
        }

        void HandleVictory() => QueueGameOver(true);
        void HandleDefeat() => QueueGameOver(false);

        void QueueGameOver(bool victory)
        {
            if (State == GameFlowState.GameOver || State == GameFlowState.MainMenu) return;

            // Si estaba en pausa, se cierran los menús primero.
            UIEvents.RequestClearStack();
            SetState(GameFlowState.GameOver);
            SetGameplayActive(false);
            pendingVictory = victory;
            pendingGameOverAt = Time.unscaledTime + gameOverDelay;
        }

        void ShowGameOverScreen(bool victory)
        {
            Time.timeScale = 0f;
            UIEvents.RequestShowOnly(victory ? victoryViewId : defeatViewId);
            if (victory) onVictory?.Invoke();
            else onDefeat?.Invoke();
        }

        void SetState(GameFlowState newState)
        {
            State = newState;
            if (manageCursor)
            {
                bool inGame = newState == GameFlowState.Playing;
                Cursor.visible = !inGame;
                Cursor.lockState = inGame ? CursorLockMode.Locked : CursorLockMode.None;
            }
            StateChanged?.Invoke(newState);
        }

        void SetGameplayActive(bool active) => onGameplayActiveChanged?.Invoke(active);

        void LoadScene(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[PauseAndFlowController] La escena '{sceneName}' no está en File > Build Profiles > Scene List.", this);
                return;
            }
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }
    }
}
