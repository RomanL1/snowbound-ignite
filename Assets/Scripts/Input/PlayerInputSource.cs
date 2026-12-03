using UnityEngine;
using UnityEngine.InputSystem;

namespace Snowbound
{
    /// <summary>
    /// Keyboard + gamepad (DualSense / Xbox / any HID gamepad) bindings, built in code so nothing depends on an asset.
    /// Edge-triggered buttons latch until the physics step consumes them. Gamepad layout: DECISIONS D4.6.
    /// </summary>
    public class PlayerInputSource : RiderInputSource
    {
        InputAction _wasd, _arrows, _stick, _dpad, _jump, _boost, _square, _grabKey, _tweak, _uber, _shoveLeft, _shoveRight, _shovePad,
            _pressNose, _pressTail, _l1, _r1, _l2, _r2;
        BoardController _board;
        public InputAction Restart { get; private set; }
        public InputAction NextMode { get; private set; }

        void Awake()
        {
            _board = GetComponent<BoardController>();
            BuildActions();
        }

        /// <summary>Builds every action from <see cref="InputBindings"/>; call again after a remap.</summary>
        void BuildActions()
        {
            // WASD and the left stick feed tricks only while jump is charging; arrows always steer the board.
            _wasd = Vector2Action("MoveWASD", "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d");
            _arrows = Vector2Action("MoveArrows", "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow");
            _stick = new InputAction("Stick", InputActionType.Value, expectedControlType: "Vector2");
            _stick.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone(min=0.15,max=0.95)");
            // D-pad: spins and flips in the air only (D4.6).
            _dpad = new InputAction("DPad", InputActionType.Value, expectedControlType: "Vector2");
            _dpad.AddBinding("<Gamepad>/dpad");

            _jump = Button("Jump", InputBindings.Key(GameAction.Jump), InputBindings.Pad(GameAction.Jump));
            _boost = Button("Boost", InputBindings.Key(GameAction.Boost), InputBindings.Pad(GameAction.Boost));
            // Square: boost on the ground, tweak in the air (so grab + Square = uber in Uber State). D4.6.
            _square = Button("Square", "<Gamepad>/buttonWest");
            _grabKey = Button("Grab", InputBindings.Key(GameAction.Grab), InputBindings.Pad(GameAction.Grab));
            _l1 = Button("GrabL1", "<Gamepad>/leftShoulder");
            _r1 = Button("GrabR1", "<Gamepad>/rightShoulder");
            _l2 = Button("GrabL2", "<Gamepad>/leftTrigger");
            _r2 = Button("GrabR2", "<Gamepad>/rightTrigger");
            _tweak = Button("Tweak", InputBindings.Key(GameAction.Tweak), InputBindings.Pad(GameAction.Tweak));
            _uber = Button("Uber", InputBindings.Key(GameAction.Uber), InputBindings.Pad(GameAction.Uber));
            // Flatland press: I / M or right stick up / down (GDD §6).
            _pressNose = Button("PressNose", InputBindings.Key(GameAction.PressNose), InputBindings.Pad(GameAction.PressNose));
            _pressTail = Button("PressTail", InputBindings.Key(GameAction.PressTail), InputBindings.Pad(GameAction.PressTail));
            // D3.1: Q / E shove left / right; gamepad Circle + left stick picks the side (no stick = nearest rival).
            _shoveLeft = Button("ShoveLeft", InputBindings.Key(GameAction.ShoveLeft));
            _shoveRight = Button("ShoveRight", InputBindings.Key(GameAction.ShoveRight));
            _shovePad = Button("ShovePad", "<Gamepad>/buttonEast");
            Restart = Button("Restart", InputBindings.Key(GameAction.Restart), InputBindings.Pad(GameAction.Restart));
            NextMode = Button("NextMode", InputBindings.Key(GameAction.NextMode), InputBindings.Pad(GameAction.NextMode));
        }

        /// <summary>Rebuilds the InputActions from the persisted bindings (settings menu).</summary>
        public void ReloadBindings()
        {
            bool en = isActiveAndEnabled;
            foreach (var a in All()) { if (a == null) continue; a.Disable(); a.Dispose(); }
            BuildActions();
            if (en) foreach (var a in All()) if (a != null) a.Enable();
        }

        static InputAction Vector2Action(string name, string up, string down, string left, string right)
        {
            var a = new InputAction(name, InputActionType.Value, expectedControlType: "Vector2");
            a.AddCompositeBinding("2DVector").With("Up", up).With("Down", down).With("Left", left).With("Right", right);
            return a;
        }

