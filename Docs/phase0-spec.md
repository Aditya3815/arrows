# Arrows ("Mirror Arrows") - Phase 0 design

Date: 2026-12-09. Owner: Aditya. Status: approved by the user's instruction to build it "in the same direction" as the Flow Phase 0 prototype.

## Intent and why

Build a playable HTML5 prototype of an Arrows-style tap puzzle, to learn two things before any Unity work:
1. Is the core loop (find the free arrow, tap, watch the board empty) satisfying with our own look and one twist?
2. Can we generate levels that ramp from relaxing to tense without any hand authoring?

Why Arrows as a second candidate next to Flow: it dominates downloads (Arrows - Puzzle Escape was the most downloaded game worldwide in May 2026) and is cheap to build, but it earns mostly from ads, so it only pays if we get a cheap CPI or high ad ARPDAU. Phase 0 exists to measure feel and difficulty, not revenue.

## Rules (faithful core)

- A board of W x H cells holds arrows. An arrow is a bent path of 1 or more cells; its last cell is the head and points in the direction of its last segment.
- Tap an arrow: if the straight line ahead of its head (the "ray") to the board edge is free of other arrows, the arrow slides out along its own trace and disappears. If not, it bumps, and the player loses 1 of 3 hearts.
- Clear every arrow to win. 0 hearts = fail (retry, or revive with a placeholder rewarded ad).
- Hint: highlights one arrow that is free right now (3 per level in the prototype). Stars: 3 for zero mistakes, 2 for one, 1 otherwise.

## The twist (our differentiator): mirrors

Some cells hold a diagonal mirror (`/` or `\`). A ray that enters a mirror cell turns 90 degrees and keeps going, so an arrow's escape route can bend around the board and the player must trace it. Other Arrows games add rocks, ice and locks (seen in store descriptions); we did not find mirrors, but that is not proof nobody has them - a store scan is still pending.

Rules for mirrors: a ray that loops forever or runs into its own body makes that arrow permanently blocked, so generated levels never contain either. Mirror cells never hold arrow cells.

## Approaches considered

- A. Faithful clone, no twist. Cheapest, zero differentiation in a market with 100M+ install incumbents. Rejected.
- B. Faithful core plus mirrors (chosen). Same learning curve, the twist only appears after level 10, and the engine stays a pure graph problem so the generator can guarantee solvability.
- C. Add rocks/ice/locks like competitors. Already seen elsewhere, more rules to teach. Rejected for Phase 0; mirrors leave room to add them later.

## Difficulty model

Removing an arrow can only free others, so a level is solvable iff the "blocked-by" graph peels to empty, and every free tap is safe. Difficulty therefore comes from how hard it is for a human to read the board, not from traps. We measure it with: arrow count, initial free arrows (fewer = harder), max dependency depth (peeling rounds), average blockers per arrow, average ray length, and a random-tapping bot's win rate and mistakes with 3 hearts.

## Level generation

Reverse construction: place arrows one at a time; each new arrow's ray must avoid every arrow already placed, so the reverse of the placement order is a valid clearing order. Candidates are scored against a per-level band (min depth, max free fraction); the first one inside the band wins, otherwise the closest.

## Goals, non-goals, anti-goals

Goals: playable on a phone-sized portrait screen, deterministic, 30 generated levels, telemetry events, single-file build, headless self-test.
Non-goals: real art, real ads/IAP, accounts, daily challenge, themes.
Anti-goals: a game that is trivially solved by tapping outer arrows (check with bot win rate), or one where a fair-looking board turns out to be unsolvable.

## ROI sketch (parameters, not forecasts)

Ads-first model: LTV(Dn) = sum over days of (sessions x interstitials+rewarded per session x eCPM/1000) x retention(d). Break-even when LTV(D30) >= CPI. Phase 0 outputs the inputs we can measure (levels per session, mistakes, hint use, fail rate); eCPM and CPI come only from a publisher test and must not be guessed. Phase gates for playtests (10+ people): at least 70% reach level 5 unprompted; median session at least 6 levels; mistakes per level at most 1.0 on levels 1-10; fail rate between 10% and 35% on levels 11-30; mirrors understood without text by at least 7 of 10 players.

## Unity hand-off

`src/engine.js`, `analyze.js`, `generator.js` are pure functions over arrays and port directly to C#. Levels export to `data/levels.json` for import. Unity (with Android Build Support) is installed on the user's machine; the port starts in Phase 1, after playtests.

## Left to the builder

Visual style, easing, exact colours, sound design, and tuning constants in `src/config.js`.
