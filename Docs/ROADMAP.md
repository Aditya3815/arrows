# Arrows roadmap after M3 (written 2026-12-11)

Goal of this stretch: get from "a polished prototype" to "a build 10 strangers can play, whose numbers tell us whether to ship". Phase-0 gates (Docs/phase0-spec.md) are the pass mark: >= 70% reach level 5 unprompted; median session >= 6 levels; mistakes per level <= 1.0 on levels 1-10; fail rate 10-35% on levels 11-30; mirrors understood without text by >= 7 of 10.

Who does what: **Claude (chat)** writes code, logic, architecture and tools and cannot compile. **Claude Code** only tests, captures and reports (`Docs/verify-report.md`). **Aditya** does what needs a person or a device: phone, playtesters, accounts, signing key, content taste.
Sizes: S under a day, M 1-3 days, L about a week of chat work. Every code step ends with a Claude Code verify round before the next step builds on it.

## M3.5 — close the loop (now)
| # | Task | Owner | Gate |
|---|---|---|---|
| 1 | Verify round 3 (head widths, start on first uncleared level, fail-card title) | Claude Code | tests green, head widths within 1 px of 28x34 / 27x31 / 17x21.5 |
| 2 | PR `look-fix` -> `master`, merge, tag `m3` | Claude | step 1 green |
| 3 | Phone perf gate: p95 <= 16.7 ms, 0 B GC/frame, 40 cables, on a real phone; blocked-tap push-back seen with a screen recording | Aditya (phone) + Claude Code | numbers pasted in `Docs/m3-report.md`. Until then do not touch `Assets/Arrows/Spikes/` or the PerfSpike hack |

## M4 — a stranger can play it (content and first-time experience)
| # | Task | Owner | Notes |
|---|---|---|---|
| 4.1 | **DONE (uncompiled, needs verify): Teaching without text.** First ever session: levels 1, 2 and the first mirror level show the existing static ochre hint ring on one free cable until the player taps something; a level has a `teach` flag in the play-list, state kept in `PlayerProgress`-like `SeenTips` (PlayerPrefs). No words, no glow, look stays locked. | Claude | M. Playtest measures "mirrors understood" |
| 4.2 | **Blocked tap explains itself on mirror levels:** after a blocked tap on levels with mirrors, draw the blocked ray once as a thin static ochre line for ~1 s (the path through the mirrors up to the blocker). Behind a setting so the playtest can run with and without it. | Claude | M. Views only read the ray from `Engine` |
| 4.3 | **DONE (uncompiled, needs verify): Content: 30 -> 120 levels.** `Tools/gen-pack.js` takes a difficulty curve (board size, mirrors, cable length, depth) as data, writes `levels.json` + the Resources copy, and a metrics table `Docs/level-metrics.md` (cables, free at start, depth, bot win rate, bot mistakes). Rule: every level passes the oracle and its placement order replays with 0 mistakes; no two levels alike. **Difficulty is steered by a measured number, not by the board size table:** `blind-wasted-taps` = expected wrong taps of a blind tapper with unlimited hearts, averaged over random solves (the old random-bot win rate is 0 from level 4 on, so it cannot rank levels). The generator makes N candidates per level and keeps the one closest to a target curve (today's pack: 6 at level 1 rising to ~75 at level 30, noisy: level 4-5 spike, 6 dips, 13 spikes, 18-20 dip); the curve is smoothed so no level is much easier than the one before it, except deliberate relief levels. Board size rises beyond 10x14 only after the phone perf gate (more cables = more meshes). | Claude | L. Mirrors from level 11 stay |
| 4.4 | **DONE (uncompiled, needs verify): Shape levels in the flow:** a shape level (Dog, Heart, and new ones) every 10th level instead of at the very end; `LevelCatalog` order becomes data (`Data/playlist.json`) so it can change without code. | Claude | S. **Freeze the order before any playtest build**: progress is saved per play-list index, so reordering later would shuffle players' stars. After release, append only |
| 4.5 | **Silhouette tool:** Unity editor menu `Arrows > Shape from PNG` (uses `MaskFromTexture` + `ShapeLevelGenerator.Best`) writes a level into `levels-shape.json` and shows a preview. Lets Aditya make new shapes himself. | Claude | M |
| 4.6 | Settings and flow polish found in verify rounds (Dog layout looser than the mockup, level-select edge cases, restart/quit flow) | Claude + Claude Code | S, rolling |

Gate M4: all 120 levels solvable and replayed in tests (EditMode), metrics table committed, tests green, emulator run of levels 1, 11, 31, 120.

## M5 — playtest build
| # | Task | Owner | Notes |
|---|---|---|---|
| 5.1 | **Telemetry that survives:** `session_start` (build, device model, screen, time zone), `app_background`, levels reached; the local log gets a "share log" button in the hidden dev menu (Android share sheet) so a tester can send it. | Claude | M. No network, no accounts, no personal data |
| 5.2 | `Tools/analyze-telemetry.py`: reads the logs and prints the five Phase-0 gate numbers per level. | Claude | S |
| 5.3 | **Real audio decision.** Placeholder synth is fine for the playtest; before release replace with licensed/own sounds (design: pool of 8, speed-driven friction loop already built). | Aditya picks sources, Claude wires | S once files exist |
| 5.4 | Signed release APK (ARM64, IL2CPP, not Development). Keystore is made by Aditya and **never committed**. Install on 2+ phones. | Aditya + Claude Code | `Docs/build.md` with the exact steps |
| 5.5 | `Docs/playtest.md`: script (no coaching, 15 min), what to record, the 5 gates. 10+ players. | Claude writes, Aditya runs | Gate M5 = Phase-0 gates, read from the telemetry |

## M6 — ship prep (only if M5 passes)
1. Real rewarded ad behind `IRewardedAd` (AdMob by default, decided here; changeable) for revive, plus an interstitial every N levels after level 10 with a frequency cap in `Docs/ads.md`. Consent (UMP) before the first ad. Aditya: AdMob account and test device ids.
2. Crash reporting, privacy policy page (Aditya hosts it), Play Data Safety form, app icon and splash (design with Aditya), Play internal test track, store listing text and screenshots (the capture tool makes them).
3. Store scan for competitors with mirrors (Phase-0 open item) and a small CPI/ad-revenue test; eCPM and CPI come from the publisher test, never guessed.

## Carried technical debt (do when it blocks, not before)
- Latent clearance shortfall seen once on an old Level 28 (collinear head tip 0.220 vs 0.229): revisit `ClearanceSchedule.HeadMargin` if `NoCableThroughBody` ever fails on a new pack (the 120-level pack will exercise it).
- Camera clear (F11): root cause unknown; not reproduced in captures. Re-check on a phone.
- Two-finger gesture on non-zoomable boards costs a heart (tap commits on press); revisit if playtesters hit it.
- Emulator is only good for logic and look; all timing and feel judgments need a phone.

## Decisions taken here (change any by telling me)
1. Order: close the loop, then content + teaching, then playtest, then monetisation. No ad SDK before the playtest says the game is worth it.
2. Teaching is wordless and reuses the ochre hint ring; the optional blocked-ray line is behind a setting.
3. 120 levels before the playtest (enough for a 15-minute session plus margin); not hundreds.
4. Play-list order is frozen before the first playtest build.
5. Telemetry stays local (file + share button); no analytics SDK until M6.
6. AdMob is the default ad network for M6.
