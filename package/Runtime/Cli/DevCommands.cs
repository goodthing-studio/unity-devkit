using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace Devkit.Cli
{
    /// <summary>The dk_* commands (called through `unity command dk_xxx`, normally via the `ud` wrapper). They work in the Editor and in development players.</summary>
    public static class DevCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string Ok(object o) => Json.Write(new Dictionary<string, object> { ["ok"] = true, ["result"] = o });
        static string Fail(Exception e) => Json.Write(new Dictionary<string, object> { ["ok"] = false, ["error"] = e.GetType().Name + ": " + e.Message, ["where"] = (e.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim() });
        static string Run(Func<object> f) { try { return Ok(f()); } catch (Exception e) { return Fail(e.InnerException ?? e); } }

        static string[] SplitArgs(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return Array.Empty<string>();
            if (s.Contains('|')) return s.Split('|');
            return s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        [CliCommand("dk_list", "Devkit: list the game's registered actions and states (with help text)", Tags = new[] { "devkit" })]
        public static string List() => Run(() => new Dictionary<string, object>
        {
            ["playing"] = Application.isPlaying,
            ["fakeClock"] = DevClock.Fake,
            ["actions"] = Dev.Actions.Select(a => new Dictionary<string, object> { ["name"] = a.name, ["help"] = a.help }).ToList(),
            ["states"] = Dev.States.Select(a => new Dictionary<string, object> { ["name"] = a.name, ["help"] = a.help }).ToList(),
        });

        [CliCommand("dk_do", "Devkit: run a registered action. args: space-separated (or |-separated) arguments", Tags = new[] { "devkit" })]
        public static string Do([CliArg("name", "action name", Required = true)] string name, [CliArg("args", "arguments")] string args = "")
            => Run(() => Dev.Do(name, SplitArgs(args)));

        [CliCommand("dk_get", "Devkit: read a registered state (* = all)", Tags = new[] { "devkit" })]
        public static string Get([CliArg("name", "state name or *")] string name = "*") => Run(() => Dev.Get(name));

        [CliCommand("dk_boot", "Devkit: apply a boot string like play=forest-1&at=36&auto, or @preset", Tags = new[] { "devkit" })]
        public static string Boot([CliArg("spec", "boot string", Required = true)] string spec) => Run(() => Dev.Boot(spec));

        [CliCommand("dk_clock", "Devkit: fake clock on|off|status", Tags = new[] { "devkit" })]
        public static string Clock([CliArg("mode", "on | off | status")] string mode = "status") => Run(() =>
        {
            if (mode == "on") DevClock.SetFake(true); else if (mode == "off") DevClock.SetFake(false);
            return new Dictionary<string, object> { ["fake"] = DevClock.Fake, ["dsp"] = DevClock.DspTime, ["now"] = DevClock.Now };
        });

        [CliCommand("dk_step", "Devkit: advance the fake clock N frames of dt seconds; to = keep stepping frames until that song second; jump = jump there first (fast, smoothing lags)", Tags = new[] { "devkit" })]
        public static string Step([CliArg("frames", "frames to advance")] int frames = 1, [CliArg("dt", "seconds per frame")] float dt = 1f / 60f,
            [CliArg("to", "step frame by frame until this song second (-1 = off)")] float to = -1, [CliArg("jump", "song second to jump to first (-1 = off)")] float jump = -1)
            => Run(() =>
            {
                int stepped = 0;
                if (jump >= 0) { DevClock.JumpTo(jump, dt); frames--; stepped++; }
                if (to >= 0) { stepped += DevClock.StepTo(to, dt); frames = 0; }
                if (frames > 0) { DevClock.Step(frames, dt); stepped += frames; }
                return new Dictionary<string, object> { ["now"] = Math.Round(DevClock.Now, 4), ["frame"] = Time.frameCount, ["stepped"] = stepped };
            });

        [CliCommand("dk_press", "Devkit: press a control. device keyboard|gamepad|touch; control e.g. space / buttonSouth / 0.75,0.5; at = song second (-1 = now); hold seconds", Tags = new[] { "devkit" })]
        public static string Press([CliArg("device", "keyboard | gamepad | touch")] string device = "keyboard", [CliArg("control", "key / button / x,y")] string control = "space",
            [CliArg("at", "song second (-1 = now)")] double at = -1, [CliArg("hold", "seconds held")] double hold = 0.05)
            => Run(() =>
            {
                double start = DevClock.SongStartDsp != null ? DevClock.SongStartDsp() : 0;
                double dsp = at < 0 ? DevClock.DspTime : start + at;
                DevInput.PressAt(device, control, dsp, hold);
                return new Dictionary<string, object> { ["queued"] = DevInput.PendingCount, ["dsp"] = dsp };
            });

        [CliCommand("dk_errors", "Devkit: errors and exceptions since the last clear, deduplicated (clear=true empties the list)", Tags = new[] { "devkit" })]
        public static string Errors([CliArg("clear", "clear after reading")] bool clear = false) => Run(() => { var e = Dev.Errors(); if (clear) Dev.ClearErrors(); return e; });

        [CliCommand("dk_log", "Devkit: game log lines from one channel (empty = all)", Tags = new[] { "devkit" })]
        public static string Log([CliArg("channel", "channel")] string channel = "", [CliArg("tail", "lines")] int tail = 30, [CliArg("clear", "clear afterwards")] bool clear = false)
            => Run(() => { var l = Dev.Logs(channel, tail).Select(x => $"{x.t:0.000} [{x.ch}] {x.msg}").ToList(); if (clear) Dev.ClearLogs(); return l; });

        [CliCommand("dk_shot", "Devkit: save a screenshot of the game (Screenshots/<name>.png, longest edge <= width; 0 = full size) plus the state next to it", Tags = new[] { "devkit" })]
        public static string Shot([CliArg("name", "file name without extension")] string name = "shot", [CliArg("width", "max width (0 = full)")] int width = 960,
            [CliArg("dir", "folder (project-relative)")] string dir = "Screenshots")
            => Run(() =>
            {
                var path = DevShot.Save(Path.Combine(dir, name + ".png"), width);
                object state = null; try { state = Dev.Get("*"); } catch { }
                File.WriteAllText(Path.ChangeExtension(path, ".json"), Json.Write(new Dictionary<string, object> { ["now"] = DevClock.Now, ["fake"] = DevClock.Fake, ["state"] = state }));
                return Path.GetFullPath(path);
            });
    }
}
