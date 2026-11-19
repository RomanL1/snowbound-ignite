using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Greybox AI: follows a lane down the course, pre-loads jumps at kicker lips, spins in the air,
    /// rubber-bands against the player and hunts riders it holds a grudge against.
    /// </summary>
    public class AIInputSource : RiderInputSource
    {
        public BoardController Board;
        public RivalSystem Self;
        public float Lane;                     // preferred local X on the course
        [Range(0, 1)] public float Skill = 0.6f;
        [Range(0, 1)] public float BaseAggression = 0.3f;

        float _laneJitter, _jitterTimer, _spinDir, _targetSpin;
        bool _wasAir;

        void Update()
        {
            var course = CourseInfo.Instance;
            if (course == null || Board == null) return;

            var s = new RiderInputState();
            Vector3 local = course.ToLocal(transform.position);

            RivalSystem player = null;
            foreach (var r in RivalSystem.All) if (r.IsPlayer) { player = r; break; }

            // Aggression scales with how many times the player has shoved us (persistent).
            float aggression = BaseAggression;
            if (player != null && Self != null)
                aggression = Mathf.Clamp01(BaseAggression + Self.T.AggressionPerGrudge * GrudgeBook.Get(Self.RiderId, player.RiderId));

            _jitterTimer -= Time.deltaTime;
            if (_jitterTimer <= 0f)
            {
                _jitterTimer = Random.Range(1.5f, 3.5f);
                _laneJitter = Random.Range(-6f, 6f);
            }
            float targetX = Lane + _laneJitter;

            float progressGap = 0f;
            if (player != null && Self != null)
            {
                Vector3 pl = course.ToLocal(player.transform.position);
                progressGap = pl.z - local.z; // + = player ahead
                float dist = Vector3.Distance(player.transform.position, transform.position);
                if (dist < Self.T.HuntDistance && aggression >= Self.T.HuntAggression) targetX = pl.x; // hunt: intercept the player's line
                if (dist < Self.ShoveRange * 0.9f && Self.CooldownRemaining <= 0f && Random.value < aggression * Time.deltaTime * 4f)
                    s.ShovePressed = true;
            }

            if (Board.State == RiderState.Grounded)
            {
                // Steer toward the target lane using heading vs course downhill.
                Vector3 headingLocal = course.transform.InverseTransformDirection(Board.Heading);
                float desiredYaw = Mathf.Clamp((targetX - local.x) * 3f, -35f, 35f);
                float yaw = Mathf.Atan2(headingLocal.x, headingLocal.z) * Mathf.Rad2Deg;
                s.Move.x = Mathf.Clamp((desiredYaw - yaw) / 25f, -1f, 1f);

                // Rubber band: tuck when behind, cruise when well ahead.
                s.Move.y = progressGap > -15f ? 1f : 0f;
                s.BoostHeld = progressGap > 20f && Board.Boost != null && Board.Boost.Meter > 0.3f;

                // Pre-load jumps near kicker lips.
                foreach (float lip in course.KickerLipsZ)
                {
                    float d = lip - local.z;
                    if (d > 0f && d < 12f) { s.JumpHeld = true; s.Move.y = 0f; }
                }
            }
            else if (Board.State == RiderState.Air)
            {
                if (!_wasAir)
                {
                    _spinDir = Random.value < 0.5f ? -1f : 1f;
                    _targetSpin = 180f * Random.Range(1, 2 + Mathf.RoundToInt(Skill * 3f));
                }
                if (Mathf.Abs(Board.AirYaw) < _targetSpin - 40f) s.Move.x = _spinDir;
                s.GrabHeld = Board.AirTime > 0.2f && Random.value < Skill;
                if (Board.Boost != null && Board.Boost.IsUberState && Board.HeightAboveGround > 6f && Skill > 0.5f) s.UberPressed = true;
            }
            _wasAir = Board.State == RiderState.Air;

            var prev = State;
            s.UberPressed |= prev.UberPressed;
            s.ShovePressed |= prev.ShovePressed;
            State = s;
        }
    }
}
