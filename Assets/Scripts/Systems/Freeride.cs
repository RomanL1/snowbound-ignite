using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Freeride session marker (GDD §5.4, DECISIONS D4.5): set it while riding, warp back to it with the speed and
    /// heading it was set with. Survives restarts within a session; with no marker, Warp goes to the start.
    /// </summary>
    public static class Freeride
    {
        public static bool HasMarker { get; private set; }
        static Vector3 _pos, _heading;
        static float _speed;

        /// <summary>Only on the ground, so the warp always starts from a stable stance.</summary>
        public static bool SetMarker(BoardController board)
        {
            if (board == null || board.State != RiderState.Grounded) return false;
            _pos = board.transform.position;
            _heading = board.Heading;
            _speed = board.Speed;
            HasMarker = true;
            return true;
        }

        public static void Warp(BoardController board)
        {
            if (board == null) return;
            var course = CourseInfo.Instance;
            if (HasMarker) board.Teleport(_pos + Vector3.up * 0.3f, _heading, _speed);
            else if (course != null) board.Teleport(course.ToWorld(new Vector3(0f, 1f, 12f)), course.DownhillAt(12f), 0f);
            CourseContent.Instance?.ResetSweep();
        }

        public static void Clear() => HasMarker = false;
    }
}
