using System;
using System.Collections.Generic;
using System.IO;
using Arrows.Core;
using Arrows.Game;
using UnityEditor;
using UnityEngine;

namespace Arrows.GameEditor
{
    /// <summary>
    /// Deterministic desktop capture (harness H1). Renders the real board view + HUD on the GPU into a RenderTexture at fixed resolutions, with the
    /// simulation clock set by hand (view.Tick(ms)), so the same input gives the same PNGs. No emulator, no stale frames.
    /// Batch (needs a GPU, so no -nographics):
    /// <c>Unity -batchmode -projectPath P -executeMethod Arrows.GameEditor.CaptureTool.RunAll -logFile L</c>
    /// Env: ARROWS_CAPTURE_DIR (default Logs/capture), ARROWS_CAPTURE_LEVELS (default "pack4,dog"), ARROWS_CAPTURE_RES (default "780x1688,1080x2340"),
    /// ARROWS_CAPTURE_SHEET=1 also writes every 16.7 ms frame of the blocked bump (contact sheet input, 780 wide only).
    /// Files: &lt;level&gt;_&lt;W&gt;x&lt;H&gt;_&lt;moment&gt;.png with moments idle, hint, lift, mid-slide, blocked+0/30/60/120/250/400, win, cleared-card, zoom.
    /// </summary>
    public static class CaptureTool
    {
        public static readonly int[] BlockedMarks = { 0, 30, 60, 120, 250, 400 };

