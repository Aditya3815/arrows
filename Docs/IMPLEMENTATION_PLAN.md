# Arrows Unity Implementation Plan (M0 and M1 detailed, M2 outlined)

> **For agentic workers:** use superpowers:executing-plans (inline) or superpowers:subagent-driven-development if available; otherwise work the tasks in order yourself. Steps use checkbox syntax. Test-first: write the test, watch it fail, then implement.

**Goal:** a Unity 6 project whose pure-C# `Arrows.Core` reproduces the validated JS engine exactly (proved by fixtures), with a phone-measured renderer performance gate passed before any art work.

**Architecture:** `Arrows.Core` (no `UnityEngine`) holds level types, `Engine`, state. `Arrows.Game` holds views. Tests replay `fixtures.json` produced from the JS engine. A throwaway perf spike de-risks the procedural-mesh renderer on a real phone first.

**Tech Stack:** Unity 6000.3.30f1, URP 3D template, C#, NUnit via Unity Test Framework, Newtonsoft Json (package `com.unity.nuget.newtonsoft-json`, add in Package Manager), IL2CPP, Android ARM64, target API 36.

**Spec:** the "Arrows — Unity Production Design (Matte Cables)" doc; behaviour reference `Docs/reference-js/engine.js`; oracle `Assets/Arrows/Tests/Fixtures/fixtures.json`.

## Global Constraints
- `Arrows.Core` asmdef has "No Engine References"; nothing in it may use `UnityEngine`.
- Engine functions never mutate their input state (views hold earlier states).
- Illegal taps (id out of range, already removed, game not `Playing`) throw `IllegalTapException`; they never fail silently.
- Rays loop-detect on (cell, direction), exactly as `rayFrom` in `engine.js`.
- Perf gate (Task 1): p95 frame time <= 16.7 ms and 0 bytes GC allocation per frame in steady state, on a real Android phone, 40 cables of 6 cells moving at once.
- One small commit per task. Only `.cs`, `.hlsl`, `.asmdef`, `.json`, `.md` are hand-edited (see `CLAUDE.md`).

## Review Focus
1. Mirror rays that loop or cross their own body (`status = Loop`, `SelfHit`): the ray function must terminate and report them, not hang.
2. `gap = 0` blocked taps (blocker touches the head) and `gap > 0` both round-trip through events.
3. After hearts reach 0 the state is `Failed`; every further tap throws.
4. `HintArrow` returns `null` when no arrow is free or the game is over, and breaks ties by lowest id.
5. `Tap` returns a new state; the old state is unchanged afterwards.

---

### Task 0: Project skeleton and test harness (M0)

**Files:** Create `Assets/Arrows/Core/Arrows.Core.asmdef`, `Assets/Arrows/Tests/EditMode/Arrows.Core.Tests.asmdef`, `Assets/Arrows/Tests/EditMode/SmokeTests.cs`; copy `CLAUDE.md`, `Docs/`, fixtures and data from the package; add the Newtonsoft package.

**Interfaces:** Produces the assembly names `Arrows.Core` and `Arrows.Core.Tests`.

- [ ] **Step 1:** Create the project in Unity Hub (Universal 3D, 6000.3.30f1), apply the Project Settings listed in the design doc (Force Text, Visible Meta Files, Android IL2CPP/ARM64/API 36), `git init` with the Unity `.gitignore`, copy the package contents in, commit.
- [ ] **Step 2:** Write `SmokeTests.Truth()` asserting `Assert.AreEqual(4, 2 + 2)` in `Arrows.Core.Tests` (references `Arrows.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework`; Editor platform only).
- [ ] **Step 3:** Close the editor and run the batch command from `CLAUDE.md`. Expected: exit code 0 and `Logs/editmode.xml` showing 1 passed. If the flags differ, correct `CLAUDE.md` and rerun.
- [ ] **Step 4:** Commit `feat: project skeleton and test harness`.

### Task 1: Renderer perf spike, throwaway (M0 gate)

**Files:** Create `Assets/Arrows/Spikes/PerfSpike.cs`. Delete the folder after the report.

**Interfaces:** Produces numbers only (p50, p95, max frame ms; GC bytes per frame; phone model and Android version).

