# Verify report: test run + captures on `look-fix`

Scope: run, measure and report only. No game logic, shader, level data, tuning value or test was changed. The only code edit is one trivial compile fix (section 2).

- Branch: `look-fix` (origin head `77a235b` + local compile-fix commit `a898c24`)
- Unity: 6000.3.30f1 (batch runs on mirror `D:\ArrowBatch`, because the editor is open on the project)
- Device for Step 4: Android emulator `emulator-5554`, `sdk_gphone64_x86_64`, Android 15, 1080x2400, software GPU, `userdebug` (adb root used to inject touches). **Not a phone.**
- APK: `D:\ArrowBatch\Builds\Arrows-M2.apk` (49,269,050 bytes), built from `look-fix` ("Build Finished, Result: Success."), package `com.aditya3815.arrows`, development build.
- Phone perf gate: NOT RUN (explicitly out of scope for this task). No perf number here is a decision.

## 1. Sync (Step 0)

`git fetch origin` succeeded on a retry (97ae310..77a235b); `look-fix` is at origin head `77a235b`. First attempt hung (combined command) and was abandoned.

## 2. EditMode tests (Step 1)

| Run | Result |
|---|---|
| 1 (as pulled, `77a235b`) | `No result file (Unity exit 1)`. Compile error: `AutoplayColorsTests.cs(77,26): error CS0136` (loop variable `n` clashes with an outer local `n`) |
| 2 (after the compile fix) | `EditMode: 237 passed / 237 total (0 failed, 0 skipped, 0 inconclusive) in 61s, Unity exit 0` |

Failed tests after the fix: **none**.

Compile fix (the only change, own commit, **local until this report is pushed**):
- `a898c24 fix(compile): AutoplayColorsTests loop variable n clashed with outer local n (CS0136)`
- `Assets/Arrows/Tests/EditMode/AutoplayColorsTests.cs` line 77: `foreach (var n in counts) { min = Math.Min(min, n); ... }` became `foreach (var count in counts) { min = Math.Min(min, count); ... }`. No assertion touched.

Tests the prompt listed as likely failures (ShapeGeneratorTests, LevelLoaderTests pack/header/head-size, AutoplayColorsTests, NoCableThroughBodyTests, ClearanceTests, SessionTests, ZoomPanTests, MotionTuningTests, BumpMotionTests, Palette): all passed in run 2.

### Earlier findings, carried over verbatim (measured on my own, now superseded, pack on `cc-backup`)

(a) Solve order: `EditMode: 233 passed / 236 total (3 failed ...)`, failures were `ShapeGeneratorTests.The_real_engine_agrees_the_level_is_solvable_in_reverse_placement_order` ("cable 9 should be free when its turn comes", "cable 11 ...", "cable 8 ..."). The claim "solvable in reverse placement order" was wrong: with reverse construction **placement order is the valid solve order**. Fixed in `ShapeLevelExport.SolveOrder` (also on `look-fix`). Result: **233/236 -> 236/236 after the SolveOrder fix**.

(b) Compare-tool head ratios I called FAIL (thresholds in `Tools/compare/compare.py`: head width / cable d 1.00-1.30, head length / cable d 1.15-1.60). Measured on the `look-fix` captures in section 4:

| Capture | head width / d | head length / d |
|---|---|---|
| Heart | 0.74 (FAIL) | 1.0 (FAIL) |
| Dog | 0.92 (FAIL) | 1.06 (FAIL) |
| pack4 (LEVEL 5) | 1.04 (PASS) | 1.08 (FAIL) |
| pack12 (LEVEL 13) | 0.96 (FAIL) | 1.32 (PASS) |
| pack25 (LEVEL 26) | 0.86 (FAIL) | 1.0 (FAIL) |
| Showcase | 1.04 (PASS) | 1.44 (PASS) |
| pack1 (LEVEL 2) | 1.12 (PASS) | 1.16 (PASS) |

(c) NoCableThroughBody at Level 28 on **my** pack (run on `cc-backup`, not `look-fix`):
```
Level 28 (seed 1): cable 19 passes through cable 21 at t=3575 ms: head tip of 21 into body of 19 0.220 < 0.229. A: (5.00,3.69)(5.00,4.69)(5.00,5.69)(5.00,6.69)(5.00,7.26) | B: (5.00,1.90)(5.00,2.90)(5.00,3.47)
Level 28 (seed 2): cable 19 passes through cable 21 at t=3809 ms: head tip of 21 into body of 19 0.222 < 0.229. (same A/B)
```
Limit is 0.229 (2R * 0.95); measured 0.220 / 0.222. Two hypotheses, **not tested**: (1) the test models the head tip as a straight extension of `HeadLength`, which may be inaccurate at mirror corners; (2) the release rule (`ClearanceSchedule.HeadMargin = HeadLength + Radius`) leaves too little margin at a corner. Re-checked on Claude's pack on `look-fix`: the Level 28 test passes (run 2).

## 3. Determinism (Step 2)

`gen-pack.js` and `gen-hero-levels.js` were run twice; no tracked file changed (`levels.json` hash identical, `duplicate levels: 0`). Result: deterministic.

## 4. Captures (Step 3)

Captured with `Tools/capture.ps1 -Res 780x1688` on `look-fix`. Files in `Docs/img/verify/`. Level numbers are playlist positions (Showcase=1, pack N = N+1, Dog=32, Heart=33). Descriptions only, no verdict.