        [MenuItem("Arrows/Dev/Capture")]
        public static void RunAll()
        {
            string dir = Env("ARROWS_CAPTURE_DIR", "Logs/capture");
            Directory.CreateDirectory(dir);
            if (Env("ARROWS_CAPTURE_MODE", "") == "ui")
            {
                int n;
                try { n = CaptureUi(dir); }
                finally { BoardStage.ScreenOverride = Vector2Int.zero; }
                Debug.Log("ARROWS_CAPTURE_DONE files=" + n + " dir=" + dir);
                if (Application.isBatchMode) EditorApplication.Exit(0);
                return;
            }
            var levels = Env("ARROWS_CAPTURE_LEVELS", "pack4,dog").Split(',');
            var res = Env("ARROWS_CAPTURE_RES", "780x1688,1080x2340").Split(',');
            bool sheet = Env("ARROWS_CAPTURE_SHEET", "0") == "1";
            int written = 0;
            try
            {
                foreach (var r in res)
                {
                    var wh = r.Split('x'); int w = int.Parse(wh[0]), h = int.Parse(wh[1]);
                    foreach (var l in levels) written += CaptureLevel(l.Trim(), w, h, dir, sheet && w == 780);
                }
            }
            finally { BoardStage.ScreenOverride = Vector2Int.zero; }
            Debug.Log("ARROWS_CAPTURE_DONE files=" + written + " dir=" + dir);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>
        /// M3 screens (verify round 2): end cards with 3/2/1 stars, failed card with and without revive, level select (fresh / part-cleared) and the menu.
        /// Env ARROWS_CAPTURE_MODE=ui. 780x1688, Showcase behind the HUD. Files: card-cleared-3/2/1, card-failed-revive, card-failed-norevive,
        /// levels-fresh, levels-progress, menu.
        /// </summary>
        static int CaptureUi(string dir)
        {
            const int W = 780, H = 1688;
            int count = 0;
            BoardStage.ScreenOverride = new Vector2Int(W, H);
            void Scene(string name, Action<Hud, Board3DView, GameSession> setup)
            {
                var host = new GameObject("CaptureUiHost");
                try
                {
                    BoardStage.ConfigureRenderPipeline();
                    var stage = BoardStage.Create(host.transform);
                    var tuning = new MotionTuning();
                    var entry = LevelCatalog.Resolve("showcase");
                    var hud = new Hud(host.transform, tuning, "x");
                    hud.Canvas.renderMode = RenderMode.ScreenSpaceCamera; hud.Canvas.worldCamera = stage.Camera; hud.Canvas.planeDistance = 1f;
                    var session = new GameSession(entry.Level, tuning);
                    var view = new Board3DView(stage);
                    view.SetLevel(entry.Level, session.State.Alive, entry.Colours, tuning);
                    hud.SetLevel(entry.Title, entry.Subtitle, session.CablesLeft, 3, 3);
                    view.Tick(0);
                    setup(hud, view, session);
                    Save(stage.Camera, W, H, Path.Combine(dir, name + ".png")); count++;
                    view.Dispose();
                }
                finally { UnityEngine.Object.DestroyImmediate(host); }
            }
            foreach (int stars in new[] { 3, 2, 1 })
            {
                int st = stars;
                Scene("card-cleared-" + st, (hud, view, s) =>
                {
                    view.SetSlideOut(1f);
                    hud.ShowCard(true, st == 3 ? "NO MISTAKES" : (st == 2 ? "1 MISTAKE" : "2 MISTAKES"), "NEXT", st, false);
                });
            }
            Scene("card-failed-revive", (hud, view, s) => { hud.SetHearts(0, false); hud.ShowCard(false, s.Level.Name, "AGAIN", -1, true); });
            Scene("card-failed-norevive", (hud, view, s) => { hud.SetHearts(0, false); hud.ShowCard(false, s.Level.Name, "AGAIN", -1, false); });
            Scene("levels-fresh", (hud, view, s) =>
            {
                hud.BindProgress(new PlayerProgress(33)); hud.SetLevelPicker(33, 0); hud.OpenLevels();
            });
            Scene("levels-progress", (hud, view, s) =>
            {
                var p = new PlayerProgress(33);
                int[] mixed = { 3, 2, 1, 3, 3, 1, 2, 3, 2 };            // levels 1-9
                for (int i = 0; i < mixed.Length; i++) p.Record(i, mixed[i]);
                hud.BindProgress(p); hud.SetLevelPicker(33, 9); hud.OpenLevels();
            });
            // paged level select (M4): 123 levels, 1-45 cleared, so the panel opens on page 2; then page 1 and page 3 via the arrows
            Func<PlayerProgress> p45 = () => { var p = new PlayerProgress(123); for (int i = 0; i < 45; i++) p.Record(i, 1 + i % 3); return p; };
            Scene("levels-page2", (hud, view, s) => { hud.BindProgress(p45()); hud.SetLevelPicker(123, 45); hud.OpenLevels(); });
            Scene("levels-page1", (hud, view, s) => { hud.BindProgress(p45()); hud.SetLevelPicker(123, 45); hud.OpenLevels(); ClickButton(hud, "_prevPage"); });
            Scene("levels-page3", (hud, view, s) => { hud.BindProgress(p45()); hud.SetLevelPicker(123, 45); hud.OpenLevels(); ClickButton(hud, "_nextPage"); });
            Scene("menu", (hud, view, s) =>
            {
                typeof(Hud).GetMethod("OpenMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);
            });
            return count;
        }

        /// <summary>A key as before (showcase, dog, packN ...) or a 1-based play-list position ("117").</summary>
        static LevelEntry ResolveKey(string key)
        {
            if (int.TryParse(key, out int n)) return LevelCatalog.Playlist()[n - 1];
            return LevelCatalog.Resolve(key);
        }

        static void ClickButton(Hud hud, string field)
        {
            var f = typeof(Hud).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var b = f.GetValue(hud);
            var clicked = b.GetType().GetField("Clicked").GetValue(b) as Action;
            clicked?.Invoke();
        }

        static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        static int CaptureLevel(string key, int W, int H, string dir, bool sheet)
        {
            int count = 0;
            BoardStage.ScreenOverride = new Vector2Int(W, H);
            var host = new GameObject("CaptureHost");
            try
            {
                BoardStage.ConfigureRenderPipeline();
                var stage = BoardStage.Create(host.transform);
                var tuning = new MotionTuning();
                var entry = ResolveKey(key);
                var hud = new Hud(host.transform, tuning, "x");
                hud.Canvas.renderMode = RenderMode.ScreenSpaceCamera; hud.Canvas.worldCamera = stage.Camera; hud.Canvas.planeDistance = 1f;
                var session = new GameSession(entry.Level, tuning);
                var view = new Board3DView(stage);
                view.SetLevel(entry.Level, session.State.Alive, entry.Colours, tuning);
                hud.SetLevel(entry.Title, entry.Subtitle, session.CablesLeft, 3, 3);
                string prefix = Path.Combine(dir, key + "_" + W + "x" + H + "_");
                float cellPx = H / (2f * stage.Camera.orthographicSize);
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllText(prefix + "meta.json", "{\"level\":\"" + key + "\",\"gridW\":" + entry.Level.W + ",\"gridH\":" + entry.Level.H +
                    ",\"cables\":" + entry.Level.Arrows.Length + ",\"screenW\":" + W + ",\"screenH\":" + H + ",\"cellPx\":" + cellPx.ToString("F3", inv) + "}");
                void Shot(string moment) { Save(stage.Camera, W, H, prefix + moment + ".png"); count++; }

                view.Tick(0); Shot("idle");

                // hint: the first free cable highlighted
                int hintId = FirstFree(session);
                view.SetHint(hintId); view.Tick(100); Shot("hint"); view.SetHint(-1);

                // lift: the longest free cable, 90 % through the lift, before it moves
                int best = LongestFree(session);
                var tap = session.Tap(best, 0);
                view.StartSlide(best, tap.Plan);
                hud.SetCablesLeft(session.CablesLeft); hud.SetProgress((float)session.Progress);
                view.Tick(tuning.LiftMs * 0.9); Shot("lift");
                view.Tick(260); Shot("mid-slide");
                view.Tick(tap.Plan.FinishMs + 10);

                // blocked: first blocked cable at t = 1000; named marks after contact
                int blocked = AutoplayPlanner.Next(session.State, true);
                if (blocked >= 0 && !Engine.IsFree(session.State, blocked))
                {
                    var b = session.Tap(blocked, 1000);
                    view.StartBump(blocked, b.BumpGap, b.Blockers, 1000);
                    hud.SetHearts(session.State.Hearts, false);
                    foreach (int ms in BlockedMarks) { view.Tick(b.ContactAtMs + ms); Shot("blocked+" + ms); }
                    if (sheet) BumpSheet(stage, view, session, tuning, entry.Level, blocked, b, W, H, key, dir);
                    view.Tick(b.BumpEndMs + 50);
                }

                // solve the rest: every free cable in analysed order, slides finished
                double now = 5000;
                for (int guard = 0; guard < 500; guard++)
                {
                    int next = AutoplayPlanner.Next(session.State, false);
                    if (next < 0) break;
                    var o = session.Tap(next, now);
                    if (!o.Accepted || o.Plan == null) break;
                    view.StartSlide(next, o.Plan);
                    view.Tick(o.Plan.FinishMs + 5);
                    now = o.Plan.FinishMs + 10;
                }
                session.Update(now);
                hud.SetCablesLeft(session.CablesLeft); hud.SetProgress((float)session.Progress);
                Shot("win");

                // cleared card: board slid away, quiet card on top
                view.SetSlideOut(1f);
                hud.ShowCard(true, session.State.Mistakes == 0 ? "NO MISTAKES" : session.State.Mistakes + (session.State.Mistakes == 1 ? " MISTAKE" : " MISTAKES"), "NEXT");
                Shot("cleared-card");
                view.Dispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
            return count;
        }

        /// <summary>
        /// Contact-sheet input for harness H3: every 16.7 ms from 30 ms before contact to 400 ms after, once with the real feedback (n/) and once with
        /// reduced motion (r/, no compress, ripple or shudder). The difference between the two is exactly what recoil, ripple and shudder add.
        /// bump.json has the screen rectangles to inspect: the head, body segments 1-3 behind it, and each blocker.
        /// </summary>
        static void BumpSheet(BoardStage stage, Board3DView view, GameSession session, MotionTuning tuning, Level level, int blocked, TapOutcome b, int W, int H, string key, string dir)
        {
            string sd = Path.Combine(dir, "bump_" + key + "_" + W + "x" + H);
            Directory.CreateDirectory(sd); Directory.CreateDirectory(Path.Combine(sd, "n")); Directory.CreateDirectory(Path.Combine(sd, "r"));
            var arrow = level.Arrows[blocked];
            int len = arrow.Cells.Length;
            var trace = Arrows.Core.Motion.TraceFor(level, arrow);
            var poses = Arrows.Core.Motion.PosesAt(trace, len, b.BumpGap);
            float ppc = H / (2f * stage.Camera.orthographicSize);
            var cam = stage.Camera.transform.position;
            Func<float, float> px = cx => W * 0.5f + (cx - cam.x) * ppc;
            Func<float, float> py = cy => H * 0.5f - ((-cy) - cam.z) * ppc;
            Func<float, float, float, float, string> rect = (x0, y0, x1, y1) =>
            {
                float r = 0.5f;
                return "[" + Mathf.RoundToInt(px(x0 - r)) + "," + Mathf.RoundToInt(py(y0 - r)) + "," + Mathf.RoundToInt(px(x1 + r)) + "," + Mathf.RoundToInt(py(y1 + r)) + "]";
            };
            Func<SegmentPose[], int, int, string> span = (ps, from, to) =>
            {
                float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
                for (int i = from; i <= to; i++) { x0 = Mathf.Min(x0, ps[i].X); x1 = Mathf.Max(x1, ps[i].X); y0 = Mathf.Min(y0, ps[i].Y); y1 = Mathf.Max(y1, ps[i].Y); }
                return rect(x0, y0, x1, y1);
            };
            // head: the head cell plus the tip's reach; body: segments 1..3 behind the head (fewer for short cables)
            var head = poses[len - 1];
            var dirv = arrow.Dir;
            float tx = dirv == Dir.R ? 1f : dirv == Dir.L ? -1f : 0f, ty = dirv == Dir.D ? 1f : dirv == Dir.U ? -1f : 0f;
            string headRect = rect(Mathf.Min(head.X, head.X + tx * 0.5f), Mathf.Min(head.Y, head.Y + ty * 0.5f), Mathf.Max(head.X, head.X + tx * 0.5f), Mathf.Max(head.Y, head.Y + ty * 0.5f));
            int firstBody = Mathf.Max(0, len - 4), lastBody = len - 2;
            string bodyRect = lastBody >= firstBody ? span(poses, firstBody, lastBody) : "null";
            var blockerRects = new List<string>();
            if (b.Blockers != null)
                foreach (int id in b.Blockers)
                {
                    var cells = level.Arrows[id].Cells; float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
                    foreach (var c in cells) { x0 = Mathf.Min(x0, c.X); x1 = Mathf.Max(x1, c.X); y0 = Mathf.Min(y0, c.Y); y1 = Mathf.Max(y1, c.Y); }
                    blockerRects.Add(rect(x0, y0, x1, y1));
                }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            const double frameMs = 1000.0 / 60.0, startMs = -30.0;
            double contactRel = b.ContactAtMs - 1000.0;
            double tap2 = 20000;
            for (int pass = 0; pass < 2; pass++)
            {
                view.SetReducedMotion(pass == 1);
                double tap = tap2 + pass * 20000;
                view.StartBump(blocked, b.BumpGap, b.Blockers, tap);
                for (int k = 0; k <= 26; k++)
                {
                    view.Tick(tap + contactRel + startMs + k * frameMs);
                    Save(stage.Camera, W, H, Path.Combine(sd, pass == 0 ? "n" : "r", "f" + k.ToString("00") + ".png"));
                }
                view.Tick(tap + b.BumpEndMs - 1000.0 + 100);
            }
            view.SetReducedMotion(false);
            File.WriteAllText(Path.Combine(sd, "bump.json"), "{\"frameMs\":" + frameMs.ToString("F3", inv) + ",\"firstFrameMs\":" + startMs.ToString("F1", inv) +
                ",\"contactMs\":0,\"cellPx\":" + ppc.ToString("F3", inv) + ",\"gap\":" + b.BumpGap + ",\"len\":" + len +
                ",\"headRect\":" + headRect + ",\"bodyRect\":" + bodyRect + ",\"blockerRects\":[" + string.Join(",", blockerRects) + "]}");
        }

        static int FirstFree(GameSession s)
        {
            for (int i = 0; i < s.Level.Arrows.Length; i++) if (Engine.IsFree(s.State, i)) return i;
            return -1;
        }

        static int LongestFree(GameSession s)
        {
            int best = -1, bestLen = -1;
            for (int i = 0; i < s.Level.Arrows.Length; i++)
                if (Engine.IsFree(s.State, i) && s.Level.Arrows[i].Cells.Length > bestLen) { best = i; bestLen = s.Level.Arrows[i].Cells.Length; }
            return best;
        }

        static void Save(Camera cam, int W, int H, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = prev;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
