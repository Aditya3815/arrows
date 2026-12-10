// THROWAWAY (plan Task 1). Renderer perf spike: 40 cables x 6 cells, procedural tube meshes rebuilt every frame.
// Produces numbers only. Delete Assets/Arrows/Spikes after the report (Docs/perf-spike.md).
//
// How to read the result: overlay on screen + a line every 10 s in Application.persistentDataPath/perf.txt
// (also Debug.Log, visible via `adb logcat -s Unity`). Skip the first 3 s (warm-up). Run for 60 s.
//
// Allocation figure = bytes allocated on the main thread per frame by everything (this script + engine C# callbacks),
// measured between consecutive Update calls. The frames in which the overlay text / log file are refreshed, and the
// frame right after (uGUI rebuild), are excluded because that garbage belongs to the overlay, not to the renderer.
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Arrows.Spikes
{
    public sealed class PerfSpike : MonoBehaviour
    {
        // ---- workload (plan: 40 cables of 6 cells, radius 0.18 cell, 8 radial segments, ring every 0.25 cell) ----
        const int TilesX = 5, TilesZ = 8;                 // 5 x 8 = 40 cables
        const int CableCount = TilesX * TilesZ;
        const float Tile = 3f;                            // each cable loops inside its own 3x3 tile
        const float LoopSize = 2.4f;                      // loop is a 2.4 x 2.4 square, perimeter 9.6 > cable length
        const float Perimeter = LoopSize * 4f;
        const float CableLength = 6f;
        const float RingStep = 0.25f;
        const int Rings = 25;                             // CableLength / RingStep + 1
        const int Radial = 8;
        const float Radius = 0.18f;
        const float Speed = 3f;                           // cells per second
        const int VertCount = Rings * Radial;
        const int TargetFps = 60;

        // ---- measurement ----
        const float WarmupSeconds = 3f;
        const float WindowSeconds = 10f;
        const float OverlaySeconds = 1f;
        const int MaxSamples = 16384;

        sealed class Series
        {
            public readonly float[] V = new float[MaxSamples];
            public int N;
            public void Add(float x) { if (N < V.Length) V[N++] = x; }
            public void Clear() { N = 0; }
            public float Percentile(float p, float[] scratch)
            {
                if (N == 0) return 0f;
                Array.Copy(V, scratch, N);
                Array.Sort(scratch, 0, N);
                int i = Mathf.Clamp(Mathf.CeilToInt(p * N) - 1, 0, N - 1);
                return scratch[i];
            }
            public float Max()
            {
                float m = 0f;
                for (int i = 0; i < N; i++) if (V[i] > m) m = V[i];
                return m;
            }
        }

        struct AllocStat
        {
            public long Max, Sum; public int Frames;
            public void Add(long b) { if (b > Max) Max = b; Sum += b; Frames++; }
            public float Avg => Frames == 0 ? 0f : (float)Sum / Frames;
        }

        readonly Series _win = new Series(), _winCpu = new Series(), _winGpu = new Series();
        readonly Series _all = new Series(), _allCpu = new Series(), _allGpu = new Series();
        readonly float[] _scratch = new float[MaxSamples];
        readonly FrameTiming[] _timings = new FrameTiming[1];
        AllocStat _allocWin, _allocAll;
        float _elapsed, _measured, _nextOverlay = OverlaySeconds, _nextWindow = WindowSeconds;
        long _lastEnd;
        int _skipAlloc;
        string _logPath;
        string _header;
        readonly StringBuilder _sb = new StringBuilder(512);
        Text _text;

        // ---- scene ----
        Camera _cam;
        int _lastW, _lastH;
        Mesh[] _meshes;
        Vector3[][] _verts, _norms;
        float[] _phase, _ox, _oz;
        readonly float[] _px = new float[Rings], _pz = new float[Rings];
        readonly float[] _cos = new float[Radial], _sin = new float[Radial];
        float _head;
        const MeshUpdateFlags UpdateFlags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("PerfSpike");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfSpike>();
        }

        void Awake()
        {
            Application.targetFrameRate = TargetFps;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;

            ConfigureRenderPipeline();
            DisableSceneDefaults();
            BuildScene();
            BuildOverlay();

            _logPath = Path.Combine(Application.persistentDataPath, "perf.txt");
            _header = "PerfSpike | " + SystemInfo.deviceModel + " | " + SystemInfo.operatingSystem + " | " +
                      SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ") | " +
                      Screen.width + "x" + Screen.height + " @" + Screen.currentResolution.refreshRateRatio.value.ToString("F0") +
                      "Hz | target " + TargetFps + " fps | " + CableCount + " cables x " + Rings + " rings x " + Radial +
                      " radial | URP MSAA " + _urpMsaa + "x | dev build " + Debug.isDebugBuild;
            File.WriteAllText(_logPath, _header + "\n");
            Debug.Log(_header);

            _lastEnd = GC.GetAllocatedBytesForCurrentThread();
        }

        // Copy of the active URP asset with MSAA 4x, so the project's asset on disk is never touched.
        // The Mobile asset already has main-light shadows on and soft shadows off.
        static int _urpMsaa = -1;

        static void ConfigureRenderPipeline()
        {
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (current == null) { Debug.LogError("PerfSpike: active render pipeline is not URP"); return; }
            var copy = Instantiate(current);
            copy.msaaSampleCount = 4;
            QualitySettings.renderPipeline = copy;
            _urpMsaa = ((UniversalRenderPipelineAsset)QualitySettings.renderPipeline).msaaSampleCount;
        }

        static void DisableSceneDefaults()
        {
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                c.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                l.gameObject.SetActive(false);
        }

        void BuildScene()
        {
            float boardX = TilesX * Tile, boardZ = TilesZ * Tile;

            var camGo = new GameObject("SpikeCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(boardX * 0.5f, 20f, boardZ * 0.5f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _cam = camGo.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 60f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
            _cam.allowMSAA = true;
            FitCamera();

            var lightGo = new GameObject("SpikeLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Hard;
            light.intensity = 1.2f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.42f);

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) Debug.LogError("PerfSpike: URP/Lit not found in build (see PerfSpikeBuild editor script)");

            // Built from code: GameObject.CreatePrimitive adds a collider, and player builds strip the physics module.
            var groundMesh = new Mesh { name = "Ground" };
            groundMesh.SetVertices(new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, boardZ), new Vector3(boardX, 0f, boardZ), new Vector3(boardX, 0f, 0f) });
            groundMesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            groundMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            var ground = new GameObject("Ground", typeof(MeshFilter), typeof(MeshRenderer));
            ground.transform.SetParent(transform, false);
            ground.GetComponent<MeshFilter>().sharedMesh = groundMesh;
            var groundMat = new Material(shader) { color = new Color(0.16f, 0.17f, 0.19f) };
            groundMat.SetFloat("_Smoothness", 0.1f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            var palette = new[]
            {
                new Color(0.85f, 0.35f, 0.30f), new Color(0.90f, 0.62f, 0.25f), new Color(0.88f, 0.82f, 0.35f),
                new Color(0.45f, 0.75f, 0.40f), new Color(0.30f, 0.70f, 0.75f), new Color(0.35f, 0.50f, 0.85f),
                new Color(0.60f, 0.45f, 0.85f), new Color(0.85f, 0.45f, 0.70f),
            };
            var mats = new Material[palette.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                mats[m] = new Material(shader) { color = palette[m] };
                mats[m].SetFloat("_Smoothness", 0.15f);
                mats[m].SetFloat("_Metallic", 0f);
            }

            for (int j = 0; j < Radial; j++)
            {
                float a = j * (Mathf.PI * 2f / Radial);
                _cos[j] = Mathf.Cos(a);
                _sin[j] = Mathf.Sin(a);
            }

            // Triangle winding checked against Unity's convention: outward normal = Cross(b-a, c-a) with tris (a,b,c),(b,d,c).
            var indices = new int[(Rings - 1) * Radial * 6];
            int t = 0;
            for (int i = 0; i < Rings - 1; i++)
                for (int j = 0; j < Radial; j++)
                {
                    int a = i * Radial + j, b = i * Radial + (j + 1) % Radial;
                    int c = (i + 1) * Radial + j, d = (i + 1) * Radial + (j + 1) % Radial;
                    indices[t++] = a; indices[t++] = b; indices[t++] = c;
                    indices[t++] = b; indices[t++] = d; indices[t++] = c;
                }

            _meshes = new Mesh[CableCount];
            _verts = new Vector3[CableCount][];
            _norms = new Vector3[CableCount][];
            _phase = new float[CableCount];
            _ox = new float[CableCount];
            _oz = new float[CableCount];
            var bounds = new Bounds(new Vector3(boardX * 0.5f, 0.5f, boardZ * 0.5f), new Vector3(boardX + 2f, 2f, boardZ + 2f));

            for (int i = 0; i < CableCount; i++)
            {
                int tx = i % TilesX, tz = i / TilesX;
                _ox[i] = tx * Tile + (Tile - LoopSize) * 0.5f;
                _oz[i] = tz * Tile + (Tile - LoopSize) * 0.5f;
                _phase[i] = i * 1.3f;
                _verts[i] = new Vector3[VertCount];
                _norms[i] = new Vector3[VertCount];

                var mesh = new Mesh { name = "Cable" + i };
                mesh.MarkDynamic();
                BuildCable(i);
                mesh.SetVertices(_verts[i], 0, VertCount);
                mesh.SetNormals(_norms[i], 0, VertCount);
                mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
                mesh.bounds = bounds;
                _meshes[i] = mesh;

                var go = new GameObject("Cable" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats[i % mats.Length];
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
        }

        void BuildOverlay()
        {
            var cgo = new GameObject("PerfOverlay");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(cgo.transform, false);
            bgGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);
            var bg = bgGo.GetComponent<RectTransform>();
            bg.anchorMin = bg.anchorMax = bg.pivot = new Vector2(0f, 1f);
            bg.anchoredPosition = new Vector2(10f, -60f);
            bg.sizeDelta = new Vector2(1060f, 360f);

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            tgo.transform.SetParent(bgGo.transform, false);
            _text = tgo.GetComponent<Text>();
            _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.fontSize = 24;
            _text.color = Color.white;
            _text.alignment = TextAnchor.UpperLeft;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.raycastTarget = false;
            var tr = _text.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(12f, 8f); tr.offsetMax = new Vector2(-12f, -8f);
            _text.text = "PerfSpike warming up...";
        }

        void FitCamera()
        {
            _lastW = Screen.width; _lastH = Screen.height;
            float aspect = (float)_lastW / Mathf.Max(1, _lastH);
            float halfH = TilesZ * Tile * 0.5f + 0.5f, halfW = TilesX * Tile * 0.5f + 0.5f;
            _cam.orthographicSize = Mathf.Max(halfH, halfW / aspect);
        }

        // Point on cable i's square loop at arc length s (0 <= s < Perimeter), counter-clockwise on the XZ plane.
        static void PointOnLoop(float s, float ox, float oz, out float x, out float z)
        {
            if (s < LoopSize) { x = ox + s; z = oz; }
            else if (s < 2f * LoopSize) { x = ox + LoopSize; z = oz + (s - LoopSize); }
            else if (s < 3f * LoopSize) { x = ox + LoopSize - (s - 2f * LoopSize); z = oz + LoopSize; }
            else { x = ox; z = oz + LoopSize - (s - 3f * LoopSize); }
        }

        // Follow-the-leader: ring k sits k * RingStep behind the head along the loop. Writes _verts/_norms[i]; no allocation.
        void BuildCable(int i)
        {
            float s0 = (_head + _phase[i]) % Perimeter;
            for (int k = 0; k < Rings; k++)
            {
                float s = s0 - k * RingStep;
                if (s < 0f) s += Perimeter;
                PointOnLoop(s, _ox[i], _oz[i], out _px[k], out _pz[k]);
            }

            var v = _verts[i];
            var n = _norms[i];
            for (int k = 0; k < Rings; k++)
            {
                int p = k > 0 ? k - 1 : 0, q = k < Rings - 1 ? k + 1 : Rings - 1;
                float tx = _px[q] - _px[p], tz = _pz[q] - _pz[p];
                float inv = 1f / Mathf.Sqrt(tx * tx + tz * tz);
                tx *= inv; tz *= inv;
                // side = up x t = (tz, 0, -tx); ring direction = cos * side + sin * up
                int baseIdx = k * Radial;
                for (int j = 0; j < Radial; j++)
                {
                    float c = _cos[j], sn = _sin[j];
                    float dx = c * tz, dy = sn, dz = -c * tx;
                    v[baseIdx + j] = new Vector3(_px[k] + Radius * dx, Radius + Radius * dy, _pz[k] + Radius * dz);
                    n[baseIdx + j] = new Vector3(dx, dy, dz);
                }
            }
        }

        void Update()
        {
            long a0 = GC.GetAllocatedBytesForCurrentThread();
            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;

            if (Screen.width != _lastW || Screen.height != _lastH) FitCamera();

            _head += Speed * dt;
            for (int i = 0; i < CableCount; i++)
            {
                BuildCable(i);
                _meshes[i].SetVertices(_verts[i], 0, VertCount, UpdateFlags);
                _meshes[i].SetNormals(_norms[i], 0, VertCount, UpdateFlags);
            }

            long a1 = GC.GetAllocatedBytesForCurrentThread();

            FrameTimingManager.CaptureFrameTimings();
            float cpu = 0f, gpu = 0f;
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0)
            {
                cpu = (float)_timings[0].cpuFrameTime;
                gpu = (float)_timings[0].gpuFrameTime;
            }

            bool reported = false;
            if (_elapsed > WarmupSeconds)
            {
                _measured += dt;
                float ms = dt * 1000f;
                _win.Add(ms); _all.Add(ms);
                if (cpu > 0f) { _winCpu.Add(cpu); _allCpu.Add(cpu); }
                if (gpu > 0f) { _winGpu.Add(gpu); _allGpu.Add(gpu); }

                if (_skipAlloc > 0) _skipAlloc--;
                else
                {
                    long bytes = (a0 - _lastEnd) + (a1 - a0);
                    _allocWin.Add(bytes); _allocAll.Add(bytes);
                }

                if (_measured >= _nextOverlay)
                {
                    _nextOverlay += OverlaySeconds;
                    reported = true;
                    bool windowDone = _measured >= _nextWindow;
                    UpdateOverlay(windowDone);
                    if (windowDone)
                    {
                        _nextWindow += WindowSeconds;
                        _win.Clear(); _winCpu.Clear(); _winGpu.Clear();
                        _allocWin = default;
                    }
                }
            }

            if (reported) { _skipAlloc = 2; _lastEnd = GC.GetAllocatedBytesForCurrentThread(); }
            else _lastEnd = a1;
        }

        void Describe(StringBuilder sb, string tag, Series f, Series cpu, Series gpu, AllocStat alloc)
        {
            sb.Append(tag).Append(" n=").Append(f.N)
              .Append("  p50=").Append(f.Percentile(0.50f, _scratch).ToString("F1"))
              .Append(" p95=").Append(f.Percentile(0.95f, _scratch).ToString("F1"))
              .Append(" max=").Append(f.Max().ToString("F1")).Append(" ms");
            sb.Append("\n    cpu p95=").Append(cpu.Percentile(0.95f, _scratch).ToString("F1"))
              .Append(" gpu p95=").Append(gpu.Percentile(0.95f, _scratch).ToString("F1"));
            sb.Append("\n    alloc/frame max=").Append(alloc.Max).Append(" B avg=").Append(alloc.Avg.ToString("F1"))
              .Append(" B over ").Append(alloc.Frames).Append(" frames");
        }

        void UpdateOverlay(bool writeLog)
        {
            _sb.Clear();
            _sb.Append(SystemInfo.deviceModel).Append(" | ").Append(SystemInfo.operatingSystem).Append('\n');
            _sb.Append("t=").Append(_measured.ToString("F0")).Append("s (after ").Append(WarmupSeconds.ToString("F0")).Append("s warm-up)\n");
            Describe(_sb, "WIN", _win, _winCpu, _winGpu, _allocWin);
            _sb.Append('\n');
            Describe(_sb, "ALL", _all, _allCpu, _allGpu, _allocAll);
            _text.text = _sb.ToString();

            if (writeLog)
            {
                _sb.Clear();
                _sb.Append("[t=").Append(_measured.ToString("F0")).Append("s]\n");
                Describe(_sb, "  WIN", _win, _winCpu, _winGpu, _allocWin);
                _sb.Append('\n');
                Describe(_sb, "  ALL", _all, _allCpu, _allGpu, _allocAll);
                _sb.Append('\n');
                string line = _sb.ToString();
                File.AppendAllText(_logPath, line);
                Debug.Log(line);
            }
        }
    }
}
