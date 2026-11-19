using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Trick &amp; combo engine. Listens to BoardController events, scores spins / flips / grabs / grinds / manuals /
    /// uber tricks (GDD §3, DECISIONS D2.x), applies diminishing returns, chains combos, feeds the boost meter and
    /// spells I-G-N-I-T-E.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class TrickSystem : MonoBehaviour
    {
        public const string IgniteWord = "IGNITE";
        public const string IgniteUberName = "Ignite Overdrive"; // Tier-2 placeholder until the Phase 5 roster
        static readonly string[] UberNames = { "Supernova Spin", "Phoenix Flip", "Comet Tail", "Wildfire Method", "Inferno 1080", "Solar Flare" };
        public BoardController Board;
        public BoostManager Boost;
        [Tooltip("Combo, trick points, boost refills and freshness. Unassigned = defaults.")]
        public RiderTuning Tuning;

        RiderTuning T => RiderTuning.OrDefault(Tuning);
        public float ComboWindow => T.ComboWindow;
        public float UberDuration => T.UberDuration;

        // ---- read-only ----
        public int TotalScore { get; private set; }
        public int ComboScore { get; private set; }
        public int ComboLinks { get; private set; }
        public float Multiplier => Mathf.Min(T.MaxMultiplier, _multiplier);
        public float BestMultiplier { get; private set; } = 1f;
        public float ComboTimer01 => ComboScore > 0 ? Mathf.Clamp01(_comboTimer / ComboWindow) : 0f;
        public int LettersLit { get; private set; }
        public bool IsUbering { get; private set; }
        public float UberProgress => IsUbering ? Mathf.Clamp01(_uberTimer / UberDuration) : 0f;
        public string CurrentGrab { get; private set; }
        public string LiveTrickName { get; private set; } = "";
        /// <summary>Seconds into the current flatland manual (0 when none).</summary>
        public float ManualTime => _manualTime;
        public bool IsManualing => _manualDir != 0f;
        /// <summary>0..1 balance left on the current manual.</summary>
        public float ManualBalance01 => IsManualing ? 1f - Mathf.Clamp01(_manualTime / T.ManualMaxTime) : 0f;

        // ---- events ----
        public event Action<string, int> OnTrickLanded;
        public event Action<int> OnComboBanked;
        public event Action OnComboLost;
        public event Action<int> OnIgniteLetter;   // index 0..5
        public event Action OnIgnite;
        public event Action<string> OnUberStarted;

        readonly Dictionary<string, int> _repeats = new Dictionary<string, int>();
        readonly HashSet<string> _comboTricks = new HashSet<string>();
        float _comboTimer, _grabTime, _tweakTime, _uberTimer, _multiplier = 1f;
        float _manualTime, _manualDir, _grindPress;
        string _grabName, _uberName;
        bool _uberCompleted, _uberTier2, _comboRefreshed, _manualSpent;

        void OnEnable()
        {
            Board.OnTakeoff += HandleTakeoff;
            Board.OnLand += HandleLand;
            Board.OnBail += HandleBail;
            Board.OnGrindStart += HandleGrindStart;
            Board.OnGrindEnd += HandleGrindEnd;
            Board.OnHit += HandleHit;
        }

        void OnDisable()
        {
            Board.OnTakeoff -= HandleTakeoff;
            Board.OnLand -= HandleLand;
            Board.OnBail -= HandleBail;
            Board.OnGrindStart -= HandleGrindStart;
            Board.OnGrindEnd -= HandleGrindEnd;
            Board.OnHit -= HandleHit;
        }

        void HandleTakeoff()
        {
            EndManual(); // a manual into an ollie still counts
            _grabTime = _tweakTime = 0f;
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
                // Grabs: direction at grab start chooses the grab; Tweak held while grabbing scores at the tweaked rate.
                if (input.GrabHeld && !IsUbering)
                {
                    if (_grabName == null) _grabName = GrabFor(input.Move);
                    _grabTime += dt;
                    if (input.TweakHeld) _tweakTime += dt;
                    CurrentGrab = GrabLabel();
                }
                else
                {
                    CurrentGrab = null;
                }

                // Uber tricks. In IGNITE the button performs the Tier-2 Ignite Uber.
                if (input.UberPressed && !IsUbering && !_uberCompleted && Boost != null && Boost.IsUberState
                    && Board.HeightAboveGround >= T.UberMinHeight)
                {
                    IsUbering = true;
                    _uberTimer = 0f;
                    _uberTier2 = Boost.IgniteActive;
                    _uberName = _uberTier2 ? IgniteUberName : UberNames[LettersLit % UberNames.Length];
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
                if (input.Press != 0f) _grindPress = input.Press;
                LiveTrickName = GrindName();
                CurrentGrab = null;
            }
            else
            {
                CurrentGrab = null;
                if (Board.State == RiderState.Grounded) TickManual(input, dt);
                else EndManual();
            }

            // Combo window runs while riding, so cruising keeps it alive for ComboWindow seconds. A manual pauses it.
            if (Board.State == RiderState.Grounded && ComboScore > 0 && !IsManualing)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) BankCombo();
            }
        }

        // ------------------------------------------------------------------ manual
        void TickManual(RiderInputState input, float dt)
        {
            if (input.Press == 0f) { _manualSpent = false; EndManual(); return; }
            if (_manualSpent) return;                                   // balance ran out: release to try again
            if (_manualDir != 0f && Mathf.Sign(input.Press) != _manualDir) EndManual(); // nose ↔ tail switch = new trick
            _manualDir = Mathf.Sign(input.Press);
            _manualTime += dt;
            LiveTrickName = ManualName();
            if (_manualTime >= T.ManualMaxTime) { EndManual(); _manualSpent = true; }
        }

        void EndManual()
        {
            if (_manualDir == 0f) return;
            float t = Mathf.Min(_manualTime, T.ManualMaxTime);
            string name = ManualName();
            _manualDir = 0f;
            _manualTime = 0f;
            LiveTrickName = "";
            if (t < T.ManualMinTime) return;
            ScoreTrick(name, Mathf.RoundToInt(T.ManualPointsPerSecond * t), T.MultiplierPerLink);
        }

        string ManualName() => _manualDir > 0f ? "Nose Manual" : "Tail Manual";

        // ------------------------------------------------------------------ landings
        void HandleLand(LandingInfo info)
        {
            if (!info.Clean) return; // Bail handles it.

            string name = BuildName(out int basePoints, info);
            if (basePoints <= 0)
            {
                // Plain landing: no boost (DECISIONS D2.8), only tricks refill.
                LiveTrickName = "";
                return;
            }

            ScoreTrick(name, basePoints, T.MultiplierPerLink);

            if (_uberCompleted)
            {
                _uberCompleted = false;
                Boost?.RefreshUber(); // D2.3: no landing cost
                if (!_uberTier2 && LettersLit < IgniteWord.Length)
                {
                    LettersLit++;
                    OnIgniteLetter?.Invoke(LettersLit - 1);
                    if (LettersLit < IgniteWord.Length)
                    {
                        Board.TopSpeedBonus = 1f + T.LetterTopSpeedBonus * LettersLit;
                        Boost?.Add(T.LetterBoostRefill);
                    }
                    else
                    {
                        Boost?.ActivateIgnite();
                        OnIgnite?.Invoke();
                    }
                }
            }
            LiveTrickName = "";
        }

        void HandleGrindStart(Rail _)
        {
            EndManual();
            _grindPress = 0f;
        }

        void HandleGrindEnd()
        {
            ScoreTrick(GrindName(), Mathf.RoundToInt(T.GrindPointsPerSecond * Board.GrindTime), T.MultiplierPerGrind);
        }

        string GrindName() => Board.IsBoardslide ? "Boardslide" : _grindPress > 0f ? "Nosepress" : _grindPress < 0f ? "Tailpress" : "50-50 Grind";

        /// <summary>Applies freshness, links the combo, refills boost and announces the trick.</summary>
        void ScoreTrick(string name, int basePoints, float multiplierStep)
        {
            _repeats.TryGetValue(name, out int count);
            _repeats[name] = count + 1;
            float freshness = Freshness(count);
            int points = Mathf.RoundToInt(basePoints * freshness);
            AddComboLink(name, points, multiplierStep);
            Boost?.Add(TrickBoost(T, points, freshness));
            OnTrickLanded?.Invoke(count > 0 ? $"{name} (x{count + 1})" : name, points);
        }

        void HandleBail()
        {
            _manualDir = 0f;
            _manualTime = 0f;
            if (Boost != null) Boost.Drain(Boost.Meter * T.BailBoostDrain); // wipeout: lose 30% of the current meter
            if (IsUbering) Boost?.Drain(T.UberBailCost);
            Boost?.ExitUber();
            IsUbering = false;
            _uberCompleted = false;
            CurrentGrab = null;
            LiveTrickName = "";
            LoseCombo();
        }

        void HandleHit(Vector3 _)
        {
            _manualDir = 0f;
            _manualTime = 0f;
            Boost?.ExitUber();
            LoseCombo();
        }

        void LoseCombo()
        {
            if (ComboScore > 0) OnComboLost?.Invoke();
            ResetCombo();
        }

        void ResetCombo()
        {
            ComboScore = 0;
            ComboLinks = 0;
            _multiplier = 1f;
            _comboTricks.Clear();
            _comboRefreshed = false;
        }

        void AddComboLink(string name, int points, float multiplierStep)
        {
            if (ComboLinks > 0) _multiplier += multiplierStep; // the first link starts the chain at x1
            ComboLinks++;
            ComboScore += points;
            _comboTimer = ComboWindow;
            BestMultiplier = Mathf.Max(BestMultiplier, Multiplier);

            // GDD §3.2: the Nth distinct trick in a combo refreshes everything else by one tier, once per combo.
            _comboTricks.Add(name);
            if (!_comboRefreshed && _comboTricks.Count >= T.FreshnessRefreshDistinct)
            {
                _comboRefreshed = true;
                foreach (var key in new List<string>(_repeats.Keys))
                    if (!_comboTricks.Contains(key) && _repeats[key] > 0) _repeats[key]--;
            }
        }

        /// <summary>Flat points straight into the banked total, outside the combo (e.g. Nemesis knockdown, D3.10).</summary>
        public void AddBonus(int points)
        {
            if (points > 0) TotalScore += points;
        }

        /// <summary>Banks any pending combo into the total (combo window expired, or run finished).</summary>
        public void BankCombo()
        {
            EndManual();
            if (ComboScore <= 0) return;
            int banked = Mathf.RoundToInt(ComboScore * Multiplier);
            TotalScore += banked;
            ResetCombo();
            OnComboBanked?.Invoke(banked);
        }

        string BuildName(out int points, LandingInfo? landing = null)
        {
            float yaw = landing?.SpinDegrees ?? Board.AirYaw;
            float pitch = landing?.FlipDegrees ?? Board.AirPitch;
            int spin = Mathf.RoundToInt(Mathf.Abs(yaw) / 180f) * 180;
            int flips = Mathf.RoundToInt(Mathf.Abs(pitch) / 360f);
            bool grabbed = _grabTime >= T.MinGrabTime && _grabName != null;

            var sb = new StringBuilder();
            if (_uberCompleted || IsUbering) sb.Append(_uberName);
            if (spin >= 180)
            {
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(yaw > 0 ? "FS " : "BS ").Append(spin);
            }
            if (grabbed) sb.Append(sb.Length > 0 ? " " : "").Append(GrabLabel());
            if (flips > 0)
            {
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(flips > 1 ? $"Double {(pitch > 0 ? "Frontflip" : "Backflip")}" : pitch > 0 ? "Frontflip" : "Backflip");
            }

            points = TrickPoints(T, spin, flips * 360, grabbed ? _grabTime : 0f, grabbed ? _tweakTime : 0f,
                _uberCompleted || IsUbering ? (_uberTier2 ? 2 : 1) : 0);
            return sb.ToString();
        }

        /// <summary>
        /// GDD §3.1 base points for one air (before freshness and multiplier). Rotation uses the larger of spin and flip
        /// degrees, +50% when both are present (off-axis). Grabs pay per second, tweaked seconds at the tweaked rate.
        /// uberTier: 0 none, 1 Tier-1, 2 Tier-2 Ignite Uber.
        /// </summary>
        /// <summary>Boost for one landed trick (DECISIONS D2.8): flat part × freshness plus points, capped.</summary>
        public static float TrickBoost(RiderTuning t, int points, float freshness) =>
            Mathf.Min(t.BoostPerTrick * freshness + points * t.BoostPerTrickPoint, t.BoostTrickMax);

        public static int TrickPoints(RiderTuning t, int spinDeg, int flipDeg, float grabTime, float tweakTime, int uberTier)
        {
            float points = t.RotationPointsFor(Mathf.Max(spinDeg, flipDeg));
            if (spinDeg >= 180 && flipDeg >= 360) points *= 1f + t.OffAxisBonus;
            if (grabTime >= t.MinGrabTime)
            {
                float tweak = Mathf.Clamp(tweakTime, 0f, grabTime);
                points += (grabTime - tweak) * t.GrabPointsPerSecond + tweak * t.TweakedGrabPointsPerSecond;
            }
            if (uberTier == 1) points += t.UberPoints;
            else if (uberTier == 2) points += t.IgniteUberPoints;
            return Mathf.RoundToInt(points);
        }

        float Freshness(int repeats) => T.FreshnessFor(repeats);

        string GrabLabel() => _grabName == null ? null : _tweakTime > _grabTime * 0.5f ? $"Tweaked {_grabName}" : _grabName;

        static string GrabFor(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.1f) return "Method";
            if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x)) return dir.y > 0 ? "Nosegrab" : "Tailgrab";
            return dir.x > 0 ? "Indy" : "Melon";
        }
    }
}
