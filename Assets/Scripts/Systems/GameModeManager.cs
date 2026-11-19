using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    public enum GameMode { WorldCircuit, Race, Showoff, Freeride }
    public enum RunState { Countdown, Running, Finished }

    /// <summary>
    /// Scene-level game loop: countdown → run → results, plus per-mode rules and the World Circuit event chain.
    /// Mode survives scene reloads through static fields (no save system yet).
    /// </summary>
    public class GameModeManager : MonoBehaviour
    {
        public static GameModeManager Instance { get; private set; }

        // Persisted across reloads.
        public static GameMode PendingMode = GameMode.Race;
        static int _circuitEvent;
        static int _circuitPoints;
        static readonly GameMode[] CircuitEvents = { GameMode.Race, GameMode.Showoff };

        [Header("Refs")]
        public RivalSystem Player;
        public PlayerInputSource PlayerInput;
        public List<RivalSystem> Rivals = new List<RivalSystem>();

        [Header("Rules")]
        public float CountdownSeconds = 3f;
        public int ShowoffScoreTarget = 25000;
        public float ShowoffMultiplierTarget = 3f;

        public GameMode Mode { get; private set; }
        /// <summary>The rule set in effect (World Circuit resolves to its current event).</summary>
        public GameMode ActiveRules { get; private set; }
        public RunState State { get; private set; }
        public float Countdown { get; private set; }
        public float RunTime { get; private set; }
        public int PlayerPosition { get; private set; } = 1;
        public int RiderCount => 1 + ActiveRivalCount;
        public int CircuitEventIndex => _circuitEvent;
        public int CircuitEventCount => CircuitEvents.Length;
        public int CircuitPoints => _circuitPoints;
        public string ResultText { get; private set; } = "";

        public event Action<string, float> OnMessage;

        readonly List<RivalSystem> _finishers = new List<RivalSystem>();
        int ActiveRivalCount
        {
            get { int n = 0; foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf) n++; return n; }
        }

        void Awake()
        {
            Instance = this;
            Mode = PendingMode;
            ActiveRules = Mode == GameMode.WorldCircuit ? CircuitEvents[_circuitEvent % CircuitEvents.Length] : Mode;

            bool rivals = ActiveRules == GameMode.Race;
            foreach (var r in Rivals) if (r != null) r.gameObject.SetActive(rivals);

            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-mode" && Enum.TryParse(args[i + 1], true, out GameMode m) && m != Mode)
                {
                    PendingMode = m;
                    Mode = m;
                    ActiveRules = m == GameMode.WorldCircuit ? CircuitEvents[0] : m;
                    foreach (var r in Rivals) if (r != null) r.gameObject.SetActive(ActiveRules == GameMode.Race);
                }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            State = RunState.Countdown;
            Countdown = CountdownSeconds;
            SetFrozen(true);
            string rules = ActiveRules == GameMode.Showoff ? "SHOWOFF: SOLO RUN" : ActiveRules.ToString().ToUpper();
            string title = Mode == GameMode.WorldCircuit
                ? $"WORLD CIRCUIT {_circuitEvent + 1}/{CircuitEvents.Length}\n{rules}"
                : rules;
            OnMessage?.Invoke(title, CountdownSeconds);
        }

        void SetFrozen(bool frozen)
        {
            if (Player) Player.Board.SetFrozen(frozen);
            foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf) r.Board.SetFrozen(frozen);
        }

        void Update()
        {
            HandleMetaInput();

            switch (State)
            {
                case RunState.Countdown:
                    Countdown -= Time.deltaTime;
                    if (Countdown <= 0f)
                    {
                        State = RunState.Running;
                        SetFrozen(false);
                        OnMessage?.Invoke("GO!", 0.8f);
                    }
                    break;

                case RunState.Running:
                    RunTime += Time.deltaTime;
                    UpdatePositions();
                    RespawnIfLost(Player);
                    foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf) RespawnIfLost(r);
                    break;
            }
        }

        void HandleMetaInput()
        {
            if (PlayerInput == null || SettingsMenu.IsOpen) return;
            if (PlayerInput.Restart.WasPressedThisFrame()) Reload();
            if (PlayerInput.NextMode.WasPressedThisFrame())
            {
                PendingMode = (GameMode)(((int)Mode + 1) % 4);
                _circuitEvent = 0;
                _circuitPoints = 0;
                Reload();
            }
            if (State == RunState.Finished && JumpPressedThisFrame())
                Continue();
        }

        bool JumpPressedThisFrame() =>
            (UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame ?? false) ||
            (UnityEngine.InputSystem.Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false);

        void Continue()
        {
            if (Mode == GameMode.WorldCircuit)
            {
                _circuitEvent++;
                if (_circuitEvent >= CircuitEvents.Length) { _circuitEvent = 0; _circuitPoints = 0; }
            }
            Reload();
        }

        static void Reload() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        void UpdatePositions()
        {
            var course = CourseInfo.Instance;
            if (course == null || Player == null) return;
            float mine = course.Progress(Player.transform.position);
            int pos = 1 + _finishers.Count;
            if (_finishers.Contains(Player)) pos = _finishers.IndexOf(Player) + 1;
            else
                foreach (var r in Rivals)
                    if (r != null && r.gameObject.activeSelf && !_finishers.Contains(r) && course.Progress(r.transform.position) > mine) pos++;
            PlayerPosition = pos;
        }

        readonly Dictionary<RivalSystem, float> _stuckTime = new Dictionary<RivalSystem, float>();

        /// <summary>Puts riders back on the course if they fall out of bounds or sit stuck (pinned on a tree/wall).</summary>
        void RespawnIfLost(RivalSystem r)
        {
            var course = CourseInfo.Instance;
            if (r == null || course == null) return;
            Vector3 local = course.ToLocal(r.transform.position);

            bool outOfBounds = local.y < -15f || Mathf.Abs(local.x) > course.HalfWidth + 10f;
            bool finished = _finishers.Contains(r);
            bool slow = !finished && r.Board.Speed < 1.5f && r.Board.State != RiderState.Wipeout;
            _stuckTime.TryGetValue(r, out float stuck);
            stuck = slow ? stuck + Time.deltaTime : 0f;
            _stuckTime[r] = stuck;
            if (!outOfBounds && stuck < 3f) return;

            _stuckTime[r] = 0f;
            var rb = r.GetComponent<Rigidbody>();
            Vector3 spawn = course.ToWorld(new Vector3(0f, 2f, Mathf.Clamp(local.z + 5f, 5f, course.Length - 5f)));
            rb.position = spawn;
            r.transform.position = spawn; // keep transform in sync until the next physics step (frames can outpace it)
            rb.linearVelocity = course.Downhill * 10f;
            Debug.Log($"[Snowbound] respawn {r.RiderId} (outOfBounds={outOfBounds}, stuck={!outOfBounds}) at local x={local.x:0.0} z={local.z:0.0} lastHit='{r.Board.LastCollider}'");
            if (r.IsPlayer) OnMessage?.Invoke("RESPAWN", 1f);
        }

        /// <summary>Called by the FinishLine trigger.</summary>
        public void RiderFinished(RivalSystem rider)
        {
            if (State != RunState.Running || _finishers.Contains(rider)) return;
            _finishers.Add(rider);
            if (rider != Player) return;

            var tricks = Player.GetComponent<TrickSystem>();
            tricks.BankCombo();
            State = RunState.Finished;
            PlayerPosition = _finishers.IndexOf(Player) + 1;
            int points;

            switch (ActiveRules)
            {
                case GameMode.Race:
                    points = Mathf.Max(0, 4 - PlayerPosition) * 10;
                    ResultText = $"FINISHED {Ordinal(PlayerPosition)}  -  {RunTime:0.00}s";
                    break;
                case GameMode.Showoff:
                    bool score = tricks.TotalScore >= ShowoffScoreTarget;
                    bool mult = tricks.BestMultiplier >= ShowoffMultiplierTarget;
                    points = (score ? 20 : 0) + (mult ? 10 : 0);
                    ResultText = $"SCORE {tricks.TotalScore:N0} / {ShowoffScoreTarget:N0} {(score ? "PASS" : "MISS")}   " +
                                 $"BEST x{tricks.BestMultiplier:0.0} / x{ShowoffMultiplierTarget:0.0} {(mult ? "PASS" : "MISS")}";
                    break;
                default:
                    points = 0;
                    ResultText = $"FREERIDE  -  {tricks.TotalScore:N0} pts  in {RunTime:0.00}s";
                    break;
            }

            if (Mode == GameMode.WorldCircuit)
            {
                _circuitPoints += points;
                ResultText += $"\nCIRCUIT POINTS {_circuitPoints}";
            }
            ResultText += "\n[Enter / A] continue    [R / Start] retry    [Tab / Select] change mode";
            OnMessage?.Invoke("FINISH!", 2f);
            GrudgeStore.Save();
        }

        static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => n + "th" };
    }
}
