using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound
{
    /// <summary>
    /// Procedural scenery around a track (D7.1): faceted snow banks and ridges on both sides of the run, a pine forest on
    /// the banks and a ring of distant peaks. Visual only, no colliders: <see cref="CourseGround"/>, kickers and edge
    /// trees stay the gameplay geometry. Built from <see cref="Seed"/> and <see cref="Theme"/> when the scene loads, so
    /// the repo carries no mesh assets; skipped when there is no GPU (headless checks).
    /// Follows the course centreline (D7.9): a near band of bank strips hugs the run (narrower on the inside of tight
    /// bends so it never folds), and a far world-space height grid, sharing the same height function, carries the
    /// ridges. Heights are measured from the run's edge by (distance past the edge d, distance along the course z).
    /// </summary>
    public class MountainScenery : MonoBehaviour
    {
        public MountainTheme Theme;
        public int Seed = 7;
        [Tooltip("Course-frame extent of the slab the banks wrap around.")]
        public float SlabStart = -30f, SlabEnd = 1600f, CourseLength = 1520f;
        public Material TerrainMaterial, PineMaterial, PeakMaterial;

        const float ChunkLength = 300f;   // forest and band chunks along the course, for culling
        const float NearReach = 60f;      // near band width past the edge on straights
        const float FarCell = 25f;        // far grid spacing
        const float FarMargin = 800f;     // far grid reaches this far past the course's bounding box
        static readonly float[] BandD = { -1.5f, 0.5f, 2f, 5f, 9f, 14f, 20f, 28f, 38f, 49f, 60f };

        readonly List<Object> _owned = new List<Object>();
        CourseInfo _course;

        void Awake()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Build();
        }

        void OnDestroy() => Clear();

        /// <summary>(Re)generates everything. Also called by the editor preview, where nothing gets saved.</summary>
        public void Build()
        {
            Clear();
            _course = GetComponent<CourseInfo>();
            if (Theme == null || _course == null) return;
            _course.Rebuild();
            var rnd = new System.Random(Seed);
            BuildBands();
            BuildFarGrid();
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

        // ------------------------------------------------------------------ height
        /// <summary>Bank height above the run's edge at d metres past the edge, z along the course, on side -1/+1.</summary>
        public float BankHeight(float d, float z, float side)
        {
            d = Mathf.Max(0f, d);
            float s = side < 0f ? 0f : 57f;
            float n1 = Mathf.PerlinNoise((d + s * 7f) * 0.006f + Seed, z * 0.006f);
            float n2 = Mathf.PerlinNoise(d * 0.021f + s, z * 0.021f + Seed * 0.37f);
            float h = 7f * Smooth(0f, 10f, d) + d * 0.08f + (n1 * 0.7f + n2 * 0.3f - 0.35f) * Mathf.Min(d, 120f) * 0.35f;
            float r = Mathf.Max(0f, d - 90f) / 550f;
            h += Mathf.Pow(r, 1.4f) * Theme.RidgeHeight * (0.5f + 0.8f * Mathf.PerlinNoise(z * 0.0025f + s, Seed * 0.1f));
            h += (Mathf.PerlinNoise(d * 0.03f + s, z * 0.03f) - 0.5f) * Mathf.Clamp(d - 60f, 0f, 200f) * 0.25f;
            return h + Rise(z);
        }

        /// <summary>Extra height uphill of the start deck, so the run starts in a bowl.</summary>
        float Rise(float z) => Mathf.Max(0f, SlabStart - z) * 0.45f;

        /// <summary>Edge point on the (possibly banked) run surface, and the horizontal outward direction there.</summary>
        void Edge(float z, float side, out Vector3 edge, out Vector3 outward)
        {
            edge = _course.ToWorld(new Vector3(side * _course.HalfWidthAt(z), 0f, z));
            Vector3 across = _course.AcrossAt(z) * side;
            outward = new Vector3(across.x, 0f, across.z).normalized;
        }

        /// <summary>How far the near band may reach at z on this side: shorter on the inside of a bend (no folding).</summary>
        float Reach(float z, float side)
        {
            float yawRate = (_course.YawAt(z + 10f) - _course.YawAt(z - 10f)) / 20f; // deg/m, + = right turn
            if (yawRate * side >= 0f || Mathf.Abs(yawRate) < 1e-4f) return NearReach;  // outside of the bend
            float radius = 57.2958f / Mathf.Abs(yawRate);
            return Mathf.Clamp((radius - _course.HalfWidthAt(z)) * 0.75f, 12f, NearReach);
        }

        /// <summary>A world point on the bank: d past the edge at z on a side, scaled into this row's reach.</summary>
        Vector3 BankPoint(float z, float side, float d, float reach)
        {
            Edge(z, side, out var edge, out var outward);
            if (d < 0f) return _course.ToWorld(new Vector3(side * (_course.HalfWidthAt(z) + d), -2.5f, z)); // tucked under the slab
            float dd = d * reach / NearReach;
            return edge + outward * dd + Vector3.up * BankHeight(dd, z, side);
        }

        // ------------------------------------------------------------------ near band
        void BuildBands()
        {
            for (int side = -1; side <= 1; side += 2)
            for (float c0 = SlabStart; c0 < SlabEnd; c0 += ChunkLength)
            {
                var md = new MeshData();
                float c1 = Mathf.Min(SlabEnd, c0 + ChunkLength);
                for (float z = c0; z < c1 - 0.01f; z += 6f)
                {
                    float z1 = Mathf.Min(c1, z + 6f);
                    float r0 = Reach(z, side), r1 = Reach(z1, side);
                    for (int k = 0; k + 1 < BandD.Length; k++)
                    {
                        Vector3 a = BankPoint(z, side, BandD[k], r0), b = BankPoint(z, side, BandD[k + 1], r0);
                        Vector3 c = BankPoint(z1, side, BandD[k + 1], r1), d = BankPoint(z1, side, BandD[k], r1);
                        PropMeshes.QuadFacing(md, L(a), L(b), L(c), L(d), Vector3.up, TerrainColour(a, b, c, BandD[k + 1]));
                    }
                }
                Spawn($"Bank{side}_{c0:0}", transform, md, TerrainMaterial, ShadowCastingMode.On);
            }
        }

        // ------------------------------------------------------------------ far grid
        void BuildFarGrid()
        {
            var b = new Bounds(_course.ToWorld(Vector3.zero), Vector3.zero);
            for (float z = SlabStart; z <= SlabEnd; z += 20f) b.Encapsulate(_course.ToWorld(new Vector3(0f, 0f, z)));
            float x0 = b.min.x - FarMargin, x1 = b.max.x + FarMargin, z0 = b.min.z - FarMargin, z1 = b.max.z + FarMargin;
            int nx = Mathf.CeilToInt((x1 - x0) / FarCell), nz = Mathf.CeilToInt((z1 - z0) / FarCell);
            var h = new Vector3[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
                h[i, j] = FarPoint(new Vector3(x0 + i * FarCell, 0f, z0 + j * FarCell));

            // Chunked along world Z so off-screen strips cull.
            int rowsPer = Mathf.Max(1, Mathf.CeilToInt(ChunkLength / FarCell));
            for (int j0 = 0; j0 < nz; j0 += rowsPer)
            {
                var md = new MeshData();
                for (int j = j0; j < Mathf.Min(nz, j0 + rowsPer); j++)
                for (int i = 0; i < nx; i++)
                {
                    Vector3 a = h[i, j], bb = h[i + 1, j], c = h[i + 1, j + 1], d = h[i, j + 1];
                    TerrainTriUp(md, a, d, c);
                    TerrainTriUp(md, a, c, bb);
                }
                Spawn($"Far{j0}", transform, md, TerrainMaterial, ShadowCastingMode.Off);
            }
        }

        /// <summary>Far grid height at a world XZ: the bank height by distance past the run's edge, sunk where the near band
        /// or the slab cover it.</summary>
        Vector3 FarPoint(Vector3 p)
        {
            Locate(p, out float z, out float lateral);
            float side = lateral < 0f ? -1f : 1f;
            float hw = _course.HalfWidthAt(z);
            float d = Mathf.Abs(lateral) - hw;
            bool alongSlab = z > SlabStart - 5f && z < SlabEnd + 5f;
            Vector3 edge = _course.ToWorld(new Vector3(side * Mathf.Min(Mathf.Abs(lateral), hw), 0f, z));
            float y;
            if (alongSlab && d < Reach(z, side) - FarCell * 1.2f) y = edge.y - 14f;               // under the band / slab
            else if (d < 0f) y = _course.ToWorld(new Vector3(0f, 0f, z)).y + Rise(z) - (alongSlab ? 14f : 0.05f);
            else y = edge.y + BankHeight(d, z, side);
            p.y = y;
            return L(p);
        }

        /// <summary>Distance along the course and signed horizontal offset from the centreline for a world XZ point.</summary>
        void Locate(Vector3 p, out float z, out float lateral)
        {
            Vector3 l = _course.ToLocalFlat(p);
            z = l.z;
            lateral = l.x;
        }

        void TerrainTriUp(MeshData md, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y < 0f) (b, c) = (c, b);
            md.Tri(a, b, c, TerrainColour(a, b, c, 999f));
        }

        Color TerrainColour(Vector3 a, Vector3 b, Vector3 c, float dOut)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.y < 0f) n = -n;
            Vector3 mid = (a + b + c) / 3f;
            float grain = Mathf.PerlinNoise(mid.x * 0.05f + 3.3f, mid.z * 0.05f);
            // The berm beside the run is packed snow however steep; rock starts further out.
            bool rock = dOut > 18f && n.y < 0.78f + grain * 0.1f;
            Color col = rock ? Theme.Rock * (0.85f + grain * 0.3f) : Theme.Snow * (0.95f + grain * 0.05f);
            col.a = 1f;
            return col;
        }

        Vector3 L(Vector3 world) => transform.InverseTransformPoint(world);

        // ------------------------------------------------------------------ forest
        void BuildForest(System.Random rnd)
        {
            var chunks = new Dictionary<int, MeshData>();
            for (int side = -1; side <= 1; side += 2)
            for (int t = 0; t < Theme.ForestTrees; t++)
            {
                float z = Mathf.Lerp(SlabStart - 220f, SlabEnd + 320f, (float)rnd.NextDouble());
                float d = 2.5f + Mathf.Pow((float)rnd.NextDouble(), 2.2f) * 190f;
                float yaw = (float)rnd.NextDouble() * 360f;
                float scale = Mathf.Lerp(0.9f, 1.7f, (float)rnd.NextDouble()) * (1f + d / 200f);
                Edge(z, side, out var edge, out var outward);
                Vector3 guess = edge + outward * d;
                // Re-locate: on the inside of a bend the guess may land nearer another stretch of the run.
                Locate(guess, out float zz, out float lat);
                float dd = Mathf.Abs(lat) - _course.HalfWidthAt(zz);
                if (dd < 2.5f) continue;
                float sd = lat < 0f ? -1f : 1f;
                // Clearings and no trees on steep faces.
                if (Mathf.PerlinNoise(dd * 0.012f + Seed + sd * 31f, zz * 0.012f) < 0.28f) continue;
                if (Mathf.Abs(BankHeight(dd + 2f, zz, sd) - BankHeight(dd - 2f, zz, sd)) / 4f > 0.85f) continue;
                Vector3 e2 = _course.ToWorld(new Vector3(sd * _course.HalfWidthAt(zz), 0f, zz));
                float y = e2.y + BankHeight(dd, zz, sd); // band and far grid share this height
                var pos = new Vector3(guess.x, y - 0.25f, guess.z);
                int key = Mathf.FloorToInt(zz / ChunkLength) * 2 + (sd > 0 ? 1 : 0);
                if (!chunks.TryGetValue(key, out var md)) chunks[key] = md = new MeshData();
                AddPine(md, Matrix4x4.TRS(L(pos), Quaternion.Inverse(transform.rotation) * Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale), Theme, rnd, dd < 60f);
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
            Vector3 centre = _course.ToWorld(new Vector3(0f, 0f, CourseLength * 0.5f));
            var md = new MeshData();
            for (int p = 0; p < Theme.DistantPeaks; p++)
            {
                float ang = (p + (float)rnd.NextDouble() * 0.6f) / Theme.DistantPeaks * Mathf.PI * 2f;
                float dist = Mathf.Lerp(1250f, 1700f, (float)rnd.NextDouble());
                float height = Mathf.Lerp(Theme.PeakHeightMin, Theme.PeakHeightMax, (float)rnd.NextDouble());
                // Keep every base well clear of the run (the course is ~1.5 km long, so ~800 m from its middle).
                float radius = Mathf.Min(height * Mathf.Lerp(0.6f, 0.9f, (float)rnd.NextDouble()), dist - 950f);
                var basePos = centre + new Vector3(Mathf.Sin(ang) * dist, -260f, Mathf.Cos(ang) * dist);
                // A curved course can swing toward a peak: keep every base well clear of the run.
                Locate(basePos, out float pz, out float plat);
                Vector3 nearest = _course.ToWorld(new Vector3(Mathf.Clamp(plat, -40f, 40f), 0f, Mathf.Clamp(pz, SlabStart, SlabEnd)));
                float clear = new Vector2(basePos.x - nearest.x, basePos.z - nearest.z).magnitude;
                radius = Mathf.Min(radius, clear - 350f);
                if (radius < 150f) continue;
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
