using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// The run's centreline (D7.9–D7.11): control nodes along the course give heading, pitch, bank and half-width at a
    /// distance; <see cref="Sample"/> integrates them into frames every <see cref="Step"/> metres. Values between nodes
    /// ease (smoothstep), so bends and pitch changes are gradual. A single node is a straight run.
    /// Frames are in the course root's space: the start line sits at the root's origin, heading 0 = root +Z.
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Course Shape")]
    public class CourseShape : ScriptableObject
    {
        [Serializable]
        public struct Node
        {
            [Tooltip("Distance along the centreline (m).")] public float Z;
            [Tooltip("Heading in degrees, + = turning right (seen from above).")] public float Yaw;
            [Tooltip("Downhill pitch in degrees (D7.10: 8–24).")] public float Pitch;
            [Tooltip("Bank in degrees, + = right edge lower (into a right turn).")] public float Bank;
            [Tooltip("Half the run's width (D7.11: 17.5–40).")] public float HalfWidth;
        }

        /// <summary>A stretch where kickers and rails may go: straight, pitch steady within 1° (Phase 7 interpretations).</summary>
        [Serializable]
        public struct Zone
        {
            public float Z0, Z1;
        }

        public Node[] Nodes = { new Node { Z = 0f, Yaw = 0f, Pitch = 14f, Bank = 0f, HalfWidth = 45f } };
        public Zone[] FeatureZones = new Zone[0];
        [Tooltip("Sampled from this distance (behind the start line) ...")] public float From = -60f;
        [Tooltip("... to this one (past the finish).")] public float To = 1700f;
        public float Step = 2f;

        /// <summary>One sampled frame: position and rotation (forward = downhill, up = surface normal) and half-width.</summary>
        public struct Frame
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float HalfWidth;
        }

        /// <summary>Interpolated control values at distance z (clamped at both ends).</summary>
        public Node ValuesAt(float z)
        {
            if (Nodes == null || Nodes.Length == 0) return new Node { Z = z, Pitch = 14f, HalfWidth = 45f };
            if (z <= Nodes[0].Z) { var n = Nodes[0]; n.Z = z; return n; }
            for (int i = 0; i + 1 < Nodes.Length; i++)
            {
                Node a = Nodes[i], b = Nodes[i + 1];
                if (z > b.Z) continue;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.Z, b.Z, z));
                return new Node
                {
                    Z = z,
                    Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t),
                    Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
                    Bank = Mathf.Lerp(a.Bank, b.Bank, t),
                    HalfWidth = Mathf.Lerp(a.HalfWidth, b.HalfWidth, t),
                };
            }
            var last = Nodes[Nodes.Length - 1];
            last.Z = z;
            return last;
        }

        public static Quaternion RotationOf(Node n) => Quaternion.Euler(n.Pitch, n.Yaw, 0f) * Quaternion.Euler(0f, 0f, -n.Bank);

        /// <summary>Frames from <see cref="From"/> to <see cref="To"/> every <see cref="Step"/> m; index i is at From + i·Step.</summary>
        public Frame[] Sample()
        {
            int count = Mathf.Max(2, Mathf.CeilToInt((To - From) / Step) + 1);
            var frames = new Frame[count];
            // Integrate forward from the start line (z = 0 at the origin), then backward for the part behind it.
            int zero = Mathf.Clamp(Mathf.RoundToInt(-From / Step), 0, count - 1);
            frames[zero] = Make(From + zero * Step, Vector3.zero);
            for (int i = zero + 1; i < count; i++)
            {
                float z0 = From + (i - 1) * Step, z1 = From + i * Step;
                frames[i] = Make(z1, frames[i - 1].Position + Direction((z0 + z1) * 0.5f) * Step);
            }
            for (int i = zero - 1; i >= 0; i--)
            {
                float z0 = From + (i + 1) * Step, z1 = From + i * Step;
                frames[i] = Make(z1, frames[i + 1].Position - Direction((z0 + z1) * 0.5f) * Step);
            }
            return frames;

            Frame Make(float z, Vector3 pos)
            {
                var n = ValuesAt(z);
                return new Frame { Position = pos, Rotation = RotationOf(n), HalfWidth = n.HalfWidth };
            }
            Vector3 Direction(float z)
            {
                var n = ValuesAt(z);
                return Quaternion.Euler(n.Pitch, n.Yaw, 0f) * Vector3.forward;
            }
        }

        public bool InFeatureZone(float z0, float z1)
        {
            foreach (var zn in FeatureZones) if (z0 >= zn.Z0 && z1 <= zn.Z1) return true;
            return false;
        }

        /// <summary>A straight shape (one node), the pre-D7.9 course.</summary>
        public static CourseShape Straight(float pitch, float halfWidth, float to)
        {
            var s = CreateInstance<CourseShape>();
            s.Nodes = new[] { new Node { Z = 0f, Pitch = pitch, HalfWidth = halfWidth } };
            s.FeatureZones = new[] { new Zone { Z0 = -100f, Z1 = to } };
            s.To = to;
            return s;
        }

        /// <summary>Largest heading change per metre along the shape (deg/m), for the course check.</summary>
        public float MaxCurvature()
        {
            float max = 0f;
            for (float z = From; z < To - 1f; z += 1f) max = Mathf.Max(max, Mathf.Abs(ValuesAt(z + 1f).Yaw - ValuesAt(z).Yaw));
            return max;
        }
    }
}
