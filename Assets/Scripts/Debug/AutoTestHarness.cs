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
                        if (local.z > a.z - 40f && local.z < b.z) targetX = a.x;
                    }
                    Vector3 h = course.transform.InverseTransformDirection(Board.Heading);
                    float yaw = Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg;
                    float desired = Mathf.Clamp((targetX - local.x) * 2.5f, -30f, 30f);
                    s.Move.x = Mathf.Clamp((desired - yaw) / 20f, -1f, 1f);
                    s.Move.y = 1f;

                    bool nearLip = false;
                    foreach (float lip in course.KickerLipsZ) if (lip - local.z > 0f && lip - local.z < 14f) nearLip = true;
                    bool nearRail = false;
                    foreach (var rail in Rail.All)
                    {
                        Vector3 a = course.ToLocal(rail.A);
                        if (a.z - local.z > -2f && a.z - local.z < 6f) nearRail = true;
                    }

                    _ollieTimer -= Time.deltaTime;
                    if (nearLip || nearRail || _ollieTimer < 0.7f) { s.JumpHeld = true; s.Move.y = 0f; }
                    if (_ollieTimer < 0f && !nearLip) _ollieTimer = 2.5f;
                    s.BoostHeld = Boost != null && Boost.IgniteActive;
                    break;
                }
                case RiderState.Air:
                    if (!_wasAir) _spinDir = -_spinDir;
                    // Only commit to an uber when the predicted time to touchdown covers the animation.
                    if (Boost != null && Boost.IsUberState && TimeToLand() > 1.0f) s.UberPressed = true;
                    if (Mathf.Abs(Board.AirYaw) < 320f && Board.AirTime > 0.1f) s.Move.x = _spinDir;
                    s.GrabHeld = Board.AirTime > 0.3f;
                    break;
            }
            _wasAir = Board.State == RiderState.Air;
            s.UberPressed |= State.UberPressed;
            State = s;
        }

        float TimeToLand()
        {
            float g = Board.Gravity * Board.AirGravityMul;
            float vy = Board.Velocity.y;
            float h = Board.HeightAboveGround;
            return (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * g * h))) / g;
        }
    }
}
