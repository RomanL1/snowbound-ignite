using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Boost meter (0..1 internally, shown 0-100: DECISIONS D2.4). Filled by tricks, grinds and shoves; drained by holding Boost (never in the air: DECISIONS D13.1).
    /// Filling the meter latches Uber State (uber tricks available). It then holds whatever the meter does, until a
    /// bail, a shove, or UberIdleTimeout (15 s) passes without an uber landing or a full meter (DECISIONS D2.2). IGNITE locks the meter full
    /// and keeps Uber State on for the rest of the run.
    /// Runs before BoardController so the controller sees this step's boost flag.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class BoostManager : MonoBehaviour
    {
        public RiderInputSource InputSource;
        public BoardController Board;
        [Tooltip("Boost rates. Unassigned = defaults.")]
        public RiderTuning Tuning;

        [Range(0, 1)] public float Meter = 0.5f;
        public float MinSpeedToBoost = 2f;

        public bool IsBoosting { get; private set; }
        public bool IsUberState => IgniteActive || SuperActive || _uberLatched;
        public bool IgniteActive { get; private set; }
        /// <summary>D9.8: timed unlimited-boost state after landing a rider's full uber set.</summary>
        public bool SuperActive { get; private set; }
        public float SuperTimer { get; private set; }
        public float SuperDuration => T.SuperStateDuration;
        /// <summary>Time left before Uber State lapses, 0..1. 1 while IGNITE is active.</summary>
        public float UberTimer01 => IgniteActive ? 1f : _uberLatched ? Mathf.Clamp01(_uberIdle / T.UberIdleTimeout) : 0f;

        public event Action<bool> OnUberStateChanged;
        public event Action OnIgnite;
        public event Action<float> OnBoostGained;

        RiderTuning T => RiderTuning.OrDefault(Tuning);
        bool _wasUber, _uberLatched, _blockRelatch;
        float _uberIdle;
        bool Full => Meter >= 0.999f;

        void Awake() => Meter = T.BoostStart;

        void FixedUpdate()
        {
            bool wants = InputSource != null && InputSource.State.BoostHeld && (Board == null || Board.ControlEnabled);
            bool canBoost = Board == null || (Board.State != RiderState.Wipeout && Board.State != RiderState.Air && !Board.IsFrozen);
            IsBoosting = wants && canBoost && Meter > 0.001f;

            if (SuperActive)
            {
                Meter = 1f;
                SuperTimer -= Time.fixedDeltaTime;
                if (SuperTimer <= 0f) SuperActive = false;
            }
            else if (IgniteActive) Meter = 1f;
            else if (IsBoosting) Meter = Mathf.Max(0f, Meter - T.BoostDrainPerSecond * Time.fixedDeltaTime);

            // Uber latch: a full meter enters it and keeps the idle timer topped up; otherwise the timer runs down.
            if (!Full) _blockRelatch = false;
            if (Full && !_blockRelatch)
            {
                _uberLatched = true;
                _uberIdle = T.UberIdleTimeout;
            }
            else if (_uberLatched)
            {
                _uberIdle -= Time.fixedDeltaTime;
                if (_uberIdle <= 0f) _uberLatched = false;
            }

            if (IsUberState != _wasUber)
            {
                _wasUber = IsUberState;
                OnUberStateChanged?.Invoke(_wasUber);
            }
        }

        public void Add(float amount)
        {
            if (amount <= 0f || IgniteActive) return;
            Meter = Mathf.Clamp01(Meter + amount);
            OnBoostGained?.Invoke(amount);
        }

        public void Drain(float amount)
        {
            if (IgniteActive) return;
            Meter = Mathf.Clamp01(Meter - amount);
        }

        /// <summary>An uber trick landed: restart the Uber State idle timer.</summary>
        public void RefreshUber()
        {
            if (_uberLatched) _uberIdle = T.UberIdleTimeout;
        }

        /// <summary>Bail or shove: drop Uber State. A still-full meter has to dip and refill to re-enter it.</summary>
        public void ExitUber()
        {
            if (!_uberLatched) return;
            _uberLatched = false;
            _blockRelatch = Full;
        }

        public void ActivateIgnite()
        {
            if (IgniteActive) return;
            IgniteActive = true;
            Meter = 1f;
            OnIgnite?.Invoke();
        }

        /// <summary>D9.8: full uber set landed. Timed unlimited boost; IGNITE is a separate, permanent state.</summary>
        public void ActivateSuper()
        {
            if (SuperActive) return;
            SuperActive = true;
            SuperTimer = T.SuperStateDuration;
            Meter = 1f;
            OnUberStateChanged?.Invoke(true);
        }

        /// <summary>Harness/result cleanup.</summary>
        public void EndSuper()
        {
            SuperActive = false;
            SuperTimer = 0f;
        }
    }
}