- [ ] **Step 1:** In `PerfSpike.cs`, build everything from a `[RuntimeInitializeOnLoadMethod]` method: orthographic camera, one directional light with hard shadows (URP asset: main light shadows on, soft shadows off, MSAA 4x), a ground quad, and 40 cables of 6 cells each. Each cable is a tube mesh (radius 0.18 cell, 8 radial segments, a ring every 0.25 cell along its polyline), built into a reused `Mesh` using preallocated arrays and `SetVertices(array, start, length)`. Every frame all 40 cables advance along a looping path (follow-the-leader) and rebuild their meshes.
- [ ] **Step 2:** Add an on-screen overlay and a log line every 10 s to `Application.persistentDataPath/perf.txt` with p50, p95, max frame ms over the last 10 s and `GC.GetAllocatedBytesForCurrentThread()` delta per frame.
- [ ] **Step 3:** Build a Development APK, run on the phone for 60 s. Expected: report the numbers.
- [ ] **Step 4:** If p95 > 16.7 ms or allocation > 0, do one optimisation pass (reuse arrays, 6 radial segments, rebuild only moving cables), measure again. If p95 is still above 22 ms, stop and report: the design's fallback is a 2D renderer.
- [ ] **Step 5:** Paste the numbers into `Docs/perf-spike.md`, delete `Assets/Arrows/Spikes`, commit `docs: perf spike result`.

### Task 2: Level types and loading (M1)

**Files:** Create `Assets/Arrows/Core/Types.cs`, `Assets/Arrows/Core/LevelLoader.cs`; Test `Assets/Arrows/Tests/EditMode/LevelLoaderTests.cs`.

**Interfaces:**
- Produces: `enum Dir { U, D, L, R }`, `struct Cell { int X, Y }`, `sealed class Arrow { int Id; Cell[] Cells; Dir Dir }` (cells tail to head), `struct Mirror { int X, Y; char T }` (`'/'` or `'\\'`), `sealed class Level { string Name; int W, H, Hearts; Arrow[] Arrows; Mirror[] Mirrors }`, `static class LevelLoader { Level[] LoadPack(string json); Level[] LoadFixtureLevels(string json) }`. `LoadPack` reads `levels.json` / `levels-shape.json` (array of `{ level, seed, metrics, solution }`; extra fields ignored); `LoadFixtureLevels` reads the `levels` array of `fixtures.json`.

- [ ] **Step 1:** Write failing tests: the 30-level pack loads 30 levels; level 0 is named "Level 1" with `W = 5`, `H = 6`, `Hearts = 3`, arrow 0 cells `(0,2),(0,1)` and `Dir.U`; the shape pack loads names `Heart` and `Dog`, and Dog has 35 arrows; the fixture levels count is 32.
- [ ] **Step 2:** Run the batch command. Expected: the new tests FAIL (types missing).
- [ ] **Step 3:** Implement the types and `LevelLoader` with Newtonsoft; `Mirror.T` from a one-character JSON string; `Hearts` defaults to 3 when absent.
- [ ] **Step 4:** Run. Expected: PASS. Commit `feat: core level types and loader`.

### Task 3: Rays and geometry (M1)

**Files:** Create `Assets/Arrows/Core/Engine.Rays.cs` (partial static class `Engine`); Test `Assets/Arrows/Tests/EditMode/RayTests.cs`.

