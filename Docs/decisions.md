# Decisions log

One line per decision: what was chosen, why.

- Project root is `e:\Arrow\My project` (the Unity project Hub created); handoff package was copied into it, git repo lives there — plan Task 0 says copy the package into the project.
- Core asmdef references Newtonsoft via `overrideReferences` + `Newtonsoft.Json.dll` (precompiled plugin shipped by `com.unity.nuget.newtonsoft-json`, no asmdef of its own) — the only way to use it from a "No Engine References" assembly.
- Tests read data files with `File.ReadAllText(Application.dataPath + ...)` in the test assembly only; `LevelLoader` takes JSON strings so Core stays free of file IO and `UnityEngine`.
- Unity editor was opened by the user at 10:26 (user-launched, window open); its earlier kill permission covered only the hung editor. So batch runs go through a mirror copy at `D:\ArrowBatch` (own Library); sources are robocopy-synced in, newly generated .meta files copied back. Editor lock is never touched.
- Level.MirrorAt uses a W*H char grid built in the constructor (first mirror per cell wins, as JS mirrorAt) — O(1) ray steps instead of scanning the mirror list.
- Loader throws FormatException on malformed data (unknown dir, bad mirror char, missing field) rather than defaulting — no silent failures; only `hearts` defaults to 3, as the plan says.
- Rays: `seen` is a bool[W*H*4] per ray, keyed (cell, dir) — same loop rule as JS, no hashing/allocation churn beyond one array; `GeometryOf` is only called at CreateState, never per frame. Mirror cells are part of the ray (as in JS).
- State/Engine: arrow ids must equal their index (JS indexes `alive[id]`); `CreateState` throws ArgumentException otherwise instead of silently mis-indexing.
- GameEvent is one readonly struct with factory methods; fields a kind doesn't use are -1 / empty array / null (documented on the type) — keeps the plan's single `GameEvent` shape while being allocation-light and unambiguous.
- Owner map is an `int[W*H]` (-1 = empty) shared between states (never mutated); only `Alive` is cloned per tap. `State.Alive` stays `bool[]` per the plan; read-only by convention.
- `FirstObstacleIndex` counts the arrow's own cells as obstacles and returns 0 when none, exactly like JS — needed for blocked taps caused by self-hit/loop, where `Blockers` is empty.
- Emulator build menu added next to the phone one: shared `Build(arch, path)`; ARM64 'Build Development APK' unchanged in behaviour (same settings, same output Builds/PerfSpike.apk). Batch builds exit non-zero when the build fails.
- Android player build OOM'd (shader compile: 16 parallel UnityShaderCompiler procs, commit memory 47/52.8 GB; log: OutOfMemoryException). Cause: `com.unity.ai.inference` (Sentis) ships many Resources shaders that are always compiled into player builds and this game does not use it. Dropped it ONLY from the mirror build copy's manifest (env MIRROR_DROP_PKGS), not from the real project — keeps the user's open editor untouched.
- Spike fixes found by the first emulator run: ground quad built from code (CreatePrimitive adds MeshCollider; stripped in player -> red error in Development Console), overlay font 34->24 and one metric group per line (text was clipped at the right edge), header now prints the URP asset's MSAA instead of QualitySettings.antiAliasing (0, wrong thing).
- Emulator run used the ARM64 phone APK via the x86_64 image's ARM translation (x86-64 Unity target unavailable, Docs/blocker.md); AVD/SDK-temp/system-images live on D: via junctions because C: has ~1.6 GB free. Frame times from it are explicitly marked invalid; only render correctness and GC bytes/frame are reported.
- Removed `com.unity.ai.inference` from the real manifest (Task C.1): grep found no code/asmdef/asset referencing Inference/Sentis and no package in packages-lock depends on it; its always-included Sentis shaders were what made Android player builds run out of memory. `ai.navigation` and Newtonsoft left alone. The mirror-only `MIRROR_DROP_PKGS` hack is no longer needed.
- packages-lock.json copied from the mirror's batch resolution after the manifest change (the open editor had not re-resolved yet); same content the editor would write.
