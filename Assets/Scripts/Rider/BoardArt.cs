using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Shapes the greybox board cube into a low-poly deck with raised, tapered tips and the UVs for the generated
    /// board atlases (DECISIONS D7.16). The atlas layout is shared with <c>scripts/art/build_board_textures.py</c>:
    /// u 0.00-0.20 deck top, 0.20-0.40 base, 0.40-0.46 rail edge.
    ///
    /// The mesh stays in the board transform's unit space (the prefab scales it to 0.34 x 0.07 x 1.7 m), so
    /// <see cref="RiderVisual"/>'s foot and hand board points keep their meaning. Applied from
    /// <see cref="RiderVisual.Init"/>, so the committed prefab needs no rebuild.
    /// </summary>
    public static class BoardArt
    {
        public const float TopU0 = 0f, TopU1 = 0.20f;
        public const float BaseU0 = 0.20f, BaseU1 = 0.40f;
        public const float EdgeU0 = 0.40f, EdgeU1 = 0.46f;

        const string DeckResourceDir = "Textures/Boards";
        const int Segments = 24;
        const int Ring = 8;
        const float Half = 0.5f;
        const float TipStart = 0.32f;   // |z| in board-transform units where the kick starts
        const float TipRise = 1.6f;     // 1.6 x the unit thickness = 0.112 m at the prefab scale
        const float TipHalfWidth = 0.30f;
        const float Bevel = 0.06f;

        static Mesh _deck;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Atlas for a board id, or null when the art has not been generated.</summary>
        public static Texture2D DeckFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return Resources.Load<Texture2D>($"{DeckResourceDir}/{id}_atlas");
        }

        /// <summary>Puts a board's atlas on its renderer; falls back to the flat def colour.</summary>
        public static void ApplyDeck(Renderer renderer, BoardDef board)
        {
            if (renderer == null) return;
            var deck = board != null ? DeckFor(board.Id) : null;
            var mat = renderer.material;
            mat.SetTexture(BaseMapId, deck);
            mat.SetColor(BaseColorId, deck != null ? Color.white : board != null ? board.Color : Color.white);
        }

        /// <summary>Replaces the prefab's board cube with the shaped deck and hides the legacy kick slabs.</summary>
        public static void Apply(Transform board)
        {
            if (board == null) return;
            var filter = board.GetComponent<MeshFilter>();
            if (filter == null) return;
            if (_deck == null) _deck = BuildDeck();
            filter.sharedMesh = _deck;
            foreach (string part in new[] { "NoseKick", "TailKick" })
            {
                var kick = board.Find(part);
                if (kick != null) kick.gameObject.SetActive(false);
            }
        }

        /// <summary>Tip rise at a board-space z (-0.5..0.5), in the same units as the board transform.</summary>
        public static float TipHeight(float z)
        {
            float t = Mathf.InverseLerp(TipStart, Half, Mathf.Abs(z));
            return TipRise * (t * t * (3f - 2f * t));
        }

        static Vector3[] CrossSection(float z)
        {
            float t = Mathf.InverseLerp(TipStart, Half, Mathf.Abs(z));
            float s = t * t * (3f - 2f * t);
            float hw = Mathf.Lerp(Half, TipHalfWidth, s);
            float rise = TipRise * s;
            float b = Bevel;
            return new[]
            {
                new Vector3(-hw + b, Half + rise, z),              // top-left
                new Vector3(hw - b, Half + rise, z),               // top-right
                new Vector3(hw, Half - b + rise, z),               // upper-right chamfer
                new Vector3(hw, -Half + b + rise, z),              // lower-right chamfer
                new Vector3(hw - b, -Half + rise, z),              // bottom-right
                new Vector3(-hw + b, -Half + rise, z),             // bottom-left
                new Vector3(-hw, -Half + b + rise, z),             // lower-left chamfer
                new Vector3(-hw, Half - b + rise, z),              // upper-left chamfer
            };
        }

        static Mesh BuildDeck()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var rings = new Vector3[Segments + 1][];
            for (int s = 0; s <= Segments; s++)
                rings[s] = CrossSection(Mathf.Lerp(-Half, Half, s / (float)Segments));

            for (int s = 0; s < Segments; s++)
            {
                var a = rings[s];
                var b = rings[s + 1];
                for (int i = 0; i < Ring; i++)
                {
                    int j = (i + 1) % Ring;
                    bool top = i == 0, bottom = i == 4;
                    // The base is seen from below, so mirror its U: the name reads the right way up in grabs.
                    float u0 = top ? TopU0 : bottom ? BaseU1 : EdgeU0;
                    float u1 = top ? TopU1 : bottom ? BaseU0 : EdgeU1;
                    var normal = new Vector3(-(a[j].y - a[i].y), a[j].x - a[i].x, 0f).normalized;
                    Quad(verts, uvs, tris,
                        a[i], a[j], b[j], b[i],
                        new Vector2(u0, V(a[i].z)), new Vector2(u1, V(a[i].z)),
                        new Vector2(u1, V(b[i].z)), new Vector2(u0, V(b[i].z)),
                        normal);
                }
            }

            Cap(verts, uvs, tris, rings[0], -1f);
            Cap(verts, uvs, tris, rings[Segments], 1f);

            var mesh = new Mesh { name = "BoardDeck", hideFlags = HideFlags.DontSave };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float V(float z) => (z + Half) / (2f * Half);

        static void Quad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
            {
                (b, d) = (d, b);
                (ub, ud) = (ud, ub);
            }
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        static void Cap(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3[] ring, float dir)
        {
            var centre = Vector3.zero;
            foreach (var p in ring) centre += p;
            centre /= ring.Length;
            var normal = Vector3.forward * dir;
            var uv = new Vector2((EdgeU0 + EdgeU1) * 0.5f, 0.5f);
            for (int i = 0; i < Ring; i++)
                Tri(verts, uvs, tris, centre, ring[i], ring[(i + 1) % Ring], uv, uv, uv, normal);
        }

        static void Tri(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
            {
                (b, c) = (c, b);
                (ub, uc) = (uc, ub);
            }
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }
    }
}
