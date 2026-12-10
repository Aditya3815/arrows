using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// The static parts of the board, built once per level: plate with raised bezel ring (bevelled), play surface, inset line, four decorative
    /// screws, peg dots on empty cells, exit slots cut into the ring, and flush brushed-steel mirror plates. World XZ: cell (x, y) is (x, -y).
    /// </summary>
    public sealed class BoardDecor
    {
        public const float RingTop = 0.06f;                           // bezel ring height above the play surface
        const float SlotHalfWidth = 0.33f;

        public Mesh BoardMesh, DecorMesh;
        /// <summary>Play area in world XZ: minX, minZ, maxX, maxZ. Cables are only drawn inside it (and inside their own exit slot).</summary>
        public Vector4 PlayRect;
        /// <summary>Per cable: its exit slot in world XZ (zero rect when the cable has no exit).</summary>
        public Vector4[] SlotRects;

        public static BoardDecor Build(Level level)
        {
            var d = new BoardDecor();
            float x0 = -0.5f, x1 = level.W - 0.5f, z0 = -(level.H - 0.5f), z1 = 0.5f;
            d.PlayRect = new Vector4(x0, z0, x1, z1);
            float ring = BoardStage.RingWidth;

            var frame = "#2e353f"; var board = "#222830";
            var b = new MeshBuilder();

            // --- bezel ring: wall, outer chamfer, flat top, inner chamfer down to the play surface ---
            var l0 = Loop(x0 - ring, z0 - ring, x1 + ring, z1 + ring, 0.55f, 0f);
            var l1 = Loop(x0 - ring, z0 - ring, x1 + ring, z1 + ring, 0.55f, 0f);
            var l2 = Loop(x0 - ring, z0 - ring, x1 + ring, z1 + ring, 0.55f, 0.07f);
            var l3 = Loop(x0 - ring, z0 - ring, x1 + ring, z1 + ring, 0.55f, ring - 0.10f);
            var l4 = Loop(x0, z0, x1, z1, 0.12f, 0f);                                     // = the play area edge
            var frameCol = MeshBuilder.Linear(frame, 1f);
            Strip(b, l0, -0.05f, 1f, 0f, l1, 0.02f, 1f, 0f, frameCol);                    // outer wall
            Strip(b, l1, 0.02f, 0.75f, 0.66f, l2, RingTop, 0.75f, 0.66f, frameCol);       // outer chamfer
            Strip(b, l2, RingTop, 0f, 1f, l3, RingTop, 0f, 1f, frameCol);                 // flat top
            Strip(b, l3, RingTop, -0.75f, 0.66f, l4, 0f, -0.75f, 0.66f, frameCol);        // inner chamfer

            // --- play surface and a thin inset line ---
            var surface = MeshBuilder.Linear(board, 1f);
            Fan(b, l4, 0f, surface);
            var lineA = Loop(x0, z0, x1, z1, 0.12f, 0.17f);
            var lineB = Loop(x0, z0, x1, z1, 0.12f, 0.21f);
            Strip(b, lineA, 0.003f, 0f, 1f, lineB, 0.003f, 0f, 1f, MeshBuilder.Linear("#2b323b", 0f));
            d.BoardMesh = b.ToMesh("BoardPlate");

            // --- decor: dots, screws, slots, mirrors ---
            var m = new MeshBuilder();
            var occupied = new bool[level.W * level.H];
            foreach (var a in level.Arrows) foreach (var c in a.Cells) occupied[c.Y * level.W + c.X] = true;
            var dot = MeshBuilder.Linear("#14181d", 0f);
            for (int y = 0; y < level.H; y++)
                for (int x = 0; x < level.W; x++)
                    if (!occupied[y * level.W + x] && level.MirrorAt(x, y) == '\0')
                        m.Disc(new Vector3(x, 0.004f, -y), 0.05f, 10, dot);

            float sx = ring * 0.5f;
            var corners = new[]
            {
                new Vector3(x0 - sx, 0f, z1 + sx), new Vector3(x1 + sx, 0f, z1 + sx),
                new Vector3(x0 - sx, 0f, z0 - sx), new Vector3(x1 + sx, 0f, z0 - sx),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                var p = corners[i];
                m.Disc(new Vector3(p.x, RingTop + 0.004f, p.z), 0.155f, 14, MeshBuilder.Linear("#14181c", 0f));
                m.Disc(new Vector3(p.x, RingTop + 0.008f, p.z), 0.115f, 14, MeshBuilder.Linear("#8d949c", 1f));
                float ang = (35f + i * 47f) * Mathf.Deg2Rad;
                Vector3 u = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.11f, w = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * 0.018f;
                float y2 = RingTop + 0.012f;
                m.FlatQuad(new Vector3(p.x, y2, p.z) - u - w, new Vector3(p.x, y2, p.z) + u - w, new Vector3(p.x, y2, p.z) + u + w, new Vector3(p.x, y2, p.z) - u + w,
                           MeshBuilder.Linear("#363c44", 0f));
            }

            // --- exit slots: one per distinct border cell + direction a cable leaves through ---
            d.SlotRects = new Vector4[level.Arrows.Length];
            var cut = new HashSet<long>();
            var slotCol = MeshBuilder.Linear("#0e1114", 0f);
            var slotEdge = MeshBuilder.Linear("#3a424d", 0f);
            for (int i = 0; i < level.Arrows.Length; i++)
            {
                var a = level.Arrows[i];
                var g = Engine.GeometryOf(level, a);
                if (g.Status != RayStatus.Exits) continue;
                var last = g.Ray.Length > 0 ? g.Ray[g.Ray.Length - 1] : a.Cells[a.Cells.Length - 1];
                float wx = last.X, wz = -last.Y;
                Vector4 s; Vector3 c0, c1;                                  // s = shader rect; c0/c1 = the recess on the ring top
                switch (g.ExitDir)
                {
                    case Dir.U: s = new Vector4(wx - SlotHalfWidth, z1, wx + SlotHalfWidth, z1 + ring); c0 = new Vector3(s.x, 0, z1 + 0.05f); c1 = new Vector3(s.z, 0, z1 + ring - 0.05f); break;
                    case Dir.D: s = new Vector4(wx - SlotHalfWidth, z0 - ring, wx + SlotHalfWidth, z0); c0 = new Vector3(s.x, 0, z0 - ring + 0.05f); c1 = new Vector3(s.z, 0, z0 - 0.05f); break;
                    case Dir.L: s = new Vector4(x0 - ring, wz - SlotHalfWidth, x0, wz + SlotHalfWidth); c0 = new Vector3(x0 - ring + 0.05f, 0, s.y); c1 = new Vector3(x0 - 0.05f, 0, s.w); break;
                    default: s = new Vector4(x1, wz - SlotHalfWidth, x1 + ring, wz + SlotHalfWidth); c0 = new Vector3(x1 + 0.05f, 0, s.y); c1 = new Vector3(x1 + ring - 0.05f, 0, s.w); break;
                }
                d.SlotRects[i] = s;
                long key = ((long)(int)g.ExitDir << 40) ^ ((long)(last.X + 1000) << 20) ^ (long)(last.Y + 1000);
                if (!cut.Add(key)) continue;
                float yy = RingTop + 0.003f;
                m.FlatQuad(new Vector3(c0.x - 0.025f, yy, c0.z - 0.025f), new Vector3(c1.x + 0.025f, yy, c0.z - 0.025f), new Vector3(c1.x + 0.025f, yy, c1.z + 0.025f), new Vector3(c0.x - 0.025f, yy, c1.z + 0.025f), slotEdge);
                m.FlatQuad(new Vector3(c0.x, yy + 0.002f, c0.z), new Vector3(c1.x, yy + 0.002f, c0.z), new Vector3(c1.x, yy + 0.002f, c1.z), new Vector3(c0.x, yy + 0.002f, c1.z), slotCol);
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
            float r = Mathf.Max(0.02f, radius - inset);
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

        static void Strip(MeshBuilder b, LoopPt[] a, float ya, float outA, float upA, LoopPt[] c, float yc, float outC, float upC, Color col)
        {
            int n = a.Length;
            var ia = new int[n]; var ic = new int[n];
            for (int i = 0; i < n; i++)
            {
                ia[i] = b.Vertex(new Vector3(a[i].P.x, ya, a[i].P.y), Norm(a[i].Out, outA, upA), col);
                ic[i] = b.Vertex(new Vector3(c[i].P.x, yc, c[i].P.y), Norm(c[i].Out, outC, upC), col);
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

        static Vector3 Norm(Vector2 outward, float nOut, float nUp) => new Vector3(outward.x * nOut, nUp, outward.y * nOut).normalized;
    }
}
