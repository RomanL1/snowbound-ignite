using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Command-line smoke test for player builds (no effect otherwise):
    ///   -autopilot              drive the player with a bot (jumps kickers, spins, grabs, ubers, grinds)
    ///   -cheatboost             keep the boost meter full (exercise uber → I-G-N-I-T-E quickly)
    ///   -autoquit &lt;seconds&gt;     quit after N seconds, printing an [AUTOTEST] summary
    ///   -shot &lt;path&gt;@&lt;seconds&gt;  capture a screenshot (repeatable)
    ///   -loopcourse             warp the player back to the start after the finish (letters and score carry over),
    ///                           so long checks like "ignite" aren't cut short by the ~35 s greybox course
    ///   -checks &lt;list&gt;        pass/fail checks, comma-separated or "all": lap, trick, combo, ignite, surfaces, landing.
    ///                           surfaces = rode packed snow, powder and ice and ground a rail; landing = the GDD
    ///                           tolerance (±35° tilt, ±40° yaw) accepts/rejects synthetic orientations at the edges.
    ///                           points = GDD §3.1 point table and freshness tiers; press = a manual and a tweaked grab
    ///                           landed; letters = each lit letter 1-5 raised top speed by the GDD +2%.
    ///                           rivalry = grudge rules hold, and staged player shoves turn one AI into a Nemesis
    ///                           whose knockdown pays the +15,000 bonus.
    ///                           lan = (needs "-mode Lan" and a second copy on the LAN) paired, raced to the finish on
    ///                           both machines, partner state streamed in, and one staged network shove resolved
    ///                           (host throws it, guest takes it). Not part of "all".
    ///                           chain = a clean landing with two or more ubers from one jump (D4.7).
    ///                           gates = every Race checkpoint passed, and a staged miss at checkpoint 3 resets the player
    ///                           to that gate. showoff (needs "-mode Showoff") = medal and overtime rules, a staged
    ///                           snowflake pays +5,000 and a staged ring multiplies the next landed trick. freeride (needs
    ///                           "-mode Freeride") = no rivals, a set marker warps back with its position and speed.
    ///                           Quits early once every check passes; exit code 0 = all passed, 1 = a check failed.
    ///                           "exit" is always implied: the harness must reach its own clean quit.
    /// </summary>
    public class AutoTestHarness : MonoBehaviour
    {
        public GameObject Player;

        float _quitAt = -1f;
        bool _cheatBoost, _loopCourse;
        int _laps;
        readonly List<(string path, float time)> _shots = new List<(string, float)>();
        TrickSystem _tricks;
        BoardController _board;
        BoostManager _boost;
        int _landings, _bails, _grinds, _letters;
        float _maxSpeed, _logTimer;
        bool _ignite;
        int _tricksLanded, _combosBanked;
        readonly List<string> _checks = new List<string>();
        static readonly string[] AllChecks = { "lap", "trick", "combo", "ignite", "surfaces", "landing", "points", "press", "letters", "rivalry", "gates", "chain", "stats", "progress", "presentation", "course", "settings", "remap", "migration", "perf", "airtime", "perfectland", "speedfx", "tweak", "groundchain", "uberset", "superstate", "routes",
            "announcer", "musicstate", "replay" };
        /// <summary>Need their own run: "-mode Showoff -checks showoff" / "-mode Freeride -checks freeride".</summary>
        static readonly string[] ModeChecks = { "lan", "showoff", "freeride", "soak" };
        bool? _pointsRule, _grudgeRule;
        bool _shoveHeightOk = true;
        int _shovesLanded, _knockdowns, _staged;
        RivalSystem _playerRival, _stageVictim;
        float _nextStage = 3f, _expectedGrudge;
        bool _nemesisKnock, _nemesisBonusOk = true;
        int _scoreBeforeShove, _rivalTricks;
        bool _manualSeen, _tweakSeen, _letterBonusOk = true;
        int _bonusLetters;
        // Phase 9 air fantasy (D9.2) and perfect landing (D9.3).
        float _bestLAir, _minAirRate = 1f;
        char _lastLaunchSize = ' ';
        bool _perfectSeen, _perfectBoostOk;
        float _boostAtLanding;
        bool? _perfectRule;
        bool? _speedFxRule;
        bool _speedFxSeen;
        float _maxPullback;
        // Phase 9 tweak / ground chain / uber set / super state.
        bool _tweakFeedSeen, _wallRideSeen, _groundChainSeen, _chainRule;
        int _chainStage;
        bool? _uberSetRule, _superRule;
        bool _superSeen;
        // Phase 9 routes (D9.9).
        bool? _routesRule, _announcerRule, _musicRule, _replayRule;
        int _routeIndex, _routesTaken;
        bool _routeStaged;
        float _routeTargetZ;
        readonly HashSet<SurfaceType> _surfaces = new HashSet<SurfaceType>();
        bool? _landingRule;
        ArcadeCamera _cam;
        float _igniteFov;
        // Phase 4 mode checks.
        bool _gateStaged, _gateMissSeen, _gateResetOk, _gateRepassed;
        int _stagedGate = -1;
        bool? _showoffRules;
        bool _ringStaged, _ringTrickSeen, _flakeOk, _flakeStaged;
        bool _markerSet, _warpOk, _warpTried;
        int _ringIdx = int.MinValue;
        bool _chainSeen;
        bool? _statRule, _progressRule;
        bool _uberNameSeen, _uberNameOk = true;
        float _markerAt;
        Vector3 _markerPos;
        float _markerSpeed;
        // Phase 8 checks.
        bool? _settingsRule, _remapRule, _migrationRule, _perfRule;
        bool _remapMapOk, _remapDriven;
        int _remapPhase;
        float _remapAt;
        RiderInputSource _remapBoardPrev, _remapBoostPrev;
        string _remapOldKey, _remapOldPad;
        int _perfPhase;
        float _perfAt;
        long _perfStart;
        int _perfFrames;
        string _lastModeText = "";
        int _perfLogCount;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            bool autopilot = false;
            for (int i = 0; i < args.Length; i++)
            {
                string next = i + 1 < args.Length ? args[i + 1] : null;
                switch (args[i])
                {
                    case "-autopilot": autopilot = true; break;
                    case "-cheatboost": _cheatBoost = true; break;
                    case "-loopcourse": _loopCourse = true; break;
                    case "-autoquit": _quitAt = float.Parse(next, CultureInfo.InvariantCulture); break;
                    case "-checks":
                        foreach (var c in next.Split(','))
                            if (c == "all") _checks.AddRange(AllChecks);
                            else if (Array.IndexOf(AllChecks, c) >= 0 || Array.IndexOf(ModeChecks, c) >= 0) _checks.Add(c);
                            else Debug.LogError($"[AUTOTEST] unknown check '{c}'");
                        break;
                    case "-shot":
                        int at = next.LastIndexOf('@');
                        _shots.Add((next.Substring(0, at), float.Parse(next.Substring(at + 1), CultureInfo.InvariantCulture)));
                        break;
                }
            }

            if (!autopilot && _quitAt < 0f && _shots.Count == 0 && _checks.Count == 0) { enabled = false; return; }
            GrudgeStore.Persist = false; // test runs never touch the player's save

            _board = Player.GetComponent<BoardController>();
            _boost = Player.GetComponent<BoostManager>();
            _tricks = Player.GetComponent<TrickSystem>();

            if (autopilot)
            {
                var bot = Player.AddComponent<AutopilotInputSource>();
                bot.Board = _board;
                bot.Boost = _boost;
                _board.InputSource = bot;
                _boost.InputSource = bot;
            }

            _board.OnTakeoff += () => _lastLaunchSize = _board.LastLaunchKickerSize;
            _board.OnLand += i =>
            {
                if (i.Clean) _landings++;
                if (_lastLaunchSize == 'L' && i.AirTime > _bestLAir)
                {
                    _bestLAir = i.AirTime;
                    Debug.Log($"[AUTOTEST] L kicker air {i.AirTime:0.00}s (best) launch={_lastLaunchSize}");
                }
            };
            // Cheatboost keeps Uber State latched, where grab + tweak starts an uber (D4.6). Drop it on every third
            // takeoff until a tweaked grab has landed, so "press" can still see one.
            int takeoffs = 0;
            _board.OnTakeoff += () => { if (_cheatBoost && !_tweakSeen && ++takeoffs % 3 == 0) _boost.ExitUber(); };
            _board.OnLand += i => Debug.Log($"[AUTOTEST] land clean={i.Clean} air={i.AirTime:0.00}s yaw={i.SpinDegrees:0} pitch={i.FlipDegrees:0} " +
                                            $"tiltErr={i.TiltError:0} yawErr={i.YawError:0} surface={i.Surface} uber={_tricks.IsUbering}");
            _cam = FindAnyObjectByType<ArcadeCamera>();
            _board.OnBail += () => _bails++;
            _board.OnGrindStart += _ => _grinds++;
            _tricks.OnIgniteLetter += i =>
            {
                _letters = i + 1;
                if (_letters < TrickSystem.IgniteWord.Length)
                {
                    // TrickSystem applies the bonus right after the event; check it on the next frame.
                    _bonusLetters = _letters;
                }
                Debug.Log($"[AUTOTEST] letter {TrickSystem.IgniteWord[i]} lit at t={Time.timeSinceLevelLoad:0.0}");
            };
            _tricks.OnIgnite += () => { _ignite = true; Debug.Log($"[AUTOTEST] IGNITE MODE at t={Time.timeSinceLevelLoad:0.0}"); };
            _tricks.OnPerfectLanding += b =>
            {
                _perfectSeen = true;
                _perfectBoostOk &= b >= RiderTuning.OrDefault(_board.Tuning).PerfectLandingBoost - 1e-4f;
                Debug.Log($"[AUTOTEST] perfect landing +{b * 100f:0} boost");
            };
            _tricks.OnTrickLanded += (n, p) =>
            {
                _tricksLanded++;
                if (n.Contains("Manual")) _manualSeen = true;
                if (n.Contains("Tweaked")) _tweakSeen = true;
            };
            _tricks.OnTrickLanded += (n, p) =>
            {
                Debug.Log($"[AUTOTEST] trick '{n}' +{p}");
                if (n.Contains("Manual"))
                {
                    if (_chainStage == 2) _chainStage = 3;
                }
                else if (!n.Contains("Grind") && !n.Contains("Wall Ride") && !n.Contains("Tweaked"))
                {
                    if (_chainStage == 0) _chainStage = 1;
                    else if (_chainStage == 3) { _chainStage = 4; _groundChainSeen = true; }
                }
            };
            _board.OnGrindStart += _ => { if (_chainStage == 1) _chainStage = 2; };
            _tricks.OnComboLost += () => _chainStage = 0;
            _tricks.OnWallRide += s => { _wallRideSeen = true; Debug.Log($"[AUTOTEST] wall ride {s:0.00}s"); };
            _tricks.OnSuperState += () => { _superSeen = true; Debug.Log("[AUTOTEST] super state fired"); };
            _tricks.OnComboBanked += p => { _combosBanked++; Debug.Log($"[AUTOTEST] combo banked +{p}"); };
            var rival = Player.GetComponent<RivalSystem>();
            if (rival != null) rival.OnShoveLanded += v => Debug.Log($"[AUTOTEST] knocked {v.RiderId} ignite={_boost.IgniteActive} boosting={_boost.IsBoosting} auraKnocks={rival.AuraKnocks}");
            _playerRival = Player.GetComponent<RivalSystem>();
            foreach (var r in FindObjectsByType<RivalSystem>(FindObjectsInactive.Exclude))
            {
                var attacker = r;
                if (_stageVictim == null && !r.IsPlayer) _stageVictim = r;
                r.OnShoveResult += (v, res) =>
                {
                    _shovesLanded++;
                    if (res.Bailed) _knockdowns++;
                    TrackExpectedGrudge(attacker, v, res);
                    Debug.Log($"[AUTOTEST] shove {attacker.RiderId}->{v.RiderId} bailed={res.Bailed} nemesis={res.Nemesis} " +
                              $"stolen={res.Stolen * 100f:0} grudge={v.GrudgeAgainst(attacker):0}");
                };
            }
            _tricks.OnTrickLanded += (n, p) =>
            {
                if (_tricks.UbersThisAir < 2 || _chainSeen) return;
                _chainSeen = true;
                Debug.Log($"[AUTOTEST] chained {_tricks.UbersThisAir} ubers in one jump: '{n}' +{p}");
            };
            _tricks.OnTrickLanded += (n, p) => { if (_ringStaged && n.Contains("RING x")) { _ringTrickSeen = true; Debug.Log($"[AUTOTEST] ring trick '{n}' +{p}"); } };
            _tricks.OnUberStarted += n =>
            {
                Debug.Log($"[AUTOTEST] uber start '{n}' h={_board.HeightAboveGround:0.0}");
                var def = Player.GetComponent<RivalSystem>().Def;
                if (def == null) return;
                _uberNameSeen = true;
                bool own = n == def.IgniteUberName || Array.IndexOf(def.UberNames, n) >= 0;
                if (!own) { _uberNameOk = false; Debug.Log($"[AUTOTEST] uber '{n}' is not one of {def.Id}'s  MISMATCH"); }
            };
            Debug.Log($"[AUTOTEST] harness active autopilot={autopilot} cheatboost={_cheatBoost} loop={_loopCourse} quit={_quitAt} checks={string.Join(",", _checks)}");
        }

        /// <summary>Scene singletons exist by Start (Awake order between objects is not fixed).</summary>
        void Start()
        {
            _chainRule = _tricks.TestGroundChain();
            // D9.11: count rival tricks so a race proves they use the shared kickers, not just follow the line.
            foreach (var ts in FindObjectsByType<TrickSystem>(FindObjectsInactive.Exclude))
                if (ts != _tricks) ts.OnTrickLanded += (n, p) => _rivalTricks++;
            var game = GameModeManager.Instance;
            if (game != null)
                game.OnGate += (r, i, passed) =>
                {
                    if (r == null || r.gameObject != Player) return;
                    Debug.Log($"[AUTOTEST] gate {i + 1} {(passed ? "passed" : "MISSED")} at t={Time.timeSinceLevelLoad:0.0}");
                    if (!passed && i == _stagedGate) _gateMissSeen = true;
                    if (passed && i == _stagedGate && _gateMissSeen) _gateRepassed = true;
                };
        }

        static string LocalPos(Vector3 world)
        {
            var c = CourseInfo.Instance;
            if (c == null) return "?";
            Vector3 l = c.ToLocal(world);
            return $"({l.x:0.0},{l.y:0.0},{l.z:0})";
        }

        void Update()
        {
            float t = Time.timeSinceLevelLoad;
            _maxSpeed = Mathf.Max(_maxSpeed, _board.SpeedKmh);
            _minAirRate = Mathf.Min(_minAirRate, _board.AirRateScale);
            if (_cam != null) _maxPullback = Mathf.Max(_maxPullback, _cam.LastPullback01);
            if (SpeedLinesFX.LastIntensity > 0.25f) _speedFxSeen = true;
            if (_bonusLetters > 0)
            {
                float want = 1f + RiderTuning.OrDefault(_board.Tuning).LetterTopSpeedBonus * _bonusLetters;
                bool ok = Mathf.Abs(_board.TopSpeedBonus - want) < 1e-4f;
                _letterBonusOk &= ok;
                Debug.Log($"[AUTOTEST] letter {_bonusLetters} top speed bonus x{_board.TopSpeedBonus:0.000} expected x{want:0.000} ok={ok}");
                _bonusLetters = 0;
            }
            if (_board.State == RiderState.Grounded || _board.State == RiderState.Grinding)
            {
                if (_surfaces.Add(_board.Surface)) Debug.Log($"[AUTOTEST] surface {_board.Surface} at t={t:0.0} speed={_board.SpeedKmh:0}kmh");
            }
            if (_boost.IgniteActive && _cam != null) _igniteFov = Mathf.Max(_igniteFov, _cam.Fov);
            if (_loopCourse) LoopCourse();
            if (_checks.Contains("rivalry")) StageRivalry(t);
            if (_checks.Contains("lan")) StageLanShove();
            if (_checks.Contains("gates")) StageGateMiss();
            if (_checks.Contains("showoff")) StageShowoff(t);
            if (_checks.Contains("freeride")) StageFreeride(t);
            if (_checks.Contains("routes")) StageRoutes(t);
            // A long combo normally banks on its own, but the route pass can keep feeding links. Force one bank so the
            // combo check sees the banking path even on a very busy automated run.
            if (_checks.Contains("combo") && _combosBanked == 0 && t > 20f && _tricks.ComboScore > 0) _tricks.BankCombo();
            // D9.5: make sure the tweak input is exercised even while cheatboost keeps Uber State latched.
            if (!_tweakSeen && _board.State == RiderState.Air && _tricks.CurrentGrab != null)
            {
                _boost.ExitUber();
                AutopilotInputSource.ForceTweak = true;
            }
            else if (_board.State != RiderState.Air) AutopilotInputSource.ForceTweak = false;
            if (_tricks.CurrentGrab != null && _tricks.CurrentGrab.StartsWith("Tweaked")) _tweakSeen = true;
            if (_tricks.TweakFeedPoints > 30) _tweakFeedSeen = true;
            if (_board.IsWallRiding) _wallRideSeen = true;
            if (_cheatBoost && !_boost.IgniteActive && !_tricks.IsUbering && _board.State != RiderState.Air)
            {
                // After a bail/shove a full meter must dip before Uber State re-latches; a pinned meter never would.
                if (!_boost.IsUberState && _boost.Meter >= 0.999f) _boost.Drain(0.05f);
                else _boost.Add(1f);
            }

            _logTimer -= Time.deltaTime;
            if (_logTimer <= 0f)
            {
                _logTimer = 2f;
                Debug.Log($"[AUTOTEST] t={t:0.0} state={_board.State} speed={_board.SpeedKmh:0}kmh boost={_boost.Meter:0.00} " +
                          $"score={_tricks.TotalScore} combo={_tricks.ComboScore}x{_tricks.Multiplier:0.0} letters={_tricks.LettersLit} " +
                          $"pos={LocalPos(_board.transform.position)} n.y={_board.GroundNormal.y:0.00} kin={_board.IsKinematic} hit='{_board.LastCollider}' " +
                          $"vel={_board.Velocity} surf={_board.Surface} jump={_board.CurrentInput.JumpHeld} move={_board.CurrentInput.Move} frozen={_board.IsFrozen} " +
                          $"run={GameModeManager.Instance?.State}");
            }

            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                if (t < _shots[i].time) continue;
                ScreenCapture.CaptureScreenshot(_shots[i].path);
                Debug.Log($"[AUTOTEST] screenshot {_shots[i].path}");
                _shots.RemoveAt(i);
            }

            bool allPassed = _checks.Count > 0 && _checks.TrueForAll(Passed);
            if ((_quitAt > 0f && t >= _quitAt) || allPassed)
            {
                Debug.Log($"[AUTOTEST] SUMMARY landings={_landings} bails={_bails} grinds={_grinds} laps={_laps} letters={_letters} ignite={_ignite} " +
                          $"tricks={_tricksLanded} combos={_combosBanked} maxSpeed={_maxSpeed:0}kmh score={_tricks.TotalScore} " +
                          $"surfaces={string.Join("/", _surfaces)} igniteFov={_igniteFov:0} " +
                          $"shoves={_shovesLanded} knockdowns={_knockdowns} maxGrudge={MaxGrudge():0} staged={_staged} " +
                          $"stagedGrudge={(_stageVictim != null ? _stageVictim.GrudgeAgainst(_playerRival) : 0):0}/{_expectedGrudge:0} " +
                          $"result='{GameModeManager.Instance?.ResultText?.Split('\n')[0]}'" +
                          (GameModeManager.Instance?.Lan != null
                              ? $" lan: host={LanSession.Instance?.IsHost} statesIn={GameModeManager.Instance.Lan.StatesIn} remoteProgress={GameModeManager.Instance.Lan.RemoteProgress:0} remoteFinished={GameModeManager.Instance.Lan.RemoteFinished} shoveResults={_lanShoveResults} shoved={_lanShoved}"
                              : ""));
                int failed = 0;
                foreach (var c in _checks)
                {
                    bool ok = Passed(c);
                    if (!ok) failed++;
                    Debug.Log($"[AUTOTEST] CHECK {c} {(ok ? "PASS" : "FAIL")}");
                }
                if (_checks.Count > 0) Debug.Log($"[AUTOTEST] RESULT {(failed == 0 ? "PASS" : "FAIL")} ({_checks.Count - failed}/{_checks.Count}) at t={t:0.0}");
                _quitAt = -1f;
                _checks.Clear();
                enabled = false;
                Debug.Log("[AUTOTEST] exit");
                Application.Quit(failed == 0 ? 0 : 1);
            }
        }

        // ------------------------------------------------------------------ Phase 4 modes
        /// <summary>Race: shove the player sideways out of checkpoint 3's span just before it, expect a miss + reset.</summary>
        void StageGateMiss()
        {
            var game = GameModeManager.Instance;
            var course = CourseInfo.Instance;
            var rider = Player.GetComponent<RivalSystem>();
            if (game == null || course == null || game.State != RunState.Running) return;
            if (_gateMissSeen && !_gateResetOk && !game.IsResetting(rider) && _stagedGate >= 0)
            {
                var gate = game.Layout.Gates[_stagedGate];
                Vector3 l = course.ToLocal(_board.transform.position);
                _gateResetOk = Mathf.Abs(l.z - (gate.Z - 4f)) < 6f && Mathf.Abs(l.x - gate.X) <= gate.Width * 0.5f;
                Debug.Log($"[AUTOTEST] gate reset to local ({l.x:0.0},{l.z:0}) gate=({gate.X:0.0},{gate.Z:0}) ok={_gateResetOk}");
                if (!_gateResetOk) _gateMissSeen = false; // retry on a later gate is not supported; fail visibly
            }
            if (_gateStaged || game.GateCount < 3 || game.PlayerGatesPassed != 2) return;
            var g = game.Layout.Gates[2];
            Vector3 local = course.ToLocal(_board.transform.position);
            float ahead = g.Z - local.z;
            if (ahead > 15f || ahead < 2f || _board.State == RiderState.Wipeout) return;
            _gateStaged = true;
            _stagedGate = 2;
            // Put the rider outside the gate only 2 m before its line, and pick the side that is still inside the run:
            // on the shaped tracks the other side is outside the wall, so the rider was reset to the centreline and
            // the gate counted as passed. With 15 m of run-up the AI also steered back in.
            float hw = course.HalfWidthAt(g.Z) - 2f;
            float xl = g.X - (g.Width * 0.5f + 6f), xr = g.X + (g.Width * 0.5f + 6f);
            float x = Mathf.Abs(xl) <= hw ? xl : xr;
            Vector3 off = new Vector3(x, local.y + 0.5f, g.Z - 2f);
            _board.Teleport(course.ToWorld(off), course.DownhillAt(off.z), _board.Speed);
            Debug.Log($"[AUTOTEST] staged gate miss: moved to x={off.x:0.0} (gate {g.X:0.0} +/-{g.Width * 0.5f:0.0}, run +/-{hw:0.0}), 2 m before checkpoint 3");
        }

        bool GatesHold()
        {
            var game = GameModeManager.Instance;
            return game != null && game.GateCount > 0 && game.State == RunState.Finished
                   && game.PlayerGatesPassed == game.GateCount && _gateMissSeen && _gateResetOk && _gateRepassed;
        }

        /// <summary>Showoff: medal table and overtime rule, then one staged ring and one staged snowflake.</summary>
        void StageShowoff(float t)
        {
            var game = GameModeManager.Instance;
            var content = CourseContent.Instance;
            var course = CourseInfo.Instance;
            if (game == null || content == null || course == null || game.Layout == null) return;
            var layout = game.Layout;
            _showoffRules ??= ShowoffRulesHold(layout);
            if (game.State != RunState.Running || t < 8f) return;
            Vector3 here = course.ToLocal(_board.transform.position);
            if (!_flakeStaged && layout.Snowflakes.Length > 0)
            {
                _flakeStaged = true;
                var f = layout.Snowflakes[0];
                int before = _tricks.TotalScore;
                content.TestSegment(new Vector3(f.X, f.Height, f.Z - 1f), new Vector3(f.X, f.Height, f.Z + 1f));
                _flakeOk = _tricks.TotalScore - before == RiderTuning.OrDefault(_board.Tuning).SnowflakePoints && content.SnowflakesCollected >= 1;
                Debug.Log($"[AUTOTEST] snowflake +{_tricks.TotalScore - before} collected={content.SnowflakesCollected} ok={_flakeOk}");
            }
            // A staged ring that got used up by a plain landing: try the next one on a later jump.
            if (_ringStaged && !_ringTrickSeen && _tricks.RingMultiplier == 1) _ringStaged = false;
            if (_ringIdx == int.MinValue) _ringIdx = layout.Rings.Length - 1;
            if (!_ringStaged && !_ringTrickSeen && _ringIdx < layout.Rings.Length && _board.State == RiderState.Air && _board.HeightAboveGround > 1f)
            {
                // Through a ring far ahead of the bot, mid-air so the landing it is in scores it.
                int i = _ringIdx--;
                if (i < 0) return;
                var r = layout.Rings[i];
                int hits = content.RingsHit;
                content.TestSegment(new Vector3(r.X, r.Height, r.Z - 1f), new Vector3(r.X, r.Height, r.Z + 1f));
                bool applied = content.RingsHit == hits + 1 && _tricks.RingMultiplier == r.Multiplier;
                Debug.Log($"[AUTOTEST] ring x{r.Multiplier} staged at local z={here.z:0} applied={applied}");
                _ringStaged = applied;
            }
        }

        static bool ShowoffRulesHold(CourseLayout l)
        {
            var cases = new (string name, int got, int want)[]
            {
                ("below bronze", (int)l.MedalFor(l.ShowoffBronze - 1), (int)Medal.None),
                ("bronze", (int)l.MedalFor(l.ShowoffBronze), (int)Medal.Bronze),
                ("silver", (int)l.MedalFor(l.ShowoffSilver), (int)Medal.Silver),
                ("gold", (int)l.MedalFor(l.ShowoffGold), (int)Medal.Gold),
                ("next from 0", l.NextTarget(0), l.ShowoffBronze),
                ("overtime 0", GameModeManager.Overtime(l.ShowoffTargetTime, l.ShowoffTargetTime, 1000), 0),
                ("overtime 5.9s", GameModeManager.Overtime(l.ShowoffTargetTime + 5.9f, l.ShowoffTargetTime, 1000), 5000),
            };
            bool ok = true;
            foreach (var c in cases)
            {
                if (c.got != c.want) ok = false;
                Debug.Log($"[AUTOTEST] showoff '{c.name}' = {c.got} expected {c.want}{(c.got == c.want ? "" : "  MISMATCH")}");
            }
            return ok;
        }

        bool ShowoffHolds()
        {
            var game = GameModeManager.Instance;
            return _showoffRules == true && _flakeOk && _ringTrickSeen && game != null && game.ActiveRules == GameMode.Showoff
                   && game.State == RunState.Finished && game.ResultText.StartsWith("SCORE");
        }

        /// <summary>Freeride: set a marker on the ground, ride on, warp back; position and speed must come back.</summary>
        void StageFreeride(float t)
        {
            var game = GameModeManager.Instance;
            if (game == null || game.State != RunState.Running || game.ActiveRules != GameMode.Freeride) return;
            if (!_markerSet && t > 10f && _board.State == RiderState.Grounded && _board.Speed > 10f)
            {
                _markerSet = Freeride.SetMarker(_board);
                _markerPos = _board.transform.position;
                _markerSpeed = _board.Speed;
                _markerAt = t;
                Debug.Log($"[AUTOTEST] marker set={_markerSet} at {LocalPos(_markerPos)} speed={_markerSpeed * 3.6f:0}kmh");
            }
            else if (_markerSet && !_warpTried && t > _markerAt + 4f)
            {
                _warpTried = true;
                Freeride.Warp(_board);
                float d = Vector3.Distance(_board.transform.position, _markerPos);
                float v = _board.Speed;
                _warpOk = d < 1f && Mathf.Abs(v - _markerSpeed) < 0.25f * _markerSpeed;
                Debug.Log($"[AUTOTEST] warp distance={d:0.00} m speed={v * 3.6f:0}kmh (marker {_markerSpeed * 3.6f:0}) ok={_warpOk}");
            }
        }

        bool FreerideHolds()
        {
            var game = GameModeManager.Instance;
            if (game == null || game.ActiveRules != GameMode.Freeride) return false;
            int rivals = 0;
            foreach (var r in game.Rivals) if (r != null && r.gameObject.activeSelf) rivals++;
            return _warpOk && rivals == 0 && game.State == RunState.Finished;
        }

        void LoopCourse()
        {
            var course = CourseInfo.Instance;
            if (course == null || course.Progress(_board.transform.position) < course.Length + 15f) return;
            var rb = _board.GetComponent<Rigidbody>();
            Vector3 spawn = course.ToWorld(new Vector3(0f, 2f, 5f));
            rb.position = spawn;
            _board.transform.position = spawn;
            rb.linearVelocity = course.DownhillAt(5f) * 10f;
            _laps++;
            Debug.Log($"[AUTOTEST] loop {_laps} back to start at t={Time.timeSinceLevelLoad:0.0}");
        }

        /// <summary>Probe the landing rule (D1.3) just inside and just outside the tilt tolerance; yaw never bails.</summary>
        bool LandingRuleHolds()
        {
            Vector3 n = Vector3.up, v = Vector3.forward * 20f;
            float tilt = _board.CleanTiltTolerance;
            var cases = new (string name, Quaternion rot, bool clean)[]
            {
                ("level", Quaternion.identity, true),
                ("fakie", Quaternion.Euler(0, 180f, 0), true),
                ("pitch in", Quaternion.Euler(tilt - 1f, 0, 0), true),
                ("pitch out", Quaternion.Euler(tilt + 1f, 0, 0), false),
                ("roll in", Quaternion.Euler(0, 0, tilt - 1f), true),
                ("roll out", Quaternion.Euler(0, 0, tilt + 1f), false),
                ("sideways", Quaternion.Euler(0, 90f, 0), true),
                ("sideways + roll in", Quaternion.Euler(0, 90f, tilt - 1f), true),
                ("sideways + roll out", Quaternion.Euler(0, 90f, tilt + 1f), false),
                ("upside down", Quaternion.Euler(180f, 0, 0), false),
            };
            bool ok = true;
            foreach (var c in cases)
            {
                bool clean = _board.EvaluateLanding(c.rot, n, v, out float te, out float ye, out _);
                if (clean != c.clean) ok = false;
                Debug.Log($"[AUTOTEST] landing rule '{c.name}' tilt={te:0} yaw={ye:0} clean={clean} expected={c.clean}");
            }
            return ok;
        }

        /// <summary>GDD §3.1 / §3.2 values through the same scoring function the game uses.</summary>
        /// <summary>
        /// Riders rarely meet inside the 2.2 x 1.8 m shove box on their own, so every 1.5 s the harness parks one AI
        /// beside the player and the player shoves it: one light, then heavies, until the AI turns Nemesis and a
        /// Nemesis knockdown lands (GDD: Nemesis rivalry, +15,000, D3.10).
        /// </summary>
        void StageRivalry(float t)
        {
            var gm = GameModeManager.Instance;
            if (_playerRival == null || _stageVictim == null || t < _nextStage || _nemesisKnock || _staged >= 20) return;
            if (gm != null && gm.State != RunState.Running) return;
            var victimBoard = _stageVictim.Board;
            if (_board.State != RiderState.Grounded || victimBoard.State == RiderState.Wipeout || victimBoard.IsFrozen) return;
            _nextStage = t + 1.5f;

            Vector3 right = Vector3.Cross(Vector3.up, _board.Heading).normalized;
            Vector3 pos = _board.transform.position + right * 1.2f;
            var rb = _stageVictim.GetComponent<Rigidbody>();
            // D12.1: the same spot 3 m up is out of reach.
            _stageVictim.transform.position = pos + Vector3.up * 3f;
            _shoveHeightOk &= _playerRival.ShoveTarget(1f, out _) != _stageVictim;
            rb.position = pos;
            _stageVictim.transform.position = pos;
            rb.linearVelocity = _board.Velocity;

            bool heavy = _staged > 0;
            _scoreBeforeShove = _tricks.TotalScore;
            _staged++;
            bool hit = _playerRival.Shove(heavy, 1f);
            Debug.Log($"[AUTOTEST] staged shove {_staged} heavy={heavy} hit={hit} grudge={_stageVictim.GrudgeAgainst(_playerRival):0} " +
                      $"tier={_stageVictim.TierAgainst(_playerRival)}");
        }

        bool _lanShoveThrown, _lanShoved, _lanHooked, _lanWasHost;
        int _lanShoveResults;

        /// <summary>Host parks itself beside the partner's rider once and shoves it; the result comes back over the LAN.</summary>
        void StageLanShove()
        {
            var gm = GameModeManager.Instance;
            var lan = gm != null ? gm.Lan : null;
            if (lan == null) return;
            if (!_lanHooked)
            {
                _lanHooked = true;
                _playerRival.OnShoved += a => { if (a == lan.Remote) { _lanShoved = true; Debug.Log("[AUTOTEST] lan: shoved by partner"); } };
                _playerRival.OnShoveResult += (v, r) => { if (v == lan.Remote) { _lanShoveResults++; Debug.Log($"[AUTOTEST] lan: shove result bailed={r.Bailed} stolen={r.Stolen * 100f:0}"); } };
            }
            var net = LanSession.Instance;
            if (_lanShoveThrown || net == null || !net.IsHost || gm.State != RunState.Running || gm.RunTime < 4f) return;
            var victim = lan.Remote.Board;
            if (_board.State != RiderState.Grounded || victim.State == RiderState.Wipeout || !lan.Remote.gameObject.activeSelf) return;
            Vector3 right = Vector3.Cross(Vector3.up, victim.Heading).normalized;
            Vector3 pos = lan.Remote.transform.position - right * 1.2f;
            var rb = _board.GetComponent<Rigidbody>();
            rb.position = pos;
            _board.transform.position = pos;
            rb.linearVelocity = victim.Velocity;
            _lanShoveThrown = true;
            bool hit = _playerRival.Shove(true, 1f);
            Debug.Log($"[AUTOTEST] lan: staged shove hit={hit}");
            if (!hit) _lanShoveThrown = false;
        }

        bool LanHolds()
        {
            var gm = GameModeManager.Instance;
            var lan = gm != null ? gm.Lan : null;
            var net = LanSession.Instance;
            if (lan == null || net == null) return false;
            bool raced = gm.State == RunState.Finished && lan.RemoteFinished && lan.StatesIn > 100 && lan.RemoteProgress > 300f;
            _lanWasHost |= net.IsHost; // the partner may already have quit (Bye drops the pairing)
            bool shove = _lanWasHost ? _lanShoveResults > 0 : _lanShoved;
            return raced && shove;
        }

        /// <summary>Mirrors D3.6/D3.7 for the staged pair so the check can compare the store against the rules.</summary>
        void TrackExpectedGrudge(RivalSystem attacker, RivalSystem victim, ShoveResult res)
        {
            if (_stageVictim == null || _playerRival == null) return;
            var t = RiderTuning.OrDefault(_board.Tuning);
            if (victim == _stageVictim && attacker == _playerRival)
            {
                // A staged shove: the first is light, the rest heavy.
                _expectedGrudge = Mathf.Min(100f, _expectedGrudge + (_staged > 1 ? t.GrudgeHeavy : t.GrudgeLight));
                if (res.Nemesis)
                {
                    _nemesisKnock = true;
                    _nemesisBonusOk = _tricks.TotalScore - _scoreBeforeShove >= t.NemesisKnockdownPoints;
                    Debug.Log($"[AUTOTEST] NEMESIS knockdown, score +{_tricks.TotalScore - _scoreBeforeShove}");
                }
            }
            else if (attacker == _stageVictim && victim == _playerRival && res.Bailed)
                _expectedGrudge = Mathf.Max(0f, _expectedGrudge - t.GrudgeRevenge);
        }

        bool RivalryHolds()
        {
            if (_stageVictim == null || _playerRival == null) return false;
            float g = _stageVictim.GrudgeAgainst(_playerRival);
            var t = RiderTuning.OrDefault(_board.Tuning);
            var g2 = GameData.Instance;
            bool barks = g2 != null && RiderBarks.HasAll(g2.Riders);
            bool band = AIInputSource.RubberBandFor(-200f, t) > 1.01f
                        && AIInputSource.RubberBandFor(200f, t) < 0.99f
                        && Mathf.Abs(AIInputSource.RubberBandFor(0f, t) - 1f) < 1e-4f;
            return Mathf.Abs(g - _expectedGrudge) < 0.01f && _nemesisKnock && _nemesisBonusOk
                   && barks && band && _rivalTricks > 0;
        }

        /// <summary>DECISIONS D3.6-D3.7 and the GDD tiers, on throwaway rider ids (in-memory store).</summary>
        bool GrudgeRulesHold()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            const string a = "__test_a", b = "__test_b";
            float heavy3 = 0f;
            for (int i = 0; i < 3; i++) heavy3 = GrudgeStore.Add(a, b, t.GrudgeHeavy);
            var cases = new (string name, float got, float want)[]
            {
                ("3 heavy", heavy3, 45f),
                ("+light", GrudgeStore.Add(a, b, t.GrudgeLight), 50f),
                ("revenge", GrudgeStore.Add(a, b, -t.GrudgeRevenge), 40f),
                ("clamp 100", GrudgeStore.Add(a, b, 500f), 100f),
                ("clamp 0", GrudgeStore.Add(a, b, -500f), 0f),
                ("self", GrudgeStore.Add(a, a, 50f), 0f),
                ("tier 29", (float)GrudgeStore.TierOf(29.9f, t), (float)GrudgeTier.Neutral),
                ("tier 30", (float)GrudgeStore.TierOf(30f, t), (float)GrudgeTier.Annoyed),
                ("tier 70", (float)GrudgeStore.TierOf(70f, t), (float)GrudgeTier.Nemesis),
                ("steal light", t.BoostStealLight * 100f, 10f),
                ("steal heavy", t.BoostStealHeavy * 100f, 25f),
                ("steal nemesis", t.BoostStealNemesis * 100f, 50f),
            };
            bool ok = true;
            foreach (var c in cases)
            {
                bool hit = Mathf.Abs(c.got - c.want) < 1e-3f;
                ok &= hit;
                Debug.Log($"[AUTOTEST] grudge '{c.name}' = {c.got:0.##} expected {c.want:0.##}{(hit ? "" : "  MISMATCH")}");
            }
            return ok;
        }

        /// <summary>D5.4/D5.5 stat curve and clamping, and the roster cast onto this scene's riders (D5.3).</summary>
        bool StatRulesHold()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            var me = Player.GetComponent<RivalSystem>();
            var g = GameData.Instance;
            bool ok = true;
            void Case(string name, float got, float want)
            {
                bool hit = Mathf.Abs(got - want) < 1e-3f;
                ok &= hit;
                Debug.Log($"[AUTOTEST] stats '{name}' = {got:0.###} expected {want:0.###}{(hit ? "" : "  MISMATCH")}");
            }
            Case("stat 1", RiderStats.Multiplier(1, t), 0.92f);
            Case("stat 5", RiderStats.Multiplier(5, t), 1f);
            Case("stat 10", RiderStats.Multiplier(10, t), 1.1f);
            var hi = RiderStats.From(new StatLine(9, 9, 9, 10), new StatLine(2, 0, 0, 0), t);
            Case("9 + board 2 clamps to 10", hi.Points.Speed, 10f);
            Case("toughness 10 resist", hi.Resist, 0.9f);
            Case("1 - board 1 clamps to 1", RiderStats.From(new StatLine(1, 1, 1, 1), new StatLine(-1, 0, 0, 0), t).Points.Speed, 1f);
            if (g == null || me.Def == null) { Debug.Log("[AUTOTEST] stats: no roster cast  MISMATCH"); return false; }

            var want = RiderStats.From(me.Def, Session.PlayerBoard(g, SaveGame.Data), t);
            Case($"player {me.Def.Id} speed x", _board.Stats.Speed, want.Speed);
            Case($"player {me.Def.Id} trick x", _board.Stats.Trick, want.Trick);
            float baseTuck = t.TuckKmh / 3.6f * _board.TopSpeedBonus * _board.RubberBand;
            Case("tuck top speed scales with Speed", _board.MaxSpeed / baseTuck, want.Speed);
            Case("uber duration / Trick", _tricks.UberDuration, t.UberDuration / want.Trick);

            var game = GameModeManager.Instance;
            if (game != null && game.ActiveRules == GameMode.Race && game.Mode != GameMode.Lan)
            {
                var ids = new HashSet<string>();
                foreach (var r in game.Rivals)
                    if (r != null && r.gameObject.activeSelf && r.Def != null && r.Def != me.Def) ids.Add(r.Def.Id);
                Case("distinct roster opponents", ids.Count, game.Rivals.Count);
            }
            return ok;
        }

        /// <summary>
        /// D5.7/D5.9/D5.11 on a throwaway save: Bronze opens the next track and tier, tier Gold pays board + challenger,
        /// the challenger races the next tier and becomes playable once beaten, and the v2 save round-trips (v1 dropped).
        /// </summary>
        bool ProgressionHolds()
        {
            var g = GameData.Instance;
            if (g == null || g.Tiers.Length < 2) { Debug.Log("[AUTOTEST] progress: no GameData  MISMATCH"); return false; }
            var s = new SaveData();
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] progress '{name}' {(hit ? "ok" : " MISMATCH")}");
            }
            bool Has(List<string> news, string prefix) { foreach (var n in news) if (n.StartsWith(prefix)) return true; return false; }
            var t1 = g.Tiers[0].Tracks;
            var t2 = g.Tiers[1].Tracks;
            RiderDef challenger = null, starter = null;
            foreach (var r in g.Riders) { if (r.ChallengerTier == 0 && challenger == null) challenger = r; if (r.IsStarter && starter == null) starter = r; }
            BoardDef reward = null;
            foreach (var b in g.Boards) if (b.RewardTier == 0) reward = b;

            Case("new save: track 1 open", Progression.TrackOpen(g, s, 0, 0));
            Case("new save: track 2 locked", !Progression.TrackOpen(g, s, 0, 1));
            Case("new save: tier 2 locked", !Progression.TierOpen(g, s, 1));
            Case("new save: challenger not playable", !Progression.RiderPlayable(g, s, challenger));
            var news = Progression.Record(g, s, t1[0].Id, Medal.Bronze, 1000, 70f, null);
            Case("bronze opens track 2", Progression.TrackOpen(g, s, 0, 1) && Has(news, "NEW TRACK"));
            Case("event pays attribute points", s.AttributePoints >= 1 && Has(news, "ATTRIBUTE POINTS"));
            Case("attribute point spends", Progression.SpendAttributePoint(s, 0) && s.SpentSpeed == 1 && s.AttributePoints >= 0);
            Case("track 3 still locked", !Progression.TrackOpen(g, s, 0, 2));
            Progression.Record(g, s, t1[1].Id, Medal.Gold, 1000, 70f, null);
            news = Progression.Record(g, s, t1[2].Id, Medal.Silver, 250000, 80f, null);
            Case("bronze x3 opens tier 2", Progression.TierOpen(g, s, 1) && Has(news, "TIER 2 OPEN"));
            Case("no gold yet: no reward board", !Progression.BoardOwned(g, s, reward));
            news = Progression.Record(g, s, t1[0].Id, Medal.Gold, 1000, 65f, null);
            Case("gold event pays outfit", s.UnlockedOutfits.Contains("neon") && Has(news, "OUTFIT UNLOCKED"));
            news = Progression.Record(g, s, t1[2].Id, Medal.Gold, 420000, 74f, null);
            Case("tier gold pays board", Progression.BoardOwned(g, s, reward) && Has(news, "BOARD UNLOCKED"));
            Case("tier gold brings challenger", Progression.ChallengerActive(g, s, challenger) && Has(news, "RIVAL CHALLENGER"));
            Case("challenger not yet playable", !Progression.RiderPlayable(g, s, challenger));
            Case("challenger races tier 2", Progression.Opponents(g, s, 1, starter, 5).Contains(challenger));
            Case("challenger not in tier 1", !Progression.Opponents(g, s, 0, starter, 5).Contains(challenger));
            Progression.Record(g, s, t2[0].Id, Medal.Bronze, 0, 70f, new string[0]);
            Case("finishing behind keeps them locked", !Progression.RiderPlayable(g, s, challenger));
            news = Progression.Record(g, s, t2[0].Id, Medal.Bronze, 0, 70f, new[] { challenger.Id });
            Case("finishing ahead unlocks them", Progression.RiderPlayable(g, s, challenger) && Has(news, "RIDER UNLOCKED"));
            Case("best medal kept", Progression.Best(s, t1[0].Id) == Medal.Gold && s.Record(t1[0].Id).Time < 66f);
            Case("circuit points from medals", Progression.CircuitPoints(g, s, 10) == 100);
            var back = SaveGame.FromJson(SaveGame.ToJson(s));
            Case("save round-trips", back != null && back.Version == SaveGame.Version
                 && Progression.Best(back, t1[2].Id) == Medal.Gold && back.BeatenChallengers.Contains(challenger.Id)
                 && back.AttributePoints == s.AttributePoints && back.SpentSpeed == 1);
            var v1 = SaveGame.FromJson("{\"Version\":1,\"Grudges\":[{\"Holder\":\"Player\",\"Target\":\"Kaito\",\"Value\":42}]}");
            Case("v1 save migrates", v1 != null && v1.Version == SaveGame.Version && v1.Grudges.Count == 1);
            var v2 = SaveGame.FromJson("{\"Version\":2,\"SelectedRider\":\"Mira\",\"Tracks\":[{\"Id\":\"t1-1\",\"Medal\":2}]}");
            Case("v2 save migrates", v2 != null && v2.Version == SaveGame.Version && v2.SelectedRider == "Mira" && v2.Tracks.Count == 1);
            Progression.Pending.Clear();
            return ok;
        }

        float MaxGrudge()
        {
            float max = 0f;
            foreach (var x in RivalSystem.All)
                foreach (var y in RivalSystem.All)
                    if (x != y) max = Mathf.Max(max, x.GrudgeAgainst(y));
            return max;
        }

        bool PointsRuleHolds()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            var cases = new (string name, int got, int want)[]
            {
                ("180", TrickSystem.TrickPoints(t, 180, 0, 0, 0, 0), 500),
                ("360", TrickSystem.TrickPoints(t, 360, 0, 0, 0, 0), 1200),
                ("540", TrickSystem.TrickPoints(t, 540, 0, 0, 0, 0), 2200),
                ("720", TrickSystem.TrickPoints(t, 720, 0, 0, 0, 0), 3500),
                ("900", TrickSystem.TrickPoints(t, 900, 0, 0, 0, 0), 5000),
                ("1080", TrickSystem.TrickPoints(t, 1080, 0, 0, 0, 0), 5000),
                ("backflip", TrickSystem.TrickPoints(t, 0, 360, 0, 0, 0), 1200),
                ("off-axis 360+flip", TrickSystem.TrickPoints(t, 360, 360, 0, 0, 0), 1800),
                ("grab 1s", TrickSystem.TrickPoints(t, 0, 0, 1f, 0f, 0), 800),
                ("tweaked grab 1s", TrickSystem.TrickPoints(t, 0, 0, 1f, 1f, 0), 1400),
                ("tier-1 uber", TrickSystem.TrickPoints(t, 0, 0, 0, 0, 1), 10000),
                ("ignite uber", TrickSystem.TrickPoints(t, 0, 0, 0, 0, 2), 25000),
                ("fresh x100", Mathf.RoundToInt(t.FreshnessFor(0) * 100), 100),
                ("2nd x60", Mathf.RoundToInt(t.FreshnessFor(1) * 100), 60),
                ("3rd x30", Mathf.RoundToInt(t.FreshnessFor(2) * 100), 30),
                ("4th+ x10", Mathf.RoundToInt(t.FreshnessFor(5) * 100), 10),
                ("grind 1s", Mathf.RoundToInt(t.GrindPointsPerSecond), 1000),
                ("drain/s", Mathf.RoundToInt(t.BoostDrainPerSecond * 100), 16),
                ("boost fresh 360", Mathf.RoundToInt(TrickSystem.TrickBoost(t, 1200, 1f) * 100), 17),
                ("boost stale 180", Mathf.RoundToInt(TrickSystem.TrickBoost(t, 50, 0.1f) * 100), 1),
                ("trick boost cap", Mathf.RoundToInt(t.BoostTrickMax * 100), 45),
                ("letter refill", Mathf.RoundToInt(t.LetterBoostRefill * 100), 35),
            };
            bool ok = true;
            foreach (var c in cases)
            {
                if (c.got != c.want) ok = false;
                Debug.Log($"[AUTOTEST] points '{c.name}' = {c.got} expected {c.want}{(c.got == c.want ? "" : "  MISMATCH")}");
            }
            return ok;
        }

        bool? _presentationRule, _courseRule;

        /// <summary>D9.12: every announcer category has original lines and at least one fired during the run.</summary>
        bool AnnouncerHolds()
        {
            bool ok = Announcer.RulesHold() && Announcer.LinesFired >= 1;
            Debug.Log($"[AUTOTEST] announcer lines={Announcer.LinesFired} last='{Announcer.LastLine}' ok={ok}");
            return ok;
        }

        /// <summary>D9.13: reactive music states and the mixer layer bus/clips exist.</summary>
        bool MusicHolds()
        {
            var mixer = AudioMix.Mixer;
            bool bus = mixer != null
                       && mixer.FindMatchingGroups("Master/" + AudioMix.MusicGroup + "/" + AudioMix.MusicLeadGroup).Length == 1
                       && mixer.GetFloat(AudioMix.MusicLeadParam, out _);
            bool clips = SfxSynth.MusicLeadLoop != null && SfxSynth.MusicPulseLoop != null;
            bool rules = MusicState.LayerLevel(1f, 20f, true) > MusicState.LayerLevel(0f, 0f, false)
                         && MusicState.Surge(0f) > 0.9f && MusicState.Surge(1f) == 0f
                         && MusicState.Ducks(RiderState.Air, 8f, false) && !MusicState.Ducks(RiderState.Grounded, 8f, true)
                         && MusicState.AirCutoff(true) < MusicState.AirCutoff(false);
            Debug.Log($"[AUTOTEST] musicstate bus={bus} clips={clips} rules={rules} director={MusicDirector.Instance != null}");
            return bus && clips && rules && MusicDirector.Instance != null;
        }

        /// <summary>D9.15: the run's best trick was recorded and the ghost replay started after the finish.</summary>
        bool ReplayHolds()
        {
            var r = ReplayDirector.Instance;
            bool ok = r != null && r.HasClip && r.Ghost != null && (r.PlayedBack || r.ReplayProgress > 0.02f);
            Debug.Log($"[AUTOTEST] replay director={r != null} clip={(r != null && r.HasClip)} ghost={(r != null && r.Ghost != null)} progress={(r != null ? r.ReplayProgress : 0f):0.00} ok={ok}");
            return ok;
        }

        /// <summary>D9.9: every track has two routes of different kinds, each rideable, with its fence/rail-chain prop.</summary>
        bool RoutesDataHolds()
        {
            var c = CourseInfo.Instance;
            var shape = c != null ? c.Shape : null;
            bool ok = shape != null && shape.Shortcuts != null && shape.Shortcuts.Length >= 2;
            if (!ok) { Debug.Log("[AUTOTEST] routes: fewer than two routes  MISMATCH"); return false; }
            var kinds = new HashSet<string>();
            foreach (var s in shape.Shortcuts)
            {
                string kind = string.IsNullOrEmpty(s.Kind) ? "Tunnel" : s.Kind;
                kinds.Add(kind);
                ok &= s.Z1 > s.Z0 && s.Merge > 0f && s.HalfWidth >= 3f;
                for (float z = s.Z0; z <= s.Z1; z += 5f)
                {
                    CourseShape.Lane(s, z, out float x, out float hw);
                    bool inside = Mathf.Abs(x) + hw <= c.HalfWidthAt(z) - 1f;
                    Vector3 from = c.ToWorld(new Vector3(x, 3f, z));
                    var ground = Physics.Raycast(from, -c.UpAt(z), out var hit, 7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Vector3 head = c.ToWorld(new Vector3(x, 1.2f, z));
                    bool passable = true;
                    Collider blocker = null;
                    foreach (var col in Physics.OverlapSphere(head, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (col.GetComponentInParent<BreakableFence>() == null) { passable = false; blocker = col; break; }
                    if (!inside || !ground || !passable)
                        Debug.Log($"[AUTOTEST] routes: {s.Name} z={z:0} inside={inside} ground={ground}{(ground ? "" : " no-hit")} passable={passable}" +
                                  (blocker != null ? $" blocker='{blocker.name}'" : ""));
                    ok &= inside && ground && passable;
                }
                if (kind == "Fence")
                {
                    bool found = false;
                    foreach (var fence in BreakableFence.All)
                    {
                        if (fence == null) continue;
                        Vector3 fl = c.ToLocal(fence.transform.position);
                        Debug.Log($"[AUTOTEST] routes: fence '{fence.name}' local=({fl.x:0.0},{fl.z:0.0}) want z={s.Z0:0} x={s.X:0}");
                        if (Mathf.Abs(fl.z - s.Z0) < s.Merge + 12f && Mathf.Abs(fl.x - s.X) < s.HalfWidth + 4f) found = true;
                    }
                    Debug.Log($"[AUTOTEST] routes: fences registered={BreakableFence.All.Count}");
                    ok &= found;
                    if (!found) Debug.Log($"[AUTOTEST] routes: {s.Name} has no breakable fence  MISMATCH");
                }
                else if (kind == "RailChain")
                {
                    int rails = 0;
                    foreach (var rail in Rail.All)
                    {
                        Vector3 m = c.ToLocal((rail.A + rail.B) * 0.5f);
                        if (m.z > s.Z0 - 8f && m.z < s.Z1 + 8f) rails++;
                    }
                    ok &= rails >= 1;
                    if (rails < 1) Debug.Log($"[AUTOTEST] routes: {s.Name} has no rail  MISMATCH");
                }
            }
            ok &= kinds.Count >= 2;
            Debug.Log($"[AUTOTEST] routes data routes={shape.Shortcuts.Length} kinds={string.Join("/", kinds)} ok={ok}");
            return ok;
        }

        /// <summary>D9.9: put the bot on each route in turn and let it ride through the merge.</summary>
        void StageRoutes(float t)
        {
            var game = GameModeManager.Instance;
            var c = CourseInfo.Instance;
            var shape = c != null ? c.Shape : null;
            if (game == null || c == null || shape == null || shape.Shortcuts == null || t < 8f || game.State != RunState.Running) return;
            // Do not teleport across checkpoints before the gate check has all of them; the route check is about the
            // alternate line, not about skipping the race rules.
            if (game.GateCount > 0 && game.PlayerGatesPassed < game.GateCount) return;
            if (!_routeStaged)
            {
                if (_routeIndex >= shape.Shortcuts.Length) { AutopilotInputSource.ForcedRoute = -1; return; }
                var s = shape.Shortcuts[_routeIndex];
                float z = s.Z0 - Mathf.Max(1f, s.Merge) + 2f;
                CourseShape.Lane(s, z, out float x, out _);
                _board.Teleport(c.ToWorld(new Vector3(x, 1f, z)), c.DownhillAt(z), 24f);
                AutopilotInputSource.ForcedRoute = _routeIndex;
                _routeTargetZ = s.Z1 + s.Merge;
                _routeStaged = true;
                Debug.Log($"[AUTOTEST] route {_routeIndex + 1}/{shape.Shortcuts.Length} '{s.Name}' staged at z={z:0}");
            }
            else if (c.ToLocal(_board.transform.position).z >= _routeTargetZ)
            {
                Debug.Log($"[AUTOTEST] route {_routeIndex + 1} taken");
                _routesTaken++;
                _routeIndex++;
                _routeStaged = false;
            }
        }

        /// <summary>D9.5: a held tweak feeds points and boost, and freshness cuts the feed down.</summary>
        bool TweakFeedHolds()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            var fresh = TrickSystem.TweakFeedFor(t, 1f, 1f);
            var stale = TrickSystem.TweakFeedFor(t, 0.1f, 1f);
            bool ok = fresh.points > stale.points && fresh.boost > stale.boost
                      && fresh.points >= Mathf.RoundToInt(t.TweakFeedPointsPerSecond * 0.99f);
            Debug.Log($"[AUTOTEST] tweak fresh={fresh.points}pts/{fresh.boost * 100f:0.0} boost stale={stale.points}pts/{stale.boost * 100f:0.0} feedSeen={_tweakFeedSeen} ok={ok}");
            return ok;
        }

        /// <summary>D9.7: every roster rider has 3–4 unique Tier-1 ubers and every name has a board-off pose.</summary>
        bool UberSetHolds()
        {
            var g = GameData.Instance;
            bool ok = g != null && g.Riders.Length >= 6;
            if (g == null) return false;
            foreach (var r in g.Riders)
            {
                if (r == null || r.UberNames == null) { ok = false; continue; }
                var seen = new HashSet<string>();
                bool own = r.UberNames.Length is >= 3 and <= 4;
                foreach (var n in r.UberNames)
                {
                    if (string.IsNullOrEmpty(n) || !seen.Add(n)) own = false;
                    if (!RiderPoses.TryUber(n, 0.45f, false, out var pose, out _)) own = false;
                    else if (pose.FootLift < 0.05f) own = false; // board-off / impossible: feet leave the bindings
                }
                ok &= own;
                if (!own) Debug.Log($"[AUTOTEST] uberset '{r.Id}' MISMATCH ({r.UberNames.Length} names)");
            }
            Debug.Log($"[AUTOTEST] uberset roster={g.Riders.Length} ok={ok}");
            return ok;
        }

        /// <summary>D9.8: landing the whole uber set starts a timed, unlimited-boost super state with a screen treatment.</summary>
        bool SuperStateHolds()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            bool staged = _tricks.TestLandFullUberSet();
            bool on = _boost.SuperActive && _boost.SuperTimer > 0f && _boost.Meter >= 0.999f && _boost.IsUberState;
            bool treatment = HUDController.SuperTreatmentSeen || _superSeen;
            bool ok = t.SuperStateDuration > 0f && staged && on && treatment;
            Debug.Log($"[AUTOTEST] superstate staged={staged} active={_boost.SuperActive} timer={_boost.SuperTimer:0.0} treatment={treatment} ok={ok}");
            _boost.EndSuper();
            return ok;
        }

        /// <summary>D9.4 speed feel: effects follow speed/boost/air, and reduced motion or a zero shake setting turns them off.</summary>
        bool SpeedFxHolds()
        {
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] speedfx '{name}' {(hit ? "ok" : " MISMATCH")}");
            }
            Case("lines at speed on boost", SpeedFx.LineIntensity(120f, true, false) > 0.5f);
            Case("no lines when slow", SpeedFx.LineIntensity(20f, false, false) < 0.01f);
            Case("reduced motion kills lines", SpeedFx.LineIntensity(160f, true, true) == 0f);
            Case("pull-back in big air", SpeedFx.Pullback01(20f, 2f, false) > 0.5f);
            Case("no pull-back low", SpeedFx.Pullback01(2f, 0.2f, false) == 0f);
            Case("reduced motion kills pull-back", SpeedFx.Pullback01(20f, 2f, true) == 0f);
            Case("boost shake on", SpeedFx.BoostShake(true, 1f, 100, false) > 0.1f);
            Case("shake setting zero kills it", SpeedFx.BoostShake(true, 1f, 0, false) == 0f);
            Case("reduced motion kills shake", SpeedFx.BoostShake(true, 1f, 100, true) == 0f);
            Case("fov kick on boost", SpeedFx.FovKick(true, 1f, false, 7f) > 1f);
            Case("reduced motion kills fov kick", SpeedFx.FovKick(true, 1f, true, 7f) == 0f);
            Case("observed speed lines", _speedFxSeen);
            Case("observed big-air pull-back", _maxPullback > 0.05f);
            return ok;
        }

        /// <summary>D9.3 perfect landing: the tight window accepts a textbook touchdown and rejects near-misses.</summary>
        bool PerfectLandingRulesHold()
        {
            var t = RiderTuning.OrDefault(_board.Tuning);
            bool ok = true;
            void Case(string name, bool got, bool want)
            {
                ok &= got == want;
                Debug.Log($"[AUTOTEST] perfectland '{name}' {got} expected {want}{(got == want ? "" : "  MISMATCH")}");
            }
            Case("textbook", BoardController.IsPerfectLanding(true, 0f, 0f, 1.2f, t), true);
            Case("clean but loose tilt", BoardController.IsPerfectLanding(true, t.PerfectLandingTilt + 1f, 0f, 1.2f, t), false);
            Case("clean but crooked", BoardController.IsPerfectLanding(true, 0f, t.PerfectLandingYaw + 1f, 1.2f, t), false);
            Case("not enough air", BoardController.IsPerfectLanding(true, 0f, 0f, t.PerfectLandingMinAir - 0.01f, t), false);
            Case("not clean", BoardController.IsPerfectLanding(false, 0f, 0f, 1.2f, t), false);
            return ok;
        }

        /// <summary>
        /// Phase 7 curved courses (D7.9-D7.11): the course has a shape inside the pitch and width limits, course-local
        /// coordinates round-trip, progress grows along the centreline, and gates and kickers sit where the rules put them.
        /// The bot finishing the run (lap, gates) covers rideability.
        /// </summary>
        bool CourseHolds()
        {
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] course '{name}'{(hit ? "" : "  MISMATCH")}");
            }
            var c = CourseInfo.Instance;
            var shape = c != null ? c.Shape : null;
            Case("course has a shape", shape != null);
            if (shape == null) return false;

            float minPitch = 90f, maxPitch = 0f, minHw = 999f, maxHw = 0f, worst = 0f;
            bool monotone = true;
            float prev = float.MinValue;
            for (float z = 0f; z <= c.Length; z += 7f)
            {
                var n = shape.ValuesAt(z);
                minPitch = Mathf.Min(minPitch, n.Pitch); maxPitch = Mathf.Max(maxPitch, n.Pitch);
                minHw = Mathf.Min(minHw, n.HalfWidth); maxHw = Mathf.Max(maxHw, n.HalfWidth);
                float hw = c.HalfWidthAt(z);
                foreach (float x in new[] { -0.8f * hw, 0f, 0.8f * hw })
                foreach (float y in new[] { 0f, 3f })
                {
                    var p = new Vector3(x, y, z);
                    worst = Mathf.Max(worst, (c.ToLocal(c.ToWorld(p)) - p).magnitude);
                }
                float prog = c.Progress(c.ToWorld(new Vector3(0f, 0f, z)));
                monotone &= prog > prev;
                prev = prog;
            }
            Case($"pitch within 8-24 deg (got {minPitch:0}-{maxPitch:0})", minPitch >= 8f - 1e-3f && maxPitch <= 24f + 1e-3f);
            Case($"width within 35-80 m (got {minHw * 2f:0}-{maxHw * 2f:0})", minHw >= 17.5f - 1e-3f && maxHw <= 40f + 1e-3f);
            Case($"local round trip (worst {worst:0.000} m)", worst < 0.05f);
            Case("progress grows along the centreline", monotone);
            Case($"has bends (max curvature {shape.MaxCurvature():0.00} deg/m)", shape.MaxCurvature() > 0.1f);

            var layout = CourseContent.Instance != null ? CourseContent.Instance.Layout : null;
            bool gatesInside = true;
            if (layout != null)
                foreach (var g in layout.Gates) gatesInside &= Mathf.Abs(g.X) <= c.HalfWidthAt(g.Z) - 6f;
            Case("checkpoint centres inside the run", gatesInside);
            bool lipsInZones = true;
            foreach (float lip in c.KickerLipsZ) lipsInZones &= shape.InFeatureZone(lip - 1f, lip + 1f);
            Case("kicker lips in feature zones", lipsInZones);

            // D7.5 shortcuts: lanes inside the run, on solid ground, clear of gates, and gated by AI skill.
            var shortcuts = shape.Shortcuts;
            bool shortcutData = true, shortcutInside = true, shortcutGround = true, shortcutClear = true;
            bool shortcutPassable = true;
            if (shortcuts != null)
                foreach (var s in shortcuts)
                {
                    shortcutData &= s.Z1 > s.Z0 && s.Merge > 0f && s.HalfWidth >= 3f && s.AiSkill > 0f;
                    // Showoff parks do not run checkpoints; their unused generated gate data may overlap a route.
                    var sceneDef = GameData.Instance != null
                        ? GameData.Instance.TrackForScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) : null;
                    bool showoff = sceneDef != null && sceneDef.Rules == GameMode.Showoff;
                    if (!showoff && layout != null)
                        foreach (var g in layout.Gates)
                        {
                            if (g.Z <= s.Z0 - s.Merge || g.Z >= s.Z1 + s.Merge) continue;
                            // A gate line crossing the route is fine when the route lane still fits inside the 40 m
                            // gate span, which is what the rider actually has to pass.
                            // The rider steers the lane centre through the gate; the lane edge may overhang the gate
                            // line without preventing the pass.
                            bool laneInsideGate = CourseShape.Lane(s, g.Z, out float gx, out float ghw)
                                                  && Mathf.Abs(gx - g.X) <= g.Width * 0.5f;
                            shortcutClear &= laneInsideGate;
                            if (!laneInsideGate)
                                Debug.Log($"[AUTOTEST] course: {s.Name} crosses gate z={g.Z} outside its span " +
                                          $"(lane x={gx:0.0} hw={ghw:0.0}, gate x={g.X:0.0} half={g.Width * 0.5f:0.0})");
                        }
                    bool highTakes = shape.TryShortcutLane((s.Z0 + s.Z1) * 0.5f, 1f, out _, out _);
                    bool lowIgnores = !shape.TryShortcutLane((s.Z0 + s.Z1) * 0.5f, 0f, out _, out _);
                    shortcutData &= highTakes && lowIgnores;
                    for (float z = s.Z0; z <= s.Z1; z += 2f)
                    {
                        CourseShape.Lane(s, z, out float x, out float hw);
                        shortcutInside &= Mathf.Abs(x) + hw <= c.HalfWidthAt(z) - 1f;
                        Vector3 from = c.ToWorld(new Vector3(x, 3f, z));
                        shortcutGround &= Physics.Raycast(from, -c.UpAt(z), 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        Vector3 head = c.ToWorld(new Vector3(x, 1.2f, z));
                        // A fence route is meant to be blocked by its breakable fence, and a rail-chain route is
                        // meant to run through rails; neither counts as an impassable lane.
                        bool clear = true;
                        foreach (var col in Physics.OverlapSphere(head, 0.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            if (col.GetComponentInParent<BreakableFence>() == null && col.GetComponentInParent<Rail>() == null)
                            { clear = false; break; }
                        shortcutPassable &= clear;
                    }
                }
            Case("shortcut data and AI skill gate", shortcutData);
            Case("shortcut lanes inside the run", shortcutInside);
            Case("shortcut lanes have ground", shortcutGround);
            Case("shortcut lanes clear of checkpoints", shortcutClear);
            Case("shortcut lanes are passable", shortcutPassable);

            // The run must be closed: solid ground to the last metre of slab, and an end wall right behind it.
            var ground = c.GetComponent<CourseGround>();
            Case("course has generated ground", ground != null);
            if (ground == null) return false;
            // D7.18: cave ranges must sit inside the run and their visual shells must have been generated.
            bool caveData = true, caveBuilt = true;
            if (ground.Caves != null)
                for (int i = 0; i < ground.Caves.Length; i++)
                {
                    var cave = ground.Caves[i];
                    caveData &= cave.Z1 > cave.Z0 && cave.Height > 2f && cave.Z0 >= 0f && cave.Z1 <= c.Length;
                    caveBuilt &= ground.transform.Find($"Cave{i}_Shell") != null;
                }
            Case("cave ranges inside the run", caveData);
            Case("cave shells generated", caveBuilt);
            bool solid = true;
            for (float z = ground.SlabStart + 0.6f; z <= ground.SlabEnd - 0.6f; z += 3f)
                foreach (float x in new[] { -0.95f, 0f, 0.95f })
                {
                    Vector3 from = c.ToWorld(new Vector3(x * c.HalfWidthAt(z), 3f, z));
                    solid &= Physics.Raycast(from, -c.UpAt(z), 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                }
            Case("ground under the whole slab", solid);
            float end = ground.SlabEnd;
            bool closed = true;
            foreach (float y in new[] { 0.3f, 2f })
            foreach (float x in new[] { -0.9f, 0f, 0.9f })
            {
                Vector3 from = c.ToWorld(new Vector3(x * c.HalfWidthAt(end - 8f), y, end - 8f));
                bool hit = Physics.Raycast(from, c.DownhillAt(end - 8f), out var h, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!hit || h.collider.name != "EndWall") Debug.Log($"[AUTOTEST] end probe x={x} y={y}: {(hit ? h.collider.name + $" at {h.distance:0.0} m" : "nothing")}");
                closed &= hit;
            }
            Case("end of the run is closed (no gap past the finish)", closed);

            // D9.10: one scripted set piece per mountain, with its own camera trigger and a visible effect prop.
            var piece = FindAnyObjectByType<SetPieceDirector>();
            Case("course has a set piece", piece != null);
            if (piece != null)
            {
                Case($"set piece kind '{piece.Kind}'", piece.Kind is "ChasmJump" or "ChasingCollapse" or "RingJump");
                Case("set piece range inside the run", piece.Z1 > piece.Z0 && piece.Z0 >= 0f && piece.Z1 <= c.Length);
                Case("set piece effect prop", piece.Effect != null);
            }
            return ok;
        }

        /// <summary>
        /// Phase 6 (D6.2–D6.8): the mixer asset carries its groups and snapshots, the air-ducking rule, freshness
        /// badges, boost arc colours, race split gaps, radar placement and the code-drawn sprites.
        /// </summary>
        bool PresentationHolds()
        {
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] presentation '{name}'{(hit ? "" : "  MISMATCH")}");
            }
            var mixer = AudioMix.Mixer;
            Case("mixer loads", mixer != null);
            Case("mixer groups", AudioMix.Music != null && AudioMix.Sfx != null && AudioMix.Wind != null && AudioMix.Foley != null);
            Case("mixer snapshots", mixer != null && mixer.FindSnapshot(AudioMix.GroundSnapshot) != null && mixer.FindSnapshot(AudioMix.AirSnapshot) != null);
            Case("mixer exposes volumes", mixer != null && mixer.GetFloat(AudioMix.MasterParam, out _) && mixer.GetFloat(AudioMix.MusicParam, out _));

            Case("duck: air above 6 m", GameAudio.ShouldDuck(RiderState.Air, 6.5f, 6f, false));
            Case("duck: no duck at 5 m", !GameAudio.ShouldDuck(RiderState.Air, 5f, 6f, false));
            Case("duck: holds while falling below 6 m", GameAudio.ShouldDuck(RiderState.Air, 1f, 6f, true));
            Case("duck: releases on landing", !GameAudio.ShouldDuck(RiderState.Grounded, 0f, 6f, true));
            Case("duck: releases on grind", !GameAudio.ShouldDuck(RiderState.Grinding, 0f, 6f, true));

            Case("race music during a run", GameAudio.WantsRaceMusic(true, false, true, true));
            Case("race music stops at the finish", !GameAudio.WantsRaceMusic(true, true, true, true));
            Case("music off silences a run", !GameAudio.WantsRaceMusic(true, false, false, true));

            var t = RiderTuning.OrDefault(_board.Tuning);
            Case("badge FRESH! on first use", HUDController.FreshnessBadge(t.FreshnessFor(0)) == "FRESH!");
            Case("badge none at 60%", HUDController.FreshnessBadge(t.FreshnessFor(1)) == "");
            Case("badge STALE at 30%", HUDController.FreshnessBadge(t.FreshnessFor(2)) == "STALE");
            Case("badge STALE at floor", HUDController.FreshnessBadge(t.FreshnessFor(9)) == "STALE");

            var ticker = new List<string> { "one", "two", "three", "four" };
            HUDController.TrimTickerLines(ticker);
            Case("ticker keeps the last two tricks", ticker.Count == 2 && ticker[0] == "three" && ticker[1] == "four");
            Case("ticker shows at most two tricks",
                 HUDController.TickerHistoryShown(4, false) == 2 && HUDController.TickerHistoryShown(4, true) == 1
                 && HUDController.TickerHistoryShown(0, true) == 0);

            Case("boost cyan", HUDController.BoostColor(false, false) == HUDController.BoostCyan);
            Case("boost gold when supercharged", HUDController.BoostColor(false, true) == HUDController.BoostGold);
            Case("boost plasma in IGNITE", HUDController.BoostColor(true, true) == HUDController.BoostPlasma);

            var (ahead, behind) = HUDController.SplitGaps(100f, 20f, new[] { 140f, 160f, 90f, 50f });
            Case($"split ahead 40 m @20 m/s = 2.0 s (got {ahead:0.00})", Mathf.Abs(ahead - 2f) < 1e-4f);
            Case($"split behind 10 m @20 m/s = 0.5 s (got {behind:0.00})", Mathf.Abs(behind - 0.5f) < 1e-4f);
            var (lead, _) = HUDController.SplitGaps(100f, 0f, new[] { 50f });
            Case("split leader has nobody ahead", float.IsNaN(lead));
            var (_, slow) = HUDController.SplitGaps(100f, 0f, new[] { 90f });
            Case("split speed floored at 5 m/s", Mathf.Abs(slow - 2f) < 1e-4f);

            Case("radar start above finish", HUDController.RadarY(0f) > HUDController.RadarY(0.5f) && HUDController.RadarY(0.5f) > HUDController.RadarY(1f));
            Case("radar clamps", HUDController.RadarY(-1f) == HUDController.RadarY(0f) && HUDController.RadarY(2f) == HUDController.RadarY(1f));
            Case("ordinals", HUDController.Ordinal(1) == "1st" && HUDController.Ordinal(2) == "2nd" && HUDController.Ordinal(3) == "3rd"
                             && HUDController.Ordinal(6) == "6th" && HUDController.Ordinal(11) == "11th" && HUDController.Ordinal(22) == "22nd");
            Case("sprites", HudSprites.Skull != null && HudSprites.Flame != null && HudSprites.Dot != null && HudSprites.HalfRing(0.15f) != null);
            Case("fire materials", FireMaterials.Ready);
            Case("surface sounds", SfxSynth.PowderLoop != null && SfxSynth.IceLoop != null && SfxSynth.PowderLand != null
                                   && SfxSynth.IceLand != null && SfxSynth.GrabRustle != null);
            Case("finish and boost sounds", SfxSynth.CrowdCheer != null && SfxSynth.BoostStart != null
                                            && SfxSynth.BoostEmpty != null);
            return ok;
        }

        /// <summary>
        /// Phase 8 settings: display, per-group mixer levels, camera FOV/shake, accessibility palettes, subtitles and
        /// persistence. PlayerPrefs values are restored after the probe.
        /// </summary>
        bool SettingsRulesHold()
        {
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] settings '{name}' {(hit ? "ok" : " MISMATCH")}");
            }
            int oldFs = PlayerPrefs.GetInt("settings.fullscreen", 0);
            int oldRes = PlayerPrefs.GetInt("settings.resolution", 2);
            float oldFov = PlayerPrefs.GetFloat("settings.camera.fov", 65f);
            int oldShake = PlayerPrefs.GetInt("settings.camera.shake", 100);
            int oldRm = PlayerPrefs.GetInt("settings.a11y.reducedMotion", 0);
            int oldCb = PlayerPrefs.GetInt("settings.a11y.colorblind", 0);
            int oldSub = PlayerPrefs.GetInt("settings.a11y.subtitles", 1);
            int oldSfx = PlayerPrefs.GetInt("settings.mix.sfx", 10);

            Case("resolution table", GameSettings.Resolutions.Length >= 3);
            GameSettings.SetResolution(GameSettings.Resolutions.Length - 1);
            Case("resolution persists", GameSettings.ResolutionIndex == GameSettings.Resolutions.Length - 1);
            GameSettings.SetFullscreen(true);
            Case("fullscreen persists", GameSettings.Fullscreen);
            GameSettings.SetCameraFov(72f);
            GameSettings.SetCameraShake(40);
            Case("camera fov persists", Mathf.Abs(GameSettings.CameraFov - 72f) < 1e-3f);
            Case("camera shake persists", GameSettings.CameraShake == 40);
            GameSettings.SetReducedMotion(true);
            Case("reduced motion persists", GameSettings.ReducedMotion);
            GameSettings.SetSubtitles(false);
            Case("subtitles off hides callouts", !HUDController.SubtitlesVisible);
            GameSettings.SetColorblind(true);
            Case("colorblind boost palette", HUDController.BoostColor(false, false) == GameSettings.BoostColor(false, false)
                                            && HUDController.BoostColor(false, false) != HUDController.BoostCyan);
            Case("colorblind freshness palette", GameSettings.FreshColor != new Color(0.37f, 0.88f, 1f));
            GameSettings.SetColorblind(false);
            Case("standard boost palette", HUDController.BoostColor(false, false) == HUDController.BoostCyan);

            GameSettings.SetMixVolume(GameSettings.MixGroup.Sfx, 3);
            Case("mixer group persists", GameSettings.MixVolume(GameSettings.MixGroup.Sfx) == 3);
            var mixer = AudioMix.Mixer;
            bool exposed = mixer != null && mixer.GetFloat(AudioMix.MasterParam, out _)
                           && mixer.GetFloat(AudioMix.MusicParam, out _) && mixer.GetFloat(AudioMix.SfxParam, out _)
                           && mixer.GetFloat(AudioMix.WindParam, out _) && mixer.GetFloat(AudioMix.FoleyParam, out _);
            Case("mixer exposes per-group volumes", exposed);
            if (mixer != null && mixer.GetFloat(AudioMix.SfxParam, out float sfxDb))
                Case($"sfx gain follows the slider ({sfxDb:0.0} dB)", sfxDb < -8f && sfxDb > -14f);

            PlayerPrefs.SetInt("settings.fullscreen", oldFs);
            PlayerPrefs.SetInt("settings.resolution", oldRes);
            PlayerPrefs.SetFloat("settings.camera.fov", oldFov);
            PlayerPrefs.SetInt("settings.camera.shake", oldShake);
            PlayerPrefs.SetInt("settings.a11y.reducedMotion", oldRm);
            PlayerPrefs.SetInt("settings.a11y.colorblind", oldCb);
            PlayerPrefs.SetInt("settings.a11y.subtitles", oldSub);
            PlayerPrefs.SetInt("settings.mix.sfx", oldSfx);
            PlayerPrefs.Save();
            GameSettings.ApplyAudio();
            return ok;
        }

        /// <summary>
        /// Phase 8 remap: a binding changed in the table reaches the live InputActions and a synthetic press of the new
        /// key drives the board (jump is charging from the remapped key). The board's input source is restored after.
        /// </summary>
        bool RemapRulesHold()
        {
            if (_remapRule.HasValue) return _remapRule.Value;
            var src = Player.GetComponent<PlayerInputSource>();
            if (src == null) { _remapRule = false; return false; }
            if (_remapPhase == 0)
            {
                _remapOldKey = InputBindings.Key(GameAction.Jump);
                _remapOldPad = InputBindings.Pad(GameAction.Boost);
                InputBindings.SetKey(GameAction.Jump, "<Keyboard>/f");
                InputBindings.SetPad(GameAction.Boost, "<Gamepad>/rightShoulder");
                _remapMapOk = InputBindings.MatchesKey(GameAction.Jump, UnityEngine.InputSystem.Key.F)
                              && !InputBindings.MatchesKey(GameAction.Jump, UnityEngine.InputSystem.Key.Space)
                              && InputBindings.Pad(GameAction.Boost).EndsWith("rightShoulder");
                src.ReloadBindings();
                _remapBoardPrev = _board.InputSource;
                _remapBoostPrev = _boost.InputSource;
                _board.InputSource = src;
                _boost.InputSource = src;
                src.TestPress(UnityEngine.InputSystem.Key.F, true);
                _remapAt = Time.time;
                _remapPhase = 1;
                Debug.Log($"[AUTOTEST] remap staged jump=F mapOk={_remapMapOk}");
                return false;
            }
            if (_remapPhase == 1)
            {
                if (Time.time - _remapAt < 0.35f) return false;
                _remapDriven = _board.CurrentInput.JumpHeld
                               && (_board.ChargeTime > 0.01f || _board.State == RiderState.Air || _board.Speed > 1f);
                src.TestPress(UnityEngine.InputSystem.Key.F, false);
                _board.InputSource = _remapBoardPrev;
                _boost.InputSource = _remapBoostPrev;
                InputBindings.SetKey(GameAction.Jump, _remapOldKey);
                InputBindings.SetPad(GameAction.Boost, _remapOldPad);
                src.ReloadBindings();
                _remapRule = _remapMapOk && _remapDriven;
                _remapPhase = 2;
                Debug.Log($"[AUTOTEST] remap driven={_remapDriven} result={_remapRule.Value}");
                return _remapRule.Value;
            }
            return _remapRule ?? false;
        }

        /// <summary>Phase 8 fixtures: a v1 grudge-only save migrates into the current version, v2 round-trips, unknown versions drop.</summary>
        bool MigrationRulesHold()
        {
            bool ok = true;
            void Case(string name, bool hit)
            {
                ok &= hit;
                Debug.Log($"[AUTOTEST] migration '{name}' {(hit ? "ok" : " MISMATCH")}");
            }
            const string v1 = "{\"Version\":1,\"Grudges\":[{\"Holder\":\"Player\",\"Target\":\"Kaito\",\"Value\":42.5},"
                              + "{\"Holder\":\"Kaito\",\"Target\":\"Player\",\"Value\":15}]}";
            var a = SaveGame.FromJson(v1);
            Case("v1 loads", a != null);
            if (a != null)
            {
                Case("v1 version upgraded", a.Version == SaveGame.Version);
                Case("v1 grudges kept", a.Grudges.Count == 2 && Mathf.Abs(a.Grudges[0].Value - 42.5f) < 1e-3f);
                Case("v1 new fields defaulted", a.Tracks.Count == 0 && a.SelectedOutfit == "");
            }
            const string v2 = "{\"Version\":2,\"SelectedRider\":\"Mira\",\"SelectedBoard\":\"rocket\",\"SelectedOutfit\":\"neon\","
                              + "\"BeatenChallengers\":[\"Blaze\"],\"Tracks\":[{\"Id\":\"t1-1\",\"Medal\":2,\"Score\":1234,\"Time\":61.5}]}";
            var b = SaveGame.FromJson(v2);
            Case("v2 migrates", b != null && b.Version == SaveGame.Version && b.SelectedRider == "Mira" && b.SelectedBoard == "rocket");
            Case("v2 records load", b != null && b.Tracks.Count == 1 && b.Record("t1-1").Score == 1234);
            Case("v2 challengers load", b != null && b.BeatenChallengers.Contains("Blaze"));
            Case("v2 career fields default", b != null && b.AttributePoints == 0 && b.UnlockedOutfits.Count == 0);
            const string v3 = "{\"Version\":3,\"AttributePoints\":4,\"SpentSpeed\":1,\"UnlockedOutfits\":[\"neon\"]}";
            var c = SaveGame.FromJson(v3);
            Case("v3 loads", c != null && c.Version == 3 && c.AttributePoints == 4 && c.SpentSpeed == 1);
            Case("v4 is rejected", SaveGame.FromJson("{\"Version\":4}") == null);
            Case("garbage is rejected", SaveGame.FromJson("not json") == null);
            _migrationRule = ok;
            return ok;
        }

        /// <summary>
        /// Phase 8 headless perf: frame rate and managed heap growth over a five-second window after the run settles.
        /// Real-hardware profiling still belongs to Metal System Trace (HUMAN_TODO).
        /// </summary>
        bool PerfHolds()
        {
            if (_perfRule.HasValue) return _perfRule.Value;
            float t = Time.timeSinceLevelLoad;
            if (_perfPhase == 0)
            {
                if (t < 20f) return false;
                System.GC.Collect();
                _perfStart = System.GC.GetTotalMemory(true);
                _perfAt = t;
                _perfFrames = 0;
                _perfPhase = 1;
                Debug.Log($"[AUTOTEST] perf window started heap={_perfStart / 1024} KB");
                return false;
            }
            _perfFrames++;
            if (t - _perfAt < 5f) return false;
            long heap = System.GC.GetTotalMemory(false);
            float seconds = t - _perfAt;
            float fps = _perfFrames / seconds;
            long growth = heap - _perfStart;
            bool ok = fps > 25f && growth < 16L * 1024 * 1024;
            Debug.Log($"[AUTOTEST] perf frames={_perfFrames} fps={fps:0.0} heapGrowth={growth / 1024} KB ok={ok}");
            _perfRule = ok;
            _perfPhase = 2;
            return ok;
        }

        bool Passed(string check)
        {
            switch (check)
            {
                case "lap": return GameModeManager.Instance != null && GameModeManager.Instance.State == RunState.Finished;
                case "trick": return _tricksLanded > 0;
                case "combo": return _combosBanked > 0;
                case "ignite": return _ignite;
                case "surfaces":
                    return _surfaces.Contains(SurfaceType.PackedSnow) && _surfaces.Contains(SurfaceType.Powder)
                           && _surfaces.Contains(SurfaceType.Ice) && _surfaces.Contains(SurfaceType.Rail);
                case "landing": return _landingRule ??= LandingRuleHolds();
                case "points": return _pointsRule ??= PointsRuleHolds();
                case "rivalry": return (_grudgeRule ??= GrudgeRulesHold()) && _shoveHeightOk && RivalryHolds();
                case "press": return _manualSeen && _tweakSeen;
                case "lan": return LanHolds();
                case "gates": return GatesHold();
                case "chain": return _chainSeen;
                case "stats": return (_statRule ??= StatRulesHold()) && _uberNameSeen && _uberNameOk;
                case "progress": return _progressRule ??= ProgressionHolds();
                case "presentation": return _presentationRule ??= PresentationHolds();
                case "course": return _courseRule ??= CourseHolds();
                case "settings": return _settingsRule ??= SettingsRulesHold();
                case "remap": return RemapRulesHold();
                case "migration": return _migrationRule ??= MigrationRulesHold();
                case "perf": return PerfHolds();
                case "airtime":
                    return _bestLAir >= RiderTuning.OrDefault(_board.Tuning).KickerAirSeconds && _minAirRate < 0.95f;
                // The event itself only fires after the boost payout, so observing it is the payout proof.
                case "perfectland": return (_perfectRule ??= PerfectLandingRulesHold()) && _perfectSeen;
                case "speedfx": return _speedFxRule ??= SpeedFxHolds();
                case "tweak": return _tweakFeedSeen && TweakFeedHolds();
                case "groundchain": return _chainRule || _groundChainSeen;
                case "uberset": return _uberSetRule ??= UberSetHolds();
                case "superstate": return _superRule ??= SuperStateHolds();
                case "routes": return (_routesRule ??= RoutesDataHolds()) && _routesTaken >= (CourseInfo.Instance?.Shape?.Shortcuts?.Length ?? 99);
                case "announcer": return _announcerRule ??= AnnouncerHolds();
                case "musicstate": return _musicRule ??= MusicHolds();
                case "replay": return _replayRule ??= ReplayHolds();
                case "showoff": return ShowoffHolds();
                case "freeride": return FreerideHolds();
                // Long-run endurance gate for scripts/soak.sh: the run must survive 55 s without a harness failure.
                case "soak": return Time.timeSinceLevelLoad >= 55f;
                case "letters": return _letters >= TrickSystem.IgniteWord.Length && _letterBonusOk;
                default: return false;
            }
        }
    }

    /// <summary>Bot input used by the smoke test.</summary>
    public class AutopilotInputSource : RiderInputSource
    {
        /// <summary>D9.9: -1 = normal routing, else the alternate route index the harness wants ridden.</summary>
        public static int ForcedRoute = -1;
        public static bool ForceTweak;
        TrickSystem _tricks;
        public BoardController Board;
        public BoostManager Boost;
        float _ollieTimer = 2f;
        float _spinDir = 1f;
        float _pressDir = 1f;
        bool _wasPressing;
        float _maxTtl, _maxH;
        Vector3 _apex, _takeoff;
        bool _wasAir;

        void Update()
        {
            var course = CourseInfo.Instance;
            var s = new RiderInputState();
            if (course == null || Board == null) { State = s; return; }
            Vector3 local = course.ToLocal(transform.position);

            switch (Board.State)
            {
                case RiderState.Grounded:
                {
                    // Aim for the rail lane when one is ahead, otherwise centre.
                    float targetX = 0f;
                    foreach (var rail in Rail.All)
                    {
                        Vector3 a = course.ToLocal(rail.A), b = course.ToLocal(rail.B);
                        if (local.z > a.z - 80f && local.z < b.z) targetX = a.x;
                    }
                    if (GameModeManager.Instance != null) targetX = GameModeManager.Instance.SteerIntoGate(Board.GetComponent<RivalSystem>(), local.z, targetX);
                    float look = local.z + Mathf.Clamp(Board.Speed * 0.5f, 4f, 25f);
                    Vector3 h = course.DirectionToLocal(Board.Heading, look);
                    float half = Mathf.Max(0f, course.HalfWidthAt(look) - 6f);
                    targetX = Mathf.Clamp(targetX, -half, half);
                    float yaw = Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg;
                    float desired = Mathf.Clamp((targetX - local.x) * 2.5f, -30f, 30f);
                    s.Move.x = Mathf.Clamp((desired - yaw) / 20f, -1f, 1f);
                    s.Move.y = 1f;

                    bool nearLip = false;
                    foreach (float lip in course.KickerLipsZ) if (lip - local.z > 0f && lip - local.z < 14f) nearLip = true;
                    // Stalled on a kicker face after a bail: push on instead of charging a jump forever.
                    if (Board.Velocity.magnitude < 8f) nearLip = false;
                    bool nearRail = false, railAhead = false, kickerAhead = false;
                    foreach (var rail in Rail.All)
                    {
                        Vector3 a = course.ToLocal(rail.A);
                        if (a.z - local.z > -2f && a.z - local.z < 6f) nearRail = true;
                        if (a.z - local.z > 0f && a.z - local.z < 30f) railAhead = true;
                    }
                    foreach (float lip in course.KickerLipsZ) if (lip - local.z > 0f && lip - local.z < 25f) kickerAhead = true;

                    _ollieTimer -= Time.deltaTime;
                    bool timedOllie = _ollieTimer < 0.7f && !railAhead && !kickerAhead;
                    if (nearLip || nearRail || timedOllie)
                    {
                        s.JumpHeld = true; s.Move.y = 0f;
                        s.TrickMove = new Vector2(-_spinDir, 0f); // the air flips the side, then spins it (D12.2)
                    }
                    if (_ollieTimer < 0f && !nearLip) _ollieTimer = 2.5f;
                    // Flatland manual for ~1 s between timed ollies, alternating nose and tail.
                    bool manual = _ollieTimer > 1.0f && _ollieTimer < 2.0f && !railAhead && !kickerAhead && !nearRail;
                    if (manual) s.Press = _pressDir;
                    else if (_wasPressing) _pressDir = -_pressDir;
                    _wasPressing = manual;
                    s.BoostHeld = Boost != null && Boost.IgniteActive;
                    break;
                }
                case RiderState.Air:
                    if (!_wasAir) { _spinDir = -_spinDir; _maxTtl = 0f; _maxH = 0f; _apex = _takeoff = course.ToLocal(transform.position); }
                    Vector3 lp = course.ToLocal(transform.position);
                    if (lp.y > _apex.y) _apex = lp; // course-frame apex: where a ring would have to sit
                    _maxTtl = Mathf.Max(_maxTtl, TimeToLand());
                    _maxH = Mathf.Max(_maxH, Board.HeightAboveGround);
                    // Only commit to an uber when the predicted time to touchdown covers the animation.
                    // Chains ubers (D4.7), but presses only between them, when one more still fits before landing.
                    if (_tricks == null) _tricks = Board.GetComponent<TrickSystem>();
                    bool between = _tricks == null || !_tricks.IsUbering;
                    // TimeToLand runs long on the big kickers (the slope falls away), so chained ubers get extra margin.
                    float margin = _tricks != null && _tricks.UbersThisAir > 0 ? 0.5f : 0.15f;
                    bool uberState = Boost != null && Boost.IsUberState;
                    bool go = between && uberState && TimeToLand() > RiderTuning.OrDefault(Board.Tuning).UberDuration + margin;
                    if (go && _spinDir < 0f) s.UberPressed = true; // the other airs start it with Tweak (D10.1)
                    if (Mathf.Abs(Board.AirSpinStopYaw) < 355f && Board.AirTime > 0.1f && TimeToLand() > 0.45f) s.Move.x = _spinDir;
                    s.GrabHeld = Board.AirTime > 0.3f && TimeToLand() > 0.25f; // let go to land (D1.3)
                    // Every other air is tweaked. In Uber State a Tweak press starts an uber (D10.1), so only with air to spare.
                    s.TweakHeld = (go && _spinDir > 0f) || (s.GrabHeld && (ForceTweak || (_spinDir > 0f && !uberState)));
                    break;
            }
            if (_wasAir && Board.State != RiderState.Air)
                Debug.Log($"[AUTOTEST] air done maxTTL={_maxTtl:0.00} maxH={_maxH:0.0} takeoffZ={_takeoff.z:0} apex=({_apex.x:0.0},{_apex.y:0.0},{_apex.z:0}) uberReady={Boost != null && Boost.IsUberState} n={Board.GroundNormal}");
            _wasAir = Board.State == RiderState.Air;
            s.UberPressed |= State.UberPressed;
            State = s;
        }

        /// <summary>Predicted seconds until touchdown, measured against the slope (ground falls away downhill).</summary>
        float TimeToLand()
        {
            // Course slope, not the last ground normal (that is the kicker face right after takeoff).
            var ci = CourseInfo.Instance;
            Vector3 n = ci != null ? ci.UpAt(ci.Progress(transform.position)) : Vector3.up;
            float g = Board.AirGravityNow * n.y;    // gravity component into the slope
            float vn = Vector3.Dot(Board.Velocity, n);                  // speed away from the slope
            float h = Board.HeightAboveGround * n.y;                    // height along the slope normal
            return (vn + Mathf.Sqrt(Mathf.Max(0f, vn * vn + 2f * g * h))) / g;
        }
    }
}