**Interfaces:**
- Consumes: Task 2 types.
- Produces: `enum RayStatus { Exits, Loop }`, `sealed class Geometry { Cell[] Ray; Dir ExitDir; RayStatus Status; bool SelfHit }`, `static Dir Engine.Reflect(Dir d, char t)`, `static Geometry Engine.GeometryOf(Level l, Arrow a)`. Ray cells are the cells entered after the head, mirrors turn the ray (`/`: R to U, U to R, L to D, D to L; `\`: R to D, D to R, L to U, U to L), the ray stops at the board edge (`Exits`) or on a repeated (cell, direction) (`Loop`).

- [ ] **Step 1:** Write failing tests: `Reflect` for all 8 mirror cases above; a hand-made 3x1 level where a head at (0,0) facing R has ray `(1,0),(2,0)`, `Exits`, `ExitDir = R`; a level with a `/` mirror at (2,0) turning an R ray to U and exiting at the top; a loop case built from four mirrors that returns `Loop` without hanging; plus a fixture test: for every case in `fixtures.json`, `GeometryOf` of every arrow equals `initial.geo` (ray cells, exit dir, status, self hit).
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement per the interface notes; self hit is true when any ray cell lies in the arrow's own cells. Reference: `rayFrom` and `geometry` in `Docs/reference-js/engine.js`.
- [ ] **Step 4:** Run. Expected: PASS. Commit `feat: rays and geometry with parity`.

### Task 4: State, free arrows, tap, hint, full parity (M1)

**Files:** Create `Assets/Arrows/Core/State.cs`, `Assets/Arrows/Core/Engine.Play.cs`; Test `Assets/Arrows/Tests/EditMode/ParityTests.cs`.

**Interfaces:**
- Consumes: Tasks 2 and 3.
- Produces:
  - `enum GameStatus { Playing, Won, Failed }`
  - `enum EventKind { Slide, Win, Blocked, Heart, Fail }`
  - `struct GameEvent { EventKind Kind; int Id; int[] Blockers; int Gap; int Hearts; string Reason }`
  - `sealed class State { Level Level; Geometry[] Geo; bool[] Alive; int Hearts; GameStatus Status; string FailReason; int Mistakes; int Moves }`
  - `sealed class TapResult { State State; GameEvent[] Events }`
  - `sealed class IllegalTapException : Exception`
  - `static State Engine.CreateState(Level l)`, `static int[] Engine.BlockersOf(State s, int id)` (ascending), `static bool Engine.IsFree(State s, int id)`, `static int[] Engine.FreeArrows(State s)`, `static TapResult Engine.Tap(State s, int id)`, `static int? Engine.HintArrow(State s)`.
  - Rules: an arrow is free when alive, its ray `Exits`, no `SelfHit`, and no alive other arrow owns a ray cell. A free tap emits `Slide` (plus `Win` when none left). A blocked tap costs one heart, increments `Mistakes`, emits `Blocked` (blockers, `Gap` = index of the first obstacle in the ray) then `Heart`, and `Fail("hearts")` when hearts hit 0. `Moves` increments on every legal tap. The hint: for each alive non-free arrow with exactly one blocker, and that blocker free, add 1 to the blocker's score; the hint is the free arrow with the highest score, ties to the first in ascending id order, `null` when not `Playing` or nothing is free.

- [ ] **Step 1:** Write `ParityTests.Replays_every_fixture_step`: for each case, create the state from the fixture level; compare `initial.free` and `initial.hint`; then per step: if `throws`, expect `IllegalTapException`; otherwise tap and compare events (kind, id, blockers, gap, hearts, reason), `alive` string, hearts, status, failReason, mistakes, moves, `free` and `hint`. Add targeted tests for Review Focus 3 and 5 (old state unchanged after `Tap`).
- [ ] **Step 2:** Run. Expected: FAIL (engine missing).
- [ ] **Step 3:** Implement `State`, `CreateState` (owner map from cell to arrow id), `BlockersOf`, `IsFree`, `FreeArrows`, `Tap` (clone, never mutate), `HintArrow`. Reference: `engine.js` lines for `createState` to `hintArrow`.
- [ ] **Step 4:** Run. Expected: all 96 fixture cases PASS. Commit `feat: engine tap, hint and full fixture parity`.

### Task 5: M1 gate report

- [ ] **Step 1:** Run the full EditMode suite once more; paste the XML summary (total, passed, failed) and the perf numbers from Task 1 into `Docs/m1-report.md`. Commit `docs: M1 report` and tag `m1`.
- [ ] **Step 2:** Send the report back to the planning chat. The detailed M2 plan is written from the real perf numbers, not before.

---

## M2 outline (detailed plan comes after the Task 1 numbers)

Each package has the design doc section as its spec.

1. Production cable mesh with caps, chamfered metal tip, hard shadows; board, bezel lip and screws in hand-written HLSL.
2. Cable motion: acceleration, follow-the-leader, exit under the bezel, blocked recoil wave, blocker shudder; every value in a `MotionTuning` ScriptableObject with a dev-build slider panel.
3. Visual clearance rule (per-cell release times) with an automated rapid double-tap test.
4. Nearest-cable picking in screen space; repeat tap on a bumping blocked cable ignored.
5. Palette asset and an EditMode contrast test (every cable colour >= 3:1 against the board; adjacent ramp steps >= 1.3:1).
6. Audio director (pool of 8, round-robin variations, speed-driven friction loop), Android haptics via `AndroidJavaObject` (`VibrationEffect`).
7. HUD (title, cables left, hearts, hint, progress), two levels: Level 24 style (11 cables) and the Dog (35 cables).
8. Telemetry interface with a local log file; Development APK on two phones; frame-time overlay; screen recording for approval.
