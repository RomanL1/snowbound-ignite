using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Boost meter (0..1). Filled by tricks, grinds and shoves; drained by holding Boost.
    /// Full meter = Uber State (uber tricks available). IGNITE mode locks the meter full for the rest of the run.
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
        public bool IsUberState => IgniteActive || Meter >= 0.999f;
        public bool IgniteActive { get; private set; }

        public event Action<bool> OnUberStateChanged;
        public event Action OnIgnite;
        public event Action<float> OnBoostGained;

        bool _wasUber;

        void Awake() => Meter = RiderTuning.OrDefault(Tuning).BoostStart;

        void FixedUpdate()
        {
            bool wants = InputSource != null && InputSource.State.BoostHeld && (Board == null || Board.ControlEnabled);
            bool canBoost = Board == null || (Board.State != RiderState.Wipeout && !Board.IsFrozen);
            IsBoosting = wants && canBoost && Meter > 0.001f;

            if (IgniteActive) Meter = 1f;
            else if (IsBoosting) Meter = Mathf.Max(0f, Meter - RiderTuning.OrDefault(Tuning).BoostDrainPerSecond * Time.fixedDeltaTime);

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

        public void ActivateIgnite()
        {
            if (IgniteActive) return;
            IgniteActive = true;
            Meter = 1f;
            OnIgnite?.Invoke();
        }
    }
}