| File | Shown as | Observation |
|---|---|---|
| `showcase.png` | LEVEL 1, 11 cables | 7x7 board, 5 colours, heads clearly visible, hearts above plate |
| `heart.png` | LEVEL 33 "HEART", 21 cables | 13x11 grid, one coral colour, heart outline readable, many bends, heads smaller than in the mockup |
| `dog.png` | LEVEL 32 "DOG", 32 cables | 20x15 grid, two ochre tones, dog silhouette in the right two thirds, empty dot grid on the left, looser layout than the mockup, heads smaller than in the mockup |
| `pack1.png` | LEVEL 2, 8 cables | long straight and L cables on a 5-colour board |
| `pack4.png` | LEVEL 5, 11 cables | mix of L/U/straight cables |
| `pack12.png` | LEVEL 13, 14 cables | one short diagonal mirror mark, several parallel horizontal cables |
| `pack25.png` | LEVEL 26, 19 cables | dense board, three diagonal mirror marks, many nested bends |
| `showcase-vs-mockup.png`, `heart-vs-mockup.png`, `dog-vs-mockup.png` | side by side, mockup left, ours right | see head sizes above |

Compare-tool (`compare.py`), other rows: all 12 rows PASS on Showcase and pack1. Heart and Dog 10/12, pack4 11/12, pack12 10/12, pack25 9/12 (the failing rows are the head-ratio rows above plus "top button 1" on pack12 and pack25: measured `[290,112,380,199]` against expected `[40,112,127,199]`; the back button is visibly present at the top left in both PNGs, so this is probably a detection artefact of the tool, not verified).

## 5. Input and feedback on device (Step 4)

Device: Android emulator (see top), real touch events injected: single finger via `adb shell input tap/swipe`, two fingers via raw multitouch events written to `/dev/input/event2` (needs `adb root`). The emulator runs at about 20 fps (p50 50 ms), so timing-sensitive checks are coarse.

| # | Check | Result | Observation |
|---|---|---|---|
| 1a | Dog: two-finger pinch zooms (max ~2.5x) | PASS | fingers 200 px apart spread to 600 px; grid spacing went from ~45 px to ~112 px (about 2.5x), no more |
| 1b | Dog: one-finger drag pans while zoomed | PASS | swipe (800,700)->(450,1000) moved the view by about the same distance; no heart lost, no cable tapped |
| 1c | Dog: quick two-finger tap resets | PASS (with a caveat) | resets to the fitted view when the two-finger contact lasts about 0.2 s. Two earlier attempts that lasted 0.36 s and 0.4 s (adb script overhead) did NOT reset, consistent with the 0.25 s limit in `GameController` |
| 1d | Showcase must NOT zoom | PASS for zoom, see note | pinch left the board unchanged (no zoom). Side effect: the pinch and the two-finger tap each registered as a **blocked tap on cable 5** (hearts 3 -> 2 -> 1). A two-finger gesture on a non-zoomable board therefore costs a heart |
| 2 | Tap while zoomed + panned hits the cable under the finger | PASS | tap at (540,1993) on the lone cable removed exactly that cable (32 -> 31 cables left, no heart lost) |
| 3 | Blocked tap on Dog: head push-back and blocker shudder | NOT CONFIRMED | telemetry: `mistake arrow 17 gap 0`, heart lost. Burst screenshots (one every ~0.35 s, the emulator's limit) show a change confined to the tapped cable's head region (743-822 x 1119-1193) in the first frame after the tap, nothing after. A gap-0 bump lasts about 120 ms plus shudder, shorter than the capture cadence, so push-back vs shudder could not be told apart. Needs a by-hand check or a screen recording on a phone |
| 4 | Hint: static ochre ring ~0.8 s, no brightness pulse | PASS | ring around the hinted cable present in two frames 0.25 s apart with pixel-identical colour (mean RGB 172.4/143.4/74.3 in both), gone by the frame 0.55 s later; hint counter 3 -> 2 |
| 5 | Blocked taps to 0 hearts: hearts drop one by one, fail card | PASS | telemetry `hearts_left` 2, 1, 0; one heart empties per tap; then `fail_reason hearts`, `level_end failed`; card "OUT OF HEARTS / DOG / AGAIN" over a dimmed board |

## 6. Other things seen (reported, not investigated)

- Logcat at boot, verbatim: `ERROR: Shader Hidden/CoreSRP/CoreCopy shader is not supported on this GPU (none of subshaders/fallbacks are suitable)`, same for `Hidden/Universal Render Pipeline/StencilDitherMaskSeed` and `Hidden/Universal/HDRDebugView`. Emulator software GPU; not checked on a phone. Game shaders rendered normally.
- In-app Development Console shows `Unhandled pen event action: 5` / `6` for every second-finger down/up. Zoom/pan still work. Cause not checked (could be the emulator touch device being reported as a pen).
- While zoomed, a thin horizontal dark line sits at a fixed screen y (~1720) across the board. After resetting zoom it turns out to be the soft shadow strip under the board, and a small ochre blob stays at its left end after the tapped cable left the board (still there several seconds later, in the fail-card screenshot too).
- Untracked `.meta` files left in the worktree, not committed (Unity generated them; CLAUDE.md says never hand-edit metas): `Assets/Arrows/Core/ShapeLevelExport.cs.meta`, `ShapeLevelGenerator.cs.meta`, `ZoomPan.cs.meta`, `Assets/Arrows/Game/Editor/MaskFromTexture.cs.meta`, `Assets/Arrows/Tests/EditMode/ShapeGeneratorTests.cs.meta`, `ZoomPanTests.cs.meta`. These sources are tracked without their metas on `look-fix`.
- Scratch capture folders `Docs/img/capture*` are untracked and not committed.
- Debug probes (ClearanceSchedule/NoCableThroughBodyTests) exist only on `cc-backup` (never pushed); none are on `look-fix`.

## 7. Not run

- Phone perf gate and any real-phone check (emulator only).
- Hand-held (real finger) gesture feel; all touches were injected.
