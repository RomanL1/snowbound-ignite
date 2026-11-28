using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// D9.10: one scripted set piece per mountain. Chasm Jump (Summit/Caldera), Chasing Collapse (Glacier) and Ring
    /// Jump (Neon) each play a camera treatment and callout when the player crosses the trigger. The effect prop is
    /// builder-placed, so TrackPreview sees it; the collapse wall follows behind the rider while the piece runs.
    /// </summary>
    public class SetPieceDirector : MonoBehaviour
    {
        public string Kind = "ChasmJump";
        public string DisplayName = "CHASM JUMP";
        public float Z0, Z1;
        public GameObject Effect;

        public bool Fired { get; private set; }

        BoardController _board;
        ArcadeCamera _camera;
        float _timer;

        void Start() => Resolve();

        void Resolve()
        {
            if (_board == null && GameModeManager.Instance != null && GameModeManager.Instance.Player != null)
                _board = GameModeManager.Instance.Player.Board;
            if (_camera == null) _camera = FindAnyObjectByType<ArcadeCamera>();
        }

        void Update()
        {
            Resolve();
            var course = CourseInfo.Instance;
            if (_board == null || course == null) return;
            float z = course.Progress(_board.transform.position);
            if (!Fired && z >= Z0 && z <= Z1)
            {
                Fired = true;
                _timer = Mathf.Clamp((Z1 - Z0) / 30f, 2f, 4f);
                _camera?.PlaySetPiece(Kind, _timer);
                GameModeManager.Instance?.ShowMessage(DisplayName, 1.8f);
                if (Effect != null) Effect.SetActive(true);
            }
            if (!Fired) return;
            _timer -= Time.deltaTime;
            // The collapse wall chases the rider: it stays just behind the camera line until the piece ends.
            if (Effect != null && Kind == "ChasingCollapse" && _timer > 0f)
            {
                Vector3 p = course.ToWorld(new Vector3(0f, 0f, Mathf.Clamp(z - 16f, Z0, Z1)));
                Effect.transform.position = p;
            }
        }
    }
}
