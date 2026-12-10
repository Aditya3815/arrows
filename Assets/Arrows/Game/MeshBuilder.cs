using System.Collections.Generic;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>Collects vertex-coloured geometry (position, normal, colour) for the static board decor. Used at level load only.</summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();

        public int Count => _v.Count;

        /// <summary>Linear colour; alpha = how much light shapes it (0 flat, 1 lit).</summary>
        public static Color Linear(string hex, float lit)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c = c.linear; c.a = lit;
            return c;
        }

        public int Vertex(Vector3 p, Vector3 n, Color c) { _v.Add(p); _n.Add(n); _c.Add(c); return _v.Count - 1; }
        public void Tri(int a, int b, int c) { _t.Add(a); _t.Add(b); _t.Add(c); }
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>Flat quad facing up, corners given counter-clockwise seen from above (x right, z up on screen).</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            var n = Vector3.up;
            Quad(Vertex(a, n, col), Vertex(b, n, col), Vertex(c, n, col), Vertex(d, n, col));
        }

        public void Disc(Vector3 centre, float radius, int segments, Color col)
        {
            int c0 = Vertex(centre, Vector3.up, col);
            int first = -1, prev = -1;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                int v = Vertex(centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), Vector3.up, col);
                if (first < 0) first = v;
                if (prev >= 0) Tri(c0, v, prev);
                prev = v;
            }
            Tri(c0, first, prev);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v); m.SetNormals(_n); m.SetColors(_c); m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
