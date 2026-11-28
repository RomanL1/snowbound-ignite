using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    /// <summary>Tab cycles in this order. Lan = LAN 1v1 on Race rules (DECISIONS D4.1).</summary>
    public enum GameMode { WorldCircuit, Race, Showoff, Freeride, Lan }
    public enum RunState { Countdown, Running, Finished }

    /// <summary>
    /// Scene-level game loop: countdown → run → results, plus per-mode rules. World Circuit runs the track picked in the
    /// front end (<see cref="Session"/>) and records its result through <see cref="Progression"/> (DECISIONS D5.7).
    /// Mode survives scene reloads through a static field.
    /// </summary>
    public class GameModeManager : MonoBehaviour
    {
        public static GameModeManager Instance { get; private set; }

        // Persisted across reloads.
        public static GameMode PendingMode = GameMode.Race;

        [Header("Refs")]
        public RivalSystem Player;
        public PlayerInputSource PlayerInput;
        public List<RivalSystem> Rivals = new List<RivalSystem>();

        [Header("Rules")]
        public float CountdownSeconds = 3f;

        /// <summary>Course gates, rings, snowflakes and Showoff thresholds (D4.2-D4.4); null on a bare course.</summary>
        public CourseLayout Layout => CourseContent.Instance != null ? CourseContent.Instance.Layout : null;

        public GameMode Mode { get; private set; }
        /// <summary>The rule set in effect (World Circuit resolves to its current event).</summary>
        public GameMode ActiveRules { get; private set; }
        public RunState State { get; private set; }
        public float Countdown { get; private set; }
        public float RunTime { get; private set; }
        public int PlayerPosition { get; private set; } = 1;
        public int RiderCount => 1 + ActiveRivalCount;
        /// <summary>The World Circuit track this scene runs as (front-end pick, else the scene's own track); may be null.</summary>
        public TrackDef Track { get; private set; }
        public int TrackTier { get; private set; }
        /// <summary>Derived from best medals (D5.11).</summary>
        public int CircuitPoints => GameData.Instance != null ? Progression.CircuitPoints(GameData.Instance, SaveGame.Data, MedalCircuitPoints) : 0;
        const int MedalCircuitPoints = 10; // D4.2: 10 / 20 / 30 per medal
        public string ResultText { get; private set; } = "";
        /// <summary>LAN 1v1 link, only in <see cref="GameMode.Lan"/>.</summary>
        public LanRaceLink Lan { get; private set; }
        /// <summary>LAN: frozen at the start until both machines are ready.</summary>
        public bool WaitingForPeer => _holdCountdown;
        bool _holdCountdown;

        public event Action<string, float> OnMessage;
        /// <summary>Race: a rider passed (true) or missed (false) checkpoint <c>index</c>.</summary>
        public event Action<RivalSystem, int, bool> OnGate;

        /// <summary>Shows a HUD callout (set pieces, announcer) through the normal message path.</summary>
        public void ShowMessage(string text, float duration) => OnMessage?.Invoke(text, duration);

        /// <summary>Race: checkpoints the player has passed, out of <see cref="GateCount"/>.</summary>
        public int PlayerGatesPassed => _gates.TryGetValue(Player, out var g) ? g.Next : 0;
        public int GateCount => Layout != null && ActiveRules == GameMode.Race ? Layout.Gates.Length : 0;
        /// <summary>0..1 black fade over the player's view during a missed-gate reset.</summary>
        public float PlayerFade { get; private set; }
        /// <summary>Showoff score after the overtime penalty (GDD §5.3, D4.2).</summary>
        public int ShowoffScore => Mathf.Max(0, (_tricks != null ? _tricks.TotalScore : 0) - OvertimePenalty);
        public int OvertimePenalty => Layout == null || ActiveRules != GameMode.Showoff ? 0
            : Overtime(RunTime, Layout.ShowoffTargetTime, Player.T.ShowoffOvertimePenalty);

        /// <summary>GDD §5.3: points lost per whole second past the target time.</summary>
        public static int Overtime(float runTime, float target, int perSecond) =>
            Mathf.FloorToInt(Mathf.Max(0f, runTime - target)) * perSecond;
        public Medal ShowoffMedal => Layout != null ? Layout.MedalFor(ShowoffScore) : Medal.None;
        public Medal ResultMedal { get; private set; }

        readonly List<RivalSystem> _finishers = new List<RivalSystem>();
        int ActiveRivalCount
        {
            get { int n = 0; foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf) n++; return n; }
        }

        TrickSystem _tricks;

        class GateTrack
        {
            public int Next;
            public float PrevZ = float.NegativeInfinity, Reset;
            public bool Moved;
            public int Missed;
        }
        readonly Dictionary<RivalSystem, GateTrack> _gates = new Dictionary<RivalSystem, GateTrack>();

        void Awake()
        {
            Instance = this;
            if (Player != null) _tricks = Player.GetComponent<TrickSystem>();
            Mode = PendingMode;
            Track = Session.CurrentTrack(GameData.Instance, out int tier);
            TrackTier = tier;
            ActiveRules = RulesFor(Mode);

            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-mode" && Enum.TryParse(args[i + 1], true, out GameMode m) && m != Mode)
                {
                    PendingMode = m;
                    Mode = m;
                    ActiveRules = RulesFor(m);
                }

            // Roster riders onto the scene's bodies (D5.3) before any of them is switched off.
            Session.CastRiders(Player, Rivals);

            // Race: every AI. LAN: the first AI body becomes the partner's rider. Otherwise solo.
            for (int i = 0; i < Rivals.Count; i++)
                if (Rivals[i] != null) Rivals[i].gameObject.SetActive(Mode == GameMode.Lan ? i == 0 : ActiveRules == GameMode.Race);
            if (Mode == GameMode.Lan && Rivals.Count > 0 && Rivals[0] != null)
            {
                Lan = gameObject.AddComponent<LanRaceLink>();
                Lan.Game = this;
                Lan.Local = Player;
                Lan.Remote = Rivals[0];
                _holdCountdown = true;
            }
        }

        GameMode RulesFor(GameMode mode) => mode switch
        {
            GameMode.WorldCircuit => Track != null ? Track.Rules : GameMode.Race,
            GameMode.Lan => GameMode.Race,
            _ => mode,
        };

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            State = RunState.Countdown;
            Countdown = CountdownSeconds;
            SetFrozen(true);
            string rules = ActiveRules switch
            {
                GameMode.Showoff => "SHOWOFF: SOLO RUN",
                GameMode.Freeride => "FREERIDE\nTAP R / TRIANGLE: WARP   HOLD: SET MARKER",
                _ => ActiveRules.ToString().ToUpper(),
            };
            string title = Mode switch
            {
                GameMode.WorldCircuit => $"WORLD CIRCUIT  {TrackTitle}\n{rules}",
                GameMode.Lan => "LAN 1V1 RACE",
                _ => rules,
            };
            // D5.9: a rival challenger's debut gets a callout.
            var g = GameData.Instance;
            if (g != null && ActiveRules == GameMode.Race && Mode != GameMode.Lan)
                foreach (var r in Rivals)
                    if (r != null && r.gameObject.activeSelf && Progression.IsDebutChallenger(g, SaveGame.Data, r.Def, TrackTier))
                        title += $"\nRIVAL CHALLENGER: {r.DisplayName.ToUpper()}  (FINISH AHEAD TO UNLOCK)";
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
                    if (_holdCountdown) break;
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
                    if (ActiveRules == GameMode.Race) UpdateGates();
                    UpdatePositions();
                    RespawnIfLost(Player);
                    foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf && !r.IsRemote) RespawnIfLost(r);
                    break;

                case RunState.Finished:
                    // Riding on behind the results (or the harness's looped laps): never leave the player pinned on a
                    // kicker. Past the finish line, stopping is fine.
                    if (CourseInfo.Instance != null && Player != null && CourseInfo.Instance.Progress(Player.transform.position) < CourseInfo.Instance.Length)
                        RespawnIfLost(Player);
                    break;
            }
        }

        void HandleMetaInput()
        {
            if (PlayerInput == null || SettingsMenu.IsOpen) return;
            if (ActiveRules == GameMode.Freeride && State == RunState.Running) HandleMarkerInput();
            else if (PlayerInput.Restart.WasPressedThisFrame()) Restart();
            if (PlayerInput.NextMode.WasPressedThisFrame()) RequestNextMode();
            if (State == RunState.Finished && JumpPressedThisFrame())
                Continue();
        }

        /// <summary>Pause menu: restart the current run.</summary>
        public void RequestRestart() => Restart();

        /// <summary>Tab / pause menu: next mode in the cycle, from its first event.</summary>
        public void RequestNextMode()
        {
            PendingMode = (GameMode)(((int)Mode + 1) % Enum.GetValues(typeof(GameMode)).Length);
            if (Mode == GameMode.Lan) LanSession.Shutdown();
            Freeride.Clear();
            Reload();
        }

        // ------------------------------------------------------------------ Freeride markers (D4.5)
        float _markerHold;
        bool _markerSetThisPress;

        /// <summary>Freeride: tap Restart = warp to the marker, hold it = set the marker here.</summary>
        void HandleMarkerInput()
        {
            var restart = PlayerInput.Restart;
            if (restart.WasPressedThisFrame()) { _markerHold = 0f; _markerSetThisPress = false; }
            if (restart.IsPressed())
            {
                _markerHold += Time.deltaTime;
                if (!_markerSetThisPress && _markerHold >= Player.T.MarkerHoldTime)
                {
                    _markerSetThisPress = true;
                    OnMessage?.Invoke(Freeride.SetMarker(Player.Board) ? "MARKER SET" : "MARKER: LAND FIRST", 1f);
                }
            }
            if (restart.WasReleasedThisFrame() && !_markerSetThisPress)
            {
                Freeride.Warp(Player.Board);
                OnMessage?.Invoke(Freeride.HasMarker ? "WARP" : "WARP TO START", 0.6f);
            }
        }

        bool JumpPressedThisFrame() =>
            (UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame ?? false) ||
            (UnityEngine.InputSystem.Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false);

        void Restart()
        {
            if (Lan != null) Lan.RequestRestart(); // the partner reloads with us
            Reload();
        }

        void Continue()
        {
            if (Mode == GameMode.Lan) { Restart(); return; }
            if (Mode == GameMode.WorldCircuit) { Session.ToFrontEnd(); return; } // back to the tier map (D5.10)
            Reload();
        }

        static void Reload() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        // ------------------------------------------------------------------ LAN (called by LanRaceLink)
        /// <summary>Both machines are in: run the countdown from <paramref name="remaining"/> seconds.</summary>
        public void BeginLanCountdown(float remaining)
        {
            if (State != RunState.Countdown || !_holdCountdown) return;
            _holdCountdown = false;
            Countdown = Mathf.Clamp(remaining, 0f, CountdownSeconds);
            if (Lan != null && Lan.Remote != null) Lan.Remote.Board.SetFrozen(true);
            OnMessage?.Invoke("LAN 1V1 RACE", Countdown);
        }

        /// <summary>The partner restarted: reload without bumping the round again.</summary>
        public void ReloadForLan() => Reload();

        public void LanPeerLost()
        {
            OnMessage?.Invoke("PLAYER 2 LEFT", 2f);
            _finishers.RemoveAll(r => r == null || r.IsRemote);
        }

        /// <summary>The partner crossed the line on its own machine after <paramref name="time"/> seconds.</summary>
        public void RemoteFinished(RivalSystem remote, float time)
        {
            if (_finishers.Contains(remote)) return;
            if (State == RunState.Finished)
            {
                _finishers.Add(remote);
                // The partner crossed first but its message landed after our finish: fix the result.
                if (time < RunTime && PlayerPosition == 1)
                {
                    PlayerPosition = 2;
                    ResultText = ResultText.Replace("FINISHED 1st", "FINISHED 2nd").Replace("   YOU WIN", $"   P2 WINS ({time:0.00}s)");
                }
                return;
            }
            _finishers.Insert(0, remote);
            OnMessage?.Invoke($"P2 FINISHED  {time:0.00}s", 1.5f);
        }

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

        // ------------------------------------------------------------------ Race checkpoints (GDD §5.2, D4.4)
        /// <summary>Next checkpoint a rider must pass, or null when it has passed them all (AI steering uses it).</summary>
        public CourseLayout.Gate? NextGate(RivalSystem r)
        {
            if (Layout == null || ActiveRules != GameMode.Race || r == null) return null;
            int next = _gates.TryGetValue(r, out var g) ? g.Next : 0;
            return next < Layout.Gates.Length ? Layout.Gates[next] : (CourseLayout.Gate?)null;
        }

        /// <summary>Clamps a steering target into the rider's next checkpoint once it is within 120 m (AI and the bot).</summary>
        public float SteerIntoGate(RivalSystem r, float localZ, float targetX)
        {
            var gate = NextGate(r);
            if (gate == null || gate.Value.Z - localZ > 120f) return targetX;
            float half = Mathf.Max(0f, gate.Value.Width * 0.5f - 4f);
            return Mathf.Clamp(targetX, gate.Value.X - half, gate.Value.X + half);
        }

        /// <summary>True while a rider sits in a missed-gate reset.</summary>
        public bool IsResetting(RivalSystem r) => _gates.TryGetValue(r, out var g) && g.Reset > 0f;

        void UpdateGates()
        {
            var course = CourseInfo.Instance;
            var layout = Layout;
            if (course == null || layout == null || layout.Gates.Length == 0) return;
            PlayerFade = 0f;
            TickGates(Player, course, layout);
            foreach (var r in Rivals) if (r != null && r.gameObject.activeSelf && !r.IsRemote) TickGates(r, course, layout);
        }

        void TickGates(RivalSystem r, CourseInfo course, CourseLayout layout)
        {
            if (r == null || _finishers.Contains(r)) return;
            if (!_gates.TryGetValue(r, out var g)) _gates[r] = g = new GateTrack();
            var T = r.T;

            if (g.Reset > 0f)
            {
                var gate = layout.Gates[g.Next];
                Vector3 spot = course.ToWorld(new Vector3(gate.X, 1f, gate.Z - 4f));
                g.Reset -= Time.deltaTime;
                float half = T.GateResetTime * 0.5f;
                if (!g.Moved && g.Reset <= half)
                {
                    g.Moved = true;
                    r.Board.Teleport(spot, course.DownhillAt(gate.Z - 4f), 0f); // frozen: position only, under the black fade
                }
                if (g.Reset <= 0f)
                {
                    g.Reset = 0f;
                    r.Board.SetFrozen(false);
                    r.Board.Teleport(spot, course.DownhillAt(gate.Z - 4f), T.GateResetSpeed);
                    g.PrevZ = gate.Z - 4f;
                    if (r == Player) CourseContent.Instance?.ResetSweep();
                }
                if (r == Player) PlayerFade = 1f - Mathf.Clamp01(Mathf.Abs(g.Reset - half) / half);
                return;
            }

            Vector3 local = course.ToLocal(r.transform.position);
            if (g.Next < layout.Gates.Length)
            {
                var gate = layout.Gates[g.Next];
                if (g.PrevZ < gate.Z && local.z >= gate.Z)
                {
                    if (Mathf.Abs(local.x - gate.X) <= gate.Width * 0.5f)
                    {
                        g.Next++;
                        OnGate?.Invoke(r, g.Next - 1, true);
                    }
                    else
                    {
                        g.Missed++;
                        g.Reset = T.GateResetTime;
                        g.Moved = false;
                        r.Board.SetFrozen(true);
                        OnGate?.Invoke(r, g.Next, false);
                        Debug.Log($"[Snowbound] {r.RiderId} missed checkpoint {g.Next + 1} at x={local.x:0.0} (gate x={gate.X:0.0} ±{gate.Width * 0.5f:0.0})");
                    }
                }
            }
            g.PrevZ = local.z;
        }

        /// <summary>Finishing ends every pending reset, so nobody stays frozen on the results screen.</summary>
        void ReleaseResets()
        {
            foreach (var kv in _gates)
                if (kv.Value.Reset > 0f && kv.Key != null) { kv.Value.Reset = 0f; kv.Key.Board.SetFrozen(false); }
            PlayerFade = 0f;
        }

        readonly Dictionary<RivalSystem, float> _stuckTime = new Dictionary<RivalSystem, float>();

        /// <summary>Puts riders back on the course if they fall out of bounds or sit stuck (pinned on a tree/wall).</summary>
        void RespawnIfLost(RivalSystem r)
        {
            var course = CourseInfo.Instance;
            if (r == null || course == null || r.Board.IsFrozen) return;
            Vector3 local = course.ToLocal(r.transform.position);

            bool outOfBounds = local.y < -15f || Mathf.Abs(local.x) > course.HalfWidthAt(local.z) + 10f;
            bool finished = _finishers.Contains(r) && r != Player;
            bool slow = !finished && r.Board.Speed < 1.5f && r.Board.State != RiderState.Wipeout;
            _stuckTime.TryGetValue(r, out float stuck);
            stuck = slow ? stuck + Time.deltaTime : 0f;
            _stuckTime[r] = stuck;
            if (!outOfBounds && stuck < 3f) return;

            _stuckTime[r] = 0f;
            var rb = r.GetComponent<Rigidbody>();
            float spawnZ = Mathf.Clamp(local.z + 5f, 5f, course.Length - 5f);
            Vector3 spawn = course.ToWorld(new Vector3(0f, 2f, spawnZ));
            rb.position = spawn;
            r.transform.position = spawn; // keep transform in sync until the next physics step (frames can outpace it)
            rb.linearVelocity = course.DownhillAt(spawnZ) * 10f;
            Debug.Log($"[Snowbound] respawn {r.RiderId} (outOfBounds={outOfBounds}, stuck={!outOfBounds}) at local x={local.x:0.0} z={local.z:0.0} lastHit='{r.Board.LastCollider}'");
            if (r.IsPlayer) OnMessage?.Invoke("RESPAWN", 1f);
        }

        /// <summary>Called by the FinishLine trigger.</summary>
        public void RiderFinished(RivalSystem rider)
        {
            if (State != RunState.Running || _finishers.Contains(rider) || rider.IsRemote) return; // LAN partner: its own machine reports it
            _finishers.Add(rider);
            if (rider != Player) return;

            var tricks = Player.GetComponent<TrickSystem>();
            tricks.BankCombo();
            State = RunState.Finished;
            ReleaseResets();
            PlayerPosition = _finishers.IndexOf(Player) + 1;

            switch (ActiveRules)
            {
                case GameMode.Race:
                    // GDD §5.1: 3rd = Bronze, 2nd = Silver, 1st = Gold.
                    ResultMedal = PlayerPosition <= 3 ? (Medal)(4 - PlayerPosition) : Medal.None;
                    ResultText = $"FINISHED {Ordinal(PlayerPosition)}  -  {RunTime:0.00}s";
                    if (Mode != GameMode.Lan) ResultText += $"   {MedalText(ResultMedal)}";
                    if (Mode == GameMode.Lan) ResultText += PlayerPosition == 1 ? "   YOU WIN" : $"   P2 WINS ({Lan.RemoteTime:0.00}s)";
                    break;
                case GameMode.Showoff:
                    ResultMedal = ShowoffMedal;
                    ResultText = $"SCORE {ShowoffScore:N0}   {MedalText(ResultMedal)}";
                    if (OvertimePenalty > 0) ResultText += $"\n{tricks.TotalScore:N0} - {OvertimePenalty:N0} OVERTIME ({RunTime:0.0}s / {Layout.ShowoffTargetTime:0}s)";
                    if (Layout != null) ResultText += $"\nBRONZE {Layout.ShowoffBronze:N0}   SILVER {Layout.ShowoffSilver:N0}   GOLD {Layout.ShowoffGold:N0}";
                    break;
                default:
                    ResultText = $"FREERIDE  -  {tricks.TotalScore:N0} pts  in {RunTime:0.00}s";
                    break;
            }

            if (Mode == GameMode.WorldCircuit) RecordCircuitResult(tricks);
            if (Lan != null) Lan.LocalFinished();
            ResultText += Mode == GameMode.Lan ? "\n[Enter / A] or [R / Triangle] rematch    [Tab / pause menu] change mode"
                : Mode == GameMode.WorldCircuit ? "\n[Enter / A] tier map    [R / Triangle] retry"
                : "\n[Enter / A] continue    [R / Triangle] retry    [Tab / pause menu] change mode";
            OnMessage?.Invoke("FINISH!", 2f);
            GrudgeStore.Save();
        }

        public string TrackTitle => Track == null ? "" : GameData.Instance != null && TrackTier >= 0 && TrackTier < GameData.Instance.Tiers.Length
            ? $"{GameData.Instance.Tiers[TrackTier].Name.ToUpper()}: {Track.Name.ToUpper()}" : Track.Name.ToUpper();

        /// <summary>Stores the best medal / score / time and lists what it unlocked (D5.7, D5.9, D5.11).</summary>
        void RecordCircuitResult(TrickSystem tricks)
        {
            var g = GameData.Instance;
            if (g == null || Track == null) return;
            var beaten = new List<string>();
            if (ActiveRules == GameMode.Race)
                foreach (var r in Rivals)
                    if (r != null && r.gameObject.activeSelf && !_finishers.Contains(r)) beaten.Add(r.RiderId);
            int score = ActiveRules == GameMode.Showoff ? ShowoffScore : tricks.TotalScore;
            var news = Progression.Record(g, SaveGame.Data, Track.Id, ResultMedal, score, RunTime, beaten);
            ResultText += $"\nCIRCUIT POINTS {CircuitPoints}";
            foreach (var n in news) ResultText += $"\n{n}";
            SaveGame.Save();
        }

        public static string MedalText(Medal m) => m == Medal.None ? "NO MEDAL" : m.ToString().ToUpper();

        static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => n + "th" };
    }
}
