---
name: unity-devkit
description: Drive and debug a Unity game from the command line with ud (app.goodthing.devkit): start an Editor, enter Play mode, boot into a level/menu, step a fake clock, inject input with timestamps, screenshot, read state/logs/errors, benchmark. Use in any Unity project that references app.goodthing.devkit when asked to run, test, check, tune or debug the game.
---

# unity-devkit (ud)

1. `ud up` — make sure an Editor answers (starts a batch-mode Editor if needed; on this machine the GUI Editor can hang at licensing).
2. `ud list` — see what this game registered (actions, states). Read this before reading game code.
3. `ud play "<boot string>"` — e.g. `play=city-1&at=20&auto`, `hub=crate`.
4. Look: `ud shot <name>` then read the PNG; `ud errors`; `ud log <channel>`.
5. Change things live with `ud do …` / `ud eval "<C#>"`; only edit code when the behaviour is understood.
6. After code edits: `ud recompile` (stops Play, refreshes, compiles), then `ud play` again.
7. Frame-exact checks: `ud clock on`, `ud step N --dt 0.0167 [--to sec]`, `ud shot`. Back to real time: `ud clock off`.
8. Input: `ud press keyboard j --at <song sec> --hold 0.05`.

Rules
- Never recompile or touch project files while Play mode runs or a player build is in progress.
- Batch-mode Editor timings are pessimistic (Editor overhead, synchronous GPU); benchmark a player build.
- Game audio from the batch Editor should be muted (the user hears it otherwise).
- Before showing results: look at the screenshots yourself and fix obvious problems first.
