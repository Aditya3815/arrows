using Arrows.Core;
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
        public static readonly Color ScreenBackground = HexColor("#15181c");

        public Camera Camera { get; private set; }
        public Light Light { get; private set; }
        public Transform Root { get; private set; }

        /// <summary>Editor tools only: pretend the screen has this size (0 = use the real one).</summary>
        public static Vector2Int ScreenOverride;
        static int ScreenW => ScreenOverride.x > 0 ? ScreenOverride.x : Screen.width;
        static int ScreenH => ScreenOverride.y > 0 ? ScreenOverride.y : Screen.height;

        /// <summary>Pinch-zoom / pan state (only used when <see cref="ZoomEnabled"/>: small cells such as the Dog).</summary>
        public readonly ZoomPan Zoom = new ZoomPan();
        public bool ZoomEnabled { get; private set; }

        int _w = 1, _h = 1, _screenW, _screenH;
        float _baseX, _slideTravel, _slideOffset, _baseOrtho;
        Transform _backdrop;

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
            // Camera-clear hypothesis (F11): make the URP camera data explicit so the base camera clears colour and depth every frame.
            var data = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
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
            s.MakeBackdrop();
            return s;
        }

        /// <summary>
        /// A flat slab in the screen colour behind everything. The camera also clears to that colour, but on the Android emulator the clear did not
        /// reach the screen (stale frames showed through between levels), so every pixel is also covered by real geometry.
        /// </summary>
        void MakeBackdrop()
        {
            var shader = Resources.Load<Shader>("Shaders/ArrowsMatte");
            if (shader == null) shader = Shader.Find("Arrows/Matte");
            if (shader == null) return;
            var mesh = new Mesh { name = "Backdrop" };
            var col = new Color[4];
            var c = ScreenBackground.linear; c.a = 0f;                      // alpha 0 = flat, unlit by the key light
            for (int i = 0; i < 4; i++) col[i] = c;
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(.5f, 0, .5f), new Vector3(-.5f, 0, .5f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.colors = col;
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e4f, 1f, 1e4f));
            var mat = new Material(shader);
            mat.SetFloat("_NoiseAmount", 0f);
            var go = new GameObject("Backdrop", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(Root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            _backdrop = go.transform;
        }

        /// <summary>The square plate's side in cells for a grid of w x h cells (the grid fills 646 of the plate's 700 reference px, centred).</summary>
        public static float PlateCells(int w, int h) => CableGeometry.PlatePx / CableGeometry.GridPx * Mathf.Max(w, h);

        /// <summary>
        /// Fits a board of w x h cells: the plate is a square 700 / 780 of the screen width (reference mockups), its centre 0.515 of the screen height
        /// from the bottom (room for the HUD). A wide grid such as the Dog sits centred inside the square plate.
        /// </summary>
        public void Fit(int w, int h)
        {
            _w = w; _h = h; _screenW = ScreenW; _screenH = ScreenH;
            float plate = PlateCells(w, h);
            float upp = plate / (CableGeometry.PlatePx / CableGeometry.ReferenceWidthPx * _screenW);       // world units per pixel
            float uppH = plate / (0.56f * _screenH);
            if (uppH > upp) upp = uppH;
            _baseOrtho = upp * _screenH * 0.5f;
            Camera.orthographicSize = _baseOrtho;
            float cx = (w - 1) * 0.5f, cz = -(h - 1) * 0.5f;
            const float centreFromBottom = 0.5154f;
            float camZ = cz - (centreFromBottom - 0.5f) * 2f * Camera.orthographicSize;
            Camera.transform.position = new Vector3(cx, 20f, camZ);
            _baseX = cx;
            float half = 0.5f * plate;                                   // the plate's rectangle: the zoomed view must stay inside it
            Zoom.SetBase(cx, camZ, _baseOrtho * Camera.aspect, _baseOrtho, cx - half, cx + half, cz - half, cz + half);
            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            float cellDp = _screenH / (2f * _baseOrtho) * 160f / dpi;     // one cell on screen, in dp
            ZoomEnabled = ZoomPan.Wanted(cellDp);
            ApplyCamera();
            _slideTravel = 0.5f * plate + Camera.orthographicSize * Camera.aspect + 0.5f;   // enough to carry the whole plate off screen
            if (_backdrop != null)
            {
                float halfW = Camera.orthographicSize * Mathf.Max(Camera.aspect, 1f) + 2f;
                _backdrop.position = new Vector3(cx + _slideTravel * 0.5f, -0.4f, Camera.transform.position.z);
                _backdrop.localScale = new Vector3(_slideTravel + 2f * halfW, 1f, 2f * (Camera.orthographicSize + 2f));
            }
        }

        /// <summary>Win visuals: slides the whole board off to the left by moving the camera right (0..1). Cubic ease-in, no bounce.</summary>
        public void SetSlideOut(float progress)
        {
            float p = Mathf.Clamp01(progress);
            _slideOffset = _slideTravel * p * p * p;
            ApplyCamera();
        }

        /// <summary>Puts the camera where zoom, pan and the win slide-out say.</summary>
        void ApplyCamera()
        {
            Camera.orthographicSize = _baseOrtho / Zoom.Zoom;
            var pos = Camera.transform.position;
            pos.x = Zoom.CentreX + _slideOffset; pos.z = Zoom.CentreZ;
            Camera.transform.position = pos;
        }

        /// <summary>
        /// One zoom / pan step of a gesture: the world point under <paramref name="prevMid"/> is zoomed about by <paramref name="scale"/>, then
        /// moved so that it ends up under <paramref name="mid"/> (a pinch with scale != 1, a one-finger drag with scale == 1).
        /// </summary>
        public void Gesture(Vector2 prevMid, Vector2 mid, float scale)
        {
            if (!ZoomEnabled) return;
            ScreenToBoard(prevMid, out var f);
            float fx = f.x, fz = -f.y;
            if (Mathf.Abs(scale - 1f) > 1e-4f) { Zoom.ZoomAbout(Zoom.Zoom * scale, fx, fz); ApplyCamera(); }
            ScreenToBoard(mid, out var g);
            Zoom.PanBy(fx - g.x, fz + g.y);
            ApplyCamera();
        }

        public void ResetZoom() { Zoom.Reset(); ApplyCamera(); }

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
