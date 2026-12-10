# look-sim: Python re-implementation of the Board3DView rest pose

A software renderer (numpy + OpenCV) that ports the cable/head geometry of `Board3DView` and the `ArrowsCable` / `ArrowsShadow` shading, in linear
colour space, so the look can be compared with the mockups in `Docs/img/references/` without opening Unity. It was calibrated against a real r7
device capture (tube pixels within 1-5 levels). It is a proxy, not the game: lighting constants, head geometry and ramps live in `Board3DView.cs`,
`CableGeometry.cs`, `ArrowsCable.shader` and `Palette.cs`; keep `run_new.py cfg_new()` in step when you change them.

    python3 run_new.py show|dog|heart out.png     # render a level (paths are relative to /home/claude/aditya3815/arrows; edit them)
    python3 cmp.py show|dog|heart out.png cmp.png  # mockup | ours
