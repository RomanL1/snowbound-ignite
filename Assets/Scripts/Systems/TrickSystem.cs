using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Trick &amp; combo engine. Listens to BoardController events, scores spins / flips / grabs / grinds / uber tricks,
    /// applies diminishing returns, chains combos, feeds the boost meter and spells I-G-N-I-T-E.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class TrickSystem : MonoBehaviour
    {
        public const string IgniteWord = "IGNITE";
        static readonly string[] UberNames = { "Supernova Spin", "Phoenix Flip", "Comet Tail", "Wildfire Method", "Inferno 1080", "Solar Flare" };
        public BoardController Board;
        public BoostManager Boost;
        [Tooltip("Freshness tiers. Unassigned = GDD defaults.")]
        public RiderTuning Tuning;

        [Header("Tuning")]
        [Tooltip("Seconds without a new trick before the combo banks. Bails and shoves lose it immediately.")]
        public float ComboWindow = 20f;
        public float MaxMultiplier = 5f;
        public float MultiplierPerLink = 0.5f;
        public float UberDuration = 0.75f;
        public float UberMinHeight = 2f;
        public float MinGrabTime = 0.15f;
        [Tooltip("Boost spent when an uber trick lands. Below the max trick refill (0.35) so clean uber chains stay possible.")]
        public float UberLandCost = 0.25f;

        // ---- read-only ----
        public int TotalScore { get; private set; }
        public int ComboScore { get; private set; }
        public int ComboLinks { get; private set; }
        public float Multiplier => Mathf.Min(MaxMultiplier, 1f + MultiplierPerLink * Mathf.Max(0, ComboLinks - 1));
        public float BestMultiplier { get; private set; } = 1f;
        public float ComboTimer01 => ComboScore > 0 ? Mathf.Clamp01(_comboTimer / ComboWindow) : 0f;
        public int LettersLit { get; private set; }
        public bool IsUbering { get; private set; }
        public float UberProgress => IsUbering ? Mathf.Clamp01(_uberTimer / UberDuration) : 0f;
        public string CurrentGrab { get; private set; }
        public string LiveTrickName { get; private set; } = "";

        // ---- events ----
        public event Action<string, int> OnTrickLanded;
        public event Action<int> OnComboBanked;
        public event Action OnComboLost;
        public event Action<int> OnIgniteLetter;   // index 0..5
        public event Action OnIgnite;
        public event Action<string> OnUberStarted;

        readonly Dictionary<string, int> _repeats = new Dictionary<string, int>();
        float _comboTimer, _grabTime, _uberTimer;
        string _grabName, _uberName;
        bool _uberCompleted;

        void OnEnable()
        {
            Board.OnTakeoff += HandleTakeoff;
            Board.OnLand += HandleLand;
            Board.OnBail += HandleBail;
            Board.OnGrindEnd += HandleGrindEnd;
            Board.OnHit += HandleHit;
        }

        void OnDisable()
        {
            Board.OnTakeoff -= HandleTakeoff;
            Board.OnLand -= HandleLand;
            Board.OnBail -= HandleBail;
            Board.OnGrindEnd -= HandleGrindEnd;
            Board.OnHit -= HandleHit;
        }

        void HandleTakeoff()
        {
            _grabTime = 0f;
            _grabName = null;
            CurrentGrab = null;
            _uberCompleted = false;
            IsUbering = false;
            Board.LandingBlocked = false;
            LiveTrickName = "";
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var input = Board.CurrentInput;

            if (Board.State == RiderState.Air)
            {
                // Grabs: direction at grab start chooses the grab.
                if (input.GrabHeld && !IsUbering)
                {
                    if (_grabName == null) _grabName = GrabFor(input.Move);
                    CurrentGrab = _grabName;
                    _grabTime += dt;
                }
                else
                {
                    CurrentGrab = null;
                }

                // Uber tricks.
                if (input.UberPressed && !IsUbering && !_uberCompleted && Boost != null && Boost.IsUberState
                    && Board.HeightAboveGround >= UberMinHeight)
                {
                    IsUbering = true;
                    _uberTimer = 0f;
                    _uberName = UberNames[LettersLit % UberNames.Length];
                    Board.LandingBlocked = true;
                    OnUberStarted?.Invoke(_uberName);
                }
                if (IsUbering)
                {
                    _uberTimer += dt;
                    if (_uberTimer >= UberDuration)
                    {
                        IsUbering = false;
                        _uberCompleted = true;
                        Board.LandingBlocked = false;
                    }
                }

                LiveTrickName = BuildName(out _);
            }
            else if (Board.State == RiderState.Grinding)
            {
                LiveTrickName = Board.IsBoardslide ? "Boardslide" : "50-50 Grind";
                CurrentGrab = null;
            }
            else
            {
                CurrentGrab = null;
            }

            // Combo window runs everywhere except mid-trick (air / grind), so cruising a slope keeps it alive.
            if (Board.State == RiderState.Grounded && ComboScore > 0)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) BankCombo();
            }
        }

        void HandleLand(LandingInfo info)
        {
            if (!info.Clean) return; // Bail handles it.

            string name = BuildName(out int basePoints, info);
            if (basePoints <= 0)
            {
                // Plain landing still tops the meter up a bit and keeps the combo window alive.
                Boost?.Add(info.AirTime > 0.6f ? 0.03f : 0f);
                LiveTrickName = "";
                return;
            }

            _repeats.TryGetValue(name, out int count);
            _repeats[name] = count + 1;
            float factor = Freshness(count);
            int points = Mathf.RoundToInt(basePoints * factor);

            AddComboLink(points);
            Boost?.Add(Mathf.Clamp(0.06f + points / 4000f, 0f, 0.35f));
            OnTrickLanded?.Invoke(count > 0 ? $"{name} (x{count + 1})" : name, points);

            if (_uberCompleted)
            {
                _uberCompleted = false;
                Boost?.Drain(UberLandCost);
                if (LettersLit < IgniteWord.Length)
                {
                    LettersLit++;
                    OnIgniteLetter?.Invoke(LettersLit - 1);
                    if (LettersLit == IgniteWord.Length)
                    {
                        Boost?.ActivateIgnite();
                        OnIgnite?.Invoke();
                    }
                }
            }
            LiveTrickName = "";
        }

        void HandleGrindEnd()
        {
            float t = Board.GrindTime;
            string name = Board.IsBoardslide ? "Boardslide" : "50-50 Grind";
            _repeats.TryGetValue(name, out int count);
            _repeats[name] = count + 1;
            int points = Mathf.RoundToInt((150 + 450 * t) * Freshness(count));
            AddComboLink(points);
            Boost?.Add(0.05f + 0.1f * t);
            OnTrickLanded?.Invoke(name, points);
        }

        void HandleBail()
        {
            if (IsUbering) Boost?.Drain(1f);
            IsUbering = false;
            _uberCompleted = false;
            CurrentGrab = null;
            LiveTrickName = "";
            LoseCombo();
        }

        void HandleHit(Vector3 _) => LoseCombo();

        void LoseCombo()
        {
            if (ComboScore > 0) OnComboLost?.Invoke();
            ComboScore = 0;
            ComboLinks = 0;
        }

        void AddComboLink(int points)
        {
            ComboLinks++;
            ComboScore += points;
            _comboTimer = ComboWindow;
            BestMultiplier = Mathf.Max(BestMultiplier, Multiplier);
        }

        /// <summary>Banks any pending combo into the total (combo window expired, or run finished).</summary>
        public void BankCombo()
        {
            if (ComboScore <= 0) return;
            int banked = Mathf.RoundToInt(ComboScore * Multiplier);
            TotalScore += banked;
            ComboScore = 0;
            ComboLinks = 0;
            OnComboBanked?.Invoke(banked);
        }

        string BuildName(out int points, LandingInfo? landing = null)
        {
            float yaw = landing?.SpinDegrees ?? Board.AirYaw;
            float pitch = landing?.FlipDegrees ?? Board.AirPitch;
            float airTime = landing?.AirTime ?? Board.AirTime;

            int spin = Mathf.RoundToInt(Mathf.Abs(yaw) / 180f) * 180;
            int flips = Mathf.RoundToInt(Mathf.Abs(pitch) / 360f);
            bool grabbed = _grabTime >= MinGrabTime && _grabName != null;

            var sb = new StringBuilder();
            points = 0;
            if (_uberCompleted || IsUbering)
            {
                sb.Append(_uberName);
                points += 2500;
            }
            if (spin >= 180)
            {
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(yaw > 0 ? "FS " : "BS ").Append(spin);
                points += spin / 180 * 150;
            }
            if (grabbed)
            {
                sb.Append(sb.Length > 0 ? " " : "").Append(_grabName);
                points += 200 + Mathf.RoundToInt(_grabTime * 300);
            }
            if (flips > 0)
            {
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(flips > 1 ? $"Double {(pitch > 0 ? "Frontflip" : "Backflip")}" : pitch > 0 ? "Frontflip" : "Backflip");
                points += flips * 500;
            }
            if (points > 0) points += Mathf.RoundToInt(airTime * 100);
            return sb.ToString();
        }

        float Freshness(int repeats) => RiderTuning.OrDefault(Tuning).FreshnessFor(repeats);

        static string GrabFor(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.1f) return "Method";
            if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x)) return dir.y > 0 ? "Nosegrab" : "Tailgrab";
            return dir.x > 0 ? "Indy" : "Melon";
        }
    }
}
