using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// The course frame along the run's centreline (D7.9): local z = distance along it (0 at the start line), x = across
    /// (+ right, on the possibly banked surface), y = along the surface normal. With a <see cref="Shape"/> the frame
    /// bends, pitches and banks; without one it is the straight frame of this transform (pre-D7.9 courses).
    /// Used for race progress, gates, rings, respawns and AI line following.
    /// </summary>
    public class CourseInfo : MonoBehaviour
    {
        public static CourseInfo Instance { get; private set; }

        public float Length = 1000f;
        [Tooltip("Half-width of a straight course; a shaped course takes its width from the shape (HalfWidthAt).")]
        public float HalfWidth = 40f;
        [Tooltip("Local Z positions of kicker lips (AI pre-loads jumps there).")]
        public float[] KickerLipsZ = new float[0];
        [Tooltip("Kicker size at each lip ('S' / 'M' / 'L'), parallel to KickerLipsZ (D9.2 airtime check).")]
        public string KickerSizesZ = "";
        [Tooltip("Centreline shape (D7.9). Empty = straight along this transform's +Z.")]
        public CourseShape Shape;

        CourseShape.Frame[] _frames;
        float _from, _step;

        void Awake()
        {
            Instance = this;
            Rebuild();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Resamples the frames (call after changing the shape or moving the course in the editor).</summary>
        public void Rebuild()
        {
            if (Shape != null)
            {
                var local = Shape.Sample();
                _from = Shape.From;
                _step = Shape.Step;
                _frames = new CourseShape.Frame[local.Length];
                for (int i = 0; i < local.Length; i++)
                    _frames[i] = new CourseShape.Frame
                    {
                        Position = transform.TransformPoint(local[i].Position),
                        Rotation = transform.rotation * local[i].Rotation,
                        HalfWidth = local[i].HalfWidth,
                    };
                return;
            }
            _from = -60f;
            _step = 2f;
            int n = Mathf.CeilToInt((Length + 260f) / _step) + 1;
            _frames = new CourseShape.Frame[n];
            for (int i = 0; i < n; i++)
                _frames[i] = new CourseShape.Frame
                {
                    Position = transform.TransformPoint(new Vector3(0f, 0f, _from + i * _step)),
                    Rotation = transform.rotation,
                    HalfWidth = HalfWidth,
                };
        }

        CourseShape.Frame[] Frames
        {
            get
            {
                if (_frames == null || _frames.Length < 2) Rebuild();
                return _frames;
            }
        }

        /// <summary>Frame at distance z, interpolated; beyond either end it continues straight.</summary>
        public CourseShape.Frame FrameAt(float z)
        {
            var f = Frames;
            float t = (z - _from) / _step;
            int last = f.Length - 1;
            if (t <= 0f) return Extend(f[0], z - _from);
            if (t >= last) return Extend(f[last], z - (_from + last * _step));
            int i = (int)t;
            float u = t - i;
            return new CourseShape.Frame
            {
                Position = Vector3.LerpUnclamped(f[i].Position, f[i + 1].Position, u),
                Rotation = Quaternion.SlerpUnclamped(f[i].Rotation, f[i + 1].Rotation, u),
                HalfWidth = Mathf.LerpUnclamped(f[i].HalfWidth, f[i + 1].HalfWidth, u),
            };

            static CourseShape.Frame Extend(CourseShape.Frame end, float along)
            {
                end.Position += end.Rotation * Vector3.forward * along;
                return end;
            }
        }

        public Vector3 ToWorld(Vector3 local)
        {
            var f = FrameAt(local.z);
            return f.Position + f.Rotation * new Vector3(local.x, local.y, 0f);
        }

        /// <summary>World point → (across, up, distance along). Nearest centreline sample, then projected onto it.</summary>
        public Vector3 ToLocal(Vector3 world)
        {
            var f = Frames;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < f.Length; i += 4)
            {
                float d = (world - f[i].Position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            int lo = Mathf.Max(0, best - 4), hi = Mathf.Min(f.Length - 1, best + 4);
            for (int i = lo; i <= hi; i++)
            {
                float d = (world - f[i].Position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            float z = _from + best * _step;
            // Newton-style projection onto the centreline. Two passes left a ~6 cm round-trip error on the tightest
            // banked bends (Frozen Falls Park), so iterate to convergence and keep the frame distance as local z.
            for (int k = 0; k < 6; k++)
            {
                var fr = FrameAt(z);
                z += Vector3.Dot(world - fr.Position, fr.Rotation * Vector3.forward);
            }
            var ff = FrameAt(z);
            Vector3 l = Quaternion.Inverse(ff.Rotation) * (world - ff.Position);
            return new Vector3(l.x, l.y, z);
        }

        /// <summary>
        /// World point → (horizontal offset from the centreline, 0, distance along), ignoring height. For scenery laid out
        /// on a map: points far off the run still find the stretch of course they sit beside.
        /// </summary>
        public Vector3 ToLocalFlat(Vector3 world)
        {
            var f = Frames;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < f.Length; i += 2)
            {
                float dx = world.x - f[i].Position.x, dz = world.z - f[i].Position.z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            float z = _from + best * _step;
            for (int k = 0; k < 2; k++)
            {
                var fr = FrameAt(z);
                Vector3 fwd = fr.Rotation * Vector3.forward;
                fwd.y = 0f;
                Vector3 rel = world - fr.Position;
                rel.y = 0f;
                z += Vector3.Dot(rel, fwd.normalized);
            }
            var ff = FrameAt(z);
            Vector3 across = ff.Rotation * Vector3.right;
            across.y = 0f;
            Vector3 r2 = world - ff.Position;
            r2.y = 0f;
            return new Vector3(Vector3.Dot(r2, across.normalized), 0f, z);
        }

        /// <summary>Heading at distance z in degrees (+ = right), 0 for a straight course.</summary>
        public float YawAt(float z) => Shape != null ? Shape.ValuesAt(z).Yaw : 0f;

        public Quaternion RotationAt(float z) => FrameAt(z).Rotation;
        public Vector3 DownhillAt(float z) => RotationAt(z) * Vector3.forward;
        public Vector3 AcrossAt(float z) => RotationAt(z) * Vector3.right;
        public Vector3 UpAt(float z) => RotationAt(z) * Vector3.up;
        public float HalfWidthAt(float z) => FrameAt(z).HalfWidth;

        /// <summary>Downhill direction where a world point is on the course.</summary>
        public Vector3 DownhillAt(Vector3 world) => DownhillAt(ToLocal(world).z);

        /// <summary>World direction into the course frame at distance z (x across, z downhill).</summary>
        public Vector3 DirectionToLocal(Vector3 dir, float z) => Quaternion.Inverse(RotationAt(z)) * dir;

        /// <summary>Shortcut lane target at z for a rider with this skill (D7.5); false on the main line.</summary>
        public bool TryShortcutLane(float z, float skill, out float x, out float halfWidth)
        {
            if (Shape != null) return Shape.TryShortcutLane(z, skill, out x, out halfWidth);
            x = 0f;
            halfWidth = 0f;
            return false;
        }

        /// <summary>Metres travelled down the course.</summary>
        public float Progress(Vector3 world) => ToLocal(world).z;
        public float Progress01(Vector3 world) => Mathf.Clamp01(Progress(world) / Length);
    }
}
