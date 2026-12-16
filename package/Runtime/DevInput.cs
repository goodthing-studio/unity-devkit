using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Devkit
{
    /// <summary>
    /// Injects input through virtual Input System devices, with event timestamps, so the game's real input path
    /// (device -> event time -> DevClock.InputTimeToDsp -> judgement) is what gets tested.
    /// Keys are Input System key names ("space", "j"); gamepad buttons are control names ("buttonSouth", "rightTrigger");
    /// touch takes a normalized screen position.
    /// </summary>
    public static class DevInput
    {
        static Keyboard kb; static Gamepad pad; static Touchscreen touch;
        struct Pending { public double dsp; public Action fire; }
        static readonly List<Pending> pending = new();

        public static Keyboard VirtualKeyboard => kb ??= InputSystem.AddDevice<Keyboard>("DevkitKeyboard");
        public static Gamepad VirtualGamepad => pad ??= InputSystem.AddDevice<Gamepad>("DevkitGamepad");
        public static Touchscreen VirtualTouch => touch ??= InputSystem.AddDevice<Touchscreen>("DevkitTouch");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { kb = null; pad = null; touch = null; pending.Clear(); }

        static readonly HashSet<Key> down = new();
        public static void Key(string keyName, bool press, double dsp)
        {
            var k = (Key)Enum.Parse(typeof(Key), keyName, true);
            if (press) down.Add(k); else down.Remove(k);
            var st = new KeyboardState(); foreach (var d in down) st.Press(d);
            InputSystem.QueueStateEvent(VirtualKeyboard, st, DevClock.DspToInputTime(dsp));
        }

        static readonly HashSet<string> padDown = new();
        public static void Pad(string control, bool press, double dsp)
        {
            if (press) padDown.Add(control); else padDown.Remove(control);
            var st = new GamepadState();
            foreach (var c in padDown)
            {
                switch (c.ToLowerInvariant())
                {
                    case "leftrigger": st.leftTrigger = 1; break;
                    case "righttrigger": st.rightTrigger = 1; break;
                    default:
                        var btn = (GamepadButton)Enum.Parse(typeof(GamepadButton), c, true);
                        st = st.WithButton(btn, true); break;
                }
            }
            InputSystem.QueueStateEvent(VirtualGamepad, st, DevClock.DspToInputTime(dsp));
        }

        public static void Touch(int id, Vector2 norm, bool press, double dsp)
        {
            var pos = new Vector2(norm.x * Screen.width, norm.y * Screen.height);
            var st = new TouchState { touchId = id + 1, position = pos, phase = press ? UnityEngine.InputSystem.TouchPhase.Began : UnityEngine.InputSystem.TouchPhase.Ended, pressure = press ? 1 : 0 };
            InputSystem.QueueStateEvent(VirtualTouch, st, DevClock.DspToInputTime(dsp));
        }

        /// <summary>Schedule an action at a dsp time; fired by Pump (each frame / each fake step) just before the frame that reaches it.</summary>
        public static void At(double dsp, Action fire) { pending.Add(new Pending { dsp = dsp, fire = fire }); pending.Sort((a, b) => a.dsp.CompareTo(b.dsp)); }

        /// <summary>Queue every scheduled event whose time has come by "until" (events keep their exact timestamps).</summary>
        public static int Pump(double until)
        {
            int n = 0;
            while (pending.Count > 0 && pending[0].dsp <= until) { var p = pending[0]; pending.RemoveAt(0); p.fire(); n++; }
            return n;
        }
        public static int PendingCount => pending.Count;
        public static void ClearPending() => pending.Clear();

        /// <summary>Press (and optionally hold) a device control at a dsp time.</summary>
        public static void PressAt(string device, string control, double dsp, double hold)
        {
            hold = Math.Max(hold, 0.03);
            switch (device)
            {
                case "keyboard":
                    At(dsp, () => Key(control, true, dsp)); At(dsp + hold, () => Key(control, false, dsp + hold)); break;
                case "gamepad":
                    At(dsp, () => Pad(control, true, dsp)); At(dsp + hold, () => Pad(control, false, dsp + hold)); break;
                case "touch":
                    var parts = control.Split(',');
                    var p = new Vector2(float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                    At(dsp, () => Touch(0, p, true, dsp)); At(dsp + hold, () => Touch(0, p, false, dsp + hold)); break;
                default: throw new ArgumentException("device must be keyboard|gamepad|touch");
            }
        }
    }
}