        static InputAction Button(string name, params string[] paths)
        {
            var a = new InputAction(name, InputActionType.Button);
            foreach (var p in paths) if (!string.IsNullOrEmpty(p)) a.AddBinding(p);
            return a;
        }

        // Headless remap check: feed a synthetic key through the same binding table the InputActions use.
        Key _testKey;
        bool _testDown;
        public void TestPress(Key key, bool down) { _testKey = key; _testDown = down; }
        bool TestHeld(GameAction a) => _testDown && InputBindings.MatchesKey(a, _testKey);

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

        InputAction[] All() => new[] { _wasd, _arrows, _stick, _dpad, _jump, _boost, _square, _grabKey, _l1, _r1, _l2, _r2, _tweak, _uber,
            _shoveLeft, _shoveRight, _shovePad, _pressNose, _pressTail, Restart, NextMode };

        bool _squareFromGround;

        /// <summary>Shoulder grabs (D4.6): L1 Melon, R1 Indy, L2 Tail, R2 Nose; L1+R1 Method, L2+R2 Double Heelgrab.</summary>
        GrabKind PadGrab()
        {
            bool l1 = _l1.IsPressed(), r1 = _r1.IsPressed(), l2 = _l2.IsPressed(), r2 = _r2.IsPressed();
            if (l1 && r1) return GrabKind.Method;
            if (l2 && r2) return GrabKind.DoubleHeel;
            if (l1) return GrabKind.Melon;
            if (r1) return GrabKind.Indy;
            if (l2) return GrabKind.Tailgrab;
            if (r2) return GrabKind.Nosegrab;
            return GrabKind.ByDirection;
        }

        void Update()
        {
            var prev = State;
            bool jumpHeld = _jump.IsPressed() || TestHeld(GameAction.Jump);
            Vector2 wasd = _wasd.ReadValue<Vector2>();
            Vector2 stick = _stick.ReadValue<Vector2>();
            Vector2 trick = wasd + stick;
            GrabKind pad = PadGrab();
            bool airborne = _board != null && _board.State == RiderState.Air;
            bool square = _square.IsPressed();
            // A Square held over from boosting on the ground is not a Tweak press: it would start an uber at takeoff.
            if (!square) _squareFromGround = false;
            else if (!airborne) _squareFromGround = true;
            bool shoveStart = _shoveLeft.WasPressedThisFrame() || _shoveRight.WasPressedThisFrame() || _shovePad.WasPressedThisFrame();
            float shoveDir = prev.ShoveDir;
            if (_shoveLeft.WasPressedThisFrame()) shoveDir = -1f;
            else if (_shoveRight.WasPressedThisFrame()) shoveDir = 1f;
            else if (_shovePad.WasPressedThisFrame()) shoveDir = Mathf.Abs(stick.x) > 0.3f ? Mathf.Sign(stick.x) : 0f;
            State = new RiderInputState
            {
                // Holding jump: WASD / left stick set up the trick; arrows still steer. The D-pad always feeds tricks.
                Move = Vector2.ClampMagnitude(jumpHeld ? _arrows.ReadValue<Vector2>() : _arrows.ReadValue<Vector2>() + trick, 1f),
                TrickMove = Vector2.ClampMagnitude((jumpHeld ? trick : Vector2.zero) + _dpad.ReadValue<Vector2>(), 1f),
                JumpHeld = jumpHeld,
                BoostHeld = _boost.IsPressed() || TestHeld(GameAction.Boost) || (square && !airborne),
                GrabHeld = _grabKey.IsPressed() || TestHeld(GameAction.Grab) || pad != GrabKind.ByDirection,
                Grab = pad,
                TweakHeld = _tweak.IsPressed() || TestHeld(GameAction.Tweak) || (square && airborne && !_squareFromGround),
                Press = ((_pressNose.IsPressed() || TestHeld(GameAction.PressNose)) ? 1f : 0f)
                        - ((_pressTail.IsPressed() || TestHeld(GameAction.PressTail)) ? 1f : 0f),
                UberPressed = prev.UberPressed || _uber.WasPressedThisFrame() || TestHeld(GameAction.Uber),
                ShovePressed = prev.ShovePressed || shoveStart || TestHeld(GameAction.ShoveLeft) || TestHeld(GameAction.ShoveRight),
                ShoveHeld = _shoveLeft.IsPressed() || _shoveRight.IsPressed() || _shovePad.IsPressed()
                            || TestHeld(GameAction.ShoveLeft) || TestHeld(GameAction.ShoveRight),
                ShoveDir = TestHeld(GameAction.ShoveLeft) ? -1f : TestHeld(GameAction.ShoveRight) ? 1f : shoveDir,
            };
        }
    }
}
