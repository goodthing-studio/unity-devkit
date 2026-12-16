using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Devkit
{
    /// <summary>
    /// Registry the game fills at startup: named actions (ud do), readable states (ud get), a boot handler (ud boot "play=x&amp;at=3"),
    /// a per-frame tick used when the fake clock drives the game, and log channels. Everything is game-agnostic.
    /// </summary>
    public static class Dev
    {
        public sealed class ActionInfo { public string name, help; public Func<string[], object> fn; }
        public sealed class StateInfo { public string name, help; public Func<object> fn; }

        static readonly Dictionary<string, ActionInfo> actions = new();
        static readonly Dictionary<string, StateInfo> states = new();

        /// <summary>Called with the parsed boot string (ordered keys). Set by the game.</summary>
        public static Action<BootArgs> BootHandler;
        /// <summary>Advances the game by dt seconds (logic + draw). Set by the game; used by DevClock.Step.</summary>
        public static Action<float> Tick;

        public static bool Enabled =>
#if DEVKIT_OFF
            false;
#else
            Debug.isDebugBuild || Application.isEditor;
#endif

        public static void Action(string name, string help, Func<string[], object> fn) => actions[name] = new ActionInfo { name = name, help = help, fn = fn };
        public static void Action(string name, string help, Action<string[]> fn) => Action(name, help, a => { fn(a); return "ok"; });
        public static void State(string name, string help, Func<object> fn) => states[name] = new StateInfo { name = name, help = help, fn = fn };

        public static IEnumerable<ActionInfo> Actions => actions.Values.OrderBy(a => a.name);
        public static IEnumerable<StateInfo> States => states.Values.OrderBy(a => a.name);

        public static object Do(string name, params string[] args)
        {
            if (!actions.TryGetValue(name, out var a)) throw new ArgumentException("no such action: " + name + " (known: " + string.Join(", ", actions.Keys.OrderBy(k => k)) + ")");
            return a.fn(args ?? Array.Empty<string>());
        }

        public static object Get(string name)
        {
            if (name == "*" || string.IsNullOrEmpty(name))
            {
                var all = new Dictionary<string, object>();
                foreach (var s in States) { try { all[s.name] = s.fn(); } catch (Exception e) { all[s.name] = "error: " + e.Message; } }
                return all;
            }
            if (!states.TryGetValue(name, out var st)) throw new ArgumentException("no such state: " + name + " (known: " + string.Join(", ", states.Keys.OrderBy(k => k)) + ")");
            return st.fn();
        }

        public static string Boot(string spec)
        {
            if (spec != null && spec.StartsWith("@")) spec = BootPresets.Resolve(spec.Substring(1));
            var args = BootArgs.Parse(spec);
            if (BootHandler == null) throw new InvalidOperationException("game has no Dev.BootHandler");
            BootHandler(args);
            return "booted: " + spec;
        }

        // ---------- log channels ----------
        public struct LogLine { public double t; public int frame; public string ch, msg; }
        static readonly List<LogLine> logs = new();
        const int MaxLogs = 5000;
        public static void Log(string ch, string msg)
        {
            logs.Add(new LogLine { t = Math.Round(DevClock.Now, 3), frame = FrameNow(), ch = ch, msg = msg });
            if (logs.Count > MaxLogs) logs.RemoveRange(0, logs.Count - MaxLogs);
        }
        public static List<LogLine> Logs(string ch, int tail) => logs.Where(l => string.IsNullOrEmpty(ch) || l.ch == ch).Reverse().Take(tail).Reverse().ToList();
        public static void ClearLogs() => logs.Clear();

        // ---------- errors (deduplicated) ----------
        public sealed class ErrorEntry { public string type, msg, where; public int count; public int firstFrame; }
        static readonly Dictionary<string, ErrorEntry> errors = new();
        static bool hooked;
        // Time.frameCount may only be read on the main thread; logMessageReceivedThreaded runs on whatever thread logged (the
        // audio thread too): reading it there threw, and that exception was logged again (thousands of lines in the Editor log).
        // The frame is noted whenever main-thread code passes through here; another thread gets the last frame noted.
        static int mainThreadId = -1;
        static volatile int lastFrame;
        static bool OnMainThread => System.Threading.Thread.CurrentThread.ManagedThreadId == mainThreadId;
        static int FrameNow() { if (OnMainThread) lastFrame = Time.frameCount; return lastFrame; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId; lastFrame = 0;
            actions.Clear(); states.Clear(); logs.Clear(); lock (errors) errors.Clear(); BootHandler = null; Tick = null; HookErrors();
        }
        /// <summary>Collects Error / Exception / Assert lines for `ud errors`. Only where the devkit is on (Editor, development build):
        /// a release build registers nothing.</summary>
        public static void HookErrors()
        {
            if (hooked || !Enabled) return; hooked = true;
            if (mainThreadId < 0) mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            Application.logMessageReceivedThreaded += OnLogThreaded;
        }
        static void OnLogThreaded(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            try
            {
                var where = (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains(".cs:")) ?? (stack ?? "").Split('\n').FirstOrDefault() ?? "";
                var key = type + msg;
                int frame = FrameNow();
                lock (errors)
                {
                    if (errors.TryGetValue(key, out var e)) e.count++;
                    else errors[key] = new ErrorEntry { type = type.ToString(), msg = msg, where = where.Trim(), count = 1, firstFrame = frame };
                }
            }
            catch (Exception) { }   // never log from inside the log callback
        }
        public static List<ErrorEntry> Errors() { lock (errors) return errors.Values.ToList(); }
        public static void ClearErrors() { lock (errors) errors.Clear(); }
    }

    /// <summary>Ordered key/value pairs from "a=1&amp;b&amp;c=x".</summary>
    public sealed class BootArgs
    {
        public readonly List<KeyValuePair<string, string>> Pairs = new();
        public string Raw;
        public static BootArgs Parse(string s)
        {
            var b = new BootArgs { Raw = s ?? "" };
            foreach (var part in (s ?? "").TrimStart('#', '?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int i = part.IndexOf('=');
                b.Pairs.Add(i < 0 ? new(part, "") : new(part.Substring(0, i), Uri.UnescapeDataString(part.Substring(i + 1))));
            }
            return b;
        }
        public bool Has(string k) => Pairs.Any(p => p.Key == k);
        public string Str(string k, string def = null) { foreach (var p in Pairs) if (p.Key == k) return p.Value; return def; }
        public float Num(string k, float def = 0) => float.TryParse(Str(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        public override string ToString() => Raw;
    }

    public static class BootPresets
    {
        /// <summary>Looks up "name" in Assets/Dev/boot-presets.json (or Resources/boot-presets).</summary>
        public static string Resolve(string name)
        {
            var ta = Resources.Load<TextAsset>("boot-presets");
            string text = ta ? ta.text : null;
#if UNITY_EDITOR
            if (text == null && System.IO.File.Exists("Assets/Dev/boot-presets.json")) text = System.IO.File.ReadAllText("Assets/Dev/boot-presets.json");
#endif
            if (text == null) throw new ArgumentException("no boot-presets.json");
            var d = Json.Parse(text) as Dictionary<string, object>;
            if (d == null || !d.TryGetValue(name, out var v)) throw new ArgumentException("no preset " + name);
            return v as string;
        }
    }
}
