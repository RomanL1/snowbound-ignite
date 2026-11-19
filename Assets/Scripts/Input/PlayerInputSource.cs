using UnityEngine;
using UnityEngine.InputSystem;

namespace Snowbound
{
    /// <summary>
    /// Keyboard + gamepad (DualSense / Xbox / any HID gamepad) bindings, built in code so nothing depends on an asset.
    /// Edge-triggered buttons latch until the physics step consumes them.
    /// </summary>
    public class PlayerInputSource : RiderInputSource
    {
        InputAction _wasd, _move, _jump, _boost, _grab, _tweak, _uber, _shoveLeft, _shoveRight, _shovePad, _pressNose, _pressTail;
        public InputAction Restart { get; private set; }
        public InputAction NextMode { get; private set; }

        void Awake()
        {
            // WASD is its own action: while jump is charging it feeds tricks only, not the board.
            _wasd = new InputAction("MoveWASD", InputActionType.Value, expectedControlType: "Vector2");
            _wasd.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone(min=0.15,max=0.95)");
            _move.AddBinding("<Gamepad>/dpad");

            _jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _boost = Button("Boost", "<Keyboard>/leftShift", "<Gamepad>/buttonWest", "<Gamepad>/rightTrigger");
            _grab = Button("Grab", "<Keyboard>/j", "<Gamepad>/rightShoulder");
            _tweak = Button("Tweak", "<Keyboard>/k", "<Gamepad>/leftTrigger");
            _uber = Button("Uber", "<Keyboard>/u", "<Gamepad>/buttonNorth"); // D3.2: E is Shove Right
            // Flatland press: I / M or right stick up / down (GDD §6).
            _pressNose = Button("PressNose", "<Keyboard>/i", "<Gamepad>/rightStick/up");
            _pressTail = Button("PressTail", "<Keyboard>/m", "<Gamepad>/rightStick/down");
            // D3.1: Q / E shove left / right; gamepad B + left stick picks the side (no stick = nearest rival).
            _shoveLeft = Button("ShoveLeft", "<Keyboard>/q");
            _shoveRight = Button("ShoveRight", "<Keyboard>/e");
            _shovePad = Button("ShovePad", "<Gamepad>/buttonEast");
            Restart = Button("Restart", "<Keyboard>/r", "<Gamepad>/start");
            NextMode = Button("NextMode", "<Keyboard>/tab", "<Gamepad>/select");
        }

        static InputAction Button(string name, params string[] paths)
        {
            var a = new InputAction(name, InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            return a;
        }

        void OnEnable()
        {
            foreach (var a in All()) a.Enable();
        }

        void OnDisable()
        {
            foreach (var a in All()) a.Disable();
        }

        void OnDestroy()
        {
            foreach (var a in All()) a.Dispose();
        }

        InputAction[] All() => new[] { _wasd, _move, _jump, _boost, _grab, _tweak, _uber, _shoveLeft, _shoveRight, _shovePad, _pressNose, _pressTail, Restart, NextMode };

        void Update()
        {
            var prev = State;
            bool jumpHeld = _jump.IsPressed();
            Vector2 wasd = _wasd.ReadValue<Vector2>();
            Vector2 move = _move.ReadValue<Vector2>();
            bool shoveStart = _shoveLeft.WasPressedThisFrame() || _shoveRight.WasPressedThisFrame() || _shovePad.WasPressedThisFrame();
            float shoveDir = prev.ShoveDir;
            if (_shoveLeft.WasPressedThisFrame()) shoveDir = -1f;
            else if (_shoveRight.WasPressedThisFrame()) shoveDir = 1f;
            else if (_shovePad.WasPressedThisFrame()) shoveDir = Mathf.Abs(move.x) > 0.3f ? Mathf.Sign(move.x) : 0f;
            State = new RiderInputState
            {
                // Holding jump: WASD is reserved for tricks; arrows / gamepad still steer the board.
                Move = Vector2.ClampMagnitude(jumpHeld ? move : move + wasd, 1f),
                TrickMove = jumpHeld ? Vector2.ClampMagnitude(wasd, 1f) : Vector2.zero,
                JumpHeld = jumpHeld,
                BoostHeld = _boost.IsPressed(),
                GrabHeld = _grab.IsPressed(),
                TweakHeld = _tweak.IsPressed(),
                Press = (_pressNose.IsPressed() ? 1f : 0f) - (_pressTail.IsPressed() ? 1f : 0f),
                UberPressed = prev.UberPressed || _uber.WasPressedThisFrame(),
                ShovePressed = prev.ShovePressed || shoveStart,
                ShoveHeld = _shoveLeft.IsPressed() || _shoveRight.IsPressed() || _shovePad.IsPressed(),
                ShoveDir = shoveDir,
            };
        }
    }
}
