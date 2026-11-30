using System;
using UnityEngine;

namespace CuteDivinity.Prototype
{
    /// <summary>Estado del ojo cósmico. Vive aquí (contrato compartido) para que la UI no dependa del script de IA.</summary>
    public enum EyeState { Dormant, Alert, Watching }

    /// <summary>Snapshot de la pulsación del botón de presión (se emite cada frame mientras se pulsa y una vez al soltar).</summary>
    public readonly struct PressSignal
    {
        public readonly bool IsPressed;
        public readonly bool IsHolding;
        public readonly bool IsPumping;
        public readonly float Duration;
        public readonly float HoldThreshold;

        public PressSignal(bool isPressed, bool isHolding, bool isPumping, float duration, float holdThreshold)
        {
            IsPressed = isPressed;
            IsHolding = isHolding;
            IsPumping = isPumping;
            Duration = duration;
            HoldThreshold = holdThreshold;
        }

        /// <summary>0..1 hasta llegar al umbral Tap→Hold.</summary>
        public float TapProgress01 => HoldThreshold > 0f ? Mathf.Clamp01(Duration / HoldThreshold) : 1f;
    }

    /// <summary>Estado de UN ojo concreto. Puede haber varios ojos en escena; SourceId los distingue.</summary>
    public readonly struct EyeSignal
    {
        public readonly int SourceId;
        public readonly EyeState State;
        public readonly float Detection01;

        public EyeSignal(int sourceId, EyeState state, float detection01)
        {
            SourceId = sourceId;
            State = state;
            Detection01 = detection01;
        }
    }

    /// <summary>
    /// Bus global de eventos de gameplay. Es el ÚNICO contrato entre gameplay y UI:
    ///  - Gameplay (jugador, ojo, relays) solo PUBLICA con los métodos Raise*.
    ///  - UI / audio / VFX solo se SUSCRIBEN a los eventos.
    /// Si nadie escucha, los Raise* no hacen nada (sin NullReferenceException).
    /// </summary>
    public static class GameEvents
    {
        // ---------- Jugador ----------
        /// <summary>Cordura normalizada 0..1 (solo se emite cuando cambia).</summary>
        public static event Action<float> OnSanityChanged;
        /// <summary>La cordura llegó a 0 (justo antes de que el jugador reaparezca).</summary>
        public static event Action OnSanityDepleted;
        /// <summary>Ruido/oleaje actual 0..1 aprox. (solo se emite cuando cambia).</summary>
        public static event Action<float> OnNoiseChanged;
        public static event Action<PressSignal> OnPressChanged;
        public static event Action OnPlayerCaught;
        public static event Action OnPlayerRespawned;

        // ---------- Ojo cósmico ----------
        public static event Action<EyeSignal> OnEyeChanged;

        // ---------- Resultado de partida ----------
        public static event Action OnVictory;
        public static event Action OnDefeat;

        public static void RaiseSanityChanged(float sanity01) => OnSanityChanged?.Invoke(sanity01);
        public static void RaiseSanityDepleted() => OnSanityDepleted?.Invoke();
        public static void RaiseNoiseChanged(float noise01) => OnNoiseChanged?.Invoke(noise01);
        public static void RaisePressChanged(PressSignal signal) => OnPressChanged?.Invoke(signal);
        public static void RaisePlayerCaught() => OnPlayerCaught?.Invoke();
        public static void RaisePlayerRespawned() => OnPlayerRespawned?.Invoke();
        public static void RaiseEyeChanged(EyeSignal signal) => OnEyeChanged?.Invoke(signal);
        public static void RaiseVictory() => OnVictory?.Invoke();
        public static void RaiseDefeat() => OnDefeat?.Invoke();

        // Limpia suscriptores si "Enter Play Mode Options" tiene desactivado el Domain Reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnSanityChanged = null;
            OnSanityDepleted = null;
            OnNoiseChanged = null;
            OnPressChanged = null;
            OnPlayerCaught = null;
            OnPlayerRespawned = null;
            OnEyeChanged = null;
            OnVictory = null;
            OnDefeat = null;
        }
    }
}
