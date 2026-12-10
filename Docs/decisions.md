# Decisions log

One line per decision: what was chosen, why.

- Project root is `e:\Arrow\My project` (the Unity project Hub created); handoff package was copied into it, git repo lives there — plan Task 0 says copy the package into the project.
- Core asmdef references Newtonsoft via `overrideReferences` + `Newtonsoft.Json.dll` (precompiled plugin shipped by `com.unity.nuget.newtonsoft-json`, no asmdef of its own) — the only way to use it from a "No Engine References" assembly.
- Tests read data files with `File.ReadAllText(Application.dataPath + ...)` in the test assembly only; `LevelLoader` takes JSON strings so Core stays free of file IO and `UnityEngine`.
- Unity editor was opened by the user at 10:26 (user-launched, window open); its earlier kill permission covered only the hung editor. So batch runs go through a mirror copy at `D:\ArrowBatch` (own Library); sources are robocopy-synced in, newly generated .meta files copied back. Editor lock is never touched.
- Level.MirrorAt uses a W*H char grid built in the constructor (first mirror per cell wins, as JS mirrorAt) — O(1) ray steps instead of scanning the mirror list.
- Loader throws FormatException on malformed data (unknown dir, bad mirror char, missing field) rather than defaulting — no silent failures; only `hearts` defaults to 3, as the plan says.
