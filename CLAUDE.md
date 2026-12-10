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
- EditMode tests (Unity editor must be closed on this project; the project lock blocks batch mode). Run from the project root:
  `timeout 900 "E:/Unity/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/editmode.log`
  Confirmed in Task 0 (flags as written were correct; no `-quit` needed, Unity exits by itself; exit code 0 = all passed). First run on a fresh `Library/` takes several minutes (full import); later runs are fast. Read the result from the `<test-run ... total= passed= failed=` line of `Logs/editmode.xml`.
  Always wrap in `timeout` (15 min). If compile/import hangs, stop and show the tail of `Logs/editmode.log`; do not retry blindly.
  Expected harmless warning until Task 2 adds scripts: "Assembly for Assembly Definition File 'Assets/Arrows/Core/Arrows.Core.asmdef' will not be compiled, because it has no scripts".
- Done means: tests green, `git status` clean except intended files, one small commit per task.

## Layout
`Assets/Arrows/Core` (pure C#) · `Assets/Arrows/Game` (MonoBehaviours, shaders) · `Assets/Arrows/Tests/EditMode` · `Assets/Arrows/Tests/Fixtures` · `Assets/Arrows/Data` · `Assets/Arrows/Spikes` (throwaway, delete after the gate).
