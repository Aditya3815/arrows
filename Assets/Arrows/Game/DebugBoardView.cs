using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// Minimal board view: flat quads, no tubes, no shadows. It exists so the game stays playable if the 3D view fails the perf gate: it
    /// consumes the same slide plans and bump motion, and uses the same picking coordinates. Rebuilds one mesh every frame (it may allocate).
    /// </summary>
    public sealed class DebugBoardView : IBoardView
    {
        public string Name => "DEBUG";
        const float Thick = 0.30f;

        enum St { Idle, Sliding, Bumping, Gone }
        sealed class Cable { public Arrow Arrow; public Cell[] Trace; public int Colour; public St State; public SlidePlan Plan; public int Gap; public double TapMs; public double ShudderStart = -1; public Vector3 ShudderDir; }

        readonly BoardStage _stage;
        readonly Shader _shader;
        Level _level; MotionTuning _tuning = new MotionTuning();
        Cable[] _cables = new Cable[0];
        GameObject _go; Mesh _mesh; Material _mat;
        bool _reduced, _failed;
        int _hint = -1;
        public int MovingCount { get; private set; }

        public DebugBoardView(BoardStage stage)
        {
            _stage = stage;
            _shader = Resources.Load<Shader>("Shaders/ArrowsMatte") ?? Shader.Find("Arrows/Matte");
        }

        public void SetLevel(Level level, bool[] alive, int[] colorIndex, MotionTuning tuning)
        {
            Dispose();
            _level = level; _tuning = tuning; _failed = false; _hint = -1;
            _stage.Fit(level.W, level.H);
            _mat = new Material(_shader); _mat.SetFloat("_Ambient", 1f);
            _mesh = new Mesh { name = "DebugBoard" }; _mesh.MarkDynamic();
            _go = new GameObject("DebugBoard", typeof(MeshFilter), typeof(MeshRenderer));
            _go.transform.SetParent(_stage.Root, false);
            _go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _go.GetComponent<MeshRenderer>().sharedMaterial = _mat;
            _cables = new Cable[level.Arrows.Length];
            for (int i = 0; i < _cables.Length; i++)
                _cables[i] = new Cable { Arrow = level.Arrows[i], Trace = Arrows.Core.Motion.TraceFor(level, level.Arrows[i]), Colour = colorIndex[i], State = alive[i] ? St.Idle : St.Gone };
            Tick(0);
        }

        public void SetReducedMotion(bool on) { _reduced = on; }
        public void Restore(int arrowId) { var c = _cables[arrowId]; c.State = St.Idle; }
        public void StartSlide(int arrowId, SlidePlan plan) { var c = _cables[arrowId]; c.State = St.Sliding; c.Plan = plan; }
        public void StartBump(int arrowId, int gap, int[] blockers, double tapMs)
        {
            var c = _cables[arrowId]; c.State = St.Bumping; c.Gap = gap; c.TapMs = tapMs;
            double contact = tapMs + BumpMotion.ContactMs(_tuning, gap);
            foreach (int id in blockers) if (id >= 0 && id < _cables.Length) { _cables[id].ShudderStart = contact; _cables[id].ShudderDir = Dir(c.Arrow.Dir); }
        }
        static Vector3 Dir(Core.Dir d) { switch (d) { case Core.Dir.R: return Vector3.right; case Core.Dir.L: return Vector3.left; case Core.Dir.U: return new Vector3(0, 0, 1); default: return new Vector3(0, 0, -1); } }
        public void SetHint(int arrowId) { _hint = arrowId; }
        public void SetSlideOut(float progress) { _stage.SetSlideOut(progress); }
        public void SetFailed(bool failed) { _failed = failed; }
        public bool TryScreenToBoard(Vector2 screen, out Vector2 board) => _stage.ScreenToBoard(screen, out board);

        public void Tick(double nowMs)
        {
            if (_level == null) return;
            _stage.Refit();
            var v = new System.Collections.Generic.List<Vector3>(512); var n = new System.Collections.Generic.List<Vector3>(512);
            var c = new System.Collections.Generic.List<Color>(512); var t = new System.Collections.Generic.List<int>(1024);
            Quad(v, n, c, t, new Vector3(-0.5f, -0.01f, 0.5f), new Vector3(_level.W - 0.5f, -0.01f, 0.5f), new Vector3(_level.W - 0.5f, -0.01f, -(_level.H - 0.5f)), new Vector3(-0.5f, -0.01f, -(_level.H - 0.5f)), Col("#222830"));
            foreach (var m in _level.Mirrors)
            {
                float s = m.T == '/' ? 1f : -1f;
                Seg(v, n, c, t, m.X - 0.4f, -m.Y - 0.4f * s, m.X + 0.4f, -m.Y + 0.4f * s, 0.10f, Col("#a1a7af"), 0f);
            }
            int moving = 0;
            for (int i = 0; i < _cables.Length; i++)
            {
                var cb = _cables[i];
                float adv = 0f; float lift = 0f;
                switch (cb.State)
                {
                    case St.Gone: continue;
                    case St.Sliding:
                        if (nowMs >= cb.Plan.FinishMs) { cb.State = St.Gone; continue; }
                        adv = (float)cb.Plan.AdvanceAt(nowMs); moving++; break;
                    case St.Bumping:
                    {
                        float tt = (float)(nowMs - cb.TapMs);
                        if (tt >= BumpMotion.TotalMs(_tuning, cb.Gap)) { cb.State = St.Idle; break; }
                        adv = BumpMotion.Advance(_tuning, cb.Gap, tt); moving++; break;
                    }
                }
                float shx = 0, shz = 0;
                if (cb.ShudderStart >= 0)
                {
                    float since = (float)(nowMs - cb.ShudderStart);
                    float sh = BumpMotion.ShudderFor(_tuning, since, _reduced);
                    shx = cb.ShudderDir.x * sh; shz = cb.ShudderDir.z * sh;
                    if (since >= _tuning.BlockerShudderMs) cb.ShudderStart = -1;
                }
                var colour = Col(Palette.Colour(cb.Colour));
                if (_failed) colour *= 0.55f;
                if (i == _hint) { colour *= 1.3f; lift = 0.0f; }
                int len = cb.Arrow.Cells.Length;
                var poses = Arrows.Core.Motion.PosesAt(cb.Trace, len, adv);
                for (int k = 0; k + 1 < len; k++)
                    Seg(v, n, c, t, poses[k].X + shx, -poses[k].Y + shz, poses[k + 1].X + shx, -poses[k + 1].Y + shz, Thick, colour, lift);
                var h = poses[len - 1]; var d = Dir(cb.Arrow.Dir);
                Seg(v, n, c, t, h.X + shx, -h.Y + shz, h.X + shx + d.x * 0.42f, -h.Y + shz + d.z * 0.42f, 0.22f, Col(Palette.Metal), lift);
            }
            MovingCount = moving;
            _mesh.Clear(); _mesh.SetVertices(v); _mesh.SetNormals(n); _mesh.SetColors(c); _mesh.SetTriangles(t, 0);
            _mesh.bounds = new Bounds(new Vector3(_level.W * 0.5f, 0, -_level.H * 0.5f), new Vector3(_level.W + 8, 4, _level.H + 8));
        }

        static Color Col(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); c = c.linear; c.a = 0f; return c; }

        static void Seg(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> n, System.Collections.Generic.List<Color> c, System.Collections.Generic.List<int> t, float ax, float az, float bx, float bz, float w, Color col, float y)
        {
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz);
            float ux = len < 1e-5f ? 1f : dx / len, uz = len < 1e-5f ? 0f : dz / len;
            float px = -uz * w * 0.5f, pz = ux * w * 0.5f, ex = ux * w * 0.5f, ez = uz * w * 0.5f;      // pad the ends so corners fill in
            Quad(v, n, c, t, new Vector3(ax - ex + px, 0.02f + y, az - ez + pz), new Vector3(bx + ex + px, 0.02f + y, bz + ez + pz),
                 new Vector3(bx + ex - px, 0.02f + y, bz + ez - pz), new Vector3(ax - ex - px, 0.02f + y, az - ez - pz), col);
        }

        static void Quad(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> n, System.Collections.Generic.List<Color> c, System.Collections.Generic.List<int> t, Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(Vector3.up); c.Add(col); }
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public void Dispose()
        {
            if (_go != null) Object.Destroy(_go);
            if (_mesh != null) Object.Destroy(_mesh);
            if (_mat != null) Object.Destroy(_mat);
            _go = null; _mesh = null; _mat = null;
            _stage.SetSlideOut(0f);
        }
    }
}
