# M2 report (provisional)

Build: `Builds/Arrows-M2.apk` (ARM64, IL2CPP, Development, not committed). Tested on the `ArrowsPerf` emulator only.
**Emulator frame times are INVALID** (software GLES 3.0 renderer, p50 ~50 ms, one ~1-6 s first-frame shader hitch). Nothing below says anything about phone speed.

## What was built
- **Core (pure C#, tested):** nearest-cable picking, bump physics (approach, contact, compress, ripple along the cable, blocker shudder), `GameSession` (taps commit instantly, repeat tap on a bumping cable ignored, 3 hearts, 3 hints, win/fail phases, 400 ms pause + 180 ms slide-out), autoplay planner, cable colouring from the 6-colour palette.
- **Game layer:** `IBoardView` with a debug view and the 3D view, `GameController`, HUD built from code (JetBrains Mono Bold, OFL; tracked caps; buttons sink 2 px; dark only), "CLEARED" card, progress bar, heart cracks in 2 frames, telemetry JSON-lines to persistentDataPath, Android haptics, settings (sound / haptics / reduced motion), PLACEHOLDER synthesized audio through `AudioDirector`, two levels (Level 4 with 11 cables, Dog with 35) and a dev switch button.
- **3D view (provisional):** procedural tube mesh with caps and a metal tip, only moving cables rebuilt per frame, hand-written URP shaders (cable, matte board/bezel/screws/mirrors, hand-drawn shadow ribbon), MotionTuning wired in, clearance rule wired, dev slider panel saving `tuning.json`, perf overlay always on in Development builds.
- **Tests:** `Tools/run-tests.ps1` -> **128 passed / 129 total, 0 failed, 1 skipped** (`[Ignore("ramp fix baaki")]`, from before this task).

## Verified on the emulator (autoplay flag `-e autoplay shots`)
- Both levels play to the win flow: free cables in analysed order, one deliberate blocked tap (heart lost), win, CLEARED card. Telemetry: Level 4 won, 12 moves, 1 mistake; Dog won, 36 moves, 1 mistake.
- **GC: 0 B/frame** on steady frames (max 0, avg 0.0 over 1330 frames) and 0 on event frames. Overlay and `ARROWS_PERF` lines are in `Docs/img/m2-logcat-unity.txt`.
- logcat: no Exception and no Unity-side Error. Three "Hidden/... shader is not supported on this GPU" lines for URP internal shaders (CoreCopy, StencilDitherMaskSeed, HDRDebugView) come from the emulator's GLES 3.0 only; the game's own shaders render (no pink/missing materials). Other `E` lines in the system log are the emulator's audio HAL and system apps.
- In the 8 final shots no cable passes through another body (checked by eye, not by an automated test).

## Screenshots (final, 1080x2400, emulator)
| | idle | mid-slide | blocked recoil | win |
|---|---|---|---|---|
| Level 4 | `Docs/img/m2-level4-idle.png` | `m2-level4-mid-slide.png` | `m2-level4-blocked.png` | `m2-level4-win.png` |
| Dog | `Docs/img/m2-dog-idle.png` | `m2-dog-mid-slide.png` | `m2-dog-blocked.png` | `m2-dog-win.png` |

Final: ![Level 4](img/m2-level4-idle.png) ![Dog](img/m2-dog-idle.png)

## Look acceptance (reference: `Docs/img/references`)
Result: **(a)-(e) all PASS after 3 rounds.** Differences that remain are listed under round 3; none breaks (a)-(e).

**Round 1** (`img/round1/`): what differed from the reference
1. Background was near-black (6,7,9) instead of #15181c on the device, and the Dog screen showed a stale, much larger Level 4 bezel behind the small Dog board: the camera clear never reached the screen on the emulator. (Editor renders were correct, so this only showed on the device.) -> fails (d).
2. Hearts pill overlapped the subtitle and "SHAPE · 35 CABLES LEFT" ran under the SET button; "SWITCH · DOG" overflowed its button (tracking used full-width spaces).
3. Exit slots were large dark squares, more prominent than anything in the reference.
4. Tips read slightly too bright/large and the shadow under cables was fine; cable colours were already only the palette ones (a), heads/tips visible (b), lengths and bends varied (c).
5. Bezel lip and slots visible (e).
Fix: backdrop slab, small-size-space tracking, shorter subtitle (`<n> LEFT`), narrower and quieter slots, dimmer and blunter tips.

**Round 2** (`img/round2/`): backdrop fixed the stale frame and background (#15181c). Remaining: (1) "SWITCH · LEVEL 4" still touches its button edges; (2) the progress bar sits on the bottom bezel of Level 4; (3) tips are still plain grey cones, bigger than the reference's small pentagonal heads; (4) slots still a little more visible than the reference; (5) the Dog bezel is thinner than the reference's rounded plate. Fix: label "GO · <level>", bar moved down.

**Round 3** (final, `img/m2-*.png`): (a) pass: only teal / ochre / cream / slate-blue / terracotta (Dog: ochre / cream / terracotta); (b) pass: every head has a grey metal tip, direction clear; (c) pass: lengths and bends differ; (d) pass: flat #15181c background, no band, no shadow dots; (e) pass: bezel bevel, 4 screws, exit slots with a lit edge. Still different from the reference (not failures): tips are larger and plainer than the reference heads; Level 4 is a 6x7 board so its bezel and slots look heavy compared with the reference's 24-wide boards; the Dog uses 3 colours where the reference uses a tonal ramp of one hue (ramp colours are still pending); the reference uses icons on the buttons, we use text.

## PLACEHOLDER / provisional
- All audio clips are synthesized placeholders (`PlaceholderSynth`), wired through `AudioDirector`.
- `MotionTuning` values and the bump physics constants are guesses; tune on the phone with the slider panel.
- Shape-level colour ramp, final tip geometry and slot styling, button icons.
- 3D view is provisional; the clearance schedule still has a hard stop (the ignored ramp test).
- Dev-only: switch button, view toggle, tuning panel, perf overlay.

## Phone par ye dekhna hai
1. Real frame times with the perf overlay: p95 <= 16.7 ms on Dog (35 cables) and on a 40-cable level; CPU p95 / GPU p95 values; any first-frame hitch.
2. Whether the background is #15181c (no black band, no stale frame between levels) on a real GPU.
3. Tap feel: instant slide, blocked recoil and ripple (not a sine wobble), heart crack, no shake/flash.
4. Haptics (click / tick / heavy click on API 29+) and audio feel; both toggles in settings.
5. Tips and slots on a real screen: size, brightness, whether direction reads at a glance on the Dog.
6. Letter-spacing and font size of the HUD on a real phone (SET, GO, HINT labels fit).
7. Reduced-motion setting, hint highlight, CLEARED card and slide-out timing.
