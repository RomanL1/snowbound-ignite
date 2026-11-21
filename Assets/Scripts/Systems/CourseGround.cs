using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound
{
    /// <summary>
    /// The rideable ground of a shaped course (D7.9–D7.11): the slab as a ribbon along the <see cref="CourseInfo"/>
    /// centreline, invisible walls along both edges and at both ends, and powder/ice strips (GDD §1.2). Generated on load
    /// (and in the editor) from the shape, so scenes carry no large collider meshes. Kickers, rails and gates stay
    /// builder-placed objects.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CourseInfo))]
    public class CourseGround : MonoBehaviour
    {
        [Serializable]
        public struct Patch
        {
            public float Z0, Z1;
            public SurfaceType Type;
            public Material Material;
        }

        public float SlabStart = -30f, SlabEnd = 1600f;
        public Material SnowMaterial;
        public Patch[] Patches = new Patch[0];

        const float Step = 2f;          // rows along the course
        const int Across = 8;           // columns across (banked surfaces stay flat across, but walls need edges)
        const float WallHeight = 6f;
        const float PatchLift = 0.005f; // proud of the slab, so the ground probe hits it first

        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        bool _built;

        void Awake() => Build();
        void OnEnable() { if (!_built) Build(); }
        void OnDestroy() => Clear();

        public void Build()
        {
            Clear();
            var course = GetComponent<CourseInfo>();
            if (course == null) return;
            course.Rebuild();

            Spawn("Slab", Ribbon(course, SlabStart, SlabEnd, 0f), SnowMaterial, true, null);
            Spawn("WallL", Wall(course, -1f), null, true, null);
            Spawn("WallR", Wall(course, 1f), null, true, null);
            Spawn("BackWall", EndCap(course, SlabStart - 1f), null, true, null);
            Spawn("EndWall", EndCap(course, SlabEnd + 1f), null, true, null);
            for (int i = 0; i < Patches.Length; i++)
            {
                var p = Patches[i];
                Spawn($"{p.Type}_{i}", Ribbon(course, p.Z0, p.Z1, PatchLift), p.Material, true, p.Type);
            }
            _built = true;
        }

        void Clear()
        {
            foreach (var o in _owned)
                if (o != null)
                {
                    if (Application.isPlaying) Destroy(o);
                    else DestroyImmediate(o);
                }
            _owned.Clear();
            _built = false;
        }

        // ------------------------------------------------------------------ meshes (world-space vertices, root at identity)
        Mesh Ribbon(CourseInfo course, float z0, float z1, float lift)
        {
            int rows = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / Step));
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float z = Mathf.Lerp(z0, z1, (float)r / rows);
                float hw = course.HalfWidthAt(z);
                for (int c = 0; c <= Across; c++)
                {
                    float x = Mathf.Lerp(-hw, hw, (float)c / Across);
                    v.Add(Local(course.ToWorld(new Vector3(x, lift, z))));
                    uv.Add(new Vector2((float)c / Across, z / 100f));
                }
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < Across; c++)
            {
                int a = r * (Across + 1) + c, b = a + 1, d = a + Across + 1, e = d + 1;
                t.AddRange(new[] { a, d, e, a, e, b });
            }
            return MakeMesh("Ribbon", v, uv, t);
        }

        /// <summary>A two-sided vertical strip along one edge (-1 left, +1 right), from below the slab to above it.</summary>
        Mesh Wall(CourseInfo course, float side)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            int rows = Mathf.CeilToInt((SlabEnd - SlabStart) / Step);
            for (int r = 0; r <= rows; r++)
            {
                float z = Mathf.Lerp(SlabStart, SlabEnd, (float)r / rows);
                float x = side * (course.HalfWidthAt(z) + 0.5f);
                v.Add(Local(course.ToWorld(new Vector3(x, -1f, z))));
                v.Add(Local(course.ToWorld(new Vector3(x, WallHeight, z))));
            }
            for (int r = 0; r < rows; r++)
            {
                int a = r * 2, b = a + 1, c = a + 2, d = a + 3;
                t.AddRange(new[] { a, b, d, a, d, c, a, d, b, a, c, d }); // both faces
            }
            return MakeMesh("Wall", v, null, t);
        }

        Mesh EndCap(CourseInfo course, float z)
        {
            float hw = course.HalfWidthAt(z) + 1f;
            var v = new List<Vector3>
            {
                Local(course.ToWorld(new Vector3(-hw, -1f, z))), Local(course.ToWorld(new Vector3(-hw, WallHeight + 2f, z))),
                Local(course.ToWorld(new Vector3(hw, -1f, z))), Local(course.ToWorld(new Vector3(hw, WallHeight + 2f, z))),
            };
            var t = new List<int> { 0, 1, 3, 0, 3, 2, 0, 3, 1, 0, 2, 3 };
            return MakeMesh("EndCap", v, null, t);
        }

        Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        static Mesh MakeMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            if (uv != null) m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        void Spawn(string name, Mesh mesh, Material mat, bool collider, SurfaceType? surface)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            if (mat != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (surface.HasValue) go.AddComponent<Surface>().Type = surface.Value;
            _owned.Add(mesh);
            _owned.Add(go);
        }
    }
}
