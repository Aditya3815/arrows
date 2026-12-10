# Blocker: x86-64 Android build is not available in Unity 6000.3.30f1

Date: 2026-12-10. Task: Kaam B step 3 (`Arrows > Perf Spike > Build Emulator APK`, IL2CPP + x86-64).

## What happens
`PerfSpikeBuild.BuildEmulatorApk()` sets `PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64` and calls
`BuildPipeline.BuildPlayer`. The build fails before any compilation with:

```
UnityException: x86-64 (Magic Leap) support is now limited.
Target Architecture x86-64 (Magic Leap) is deprecated and will be fully removed in a future version of Unity.
Support for Magic Leap is now limited. x86-64 (Magic Leap) will be unset in player settings.
```

In this Unity version the only x86-64 Android target is the deprecated "x86-64 (Magic Leap)" one; Unity unsets it and aborts the build.
So a native x86-64 APK for the emulator cannot be produced with this editor (this is blocker (b)). Log: `D:\ArrowBatch\Logs\build-x86_64.log`.

## What was done instead (not a substitute for the perf gate)
The ARM64 APK (the same one meant for the phone) is installed on the x86_64 emulator, which runs ARM64 apps through the
image's binary translation. If that works, `Docs/perf-spike-emulator.md` reports whether the render is correct and the
GC bytes per frame. Frame times from it mean nothing. If the translation does not work, that file says so.

## What you can do (pick one)
1. **Phone (the real gate):** sideload `Builds/PerfSpike.apk` (ARM64) and read `perf.txt` as in the plan. Nothing else replaces this.
2. **Quick render + GC check without a phone:** open the project in the Unity editor, press Play on `SampleScene`. The spike boots
   by itself, shows the overlay and writes `perf.txt` to `Application.persistentDataPath`
   (`%USERPROFILE%\AppData\LocalLow\DefaultCompany\My project\perf.txt`). Editor frame times and GC are not the player's, but
   a pink/missing material or a broken mesh shows up here.
3. **Native x86-64 Android:** needs a Unity version that still ships a plain x86-64 Android target (for example an older LTS such as
   2022.3 or Unity 6.0). That means a second project/editor install; not worth it for a throwaway spike.
