# unity-devkit

Debug toolkit for driving a Unity game from the command line — the way a web game is debugged with dev URLs and a console:
boot straight into a state, step a fake clock frame by frame, inject input with exact timestamps, take screenshots, read
game state and logs, benchmark, run offline checks. Built on the Unity CLI (`unity command …`) and its Pipeline package.

```
package/   Unity package app.goodthing.devkit (reference it from Packages/manifest.json: "app.goodthing.devkit": "file:<path>/package")
bin/ud     the command-line front end (node); symlink it onto your PATH
skill/     SKILL.md for Claude Code (symlink to ~/.claude/skills/unity-devkit)
```


## Why

A coding agent can write game code, but it can't *play* the game: it can't see whether a note lands on the beat, whether an animation pops, or whether a tap 12 ms late still counts. `ud` gives it eyes and hands: boot straight into a level at second 30, freeze time, step frame by frame, press a key at an exact song time, take a screenshot, read the game's state. I built it while making [Toad Records](https://apps.apple.com/app/id6842570123), a rhythm game where "a few milliseconds off" was the whole problem.

Requirements: Unity 6, the Unity CLI (`unity command …`) with the `com.unity.pipeline` package, Node.js for `bin/ud`.

## Hook a game up (about 10 lines)

```csharp
using Devkit;
Dev.State("phase", "current game phase", () => Game.Phase);                 // ud get phase
Dev.Action("play", "play <level>: start a level", a => Game.Load(a[0]));    // ud do play forest-1
Dev.BootHandler = args => { if (args.Has("play")) Game.Load(args.Str("play")); };  // ud boot "play=forest-1&at=30"
Dev.Tick = dt => Game.Frame(dt);                                            // lets ud step drive frames on the fake clock
DevShot.Source = () => myRenderTexture;                                      // optional: what ud shot captures
DevClock.SongStartDsp = () => songStartDsp;                                  // optional: ud step --to <song seconds>
```

Rules for frame-exact debugging: read time from `DevClock.DspTime` (not `AudioSettings.dspTime`), convert Input System
event times with `DevClock.InputTimeToDsp(ev.time)`, and skip your own Update while `DevClock.Fake` is on.

## Commands

| command | does |
|---|---|
| `ud up [--gui]` | start a resident Editor if none answers (batch mode by default), wait until ready, report compile errors |
| `ud play [boot]` / `ud stop` | enter Play mode, prove frames advance, apply a boot string / exit |
| `ud recompile` | stop Play mode, refresh assets, recompile, print errors as file:line |
| `ud list` | the game's actions and states with help text |
| `ud do <action> [args]` / `ud get [state|*]` / `ud boot <spec|@preset>` | run an action, read state, apply a boot string |
| `ud clock on|off` / `ud step [n] [--dt s] [--to sec \| --jump sec]` | fake clock; advance frames deterministically (`--to` steps every frame until that song second; `--jump` jumps, so smoothed things like cameras lag) |
| `ud press [keyboard|gamepad|touch] [control] [--at sec] [--hold s]` | inject input with an exact timestamp |
| `ud shot [name] [--width 960] [--full]` | screenshot → Screenshots/<name>.png (+ .json with the state) |
| `ud sheet out.png a.png b.png … [--cols 3] [--titles "x,y"]` | contact sheet (ffmpeg) |
| `ud errors [--clear]` / `ud log [channel] [--tail n]` | deduplicated errors; game log channels |
| `ud eval "<C#>"` / `ud raw <command> --k v` | anything else |

Examples: `ud play "play=city-1&at=20"`, `ud clock on && ud step 1 --to 26 && ud shot city-26`,
`ud press keyboard j --at 61.805`, `ud log input --tail 20`.

## Gotchas
- **Run heavy loops in a batch-mode (windowless) Editor, not in the Editor window you have open.** Stepping frames and taking screenshots in a visible Editor redraws every frame; on a laptop with a modest GPU this froze the whole machine (window server watchdog) twice. `ud up` starts batch mode by default; if it says "already running", it may have attached to your own window.
- A batch-mode Editor doesn't watch files: `ud recompile` refreshes first. Never recompile or edit project files while
  Play mode runs or a build is in progress (scripts reload under a running game; builds fail with "script class layout incompatible").
- Several Editors on one machine take ports 7800, 7801…; `ud` always passes `--project-path`.
- Timings measured in a batch-mode Editor include Editor overhead and synchronous GPU work; benchmark a player build
  (`-bench` style command line in your game) for real numbers.

## Verified in an empty project (2026-10-16)
`Unity -batchmode -createProject`, two manifest lines (`app.goodthing.devkit`, `com.unity.pipeline`), `examples/SmokeGame.cs`, then:
`ud up` (ready in ~290 s first time) → `ud play "play=forest-1&score=5"` → `ud list` / `ud get '*'` → `ud do add 7` (12) →
`ud clock on; ud step 10 --dt 0.05` (cube 89.91° → 134.91°, exactly 45°) → `ud shot` → `ud press keyboard space` → `ud errors` (none) → `ud down`.
