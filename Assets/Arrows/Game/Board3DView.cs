using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arrows.Game
{
    /// <summary>
    /// The matte-cable 3D view (provisional until the phone perf gate is measured). Cables are procedural tubes with a rounded tail and a
    /// chamfered metal tip (collar + cone), shaded by hand-written URP shaders; shadows are hand-drawn hard ribbons offset ~0.1 cell to the lower
    /// right (no shadow maps). Only cables that move have their mesh rebuilt each frame, into arrays that are reused: steady state allocates nothing.
    /// </summary>
    public sealed class Board3DView : IBoardView
    {
        public string Name => "3D";

        // ---- cable geometry (cells) ----
        const float RingStep = 0.0625f;                          // fine enough that the 8-sided tube rounds a tight corner without visible chamfers
        const int Radial = 8;
        const int DomeRings = 3;
        const float TipRatio = 0.05f;                            // radius of the flat front of the arrowhead, relative to the cable radius: a point, like the mockups
        const float CollarFrac = 0.52f;                          // collar length as a share of the head length (mockups: block ~half, pentagon tip ~half)
        const float GrooveAt = 0.55f, GrooveDepth = 0.90f, GroovePx = 0.8f;   // the line cut across the collar (position along the collar, depth as radius share, half width in px)
        const float OutlinePx = 1.6f, OutlineFlat = 0.15f;       // dark outline mesh around the head: width in px, vertical squash
        const int MainTipRings = 11, OutlineRings = 4;
        const int MainTipVerts = MainTipRings * Radial + 1;      // rings + the apex of the arrowhead
        const int TipVerts = MainTipVerts + OutlineRings * Radial + 1;
        const bool GrooveTrack = false;                          // the old dark track under a cable's start path; the mockups have none
        const float ShadowOfR = 1.0f;                            // hard shadow offset toward the lower right, in cable radii (mockups: ~1.0 radius = 11 px on a 22 px cable)
        const float CornerSlack = Centerline.CornerSlack;         // centre-line corner radius = tube radius + this, so the inner edge of a bend is almost sharp like the mockups
        const float HeadFlatten = 0.42f;                         // collar and arrowhead are squashed vertically so, seen from above, they read as flat metal plates
        static readonly float[] DomePsi = { 90f * Mathf.Deg2Rad, 62f * Mathf.Deg2Rad, 32f * Mathf.Deg2Rad };
        const MeshUpdateFlags NoChecks = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        static readonly float[] Cos = new float[Radial], Sin = new float[Radial];
        static Board3DView() { for (int j = 0; j < Radial; j++) { float a = j * Mathf.PI * 2f / Radial; Cos[j] = Mathf.Cos(a); Sin[j] = Mathf.Sin(a); } }

        enum St { Idle, Sliding, Bumping, Gone }

        sealed class Cable
        {
            public Arrow Arrow; public Cell[] Trace; public int Len;
            public Centerline Path;
            public int RBody, NRings;
            public Mesh Mesh, ShadowMesh;
            public GameObject Go, ShadowGo, GrooveGo, HintGo;
            public Material Body, Tip, Cone, Outline, Shadow;
            public Vector3[] V, N, SV;
            public int[] BodyIdx, TipIdx, ConeIdx, OutlineIdx, ShadowIdx;
            public float[] Cx, Cz, Tx, Tz, Off;
            public St State;
            public SlidePlan Plan;
            public int Gap; public double TapMs; public float ContactMs, TotalMs;
            public double ShudderStart = -1; public Vector3 ShudderDir;
            public bool Hint, Alive;
        }

        readonly BoardStage _stage;
        readonly Shader _cableShader, _matteShader, _shadowShader;
        Level _level;
        // per-level cable geometry (cells), from CableGeometry so the view and the clearance logic agree
        float _r, _headLen, _collarRatio, _collarLen, _coneLen, _grooveHalf, _outline;
        static readonly int HeadZId = Shader.PropertyToID("_HeadZ"), HeadHalfId = Shader.PropertyToID("_HeadHalf");
        MotionTuning _tuning = new MotionTuning();
        bool _reduced, _failed;
        Cable[] _cables = new Cable[0];
        GameObject _root;
        Material _boardMat, _decorMat;
        BoardDecor _decor;
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        int _hintId = -1;
        public int MovingCount { get; private set; }

        public Board3DView(BoardStage stage)
        {
            _stage = stage;
            _cableShader = Load("Shaders/ArrowsCable", "Arrows/Cable");
            _matteShader = Load("Shaders/ArrowsMatte", "Arrows/Matte");
            _shadowShader = Load("Shaders/ArrowsShadow", "Arrows/CableShadow");
        }

        static Shader Load(string resource, string name)
        {
            var s = Resources.Load<Shader>(resource);
            if (s == null) s = Shader.Find(name);
            if (s == null) { Debug.LogError("Arrows: shader missing: " + name); s = Shader.Find("Universal Render Pipeline/Unlit"); }
            return s;
        }

        // ------------------------------------------------------------------ level setup

        public void SetLevel(Level level, bool[] alive, int[] colorIndex, MotionTuning tuning)
        {
            Clear();
            _level = level; _tuning = tuning; _hintId = -1; _failed = false;
            _stage.Fit(level.W, level.H);
            _r = CableGeometry.Radius(level); _headLen = CableGeometry.HeadLength(level);
            _collarRatio = CableGeometry.HeadHalfWidth(level) / _r;
            _collarLen = CollarFrac * _headLen;
            _coneLen = _headLen - _collarLen;
            float cellPx = CableGeometry.CellPx(level);
            _grooveHalf = GroovePx / cellPx; _outline = OutlinePx / cellPx;
            _root = new GameObject("Board3D");
            _root.transform.SetParent(_stage.Root, false);

            _decor = BoardDecor.Build(level);
            _owned.Add(_decor.BoardMesh); _owned.Add(_decor.DecorMesh);
            _boardMat = new Material(_matteShader); _boardMat.SetFloat("_NoiseAmount", 0f); _boardMat.SetFloat("_Ambient", 0.55f);
            _decorMat = new Material(_matteShader); _decorMat.SetFloat("_NoiseAmount", 0f); _decorMat.SetFloat("_Ambient", 0.5f);
            _owned.Add(_boardMat); _owned.Add(_decorMat);
            MakeObject("Plate", _decor.BoardMesh, _boardMat, false);
            MakeObject("Decor", _decor.DecorMesh, _decorMat, false);

            var cables = new Cable[level.Arrows.Length];
            for (int i = 0; i < cables.Length; i++)
            {
                var c = NewCable(level.Arrows[i], Palette.Colour(colorIndex[i]), BoardDecor.NoSlot);
                c.Alive = alive[i];
                cables[i] = c;
                Build(c, 0f, 0f);
                Upload(c, true);
                c.Go.SetActive(c.Alive); c.ShadowGo.SetActive(c.Alive); c.GrooveGo.SetActive(c.Alive);
                c.State = c.Alive ? St.Idle : St.Gone;
            }
            _cables = cables;
            ApplyBrightness();
        }

        void MakeObject(string name, Mesh mesh, Material mat, bool shadowOff)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        Material CableMaterial(Color colour, float spec, float power, float ambient, Vector4 slot)
        {
            var m = new Material(_cableShader);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_SpecStrength", spec); m.SetFloat("_SpecPower", power); m.SetFloat("_Ambient", ambient);
            m.SetVector("_ClipRect", _decor.PlayRect); m.SetVector("_SlotRect", slot);
            _owned.Add(m);
            return m;
        }

        Cable NewCable(Arrow arrow, string hex, Vector4 slot)
        {
            var c = new Cable { Arrow = arrow, Len = arrow.Cells.Length, Trace = Arrows.Core.Motion.TraceFor(_level, arrow) };
            c.Path = Centerline.Build(c.Trace, _r + CornerSlack);
            c.RBody = Mathf.Max(2, Mathf.CeilToInt((c.Len - 1) / RingStep) + 1);
            c.NRings = DomeRings + c.RBody;
            int vt = c.NRings * Radial + TipVerts;
            c.V = new Vector3[vt]; c.N = new Vector3[vt];
            c.Cx = new float[c.RBody]; c.Cz = new float[c.RBody]; c.Tx = new float[c.RBody]; c.Tz = new float[c.RBody];
            c.Off = new float[c.Len + 1];

            ColorUtility.TryParseHtmlString(hex, out var colour);
            ColorUtility.TryParseHtmlString(Palette.Metal, out var metal);
            c.Body = CableMaterial(colour, 0.22f, 44f, 0.40f, slot);
            c.Tip = CableMaterial(metal, 0.22f, 22f, 0.30f, slot);           // collar and arrowhead: silver plate, screen-space vertical gradient (shader _Metal = 1)
            c.Cone = CableMaterial(metal, 0.26f, 26f, 0.34f, slot);
            c.Outline = CableMaterial(metal, 0f, 1f, 1f, slot);              // dark outline around the head (shader _Metal = 2)
            c.Tip.SetFloat("_Metal", 1f); c.Cone.SetFloat("_Metal", 1f); c.Outline.SetFloat("_Metal", 2f);
            c.Shadow = new Material(_shadowShader);
            c.Shadow.SetVector("_ClipRect", _decor.PlayRect); c.Shadow.SetVector("_SlotRect", slot);
            _owned.Add(c.Shadow);

            // body: strips between consecutive rings (dome rings first); tip: annulus, collar, cone, flat front
            var body = new List<int>(); 
            for (int i = 0; i < c.NRings - 1; i++) Strip(body, i * Radial, (i + 1) * Radial);
            int t0 = c.NRings * Radial;
            var tip = new List<int>(); var cone = new List<int>(); var outline = new List<int>();
            Strip(tip, t0 + 0 * Radial, t0 + 1 * Radial);        // annulus facing back
            for (int i = 2; i <= 6; i++) Strip(tip, t0 + i * Radial, t0 + (i + 1) * Radial);   // collar wall with the groove (rings 3..6)
            Strip(cone, t0 + 8 * Radial, t0 + 9 * Radial);       // cone
            int apex = t0 + MainTipRings * Radial;
            for (int j = 0; j < Radial; j++) { cone.Add(t0 + 10 * Radial + j); cone.Add(t0 + 10 * Radial + (j + 1) % Radial); cone.Add(apex); }
            int ob = apex + 1;                                   // outline: rings A (behind the collar), B (collar end), C and D (tip), then its own apex
            Strip(outline, ob + 0 * Radial, ob + 1 * Radial);
            Strip(outline, ob + 1 * Radial, ob + 2 * Radial);
            for (int j = 0; j < Radial; j++) { outline.Add(ob + 3 * Radial + j); outline.Add(ob + 3 * Radial + (j + 1) % Radial); outline.Add(ob + OutlineRings * Radial); }
            c.BodyIdx = body.ToArray(); c.TipIdx = tip.ToArray(); c.ConeIdx = cone.ToArray(); c.OutlineIdx = outline.ToArray();

            int stations = 1 + c.RBody + 3;
            c.SV = new Vector3[stations * 2];
            var sh = new List<int>();
            for (int i = 0; i < stations - 1; i++) { int a = 2 * i, b = a + 1, cc = a + 3, d = a + 2; sh.Add(a); sh.Add(b); sh.Add(cc); sh.Add(a); sh.Add(cc); sh.Add(d); }
            c.ShadowIdx = sh.ToArray();

            c.Mesh = new Mesh { name = "Cable" + arrow.Id }; c.Mesh.MarkDynamic();
            c.ShadowMesh = new Mesh { name = "CableShadow" + arrow.Id }; c.ShadowMesh.MarkDynamic();
            _owned.Add(c.Mesh); _owned.Add(c.ShadowMesh);

            c.Go = new GameObject("Cable" + arrow.Id, typeof(MeshFilter), typeof(MeshRenderer));
            c.Go.transform.SetParent(_root.transform, false);
            c.Go.GetComponent<MeshFilter>().sharedMesh = c.Mesh;
            var mr = c.Go.GetComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { c.Body, c.Tip, c.Cone, c.Outline }; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            c.ShadowGo = new GameObject("Shadow" + arrow.Id, typeof(MeshFilter), typeof(MeshRenderer));
            c.ShadowGo.transform.SetParent(_root.transform, false);
            c.ShadowGo.GetComponent<MeshFilter>().sharedMesh = c.ShadowMesh;
            var sr = c.ShadowGo.GetComponent<MeshRenderer>();
            sr.sharedMaterial = c.Shadow; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
            c.GrooveGo = GrooveTrack ? MakeGroove(c) : MakeNothing(c);
            c.HintGo = MakeHintRing(c); c.HintGo.SetActive(false);
            return c;
        }

        /// <summary>
        /// A thin, slightly darker track under the cable's starting path (1.25 x the cable diameter), so the cable looks seated in the plate.
        /// It replaces the big exit slots of the old bezel. Static; hidden once the cable has left.
        /// </summary>
        GameObject MakeGroove(Cable c)
        {
            float half = 1.25f * _r;
            var mb = new MeshBuilder();
            var col = MeshBuilder.Linear("#1d2329", 0f);
            const float stepLen = 0.08f;
            float s0 = c.Path.SOfIndex(0f), s1 = c.Path.SOfIndex(c.Len - 1);        // only where the cable itself lies, not the exit ray
            int n = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / stepLen) + 1);
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= n; i++)
            {
                float x, z, tx, tz;
                if (i <= n) { float sp = s0 + (s1 - s0) * i / n; c.Path.Sample(sp, out x, out z); c.Path.Tangent(sp, out tx, out tz); }
                else { c.Path.Sample(s1, out x, out z); c.Path.Tangent(s1, out tx, out tz); x += tx * _headLen; z += tz * _headLen; }
                float sx = tz * half, sz = -tx * half;
                int l = mb.Vertex(new Vector3(x + sx, 0.0025f, z + sz), Vector3.up, col);
                int r = mb.Vertex(new Vector3(x - sx, 0.0025f, z - sz), Vector3.up, col);
                if (prevL >= 0) { mb.Tri(prevL, l, prevR); mb.Tri(prevR, l, r); }
                prevL = l; prevR = r;
            }
            var mesh = mb.ToMesh("Groove" + c.Arrow.Id);
            _owned.Add(mesh);
            var mat = new Material(_matteShader); mat.SetFloat("_NoiseAmount", 0f); mat.SetFloat("_Ambient", 0.55f);
            _owned.Add(mat);
            var go = new GameObject("Groove" + c.Arrow.Id, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var rr = go.GetComponent<MeshRenderer>();
            rr.sharedMaterial = mat; rr.shadowCastingMode = ShadowCastingMode.Off; rr.receiveShadows = false;
            return go;
        }

        /// <summary>
        /// The hint: an ochre (#c9a44c) outline ring, 0.045 cell wide, around the whole cable (tail, body, collar, arrowhead), lying on the board just
        /// under the cable so only the fringe shows. Static; shown for the hint's duration, no glow, no brightness pulse.
        /// </summary>
        GameObject MakeHintRing(Cable c)
        {
            const float o = 0.045f, y = 0.0045f;
            float half = _r + o;
            var mb = new MeshBuilder();
            var col = MeshBuilder.Linear("#c9a44c", 0f);
            float s0 = c.Path.SOfIndex(0f), s1 = c.Path.SOfIndex(c.Len - 1);
            int n = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / 0.08f) + 1);
            int pl = -1, pr = -1;
            float x, z, tx, tz;
            for (int i = 0; i <= n; i++)
            {
                float sp = s0 + (s1 - s0) * i / n; c.Path.Sample(sp, out x, out z); c.Path.Tangent(sp, out tx, out tz);
                float sx = tz * half, sz = -tx * half;
                int l = mb.Vertex(new Vector3(x + sx, y, z + sz), Vector3.up, col), r = mb.Vertex(new Vector3(x - sx, y, z - sz), Vector3.up, col);
                if (pl >= 0) { mb.Tri(pl, l, pr); mb.Tri(pr, l, r); }
                pl = l; pr = r;
            }
            c.Path.Sample(s0, out x, out z);
            mb.Disc(new Vector3(x, y, z), half, 12, col);                                   // rounded tail
            // head: collar (full width) then the arrowhead tapering to a point
            c.Path.Sample(s1, out x, out z); c.Path.Tangent(s1, out tx, out tz);
            float cr = _r * _collarRatio + o;
            float[] at = { 0f, _collarLen }; float[] hw = { cr, cr };
            for (int k = 0; k < at.Length; k++)
            {
                float px = x + tx * at[k], pz = z + tz * at[k], sx = tz * hw[k], sz = -tx * hw[k];
                int l = mb.Vertex(new Vector3(px + sx, y, pz + sz), Vector3.up, col), r = mb.Vertex(new Vector3(px - sx, y, pz - sz), Vector3.up, col);
                if (k > 0) { mb.Tri(pl, l, pr); mb.Tri(pr, l, r); }
                pl = l; pr = r;
            }
            int tip = mb.Vertex(new Vector3(x + tx * (_headLen + o * 1.3f), y, z + tz * (_headLen + o * 1.3f)), Vector3.up, col);
            mb.Tri(pl, tip, pr);
            var mesh = mb.ToMesh("Hint" + c.Arrow.Id);
            _owned.Add(mesh);
            var mat = new Material(_matteShader); mat.SetFloat("_NoiseAmount", 0f); mat.SetFloat("_Ambient", 0.55f);
            _owned.Add(mat);
            var go = new GameObject("Hint" + c.Arrow.Id, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var rr = go.GetComponent<MeshRenderer>();
            rr.sharedMaterial = mat; rr.shadowCastingMode = ShadowCastingMode.Off; rr.receiveShadows = false;
            return go;
        }

        GameObject MakeNothing(Cable c)
        {
            var go = new GameObject("Groove" + c.Arrow.Id);
            go.transform.SetParent(_root.transform, false);
            return go;
        }

        static void Strip(List<int> idx, int ringA, int ringB)
        {
            // Triangle winding checked against Unity's convention (perf spike): outward normal = Cross(b - a, c - a) for (a, b, c), (b, d, c).
            for (int j = 0; j < Radial; j++)
            {
                int a = ringA + j, b = ringA + (j + 1) % Radial, c = ringB + j, d = ringB + (j + 1) % Radial;
                idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c);
            }
        }

        // ------------------------------------------------------------------ mesh building (no allocation)

        void Build(Cable c, float adv, float lift)
        {
            int len = c.Len, rb = c.RBody;
            float step = len > 1 ? (len - 1) / (float)(rb - 1) : 0f;
            float headU = adv + len - 1;
            for (int k = 0; k < rb; k++)
            {
                float u = adv + k * step;
                float jf = Mathf.Clamp(headU - u, 0f, len);
                int j0 = (int)jf; int j1 = Mathf.Min(j0 + 1, len);
                float off = Mathf.Lerp(c.Off[j0], c.Off[j1], jf - j0);
                float s = c.Path.SOfIndex(u + off);
                c.Path.Sample(s, out c.Cx[k], out c.Cz[k]);
                c.Path.Tangent(s, out c.Tx[k], out c.Tz[k]);
            }

            float R = _r;
            float y = R + lift;
            for (int d = 0; d < DomeRings; d++)
            {
                float psi = DomePsi[d], cp = Mathf.Cos(psi), sp = Mathf.Sin(psi);
                float tx = c.Tx[0], tz = c.Tz[0];
                Ring(c, d * Radial, c.Cx[0] - tx * R * sp, y, c.Cz[0] - tz * R * sp, tx, tz, R * cp, cp, -sp);
            }
            for (int k = 0; k < rb; k++) Ring(c, (DomeRings + k) * Radial, c.Cx[k], y, c.Cz[k], c.Tx[k], c.Tz[k], R, 1f, 0f);

            // tip at the head: ring 0..10 + apex = collar (back annulus, wall with a groove) and the pentagon arrowhead; outline mesh behind it all
            int h = rb - 1;
            float hx = c.Cx[h], hz = c.Cz[h], htx = c.Tx[h], htz = c.Tz[h];
            int t0 = c.NRings * Radial;
            float cr = R * _collarRatio, fl = HeadFlatten;
            float gx = _collarLen * GrooveAt, gw = _grooveHalf, gd = cr * GrooveDepth;
            float coneSlopeR = cr - R * TipRatio;                                      // radius lost along the cone
            float nrC = _coneLen, naC = coneSlopeR; float nl = Mathf.Sqrt(nrC * nrC + naC * naC); nrC /= nl; naC /= nl;
            float xe = hx + htx * _collarLen, ze = hz + htz * _collarLen;              // end of the collar
            float fx = hx + htx * (_collarLen + _coneLen), fz = hz + htz * (_collarLen + _coneLen);   // tip of the arrowhead
            Ring(c, t0 + 0 * Radial, hx, y, hz, htx, htz, R, 0f, -1f, fl);
            Ring(c, t0 + 1 * Radial, hx, y, hz, htx, htz, cr, 0f, -1f, fl);
            Ring(c, t0 + 2 * Radial, hx, y, hz, htx, htz, cr, 1f, 0f, fl);
            Ring(c, t0 + 3 * Radial, hx + htx * (gx - gw), y, hz + htz * (gx - gw), htx, htz, cr, 1f, 0f, fl);
            Ring(c, t0 + 4 * Radial, hx + htx * gx, y, hz + htz * gx, htx, htz, gd, 0.15f, 0.99f, fl);       // the groove: a V whose normals face the side,
            Ring(c, t0 + 5 * Radial, hx + htx * gx, y, hz + htz * gx, htx, htz, gd, 0.15f, -0.99f, fl);      // so the shader draws it as a dark line
            Ring(c, t0 + 6 * Radial, hx + htx * (gx + gw), y, hz + htz * (gx + gw), htx, htz, cr, 1f, 0f, fl);
            Ring(c, t0 + 7 * Radial, xe, y, ze, htx, htz, cr, 1f, 0f, fl);
            Ring(c, t0 + 8 * Radial, xe, y, ze, htx, htz, cr, nrC, naC, fl);
            Ring(c, t0 + 9 * Radial, fx, y, fz, htx, htz, R * TipRatio, nrC, naC, fl);
            Ring(c, t0 + 10 * Radial, fx, y, fz, htx, htz, R * TipRatio, 0f, 1f, fl);
            int apex = t0 + MainTipRings * Radial;
            c.V[apex] = new Vector3(fx, y, fz); c.N[apex] = new Vector3(htx, 0f, htz);
            float o = _outline;
            int ob = apex + 1;
            Ring(c, ob + 0 * Radial, hx - htx * o, y, hz - htz * o, htx, htz, cr + o, 1f, 0f, OutlineFlat);
            Ring(c, ob + 1 * Radial, xe, y, ze, htx, htz, cr + o, 1f, 0f, OutlineFlat);
            float ox = fx + htx * o * 1.3f, oz = fz + htz * o * 1.3f;
            Ring(c, ob + 2 * Radial, ox, y, oz, htx, htz, R * TipRatio + o, 1f, 0f, OutlineFlat);
            Ring(c, ob + 3 * Radial, ox, y, oz, htx, htz, R * TipRatio + o, 0f, 1f, OutlineFlat);
            c.V[ob + OutlineRings * Radial] = new Vector3(ox, y, oz); c.N[ob + OutlineRings * Radial] = new Vector3(htx, 0f, htz);

            // the head's silver gradient runs over the head's extent on screen (vertical heads: along the head; horizontal heads: across the collar)
            float zMid, zHalf;
            if (Mathf.Abs(htz) > 0.5f) { zMid = 0.5f * (hz + fz); zHalf = 0.5f * Mathf.Abs(fz - hz); }
            else { zMid = hz; zHalf = cr; }
            c.Tip.SetFloat(HeadZId, zMid); c.Cone.SetFloat(HeadZId, zMid);
            c.Tip.SetFloat(HeadHalfId, zHalf); c.Cone.SetFloat(HeadHalfId, zHalf);

            // hard shadow ribbon on the board, pushed to the lower right (+x, world -z); grows a little while the cable is lifted
            float so = ShadowOfR * R + lift * 0.6f;
            int st = 0;
            Station(c, st++, c.Cx[0] - c.Tx[0] * R * 0.85f, c.Cz[0] - c.Tz[0] * R * 0.85f, c.Tx[0], c.Tz[0], R * 0.45f, so);
            for (int k = 0; k < rb; k++) Station(c, st++, c.Cx[k], c.Cz[k], c.Tx[k], c.Tz[k], R * 0.98f, so);
            Station(c, st++, hx, hz, htx, htz, cr, so);
            Station(c, st++, xe, ze, htx, htz, cr, so);
            Station(c, st, fx, fz, htx, htz, R * 0.30f, so);
        }

        // One ring of Radial vertices around centre (x, y, z), tangent (tx, tz): normal = radial * nr + tangent * na.
        static void Ring(Cable c, int baseIdx, float x, float y, float z, float tx, float tz, float radius, float nr, float na, float vs = 1f)
        {
            for (int j = 0; j < Radial; j++)
            {
                float cs = Cos[j], sn = Sin[j];
                float dx = cs * tz, dy = sn, dz = -cs * tx;              // side = up x t = (tz, 0, -tx)
                c.V[baseIdx + j] = new Vector3(x + radius * dx, y + radius * dy * vs, z + radius * dz);
                float nx = dx * nr + tx * na, ny = dy * nr / vs, nz = dz * nr + tz * na;     // squashing y by vs tilts the normals toward up by 1/vs
                float inv = 1f / Mathf.Max(1e-6f, Mathf.Sqrt(nx * nx + ny * ny + nz * nz));
                c.N[baseIdx + j] = new Vector3(nx * inv, ny * inv, nz * inv);
            }
        }

        static void Station(Cable c, int i, float x, float z, float tx, float tz, float half, float so)
        {
            float sx = tz * half, sz = -tx * half;                     // side vector scaled
            c.SV[2 * i] = new Vector3(x + sx + so, 0.003f, z + sz - so);
            c.SV[2 * i + 1] = new Vector3(x - sx + so, 0.003f, z - sz - so);
        }

        void Upload(Cable c, bool first)
        {
            if (first)
            {
                c.Mesh.SetVertices(c.V); c.Mesh.SetNormals(c.N);
                c.Mesh.subMeshCount = 4;
                c.Mesh.SetIndices(c.BodyIdx, MeshTopology.Triangles, 0, false);
                c.Mesh.SetIndices(c.TipIdx, MeshTopology.Triangles, 1, false);
                c.Mesh.SetIndices(c.ConeIdx, MeshTopology.Triangles, 2, false);
                c.Mesh.SetIndices(c.OutlineIdx, MeshTopology.Triangles, 3, false);
                c.Mesh.bounds = new Bounds(new Vector3(_level.W * 0.5f, 0.5f, -_level.H * 0.5f), new Vector3(_level.W + 24f, 4f, _level.H + 24f));
                c.ShadowMesh.SetVertices(c.SV);
                c.ShadowMesh.SetIndices(c.ShadowIdx, MeshTopology.Triangles, 0, false);
                c.ShadowMesh.bounds = c.Mesh.bounds;
            }
            else
            {
                c.Mesh.SetVertices(c.V, 0, c.V.Length, NoChecks);
                c.Mesh.SetNormals(c.N, 0, c.N.Length, NoChecks);
                c.ShadowMesh.SetVertices(c.SV, 0, c.SV.Length, NoChecks);
            }
        }

        void Rebuild(Cable c, float adv, float lift) { Build(c, adv, lift); Upload(c, false); }

        void ClearOffsets(Cable c) { Array.Clear(c.Off, 0, c.Off.Length); }

        void Rest(Cable c)
        {
            ClearOffsets(c);
            Rebuild(c, 0f, c.Hint ? _tuning.LiftCells : 0f);
        }

        // ------------------------------------------------------------------ IBoardView

        public void SetReducedMotion(bool on) { _reduced = on; }

        public void Restore(int arrowId)
        {
            var c = _cables[arrowId];
            c.Alive = true; c.State = St.Idle; c.Hint = false; c.HintGo.SetActive(false); c.ShudderStart = -1;
            c.Go.transform.localPosition = Vector3.zero; c.ShadowGo.transform.localPosition = Vector3.zero;
            c.Go.SetActive(true); c.ShadowGo.SetActive(true); c.GrooveGo.SetActive(true);
            c.Body.SetFloat("_Brightness", _failed ? 0.55f : 1f);
            Rest(c);
        }

        public void StartSlide(int arrowId, SlidePlan plan)
        {
            var c = _cables[arrowId];
            c.Plan = plan; c.State = St.Sliding; c.Alive = false; c.Hint = false; c.HintGo.SetActive(false); c.GrooveGo.SetActive(false);
            ClearOffsets(c);
            c.Body.SetFloat("_Brightness", _failed ? 0.55f : 1f);
        }

        public void StartBump(int arrowId, int gap, int[] blockers, double tapMs)
        {
            var c = _cables[arrowId];
            c.State = St.Bumping; c.Gap = gap; c.TapMs = tapMs; c.Hint = false; c.HintGo.SetActive(false);
            c.ContactMs = BumpMotion.ContactMs(_tuning, gap); c.TotalMs = BumpMotion.TotalMs(_tuning, gap);
            var dir = DirVector(c.Arrow.Dir);
            double contact = tapMs + c.ContactMs;
            if (blockers != null)
                foreach (int id in blockers)
                    if (id >= 0 && id < _cables.Length && _cables[id].State == St.Idle) { _cables[id].ShudderStart = contact; _cables[id].ShudderDir = dir; }
        }

        static Vector3 DirVector(Dir d)
        {
            switch (d) { case Dir.R: return new Vector3(1, 0, 0); case Dir.L: return new Vector3(-1, 0, 0); case Dir.U: return new Vector3(0, 0, 1); default: return new Vector3(0, 0, -1); }
        }

        public void SetHint(int arrowId)
        {
            if (_hintId >= 0 && _hintId < _cables.Length)
            {
                var old = _cables[_hintId];
                old.Hint = false; old.HintGo.SetActive(false);
                if (old.State == St.Idle) Rest(old);
            }
            _hintId = arrowId;
            if (arrowId >= 0 && arrowId < _cables.Length)
            {
                var c = _cables[arrowId];
                if (c.State == St.Idle) { c.Hint = true; c.HintGo.SetActive(true); Rest(c); }
            }
        }

        public void SetSlideOut(float progress) { _stage.SetSlideOut(progress); }

        public void SetFailed(bool failed)
        {
            _failed = failed;
            ApplyBrightness();
        }

        void ApplyBrightness()
        {
            foreach (var c in _cables)
            {
                float b = _failed ? 0.55f : 1f;
                c.Body.SetFloat("_Brightness", b);
                c.Tip.SetFloat("_Brightness", b); c.Cone.SetFloat("_Brightness", b); c.Outline.SetFloat("_Brightness", b);
            }
        }

        public bool TryScreenToBoard(Vector2 screen, out Vector2 board) => _stage.ScreenToBoard(screen, out board);

        static float Smooth(float x) => x <= 0f ? 0f : x >= 1f ? 1f : x * x * (3f - 2f * x);

        public void Tick(double nowMs)
        {
            _stage.Refit();
            int moving = 0;
            var tun = _tuning;
            for (int i = 0; i < _cables.Length; i++)
            {
                var c = _cables[i];
                switch (c.State)
                {
                    case St.Sliding:
                    {
                        moving++;
                        if (nowMs >= c.Plan.FinishMs) { c.State = St.Gone; c.Go.SetActive(false); c.ShadowGo.SetActive(false); break; }
                        float lift = tun.LiftCells * Smooth((float)((nowMs - c.Plan.TapMs) / tun.LiftMs));
                        Rebuild(c, (float)c.Plan.AdvanceAt(nowMs), lift);
                        break;
                    }
                    case St.Bumping:
                    {
                        moving++;
                        float t = (float)(nowMs - c.TapMs);
                        if (t >= c.TotalMs + tun.LiftMs) { c.State = St.Idle; Rest(c); break; }
                        float since = t - c.ContactMs;
                        for (int j = 0; j <= c.Len; j++) c.Off[j] = since > 0f ? BumpMotion.SegmentOffset(tun, j, since, _reduced) : 0f;
                        float lift = tun.LiftCells * Smooth(t / tun.LiftMs) * (1f - Smooth((t - c.TotalMs) / tun.LiftMs));
                        Rebuild(c, BumpMotion.Advance(tun, c.Gap, t), lift);
                        break;
                    }
                }
                if (c.ShudderStart >= 0)
                {
                    float since = (float)(nowMs - c.ShudderStart);
                    float sh = BumpMotion.ShudderFor(tun, since, _reduced);
                    var offset = c.ShudderDir * sh;
                    c.Go.transform.localPosition = offset; c.ShadowGo.transform.localPosition = offset;
                    if (since >= tun.BlockerShudderMs) { c.ShudderStart = -1; c.Go.transform.localPosition = Vector3.zero; c.ShadowGo.transform.localPosition = Vector3.zero; }
                }
            }
            MovingCount = moving;
        }

        // ------------------------------------------------------------------ teardown

        void Clear()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            foreach (var o in _owned) if (o != null) UnityEngine.Object.Destroy(o);
            _owned.Clear();
            _cables = new Cable[0];
            _stage.SetSlideOut(0f);
        }

        public void Dispose() { Clear(); }
    }
}
