# Verify round 3 on `look-fix` (head `17df215`)

**Tests: 255/255 passed. Compiled: yes. Failures: none.** No `compile-fix:` commit, no new `.meta` files.
`EditMode: 255 passed / 255 total (0 failed, 0 skipped, 0 inconclusive) in 66s, Unity exit 0` (so the pinned head widths 33 / 20 / 31.8 px +-0.5 in `Head_and_cable_sizes_...` pass).
Unity 6000.3.30f1. Emulator checks: Android emulator `sdk_gphone64_x86_64`, Android 15, 1080x2400, development APK built from `17df215` ("Build Finished, Result: Success."), app data cleared first, touches injected. No phone.

## 1. Head check (silver detector, 780 px wide, plate area only)

**Deviation:** `python3 Tools/compare/heads.py` cannot run here (`ModuleNotFoundError: No module named 'cv2'`; `python3` is only the Microsoft Store stub). I did not install packages. I ran a numpy/PIL re-implementation of the same steps (same mask `sat < 0.18 and lum > 95`, rows < 440 and >= 1200 cleared, 5x5 close, 8-connected components, same blob filters, median of [short, long]). It is not byte-for-byte cv2, so treat the numbers as the same method, not the same code. The script is not committed (`scratchpad/heads_np.py`).

| Capture | Blobs | Head W x L (median) | Target | Delta |
|---|---|---|---|---|
| `showcase.png` | 13 | 28 x 33 | 28 x 34 | 0 x -1 |
| `heart.png` | 24 | 27.5 x 31 | 27 x 31 | +0.5 x 0 |
| `dog.png` | 31 | 17 x 22 | 17 x 21.5 | 0 x +0.5 |
| `pack1.png` | 10 | 28 x 33 | n/a | |
| `pack12.png` | 15 | 28 x 32 | n/a | |

`compare.py` (counts a different part of the head, not the target): Showcase 12/12, pack1 12/12, pack12 11/12 (only "top button 1" `[290,112,380,199]` vs `[40,112,127,199]`; the back button is visibly there, detector artefact as before), Dog 10/12, Heart 9/12. Its numbers (head W x L, cable): Showcase 23 x 28 / 23, Heart 21 x 28 / 27, Dog 16.5 x 18.5 / 18, pack1 23 x 27.5 / 23, pack12 27 x 31 / 25. Remaining compare.py FAILs are Heart (cable 27 vs 24 +-10%, head W/d 0.78, L/d 1.04) and Dog (head W/d 0.92, L/d 1.03).

## 2. Captures, `Docs/img/verify3/`

`showcase.png`, `heart.png`, `dog.png`, `pack1.png`, `pack12.png`, `*-vs-mockup.png` for each, `levels-progress.png`.
`levels-progress.png` (levels 1-9 with mixed stars, 10 open, `STARS 20 / 99`): PASS, the LEVELS panel now starts at y=297 (780-wide image), below the hearts (hearts end at about y=270), all three hearts fully visible above it.

## 3. Emulator (fresh app data)

| Item | Result | Evidence |
|---|---|---|
| a) Finish level 1, NEXT, force-stop, relaunch opens on LEVEL 2 | PASS | log: `level_end Showcase won moves 11 mistakes 0`; NEXT: `ARROWS_LEVEL LEVEL 2 (Level 1) cables=8 5x6`; after `force-stop` + relaunch: `ARROWS_BOOT ...` then `ARROWS_LEVEL LEVEL 2 (Level 1) cables=8 5x6 view=3D` (not the Showcase). `device/3a-relaunch-opens-level2.png` |
| b) Lose all hearts on level 2: fail card detail says `LEVEL 2` | PASS | 3 blocked taps: `fail_reason hearts`; header reads `LEVEL 2` and the card detail line reads `LEVEL 2` (was `LEVEL 1` last round). `device/3b-fail-card-says-level2.png` |

## 4. Heads by eye (`showcase-vs-mockup.png`, `heart-vs-mockup.png`)

- Showcase: heads look as wide as the mockup's (silver cap about the same width as the cable collar plus a little more); the mockup heads sit a touch closer to the cable colour, otherwise matching.
- Heart: heads are now clearly bigger than last round and read as heads, but they still look slightly slimmer/shorter than the mockup's chunky arrowheads; the numbers (27.5 x 31) match the target, so the difference is the head shape/proportion, not size.
