using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace Snowbound
{
    /// <summary>
    /// Esc pause menu: vsync, frame cap, graphics quality, audio (mix page), controls (keymap page), resume, quit. Spawns itself after the first scene load and
    /// survives scene reloads. Pauses time and disables player input while open.
    /// Keyboard: Up/Down (or W/S) select, Left/Right (or A/D) change, Enter activates, Esc closes. Mouse works too.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        static readonly Color Ember = new Color(1f, 0.45f, 0.1f);
        static readonly Color Panel = new Color(0.04f, 0.06f, 0.12f, 0.92f);
        static readonly Color Row = new Color(1f, 1f, 1f, 0.06f);
        static readonly Color RowSelected = new Color(1f, 0.45f, 0.1f, 0.35f);

        enum Item
        {
            VSync, FpsCap, Quality, Display, Audio, Camera, Accessibility, Controls, Remap, ResetRivalries, Resume,
            Restart, NextMode, MainMenu, Quit,
            // display page
            Fullscreen, Resolution,
            // audio page
            Volume, Music, MusicVolume, MixMusic, MixSfx, MixWind, MixFoley, RiderVolume, RivalVolume,
            // camera / accessibility pages
            Fov, Shake, ReducedMotion, Colorblind, Subtitles,
            Back,
        }

        static readonly Item[] MainItems =
        {
            Item.Display, Item.Audio, Item.Camera, Item.Accessibility, Item.Controls, Item.Remap, Item.ResetRivalries,
            Item.Resume, Item.Restart, Item.NextMode, Item.MainMenu, Item.Quit,
        };
        static readonly Item[] DisplayItems =
            { Item.Fullscreen, Item.Resolution, Item.VSync, Item.FpsCap, Item.Quality, Item.Back };
        static readonly Item[] AudioItems =
        {
            Item.Volume, Item.Music, Item.MusicVolume, Item.MixMusic, Item.MixSfx, Item.MixWind, Item.MixFoley,
            Item.RiderVolume, Item.RivalVolume, Item.Back,
        };
        static readonly Item[] CameraItems = { Item.Fov, Item.Shake, Item.Back };
        static readonly Item[] AccessibilityItems = { Item.ReducedMotion, Item.Colorblind, Item.Subtitles, Item.Back };

        static bool IsValue(Item i) => i is Item.VSync or Item.FpsCap or Item.Quality or Item.Volume or Item.Music
            or Item.MusicVolume or Item.MixMusic or Item.MixSfx or Item.MixWind or Item.MixFoley
            or Item.RiderVolume or Item.RivalVolume or Item.Fullscreen or Item.Resolution or Item.Fov or Item.Shake
            or Item.ReducedMotion or Item.Colorblind or Item.Subtitles;

        public static bool IsOpen { get; private set; }

        Font _font;
        GameObject _panel, _mainBox, _audioBox, _displayBox, _cameraBox, _a11yBox, _controlsBox, _remapBox;
        readonly System.Collections.Generic.Dictionary<Item, Image> _rowBg = new();
        readonly System.Collections.Generic.Dictionary<Item, Text> _rowValue = new();
        Item[] _items = MainItems; // rows of the page shown
        Item _parentItem = Item.Display;
        int _selected;
        // Remap page state.
        int _remapIndex, _remapColumn;
        bool _capturing;
        Text[,] _remapCells;
        readonly System.Collections.Generic.List<Image> _remapRows = new();
        IDisposable _anyButtonSub;
        InputAction _toggle, _up, _down, _left, _right, _submit, _back;
        PlayerInputSource[] _pausedInputs = Array.Empty<PlayerInputSource>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (Application.isBatchMode) return;
            var go = new GameObject("SettingsMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<SettingsMenu>();
        }

        void Awake()
        {
            _font = GameFont.Display;
            _toggle = Button("<Keyboard>/escape", "<Gamepad>/select", "<Gamepad>/start"); // D4.6: Select / Start open the menu
            _up = Button("<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            _down = Button("<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            _left = Button("<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            _right = Button("<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            _submit = Button("<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _back = Button("<Gamepad>/buttonEast");
            _toggle.Enable();
            Build();
            _panel.SetActive(false);
            _anyButtonSub = InputSystem.onAnyButtonPress.Call(OnAnyButtonPress);
        }

        static InputAction Button(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            return a;
        }

        InputAction[] NavActions() => new[] { _up, _down, _left, _right, _submit, _back };

        void OnDestroy()
        {
            _anyButtonSub?.Dispose();
            if (IsOpen) Close();
            _toggle.Dispose();
            foreach (var a in NavActions()) a.Dispose();
        }

        // ------------------------------------------------------------------ open / close
        void Open()
        {
            IsOpen = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            _pausedInputs = FindObjectsByType<PlayerInputSource>(FindObjectsInactive.Exclude);
            foreach (var p in _pausedInputs) p.enabled = false;
            foreach (var a in NavActions()) a.Enable();
            ShowPage(MainItems);
            _panel.SetActive(true);
            Refresh();
        }

        void Close()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            foreach (var p in _pausedInputs) if (p != null) p.enabled = true;
            _pausedInputs = Array.Empty<PlayerInputSource>();
            foreach (var a in NavActions()) a.Disable();
            _panel.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void Update()
        {
            bool controlsShown = IsOpen && _controlsBox.activeSelf;
            bool remapShown = IsOpen && _remapBox.activeSelf;
            bool subPage = IsOpen && _items != MainItems;
            // Front end: Esc is "back" there; the pause menu only opens from its main screen.
            if (_toggle.WasPressedThisFrame() && !(!IsOpen && FrontEndMenu.Active && !FrontEndMenu.AtMain))
            {
                if (controlsShown) ShowControls(false);
                else if (remapShown) { CancelCapture(); ShowPage(MainItems, Item.Remap); }
                else if (subPage) ShowPage(MainItems, _parentItem);
                else if (IsOpen) Close();
                else Open();
                return;
            }
            if (!IsOpen) return;
            if (remapShown)
            {
                if (_capturing)
                {
                    if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CancelCapture();
                    return;
                }
                if (_back.WasPressedThisFrame()) { ShowPage(MainItems, Item.Remap); return; }
                if (_up.WasPressedThisFrame()) SelectRemap(_remapIndex - 1);
                if (_down.WasPressedThisFrame()) SelectRemap(_remapIndex + 1);
                if (_left.WasPressedThisFrame()) { _remapColumn = 0; RefreshRemap(); }
                if (_right.WasPressedThisFrame()) { _remapColumn = 1; RefreshRemap(); }
                if (_submit.WasPressedThisFrame()) StartCapture();
                return;
            }
            if (controlsShown)
            {
                if (_back.WasPressedThisFrame() || _submit.WasPressedThisFrame()) ShowControls(false);
                return;
            }
            if (_back.WasPressedThisFrame())
            {
                if (subPage) ShowPage(MainItems, _parentItem);
                else Close();
                return;
            }
            if (_up.WasPressedThisFrame()) Select(_selected - 1);
            if (_down.WasPressedThisFrame()) Select(_selected + 1);
            if (_left.WasPressedThisFrame()) Change(_items[_selected], -1);
            if (_right.WasPressedThisFrame()) Change(_items[_selected], +1);
            if (_submit.WasPressedThisFrame()) Activate(_items[_selected]);
        }

        void ShowControls(bool show)
        {
            _controlsBox.SetActive(show);
            _mainBox.SetActive(!show);
            _audioBox.SetActive(false);
            _displayBox.SetActive(false);
            _cameraBox.SetActive(false);
            _a11yBox.SetActive(false);
            if (_remapBox != null) _remapBox.SetActive(false);
            _items = MainItems;
            Deselect();
        }

        void ShowPage(Item[] items, Item select = Item.VSync)
        {
            _items = items;
            _controlsBox.SetActive(false);
            if (_remapBox != null) _remapBox.SetActive(false);
            _mainBox.SetActive(items == MainItems);
            _displayBox.SetActive(items == DisplayItems);
            _audioBox.SetActive(items == AudioItems);
            _cameraBox.SetActive(items == CameraItems);
            _a11yBox.SetActive(items == AccessibilityItems);
            _parentItem = items == DisplayItems ? Item.Display
                : items == AudioItems ? Item.Audio
                : items == CameraItems ? Item.Camera
                : items == AccessibilityItems ? Item.Accessibility : Item.Display;
            _selected = Mathf.Max(0, Array.IndexOf(items, select));
            _items = items;
            Deselect();
            Refresh();
        }

        // ------------------------------------------------------------------ remap page
        void SelectRemap(int i)
        {
            _remapIndex = (i + InputBindings.Count) % InputBindings.Count;
            RefreshRemap();
        }

        void StartCapture()
        {
            _capturing = true;
            RefreshRemap();
        }

        void CancelCapture()
        {
            _capturing = false;
            RefreshRemap();
        }

        void OnAnyButtonPress(InputControl control)
        {
            if (!_capturing || !IsOpen || _remapBox == null || !_remapBox.activeSelf) return;
            string path = null;
            if (control.device is Keyboard) path = "<Keyboard>/" + control.name;
            else if (control.device is Gamepad)
            {
                string p = control.path;
                int idx = p.IndexOf("/Gamepad/", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) path = "<Gamepad>/" + p.Substring(idx + "/Gamepad/".Length);
            }
            if (path == null) return;
            var action = InputBindings.Actions[_remapIndex];
            if (_remapColumn == 0)
            {
                if (path.StartsWith("<Keyboard>/")) InputBindings.SetKey(action, path);
            }
            else if (path.StartsWith("<Gamepad>/")) InputBindings.SetPad(action, path);
            _capturing = false;
            foreach (var p in FindObjectsByType<PlayerInputSource>(FindObjectsInactive.Exclude)) p.ReloadBindings();
            RefreshRemap();
        }

        void Select(int i)
        {
            _selected = (i + _items.Length) % _items.Length;
            Refresh();
        }

        // ------------------------------------------------------------------ actions
        void Change(Item item, int dir)
        {
            switch (item)
            {
                case Item.VSync:
                    GameSettings.SetVSync(!GameSettings.VSync);
                    break;
                case Item.FpsCap:
                {
                    var opts = GameSettings.FpsOptions;
                    int i = Array.IndexOf(opts, GameSettings.FpsCap);
                    if (i < 0) i = Array.IndexOf(opts, FramePacing.DefaultCap);
                    GameSettings.SetFpsCap(opts[Mathf.Clamp(i + dir, 0, opts.Length - 1)]);
                    break;
                }
                case Item.Quality:
                    GameSettings.SetQuality(Mathf.Clamp(GameSettings.Quality + dir, 0, GameSettings.QualityCount - 1));
                    break;
                case Item.Fullscreen:
                    GameSettings.SetFullscreen(!GameSettings.Fullscreen);
                    break;
                case Item.Resolution:
                    GameSettings.SetResolution(GameSettings.ResolutionIndex + dir);
                    break;
                case Item.Fov:
                    GameSettings.SetCameraFov(GameSettings.CameraFov + dir * 5f);
                    break;
                case Item.Shake:
                    GameSettings.SetCameraShake(GameSettings.CameraShake + dir * 10);
                    break;
                case Item.ReducedMotion:
                    GameSettings.SetReducedMotion(!GameSettings.ReducedMotion);
                    break;
                case Item.Colorblind:
                    GameSettings.SetColorblind(!GameSettings.Colorblind);
                    break;
                case Item.Subtitles:
                    GameSettings.SetSubtitles(!GameSettings.Subtitles);
                    break;
                case Item.Volume:
                    GameSettings.SetVolume(GameSettings.Volume + dir);
                    break;
                case Item.Music:
                    GameSettings.SetMusicOn(!GameSettings.MusicOn);
                    break;
                case Item.MusicVolume: Step(GameSettings.Channel.Music, dir); break;
                case Item.RiderVolume: Step(GameSettings.Channel.Rider, dir); break;
                case Item.RivalVolume: Step(GameSettings.Channel.Rivals, dir); break;
                case Item.MixMusic: StepMix(GameSettings.MixGroup.Music, dir); break;
                case Item.MixSfx: StepMix(GameSettings.MixGroup.Sfx, dir); break;
                case Item.MixWind: StepMix(GameSettings.MixGroup.Wind, dir); break;
                case Item.MixFoley: StepMix(GameSettings.MixGroup.Foley, dir); break;
            }
            Refresh();
        }

        static void Step(GameSettings.Channel c, int dir) =>
            GameSettings.SetChannelVolume(c, GameSettings.ChannelVolume(c) + dir);

        static void StepMix(GameSettings.MixGroup g, int dir) =>
            GameSettings.SetMixVolume(g, GameSettings.MixVolume(g) + dir);

        static string Percent(int step) => step == 0 ? "MUTE" : $"{step * 100 / GameSettings.VolumeSteps}%";

        void Activate(Item item)
        {
            switch (item)
            {
                case Item.Display: ShowPage(DisplayItems, Item.Fullscreen); break;
                case Item.Audio: ShowPage(AudioItems, Item.Volume); break;
                case Item.Camera: ShowPage(CameraItems, Item.Fov); break;
                case Item.Accessibility: ShowPage(AccessibilityItems, Item.ReducedMotion); break;
                case Item.Remap: ShowRemap(); break;
                case Item.Back: ShowPage(MainItems, _parentItem); break;
                case Item.Controls: ShowControls(true); break;
                case Item.ResetRivalries: GrudgeStore.Reset(); break; // D3.9
                case Item.Resume: Close(); break;
                case Item.Restart: Close(); GameModeManager.Instance?.RequestRestart(); break;
                case Item.NextMode: Close(); GameModeManager.Instance?.RequestNextMode(); break;
                case Item.MainMenu: Close(); Session.ToFrontEnd(); break; // D5.10
                case Item.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
                default: Change(item, +1); break;
            }
        }

        void Refresh()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                _rowBg[item].color = i == _selected ? RowSelected : Row;
                if (!_rowValue.TryGetValue(item, out var value)) continue;
                value.text = item switch
                {
                    Item.VSync => GameSettings.VSync ? "ON" : "OFF",
                    Item.FpsCap => GameSettings.VSync ? $"{GameSettings.FpsCap}  (VSYNC ON)" : GameSettings.FpsCap.ToString(),
                    Item.Quality => GameSettings.QualityName(GameSettings.Quality),
                    Item.Fullscreen => GameSettings.Fullscreen ? "FULLSCREEN" : "WINDOWED",
                    Item.Resolution => GameSettings.ResolutionLabel,
                    Item.Fov => $"{GameSettings.CameraFov:0}°",
                    Item.Shake => Percent(GameSettings.CameraShake),
                    Item.ReducedMotion => GameSettings.ReducedMotion ? "ON" : "OFF",
                    Item.Colorblind => GameSettings.Colorblind ? "ON" : "OFF",
                    Item.Subtitles => GameSettings.Subtitles ? "ON" : "OFF",
                    Item.Volume => Percent(GameSettings.Volume),
                    Item.Music => GameSettings.MusicOn ? "ON" : "OFF",
                    Item.MusicVolume => Percent(GameSettings.ChannelVolume(GameSettings.Channel.Music)),
                    Item.MixMusic => Percent(GameSettings.MixVolume(GameSettings.MixGroup.Music)),
                    Item.MixSfx => Percent(GameSettings.MixVolume(GameSettings.MixGroup.Sfx)),
                    Item.MixWind => Percent(GameSettings.MixVolume(GameSettings.MixGroup.Wind)),
                    Item.MixFoley => Percent(GameSettings.MixVolume(GameSettings.MixGroup.Foley)),
                    Item.RiderVolume => Percent(GameSettings.ChannelVolume(GameSettings.Channel.Rider)),
                    Item.RivalVolume => Percent(GameSettings.ChannelVolume(GameSettings.Channel.Rivals)),
                    _ => "",
                };
                bool dimmed = (item == Item.FpsCap && GameSettings.VSync) || (item == Item.MusicVolume && !GameSettings.MusicOn);
                value.color = dimmed ? new Color(1, 1, 1, 0.45f) : Color.white;
            }
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            var root = (RectTransform)transform;

            // Full-screen dim; blocks clicks to anything behind.
            var dim = NewImage("Menu", root, new Color(0, 0, 0, 0.55f));
            dim.raycastTarget = true;
            Stretch(dim.rectTransform);
            _panel = dim.gameObject;

            _mainBox = BuildPage(dim.rectTransform, "PAUSED", MainItems,
                "UP/DOWN select · LEFT/RIGHT change · ENTER confirm · ESC resume");
            _displayBox = BuildPage(dim.rectTransform, "DISPLAY", DisplayItems,
                "UP/DOWN select · LEFT/RIGHT change · ESC / B back");
            _displayBox.SetActive(false);
            _audioBox = BuildPage(dim.rectTransform, "AUDIO", AudioItems,
                "UP/DOWN select · LEFT/RIGHT change · ESC / B back");
            _audioBox.SetActive(false);
            _cameraBox = BuildPage(dim.rectTransform, "CAMERA", CameraItems,
                "UP/DOWN select · LEFT/RIGHT change · ESC / B back");
            _cameraBox.SetActive(false);
            _a11yBox = BuildPage(dim.rectTransform, "ACCESSIBILITY", AccessibilityItems,
                "UP/DOWN select · LEFT/RIGHT change · ESC / B back");
            _a11yBox.SetActive(false);

            BuildControls(dim.rectTransform);
            BuildRemap(dim.rectTransform);
        }

        GameObject BuildPage(RectTransform parent, string heading, Item[] items, string hintText)
        {
            const float rowH = 60f, gap = 8f, width = 760f;
            float height = 150f + items.Length * (rowH + gap) + 70f;
            var box = NewImage(heading, parent, Panel);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));

            var title = NewText("Title", box.rectTransform, heading, 64, TextAnchor.MiddleCenter, Ember);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(width, 90));

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                int index = i;
                float y = -150f - i * (rowH + gap) - rowH / 2f;
                var bg = NewImage(item.ToString(), box.rectTransform, Row);
                bg.raycastTarget = true;
                Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(width - 80f, rowH));
                _rowBg[item] = bg;

                bool isValue = IsValue(item);
                string label = item switch
                {
                    Item.VSync => "VSYNC",
                    Item.FpsCap => "FRAME CAP",
                    Item.Quality => "GRAPHICS",
                    Item.Display => "DISPLAY",
                    Item.Audio => "AUDIO",
                    Item.Camera => "CAMERA",
                    Item.Accessibility => "ACCESSIBILITY",
                    Item.Remap => "REMAP CONTROLS",
                    Item.Fullscreen => "WINDOW MODE",
                    Item.Resolution => "RESOLUTION",
                    Item.Fov => "FIELD OF VIEW",
                    Item.Shake => "LANDING SHAKE",
                    Item.ReducedMotion => "REDUCED MOTION",
                    Item.Colorblind => "COLORBLIND PALETTE",
                    Item.Subtitles => "CALLOUT SUBTITLES",
                    Item.Volume => "MASTER",
                    Item.Music => "MUSIC",
                    Item.MusicVolume => "MUSIC LEVEL",
                    Item.MixMusic => "MIXER: MUSIC",
                    Item.MixSfx => "MIXER: SFX",
                    Item.MixWind => "MIXER: WIND",
                    Item.MixFoley => "MIXER: FOLEY",
                    Item.RiderVolume => "YOUR RIDER",
                    Item.RivalVolume => "OPPONENTS",
                    Item.Back => "BACK",
                    Item.Controls => "CONTROLS",
                    Item.ResetRivalries => "RESET RIVALRIES",
                    Item.Resume => "RESUME",
                    Item.Restart => "RESTART RUN",
                    Item.NextMode => "NEXT MODE",
                    Item.MainMenu => "MAIN MENU",
                    _ => "QUIT GAME",
                };
                var labelText = NewText("Label", bg.rectTransform, label, 34, isValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, Color.white);
                Stretch(labelText.rectTransform, 28f);

                var rowButton = bg.gameObject.AddComponent<Button>();
                rowButton.transition = Selectable.Transition.None;
                rowButton.navigation = new Navigation { mode = Navigation.Mode.None };
                rowButton.onClick.AddListener(() => { Select(index); Activate(item); Deselect(); });

                if (!isValue) continue;
                _rowValue[item] = NewText("Value", bg.rectTransform, "", 34, TextAnchor.MiddleCenter, Color.white);
                Place(_rowValue[item].rectTransform, new Vector2(1f, 0.5f), new Vector2(-190, 0), new Vector2(260, rowH));
                ArrowButton(bg.rectTransform, "<", new Vector2(-340, 0), () => { Select(index); Change(item, -1); });
                ArrowButton(bg.rectTransform, ">", new Vector2(-40, 0), () => { Select(index); Change(item, +1); });
            }

            var hint = NewText("Hint", box.rectTransform, hintText, 22, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(width, 40));
            return box.gameObject;
        }

        // Keymap page. Keep in sync with PlayerInputSource bindings.
        static readonly string[,] Keymap =
        {
            { "STEER", "A / D  or  LEFT / RIGHT", "L-STICK" },
            { "TUCK / BRAKE", "W / S  or  UP / DOWN", "L-STICK UP / DOWN" },
            { "JUMP (hold, release at full crouch)", "SPACE", "A / CROSS" },
            { "SPIN / FLIP (holding jump / in air)", "W A S D", "D-PAD  or  L-STICK" },
            { "BOOST (on the ground)", "LEFT SHIFT", "X / SQUARE" },
            { "GRAB (+ direction)", "J", "" },
            { "MELON / INDY", "J + A / D", "LB / L1  ,  RB / R1" },
            { "TAILGRAB / NOSEGRAB", "J + S / W", "LT / L2  ,  RT / R2" },
            { "METHOD / DOUBLE HEELGRAB", "J", "L1 + R1  ,  L2 + R2" },
            { "TWEAK (while grabbing)", "K", "X / SQUARE (in the air)" },
            { "UBER (in Uber State)", "U  or  K (in air)", "SQUARE (in air)" },
            { "PRESS NOSE / TAIL", "I / M", "R-STICK UP / DOWN" },
            { "SHOVE (hold = heavy)", "Q / E", "B / CIRCLE + L-STICK" },
            { "RESTART  (FREERIDE: TAP WARP, HOLD SET MARKER)", "R", "Y / TRIANGLE" },
            { "NEXT MODE", "TAB", "PAUSE MENU" },
            { "PAUSE MENU", "ESC", "VIEW / OPTIONS" },
        };

        void BuildControls(RectTransform parent)
        {
            int rows = Keymap.GetLength(0);
            const float rowH = 42f, width = 1380f, top = 200f;
            float height = top + rows * rowH + 90f;
            var box = NewImage("Controls", parent, Panel);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            _controlsBox = box.gameObject;
            _controlsBox.SetActive(false);

            var title = NewText("Title", box.rectTransform, "CONTROLS", 64, TextAnchor.MiddleCenter, Ember);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(width, 90));

            // Column x-centres relative to the box centre: action | keyboard | gamepad.
            float[] colX = { -390f, 140f, 470f };
            float[] colW = { 520f, 320f, 340f };
            TextAnchor[] colAlign = { TextAnchor.MiddleLeft, TextAnchor.MiddleCenter, TextAnchor.MiddleCenter };

            string[] header = { "ACTION", "KEYBOARD", "GAMEPAD" };
            for (int c = 0; c < 3; c++)
            {
                var h = NewText("Header", box.rectTransform, header[c], 26, colAlign[c], Ember);
                Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(colX[c], -top + 30f), new Vector2(colW[c], rowH));
            }

            for (int r = 0; r < rows; r++)
            {
                float y = -top - r * rowH - rowH / 2f;
                if (r % 2 == 0)
                {
                    var stripe = NewImage("Row", box.rectTransform, Row);
                    Place(stripe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(width - 80f, rowH));
                }
                for (int c = 0; c < 3; c++)
                {
                    var t = NewText("Cell", box.rectTransform, Keymap[r, c], c == 0 ? 26 : 28, colAlign[c],
                        c == 0 ? new Color(1, 1, 1, 0.8f) : Color.white);
                    Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(colX[c], y), new Vector2(colW[c], rowH));
                }
            }

            var back = NewImage("Back", box.rectTransform, RowSelected);
            back.raycastTarget = true;
            Place(back.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(360, 56));
            var backText = NewText("Label", back.rectTransform, "BACK", 30, TextAnchor.MiddleCenter, Color.white);
            Stretch(backText.rectTransform);
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.transition = Selectable.Transition.None;
            backButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backButton.onClick.AddListener(() => ShowControls(false));

            var hint = NewText("Hint", box.rectTransform, "ESC / ENTER / B back", 22, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-180, 50), new Vector2(320, 40));
        }

        // ------------------------------------------------------------------ remap page (Phase 8)
        void ShowRemap()
        {
            _mainBox.SetActive(false);
            _displayBox.SetActive(false);
            _audioBox.SetActive(false);
            _cameraBox.SetActive(false);
            _a11yBox.SetActive(false);
            _controlsBox.SetActive(false);
            _remapBox.SetActive(true);
            _remapIndex = 0;
            _remapColumn = 0;
            _capturing = false;
            RefreshRemap();
        }

        void BuildRemap(RectTransform parent)
        {
            int rows = InputBindings.Count;
            const float rowH = 42f, width = 1180f, top = 170f;
            float height = top + rows * rowH + 100f;
            var box = NewImage("Remap", parent, Panel);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            _remapBox = box.gameObject;
            _remapBox.SetActive(false);

            var title = NewText("Title", box.rectTransform, "REMAP CONTROLS", 58, TextAnchor.MiddleCenter, Ember);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(width, 80));

            float[] colX = { -330f, 130f, 390f };
            float[] colW = { 430f, 300f, 360f };
            TextAnchor[] colAlign = { TextAnchor.MiddleLeft, TextAnchor.MiddleCenter, TextAnchor.MiddleCenter };
            string[] header = { "ACTION", "KEYBOARD", "GAMEPAD" };
            for (int c = 0; c < 3; c++)
            {
                var h = NewText("Header", box.rectTransform, header[c], 24, colAlign[c], Ember);
                Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(colX[c], -top + 18f), new Vector2(colW[c], 34f));
            }

            _remapCells = new Text[rows, 2];
            _remapRows.Clear();
            for (int r = 0; r < rows; r++)
            {
                float y = -top - 20f - r * rowH - rowH / 2f;
                var bg = NewImage("Row", box.rectTransform, Row);
                bg.raycastTarget = true;
                Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(width - 80f, rowH));
                _remapRows.Add(bg);
                var label = NewText("Action", bg.rectTransform, InputBindings.Name(InputBindings.Actions[r]), 26, TextAnchor.MiddleLeft, Color.white);
                Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(colX[0], 0), new Vector2(colW[0], rowH));
                for (int c = 0; c < 2; c++)
                {
                    _remapCells[r, c] = NewText("Binding", bg.rectTransform, "", 26, TextAnchor.MiddleCenter, Color.white);
                    Place(_remapCells[r, c].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(colX[c + 1], 0), new Vector2(colW[c + 1], rowH));
                }
                int index = r;
                var btn = bg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => { _remapIndex = index; _remapColumn = 0; StartCapture(); Deselect(); });
            }

            var back = NewImage("Back", box.rectTransform, RowSelected);
            back.raycastTarget = true;
            Place(back.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 48), new Vector2(300, 50));
            var backText = NewText("Label", back.rectTransform, "BACK", 28, TextAnchor.MiddleCenter, Color.white);
            Stretch(backText.rectTransform);
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.transition = Selectable.Transition.None;
            backButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backButton.onClick.AddListener(() => { CancelCapture(); ShowPage(MainItems, Item.Remap); });

            var hint = NewText("Hint", box.rectTransform,
                "UP/DOWN select · LEFT/RIGHT keyboard or gamepad · ENTER rebind · ESC back", 22,
                TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(width, 30));
        }

        void RefreshRemap()
        {
            if (_remapCells == null) return;
            for (int r = 0; r < InputBindings.Count; r++)
            {
                _remapRows[r].color = r == _remapIndex ? RowSelected : Row;
                var a = InputBindings.Actions[r];
                _remapCells[r, 0].text = _capturing && r == _remapIndex && _remapColumn == 0
                    ? "PRESS A KEY" : InputBindings.Label(InputBindings.Key(a));
                _remapCells[r, 1].text = _capturing && r == _remapIndex && _remapColumn == 1
                    ? "PRESS A BUTTON" : InputBindings.Label(InputBindings.Pad(a));
                _remapCells[r, 0].color = _remapColumn == 0 ? Ember : Color.white;
                _remapCells[r, 1].color = _remapColumn == 1 ? Ember : Color.white;
            }
        }

        void ArrowButton(RectTransform parent, string glyph, Vector2 pos, Action onClick)
        {
            var img = NewImage("Arrow" + glyph, parent, new Color(1, 1, 1, 0.12f));
            img.raycastTarget = true;
            Place(img.rectTransform, new Vector2(1f, 0.5f), pos, new Vector2(56, 56));
            var t = NewText("Glyph", img.rectTransform, glyph, 36, TextAnchor.MiddleCenter, Color.white);
            Stretch(t.rectTransform);
            var b = img.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { onClick(); Deselect(); });
        }

        // Keep Enter/Space from re-firing whatever the mouse last clicked through the UI module's submit action.
        static void Deselect() => EventSystem.current?.SetSelectedGameObject(null);

        // ------------------------------------------------------------------ ui helpers
        static Image NewImage(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            ((RectTransform)go.transform).SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text NewText(string name, RectTransform parent, string text, int size, TextAnchor align, Color color)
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
            rt.offsetMin = new Vector2(pad, 0);
            rt.offsetMax = new Vector2(-pad, 0);
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
