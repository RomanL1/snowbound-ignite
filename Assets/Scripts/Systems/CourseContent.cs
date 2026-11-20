using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Spawns a <see cref="CourseLayout"/> for the active mode (Race: checkpoint gates; Showoff: multiplier rings and
    /// golden snowflakes) and scores the player's ring and snowflake pickups (DECISIONS D4.2-D4.4). Gate passes and
    /// misses are judged by <see cref="GameModeManager"/>, which needs them for every rider.
    /// </summary>
    public class CourseContent : MonoBehaviour
    {
        public static CourseContent Instance { get; private set; }

        public CourseLayout Layout;
        public Material GateMaterial, GateAltMaterial, Ring2Material, Ring3Material, Ring5Material, SnowflakeMaterial;

        /// <summary>Player flew through a ring (multiplier).</summary>
        public event Action<int> OnRing;
        /// <summary>Player picked up a golden snowflake (points).</summary>
        public event Action<int> OnSnowflake;

        public int RingsHit { get; private set; }
        public int SnowflakesCollected { get; private set; }

        const float SnowflakeRadius = 2f;
        const int RingSegments = 16;

        readonly List<GameObject> _ringObjs = new List<GameObject>();
        readonly List<GameObject> _flakeObjs = new List<GameObject>();
        bool[] _ringUsed, _flakeUsed;
        bool _showoff;
        RivalSystem _player;
        TrickSystem _tricks;
        Vector3 _prevLocal;
        bool _hasPrev;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var course = CourseInfo.Instance;
            var game = GameModeManager.Instance;
            if (Layout == null || course == null || game == null) return;
            _player = game.Player;
            _tricks = _player != null ? _player.GetComponent<TrickSystem>() : null;

            if (game.ActiveRules == GameMode.Race)
                for (int i = 0; i < Layout.Gates.Length; i++) SpawnGate(course.transform, Layout.Gates[i], i);

            _showoff = game.ActiveRules == GameMode.Showoff;
            _ringUsed = new bool[Layout.Rings.Length];
            _flakeUsed = new bool[Layout.Snowflakes.Length];
            if (!_showoff) return;
            foreach (var r in Layout.Rings) _ringObjs.Add(SpawnRing(course.transform, r));
            foreach (var f in Layout.Snowflakes) _flakeObjs.Add(SpawnSnowflake(course.transform, f));
        }

        void FixedUpdate()
        {
            if (!_showoff || _player == null || CourseInfo.Instance == null) return;
            Vector3 local = CourseInfo.Instance.ToLocal(_player.transform.position);
            if (_hasPrev) TestSegment(_prevLocal, local);
            _prevLocal = local;
            _hasPrev = true;
        }

        void Update()
        {
            float spin = Time.deltaTime * 90f;
            foreach (var f in _flakeObjs) if (f != null && f.activeSelf) f.transform.Rotate(0f, spin, 0f, Space.Self);
        }

        /// <summary>Forgets the last position, so a warp or reset doesn't sweep through everything in between.</summary>
        public void ResetSweep() => _hasPrev = false;

        /// <summary>
        /// Scores rings and snowflakes the player passed between two course-local positions. Public for the harness.
        /// </summary>
        public void TestSegment(Vector3 a, Vector3 b)
        {
            if (Layout == null || _ringUsed == null) return;
            for (int i = 0; i < Layout.Rings.Length; i++)
            {
                if (_ringUsed[i]) continue;
                var r = Layout.Rings[i];
                if (!(a.z < r.Z && b.z >= r.Z)) continue;
                float t = Mathf.InverseLerp(a.z, b.z, r.Z);
                Vector3 p = Vector3.Lerp(a, b, t);
                if (new Vector2(p.x - r.X, p.y - r.Height).sqrMagnitude > r.Radius * r.Radius) continue;
                _ringUsed[i] = true;
                RingsHit++;
                if (i < _ringObjs.Count) Dim(_ringObjs[i]);
                _tricks?.ApplyRing(r.Multiplier);
                OnRing?.Invoke(r.Multiplier);
            }
            for (int i = 0; i < Layout.Snowflakes.Length; i++)
            {
                if (_flakeUsed[i]) continue;
                var f = Layout.Snowflakes[i];
                if (DistanceToSegment(new Vector3(f.X, f.Height, f.Z), a, b) > SnowflakeRadius) continue;
                _flakeUsed[i] = true;
                SnowflakesCollected++;
                if (i < _flakeObjs.Count) _flakeObjs[i].SetActive(false);
                int pts = _player != null ? _player.T.SnowflakePoints : 5000;
                _tricks?.AddBonus(pts);
                OnSnowflake?.Invoke(pts);
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        // ------------------------------------------------------------------ visuals (runtime primitives, no colliders)
        void SpawnGate(Transform course, CourseLayout.Gate g, int index)
        {
            var root = new GameObject($"Checkpoint_{index + 1}").transform;
            root.SetParent(course, false);
            root.localPosition = new Vector3(g.X, 0f, g.Z);
            var mat = index % 2 == 0 ? GateMaterial : GateAltMaterial;
            const float h = 7f;
            Piece(root, new Vector3(-g.Width / 2f, h / 2f, 0f), new Vector3(1f, h, 1f), Quaternion.identity, mat);
            Piece(root, new Vector3(g.Width / 2f, h / 2f, 0f), new Vector3(1f, h, 1f), Quaternion.identity, mat);
            Piece(root, new Vector3(0f, h, 0f), new Vector3(g.Width, 0.9f, 0.4f), Quaternion.identity, mat);
        }

        GameObject SpawnRing(Transform course, CourseLayout.Ring r)
        {
            var root = new GameObject($"Ring_x{r.Multiplier}").transform;
            root.SetParent(course, false);
            root.localPosition = new Vector3(r.X, r.Height, r.Z);
            var mat = r.Multiplier >= 5 ? Ring5Material : r.Multiplier >= 3 ? Ring3Material : Ring2Material;
            float seg = 2f * Mathf.PI * r.Radius / RingSegments;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * 360f / RingSegments;
                Vector3 pos = Quaternion.Euler(0f, 0f, a) * new Vector3(r.Radius, 0f, 0f);
                Piece(root, pos, new Vector3(0.35f, seg * 1.05f, 0.35f), Quaternion.Euler(0f, 0f, a), mat);
            }
            return root.gameObject;
        }

        GameObject SpawnSnowflake(Transform course, CourseLayout.Snowflake f)
        {
            var root = new GameObject("GoldenSnowflake").transform;
            root.SetParent(course, false);
            root.localPosition = new Vector3(f.X, f.Height, f.Z);
            Piece(root, Vector3.zero, Vector3.one * 1.1f, Quaternion.Euler(45f, 0f, 45f), SnowflakeMaterial);
            Piece(root, Vector3.zero, new Vector3(0.25f, 2.2f, 0.25f), Quaternion.identity, SnowflakeMaterial);
            Piece(root, Vector3.zero, new Vector3(2.2f, 0.25f, 0.25f), Quaternion.identity, SnowflakeMaterial);
            return root.gameObject;
        }

        static void Piece(Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(go.GetComponent<Collider>()); // decor only: never a physics obstacle
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void Dim(GameObject ring)
        {
            foreach (var r in ring.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
    }
}
