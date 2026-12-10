// ShapeLevelGenerator.cs
// Pure C# (no UnityEngine) -> put it in the Arrows.Core assembly (asmdef: No Engine References).
//
// Idea ("reverse construction"): cables are placed in the exact order a player can later remove them.
//   A new cable is legal only if every mask cell on its escape ray already belongs to an earlier cable.
//   So the finished level is solvable BY CONSTRUCTION, and every mask cell is covered exactly once.
//   An extreme free cell can always be a 1-cell cable, so generation can never get stuck, for ANY mask.
//
// Usage:
//   bool[] mask = MaskPrep.FromCoverage(coverage, w, h);          // or hand-drawn bool[]
//   mask = MaskPrep.Close(mask, w, h);
//   mask = MaskPrep.RemoveSmallComponents(mask, w, h, 6);
//   var report = MaskPrep.Analyse(mask, w, h);                     // reject bad masks early
//   ShapeLevel level = ShapeGenerator.Best(mask, w, h, seed: 1, attempts: 100);
//
// Grid index everywhere: i = y * w + x, y = 0 is the TOP row.

using System;
using System.Collections.Generic;

namespace Arrows.Core.Shapes
{
    public sealed class Cable
    {
        public readonly List<int> Cells = new List<int>(); // tail -> head
        public int Dx, Dy;                                 // direction the head points to
        public int Depth;                                  // 0 = nothing blocked it when it was placed
    }

    public sealed class ShapeLevel
    {
        public int Width, Height;
        public readonly List<Cable> Cables = new List<Cable>(); // already in one valid solve order
        public int Layers;       // longest chain of "must wait for" cables
        public int InitialFree;  // cables removable on the very first tap
        public int Singles;      // 1-cell cables
        public float AvgLen;
    }

    public sealed class GenParams
    {
        public int MinLen = 2, MaxLen = 6;
        public int Samples = 28;       // candidate cables tried per placement
        public float WLen = 1f;        // prefer long cables
        public float WDepth = 1.6f;    // prefer cables that depend on earlier ones (harder level)
        public float WBend = 0.25f;    // prefer bends
        public float WIsolate = 3f;    // penalty for stranding single cells
        public float Noise = 1.2f;
        public int TargetFree = 4;     // wanted number of cables free at the start
    }

    public static class ShapeGenerator
    {
        static readonly int[] DX = { 1, -1, 0, 0 };
        static readonly int[] DY = { 0, 0, 1, -1 };

        /// Runs `attempts` generations and keeps the best by difficulty fitness. Every result is verified.
        public static ShapeLevel Best(bool[] mask, int w, int h, int seed, int attempts, GenParams p = null)
        {
            if (p == null) p = new GenParams();
            if (w < 2 || h < 2) throw new ArgumentException("grid must be at least 2x2");
            var rng = new Random(seed);
            ShapeLevel best = null;
            float bestFit = float.MinValue;
            for (int a = 0; a < attempts; a++)
            {
                ShapeLevel lvl = Build(mask, w, h, rng, p);
                string err;
                if (!Verify(mask, w, h, lvl, out err))
                    throw new InvalidOperationException("Generator bug: " + err);
                float fit = lvl.Layers
                            - Math.Abs(lvl.InitialFree - p.TargetFree) * 1.5f
                            - lvl.Singles * 0.7f
                            + lvl.AvgLen * 1.5f;
                if (fit > bestFit) { bestFit = fit; best = lvl; }
            }
            return best;
        }

        // ---------------------------------------------------------------- construction

