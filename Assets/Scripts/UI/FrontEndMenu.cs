using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Snowbound
{
    /// <summary>
    /// Greybox front end (DECISIONS D5.10): main menu, World Circuit tier map, rider + board select and unlock notices.
    /// IMGUI on purpose: placeholder until the Phase 6 presentation pass. Keyboard (arrows / WASD, Enter, Esc) and
    /// gamepad (D-pad / stick, Cross, Circle). Harness and LAN command lines skip straight to a track.
    /// </summary>
    public class FrontEndMenu : MonoBehaviour
    {
        /// <summary>True while the front end is up (the pause menu stays closed here).</summary>
        public static bool Active { get; private set; }
        /// <summary>On the main screen since an earlier frame: Esc there opens the pause/settings menu instead of "back".</summary>
        public static bool AtMain => Active && _mainScreen && Time.frameCount > _screenFrame;
        static bool _mainScreen = true;
        static int _screenFrame;

        enum Screen { Main, Circuit, Rider, Notice }
        static readonly string[] MainItems = { "WORLD CIRCUIT", "QUICK RACE", "SHOWOFF", "FREERIDE", "LAN 1V1", "QUIT" };
        static readonly string[] DirectArgs = { "-autopilot", "-checks", "-autoquit", "-shot", "-mode", "-track", "-lanpeer" };

        Screen _screen
        {
            get => _screenValue;
            set { _screenValue = value; _mainScreen = value == Screen.Main; _screenFrame = Time.frameCount; }
        }
        Screen _screenValue = Screen.Main;
        Screen _afterNotice = Screen.Main;
        int _main, _tier, _track, _rider, _board, _outfit;
        GameMode _startMode = GameMode.WorldCircuit;
        TrackDef _startTrack;
        int _startTier;
        float _stickRepeat;
        Vector2Int _prevStick;
        GameData _g;
        SaveData S => SaveGame.Data;

        GUIStyle _title, _item, _small, _box;
        Texture2D _white;

        void Awake()
        {
            _g = GameData.Instance;
            if (TryDirectStart()) { enabled = false; return; }
            Active = true;
            // Back from a circuit event: land on the tier map (after any unlock notices).
            bool fromCircuit = GameModeManager.PendingMode == GameMode.WorldCircuit && Session.Track != null;
            if (fromCircuit) FocusLatestTrack();
            _afterNotice = fromCircuit ? Screen.Circuit : Screen.Main;
            _screen = Progression.Pending.Count > 0 ? Screen.Notice : _afterNotice;
            var me = _g != null ? Session.PlayerRider(_g, S) : null;
            _rider = me != null ? Array.IndexOf(_g.Riders, me) : 0;
            _outfit = _g != null ? OutfitIndex(Outfits.Selected(_g, S)) : 0;
        }

        void OnDestroy() => Active = false;

        /// <summary>Harness / LAN runs have no one to drive menus: load the track (-track id, default the first) now.</summary>
        bool TryDirectStart()
        {
            var args = Environment.GetCommandLineArgs();
            bool direct = false;
            string trackId = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (Array.IndexOf(DirectArgs, args[i]) >= 0) direct = true;
                if (args[i] == "-track" && i + 1 < args.Length) trackId = args[i + 1];
            }
            if (!direct || _g == null || _g.Tiers.Length == 0) return false;
            int tier = 0;
            var track = trackId != null ? _g.Track(trackId, out tier, out _) : null;
            if (track == null) { track = _g.Tiers[0].Tracks[0]; tier = 0; }
            Session.Start(track, tier, GameModeManager.PendingMode);
            return true;
        }

        // ------------------------------------------------------------------ input
        void Update()
        {
            if (_g == null || SettingsMenu.IsOpen) return;
            var k = Keyboard.current;
            var pad = Gamepad.current;
            bool up = Pressed(k?.upArrowKey, k?.wKey, pad?.dpad.up);
            bool down = Pressed(k?.downArrowKey, k?.sKey, pad?.dpad.down);
            bool left = Pressed(k?.leftArrowKey, k?.aKey, pad?.dpad.left);
            bool right = Pressed(k?.rightArrowKey, k?.dKey, pad?.dpad.right);
            bool ok = Pressed(k?.enterKey, k?.spaceKey, pad?.buttonSouth);
            bool back = Pressed(k?.escapeKey, k?.backspaceKey, pad?.buttonEast);
            Stick(pad, ref up, ref down, ref left, ref right);

            switch (_screen)
            {
                case Screen.Main:
                    if (up) _main = (_main + MainItems.Length - 1) % MainItems.Length;
                    if (down) _main = (_main + 1) % MainItems.Length;
                    if (ok) ChooseMain(_main);
                    break;
                case Screen.Circuit:
                    if (up) _tier = Mathf.Max(0, _tier - 1);
                    if (down) _tier = Mathf.Min(_g.Tiers.Length - 1, _tier + 1);
                    _track = Mathf.Clamp(_track + (right ? 1 : 0) - (left ? 1 : 0), 0, _g.Tiers[_tier].Tracks.Length - 1);
                    if (ok && Progression.TrackOpen(_g, S, _tier, _track))
                        OpenRider(GameMode.WorldCircuit, _g.Tiers[_tier].Tracks[_track], _tier);
                    if (back) _screen = Screen.Main;
                    break;
                case Screen.Rider:
                    if (up) _rider = (_rider + _g.Riders.Length - 1) % _g.Riders.Length;
                    if (down) _rider = (_rider + 1) % _g.Riders.Length;
                    if (left) _board = NextOwnedBoard(-1);
                    if (right) _board = NextOwnedBoard(1);
                    if (Outfits.All.Length > 0)
                    {
                        if (Pressed(k?.qKey, pad?.leftShoulder)) _outfit = (_outfit + Outfits.All.Length - 1) % Outfits.All.Length;
                        if (Pressed(k?.eKey, pad?.rightShoulder)) _outfit = (_outfit + 1) % Outfits.All.Length;
                    }
                    if (ok && Progression.RiderPlayable(_g, S, _g.Riders[_rider])) Launch();
                    if (back) _screen = _startMode == GameMode.WorldCircuit ? Screen.Circuit : Screen.Main;
                    break;
                case Screen.Notice:
                    if (ok || back) { Progression.Pending.Clear(); _screen = _afterNotice; }
                    break;
            }
        }

        static bool Pressed(params UnityEngine.InputSystem.Controls.ButtonControl[] keys)
        {
            foreach (var key in keys) if (key != null && key.wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>Left stick as menu arrows, with a key-repeat delay.</summary>
        void Stick(Gamepad pad, ref bool up, ref bool down, ref bool left, ref bool right)
        {
            if (pad == null) return;
            Vector2 v = pad.leftStick.ReadValue();
            var dir = new Vector2Int(Mathf.Abs(v.x) > 0.6f ? (int)Mathf.Sign(v.x) : 0, Mathf.Abs(v.y) > 0.6f ? (int)Mathf.Sign(v.y) : 0);
            _stickRepeat -= Time.unscaledDeltaTime;
            bool fire = dir != Vector2Int.zero && (dir != _prevStick || _stickRepeat <= 0f);
            if (fire) _stickRepeat = dir != _prevStick ? 0.4f : 0.15f;
            _prevStick = dir;
            if (!fire) return;
            up |= dir.y > 0; down |= dir.y < 0; left |= dir.x < 0; right |= dir.x > 0;
        }

        void ChooseMain(int i)
        {
            var first = _g.Tiers[0].Tracks[0];
            switch (i)
            {
                case 0: _screen = Screen.Circuit; FocusLatestTrack(); break;
                case 1: OpenRider(GameMode.Race, first, 0); break;
                case 2: OpenRider(GameMode.Showoff, ShowoffTrack() ?? first, 0); break;
                case 3: OpenRider(GameMode.Freeride, first, 0); break;
                case 4: OpenRider(GameMode.Lan, first, 0); break;
                case 5: Application.Quit(); break;
            }
        }

        TrackDef ShowoffTrack()
        {
            foreach (var t in _g.Tiers[0].Tracks) if (t.Rules == GameMode.Showoff) return t;
            return null;
        }

        /// <summary>Cursor on the furthest open track, so "continue the circuit" is one press.</summary>
        void FocusLatestTrack()
        {
            for (int t = 0; t < _g.Tiers.Length; t++)
                for (int i = 0; i < _g.Tiers[t].Tracks.Length; i++)
                    if (Progression.TrackOpen(_g, S, t, i) && Progression.Best(S, _g.Tiers[t].Tracks[i].Id) == Medal.None)
                    { _tier = t; _track = i; return; }
        }

        void OpenRider(GameMode mode, TrackDef track, int tier)
        {
            _startMode = mode;
            _startTrack = track;
            _startTier = tier;
            var b = Session.PlayerBoard(_g, S);
            _board = Mathf.Max(0, Array.IndexOf(_g.Boards, b));
            _outfit = OutfitIndex(Outfits.Selected(_g, S));
            _screen = Screen.Rider;
        }

        int NextOwnedBoard(int step)
        {
            int n = _g.Boards.Length;
            for (int i = 1; i <= n; i++)
            {
                int j = ((_board + step * i) % n + n) % n;
                if (Progression.BoardOwned(_g, S, _g.Boards[j])) return j;
            }
            return _board;
        }

        void Launch()
        {
            S.SelectedRider = _g.Riders[_rider].Id;
            S.SelectedBoard = _g.Boards.Length > 0 ? _g.Boards[_board].Id : "";
            var fit = CurrentOutfit;
            S.SelectedOutfit = fit != null && Outfits.Owned(_g, S, fit) ? fit.Id : "";
            SaveGame.Save();
            Active = false;
            Session.Start(_startTrack, _startTier, _startMode);
        }

        // ------------------------------------------------------------------ drawing
        void OnGUI()
        {
            if (_g == null) { GUI.Label(new Rect(20, 20, 600, 40), "Resources/GameData.asset missing: run Snowbound > Build Greybox Scene"); return; }
            Styles();
            float u = UnityEngine.Screen.height / 1080f;
            var full = new Rect(0, 0, UnityEngine.Screen.width, UnityEngine.Screen.height);
            Fill(full, new Color(0.04f, 0.06f, 0.12f, 1f));
            GUI.Label(new Rect(80 * u, 50 * u, 1600 * u, 100 * u), "SNOWBOUND: IGNITE", _title);

            switch (_screen)
            {
                case Screen.Main: DrawMain(u); break;
                case Screen.Circuit: DrawCircuit(u); break;
                case Screen.Rider: DrawRider(u); break;
                case Screen.Notice: DrawNotice(u); break;
            }
            GUI.Label(new Rect(80 * u, UnityEngine.Screen.height - 70 * u, 1700 * u, 40 * u), Hint(), _small);
        }

        string Hint() => _screen switch
        {
            Screen.Main => "UP / DOWN select    ENTER / CROSS choose",
            Screen.Circuit => "ARROWS pick a track    ENTER choose    ESC / CIRCLE back",
            Screen.Rider => "UP / DOWN rider    LEFT / RIGHT board    Q / E outfit    ENTER ride    ESC / CIRCLE back",
            _ => "ENTER / CROSS continue",
        };

        void DrawMain(float u)
        {
            for (int i = 0; i < MainItems.Length; i++)
            {
                var r = new Rect(80 * u, (200 + i * 70) * u, 640 * u, 60 * u);
                if (Row(r, MainItems[i], i == _main)) { _main = i; ChooseMain(i); }
            }
            int pts = Progression.CircuitPoints(_g, S, 10);
            GUI.Label(new Rect(800 * u, 200 * u, 900 * u, 60 * u), $"CIRCUIT POINTS  {pts}", _item);
        }

        void DrawCircuit(float u)
        {
            GUI.Label(new Rect(80 * u, 140 * u, 1200 * u, 50 * u), $"WORLD CIRCUIT    {Progression.CircuitPoints(_g, S, 10)} PTS", _item);
            for (int t = 0; t < _g.Tiers.Length; t++)
            {
                var tier = _g.Tiers[t];
                bool open = Progression.TierOpen(_g, S, t);
                float y = (210 + t * 190) * u;
                string reward = TierReward(t);
                GUI.Label(new Rect(80 * u, y, 1700 * u, 44 * u),
                    $"TIER {t + 1}  {tier.Name.ToUpper()}{(open ? "" : "   LOCKED: BRONZE EVERY TRACK OF TIER " + t)}", _item);
                GUI.Label(new Rect(80 * u, y + 42 * u, 1700 * u, 30 * u),
                    (Progression.TierGold(_g, S, t) ? "GOLD COMPLETE: " : "GOLD ALL 3: ") + reward, _small);
                for (int i = 0; i < tier.Tracks.Length; i++)
                {
                    var tr = tier.Tracks[i];
                    bool trOpen = Progression.TrackOpen(_g, S, t, i);
                    var rec = S.Record(tr.Id);
                    string best = rec == null ? "" : tr.Rules == GameMode.Race ? $"  {rec.Time:0.0}s" : $"  {rec.Score:N0}";
                    string label = $"{tr.Name}\n{tr.Rules.ToString().ToUpper()}   {(trOpen ? GameModeManager.MedalText(Progression.Best(S, tr.Id)) + best : "LOCKED")}" +
                                   (tr.Placeholder ? "  (greybox)" : "");
                    var r = new Rect((80 + i * 560) * u, y + 78 * u, 540 * u, 96 * u);
                    if (Row(r, label, t == _tier && i == _track, trOpen))
                    {
                        _tier = t; _track = i;
                        if (trOpen) OpenRider(GameMode.WorldCircuit, tr, t);
                    }
                }
            }
        }

        string TierReward(int t)
        {
            var parts = new List<string>();
            foreach (var b in _g.Boards) if (b != null && b.RewardTier == t) parts.Add($"BOARD {b.DisplayName.ToUpper()}");
            foreach (var o in Outfits.All) if (o != null && o.RewardTier == t) parts.Add($"OUTFIT {o.DisplayName.ToUpper()}");
            foreach (var r in _g.Riders) if (r != null && r.ChallengerTier == t) parts.Add($"RIVAL {r.DisplayName.ToUpper()}");
            return parts.Count > 0 ? string.Join(" + ", parts) : "-";
        }

        void DrawRider(float u)
        {
            string what = _startMode == GameMode.WorldCircuit ? $"{_startTrack.Name.ToUpper()}  ({_startTrack.Rules.ToString().ToUpper()})" : _startMode.ToString().ToUpper();
            GUI.Label(new Rect(80 * u, 140 * u, 1600 * u, 50 * u), $"CHOOSE RIDER  -  {what}", _item);
            for (int i = 0; i < _g.Riders.Length; i++)
            {
                var def = _g.Riders[i];
                bool playable = Progression.RiderPlayable(_g, S, def);
                string state = playable ? "" : Progression.ChallengerActive(_g, S, def) ? "   BEAT IN A RACE" : $"   GOLD TIER {def.ChallengerTier + 1}";
                var r = new Rect(80 * u, (210 + i * 64) * u, 640 * u, 56 * u);
                if (Row(r, (playable || Progression.ChallengerActive(_g, S, def) ? def.DisplayName.ToUpper() : "???") + state, i == _rider, playable))
                {
                    _rider = i;
                    if (playable) Launch();
                }
                Fill(new Rect(r.x + 8 * u, r.y + 8 * u, 10 * u, r.height - 16 * u), def.Color);
            }

            var sel = _g.Riders[_rider];
            var board = _g.Boards.Length > 0 ? _g.Boards[_board] : null;
            float x = 820 * u, y = 210 * u;
            GUI.Label(new Rect(x, y, 900 * u, 50 * u), $"BOARD  <  {(board != null ? board.DisplayName.ToUpper() : "-")}  >", _item);
            if (board != null) GUI.Label(new Rect(x, y + 48 * u, 900 * u, 30 * u), BoardDelta(board), _small);

            var fit = CurrentOutfit;
            if (fit != null)
            {
                bool owned = Outfits.Owned(_g, S, fit);
                GUI.Label(new Rect(x, y + 96 * u, 960 * u, 50 * u), $"OUTFIT  <  {fit.DisplayName.ToUpper()}  >", _item);
                GUI.Label(new Rect(x, y + 144 * u, 960 * u, 30 * u),
                    owned ? "EQUIPPED" : $"LOCKED - GOLD TIER {fit.RewardTier + 1}", _small);
                FitSwatch(x + 500 * u, y + 102 * u, u, RiderOutfit.JacketColor(sel, fit));
                FitSwatch(x + 548 * u, y + 102 * u, u, fit.Pants);
                FitSwatch(x + 596 * u, y + 102 * u, u, RiderOutfit.HelmetColor(sel, fit));
                if (fit.Scarf) FitSwatch(x + 644 * u, y + 102 * u, u, fit.ScarfColor);
            }

            var stats = RiderStats.From(sel, board, RiderTuning.OrDefault(null));
            var p = stats.Points;
            StatBar(x, y + 200 * u, u, "SPEED", sel.Speed, p.Speed);
            StatBar(x, y + 260 * u, u, "EDGING", sel.Edging, p.Edging);
            StatBar(x, y + 320 * u, u, "TRICK", sel.Trick, p.Trick);
            StatBar(x, y + 380 * u, u, "TOUGHNESS", sel.Toughness, p.Toughness);
            GUI.Label(new Rect(x, y + 460 * u, 960 * u, 30 * u), "UBERS: " + string.Join(", ", sel.UberNames), _small);
            GUI.Label(new Rect(x, y + 494 * u, 960 * u, 30 * u), "IGNITE UBER: " + sel.IgniteUberName, _small);
        }

        OutfitDef CurrentOutfit => Outfits.All.Length == 0 ? null : Outfits.All[Mathf.Clamp(_outfit, 0, Outfits.All.Length - 1)];

        static int OutfitIndex(OutfitDef o) =>
            o == null || Outfits.All.Length == 0 ? 0 : Mathf.Max(0, Array.IndexOf(Outfits.All, o));

        void FitSwatch(float x, float y, float u, Color c)
        {
            Fill(new Rect(x, y, 36 * u, 36 * u), c);
            Fill(new Rect(x, y, 36 * u, 2 * u), new Color(1f, 1f, 1f, 0.5f));
        }

        static string BoardDelta(BoardDef b)
        {
            var parts = new List<string>();
            void Add(string n, int v) { if (v != 0) parts.Add($"{n} {(v > 0 ? "+" : "")}{v}"); }
            Add("SPEED", b.Speed); Add("EDGING", b.Edging); Add("TRICK", b.Trick); Add("TOUGHNESS", b.Toughness);
            return parts.Count > 0 ? string.Join("   ", parts) : "NO MODIFIERS";
        }

        void StatBar(float x, float y, float u, string name, int baseValue, int value)
        {
            GUI.Label(new Rect(x, y, 260 * u, 44 * u), name, _item);
            for (int i = 0; i < 10; i++)
            {
                Color c = i < Mathf.Min(baseValue, value) ? new Color(0.3f, 0.85f, 1f)
                        : i < value ? new Color(0.45f, 1f, 0.45f)
                        : i < baseValue ? new Color(1f, 0.35f, 0.3f)
                        : new Color(1f, 1f, 1f, 0.1f);
                Fill(new Rect(x + (280 + i * 50) * u, y + 8 * u, 42 * u, 28 * u), c);
            }
            GUI.Label(new Rect(x + 790 * u, y, 80 * u, 44 * u), value.ToString(), _item);
        }

        void DrawNotice(float u)
        {
            GUI.Label(new Rect(80 * u, 160 * u, 1600 * u, 50 * u), "UNLOCKED", _item);
            for (int i = 0; i < Progression.Pending.Count; i++)
                GUI.Label(new Rect(80 * u, (240 + i * 56) * u, 1700 * u, 50 * u), Progression.Pending[i], _item);
        }

        bool Row(Rect r, string text, bool selected, bool enabled = true)
        {
            Fill(r, selected ? new Color(1f, 0.45f, 0.1f, 0.4f) : new Color(1f, 1f, 1f, 0.06f));
            var old = GUI.color;
            GUI.color = enabled ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            bool clicked = GUI.Button(r, "  " + text, _item);
            GUI.color = old;
            return clicked;
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        void Styles()
        {
            int h = UnityEngine.Screen.height;
            if (_title != null && _box != null && _title.fontSize == Mathf.RoundToInt(64 * h / 1080f)) return;
            if (_white == null) { _white = new Texture2D(1, 1); _white.SetPixel(0, 0, Color.white); _white.Apply(); }
            float u = h / 1080f;
            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(64 * u), fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(1f, 0.55f, 0.15f);
            _item = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28 * u), alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _item.normal.textColor = Color.white;
            _item.hover.textColor = Color.white;
            _item.active.textColor = Color.white;
            _small = new GUIStyle(_item) { fontSize = Mathf.RoundToInt(20 * u) };
            _small.normal.textColor = new Color(0.75f, 0.82f, 0.95f);
            _box = new GUIStyle(GUI.skin.box);
            _title.font = _item.font = _small.font = GameFont.Display;
        }
    }
}
