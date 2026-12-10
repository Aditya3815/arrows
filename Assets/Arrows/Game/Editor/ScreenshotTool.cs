using System.IO;
using Arrows.Core;
using Arrows.Game;
using UnityEditor;
using UnityEngine;

namespace Arrows.GameEditor
{
    /// <summary>
    /// Dev tool: renders the game (board, cables, HUD) to PNG files without a device, to catch pink shaders and layout slips before an APK build.
    /// Batch: <c>-executeMethod Arrows.GameEditor.ScreenshotTool.RenderAll</c>, output folder from env ARROWS_SHOT_DIR. Needs a GPU (no -nographics).
    /// These are debugging renders, not the acceptance screenshots (those come from the emulator).
    /// </summary>
    public static class ScreenshotTool
    {
        const int W = 780, H = 1688;

        [MenuItem("Arrows/Dev/Render Screenshots")]
        public static void RenderAll()
        {
            string dir = System.Environment.GetEnvironmentVariable("ARROWS_SHOT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs/shots";
            Directory.CreateDirectory(dir);
            BoardStage.ScreenOverride = new Vector2Int(W, H);
            try
            {
                for (int li = 0; li < 2; li++) RenderLevel(li, dir);
            }
            finally { BoardStage.ScreenOverride = Vector2Int.zero; }
            Debug.Log("ARROWS_SHOTS_DONE " + dir);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void RenderLevel(int index, string dir)
        {
            var host = new GameObject("ShotHost");
            BoardStage.ConfigureRenderPipeline();
            var stage = BoardStage.Create(host.transform);
            var tuning = new MotionTuning();
            var pack = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels").text);
            var shapes = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels-shape").text);
            Level level = index == 0 ? pack[LevelPick.ClosestToCableCount(pack, 11)] : System.Array.Find(shapes, l => l.Name.Contains("Dog"));
            int[] palette = index == 0 ? new[] { 0, 1, 2, 3, 4 } : new[] { 1, 2, 4 };
            var assigned = CableColors.Assign(level, palette.Length);
            var colours = new int[assigned.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = palette[assigned[i]];

            var hud = new Hud(host.transform, tuning, "x");
            hud.Canvas.renderMode = RenderMode.ScreenSpaceCamera; hud.Canvas.worldCamera = stage.Camera; hud.Canvas.planeDistance = 1f;
            var session = new GameSession(level, tuning);
            hud.SetLevel(level.Name, index == 0 ? "" : "Shape", session.CablesLeft, 3, 3, "SWITCH");
            var view = new Board3DView(stage);
            view.SetLevel(level, session.State.Alive, colours, tuning);
            Capture(stage.Camera, Path.Combine(dir, "lvl" + index + "-idle.png"));

            // mid-slide: the longest free cable, 260 ms after the tap
            int best = -1, bestLen = -1;
            for (int i = 0; i < level.Arrows.Length; i++) if (Engine.IsFree(session.State, i) && level.Arrows[i].Cells.Length > bestLen) { best = i; bestLen = level.Arrows[i].Cells.Length; }
            var o = session.Tap(best, 0);
            view.StartSlide(best, o.Plan);
            hud.SetCablesLeft(session.CablesLeft); hud.SetProgress((float)session.Progress);
            view.Tick(260);
            Capture(stage.Camera, Path.Combine(dir, "lvl" + index + "-slide.png"));
            view.Tick(o.Plan.FinishMs + 10);

            // blocked: first blocked cable, right after contact
            int blocked = AutoplayPlanner.Next(session.State, true);
            var b = session.Tap(blocked, 1000);
            view.StartBump(blocked, b.BumpGap, b.Blockers, 1000);
            hud.SetHearts(session.State.Hearts, false);
            view.Tick(b.ContactAtMs + 35);
            Capture(stage.Camera, Path.Combine(dir, "lvl" + index + "-bump.png"));

            view.Dispose();
            Object.DestroyImmediate(host);
        }

        static void Capture(Camera cam, string path)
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
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
            Debug.Log("ARROWS_SHOT_WRITTEN " + path);
        }
    }
}
