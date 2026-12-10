# Arrows — Unity handoff package

Copy into the Unity project root, keeping the folders:

| Path in package | Goes to | What it is |
| --- | --- | --- |
| `CLAUDE.md` | project root | Rules for Claude Code in this project |
| `Docs/IMPLEMENTATION_PLAN.md` | `Docs/` | Task-by-task plan, M0 and M1 detailed, M2 outlined |
| `Docs/reference-js/*.js` | `Docs/reference-js/` | Prototype engine, analyzer, motion: the behaviour to port |
| `Docs/phase0-spec.md` | `Docs/` | Original Phase 0 spec (rules, gates) |
| `Assets/Arrows/Tests/Fixtures/fixtures.json` | same | Parity fixtures (96 cases, 32 levels) |
| `Assets/Arrows/Data/levels.json` | same | 30-level pack, entries are `{ level, seed, metrics, solution }`; `level` has the same shape as a fixture level |
| `Assets/Arrows/Data/levels-shape.json` | same | Heart (15 cables) and dense Dog (35 cables) |

## fixtures.json (version 1)
```
{ version: 1,
  levels: [ { name, W, H, hearts, arrows: [ { id, cells: [[x,y]...] (tail to head), dir: "U|D|L|R" } ], mirrors: [ { x, y, t: "/" | "\\" } ] } ],
  cases:  [ { level: <index>, name: "solve" | "mistakes" | "mixed",
              initial: { geo: [ { ray: [[x,y]...], exitDir, status: "exits" | "loop", selfHit } ], free: [ids], hint: id | null },
              steps:   [ { tap: id, events: [...], alive: "1011...", hearts, status: "playing|won|failed", failReason, mistakes, moves, free: [ids], hint: id | null }
                       | { tap: id, throws: "illegal" } ] } ] }
```
Events: `{t:"slide",id}`, `{t:"win"}`, `{t:"blocked",id,blockers:[ids],gap}`, `{t:"heart",hearts}`, `{t:"fail",reason:"hearts"}`.
`alive` is one character per arrow (1 = still on the board). `gap` is the index of the first obstacle in the ray (0 = touching).

## What is verified, what is not
- Verified here: the fixtures replay exactly on the JS engine (69 Node tests pass), generation is deterministic.
- Not verified here: any C#. There is no .NET compiler in the environment that produced this package, so the port is yours to build against the fixtures.
