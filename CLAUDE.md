# CLAUDE.md — Arrows (Unity 6000.3.30f1)

Mobile puzzle game: tap a cable whose path ahead is clear and it slides out; a blocked tap costs a heart. Mirrors bend the path.
Design: the "Arrows — Unity Production Design (Matte Cables)" doc (exported copy, if present, is `Docs/DESIGN.md`).
Plan: `Docs/IMPLEMENTATION_PLAN.md`. Execute it task by task, in order.

## Hard rules
- Edit only `.cs` and `.hlsl` files (plus `.asmdef`, `.json`, `.md`). Never hand-edit `.meta`, `.unity`, `.prefab`, `.asset`, `Library/`, `Temp/`, `Logs/`. Create objects from C# at runtime (`[RuntimeInitializeOnLoadMethod]`), not in scene YAML.
- `Arrows.Core` is pure C#: no `UnityEngine` (its asmdef has "No Engine References"). Game logic lives there. Views never change game state; they only react to the events `Engine.Tap` returns.
- Logic commits on tap, instantly. Animation is visual only.
- The JS reference (`Docs/reference-js/engine.js`) and `fixtures.json` are the oracle. If C# and fixtures disagree, C# is wrong.
- Look is locked: matte hardware (see design doc, Look spec). No glow, neon, gradients, confetti, bounce easing, scale-pop on buttons.
- Android: IL2CPP, ARM64 only, target API 36. Use the SDK/NDK/JDK that Unity Hub installed; never point Unity at Android Studio's SDK.

## Commands
- EditMode tests: always use the script, never call Unity by hand:
  `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/run-tests.ps1`  (options: `-TimeoutSeconds 900` default, `-MirrorPath D:\ArrowBatch`, `-ForceMirror`)
  - Editor NOT open on this project: Unity batch mode runs directly on the project.
  - Editor open (or `Temp/UnityLockfile` held): the project lock would abort batch mode, so the script mirrors Assets/Packages/ProjectSettings to `D:\ArrowBatch` (own Library, kept between runs; the first run there is slow), runs Unity there, and copies back only NEW `.meta` files. The open editor is never touched.
  - Always bounded by the timeout (kills Unity, shows the log tail, exit 2); never retry in a loop. Prints `EditMode: N passed / M total`; exit 0 only if all passed (1 failures or compile errors, 2 timeout, 3 Unity not found).
  - Raw command it runs (for reference, flags confirmed in Task 0): `Unity.exe -batchmode -nographics -projectPath <dir> -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/editmode.log`. Results: `<dir>/Logs/editmode.xml`, log: `<dir>/Logs/editmode.log`.
  - Harmless warning while Core has no scripts is gone; any `error CS` line in the log is a real compile error.
- Done means: tests green, `git status` clean except intended files, one small commit per task.

## Layout
`Assets/Arrows/Core` (pure C#) · `Assets/Arrows/Game` (MonoBehaviours, shaders) · `Assets/Arrows/Tests/EditMode` · `Assets/Arrows/Tests/Fixtures` · `Assets/Arrows/Data` · `Assets/Arrows/Spikes` (throwaway, delete after the gate) · `Tools/` (scripts: `run-tests.ps1`, `gen-motion-fixtures.js`).
