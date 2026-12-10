using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// The static parts of the board, built once per level. Reference look: a flat square plate (700 px of a 780 px wide screen), a thin inset line
    /// 11 px inside the edge, four small screws 22 px from the corners, a peg dot on every empty cell and flush brushed-steel mirror plates.
    /// All sizes are given in reference pixels and converted with <c>u</c> = cells per reference pixel, so the plate keeps its proportions on every grid.
    /// World XZ: cell (x, y) is (x, -y).
    /// </summary>
    public sealed class BoardDecor
    {
        public Mesh BoardMesh, DecorMesh;
        /// <summary>The plate rectangle in world XZ: minX, minZ, maxX, maxZ. Cables are only drawn inside it.</summary>
        public Vector4 PlayRect;
        /// <summary>No exit slots any more: an empty (inverted) rect that contains no point.</summary>
        public static readonly Vector4 NoSlot = new Vector4(1f, 1f, 0f, 0f);
        /// <summary>Cells per reference pixel for this level.</summary>
        public float Unit;

        public const float CornerPx = 22f, InsetPx = 11f, InsetWidthPx = 2f, ScrewPx = 16f, ScrewFromCornerPx = 22f, DotPx = 4f;

        public static BoardDecor Build(Level level)
        {
            var d = new BoardDecor();
            float u = 1f / CableGeometry.CellPx(level);
            d.Unit = u;
            float side = CableGeometry.PlatePx * u;
            float cx = (level.W - 1) * 0.5f, cz = -(level.H - 1) * 0.5f;
            float x0 = cx - side * 0.5f, x1 = cx + side * 0.5f, z0 = cz - side * 0.5f, z1 = cz + side * 0.5f;
            d.PlayRect = new Vector4(x0, z0, x1, z1);

            var b = new MeshBuilder();
            var surface = MeshBuilder.Linear("#222830", 0f);
            Fan(b, Loop(x0, z0, x1, z1, CornerPx * u, 0f), 0f, surface);
            var lineA = Loop(x0, z0, x1, z1, CornerPx * u, InsetPx * u);
            var lineB = Loop(x0, z0, x1, z1, CornerPx * u, (InsetPx + InsetWidthPx) * u);
            Strip(b, lineA, 0.002f, lineB, 0.002f, MeshBuilder.Linear("#2e353f", 0f));
            d.BoardMesh = b.ToMesh("BoardPlate");

            // --- decor: dots, screws, mirrors ---
            var m = new MeshBuilder();
            var occupied = new bool[level.W * level.H];
            foreach (var a in level.Arrows) foreach (var c in a.Cells) occupied[c.Y * level.W + c.X] = true;
            var dot = MeshBuilder.Linear("#14181d", 0f);
            for (int y = 0; y < level.H; y++)
                for (int x = 0; x < level.W; x++)
                    if (!occupied[y * level.W + x] && level.MirrorAt(x, y) == '\0')
                        m.Disc(new Vector3(x, 0.004f, -y), DotPx * u, 10, dot);

            float off = ScrewFromCornerPx * u;
            var corners = new[] { new Vector3(x0 + off, 0f, z1 - off), new Vector3(x1 - off, 0f, z1 - off), new Vector3(x0 + off, 0f, z0 + off), new Vector3(x1 - off, 0f, z0 + off) };
            float r = ScrewPx * 0.5f * u;
            for (int i = 0; i < corners.Length; i++)
            {
                var p = corners[i];
                m.Disc(new Vector3(p.x, 0.005f, p.z), r * 1.18f, 14, MeshBuilder.Linear("#14181c", 0f));
                m.Disc(new Vector3(p.x, 0.007f, p.z), r, 14, MeshBuilder.Linear("#8d949c", 0f));
                float ang = (35f + i * 47f) * Mathf.Deg2Rad;
                Vector3 uu = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r * 0.8f, w = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * r * 0.16f;
                float y2 = 0.009f;
                m.FlatQuad(new Vector3(p.x, y2, p.z) - uu - w, new Vector3(p.x, y2, p.z) + uu - w, new Vector3(p.x, y2, p.z) + uu + w, new Vector3(p.x, y2, p.z) - uu + w,
                           MeshBuilder.Linear("#4a5058", 0f));
            }

            // --- mirrors: brushed-steel plates, flush with the board, 45 degrees ---
            foreach (var mr in level.Mirrors) AddMirror(m, mr);
            d.DecorMesh = m.ToMesh("BoardDecor");
            return d;
        }

        static void AddMirror(MeshBuilder m, Mirror mr)
        {
            float cx = mr.X, cz = -mr.Y;
            float sgn = mr.T == '/' ? 1f : -1f;                                // '/' rises to the right on screen, '\' falls
            var along = new Vector3(1f, 0f, sgn).normalized;
            var across = new Vector3(-along.z, 0f, along.x);
            const float half = 0.46f, hw = 0.10f;
            var centre = new Vector3(cx, 0f, cz);

            Quad(m, centre, along, across, half + 0.02f, hw + 0.025f, 0.006f, MeshBuilder.Linear("#161a1f", 0f));    // recess outline
            var bands = new[] { "#656b73", "#a1a7af", "#9aa0a8", "#a9afb7", "#9ca2aa", "#656b73" };
            float step = 2f * hw / bands.Length;
            for (int i = 0; i < bands.Length; i++)
            {
                float a0 = -hw + i * step, a1 = a0 + step;
                var col = MeshBuilder.Linear(bands[i], 0.55f);
                var n = Vector3.up;
                int v0 = m.Vertex(centre - along * half + across * a0 + Vector3.up * 0.012f, n, col);
                int v1 = m.Vertex(centre + along * half + across * a0 + Vector3.up * 0.012f, n, col);
                int v2 = m.Vertex(centre + along * half + across * a1 + Vector3.up * 0.012f, n, col);
                int v3 = m.Vertex(centre - along * half + across * a1 + Vector3.up * 0.012f, n, col);
                m.Quad(v0, v1, v2, v3);
            }
        }

        static void Quad(MeshBuilder m, Vector3 centre, Vector3 along, Vector3 across, float hl, float hw, float y, Color col)
        {
            var up = Vector3.up * y;
            m.FlatQuad(centre - along * hl - across * hw + up, centre + along * hl - across * hw + up, centre + along * hl + across * hw + up, centre - along * hl + across * hw + up, col);
        }

        // ---------- rounded-rectangle loops ----------

        const int ArcSegs = 8;
        struct LoopPt { public Vector2 P, Out; }

        /// <summary>Points of a rounded rectangle shrunk by <paramref name="inset"/>, with the outward direction at each. The count never depends on the sizes.</summary>
        static LoopPt[] Loop(float x0, float z0, float x1, float z1, float radius, float inset)
        {
            x0 += inset; z0 += inset; x1 -= inset; z1 -= inset;
            float r = Mathf.Max(0.002f, radius - inset);
            r = Mathf.Min(r, 0.5f * Mathf.Min(x1 - x0, z1 - z0));
            var cx = new[] { x1 - r, x0 + r, x0 + r, x1 - r };
            var cz = new[] { z1 - r, z1 - r, z0 + r, z0 + r };
            var pts = new LoopPt[4 * (ArcSegs + 1)];
            int n = 0;
            for (int c = 0; c < 4; c++)
                for (int k = 0; k <= ArcSegs; k++)
                {
                    float a = (c * 90f + 90f * k / ArcSegs) * Mathf.Deg2Rad;
                    var o = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    pts[n++] = new LoopPt { P = new Vector2(cx[c], cz[c]) + o * r, Out = o };
                }
            return pts;
        }

        static void Strip(MeshBuilder b, LoopPt[] a, float ya, LoopPt[] c, float yc, Color col)
        {
            int n = a.Length;
            var ia = new int[n]; var ic = new int[n];
            for (int i = 0; i < n; i++)
            {
                ia[i] = b.Vertex(new Vector3(a[i].P.x, ya, a[i].P.y), Vector3.up, col);
                ic[i] = b.Vertex(new Vector3(c[i].P.x, yc, c[i].P.y), Vector3.up, col);
            }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; b.Quad(ia[i], ia[j], ic[j], ic[i]); }
        }

        static void Fan(MeshBuilder b, LoopPt[] loop, float y, Color col)
        {
            float sx = 0, sz = 0; foreach (var p in loop) { sx += p.P.x; sz += p.P.y; }
            int c = b.Vertex(new Vector3(sx / loop.Length, y, sz / loop.Length), Vector3.up, col);
            var idx = new int[loop.Length];
            for (int i = 0; i < loop.Length; i++) idx[i] = b.Vertex(new Vector3(loop[i].P.x, y, loop[i].P.y), Vector3.up, col);
            for (int i = 0; i < loop.Length; i++) b.Tri(c, idx[i], idx[(i + 1) % loop.Length]);
        }
    }
}
