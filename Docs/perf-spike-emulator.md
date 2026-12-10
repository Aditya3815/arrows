EMULATOR run: frame times perf gate ke liye valid NAHI hain. Valid sirf: render sahi hai ya nahi, GC bytes per frame.

# Perf spike on the Android emulator (2026-12-10)

## Result in one paragraph
- **Render: correct.** 40 matte cables of 6 cells on a dark board, shapes and colours as designed, MSAA 4x (URP asset copy) on. No pink or missing material (URP/Lit is in the player thanks to `PerfSpikeBuild`). No red errors in the Development Console after the fixes below.
- **GC bytes per frame: 0 B.** Max 0 B, average 0.0 B, over 647 counted frames (110 s of steady state).
- **Frame times: ignore.** ~117 ms per frame (about 8 fps). The emulator renders in software (see below), so these numbers say nothing about a phone.
- **x86-64 APK: not possible** with this Unity version, see `Docs/blocker.md`. The phone APK (ARM64) was run on the emulator instead.

## What ran
| | |
|---|---|
| APK | `Builds/PerfSpike.apk` (IL2CPP, **ARM64 only**, Development build, 71 MB). Same file to sideload on the phone. |
| Why ARM64 on an x86_64 emulator | Unity 6000.3 has no usable x86-64 Android target (`Docs/blocker.md`). The Android 15 x86_64 image translates `arm64-v8a` apps (`ro.product.cpu.abilist = x86_64,arm64-v8a`), and the app ran. Everything below is therefore through ARM-to-x86 translation. |
| Renderer reported by the device | `Android Emulator OpenGL ES Translator (Google SwiftShader) (OpenGLES3)`: CPU software rendering, because the AVD was started headless (`-no-window -gpu auto`) |
| Run length | `perf.txt` has windows up to t=110 s (3 s warm-up skipped). Raw file: `Docs/perf-spike-emulator-perf.txt` |

## AVD config
Created with `avdmanager`, stored on D: because C: has about 1.6 GB free (`ANDROID_AVD_HOME=D:\AndroidData\avd`, SDK temp and `system-images` folders are junctions to `D:\AndroidData`).

| Setting | Value |
|---|---|
| Name | `ArrowsPerf` |
| System image | `system-images;android-35;google_apis;x86_64` (Android 15, API 35, Google APIs, **no** Play Store) |
| Device | `pixel_6`, 1080x2400, 420 dpi, portrait |
| RAM / cores | 4096 MB / 4 (`hw.ramSize=4096`, `hw.cpu.ncore=4`) |
| Acceleration | WHPX (`emulator -accel-check`: "WHPX(10.0.26300) is installed and usable") |
| Start command | `emulator -avd ArrowsPerf -no-window -no-audio -no-boot-anim -no-snapshot -gpu auto -memory 4096 -cores 4` (boot completed in about 46 s) |

SDK used for the emulator: Android Studio's, `C:\Users\tiadi\AppData\Local\Android\Sdk` (not the Unity-bundled one). `sdkmanager` was run with the JDK from `C:\Program Files\Android\Android Studio1\jbr` (the `Android Studio\jbr` folder is incomplete).

## Build command
Run in batch mode on a mirror copy of the project (the user's editor had the project open, so its lock was left alone; see `Docs/decisions.md`):

```
Unity.exe -batchmode -nographics -projectPath D:\ArrowBatch -buildTarget Android ^
  -executeMethod Arrows.Spikes.PerfSpikeBuild.BuildDevelopmentApk -quit -logFile Logs/build-arm64.log
```
The mirror's manifest had `com.unity.ai.inference` removed for this build only. Reason: its always-included Sentis shaders made the shader compile run out of memory (16 parallel `UnityShaderCompiler` processes, Windows commit 47 of 52.8 GB). The real project's manifest is untouched.

Install and run:
```
adb install -r Builds/PerfSpike.apk
adb shell monkey -p com.UnityTechnologies.com.unity.template.urpblank -c android.intent.category.LAUNCHER 1
adb shell cat /sdcard/Android/data/com.UnityTechnologies.com.unity.template.urpblank/files/perf.txt
adb exec-out screencap -p > shot.png
```
(`adb logcat -s Unity` also shows the same lines.)

## Numbers (software-rendered, translated ARM64: only the last two rows mean anything)
| | n | p50 | p95 | max | cpu p95 | gpu p95 |
|---|---|---|---|---|---|---|
| ALL at t=60 s | 483 | 116.7 ms | 150.0 ms | 1429.6 ms | 145.9 ms | 143.2 ms |
| ALL at t=110 s | 865 | 116.7 ms | 166.7 ms | 1429.6 ms | 169.6 ms | 160.8 ms |

| **GC alloc per frame** (main thread, overlay frames excluded) | max | avg | frames counted |
|---|---|---|---|
| ALL at t=60 s | **0 B** | 0.0 B | 365 |
| ALL at t=110 s | **0 B** | 0.0 B | 647 |

The 1429.6 ms max is a single hitch in the first window (first frames after warm-up, shader work). Frame times are multiples of 16.7 ms because the emulator is vsync-locked.

## Screenshots
- `Docs/img/perf-spike-emulator-final.png`: final build, t=110 s. Overlay readable, no console errors.
- `Docs/img/perf-spike-emulator-run1-before-fixes.png`: first run, kept as evidence of the three problems fixed afterwards.

## Found by this run and fixed in the spike (`PerfSpike.cs`)
1. `GameObject.CreatePrimitive` tried to add a `MeshCollider`, which the player does not have (physics module stripped): red "Can't add component because class 'MeshCollider' doesn't exist!" in the Development Console. Ground quad is now built from code.
2. Overlay text was clipped at the right edge, so p95/GPU/alloc could not be read on screen. Font 34 to 24, one metric group per line.
3. The header printed `QualitySettings.antiAliasing` (0, built-in pipeline) as "MSAA". It now prints the URP asset's value (4x).

## To check on the real phone
- A darker horizontal band across the top rows of the board (about one tile high) is visible in the screenshots. It looks like the edge of the shadow-map coverage; not checked further. See whether it appears on the phone.
- Cable ends are open tubes (no caps); small dark triangles show at the ends. Expected for the spike, caps belong to M2.
- Real frame times, `cpu`/`gpu` p95 and the allocation figure on the phone are the actual gate numbers.
