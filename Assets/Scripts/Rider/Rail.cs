using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Grindable straight rail. The segment runs along the transform's local Z axis (±0.5 in local space, so a
    /// stretched cube works out of the box). The top surface is <see cref="TopOffset"/> above the centre line.
    /// </summary>
    public class Rail : MonoBehaviour
    {
        public static readonly List<Rail> All = new List<Rail>();

        [Tooltip("Distance from centre line to the grind surface.")]
        public float TopOffset = 0.1f;

        public Vector3 A => transform.TransformPoint(new Vector3(0, 0, -0.5f)) + Up * TopOffset;
        public Vector3 B => transform.TransformPoint(new Vector3(0, 0, 0.5f)) + Up * TopOffset;
        public Vector3 Up => transform.up;
        public float Length => Vector3.Distance(A, B);
        public Vector3 Direction => (B - A).normalized;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Distance along the rail of the closest point to <paramref name="p"/> (unclamped).</summary>
        public float Project(Vector3 p) => Vector3.Dot(p - A, Direction);

        public Vector3 PointAt(float s) => A + Direction * s;

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(A, B);
        }
    }
}
