using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// D9.15: records a rolling window of the player's motion, keeps the run's best trick and plays it back slowly with
    /// a ghost at the results screen. Frames are fixed-size arrays, so recording does not churn the managed heap.
    /// </summary>
    public class ReplayDirector : MonoBehaviour
    {
        public BoardController Board;
        public TrickSystem Tricks;
        public GameModeManager Game;
        public int MaxFrames = 420;      // ~7 s at 60 fps
        public float SlowMotion = 0.35f;

        public static ReplayDirector Instance { get; private set; }

        struct Frame
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Time;
        }

        Frame[] _ring, _best;
        int _ringStart, _ringCount;
        int _bestCount;
        string _bestName = "";
        int _bestPoints;
        float _bestAt;
        float _clock;
        bool _playing;
        float _playTime;
        GameObject _ghost;
        Transform _ghostBody;
        float _ghostLength;

        public bool HasClip => _bestCount > 1;
        public bool PlayedBack { get; private set; }
        public GameObject Ghost => _ghost;
        public float ReplayProgress => _playing ? Mathf.Clamp01(_playTime / Mathf.Max(0.1f, _ghostLength)) : (PlayedBack ? 1f : 0f);
        public int RecordedFrames => _ringCount;

        void Awake()
        {
            Instance = this;
            _ring = new Frame[MaxFrames];
            _best = new Frame[MaxFrames];
        }

        /// <summary>Called by the HUD after its refs are assigned.</summary>
        public void Init(BoardController board, TrickSystem tricks, GameModeManager game)
        {
            Board = board;
            Tricks = tricks;
            Game = game;
            if (Tricks != null) Tricks.OnTrickLanded += OnTrick;
        }

        void OnDestroy() { if (Instance == this) Instance = null; if (Tricks != null) Tricks.OnTrickLanded -= OnTrick; }

        void OnTrick(string name, int points)
        {
            if (points <= _bestPoints || _ringCount < 2) return;
            _bestPoints = points;
            _bestName = name;
            _bestAt = _clock;
            _bestCount = Mathf.Min(_ringCount, MaxFrames);
            for (int i = 0; i < _bestCount; i++)
                _best[i] = _ring[(_ringStart + _ringCount - _bestCount + i) % MaxFrames];
        }

        void Update()
        {
            _clock += Time.deltaTime;
            if (Game == null || Game.State != RunState.Finished)
            {
                Frame f = new Frame
                {
                    Position = Board != null ? Board.transform.position : transform.position,
                    Rotation = Board != null ? Board.transform.rotation : transform.rotation,
                    Time = _clock,
                };
                if (_ringCount < MaxFrames) _ring[(_ringStart + _ringCount) % MaxFrames] = f;
                else _ring[_ringStart] = f;
                if (_ringCount < MaxFrames) _ringCount++;
                else _ringStart = (_ringStart + 1) % MaxFrames;
                return;
            }

            if (!_playing && !PlayedBack && HasClip) BeginPlayback();
            if (!_playing) return;
            _playTime += Time.deltaTime * SlowMotion;
            int i = Mathf.Clamp(Mathf.FloorToInt(_playTime / Mathf.Max(1e-3f, _best[_bestCount - 1].Time - _best[0].Time) * (_bestCount - 1)), 0, _bestCount - 1);
            if (_ghost != null)
            {
                _ghost.transform.SetPositionAndRotation(_best[i].Position, _best[i].Rotation);
                // Keep the replay readable after the finish line: the ghost stays in front of the results camera.
                if (_ghostBody != null) _ghostBody.localRotation = Quaternion.Euler(0f, Mathf.Sin(_playTime * 2f) * 12f, 0f);
            }
            if (_playTime >= _ghostLength)
            {
                _playing = false;
                PlayedBack = true;
                if (_ghost != null) _ghost.SetActive(false);
            }
        }

        void BeginPlayback()
        {
            _playing = true;
            _playTime = 0f;
            _ghostLength = Mathf.Max(0.2f, (_best[_bestCount - 1].Time - _best[0].Time));
            _ghost = new GameObject("ReplayGhost");
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board";
            board.transform.SetParent(_ghost.transform, false);
            board.transform.localScale = new Vector3(0.35f, 0.08f, 1.7f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(_ghost.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.01f, 0.04f);
            body.transform.localScale = new Vector3(0.42f, 0.55f, 0.42f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.95f, 1f, 0.65f) };
            foreach (var r in _ghost.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            foreach (var col in _ghost.GetComponentsInChildren<Collider>()) Destroy(col);
            _ghostBody = body.transform;
            _ghost.transform.SetPositionAndRotation(_best[0].Position, _best[0].Rotation);
            GameModeManager.Instance?.ShowMessage($"BEST TRICK REPLAY\n{_bestName}  +{_bestPoints:N0}", 2.5f);
        }
    }
}
