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
                for (int i = 0; i < Layout.Gates.Length; i++) SpawnGate(course, Layout.Gates[i], i);

            _showoff = game.ActiveRules == GameMode.Showoff;
            _ringUsed = new bool[Layout.Rings.Length];
            _flakeUsed = new bool[Layout.Snowflakes.Length];
            if (!_showoff) return;
            foreach (var r in Layout.Rings) _ringObjs.Add(SpawnRing(course, r));
            foreach (var f in Layout.Snowflakes) _flakeObjs.Add(SpawnSnowflake(course, f));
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

        /// <summary>Spawns every gate, ring and snowflake regardless of mode, for the editor track preview.</summary>
        public void SpawnAllForPreview()
        {
            var course = GetComponent<CourseInfo>();
            if (Layout == null || course == null) return;
            course.Rebuild();
            for (int i = 0; i < Layout.Gates.Length; i++) SpawnGate(course, Layout.Gates[i], i);
            foreach (var r in Layout.Rings) SpawnRing(course, r).hideFlags = HideFlags.DontSave;
            foreach (var f in Layout.Snowflakes) SpawnSnowflake(course, f).hideFlags = HideFlags.DontSave;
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

        // ------------------------------------------------------------------ visuals (procedural props, no colliders; D7.1)
        void SpawnGate(CourseInfo course, CourseLayout.Gate g, int index)
        {
            var mat = index % 2 == 0 ? GateMaterial : GateAltMaterial;
            Piece($"Checkpoint_{index + 1}", course, new Vector3(g.X, 0f, g.Z), PropMeshes.Arch(g.Width / 2f, 7.5f, 0.55f), mat);
        }

        GameObject SpawnRing(CourseInfo course, CourseLayout.Ring r)
        {
            var mat = r.Multiplier >= 5 ? Ring5Material : r.Multiplier >= 3 ? Ring3Material : Ring2Material;
            return Piece($"Ring_x{r.Multiplier}", course, new Vector3(r.X, r.Height, r.Z), PropMeshes.Ring(r.Radius), mat);
        }

        GameObject SpawnSnowflake(CourseInfo course, CourseLayout.Snowflake f) =>
            Piece("GoldenSnowflake", course, new Vector3(f.X, f.Height, f.Z), PropMeshes.Snowflake(), SnowflakeMaterial);

        /// <summary>Places a prop at a course-local point, facing down the course frame there (D7.9).</summary>
        static GameObject Piece(string name, CourseInfo course, Vector3 local, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(course.transform, true);
            go.transform.SetPositionAndRotation(course.ToWorld(local), course.RotationAt(local.z));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        static void Dim(GameObject ring)
        {
            foreach (var r in ring.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
    }
}
