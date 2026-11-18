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
    /// </summary>
    public class AutoTestHarness : MonoBehaviour
    {
        public GameObject Player;

        float _quitAt = -1f;
        bool _cheatBoost;
        readonly List<(string path, float time)> _shots = new List<(string, float)>();
        TrickSystem _tricks;
        BoardController _board;
        BoostManager _boost;
        int _landings, _bails, _grinds, _letters;
        float _maxSpeed, _logTimer;
        bool _ignite;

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
                    case "-autoquit": _quitAt = float.Parse(next, CultureInfo.InvariantCulture); break;
                    case "-shot":
                        int at = next.LastIndexOf('@');
                        _shots.Add((next.Substring(0, at), float.Parse(next.Substring(at + 1), CultureInfo.InvariantCulture)));
                        break;
                }
            }

            if (!autopilot && _quitAt < 0f && _shots.Count == 0) { enabled = false; return; }
            GrudgeBook.Persist = false; // test runs never touch the player's saved grudges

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

            _board.OnLand += i => { if (i.Clean) _landings++; };
            _board.OnLand += i => Debug.Log($"[AUTOTEST] land clean={i.Clean} air={i.AirTime:0.00}s yaw={i.SpinDegrees:0} pitch={i.FlipDegrees:0} uber={_tricks.IsUbering}");
            _board.OnBail += () => _bails++;
            _board.OnGrindStart += _ => _grinds++;
            _tricks.OnIgniteLetter += i => { _letters = i + 1; Debug.Log($"[AUTOTEST] letter {TrickSystem.IgniteWord[i]} lit at t={Time.timeSinceLevelLoad:0.0}"); };
            _tricks.OnIgnite += () => { _ignite = true; Debug.Log($"[AUTOTEST] IGNITE MODE at t={Time.timeSinceLevelLoad:0.0}"); };
            _tricks.OnTrickLanded += (n, p) => Debug.Log($"[AUTOTEST] trick '{n}' +{p}");
            _tricks.OnUberStarted += n => Debug.Log($"[AUTOTEST] uber start '{n}' h={_board.HeightAboveGround:0.0}");
            Debug.Log($"[AUTOTEST] harness active autopilot={autopilot} cheatboost={_cheatBoost} quit={_quitAt}");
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
            if (_cheatBoost && !_boost.IgniteActive && !_tricks.IsUbering && _board.State != RiderState.Air) _boost.Add(1f);

            _logTimer -= Time.deltaTime;
            if (_logTimer <= 0f)
            {
                _logTimer = 2f;
                Debug.Log($"[AUTOTEST] t={t:0.0} state={_board.State} speed={_board.SpeedKmh:0}kmh boost={_boost.Meter:0.00} " +
                          $"score={_tricks.TotalScore} combo={_tricks.ComboScore}x{_tricks.Multiplier:0.0} letters={_tricks.LettersLit} " +
                          $"pos={LocalPos(_board.transform.position)} n.y={_board.GroundNormal.y:0.00} kin={_board.IsKinematic} hit='{_board.LastCollider}' " +
                          $"run={GameModeManager.Instance?.State}");
            }

            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                if (t < _shots[i].time) continue;
                ScreenCapture.CaptureScreenshot(_shots[i].path);
                Debug.Log($"[AUTOTEST] screenshot {_shots[i].path}");
                _shots.RemoveAt(i);
            }

            if (_quitAt > 0f && t >= _quitAt)
            {
                Debug.Log($"[AUTOTEST] SUMMARY landings={_landings} bails={_bails} grinds={_grinds} letters={_letters} ignite={_ignite} " +
                          $"maxSpeed={_maxSpeed:0}kmh score={_tricks.TotalScore} result='{GameModeManager.Instance?.ResultText?.Split('\n')[0]}'");
                _quitAt = -1f;
                Application.Quit();
            }
        }
    }

    /// <summary>Bot input used by the smoke test.</summary>
    public class AutopilotInputSource : RiderInputSource
    {
        public BoardController Board;
        public BoostManager Boost;
        float _ollieTimer = 2f;
        float _spinDir = 1f;
        float _maxTtl, _maxH;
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
                    Vector3 h = course.transform.InverseTransformDirection(Board.Heading);
                    float yaw = Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg;
                    float desired = Mathf.Clamp((targetX - local.x) * 2.5f, -30f, 30f);
                    s.Move.x = Mathf.Clamp((desired - yaw) / 20f, -1f, 1f);
                    s.Move.y = 1f;

                    bool nearLip = false;
                    foreach (float lip in course.KickerLipsZ) if (lip - local.z > 0f && lip - local.z < 14f) nearLip = true;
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
                    if (nearLip || nearRail || timedOllie) { s.JumpHeld = true; s.Move.y = 0f; }
                    if (_ollieTimer < 0f && !nearLip) _ollieTimer = 2.5f;
                    s.BoostHeld = Boost != null && Boost.IgniteActive;
                    break;
                }
                case RiderState.Air:
                    if (!_wasAir) { _spinDir = -_spinDir; _maxTtl = 0f; _maxH = 0f; }
                    _maxTtl = Mathf.Max(_maxTtl, TimeToLand());
                    _maxH = Mathf.Max(_maxH, Board.HeightAboveGround);
                    // Only commit to an uber when the predicted time to touchdown covers the animation.
                    if (Boost != null && Boost.IsUberState && TimeToLand() > 1.0f) s.UberPressed = true;
                    if (Mathf.Abs(Board.AirYaw) < 320f && Board.AirTime > 0.1f && TimeToLand() > 0.45f) s.Move.x = _spinDir;
                    s.GrabHeld = Board.AirTime > 0.3f;
                    break;
            }
            if (_wasAir && Board.State != RiderState.Air)
                Debug.Log($"[AUTOTEST] air done maxTTL={_maxTtl:0.00} maxH={_maxH:0.0} uberReady={Boost != null && Boost.IsUberState} n={Board.GroundNormal}");
            _wasAir = Board.State == RiderState.Air;
            s.UberPressed |= State.UberPressed;
            State = s;
        }

        /// <summary>Predicted seconds until touchdown, measured against the slope (ground falls away downhill).</summary>
        float TimeToLand()
        {
            // Course slope, not the last ground normal (that is the kicker face right after takeoff).
            Vector3 n = CourseInfo.Instance != null ? CourseInfo.Instance.transform.up : Vector3.up;
            float g = Board.Gravity * Board.AirGravityMul * n.y;       // gravity component into the slope
            float vn = Vector3.Dot(Board.Velocity, n);                  // speed away from the slope
            float h = Board.HeightAboveGround * n.y;                    // height along the slope normal
            return (vn + Mathf.Sqrt(Mathf.Max(0f, vn * vn + 2f * g * h))) / g;
        }
    }
}
