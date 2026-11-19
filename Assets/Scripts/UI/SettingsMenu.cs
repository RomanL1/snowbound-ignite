using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Snowbound
{
    /// <summary>
    /// Esc pause menu: vsync, frame cap, graphics quality, volume, resume, quit. Spawns itself after the first scene load and
    /// survives scene reloads. Pauses time and disables player input while open.
    /// Keyboard: Up/Down (or W/S) select, Left/Right (or A/D) change, Enter activates, Esc closes. Mouse works too.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        static readonly Color Ember = new Color(1f, 0.45f, 0.1f);
        static readonly Color Panel = new Color(0.04f, 0.06f, 0.12f, 0.92f);
        static readonly Color Row = new Color(1f, 1f, 1f, 0.06f);
        static readonly Color RowSelected = new Color(1f, 0.45f, 0.1f, 0.35f);

        enum Item { VSync, FpsCap, Quality, Volume, Resume, Quit }
        static readonly Item[] Items = (Item[])Enum.GetValues(typeof(Item));

        public static bool IsOpen { get; private set; }

        Font _font;
        GameObject _panel;
        Image[] _rowBg;
        Text[] _rowValue;
        int _selected;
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
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _toggle = Button("<Keyboard>/escape");
            _up = Button("<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            _down = Button("<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            _left = Button("<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            _right = Button("<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            _submit = Button("<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _back = Button("<Gamepad>/buttonEast");
            _toggle.Enable();
            Build();
            _panel.SetActive(false);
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
            _selected = 0;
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
            if (_toggle.WasPressedThisFrame())
            {
                if (IsOpen) Close(); else Open();
                return;
            }
            if (!IsOpen) return;
            if (_back.WasPressedThisFrame()) { Close(); return; }
            if (_up.WasPressedThisFrame()) Select(_selected - 1);
            if (_down.WasPressedThisFrame()) Select(_selected + 1);
            if (_left.WasPressedThisFrame()) Change(Items[_selected], -1);
            if (_right.WasPressedThisFrame()) Change(Items[_selected], +1);
            if (_submit.WasPressedThisFrame()) Activate(Items[_selected]);
        }

        void Select(int i)
        {
            _selected = (i + Items.Length) % Items.Length;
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
                case Item.Volume:
                    GameSettings.SetVolume(GameSettings.Volume + dir);
                    break;
            }
            Refresh();
        }

        void Activate(Item item)
        {
            switch (item)
            {
                case Item.Resume: Close(); break;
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
            for (int i = 0; i < Items.Length; i++)
            {
                _rowBg[i].color = i == _selected ? RowSelected : Row;
                if (_rowValue[i] == null) continue;
                _rowValue[i].text = Items[i] switch
                {
                    Item.VSync => GameSettings.VSync ? "ON" : "OFF",
                    Item.FpsCap => GameSettings.VSync ? $"{GameSettings.FpsCap}  (VSYNC ON)" : GameSettings.FpsCap.ToString(),
                    Item.Quality => GameSettings.QualityName(GameSettings.Quality),
                    Item.Volume => GameSettings.Volume == 0 ? "MUTE" : $"{GameSettings.Volume * 100 / GameSettings.VolumeSteps}%",
                    _ => "",
                };
                _rowValue[i].color = Items[i] == Item.FpsCap && GameSettings.VSync ? new Color(1, 1, 1, 0.45f) : Color.white;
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

            const float rowH = 72f, gap = 10f, width = 760f;
            float height = 150f + Items.Length * (rowH + gap) + 70f;
            var box = NewImage("Panel", dim.rectTransform, Panel);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));

            var title = NewText("Title", box.rectTransform, "PAUSED", 64, TextAnchor.MiddleCenter, Ember);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(width, 90));

            _rowBg = new Image[Items.Length];
            _rowValue = new Text[Items.Length];
            for (int i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                int index = i;
                float y = -150f - i * (rowH + gap) - rowH / 2f;
                var bg = NewImage(item.ToString(), box.rectTransform, Row);
                bg.raycastTarget = true;
                Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(width - 80f, rowH));
                _rowBg[i] = bg;

                bool isValue = item is Item.VSync or Item.FpsCap or Item.Quality or Item.Volume;
                string label = item switch
                {
                    Item.VSync => "VSYNC",
                    Item.FpsCap => "FRAME CAP",
                    Item.Quality => "GRAPHICS",
                    Item.Volume => "VOLUME",
                    Item.Resume => "RESUME",
                    _ => "QUIT GAME",
                };
                var labelText = NewText("Label", bg.rectTransform, label, 34, isValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, Color.white);
                Stretch(labelText.rectTransform, 28f);

                var rowButton = bg.gameObject.AddComponent<Button>();
                rowButton.transition = Selectable.Transition.None;
                rowButton.navigation = new Navigation { mode = Navigation.Mode.None };
                rowButton.onClick.AddListener(() => { Select(index); Activate(item); Deselect(); });

                if (!isValue) continue;
                _rowValue[i] = NewText("Value", bg.rectTransform, "", 34, TextAnchor.MiddleCenter, Color.white);
                Place(_rowValue[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(-190, 0), new Vector2(260, rowH));
                ArrowButton(bg.rectTransform, "<", new Vector2(-340, 0), () => { Select(index); Change(item, -1); });
                ArrowButton(bg.rectTransform, ">", new Vector2(-40, 0), () => { Select(index); Change(item, +1); });
            }

            var hint = NewText("Hint", box.rectTransform, "UP/DOWN select · LEFT/RIGHT change · ENTER confirm · ESC resume", 22,
                TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(width, 40));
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