        static ShapeLevel Build(bool[] mask, int w, int h, Random rng, GenParams p)
        {
            int n = w * h;
            var owner = new int[n];
            var free = new bool[n];
            int freeCount = 0;
            for (int i = 0; i < n; i++)
            {
                owner[i] = -1;
                if (mask[i]) { free[i] = true; freeCount++; }
            }

            var level = new ShapeLevel { Width = w, Height = h };
            var freeList = new List<int>();

            while (freeCount > 0)
            {
                freeList.Clear();
                for (int i = 0; i < n; i++) if (free[i]) freeList.Add(i);

                List<int> bestCells = null;
                float bestScore = float.MinValue;
                int bestDx = 0, bestDy = 0, bestDepth = 0;

                for (int s = 0; s < p.Samples; s++)
                {
                    int start = freeList[rng.Next(freeList.Count)];
                    int target = rng.Next(p.MinLen, p.MaxLen + 1);
                    var path = new List<int> { start };

                    // random walk through free cells, preferring cells that have few free neighbours
                    while (path.Count < target)
                    {
                        int head = path[path.Count - 1];
                        int hx = head % w, hy = head / w;
                        int pick = -1;
                        float pickScore = float.MaxValue;
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = hx + DX[d], ny = hy + DY[d];
                            if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                            int ni = ny * w + nx;
                            if (!free[ni] || path.Contains(ni)) continue;
                            float sc = FreeDegree(ni, free, path, w, h) + (float)rng.NextDouble() * 1.5f;
                            if (sc < pickScore) { pickScore = sc; pick = ni; }
                        }
                        if (pick < 0) break;
                        path.Add(pick);
                    }

                    // every prefix, both orientations, is a candidate cable
                    for (int m = 1; m <= path.Count; m++)
                    {
                        for (int o = 0; o < 2; o++)
                        {
                            if (m == 1 && o == 1) continue; // same as o == 0
                            var orient = new List<int>(m);
                            if (o == 0) { for (int k = 0; k < m; k++) orient.Add(path[k]); }
                            else { for (int k = m - 1; k >= 0; k--) orient.Add(path[k]); }

                            int headCell = orient[orient.Count - 1];
                            int ddxFixed = 0, ddyFixed = 0;
                            int dirFrom, dirTo;
                            if (orient.Count >= 2)
                            {
                                int prev = orient[orient.Count - 2];
                                ddxFixed = headCell % w - prev % w;
                                ddyFixed = headCell / w - prev / w;
                                dirFrom = 0; dirTo = 1;
                            }
                            else { dirFrom = 0; dirTo = 4; }

                            for (int di = dirFrom; di < dirTo; di++)
                            {
                                int dx = orient.Count >= 2 ? ddxFixed : DX[di];
                                int dy = orient.Count >= 2 ? ddyFixed : DY[di];
                                int depth;
                                if (!RayInfo(headCell, dx, dy, w, h, mask, owner, level.Cables, out depth)) continue;

                                float score = p.WLen * orient.Count
                                              + p.WDepth * depth
                                              + p.WBend * Bends(orient, w)
                                              - p.WIsolate * CountIsolated(orient, free, w, h)
                                              + (float)rng.NextDouble() * p.Noise;
                                if (orient.Count < p.MinLen) score -= 2.5f;
                                if (bestCells == null || score > bestScore)
                                {
                                    bestScore = score; bestCells = orient;
                                    bestDx = dx; bestDy = dy; bestDepth = depth;
                                }
                            }
                        }
                    }
                }

                if (bestCells == null)
                {
                    // guaranteed fallback: the extreme free cell always has a clear direction as a 1-cell cable
                    int bd = -1; double br = -1;
                    int bc = -1, bdx = 0, bdy = 0;
                    foreach (int c in freeList)
                    {
                        for (int d = 0; d < 4; d++)
                        {
                            int depth;
                            if (!RayInfo(c, DX[d], DY[d], w, h, mask, owner, level.Cables, out depth)) continue;
                            double r = rng.NextDouble();
                            if (depth > bd || (depth == bd && r > br))
                            {
                                bd = depth; br = r; bc = c; bdx = DX[d]; bdy = DY[d];
                            }
                        }
                    }
                    if (bc < 0) throw new InvalidOperationException("no legal cable found (impossible)");
                    bestCells = new List<int> { bc };
                    bestDx = bdx; bestDy = bdy; bestDepth = bd;
                }

                var cable = new Cable { Dx = bestDx, Dy = bestDy, Depth = bestDepth };
                cable.Cells.AddRange(bestCells);
                int idx = level.Cables.Count;
                level.Cables.Add(cable);
                foreach (int c in bestCells)
                {
                    owner[c] = idx;
                    free[c] = false;
                    freeCount--;
                }
            }
            return level;
        }

        // true if every mask cell along the ray (head -> board edge) already belongs to a placed cable
        static bool RayInfo(int head, int dx, int dy, int w, int h, bool[] mask, int[] owner,
                            List<Cable> cables, out int depth)
        {
            depth = 0;
            int x = head % w + dx, y = head / w + dy;
            while (x >= 0 && x < w && y >= 0 && y < h)
            {
                int i = y * w + x;
                if (mask[i])
                {
                    int o = owner[i];
                    if (o < 0) return false;
                    int d = cables[o].Depth + 1;
                    if (d > depth) depth = d;
                }
                x += dx; y += dy;
            }
            return true;
        }

