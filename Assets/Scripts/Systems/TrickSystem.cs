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
        /// <summary>Fallback names for riders without a roster entry; roster riders use their own (D5.6).</summary>
        public const string IgniteUberName = "Ignite Overdrive";
        static readonly string[] UberNames = { "Supernova Spin", "Phoenix Flip", "Comet Tail", "Wildfire Method", "Inferno 1080", "Solar Flare" };
        public BoardController Board;
        public BoostManager Boost;
        [Tooltip("Combo, trick points, boost refills and freshness. Unassigned = defaults.")]
        public RiderTuning Tuning;

        RiderTuning T => RiderTuning.OrDefault(Tuning);
        public float ComboWindow => T.ComboWindow;
        /// <summary>Trick stat speeds the uber up (GDD §4.1).</summary>
        public float UberDuration => T.UberDuration / Board.Stats.Trick;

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
        /// <summary>Name of the uber currently being performed (D7.6 animation selection).</summary>
        public string CurrentUberName => IsUbering ? _uberName : null;
        /// <summary>True while the signature Tier-2 Ignite Uber is running.</summary>
        public bool CurrentUberIsIgnite => IsUbering && _uberTier2;
        public string CurrentGrab { get; private set; }
        public string LiveTrickName { get; private set; } = "";
        /// <summary>Freshness (0..1) of the trick most recently announced by <see cref="OnTrickLanded"/> (HUD badges).</summary>
        public float LastFreshness { get; private set; } = 1f;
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
        /// <summary>A textbook landing paid this much bonus boost (D9.3).</summary>
        public event Action<float> OnPerfectLanding;
        /// <summary>The rider's full Tier-1 uber set has been landed; the D9.8 super state starts.</summary>
        public event Action OnSuperState;
        /// <summary>A wall ride scored this many seconds (D9.6).</summary>
        public event Action<float> OnWallRide;

        readonly Dictionary<string, int> _repeats = new Dictionary<string, int>();
        readonly HashSet<string> _comboTricks = new HashSet<string>();
        readonly HashSet<string> _uberSetLanded = new HashSet<string>();
        float _tweakFeedPoints;
        float _comboTimer, _grabTime, _tweakTime, _uberTimer, _multiplier = 1f;
        float _manualTime, _manualDir, _grindPress;
        string _grabName, _uberName;
        bool _uberTier2, _uberQueued, _prevTweak, _tweakArmed, _comboRefreshed, _manualSpent;
        // Ubers finished in the current air (D4.7: several per jump, one after another). true = Tier-2 Ignite Uber.
        readonly List<bool> _airUbers = new List<bool>();
        readonly List<string> _airUberNames = new List<string>();

        /// <summary>Ubers finished so far in the current air.</summary>
        public int UbersThisAir => _airUbers.Count;

        RivalSystem _rival;

        void OnEnable()
        {
            _rival = GetComponent<RivalSystem>();
            Board.OnTakeoff += HandleTakeoff;
            Board.OnLand += HandleLand;
            Board.OnBail += HandleBail;
            Board.OnGrindStart += HandleGrindStart;
            Board.OnGrindEnd += HandleGrindEnd;
            Board.OnHit += HandleHit;
            Board.OnWallRideEnd += HandleWallRide;
        }

        void OnDisable()
        {
            Board.OnTakeoff -= HandleTakeoff;
            Board.OnLand -= HandleLand;
            Board.OnBail -= HandleBail;
            Board.OnGrindStart -= HandleGrindStart;
            Board.OnGrindEnd -= HandleGrindEnd;
            Board.OnHit -= HandleHit;
            Board.OnWallRideEnd -= HandleWallRide;
        }

        void HandleTakeoff()
        {
            EndManual(); // a manual into an ollie still counts
            _grabTime = _tweakTime = 0f;
            _tweakFeedPoints = 0f;
            _grabName = null;
            CurrentGrab = null;
            ClearUbers();
            _prevTweak = Board.CurrentInput.TweakHeld; // only a press made in the air starts an uber
            Board.LandingBlocked = false;
            LiveTrickName = "";
        }

        void ClearUbers()
        {
            _airUbers.Clear();
            _airUberNames.Clear();
            IsUbering = false;
            _uberQueued = false;
            _tweakArmed = false;
        }

        void StartUber()
        {
            IsUbering = true;
            _uberQueued = false;
            _uberTimer = 0f;
            _uberTier2 = Boost.IgniteActive;
            var def = _rival != null ? _rival.Def : null;
            var names = def != null && def.UberNames != null && def.UberNames.Length > 0 ? def.UberNames : UberNames;
            _uberName = _uberTier2 ? (def != null && !string.IsNullOrEmpty(def.IgniteUberName) ? def.IgniteUberName : IgniteUberName)
                                   : names[(LettersLit + _airUbers.Count) % names.Length];
            Board.LandingBlocked = true;
            OnUberStarted?.Invoke(_uberName);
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
                    // Shoulder grabs may land a frame apart, so a two-button grab can still upgrade early on.
                    if (_grabName == null || (input.Grab != GrabKind.ByDirection && _grabTime < GrabComboWindow))
                        _grabName = input.Grab != GrabKind.ByDirection ? GrabName(input.Grab) : _grabName ?? GrabFor(input.Move);
                    _grabTime += dt;
                    if (input.TweakHeld) _tweakTime += dt;
                    CurrentGrab = GrabLabel();
                }
                else
                {
                    CurrentGrab = null;
                }
                FeedTweak(input, dt);

                // Uber tricks: Uber button, or a fresh Tweak press while in Uber State (D10.1). In IGNITE: the Tier-2 Ignite
                // Uber. D4.7: several per air. Each runs to the end; a press during one queues the next, which starts as
                // soon as it finishes. Holding Tweak starts only the first; every further uber needs a press.
                if (IsUbering)
                {
                    _uberTimer += dt;
                    if (_uberTimer >= UberDuration)
                    {
                        IsUbering = false;
                        _airUbers.Add(_uberTier2);
                        _airUberNames.Add(_uberName);
                        Board.LandingBlocked = false;
                    }
                }
                bool tweakPress = input.TweakHeld && !_prevTweak;
                _prevTweak = input.TweakHeld;
                _tweakArmed = input.TweakHeld && (_tweakArmed || tweakPress);
                bool uberPress = input.UberPressed || tweakPress;
                bool canUber = Boost != null && Boost.IsUberState && Board.HeightAboveGround >= T.UberMinHeight;
                if (IsUbering) { if (uberPress) _uberQueued = true; }
                else
                {
                    // A Tweak held since a press below the minimum height starts the first uber once high enough.
                    bool want = _uberQueued || uberPress || (_airUbers.Count == 0 && _tweakArmed);
                    if (want && canUber) StartUber();
                    else _uberQueued = false; // too low or out of Uber State: the queued uber is dropped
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

        /// <summary>
        /// D9.5: a held tweaked grab feeds points and boost every step, scaled by the grab's freshness. The points ride
        /// the landing's base score; the meter fills live so the boost loop keeps rewarding the hold.
        /// </summary>
        void FeedTweak(RiderInputState input, float dt)
        {
            if (IsUbering || !input.GrabHeld || !input.TweakHeld || _grabName == null) return;
            _repeats.TryGetValue(GrabLabel() ?? _grabName, out int repeats);
            float freshness = T.FreshnessFor(repeats);
            _tweakFeedPoints += T.TweakFeedPointsPerSecond * freshness * dt;
            Boost?.Add(T.TweakFeedBoostPerSecond * freshness * dt);
        }

        /// <summary>Points accumulated by the current held tweak (live ticker / check).</summary>
        public int TweakFeedPoints => Mathf.RoundToInt(_tweakFeedPoints);

        /// <summary>D9.5 pure rule for the check.</summary>
        public static (int points, float boost) TweakFeedFor(RiderTuning t, float freshness, float seconds) =>
            (Mathf.RoundToInt(t.TweakFeedPointsPerSecond * freshness * seconds),
             t.TweakFeedBoostPerSecond * freshness * seconds);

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
            try { HandleCleanLand(info); }
            finally { RingMultiplier = 1; } // a ring counts for that jump only (D4.3)
        }

        void HandleCleanLand(LandingInfo info)
        {
            // D9.3: a tight, committed touchdown pays bonus boost and gets its own callout, trick or not.
            if (info.Perfect)
            {
                Boost?.Add(T.PerfectLandingBoost);
                OnPerfectLanding?.Invoke(T.PerfectLandingBoost);
            }

            string name = BuildName(out int basePoints, info);
            _tweakFeedPoints = 0f;
            if (basePoints <= 0)
            {
                // Plain landing: no boost (DECISIONS D2.8), only tricks refill.
                LiveTrickName = "";
                return;
            }

            ScoreTrick(name, basePoints, T.MultiplierPerLink);

            if (_airUbers.Count > 0) Boost?.RefreshUber(); // D2.3: no landing cost
            foreach (var uberName in _airUberNames) _uberSetLanded.Add(uberName);
            TryActivateSuper();
            foreach (bool tier2 in _airUbers)
            {
                // D4.7: every Tier-1 uber landed lights one letter.
                if (!tier2 && LettersLit < IgniteWord.Length)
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

        /// <summary>D9.6: a wall ride is a combo link like a grind.</summary>
        void HandleWallRide(float seconds)
        {
            if (seconds <= 0f) return;
            ScoreTrick("Wall Ride", Mathf.RoundToInt(T.WallRidePointsPerSecond * seconds), T.MultiplierPerLink);
            OnWallRide?.Invoke(seconds);
        }

        /// <summary>D9.8: landing every Tier-1 uber in the rider's set starts the super state.</summary>
        void TryActivateSuper()
        {
            if (Boost == null || Boost.SuperActive) return;
            var def = _rival != null ? _rival.Def : null;
            var names = def != null ? def.UberNames : null;
            if (names == null || names.Length == 0) return;
            foreach (var n in names)
                if (!_uberSetLanded.Contains(n)) return;
            Boost.ActivateSuper();
            OnSuperState?.Invoke();
        }

        /// <summary>Harness hook: land the rider's whole uber set through the same activation rule (D9.8 check).</summary>
        public bool TestLandFullUberSet()
        {
            var def = _rival != null ? _rival.Def : null;
            if (def == null || def.UberNames == null) return false;
            foreach (var n in def.UberNames) _uberSetLanded.Add(n);
            TryActivateSuper();
            return Boost != null && Boost.SuperActive;
        }

        /// <summary>Uber names landed this run (diagnostics / super-state check).</summary>
        public int UberSetLandedCount => _uberSetLanded.Count;

        /// <summary>
        /// D9.6 check hook: drives the same combo engine through air → rail → manual → air and reports whether one
        /// combo stayed alive across all four links. Resets the combo afterwards so the run is not polluted.
        /// </summary>
        public bool TestGroundChain()
        {
            ResetCombo();
            ScoreTrick("FS 360", 1200, T.MultiplierPerLink);
            ScoreTrick("50-50 Grind", 1000, T.MultiplierPerGrind);
            ScoreTrick("Nose Manual", 500, T.MultiplierPerLink);
            bool ok = ComboLinks >= 3;
            ScoreTrick("BS 360", 1200, T.MultiplierPerLink);
            ok &= ComboLinks >= 4 && ComboScore > 0;
            ResetCombo();
            return ok;
        }

        /// <summary>Applies freshness, links the combo, refills boost and announces the trick.</summary>
        void ScoreTrick(string name, int basePoints, float multiplierStep)
        {
            _repeats.TryGetValue(name, out int count);
            _repeats[name] = count + 1;
            float freshness = Freshness(count);
            int points = Mathf.RoundToInt(basePoints * freshness * RingMultiplier);
            string shown = count > 0 ? $"{name} (x{count + 1})" : name;
            if (RingMultiplier > 1) shown += $"  RING x{RingMultiplier}";
            RingMultiplier = 1;
            AddComboLink(name, points, multiplierStep);
            Boost?.Add(TrickBoost(T, points, freshness));
            LastFreshness = freshness;
            OnTrickLanded?.Invoke(shown, points);
        }

        void HandleBail()
        {
            RingMultiplier = 1;
            _manualDir = 0f;
            _manualTime = 0f;
            if (Boost != null) Boost.Drain(Boost.Meter * T.BailBoostDrain); // wipeout: lose 30% of the current meter
            if (IsUbering) Boost?.Drain(T.UberBailCost);
            Boost?.ExitUber();
            ClearUbers();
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

        /// <summary>Showoff ring multiplier for the current jump (D4.3): applies to the next scored landing or grind.</summary>
        public int RingMultiplier { get; private set; } = 1;

        public void ApplyRing(int multiplier) => RingMultiplier = Mathf.Max(RingMultiplier, multiplier);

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
            foreach (var n in _airUberNames) sb.Append(sb.Length > 0 ? " + " : "").Append(UberLabel(n));
            if (IsUbering) sb.Append(sb.Length > 0 ? " + " : "").Append(UberLabel(_uberName));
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

            points = TrickPoints(T, spin, flips * 360, grabbed ? _grabTime : 0f, grabbed ? _tweakTime : 0f, 0);
            points += Mathf.RoundToInt(_tweakFeedPoints); // D9.5: live tweak feed rides the landing score
            foreach (bool tier2 in _airUbers) points += tier2 ? T.IgniteUberPoints : T.UberPoints;
            if (IsUbering) points += _uberTier2 ? T.IgniteUberPoints : T.UberPoints;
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

        /// <summary>Uber name plus its fixed grab (D10.2), unless the name already says it.</summary>
        static string UberLabel(string name)
        {
            string grab = RiderPoses.UberGrab(name);
            return name.EndsWith(grab) ? name : $"{name} ({grab})";
        }

        string GrabLabel() => _grabName == null ? null : _tweakTime > _grabTime * 0.5f ? $"Tweaked {_grabName}" : _grabName;

        const float GrabComboWindow = 0.12f;

        static string GrabName(GrabKind k) => k switch
        {
            GrabKind.Melon => "Melon",
            GrabKind.Indy => "Indy",
            GrabKind.Tailgrab => "Tailgrab",
            GrabKind.Nosegrab => "Nosegrab",
            GrabKind.Method => "Method",
            GrabKind.DoubleHeel => "Double Heelgrab",
            _ => null,
        };

        static string GrabFor(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.1f) return "Method";
            if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x)) return dir.y > 0 ? "Nosegrab" : "Tailgrab";
            return dir.x > 0 ? "Indy" : "Melon";
        }
    }
}
