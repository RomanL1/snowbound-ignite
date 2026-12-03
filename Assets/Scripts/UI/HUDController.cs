using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Snowbound
{
    /// <summary>
    /// Builds and drives the uGUI HUD at runtime (GDD §7, D6.5–D6.9): bottom-centre boost arc with the trick ticker
    /// above it, right-hand column (I-G-N-I-T-E arc with flames, combo and uber timers), course-progress radar on the
    /// right edge, mode panel with race splits, speed, centre callouts, results, Nemesis skulls and the IGNITE
    /// screen-edge glow. Read-only consumer of game systems.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public BoardController Board;
        public BoostManager Boost;
        public TrickSystem Tricks;
        public RivalSystem Rival;
        public GameModeManager Game;

        static readonly Color Ember = new Color(1f, 0.45f, 0.1f);
        static readonly Color Ice = new Color(0.35f, 0.85f, 1f);
        static readonly Color Panel = new Color(0.04f, 0.06f, 0.12f, 0.65f);
        // Boost arc states (GDD §7.4, D6.5).
        public static readonly Color BoostCyan = new Color(0.2f, 0.85f, 1f);
        public static readonly Color BoostGold = new Color(1f, 0.78f, 0.15f);
        public static readonly Color BoostPlasma = new Color(0.82f, 0.92f, 1f);

        // Meter column, anchored right-middle (reference 1920x1080).
        const float ColX = -200f, ColW = 48f, ArcRadius = 100f, LetterSize = 56f, LettersY = 40f;
        // Boost arc, anchored bottom-centre.
        const float BoostRadius = 180f, BoostY = 28f;
        // Radar strip on the right edge, start at the top, finish at the bottom (D6.6).
        const float RadarX = -46f, RadarH = 560f;
        /// <summary>Maximum trick names visible in the ticker at once, live trick included (D7.14).</summary>
        public const int TickerTricks = 2;

        Font _font;
        RectTransform _root;
        Image[] _letterBg = new Image[6];
        Text[] _letters = new Text[6];
        float[] _letterPop = new float[6];
        Image[] _letterFlames = new Image[6];
        Image _bridge;
        Text _speed, _boostLabel, _ticker, _score, _modePanel, _callout, _results, _hint, _taunt;
        readonly List<(RivalSystem rider, Text label, Image skull)> _riderTags = new List<(RivalSystem, Text, Image)>();
        readonly List<(RivalSystem rider, Image icon)> _radarIcons = new List<(RivalSystem, Image)>();
        readonly List<string> _tickerLines = new List<string>();
        float _tauntTimer;
        Image _boostArc, _boostBorder, _comboTimer, _uberTimer, _glow, _fade, _showoffBar, _showoffFill, _radarPlayer;
        RectTransform _showoffFillRect;
        RectTransform _comboTimerRect, _uberTimerRect;
        float _calloutTimer, _hintTimer = 10f, _shownScore;
        // Per-frame text caching (Phase 8 perf): only rebuild a string when its value changes.
        int _lastSpeed = int.MinValue, _lastScore = int.MinValue, _lastBoostPct = -1, _lastBoostState = -1;
        int _lastTickerSig = int.MinValue, _lastResultState = -1;
        float _modeRefresh, _tickerPunch, _boostPunch;

        void Awake()
        {
            _font = GameFont.Display;
            Build();

            // D9.4: screen-edge speed lines, hidden entirely at low speed or with reduced motion.
            var lines = gameObject.AddComponent<SpeedLinesFX>();
            lines.Board = Board;
            lines.Boost = Boost;

            // D9.12/D9.15: announcer lines and the best-trick replay.
            var announcer = gameObject.AddComponent<Announcer>();
            announcer.Init(Board, Tricks, Game);
            Announcer.OnLine += (text, duration) => Callout(text, duration, Color.white);
            var replay = gameObject.AddComponent<ReplayDirector>();
            replay.Init(Board, Tricks, Game);

            // D9.13: layered reactive music director.
            var music = gameObject.AddComponent<MusicDirector>();
            music.Init(Board, Boost);

            Tricks.OnTrickLanded += (n, p) =>
            {
                _tickerPunch = 1f;
                Callout($"{n}\n+{p:N0}", 1.4f, Color.white);
                AddTickerLine(n, p, Tricks.LastFreshness);
            };
            Boost.OnBoostGained += _ => _boostPunch = 1f;
            Tricks.OnComboBanked += p => { Callout($"COMBO  +{p:N0}", 1.2f, Ice); _tickerLines.Clear(); };
            Tricks.OnComboLost += () => { Callout("COMBO LOST", 1.2f, new Color(1f, 0.3f, 0.3f)); _tickerLines.Clear(); };
            Tricks.OnUberStarted += n => Callout($"UBER: {n.ToUpper()}", 0.9f, Ember);
            Tricks.OnPerfectLanding += b => Callout($"PERFECT LANDING!\n+{Mathf.RoundToInt(b * 100f)} BOOST", 1.1f, new Color(0.6f, 1f, 0.8f));
            Tricks.OnSuperState += () =>
            {
                SuperTreatmentSeen = true;
                Callout("SUPER STATE!\nUNLIMITED BOOST", 2f, BoostGold);
            };
            Tricks.OnWallRide += s => Callout($"WALL RIDE  {s:0.0}s", 0.9f, Ice);
            Tricks.OnIgniteLetter += i => { _letterPop[i] = 1f; Callout($"\"{TrickSystem.IgniteWord[i]}\"", 1.2f, Ember); };
            Tricks.OnIgnite += () => Callout("IGNITE MODE!\nUNLIMITED BOOST", 2.5f, Ember);
            Board.OnBail += () => Callout("BAIL!", 1f, new Color(1f, 0.3f, 0.3f));
            Board.OnPop += m =>
            {
                if (m >= Board.PeakMultiplier - 0.05f) Callout($"PERFECT POP  x{m:0.0}", 0.9f, Ember);
                else if (m >= 2.2f) Callout($"GREAT POP  x{m:0.0}", 0.7f, Ice);
            };
            if (Rival != null)
            {
                Rival.OnShoveResult += ShoveCallout;
                Rival.OnAuraLanded += (v, bailed) =>
                    Callout(bailed ? $"IGNITE KNOCKDOWN {v.DisplayName.ToUpper()}!" : $"IGNITE KNOCK {v.DisplayName.ToUpper()}", 1.2f, Ember);
                Rival.OnShoved += a => Callout($"{a.DisplayName.ToUpper()} SHOVED YOU", 1f, new Color(1f, 0.3f, 0.3f));
            }
            if (Game != null)
            {
                Game.OnMessage += (m, d) => Callout(m, Mathf.Max(0.8f, d), Color.white);
                Game.OnGate += (r, i, passed) =>
                {
                    if (r != Rival) return;
                    if (passed) Callout($"CHECKPOINT {i + 1}/{Game.GateCount}", 0.7f, Ice);
                    else Callout("MISSED CHECKPOINT!", 1.2f, new Color(1f, 0.3f, 0.3f));
                };
            }
        }

        void Start()
        {
            var content = CourseContent.Instance;
            if (content != null)
            {
                content.OnRing += m => Callout($"RING x{m}!\nLAND IT", 1f, Ember);
                content.OnSnowflake += p => Callout($"GOLDEN SNOWFLAKE\n+{p:N0}", 1.2f, new Color(1f, 0.84f, 0.2f));
            }

            // Every AI rider: Nemesis skull over its head, a radar icon and trash talk aimed at the player (D3.11, D6.8).
            foreach (var r in FindObjectsByType<RivalSystem>(FindObjectsInactive.Exclude))
            {
                if (r == Rival || r.IsPlayer) continue;
                r.OnTrashTalk += (target, line) => { if (target == Rival) Taunt(r, line); };
                var skull = MakeImage($"Skull_{r.RiderId}", _root, Nemesis, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                skull.sprite = HudSprites.Skull;
                Anchor(skull.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46), new Vector2(0.5f, 0f));
                skull.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
                var tag = MakeText("Name", skull.rectTransform, "", 22, TextAnchor.UpperCenter, Nemesis);
                Anchor(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -2), new Vector2(300, 30), new Vector2(0.5f, 1f));
                tag.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
                skull.enabled = tag.enabled = false;
                _riderTags.Add((r, tag, skull));

                var icon = MakeImage($"Radar_{r.RiderId}", _root, r.Color, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                icon.sprite = HudSprites.Dot;
                Anchor(icon.rectTransform, new Vector2(1, 0.5f), new Vector2(RadarX, 0), new Vector2(18, 18), new Vector2(0.5f, 0.5f));
                _radarIcons.Add((r, icon));
            }
            _radarPlayer.transform.SetAsLastSibling(); // player marker on top of rival dots
        }

        static readonly Color Nemesis = new Color(1f, 0.15f, 0.12f);

        // ------------------------------------------------------------------ ticker, splits, radar (pure helpers are public for the harness)
        /// <summary>Badge for a trick's freshness: FRESH! on first use, STALE from the 30% tier down, else nothing (D6.5).</summary>
        public static string FreshnessBadge(float freshness) => freshness >= 0.999f ? "FRESH!" : freshness <= 0.3001f ? "STALE" : "";

        /// <summary>Boost arc colour: cyan, gold while SUPERCHARGED (uber ready), plasma white-blue in IGNITE (GDD §7.4).</summary>
        public static Color BoostColor(bool ignite, bool supercharged) => GameSettings.BoostColor(ignite, supercharged);
        /// <summary>Accessibility: callout subtitles can be switched off.</summary>
        public static bool SubtitlesVisible => GameSettings.Subtitles;
        /// <summary>D9.8 screen treatment has fired this run (super-state check).</summary>
        public static bool SuperTreatmentSeen { get; private set; }
        /// <summary>D9.14 HUD punch scale for a 0..1 hit (1 = rest, 1.22 at the peak).</summary>
        public static float PunchScale(float hit) => 1f + 0.22f * Mathf.Clamp01(hit);
        /// <summary>D9.14 letter pop scale for a 0..1 pop.</summary>
        public static float LetterPopScale(float pop) => 1f + 0.3f * Mathf.Clamp01(pop);

        /// <summary>
        /// Time gaps (s) to the nearest rider ahead and behind on the course (D6.7): course-distance gap ÷ the player's
        /// speed (floored at 5 m/s so a stop doesn't explode it). NaN when nobody is on that side.
        /// </summary>
        public static (float ahead, float behind) SplitGaps(float mine, float speedMs, IEnumerable<float> others)
        {
            float ahead = float.PositiveInfinity, behind = float.PositiveInfinity;
            foreach (float o in others)
            {
                float d = o - mine;
                if (d > 0f) ahead = Mathf.Min(ahead, d);
                else behind = Mathf.Min(behind, -d);
            }
            float v = Mathf.Max(5f, speedMs);
            return (float.IsInfinity(ahead) ? float.NaN : ahead / v, float.IsInfinity(behind) ? float.NaN : behind / v);
        }

        /// <summary>Radar y (reference px, relative to the strip centre) for course progress 0..1: start top, finish bottom.</summary>
        public static float RadarY(float progress01) => Mathf.Lerp(RadarH * 0.5f, -RadarH * 0.5f, Mathf.Clamp01(progress01));

        public static string Ordinal(int n) =>
            n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

        void AddTickerLine(string name, int points, float freshness)
        {
            string badge = FreshnessBadge(freshness) switch
            {
                "FRESH!" => $"  <color=#{ColorUtility.ToHtmlStringRGB(GameSettings.FreshColor)}>FRESH!</color>",
                "STALE" => $"  <color=#{ColorUtility.ToHtmlStringRGB(GameSettings.StaleColor)}>STALE</color>",
                _ => "",
            };
            _tickerLines.Add($"{name}  <color=#ffffffaa>+{points:N0}</color>{badge}");
            TrimTickerLines(_tickerLines);
        }

        /// <summary>Keep only the newest landed tricks in the history (D7.14).</summary>
        public static void TrimTickerLines(List<string> lines)
        {
            while (lines.Count > TickerTricks) lines.RemoveAt(0);
        }

        /// <summary>Landed-trick lines to show so the ticker never exceeds <see cref="TickerTricks"/> names (D7.14).</summary>
        public static int TickerHistoryShown(int landed, bool live) =>
            Mathf.Clamp(landed, 0, TickerTricks - (live ? 1 : 0));

        string RaceText()
        {
            string head = $"{Ordinal(Game.PlayerPosition).ToUpper()} / {Game.RiderCount}   TIME {Game.RunTime:0.00}";
            var course = CourseInfo.Instance;
            if (course != null && Game.State == RunState.Running)
            {
                var others = new List<float>();
                foreach (var r in Game.Rivals)
                    if (r != null && r.gameObject.activeSelf) others.Add(course.Progress(r.transform.position));
                var (ahead, behind) = SplitGaps(course.Progress(Board.transform.position), Board.Speed, others);
                string a = float.IsNaN(ahead) ? "--" : $"+{ahead:0.0}";
                string b = float.IsNaN(behind) ? "--" : $"-{behind:0.0}";
                head += $"\nAHEAD {a}   BEHIND {b}";
            }
            else head += "\n";
            return Game.GateCount > 0 ? head + $"   GATE {Game.PlayerGatesPassed}/{Game.GateCount}" : head;
        }

        void UpdateRadar(float t)
        {
            var course = CourseInfo.Instance;
            bool on = course != null;
            _radarPlayer.enabled = on;
            if (!on) { foreach (var (_, icon) in _radarIcons) icon.enabled = false; return; }
            _radarPlayer.rectTransform.anchoredPosition = new Vector2(RadarX, RadarY(course.Progress01(Board.transform.position)));
            foreach (var (rider, icon) in _radarIcons)
            {
                bool show = rider != null && rider.gameObject.activeInHierarchy;
                icon.enabled = show;
                if (!show) continue;
                bool nemesis = Rival != null && rider.TierAgainst(Rival) == GrudgeTier.Nemesis;
                icon.rectTransform.anchoredPosition = new Vector2(RadarX - 2f, RadarY(course.Progress01(rider.transform.position)));
                if (nemesis)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 8f);
                    icon.sprite = HudSprites.Skull;
                    icon.color = Color.Lerp(Nemesis, Color.white, pulse * 0.35f);
                    icon.rectTransform.sizeDelta = Vector2.one * (24f + 6f * pulse);
                }
                else
                {
                    icon.sprite = HudSprites.Dot;
                    icon.color = rider.Color;
                    icon.rectTransform.sizeDelta = Vector2.one * 16f;
                }
            }
        }

        string ShowoffText()
        {
            var layout = Game.Layout;
            if (layout == null) return $"SHOWOFF (SOLO)   {Tricks.TotalScore:N0}";
            float left = layout.ShowoffTargetTime - Game.RunTime;
            string clock = left >= 0f ? $"{left:0.0}s LEFT" : $"OVERTIME -{Game.OvertimePenalty:N0}";
            var medal = Game.ShowoffMedal;
            string next = medal == Medal.Gold ? "GOLD!" : $"NEXT {(Medal)((int)medal + 1)} {layout.NextTarget(Game.ShowoffScore):N0}".ToUpper();
            return $"SHOWOFF   {Game.ShowoffScore:N0}   {GameModeManager.MedalText(medal)}\n{next}   {clock}";
        }

        void UpdateShowoffBar()
        {
            var layout = Game.Layout;
            bool show = layout != null && Game.ActiveRules == GameMode.Showoff;
            _showoffBar.enabled = _showoffFill.enabled = show;
            if (!show) return;
            _showoffFillRect.anchorMax = new Vector2(Mathf.Clamp01(Game.ShowoffScore / (float)layout.ShowoffGold), 1f);
            _showoffFill.color = Game.ShowoffMedal switch
            {
                Medal.Gold => new Color(1f, 0.84f, 0.2f),
                Medal.Silver => new Color(0.8f, 0.85f, 0.9f),
                Medal.Bronze => new Color(0.8f, 0.5f, 0.25f),
                _ => Ice,
            };
            if (_showoffBar.transform.childCount == 1)
                foreach (int mark in new[] { layout.ShowoffBronze, layout.ShowoffSilver })
                {
                    float x = mark / (float)layout.ShowoffGold;
                    MakeImage("Tick", _showoffBar.rectTransform, Color.white, new Vector2(x, 0), new Vector2(x, 1), new Vector2(-1.5f, 0), new Vector2(1.5f, 0));
                }
        }

        void ShoveCallout(RivalSystem victim, ShoveResult r)
        {
            string name = victim.DisplayName.ToUpper();
            int boost = Mathf.RoundToInt(r.Stolen * 100f);
            if (r.Nemesis) Callout($"NEMESIS DOWN!\n+{Rival.T.NemesisKnockdownPoints:N0}  +{boost} BOOST", 2f, Ember);
            else if (r.Bailed) Callout($"KNOCKED DOWN {name}!\n+{boost} BOOST", 1.2f, Ice);
            else Callout($"SHOVED {name}\n+{boost} BOOST", 1f, Ice);
        }

        void Taunt(RivalSystem from, string line)
        {
            if (_tauntTimer > 0.5f) return; // one line at a time
            _taunt.text = $"{from.DisplayName.ToUpper()}: {line}";
            _taunt.color = Color.Lerp(from.Color, Color.white, 0.35f);
            _tauntTimer = 2.5f;
        }

        /// <summary>Pulsing red skull over every AI whose grudge against the player is in the Nemesis tier (D6.8).</summary>
        void UpdateRiderTags(float t)
        {
            var cam = Camera.main;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 8f);
            foreach (var (rider, tag, skull) in _riderTags)
            {
                bool show = cam != null && rider != null && Rival != null && rider.TierAgainst(Rival) == GrudgeTier.Nemesis;
                bool named = false;
                if (show)
                {
                    Vector3 sp = cam.WorldToScreenPoint(rider.transform.position + Vector3.up * 2.2f);
                    Vector2 local = default;
                    show = sp.z > 0f && sp.z < 120f &&
                           RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out local);
                    if (show)
                    {
                        skull.rectTransform.anchoredPosition = local;
                        // Shrinks with distance, never below readable.
                        float size = Mathf.Lerp(54f, 30f, Mathf.InverseLerp(10f, 100f, sp.z)) * (1f + 0.12f * pulse);
                        skull.rectTransform.sizeDelta = new Vector2(size, size);
                        skull.color = Color.Lerp(Nemesis, Color.white, pulse * 0.3f);
                        named = sp.z < 40f;
                        if (named) tag.text = rider.DisplayName.ToUpper();
                    }
                }
                skull.enabled = show;
                tag.enabled = show && named;
            }
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)transform;

            // Edge glow (behind everything).
            _glow = MakeImage("EdgeGlow", _root, Ember, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _glow.sprite = MakeVignette();
            _glow.raycastTarget = false;
            _glow.color = new Color(1, 1, 1, 0);

            // Missed-checkpoint fade (D4.4), above the world, below the callouts.
            _fade = MakeImage("GateFade", _root, Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _fade.color = new Color(0, 0, 0, 0);


            // Mode panel, top-left.
            var mode = MakeImage("ModePanel", _root, Panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), Vector2.zero);
            mode.rectTransform.pivot = new Vector2(0, 1);
            mode.rectTransform.sizeDelta = new Vector2(460, 130);
            _modePanel = MakeText("ModeText", mode.rectTransform, "", 28, TextAnchor.UpperLeft, Color.white);
            Stretch(_modePanel.rectTransform, 18);

            // Showoff score bar under the mode panel: fill toward Gold, ticks at Bronze and Silver (D4.2).
            _showoffBar = MakeImage("ShowoffBar", _root, Panel, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Anchor(_showoffBar.rectTransform, new Vector2(0, 1), new Vector2(28, -166), new Vector2(460, 22), new Vector2(0, 1));
            _showoffFill = MakeImage("Fill", _showoffBar.rectTransform, Ember, Vector2.zero, new Vector2(0, 1), new Vector2(3, 3), new Vector2(-3, -3));
            _showoffFillRect = _showoffFill.rectTransform;
            _showoffBar.enabled = _showoffFill.enabled = false;

            // Score, top-right.
            _score = MakeText("Score", _root, "0", 54, TextAnchor.UpperRight, Color.white);
            Anchor(_score.rectTransform, new Vector2(1, 1), new Vector2(-32, -24), new Vector2(520, 70), new Vector2(1, 1));

            BuildBoostArc();
            BuildMeterColumn();
            BuildRadar();

            // Speed, bottom-left.
            _speed = MakeText("Speed", _root, "0", 96, TextAnchor.LowerLeft, Color.white);
            Anchor(_speed.rectTransform, new Vector2(0, 0), new Vector2(36, 54), new Vector2(300, 110), new Vector2(0, 0));
            var kmh = MakeText("Kmh", _root, "KM/H", 26, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.6f));
            Anchor(kmh.rectTransform, new Vector2(0, 0), new Vector2(40, 30), new Vector2(200, 30), new Vector2(0, 0));

            // Callout + results, centre.
            _callout = MakeText("Callout", _root, "", 72, TextAnchor.MiddleCenter, Color.white);
            Anchor(_callout.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1600, 220), new Vector2(0.5f, 0.5f));
            _callout.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            _taunt = MakeText("Taunt", _root, "", 34, TextAnchor.MiddleCenter, Color.white);
            Anchor(_taunt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1400, 60), new Vector2(0.5f, 0.5f));
            _taunt.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            _results = MakeText("Results", _root, "", 40, TextAnchor.MiddleCenter, Color.white);
            Anchor(_results.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1600, 260), new Vector2(0.5f, 0.5f));
            _results.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);

            // Full keymap lives in the Esc menu (SettingsMenu > CONTROLS). Top-centre: bottom-centre is the boost arc.
            _hint = MakeText("Hint", _root, "ESC  MENU & CONTROLS", 22, TextAnchor.UpperCenter, new Color(1, 1, 1, 0.75f));
            Anchor(_hint.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1200, 40), new Vector2(0.5f, 1));
        }

        /// <summary>
        /// Bottom-centre (D6.5): curved boost arc filling left to right over the top, a SUPERCHARGED flame border
        /// behind it, the state label inside, and the trick ticker (trick names, freshness badges, combo score and the
        /// live multiplier) directly above.
        /// </summary>
        void BuildBoostArc()
        {
            var anchor = new Vector2(0.5f, 0f);
            var pivot = new Vector2(0.5f, 0f);
            var size = new Vector2(BoostRadius * 2f, BoostRadius);

            _boostBorder = MakeImage("BoostBorder", _root, BoostGold, anchor, anchor, Vector2.zero, Vector2.zero);
            _boostBorder.sprite = HudSprites.HalfRing(0.2f);
            UseFire(_boostBorder);
            Anchor(_boostBorder.rectTransform, anchor, new Vector2(0, BoostY - 12f), size + new Vector2(24f, 12f), pivot);
            _boostBorder.enabled = false;

            var bg = MakeImage("BoostArcBg", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
            bg.sprite = HudSprites.HalfRing(0.15f);
            Anchor(bg.rectTransform, anchor, new Vector2(0, BoostY), size, pivot);

            _boostArc = MakeImage("BoostArc", _root, BoostCyan, anchor, anchor, Vector2.zero, Vector2.zero);
            _boostArc.sprite = HudSprites.HalfRing(0.15f);
            _boostArc.type = Image.Type.Filled;
            _boostArc.fillMethod = Image.FillMethod.Radial180;
            _boostArc.fillOrigin = (int)Image.Origin180.Bottom;
            _boostArc.fillClockwise = true;
            Anchor(_boostArc.rectTransform, anchor, new Vector2(0, BoostY), size, pivot);

            _boostLabel = MakeText("BoostLabel", _root, "BOOST", 30, TextAnchor.LowerCenter, Color.white);
            Anchor(_boostLabel.rectTransform, anchor, new Vector2(0, BoostY + 6f), new Vector2(240, 90), pivot);

            _ticker = MakeText("Ticker", _root, "", 30, TextAnchor.LowerCenter, Color.white);
            _ticker.supportRichText = true;
            Anchor(_ticker.rectTransform, anchor, new Vector2(0, BoostY + BoostRadius + 14f), new Vector2(1000, 260), pivot);
            _ticker.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
        }

        /// <summary>Right edge (D6.6): vertical course strip, start flag at the top, finish at the bottom.</summary>
        void BuildRadar()
        {
            var anchor = new Vector2(1, 0.5f);
            var strip = MakeImage("RadarStrip", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
            Anchor(strip.rectTransform, anchor, new Vector2(RadarX, 0), new Vector2(8, RadarH), new Vector2(0.5f, 0.5f));
            foreach (var (y, label) in new[] { (RadarH * 0.5f, "START"), (-RadarH * 0.5f, "FINISH") })
            {
                var tick = MakeImage("RadarEnd", _root, Color.white, anchor, anchor, Vector2.zero, Vector2.zero);
                Anchor(tick.rectTransform, anchor, new Vector2(RadarX, y), new Vector2(26, 3), new Vector2(0.5f, 0.5f));
                var text = MakeText("RadarLabel", _root, label, 16, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
                Anchor(text.rectTransform, anchor, new Vector2(RadarX, y + (y > 0 ? 16f : -16f)), new Vector2(80, 20), new Vector2(0.5f, 0.5f));
            }
            _radarPlayer = MakeImage("RadarPlayer", _root, Color.white, anchor, anchor, Vector2.zero, Vector2.zero);
            _radarPlayer.sprite = HudSprites.Dot;
            Anchor(_radarPlayer.rectTransform, anchor, new Vector2(RadarX, 0), new Vector2(24, 24), new Vector2(0.5f, 0.5f));
            _radarPlayer.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        }

        /// <summary>
        /// Right-hand column: I-G-N-I-T-E on a half circle with a flame behind each lit letter and a flame bridge
        /// across the word once complete (D6.9), then the combo and uber timers.
        /// </summary>
        void BuildMeterColumn()
        {
            var anchor = new Vector2(1, 0.5f);
            var mid = new Vector2(0.5f, 0.5f);

            // Flame bridge: a half ring through the letter centres, shown in IGNITE.
            var arcCentre = new Vector2(ColX, LettersY);
            _bridge = MakeImage("FlameBridge", _root, Ember, anchor, anchor, Vector2.zero, Vector2.zero);
            _bridge.sprite = HudSprites.HalfRing(0.4f);
            UseFire(_bridge);
            Anchor(_bridge.rectTransform, anchor, arcCentre + new Vector2(0, -LetterSize * 0.35f),
                   new Vector2((ArcRadius + LetterSize * 0.5f) * 2f, ArcRadius + LetterSize * 0.5f), new Vector2(0.5f, 0f));
            _bridge.enabled = false;

            // Letters on an upper half circle, I on the left through E on the right, rotated along the arc.
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Lerp(180f, 0f, i / 5f) * Mathf.Deg2Rad;
                var pos = arcCentre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ArcRadius;
                var flame = MakeImage($"Flame{i}", _root, Ember, anchor, anchor, Vector2.zero, Vector2.zero);
                flame.sprite = HudSprites.Flame;
                UseFire(flame);
                Anchor(flame.rectTransform, anchor, pos, new Vector2(LetterSize * 1.1f, LetterSize * 1.6f), new Vector2(0.5f, 0.3f));
                flame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                flame.enabled = false;
                _letterFlames[i] = flame;
                var cell = MakeImage($"Letter{i}", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
                Anchor(cell.rectTransform, anchor, pos, new Vector2(LetterSize, LetterSize), mid);
                cell.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                _letterBg[i] = cell;
                _letters[i] = MakeText($"Char{i}", cell.rectTransform, TrickSystem.IgniteWord[i].ToString(), 40, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.2f));
                Stretch(_letters[i].rectTransform);
            }

            _comboTimer = MakeTimer("ComboTimer", LettersY - 50f, Ice, out _comboTimerRect);
            _uberTimer = MakeTimer("UberTimer", LettersY - 66f, Color.white, out _uberTimerRect);
        }

        Image MakeTimer(string name, float y, Color color, out RectTransform fillRect)
        {
            var anchor = new Vector2(1, 0.5f);
            var bg = MakeImage(name + "Bg", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
            Anchor(bg.rectTransform, anchor, new Vector2(ColX, y), new Vector2(ColW * 3f, 10f), new Vector2(0.5f, 1f));
            var fill = MakeImage(name, bg.rectTransform, color, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fillRect = fill.rectTransform;
            return fill;
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.unscaledTime;
            bool ignite = Boost.IgniteActive;

            int speed = Mathf.RoundToInt(Board.SpeedKmh);
            if (speed != _lastSpeed)
            {
                _lastSpeed = speed;
                _speed.text = speed.ToString();
            }
            _speed.color = Boost.IsBoosting ? Ice : ignite ? Ember : Color.white;

            // Boost arc: cyan -> gold (SUPERCHARGED) -> plasma white-blue (IGNITE), D6.5.
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 12f);
            bool super = Boost.IsUberState && !ignite;
            _boostArc.fillAmount = ignite ? 1f : Boost.Meter;
            var arcColor = BoostColor(ignite, super);
            _boostArc.color = ignite ? Color.Lerp(arcColor, new Color(0.45f, 0.7f, 1f), pulse * 0.5f)
                            : super ? Color.Lerp(arcColor, Color.white, pulse * 0.35f) : arcColor;
            UpdateBoostBorder(t, ignite, super);
            int boostState = ignite ? 2 : super ? 1 : 0;
            int boostPct = Mathf.RoundToInt(Boost.Meter * 100f);
            if (boostState != _lastBoostState || boostPct != _lastBoostPct)
            {
                _lastBoostState = boostState;
                _lastBoostPct = boostPct;
                if (ignite) _boostLabel.text = "IGNITE\n<size=22>UNLIMITED</size>";
                else if (super) _boostLabel.text = $"{boostPct}\n<size=20>SUPERCHARGED  [TWEAK]</size>";
                else _boostLabel.text = $"{boostPct}\n<size=20>BOOST</size>";
            }
            _boostLabel.color = ignite ? BoostPlasma : super ? Color.Lerp(BoostGold, Color.white, pulse * 0.5f) : Color.white;

            // Letters.
            for (int i = 0; i < 6; i++)
            {
                bool lit = i < Tricks.LettersLit;
                _letterPop[i] = Mathf.MoveTowards(_letterPop[i], 0f, dt * 1.5f);
                float flicker = ignite ? 0.75f + 0.25f * Mathf.Sin(t * 9f + i) : 1f;
                _letters[i].color = lit ? Color.Lerp(new Color(1f, 0.85f, 0.4f), Color.white, _letterPop[i]) * flicker : new Color(1, 1, 1, 0.18f);
                _letterBg[i].color = lit ? Color.Lerp(Ember * 0.85f, Color.white, _letterPop[i] * 0.6f) : Panel;
                _letterBg[i].rectTransform.localScale = Vector3.one * (1f + _letterPop[i] * 0.3f);
                UpdateLetterFlame(i, lit, t);
            }
            UpdateBridge(ignite, t);

            // Trick ticker above the boost arc: at most two trick names (live trick included), badges, combo + multiplier.
            bool combo = Tricks.ComboScore > 0;
            if (!combo && Tricks.LiveTrickName.Length == 0) _tickerLines.Clear();
            int tickerSig = TickerSignature(combo);
            if (tickerSig != _lastTickerSig)
            {
                _lastTickerSig = tickerSig;
                _ticker.text = TickerText(combo);
            }
            _tickerPunch = Mathf.MoveTowards(_tickerPunch, 0f, dt * 2.2f);
            _boostPunch = Mathf.MoveTowards(_boostPunch, 0f, dt * 3.5f);
            _ticker.rectTransform.localScale = Vector3.one * PunchScale(_tickerPunch);
            _boostArc.rectTransform.localScale = Vector3.one * PunchScale(_boostPunch * 0.6f);
            _comboTimerRect.anchorMax = new Vector2(Tricks.ComboTimer01, 1f);
            _comboTimer.enabled = combo;
            _uberTimerRect.anchorMax = new Vector2(Boost.UberTimer01, 1f);
            _uberTimer.enabled = Boost.IsUberState;
            _uberTimer.color = ignite ? Ember : Color.Lerp(Ice, Color.white, pulse);

            _shownScore = Mathf.MoveTowards(_shownScore, Tricks.TotalScore, Mathf.Max(200f, Mathf.Abs(Tricks.TotalScore - _shownScore) * 4f) * dt);
            int shownScore = Mathf.RoundToInt(_shownScore);
            if (shownScore != _lastScore)
            {
                _lastScore = shownScore;
                _score.text = shownScore.ToString("N0");
            }

            // Mode panel.
            if (Game != null)
            {
                string head = Game.Mode == GameMode.WorldCircuit
                    ? $"WORLD CIRCUIT  {Game.TrackTitle}  ({Game.CircuitPoints} pts)\n"
                    : Game.Lan != null ? Game.Lan.Status + "\n" : "";
                string body = Game.ActiveRules switch
                {
                    GameMode.Race => RaceText(),
                    GameMode.Showoff => ShowoffText(),
                    _ => Freeride.HasMarker ? "FREERIDE   MARKER SET\nR: WARP   HOLD R: MOVE MARKER" : "FREERIDE\nHOLD R: SET MARKER   R: WARP",
                };
                _modeRefresh -= dt;
                if (_modeRefresh <= 0f)
                {
                    _modeRefresh = 0.1f;
                    _modePanel.text = head + body;
                }
                UpdateShowoffBar();
                _fade.color = new Color(0, 0, 0, Game.PlayerFade);

                if ((int)Game.State != _lastResultState)
                {
                    _lastResultState = (int)Game.State;
                    _results.text = Game.State == RunState.Finished ? Game.ResultText : "";
                }
                if (Game.State == RunState.Countdown)
                {
                    _callout.text = Game.WaitingForPeer ? "WAITING FOR\nPLAYER 2" : Mathf.CeilToInt(Game.Countdown).ToString();
                    _callout.color = Color.white;
                    _calloutTimer = 0.3f;
                }
            }

            // Callout fade.
            _calloutTimer -= dt;
            var c = _callout.color;
            c.a = Mathf.Clamp01(_calloutTimer * 3f);
            _callout.color = c;
            _callout.rectTransform.localScale = Vector3.one * (1f + Mathf.Clamp01(_calloutTimer - 0.8f) * 0.4f);

            // Edge glow.
            float glow = ignite ? 0.55f + 0.25f * Mathf.Sin(t * 7f) : Boost.IsBoosting ? 0.25f : 0f;
            var gc = ignite ? Ember : Ice;
            _glow.color = Color.Lerp(_glow.color, new Color(gc.r, gc.g, gc.b, glow), 1f - Mathf.Exp(-6f * dt));

            _tauntTimer -= dt;
            _taunt.enabled = _tauntTimer > 0f;
            UpdateRiderTags(t);
            UpdateRadar(t);

            _hintTimer -= dt;
            _hint.enabled = _hintTimer > 0f || Game == null || Game.State != RunState.Running;
        }

        int TickerSignature(bool combo)
        {
            int h = _tickerLines.Count * 31 + (combo ? 17 : 3);
            h = h * 31 + (Tricks.IsUbering ? 7 : 0);
            h = h * 31 + Tricks.ComboScore;
            h = h * 31 + Mathf.RoundToInt(Tricks.Multiplier * 10f);
            h = h * 31 + Hash(Tricks.LiveTrickName);
            foreach (var line in _tickerLines) h = h * 31 + Hash(line);
            return h;
        }

        static int Hash(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h;
            }
        }

        string TickerText(bool combo)
        {
            var sb = new System.Text.StringBuilder();
            bool live = Tricks.LiveTrickName.Length > 0;
            int shown = TickerHistoryShown(_tickerLines.Count, live);
            for (int i = _tickerLines.Count - shown; i < _tickerLines.Count; i++) sb.Append(_tickerLines[i]).Append('\n');
            if (live)
                sb.Append(Tricks.IsUbering ? $"<color=#ff7319><size=38>{Tricks.LiveTrickName}</size></color>\n"
                                           : $"<size=38>{Tricks.LiveTrickName}</size>\n");
            if (combo)
                sb.Append($"<color=#5fe0ff><size=40>{Tricks.ComboScore:N0}</size></color>   <color=#ff7319><size=60>x{Tricks.Multiplier:0.#}</size></color>");
            return sb.ToString().TrimEnd('\n');
        }

        // SUPERCHARGED: pulsing amber-white flame border (GDD §2.1). IGNITE: steady plasma glow.
        void UpdateBoostBorder(float t, bool ignite, bool super)
        {
            _boostBorder.enabled = ignite || super;
            if (!_boostBorder.enabled) return;
            float flick = 0.5f + 0.3f * Mathf.Sin(t * 23f) + 0.2f * Mathf.Sin(t * 37f + 1.3f);
            var c = ignite ? BoostPlasma : Color.Lerp(new Color(1f, 0.55f, 0.1f), Color.white, flick * 0.6f);
            c.a = ignite ? 0.55f + 0.15f * flick : 0.45f + 0.4f * flick;
            _boostBorder.color = c;
            _boostBorder.rectTransform.localScale = new Vector3(1f, 1f + 0.05f * flick, 1f);
        }

        // Lit letter: flame tongue behind it, flickering orange <-> cyan (GDD §7.1).
        void UpdateLetterFlame(int i, bool lit, float t)
        {
            var f = _letterFlames[i];
            f.enabled = lit;
            if (!lit) return;
            float n = Mathf.PerlinNoise(t * 4f, i * 3.7f);
            float hue = 0.5f + 0.5f * Mathf.Sin(t * 2.2f + i * 0.9f);
            var c = Color.Lerp(Ember, new Color(0.35f, 0.85f, 1f), hue * 0.45f);
            c.a = 0.55f + 0.35f * n + _letterPop[i] * 0.3f;
            f.color = c;
            f.rectTransform.localScale = new Vector3(0.9f + 0.2f * n, 0.8f + 0.5f * n + _letterPop[i] * 0.6f, 1f);
        }

        // IGNITE: flames bridge the whole word.
        void UpdateBridge(bool ignite, float t)
        {
            _bridge.enabled = ignite;
            if (!ignite) return;
            float n = Mathf.PerlinNoise(t * 3f, 0.5f);
            var c = Color.Lerp(Ember, new Color(1f, 0.85f, 0.3f), n);
            c.a = 0.45f + 0.35f * n;
            _bridge.color = c;
            _bridge.rectTransform.localScale = new Vector3(1f + 0.03f * n, 1f + 0.08f * n, 1f);
        }

        void Callout(string msg, float duration, Color color)
        {
            if (!GameSettings.Subtitles) return;
            _callout.text = msg;
            _callout.color = color;
            _calloutTimer = duration;
        }

        // ------------------------------------------------------------------ ui helpers
        static RectTransform MakeRect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Image MakeImage(string name, RectTransform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // Phase 7 fire (D6.9): the code-drawn flame/ring sprites become moving, eroding flames in the UI shader.
        static void UseFire(Image image)
        {
            var fire = FireMaterials.UI;
            if (fire != null) image.material = fire;
        }

        Text MakeText(string name, RectTransform parent, string text, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            ((RectTransform)go.transform).SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static void Stretch(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static Sprite MakeVignette()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x / (n - 1f) - 0.5f) * 2f;
                float dy = Mathf.Abs(y / (n - 1f) - 0.5f) * 2f;
                float d = Mathf.Max(dx, dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, d));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