        static int FreeDegree(int cell, bool[] free, List<int> exclude, int w, int h)
        {
            int cx = cell % w, cy = cell / w, deg = 0;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + DX[d], ny = cy + DY[d];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                int ni = ny * w + nx;
                if (free[ni] && !exclude.Contains(ni)) deg++;
            }
            return deg;
        }

        static int Bends(List<int> cells, int w)
        {
            int bends = 0;
            for (int i = 2; i < cells.Count; i++)
            {
                int ax = cells[i - 1] % w - cells[i - 2] % w, ay = cells[i - 1] / w - cells[i - 2] / w;
                int bx = cells[i] % w - cells[i - 1] % w, by = cells[i] / w - cells[i - 1] / w;
                if (ax != bx || ay != by) bends++;
            }
            return bends;
        }

        // free cells that would be left with no free neighbour after placing `orient`
        static int CountIsolated(List<int> orient, bool[] free, int w, int h)
        {
            int iso = 0;
            foreach (int c in orient)
            {
                int cx = c % w, cy = c / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DX[d], ny = cy + DY[d];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    int ni = ny * w + nx;
                    if (!free[ni] || orient.Contains(ni)) continue;
                    bool any = false;
                    for (int e = 0; e < 4 && !any; e++)
                    {
                        int mx = nx + DX[e], my = ny + DY[e];
                        if (mx < 0 || mx >= w || my < 0 || my >= h) continue;
                        int mi = my * w + mx;
                        if (free[mi] && !orient.Contains(mi)) any = true;
                    }
                    if (!any) iso++;
                }
            }
            return iso;
        }

        // ---------------------------------------------------------------- independent verification
        // Does NOT trust the construction: re-derives the blocked-by graph and peels it.

        public static bool Verify(bool[] mask, int w, int h, ShapeLevel lvl, out string error)
        {
            int n = w * h;
            var own = new int[n];
            for (int i = 0; i < n; i++) own[i] = -1;

            for (int k = 0; k < lvl.Cables.Count; k++)
            {
                Cable c = lvl.Cables[k];
                for (int q = 0; q < c.Cells.Count; q++)
                {
                    int cell = c.Cells[q];
                    if (!mask[cell]) { error = "cable outside mask"; return false; }
                    if (own[cell] != -1) { error = "cell used twice"; return false; }
                    own[cell] = k;
                    if (q > 0)
                    {
                        int prev = c.Cells[q - 1];
                        int manhattan = Math.Abs(cell % w - prev % w) + Math.Abs(cell / w - prev / w);
                        if (manhattan != 1) { error = "cable not connected"; return false; }
                    }
                }
                if (c.Cells.Count >= 2)
                {
                    int head = c.Cells[c.Cells.Count - 1], prev2 = c.Cells[c.Cells.Count - 2];
                    if (c.Dx != head % w - prev2 % w || c.Dy != head / w - prev2 / w)
                    { error = "head direction mismatch"; return false; }
                }
            }
            for (int i = 0; i < n; i++)
                if (mask[i] && own[i] == -1) { error = "mask cell not covered"; return false; }

            int count = lvl.Cables.Count;
            var deps = new HashSet<int>[count];
            for (int k = 0; k < count; k++)
            {
                deps[k] = new HashSet<int>();
                Cable c = lvl.Cables[k];
                int head = c.Cells[c.Cells.Count - 1];
                int x = head % w + c.Dx, y = head / w + c.Dy;
                while (x >= 0 && x < w && y >= 0 && y < h)
                {
                    int o = own[y * w + x];
                    if (o >= 0) deps[k].Add(o);
                    x += c.Dx; y += c.Dy;
                }
                if (deps[k].Contains(k)) { error = "cable blocks itself"; return false; }
            }

            var remaining = new bool[count];
            for (int k = 0; k < count; k++) remaining[k] = true;
            int left = count, layers = 0, initialFree = 0;
            while (left > 0)
            {
                var removable = new List<int>();
                for (int k = 0; k < count; k++)
                {
                    if (!remaining[k]) continue;
                    bool blocked = false;
                    foreach (int d in deps[k]) if (remaining[d]) { blocked = true; break; }
                    if (!blocked) removable.Add(k);
                }
                if (removable.Count == 0) { error = "deadlock"; return false; }
                if (layers == 0) initialFree = removable.Count;
                foreach (int k in removable) { remaining[k] = false; left--; }
                layers++;
            }

            int singles = 0, totalLen = 0;
            foreach (Cable c in lvl.Cables) { if (c.Cells.Count == 1) singles++; totalLen += c.Cells.Count; }
            lvl.Layers = layers;
            lvl.InitialFree = initialFree;
            lvl.Singles = singles;
            lvl.AvgLen = count == 0 ? 0f : (float)totalLen / count;
            error = null;
            return true;
        }
    }

    // ================================================================== mask preparation

    public struct MaskReport
    {
        public int Cells;
        public int Components;
        public int IsolatedCells;   // cells with no 4-neighbour: become dotted 1-cell cables
        public float ThinPercent;   // % of cells that are not part of any 2x2 block (limbs 1 cell wide)
        public bool Ok;             // simple go / no-go for "will look like the shape"
        public string Advice;
    }

    public static class MaskPrep
    {
        static readonly int[] DX = { 1, -1, 0, 0 };
        static readonly int[] DY = { 0, 0, 1, -1 };

        /// coverage[i] in 0..1 = how much of grid cell i is "shape" (alpha or darkness averaged over its pixels).
        public static bool[] FromCoverage(float[] coverage, int w, int h, float threshold = 0.5f)
        {
            var m = new bool[w * h];
            for (int i = 0; i < m.Length; i++) m[i] = coverage[i] >= threshold;
            return m;
        }

        public static bool[] Dilate(bool[] m, int w, int h)
        {
            var r = (bool[])m.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!m[y * w + x]) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + DX[d], ny = y + DY[d];
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h) r[ny * w + nx] = true;
                    }
                }
            return r;
        }

        public static bool[] Erode(bool[] m, int w, int h)
        {
            var r = new bool[m.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!m[y * w + x]) continue;
                    bool keep = true;
                    for (int d = 0; d < 4 && keep; d++)
                    {
                        int nx = x + DX[d], ny = y + DY[d];
                        // outside the grid is treated as filled, so shapes touching the border are not shaved
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h && !m[ny * w + nx]) keep = false;
                    }
                    r[y * w + x] = keep;
                }
            return r;
        }

        /// closing = dilate then erode: fills 1-cell cracks and joins nearly-touching parts.
        public static bool[] Close(bool[] m, int w, int h) { return Erode(Dilate(m, w, h), w, h); }

        /// drops specks smaller than minCells (4-connected components).
        public static bool[] RemoveSmallComponents(bool[] m, int w, int h, int minCells)
        {
            var r = (bool[])m.Clone();
            var seen = new bool[m.Length];
            var stack = new Stack<int>();
            var comp = new List<int>();
            for (int s = 0; s < m.Length; s++)
            {
                if (!m[s] || seen[s]) continue;
                comp.Clear(); stack.Push(s); seen[s] = true;
                while (stack.Count > 0)
                {
                    int c = stack.Pop(); comp.Add(c);
                    int cx = c % w, cy = c / w;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + DX[d], ny = cy + DY[d];
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (m[ni] && !seen[ni]) { seen[ni] = true; stack.Push(ni); }
                    }
                }
                if (comp.Count < minCells) foreach (int c in comp) r[c] = false;
            }
            return r;
        }

        public static MaskReport Analyse(bool[] m, int w, int h)
        {
            var rep = new MaskReport();
            var seen = new bool[m.Length];
            var stack = new Stack<int>();
            int thin = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (!m[i]) continue;
                    rep.Cells++;
                    int nb = 0;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + DX[d], ny = y + DY[d];
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h && m[ny * w + nx]) nb++;
                    }
                    if (nb == 0) rep.IsolatedCells++;
                    if (!InSquare(m, w, h, x, y)) thin++;
                    if (!seen[i])
                    {
                        rep.Components++;
                        stack.Push(i); seen[i] = true;
                        while (stack.Count > 0)
                        {
                            int c = stack.Pop();
                            int cx = c % w, cy = c / w;
                            for (int d = 0; d < 4; d++)
                            {
                                int nx = cx + DX[d], ny = cy + DY[d];
                                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                                int ni = ny * w + nx;
                                if (m[ni] && !seen[ni]) { seen[ni] = true; stack.Push(ni); }
                            }
                        }
                    }
                }
            rep.ThinPercent = rep.Cells == 0 ? 0f : 100f * thin / rep.Cells;
            rep.Ok = rep.Cells >= 30 && rep.IsolatedCells == 0 && rep.ThinPercent < 35f;
            if (rep.Cells < 30) rep.Advice = "too small: level will be trivial, use a bigger grid";
            else if (rep.IsolatedCells > 0) rep.Advice = "cells touching only at corners: thicken the mask or accept dotted 1-cell cables";
            else if (rep.ThinPercent >= 35f) rep.Advice = "too many 1-cell-wide parts: shape may not read; use a bigger grid or thicken limbs";
            else rep.Advice = "ok";
            return rep;
        }

        static bool InSquare(bool[] m, int w, int h, int x, int y)
        {
            for (int ox = -1; ox <= 0; ox++)
                for (int oy = -1; oy <= 0; oy++)
                {
                    int x0 = x + ox, y0 = y + oy;
                    if (x0 < 0 || y0 < 0 || x0 + 1 >= w || y0 + 1 >= h) continue;
                    if (m[y0 * w + x0] && m[y0 * w + x0 + 1] && m[(y0 + 1) * w + x0] && m[(y0 + 1) * w + x0 + 1])
                        return true;
                }
            return false;
        }
    }
}
