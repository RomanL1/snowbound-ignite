using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Procedural greybox animation: crouch, tuck, brake slide, grabs, uber spin, shove, wipeout fall and sit-up.
    /// On first use it turns the prefab's block body into a small rig: the torso, head and goggles hang off a hip pivot,
    /// and each arm and leg splits into two segments solved with two-bone IK. Feet stay on the board; hands go to the
    /// board points or free offsets in <see cref="RiderPoses"/>.
    /// </summary>
    public class RiderVisual : MonoBehaviour
    {
        public BoardController Board;
        public TrickSystem Tricks;
        public RivalSystem Rival;
        public Transform Body;      // body pivot: legs grow from it, the upper body hangs off its hips
        public Transform BoardMesh;
        public Transform Arm;       // rear (right) arm; the front one is the sibling "ArmL"

        /// <summary>Hand anchors (children of <see cref="Body"/>), moved to the solved hand points each frame. Built in Awake.</summary>
        public Transform HandFront { get; private set; }
        public Transform HandRear { get; private set; }

        /// <summary>The scarf accessory (inactive until an outfit turns it on). Built in <see cref="Init"/>.</summary>
        public Transform Scarf { get; private set; }

        /// <summary>Everything the pose depends on. Gathered from the rider in play; built by hand for previews.</summary>
        public struct PoseInput
        {
            public RiderState State;
            public bool Charging;
            public float JumpCharge;  // 0..1
            public float Overcharge;  // 0..1, held past the sweet spot
            public bool Tuck, Brake, Grind;
            public float Lean;        // -1..1 steer
            public float Press;       // +1 nose manual, -1 tail manual
            public string Grab;       // trick label, null when not grabbing
            public bool Uber;
            public string UberName;   // roster uber name (D7.6)
            public float UberProgress;
            public bool UberIgnite;
            public float UberSpin;    // legacy fallback, degrees
            public bool Shove;
            public float WipeoutProgress; // 0..1 through the wipeout
        }

        // Rig dimensions in body space (metres).
        const float HipHeight = 0.53f;
        const float HipHalfWidth = 0.12f;
        const float ShoulderHalfWidth = 0.3f;
        const float ShoulderHeight = 0.62f; // above the hips
        const float UpperArm = 0.3f, Forearm = 0.3f;
        const float Thigh = 0.3f, Shin = 0.3f;
        const float FootAlong = 0.15f;      // binding position, fraction of the board length from its centre
        static readonly Vector2 ArmThick = new Vector2(0.12f, 0.12f), ForearmThick = new Vector2(0.1f, 0.1f);
        static readonly Vector2 ThighThick = new Vector2(0.18f, 0.2f), ShinThick = new Vector2(0.15f, 0.17f);

        Transform _upper, _armF, _foreF, _armR, _foreR, _thighF, _shinF, _thighR, _shinR;
        Vector3 _boardPos;
        Quaternion _boardRot;
        bool _init;

        // Smoothed pose state.
        float _hipDrop, _lift, _shift, _kneeUp;
        Quaternion _boardTilt = Quaternion.identity, _torso = Quaternion.identity;
        Vector3 _handF, _handR;
        bool _handsValid;

        float _uberSpin;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        bool _flashing;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color FlashColor = new Color(1f, 0.55f, 0.15f);

        void Awake() => Init();

        /// <summary>Builds the rig now if it has not run yet (Session.Cast can beat Awake's order).</summary>
        public void EnsureReady() => Init();

        void Init()
        {
            if (_init) return;
            _init = true;
            _boardPos = BoardMesh.localPosition;
            _boardRot = BoardMesh.localRotation;
            BoardArt.Apply(BoardMesh);

            _upper = new GameObject("Upper").transform;
            _upper.SetParent(Body, false);
            _upper.localPosition = new Vector3(0f, HipHeight, 0f);
            foreach (string part in new[] { "Torso", "Head", "Helmet", "Goggles", "Scarf" })
            {
                var t = Body.Find(part);
                if (t != null) t.SetParent(_upper, true);
            }
            // The capsule torso reached a quarter metre below the hips, into the lifted board in grabs. Hips to neck.
            var torso = _upper.Find("Torso");
            if (torso != null)
            {
                torso.localPosition = new Vector3(0f, 0.38f, 0f);
                torso.localScale = new Vector3(torso.localScale.x, 0.4f, torso.localScale.z);
            }

            _armR = Arm;
            _foreR = Clone(Arm, "ArmFore");
            _armF = Body.Find("ArmL");
            _foreF = Clone(_armF, "ArmLFore");
            _thighF = Body.Find("LegL");
            _shinF = Clone(_thighF, "ShinL");
            _thighR = Body.Find("LegR");
            _shinR = Clone(_thighR, "ShinR");

            HandFront = new GameObject("HandFront").transform;
            HandFront.SetParent(Body, false);
            HandRear = new GameObject("HandRear").transform;
            HandRear.SetParent(Body, false);

            Scarf = EnsureScarf();
            if (Scarf != null) Scarf.gameObject.SetActive(false);

            _renderers = GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();

            // The pose preview never runs Session.Cast, so give it the free outfit in edit mode.
            if (!Application.isPlaying) RiderOutfit.ApplyDefault(this);
        }

        /// <summary>The prefab may carry a scarf (builder) or we build the neck gaiter here.</summary>
        Transform EnsureScarf()
        {
            var existing = _upper.Find("Scarf");
            if (existing != null) return existing;

            var scarf = new GameObject("Scarf").transform;
            scarf.SetParent(_upper, false);
            scarf.localPosition = new Vector3(0f, 0.77f, 0f);
            var torso = _upper.Find("Torso");
            var mat = torso != null && torso.TryGetComponent<MeshRenderer>(out var mr) ? mr.sharedMaterial : null;
            AddPart(PrimitiveType.Cylinder, "ScarfCollar", scarf, Vector3.zero, new Vector3(0.26f, 0.05f, 0.26f), mat);
            AddPart(PrimitiveType.Cube, "ScarfTail", scarf, new Vector3(0f, -0.08f, -0.13f), new Vector3(0.10f, 0.16f, 0.04f), mat, Quaternion.Euler(15f, 0f, 0f));
            return scarf;
        }

        static void AddPart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Transform Clone(Transform src, string name)
        {
            var t = Instantiate(src, src.parent);
            t.name = name;
            return t;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool ubering = Tricks != null && Tricks.IsUbering;
            _uberSpin = ubering && Board.State == RiderState.Air ? _uberSpin + dt * 1200f : 0f;

            var p = new PoseInput
            {
                State = Board.State,
                Charging = Board.ChargeTime > 0f,
                JumpCharge = Board.JumpCharge,
                Overcharge = Mathf.Clamp01((Board.ChargeTime - Board.SweetSpotTime) / (Board.SweetSpotWidth * 3f)),
                Tuck = Board.IsTucking,
                Brake = Board.IsBraking,
                Grind = Board.State == RiderState.Grinding,
                Lean = Board.CurrentInput.Move.x,
                Press = Board.CurrentInput.Press,
                Grab = Tricks != null ? Tricks.CurrentGrab : null,
                Uber = ubering,
                UberName = Tricks != null ? Tricks.CurrentUberName : null,
                UberProgress = Tricks != null ? Tricks.UberProgress : 0f,
                UberIgnite = Tricks != null && Tricks.CurrentUberIsIgnite,
                UberSpin = _uberSpin,
                Shove = Rival != null && Rival.IsShoving,
                WipeoutProgress = Board.WipeoutProgress,
            };
            ApplyPose(p, dt);
            UpdateFlash();
        }

        /// <summary>Snap to a pose with no blending. Works in edit mode (used by the headless pose preview).</summary>
        public void SnapPose(PoseInput p)
        {
            Init();
            ApplyPose(p, -1f);
        }

        /// <summary>Whole-rider rotation (lean, brake, uber spin) and the body pose for this input.</summary>
        static (Quaternion rot, BodyPose pose) Target(PoseInput p)
        {
            var pose = BodyPose.Stand;
            Quaternion rot = Quaternion.identity;
            switch (p.State)
            {
                case RiderState.Grounded:
                    if (p.Charging)
                    {
                        // Crouch deepens to a full tuck at the sweet spot, then eases up when held past it.
                        float crouch = Mathf.Clamp01(p.JumpCharge - 0.4f * p.Overcharge);
                        pose.HipDrop = 0.24f * crouch;
                        pose.TorsoPitch = 25f * crouch;
                        pose.Front = HandTarget.Free(-0.15f, -0.45f, -0.25f * crouch);
                        pose.Rear = HandTarget.Free(0.15f, -0.45f, -0.25f * crouch);
                    }
                    else if (p.Tuck)
                    {
                        pose.HipDrop = 0.2f;
                        pose.TorsoPitch = 35f;
                        pose.Front = HandTarget.Free(0.05f, -0.3f, 0.3f);
                        pose.Rear = HandTarget.Free(-0.05f, -0.3f, 0.3f);
                    }
                    if (p.Shove) pose.Rear = HandTarget.Free(0.58f, 0.02f, 0.05f);
                    if (p.Press != 0f)
                    {
                        // Nose (I) / tail (M) manual: board tips up, weight shifts over the nose or tail.
                        float dir = Mathf.Sign(p.Press);
                        pose.HipDrop = 0.1f;
                        pose.BoardEuler = new Vector3(dir * 16f, 0f, 0f);
                        pose.TorsoPitch = dir * 22f;
                        pose.TorsoRoll = dir * 10f;
                        pose.Front = HandTarget.Free(-0.25f, -0.15f, dir * 0.25f);
                        pose.Rear = HandTarget.Free(0.25f, -0.15f, dir * 0.25f);
                    }
                    rot = p.Brake ? Quaternion.Euler(0f, 60f, -10f) : Quaternion.Euler(0f, 0f, -p.Lean * 18f + (p.Press != 0f ? Mathf.Sign(p.Press) * 6f : 0f));
                    break;
                case RiderState.Grinding:
                    pose.HipDrop = 0.16f;
                    pose.TorsoPitch = 12f;
                    pose.TorsoRoll = -p.Lean * 12f;
                    pose.Front = HandTarget.Free(-0.5f, 0.05f, 0.1f);
                    pose.Rear = HandTarget.Free(0.5f, 0.05f, 0.1f);
                    pose.BoardEuler = new Vector3(0f, 0f, -p.Lean * 8f);
                    rot = Quaternion.Euler(0f, 0f, -p.Lean * 10f);
                    break;
                case RiderState.Air:
                    if (!RiderPoses.TryGrab(p.Grab, out pose))
                    {
                        pose = BodyPose.Stand;
                        pose.HipDrop = 0.08f;
                        pose.BoardLift = 0.05f;
                        pose.Front = HandTarget.Free(-0.45f, -0.25f, 0.1f);
                        pose.Rear = HandTarget.Free(0.45f, -0.25f, 0.1f);
                    }
                    if (p.Uber)
                    {
                        if (!RiderPoses.TryUber(p.UberName, p.UberProgress, p.UberIgnite, out pose, out rot))
                        {
                            rot = Quaternion.Euler(0f, 0f, p.UberSpin) * Quaternion.Euler(p.UberSpin * 0.5f, 0f, 0f);
                            pose.Front = HandTarget.Free(-0.55f, 0.15f, 0f);
                            pose.Rear = HandTarget.Free(0.55f, 0.15f, 0f);
                        }
                    }
                    break;
                case RiderState.Wipeout:
                    // Drop onto the backside, lie flat for a moment, then sit up with the board out in front.
                    float fall = Phase(0f, 0.2f, p.WipeoutProgress);
                    float sit = Phase(0.55f, 0.85f, p.WipeoutProgress);
                    pose.HipDrop = 0.41f * fall;
                    pose.BoardShift = 0.42f * fall;
                    pose.BoardLift = 0.04f * fall;
                    pose.BoardEuler = new Vector3(0f, 0f, 20f * fall); // resting on the heel edge
                    pose.TorsoPitch = Mathf.Lerp(-85f * fall, 5f, sit);
                    pose.KneeUp = fall;
                    pose.Front = HandTarget.Free(Mathf.Lerp(-0.5f, -0.05f, sit), Mathf.Lerp(0f, -0.35f, sit), Mathf.Lerp(0f, 0.4f, sit));
                    pose.Rear = HandTarget.Free(Mathf.Lerp(0.5f, 0.05f, sit), Mathf.Lerp(0f, -0.35f, sit), Mathf.Lerp(0f, 0.4f, sit));
                    break;
            }
            return (rot, pose);
        }

        /// <summary>Eased 0..1 position of <paramref name="t"/> between two points of a timeline.</summary>
        static float Phase(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// <summary>Blend toward the pose for <paramref name="p"/>; dt &lt; 0 snaps.</summary>
        void ApplyPose(PoseInput p, float dt)
        {
            float Blend(float rate) => dt < 0f ? 1f : 1f - Mathf.Exp(-rate * dt);
            var (rot, pose) = Target(p);
            // Ubers are a scripted timeline (D10.3): ease in at the start, then follow it exactly so smoothing
            // does not smear the phases.
            float scripted = p.Uber && p.State == RiderState.Air ? Phase(0f, 0.15f, p.UberProgress) : 0f;
            float k = Mathf.Max(Blend(16f), scripted);

            transform.localRotation = Quaternion.Slerp(transform.localRotation, rot, Mathf.Max(Blend(14f), scripted));

            // Board: lifted, shifted toward the toe or heel side, tilted.
            _lift = Mathf.Lerp(_lift, pose.BoardLift, k);
            _shift = Mathf.Lerp(_shift, pose.BoardShift, k);
            _boardTilt = Quaternion.Slerp(_boardTilt, Quaternion.Euler(pose.BoardEuler), k);
            Vector3 toe = Body.localRotation * Vector3.forward;
            BoardMesh.localPosition = _boardPos + Vector3.up * _lift + toe * _shift;
            BoardMesh.localRotation = _boardRot * _boardTilt;

            // Upper body pivots at the hips.
            _hipDrop = Mathf.Lerp(_hipDrop, pose.HipDrop, k);
            _torso = Quaternion.Slerp(_torso, Quaternion.Euler(pose.TorsoPitch, 0f, pose.TorsoRoll), k);
            float hipY = HipHeight - _hipDrop;
            _upper.localPosition = new Vector3(0f, hipY, 0f);
            _upper.localRotation = _torso;

            // Legs: hips to the bindings, knees toward the toes (up when sitting).
            _kneeUp = Mathf.Lerp(_kneeUp, pose.KneeUp, k);
            Vector3 knee = Vector3.forward + Vector3.up * (2f * _kneeUp);
            // Slipped-out feet hang under the hips in body space, so a moving or spinning board leaves them behind.
            Vector3 Foot(float end) => Vector3.Lerp(OnBoard(new Vector3(0f, 1f, -end * FootAlong * 2f)),
                new Vector3(end * (0.18f + pose.FootSpread), hipY - 0.4f + pose.FootLift, pose.FootKick), pose.FootOff);
            Vector3 footF = Foot(-1f), footR = Foot(1f);
            Limb(_thighF, _shinF, new Vector3(-HipHalfWidth, hipY, 0f), footF, knee, Thigh, Shin, ThighThick, ShinThick);
            Limb(_thighR, _shinR, new Vector3(HipHalfWidth, hipY, 0f), footR, knee, Thigh, Shin, ThighThick, ShinThick);

            // Arms: shoulders to the hand targets, elbows out to the side and back.
            Vector3 shoulderF = _upper.localPosition + _upper.localRotation * new Vector3(-ShoulderHalfWidth, ShoulderHeight, 0f);
            Vector3 shoulderR = _upper.localPosition + _upper.localRotation * new Vector3(ShoulderHalfWidth, ShoulderHeight, 0f);
            Vector3 handF = Hand(pose.Front, shoulderF), handR = Hand(pose.Rear, shoulderR);
            float kh = Blend(20f);
            _handF = _handsValid ? Vector3.Lerp(_handF, handF, kh) : handF;
            _handR = _handsValid ? Vector3.Lerp(_handR, handR, kh) : handR;
            _handsValid = true;
            HandFront.localPosition = _handF;
            HandRear.localPosition = _handR;
            Limb(_armF, _foreF, shoulderF, _handF, new Vector3(-1f, 0f, -0.6f), UpperArm, Forearm, ArmThick, ForearmThick);
            Limb(_armR, _foreR, shoulderR, _handR, new Vector3(1f, 0f, -0.6f), UpperArm, Forearm, ArmThick, ForearmThick);
        }

        /// <summary>Board point in half-extents (x across, y height, z along) to body space.</summary>
        Vector3 OnBoard(Vector3 halfExtents)
        {
            var p = halfExtents * 0.5f;
            p.y += BoardArt.TipHeight(p.z); // hands follow the raised nose/tail (D7.16)
            return Body.InverseTransformPoint(BoardMesh.TransformPoint(p));
        }

        Vector3 Hand(HandTarget t, Vector3 shoulder) => t.OnBoard ? OnBoard(t.Point) : shoulder + t.Point;

        /// <summary>Two-bone IK in body space. Places both segment cubes; an out-of-reach target leaves the limb straight.</summary>
        static void Limb(Transform upper, Transform lower, Vector3 root, Vector3 target, Vector3 hint, float a, float b, Vector2 thickA, Vector2 thickB)
        {
            Vector3 to = target - root;
            float d = Mathf.Clamp(to.magnitude, 0.01f, a + b - 0.001f);
            Vector3 n = to.normalized;
            Vector3 bend = hint - n * Vector3.Dot(hint, n);
            bend = bend.sqrMagnitude > 1e-6f ? bend.normalized : Vector3.Cross(n, Vector3.right).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            Vector3 joint = root + n * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
            Vector3 end = root + n * d;
            Segment(upper, root, joint, bend, thickA);
            Segment(lower, joint, end, bend, thickB);
        }

        static void Segment(Transform t, Vector3 from, Vector3 to, Vector3 bend, Vector2 thick)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            Vector3 up = dir / len;
            Vector3 fwd = bend - up * Vector3.Dot(bend, up);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.Cross(up, Vector3.right);
            t.localPosition = (from + to) * 0.5f;
            t.localRotation = Quaternion.LookRotation(fwd, up);
            t.localScale = new Vector3(thick.x, len, thick.y);
        }

        /// <summary>Ember pulse on the whole rider after an IGNITE aura knock (D3.17).</summary>
        void UpdateFlash()
        {
            float t = Rival != null ? Rival.AuraFlash : 0f;
            if (t <= 0f && !_flashing) return;
            _flashing = t > 0f;
            float pulse = _flashing ? Mathf.Clamp01(t / 0.5f) * (0.6f + 0.4f * Mathf.Sin(Time.time * 40f)) : 0f;
            foreach (var r in _renderers)
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId)) continue;
                r.GetPropertyBlock(_mpb); // keep other blocks (IgniteFX board emission)
                _mpb.SetColor(BaseColorId, Color.Lerp(r.sharedMaterial.GetColor(BaseColorId), FlashColor, pulse));
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
