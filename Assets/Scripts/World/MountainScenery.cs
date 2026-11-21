using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound
{
    /// <summary>
    /// Procedural scenery around a track (D7.1): faceted snow banks and ridges on both sides of the run, a pine forest on
    /// the banks and a ring of distant peaks. Visual only, no colliders: the slab, walls and edge trees the builder
    /// places stay the gameplay geometry. Built from <see cref="Seed"/> and <see cref="Theme"/> when the scene loads, so
    /// the repo carries no mesh assets; skipped when there is no GPU (headless checks).
    /// Lives on the Course object, so the banks and forest are built in the course frame (local +Z downhill).
    /// </summary>
    public class MountainScenery : MonoBehaviour
    {
        public MountainTheme Theme;
        public int Seed = 7;
        [Tooltip("Course-frame extent of the slab the banks wrap around.")]
        public float SlabStart = -30f, SlabEnd = 1600f, HalfWidth = 45f, CourseLength = 1520f;
        public Material TerrainMaterial, PineMaterial, PeakMaterial;

        const float CorridorEdge = 44f;   // terrain inside this is sunk under the slab
        const float ChunkLength = 300f;   // forest chunks along the course, for culling

        readonly List<Object> _owned = new List<Object>();

        void Awake()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Build();
        }

        void OnDestroy() => Clear();

        /// <summary>(Re)generates everything. Also called by the editor preview, where nothing gets saved.</summary>
        public void Build()
        {
            Clear();
            if (Theme == null) return;
            var rnd = new System.Random(Seed);
            BuildTerrain();
            BuildForest(rnd);
            BuildPeaks(rnd);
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
        }

        // ------------------------------------------------------------------ terrain
        /// <summary>Course-frame height of the scenery surface (metres along the slab normal; slab top = 0).</summary>
        public float Height(float x, float z)
        {
            float ax = Mathf.Abs(x);
            float behind = Mathf.Max(0f, SlabStart - z);   // uphill of the start deck
            float rise = behind * 0.45f;
            if (ax <= CorridorEdge + 0.01f)
                return z > SlabStart && z < SlabEnd ? -2.5f : rise;

            float d = ax - HalfWidth;
            float side = x < 0f ? 0f : 57f;
            float n1 = Mathf.PerlinNoise((ax + side * 7f) * 0.006f + Seed, z * 0.006f);
            float n2 = Mathf.PerlinNoise(ax * 0.021f + side, z * 0.021f + Seed * 0.37f);
            float h = 7f * Smooth(0f, 10f, d) + d * 0.08f + (n1 * 0.7f + n2 * 0.3f - 0.35f) * Mathf.Min(d, 120f) * 0.35f;
            float r = Mathf.Max(0f, d - 90f) / 550f;
            h += Mathf.Pow(r, 1.4f) * Theme.RidgeHeight * (0.5f + 0.8f * Mathf.PerlinNoise(z * 0.0025f + side, Seed * 0.1f));
            h += (Mathf.PerlinNoise(ax * 0.03f + side, z * 0.03f) - 0.5f) * Mathf.Clamp(d - 60f, 0f, 200f) * 0.25f;
            return h + rise;
        }

        void BuildTerrain()
        {
            float[] bank = { 45.5f, 47f, 50f, 54f, 60f, 68f, 80f, 96f, 118f, 146f, 180f, 225f, 280f, 350f, 430f, 520f, 620f, 740f };
            var xs = new List<float> { 0f, 20f, CorridorEdge, -20f, -CorridorEdge };
            foreach (float b in bank) { xs.Add(b); xs.Add(-b); }
            xs.Sort();

            var zs = new List<float> { SlabStart - 0.5f, SlabStart + 0.5f, SlabEnd - 0.5f, SlabEnd + 0.5f };
            for (float z = -700f; z <= 2700f; z += 35f)
                if (Mathf.Abs(z - SlabStart) > 2f && Mathf.Abs(z - SlabEnd) > 2f) zs.Add(z);
            zs.Sort();

            // Four chunks along the course so off-screen ones cull.
            int rowsPerChunk = Mathf.CeilToInt((zs.Count - 1) / 4f);
            for (int c = 0; c * rowsPerChunk < zs.Count - 1; c++)
            {
                var md = new MeshData();
                int r0 = c * rowsPerChunk, r1 = Mathf.Min(zs.Count - 1, r0 + rowsPerChunk);
                for (int j = r0; j < r1; j++)
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    Vector3 a = P(xs[i], zs[j]), b = P(xs[i + 1], zs[j]), cc = P(xs[i + 1], zs[j + 1]), d = P(xs[i], zs[j + 1]);
                    TerrainTri(md, a, d, cc);
                    TerrainTri(md, a, cc, b);
                }
                Spawn($"Terrain{c}", transform, md, TerrainMaterial, ShadowCastingMode.On);
            }

            Vector3 P(float x, float z) => new Vector3(x, Height(x, z), z);
        }

        void TerrainTri(MeshData md, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 mid = (a + b + c) / 3f;
            float grain = Mathf.PerlinNoise(mid.x * 0.05f + 3.3f, mid.z * 0.05f);
            // The berm beside the run is packed snow however steep; rock starts further out.
            bool rock = Mathf.Abs(mid.x) > HalfWidth + 18f && n.y < 0.78f + grain * 0.1f;
            Color col = rock
                ? Theme.Rock * (0.85f + grain * 0.3f)
                : Theme.Snow * (0.95f + grain * 0.05f);
            col.a = 1f;
            md.Tri(a, b, c, col);
        }

        // ------------------------------------------------------------------ forest
        void BuildForest(System.Random rnd)
        {
            var chunks = new Dictionary<int, MeshData>();
            Quaternion upright = Quaternion.Inverse(transform.rotation); // world up in the course frame
            for (int side = -1; side <= 1; side += 2)
            for (int t = 0; t < Theme.ForestTrees; t++)
            {
                float z = Mathf.Lerp(SlabStart - 220f, SlabEnd + 320f, (float)rnd.NextDouble());
                float d = 2.5f + Mathf.Pow((float)rnd.NextDouble(), 2.2f) * 190f;
                float x = side * (HalfWidth + d);
                float yaw = (float)rnd.NextDouble() * 360f;
                float scale = Mathf.Lerp(0.9f, 1.7f, (float)rnd.NextDouble()) * (1f + d / 200f);
                // Clearings and no trees on steep faces.
                if (Mathf.PerlinNoise(x * 0.012f + Seed, z * 0.012f) < 0.28f) continue;
                if (Mathf.Abs(Height(x + 2f, z) - Height(x - 2f, z)) / 4f > 0.85f) continue;

                var pos = new Vector3(x, Height(x, z) - 0.25f, z);
                int key = Mathf.FloorToInt(z / ChunkLength) * 2 + (side > 0 ? 1 : 0);
                if (!chunks.TryGetValue(key, out var md)) chunks[key] = md = new MeshData();
                AddPine(md, Matrix4x4.TRS(pos, upright * Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale), Theme, rnd, d < 60f);
            }
            foreach (var kv in chunks)
                Spawn($"Forest{kv.Key}", transform, kv.Value, PineMaterial, ShadowCastingMode.On);
        }

        /// <summary>
        /// One low-poly pine: a six-sided trunk and three cone tiers, needles below and a snow-dusted tip on each tier.
        /// About 5.6 m tall at scale 1. Shared with the builder's edge trees.
        /// </summary>
        public static void AddPine(MeshData md, Matrix4x4 m, MountainTheme theme, System.Random rnd, bool trunk = true)
        {
            const int sides = 6;
            Color needles = theme.PineNeedles, snow = theme.PineSnow, bark = theme.Trunk;
            if (trunk)
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = Ring(s, 0.22f, 0f), b = Ring(s + 1, 0.22f, 0f), c = Ring(s + 1, 0.18f, 1.4f), d = Ring(s, 0.18f, 1.4f);
                    md.Quad(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(d), m.MultiplyPoint3x4(c), m.MultiplyPoint3x4(b), bark);
                }
            for (int k = 0; k < 3; k++)
            {
                float baseY = 1.0f + k * 1.25f, h = 2.3f - k * 0.25f, r = 1.65f - k * 0.42f;
                float twist = (float)(rnd?.NextDouble() ?? 0.5) * 60f + k * 30f;
                float shadeJitter = 0.9f + (float)(rnd?.NextDouble() ?? 0.5) * 0.2f;
                Color tier = needles * shadeJitter;
                tier.a = 1f;
                Vector3 apex = m.MultiplyPoint3x4(new Vector3(0f, baseY + h, 0f));
                for (int s = 0; s < sides; s++)
                {
                    Vector3 o0 = m.MultiplyPoint3x4(Ring(s, r, baseY - 0.15f, twist)), o1 = m.MultiplyPoint3x4(Ring(s + 1, r, baseY - 0.15f, twist));
                    Vector3 i0 = m.MultiplyPoint3x4(Ring(s, r * 0.45f, baseY + h * 0.5f, twist)), i1 = m.MultiplyPoint3x4(Ring(s + 1, r * 0.45f, baseY + h * 0.5f, twist));
                    md.Quad(o0, i0, i1, o1, tier);
                    md.Tri(i0, apex, i1, snow);
                    if (k == 0) md.Tri(o1, m.MultiplyPoint3x4(new Vector3(0f, baseY + 0.3f, 0f)), o0, needles * 0.6f);
                }
            }

            static Vector3 Ring(int s, float radius, float y, float twistDeg = 0f)
            {
                float a = (s * 60f + twistDeg) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }
        }

        // ------------------------------------------------------------------ distant peaks
        void BuildPeaks(System.Random rnd)
        {
            // World space: the peaks stand upright, ringed around the middle of the course.
            var root = new GameObject("DistantPeaks") { hideFlags = HideFlags.DontSave };
            _owned.Add(root);
            Vector3 centre = transform.TransformPoint(new Vector3(0f, 0f, CourseLength * 0.5f));
            var md = new MeshData();
            for (int p = 0; p < Theme.DistantPeaks; p++)
            {
                float ang = (p + (float)rnd.NextDouble() * 0.6f) / Theme.DistantPeaks * Mathf.PI * 2f;
                float dist = Mathf.Lerp(1250f, 1700f, (float)rnd.NextDouble());
                float height = Mathf.Lerp(Theme.PeakHeightMin, Theme.PeakHeightMax, (float)rnd.NextDouble());
                // Keep every base well clear of the run (the course is ~1.5 km long, so ~800 m from its middle).
                float radius = Mathf.Min(height * Mathf.Lerp(0.6f, 0.9f, (float)rnd.NextDouble()), dist - 950f);
                var basePos = centre + new Vector3(Mathf.Sin(ang) * dist, -260f, Mathf.Cos(ang) * dist);
                AddPeak(md, basePos, height + 260f, radius, rnd);
            }
            Spawn("Peaks", root.transform, md, PeakMaterial, ShadowCastingMode.Off);
        }

        void AddPeak(MeshData md, Vector3 basePos, float height, float radius, System.Random rnd)
        {
            const int sides = 9;
            float[] ringH = { 0f, 0.38f, 0.72f };
            float[] ringR = { 1f, 0.62f, 0.27f };
            var rings = new Vector3[ringH.Length, sides];
            for (int k = 0; k < ringH.Length; k++)
            for (int s = 0; s < sides; s++)
            {
                float a = (s + (float)rnd.NextDouble() * 0.5f) / sides * Mathf.PI * 2f;
                float rr = radius * ringR[k] * Mathf.Lerp(0.75f, 1.2f, (float)rnd.NextDouble());
                float hh = height * (ringH[k] + ((float)rnd.NextDouble() - 0.5f) * 0.08f * k);
                rings[k, s] = basePos + new Vector3(Mathf.Cos(a) * rr, hh, Mathf.Sin(a) * rr);
            }
            Vector3 apex = basePos + new Vector3(((float)rnd.NextDouble() - 0.5f) * radius * 0.3f, height, ((float)rnd.NextDouble() - 0.5f) * radius * 0.3f);
            float snowLine = basePos.y + height * Mathf.Lerp(0.6f, 0.72f, (float)rnd.NextDouble());

            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                float y = (a.y + b.y + c.y) / 3f;
                bool snow = y > snowLine || (n.y > 0.8f && y > snowLine - height * 0.2f);
                Color col = snow ? Theme.Snow : Theme.Rock * Mathf.Lerp(0.8f, 1.05f, Mathf.PerlinNoise(a.x * 0.01f, a.z * 0.01f));
                col.a = 1f;
                md.Tri(a, b, c, col);
            }

            for (int k = 0; k + 1 < ringH.Length; k++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                Face(rings[k, s], rings[k + 1, s], rings[k + 1, s1]);
                Face(rings[k, s], rings[k + 1, s1], rings[k, s1]);
            }
            int top = ringH.Length - 1;
            for (int s = 0; s < sides; s++) Face(rings[top, s], apex, rings[top, (s + 1) % sides]);
        }

        // ------------------------------------------------------------------ mesh plumbing
        void Spawn(string name, Transform parent, MeshData md, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var mesh = md.ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows;
            mr.receiveShadows = true;
            _owned.Add(mesh);
            if (parent == transform) _owned.Add(go);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Flat-shaded mesh under construction: every triangle gets its own vertices and one colour.</summary>
        public class MeshData
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                // Vertex colours reach the shader as-is; the palette is authored in sRGB like material colours.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) col = col.linear;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _c.Add(col); _c.Add(col); _c.Add(col);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            /// <summary>Quad a-b-c-d, wound so the front faces the viewer when the corners run clockwise.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {
                Tri(a, b, c, col);
                Tri(a, c, d, col);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_v);
                mesh.SetColors(_c);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
