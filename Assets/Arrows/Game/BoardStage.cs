using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arrows.Game
{
    /// <summary>
    /// Camera, light and the screen-to-board mapping shared by every view. The board lies in the XZ plane seen from straight above:
    /// board point (bx, by) (by grows downward on screen, as in the engine) is world (bx, y, -by). Orthographic, so the mapping is exact.
    /// </summary>
    public sealed class BoardStage
    {
        public const float RingWidth = 0.55f;                 // bezel ring around the play area, in cells
        public static readonly Color ScreenBackground = HexColor("#15181c");

        public Camera Camera { get; private set; }
        public Light Light { get; private set; }
        public Transform Root { get; private set; }

        /// <summary>Editor tools only: pretend the screen has this size (0 = use the real one).</summary>
        public static Vector2Int ScreenOverride;
        static int ScreenW => ScreenOverride.x > 0 ? ScreenOverride.x : Screen.width;
        static int ScreenH => ScreenOverride.y > 0 ? ScreenOverride.y : Screen.height;

        int _w = 1, _h = 1, _screenW, _screenH;
        float _baseX, _slideTravel;

        public static BoardStage Create(Transform parent)
        {
            var s = new BoardStage();
            s.Root = new GameObject("BoardStage").transform;
            s.Root.SetParent(parent, false);

            var camGo = new GameObject("BoardCamera");
            camGo.transform.SetParent(s.Root, false);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            s.Camera = camGo.AddComponent<Camera>();
            s.Camera.orthographic = true;
            s.Camera.nearClipPlane = 0.3f;
            s.Camera.farClipPlane = 60f;
            s.Camera.clearFlags = CameraClearFlags.SolidColor;
            s.Camera.backgroundColor = ScreenBackground;
            s.Camera.allowMSAA = true;
            camGo.AddComponent<AudioListener>();

            // One directional light from the upper left of the screen: it travels toward the lower right (+x, world -z) and down.
            var lightGo = new GameObject("KeyLight");
            lightGo.transform.SetParent(s.Root, false);
            lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.82f, -0.40f).normalized);
            s.Light = lightGo.AddComponent<Light>();
            s.Light.type = LightType.Directional;
            s.Light.shadows = LightShadows.None;              // shadows are drawn by hand (hard, 0.1 cell offset): no shadow maps, no acne
            s.Light.color = new Color(1f, 0.96f, 0.90f);
            s.Light.intensity = 1f;
            return s;
        }

        /// <summary>Fits a board of w x h cells: plate about 90 % of the screen width, a little above the screen's middle (room for the HUD).</summary>
        public void Fit(int w, int h)
        {
            _w = w; _h = h; _screenW = ScreenW; _screenH = ScreenH;
            float plateW = w + 2f * RingWidth, plateH = h + 2f * RingWidth;
            float upp = plateW / (0.90f * _screenW);                                  // world units per pixel
            float uppH = plateH / (0.56f * _screenH);
            if (uppH > upp) upp = uppH;
            Camera.orthographicSize = upp * _screenH * 0.5f;
            float cx = (w - 1) * 0.5f, cz = -(h - 1) * 0.5f;
            const float centreFromBottom = 0.515f;
            Camera.transform.position = new Vector3(cx, 20f, cz - (centreFromBottom - 0.5f) * 2f * Camera.orthographicSize);
            _baseX = cx;
            _slideTravel = 0.5f * plateW + Camera.orthographicSize * Camera.aspect + 0.5f;   // enough to carry the whole plate off screen
        }

        /// <summary>Win visuals: slides the whole board off to the left by moving the camera right (0..1). Cubic ease-in, no bounce.</summary>
        public void SetSlideOut(float progress)
        {
            float p = Mathf.Clamp01(progress);
            var pos = Camera.transform.position;
            pos.x = _baseX + _slideTravel * p * p * p;
            Camera.transform.position = pos;
        }

        /// <summary>Call every frame: refits after a rotation / window change.</summary>
        public void Refit() { if (ScreenW != _screenW || ScreenH != _screenH) Fit(_w, _h); }

        public bool ScreenToBoard(Vector2 screen, out Vector2 board)
        {
            var w = Camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, Camera.nearClipPlane + 1f));
            board = new Vector2(w.x, -w.z);
            return true;
        }

        public static Color HexColor(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        /// <summary>The URP asset's MSAA is raised to 4x on a runtime copy, so the project's asset on disk is untouched.</summary>
        public static void ConfigureRenderPipeline()
        {
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (current == null) { Debug.LogError("Arrows: the active render pipeline is not URP"); return; }
            var copy = Object.Instantiate(current);
            copy.msaaSampleCount = 4;
            QualitySettings.renderPipeline = copy;
        }
    }
}
