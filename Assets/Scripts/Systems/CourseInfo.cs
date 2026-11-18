using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Describes the course frame: local +Z is downhill, local X is across, origin is the start line.
    /// Used for race progress and AI line following.
    /// </summary>
    public class CourseInfo : MonoBehaviour
    {
        public static CourseInfo Instance { get; private set; }

        public float Length = 1000f;
        public float HalfWidth = 40f;
        [Tooltip("Local Z positions of kicker lips (AI pre-loads jumps there).")]
        public float[] KickerLipsZ = new float[0];

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public Vector3 Downhill => transform.forward;
        public Vector3 Across => transform.right;

        public Vector3 ToLocal(Vector3 world) => transform.InverseTransformPoint(world);
        public Vector3 ToWorld(Vector3 local) => transform.TransformPoint(local);

        /// <summary>Metres travelled down the course.</summary>
        public float Progress(Vector3 world) => ToLocal(world).z;
        public float Progress01(Vector3 world) => Mathf.Clamp01(Progress(world) / Length);
    }
}
