using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Snowbound
{
    /// <summary>
    /// Builds and drives the uGUI HUD at runtime: speed, the right-hand meter column (I-G-N-I-T-E arc, boost label,
    /// vertical boost bar, combo and uber timers), trick/combo readout, mode panel, centre callouts, results and the
    /// IGNITE screen-edge glow. Read-only consumer of game systems.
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

        // Meter column, anchored right-middle (reference 1920x1080).
        const float ColX = -150f, BarW = 48f, BarH = 420f, ArcRadius = 100f, LetterSize = 56f;

        Font _font;
        RectTransform _root;
        Image[] _letterBg = new Image[6];
        Text[] _letters = new Text[6];
        float[] _letterPop = new float[6];
        Text _speed, _boostLabel, _trick, _combo, _mult, _score, _modePanel, _callout, _results, _hint, _taunt;
        readonly List<(RivalSystem rider, Text label)> _riderTags = new List<(RivalSystem, Text)>();
        float _tauntTimer;
        Image _boostFill, _boostBg, _comboTimer, _uberTimer, _glow, _fade, _showoffBar, _showoffFill;
        RectTransform _showoffFillRect;
        RectTransform _boostFillRect, _comboTimerRect, _uberTimerRect;
        float _calloutTimer, _hintTimer = 10f, _shownScore;

        void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();

            Tricks.OnTrickLanded += (n, p) => Callout($"{n}\n+{p:N0}", 1.4f, Color.white);
            Tricks.OnComboBanked += p => Callout($"COMBO  +{p:N0}", 1.2f, Ice);
            Tricks.OnComboLost += () => Callout("COMBO LOST", 1.2f, new Color(1f, 0.3f, 0.3f));
            Tricks.OnUberStarted += n => Callout($"UBER: {n.ToUpper()}", 0.9f, Ember);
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

            // Every AI rider: Nemesis tag over its head and trash talk aimed at the player (D3.11).
            foreach (var r in FindObjectsByType<RivalSystem>(FindObjectsInactive.Exclude))
            {
                if (r == Rival || r.IsPlayer) continue;
                r.OnTrashTalk += (target, line) => { if (target == Rival) Taunt(r, line); };
                var tag = MakeText($"Tag_{r.RiderId}", _root, "NEMESIS", 26, TextAnchor.LowerCenter, new Color(1f, 0.2f, 0.2f));
                Anchor(tag.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 40), new Vector2(0.5f, 0f));
                tag.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
                tag.enabled = false;
                _riderTags.Add((r, tag));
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

        /// <summary>Red NEMESIS tag over every AI whose grudge against the player is in the Nemesis tier.</summary>
        void UpdateRiderTags()
        {
            var cam = Camera.main;
            foreach (var (rider, tag) in _riderTags)
            {
                bool show = cam != null && rider != null && Rival != null && rider.TierAgainst(Rival) == GrudgeTier.Nemesis;
                if (show)
                {
                    Vector3 sp = cam.WorldToScreenPoint(rider.transform.position + Vector3.up * 2.2f);
                    Vector2 local = default;
                    show = sp.z > 0f && sp.z < 120f &&
                           RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out local);
                    if (show)
                    {
                        tag.rectTransform.anchoredPosition = local;
                        tag.text = sp.z < 40f ? $"NEMESIS\n{rider.DisplayName.ToUpper()}" : "NEMESIS";
                    }
                }
                tag.enabled = show;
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

            // Trick / combo, right-middle, left of the meter column.
            _trick = MakeText("Trick", _root, "", 38, TextAnchor.LowerRight, Color.white);
            Anchor(_trick.rectTransform, new Vector2(1, 0.5f), new Vector2(-300, 60), new Vector2(760, 100), new Vector2(1, 0));
            _combo = MakeText("Combo", _root, "", 44, TextAnchor.UpperRight, Ice);
            Anchor(_combo.rectTransform, new Vector2(1, 0.5f), new Vector2(-418, 50), new Vector2(520, 60), new Vector2(1, 1));
            _mult = MakeText("Multiplier", _root, "", 64, TextAnchor.UpperRight, Ember);
            Anchor(_mult.rectTransform, new Vector2(1, 0.5f), new Vector2(-300, 58), new Vector2(130, 80), new Vector2(1, 1));

            BuildMeterColumn();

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

            // Full keymap lives in the Esc menu (SettingsMenu > CONTROLS).
            _hint = MakeText("Hint", _root, "ESC  MENU & CONTROLS", 22, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.75f));
            Anchor(_hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1200, 70), new Vector2(0.5f, 0));
        }

        /// <summary>
        /// Right-hand column, top to bottom: I-G-N-I-T-E on a half circle, state label, vertical boost bar filling
        /// upwards, then the combo and uber timers at bar width.
        /// </summary>
        void BuildMeterColumn()
        {
            var anchor = new Vector2(1, 0.5f);
            var mid = new Vector2(0.5f, 0.5f);
            float barTop = BarH * 0.5f, barBottom = -BarH * 0.5f;

            // Letters on an upper half circle, I on the left through E on the right, rotated along the arc.
            var arcCentre = new Vector2(ColX, barTop + 80f);
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Lerp(180f, 0f, i / 5f) * Mathf.Deg2Rad;
                var pos = arcCentre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ArcRadius;
                var cell = MakeImage($"Letter{i}", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
                Anchor(cell.rectTransform, anchor, pos, new Vector2(LetterSize, LetterSize), mid);
                cell.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                _letterBg[i] = cell;
                _letters[i] = MakeText($"Char{i}", cell.rectTransform, TrickSystem.IgniteWord[i].ToString(), 40, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.2f));
                Stretch(_letters[i].rectTransform);
            }

            _boostLabel = MakeText("BoostLabel", _root, "BOOST", 24, TextAnchor.LowerCenter, Color.white);
            Anchor(_boostLabel.rectTransform, anchor, new Vector2(ColX, barTop + 12f), new Vector2(260, 60), new Vector2(0.5f, 0));

            _boostBg = MakeImage("BoostBg", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
            Anchor(_boostBg.rectTransform, anchor, new Vector2(ColX, 0f), new Vector2(BarW, BarH), mid);
            _boostFill = MakeImage("BoostFill", _boostBg.rectTransform, Ice, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            _boostFillRect = _boostFill.rectTransform;

            _comboTimer = MakeTimer("ComboTimer", barBottom - 10f, Ice, out _comboTimerRect);
            _uberTimer = MakeTimer("UberTimer", barBottom - 26f, Color.white, out _uberTimerRect);
        }

        Image MakeTimer(string name, float y, Color color, out RectTransform fillRect)
        {
            var anchor = new Vector2(1, 0.5f);
            var bg = MakeImage(name + "Bg", _root, Panel, anchor, anchor, Vector2.zero, Vector2.zero);
            Anchor(bg.rectTransform, anchor, new Vector2(ColX, y), new Vector2(BarW, 10f), new Vector2(0.5f, 1f));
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

            _speed.text = Mathf.RoundToInt(Board.SpeedKmh).ToString();
            _speed.color = Boost.IsBoosting ? Ice : ignite ? Ember : Color.white;

            // Boost meter.
            _boostFillRect.anchorMax = new Vector2(1f, Mathf.Max(0.001f, Boost.Meter));
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 12f);
            if (ignite)
            {
                _boostFill.color = Color.Lerp(Ember, new Color(1f, 0.9f, 0.3f), pulse);
                _boostLabel.text = "IGNITE\nUNLIMITED";
                _boostLabel.color = Ember;
            }
            else if (Boost.IsUberState)
            {
                _boostFill.color = Color.Lerp(Ice, Color.white, pulse);
                _boostLabel.text = $"UBER {Mathf.RoundToInt(Boost.Meter * 100f)}\n[U / Y]";
                _boostLabel.color = Color.Lerp(Ice, Color.white, pulse);
            }
            else
            {
                _boostFill.color = Ice;
                _boostLabel.text = $"BOOST\n{Mathf.RoundToInt(Boost.Meter * 100f)}";
                _boostLabel.color = Color.white;
            }

            // Letters.
            for (int i = 0; i < 6; i++)
            {
                bool lit = i < Tricks.LettersLit;
                _letterPop[i] = Mathf.MoveTowards(_letterPop[i], 0f, dt * 1.5f);
                float flicker = ignite ? 0.75f + 0.25f * Mathf.Sin(t * 9f + i) : 1f;
                _letters[i].color = lit ? Color.Lerp(new Color(1f, 0.85f, 0.4f), Color.white, _letterPop[i]) * flicker : new Color(1, 1, 1, 0.18f);
                _letterBg[i].color = lit ? Color.Lerp(Ember * 0.85f, Color.white, _letterPop[i] * 0.6f) : Panel;
                _letterBg[i].rectTransform.localScale = Vector3.one * (1f + _letterPop[i] * 0.3f);
            }

            // Trick + combo.
            _trick.text = Tricks.LiveTrickName;
            _trick.color = Tricks.IsUbering ? Ember : Color.white;
            bool combo = Tricks.ComboScore > 0;
            _combo.text = combo ? Tricks.ComboScore.ToString("N0") : "";
            _mult.text = combo ? $"x{Tricks.Multiplier:0.#}" : "";
            _comboTimerRect.anchorMax = new Vector2(Tricks.ComboTimer01, 1f);
            _comboTimer.enabled = combo;
            _uberTimerRect.anchorMax = new Vector2(Boost.UberTimer01, 1f);
            _uberTimer.enabled = Boost.IsUberState;
            _uberTimer.color = ignite ? Ember : Color.Lerp(Ice, Color.white, pulse);

            _shownScore = Mathf.MoveTowards(_shownScore, Tricks.TotalScore, Mathf.Max(200f, Mathf.Abs(Tricks.TotalScore - _shownScore) * 4f) * dt);
            _score.text = Mathf.RoundToInt(_shownScore).ToString("N0");

            // Mode panel.
            if (Game != null)
            {
                string head = Game.Mode == GameMode.WorldCircuit
                    ? $"WORLD CIRCUIT  {Game.CircuitEventIndex + 1}/{Game.CircuitEventCount}  ({Game.CircuitPoints} pts)\n"
                    : Game.Lan != null ? Game.Lan.Status + "\n" : "";
                string body = Game.ActiveRules switch
                {
                    GameMode.Race => Game.GateCount > 0
                        ? $"RACE   POS {Game.PlayerPosition}/{Game.RiderCount}\nTIME {Game.RunTime:0.00}   GATE {Game.PlayerGatesPassed}/{Game.GateCount}"
                        : $"RACE   POS {Game.PlayerPosition}/{Game.RiderCount}\nTIME {Game.RunTime:0.00}",
                    GameMode.Showoff => ShowoffText(),
                    _ => Freeride.HasMarker ? "FREERIDE   MARKER SET\nR: WARP   HOLD R: MOVE MARKER" : "FREERIDE\nHOLD R: SET MARKER   R: WARP",
                };
                _modePanel.text = head + body;
                UpdateShowoffBar();
                _fade.color = new Color(0, 0, 0, Game.PlayerFade);

                _results.text = Game.State == RunState.Finished ? Game.ResultText : "";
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
            UpdateRiderTags();

            _hintTimer -= dt;
            _hint.enabled = _hintTimer > 0f || Game == null || Game.State != RunState.Running;
        }

        void Callout(string msg, float duration, Color color)
        {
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
