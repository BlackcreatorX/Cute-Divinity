using UnityEngine;

namespace CuteDivinity.Prototype
{
    /// <summary>
    /// Puente Inspector → GameEvents para Victoria / Derrota.
    ///
    /// Los UnityEvent del Inspector no pueden llamar métodos estáticos, así que este componente
    /// expone métodos públicos que sí aparecen en la lista de un UnityEvent. Ejemplo:
    ///   Puzzle3_FloodGate → On Solved () → GameOutcomeRelay.ReportVictory
    ///
    /// Los puzzles no conocen este script ni la UI; la conexión vive solo en el Inspector.
    /// Además aplica reglas opcionales de derrota escuchando GameEvents.
    /// </summary>
    public class GameOutcomeRelay : MonoBehaviour
    {
        [Header("Reglas de derrota")]
        [Tooltip("Si la cordura llega a 0 se considera derrota (si no, el jugador solo reaparece).")]
        [SerializeField] bool defeatOnSanityDepleted = true;
        [Tooltip("Derrota tras ser atrapado por el ojo N veces. 0 = desactivado.")]
        [SerializeField, Min(0)] int defeatAfterCatches = 0;

        int catches;
        bool resolved;

        void OnEnable()
        {
            GameEvents.OnSanityDepleted += HandleSanityDepleted;
            GameEvents.OnPlayerCaught += HandleCaught;
        }

        void OnDisable()
        {
            GameEvents.OnSanityDepleted -= HandleSanityDepleted;
            GameEvents.OnPlayerCaught -= HandleCaught;
        }

        /// <summary>Llamar desde el UnityEvent onSolved del último puzzle.
        /// También: clic derecho en el componente (Play Mode) → "Report Victory" para probar.</summary>
        [ContextMenu("Report Victory")]
        public void ReportVictory()
        {
            if (resolved) return;
            resolved = true;
            GameEvents.RaiseVictory();
        }

        [ContextMenu("Report Defeat")]
        public void ReportDefeat()
        {
            if (resolved) return;
            resolved = true;
            GameEvents.RaiseDefeat();
        }

        void HandleSanityDepleted()
        {
            if (defeatOnSanityDepleted) ReportDefeat();
        }

        void HandleCaught()
        {
            catches++;
            if (defeatAfterCatches > 0 && catches >= defeatAfterCatches) ReportDefeat();
        }
    }
}
