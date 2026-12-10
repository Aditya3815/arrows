using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Arrows.Game
{
    /// <summary>
    /// Development-build overlay (reuses the perf spike's measuring): frame time p50/p95/max, CPU/GPU p95 from FrameTimingManager, and managed
    /// bytes allocated per frame. Frames in which something happened (tap, HUD text, overlay refresh) and the frame after are reported separately
    /// from steady-state frames, so "0 B per frame" means the render path itself allocates nothing.
    /// </summary>
    public sealed class PerfOverlay
    {
        const int Max = 16384;
        sealed class Series
        {
            public readonly float[] V = new float[Max]; public int N;
            public void Add(float x) { if (N < V.Length) V[N++] = x; }
            public float Pct(float p, float[] scratch)
            {
                if (N == 0) return 0f;
                Array.Copy(V, scratch, N); Array.Sort(scratch, 0, N);
                return scratch[Mathf.Clamp(Mathf.CeilToInt(p * N) - 1, 0, N - 1)];
            }
            public float Peak() { float m = 0; for (int i = 0; i < N; i++) if (V[i] > m) m = V[i]; return m; }
        }
        struct Alloc { public long Max, Sum; public int Frames; public void Add(long b) { if (b > Max) Max = b; Sum += b; Frames++; } public float Avg => Frames == 0 ? 0f : (float)Sum / Frames; }

        readonly Series _ft = new Series(), _cpu = new Series(), _gpu = new Series();
        readonly float[] _scratch = new float[Max];
        readonly FrameTiming[] _timings = new FrameTiming[1];
        Alloc _steady, _event;
        readonly StringBuilder _sb = new StringBuilder(400);
        readonly Text _text;
        readonly string _logPath;
        float _elapsed, _nextShow = 1f, _nextLog = 10f;
        long _lastEnd, _a0;
        int _skip;
        bool _eventThisFrame;
        public string Extra = "";
        /// <summary>Whether the text is drawn. Measuring and logging go on either way, so a hidden overlay still produces ARROWS_PERF lines.</summary>
        public bool Visible { get => _text.gameObject.activeSelf; set => _text.gameObject.SetActive(value); }

        public PerfOverlay(Transform canvas)
        {
            UiKit.Init();
            _text = UiKit.Label(canvas, "Perf", 20, 1330, 740, 160, 18, UiKit.Hex("#9aa3ad"), TextAnchor.UpperLeft, "perf...");
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _logPath = Path.Combine(Application.persistentDataPath, "perf.txt");
            try { File.WriteAllText(_logPath, "ARROWS M2 | " + SystemInfo.deviceModel + " | " + SystemInfo.graphicsDeviceType + " | dev build " + Debug.isDebugBuild + "\n"); } catch { }
            _lastEnd = GC.GetAllocatedBytesForCurrentThread();
        }

        /// <summary>Something that legitimately allocates happened this frame (tap, text change): count it apart from steady frames.</summary>
        public void MarkEvent() { _eventThisFrame = true; }

        public void BeginFrame() { _a0 = GC.GetAllocatedBytesForCurrentThread(); _elapsed += Time.unscaledDeltaTime; }

        public void EndFrame()
        {
            long a1 = GC.GetAllocatedBytesForCurrentThread();
            FrameTimingManager.CaptureFrameTimings();
            float cpu = 0, gpu = 0;
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0) { cpu = (float)_timings[0].cpuFrameTime; gpu = (float)_timings[0].gpuFrameTime; }

            if (_elapsed > 3f)
            {
                _ft.Add(Time.unscaledDeltaTime * 1000f);
                if (cpu > 0f) _cpu.Add(cpu); if (gpu > 0f) _gpu.Add(gpu);
                long bytes = (_a0 - _lastEnd) + (a1 - _a0);
                if (_eventThisFrame || _skip > 0) _event.Add(bytes); else _steady.Add(bytes);
                if (_skip > 0) _skip--;
                if (_eventThisFrame) _skip = 1;
                if (_elapsed >= _nextShow) { _nextShow += 1f; Refresh(_elapsed >= _nextLog); if (_elapsed >= _nextLog) _nextLog += 10f; _skip = 2; }
            }
            _eventThisFrame = false;
            _lastEnd = GC.GetAllocatedBytesForCurrentThread();
        }

        void Refresh(bool log)
        {
            _sb.Clear();
            _sb.Append("FRAME ms p50 ").Append(_ft.Pct(0.5f, _scratch).ToString("F1")).Append("  p95 ").Append(_ft.Pct(0.95f, _scratch).ToString("F1")).Append("  max ").Append(_ft.Peak().ToString("F1")).Append('\n');
            _sb.Append("CPU p95 ").Append(_cpu.Pct(0.95f, _scratch).ToString("F1")).Append("  GPU p95 ").Append(_gpu.Pct(0.95f, _scratch).ToString("F1")).Append('\n');
            _sb.Append("GC B/frame steady max ").Append(_steady.Max).Append(" avg ").Append(_steady.Avg.ToString("F1")).Append(" (").Append(_steady.Frames).Append(" frames)\n");
            _sb.Append("GC B/frame event avg ").Append(_event.Avg.ToString("F0")).Append(" (").Append(_event.Frames).Append(" frames)\n");
            _sb.Append(Extra);
            _text.text = _sb.ToString();
            if (log)
            {
                string line = "ARROWS_PERF t=" + _elapsed.ToString("F0") + " n=" + _ft.N + " p50=" + _ft.Pct(0.5f, _scratch).ToString("F1") + " p95=" + _ft.Pct(0.95f, _scratch).ToString("F1") + " max=" + _ft.Peak().ToString("F1") +
                              " cpu95=" + _cpu.Pct(0.95f, _scratch).ToString("F1") + " gpu95=" + _gpu.Pct(0.95f, _scratch).ToString("F1") +
                              " gc_steady_max=" + _steady.Max + " gc_steady_avg=" + _steady.Avg.ToString("F1") + " gc_steady_frames=" + _steady.Frames + " gc_event_avg=" + _event.Avg.ToString("F0") + " " + Extra.Replace('\n', ' ');
                Debug.Log(line);
                try { File.AppendAllText(_logPath, line + "\n"); } catch { }
            }
        }
    }
}
