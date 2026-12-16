using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Devkit
{
    /// <summary>
    /// The one clock the game reads. Normally it is AudioSettings.dspTime; in fake mode it only moves when ud step / ud frame advances it,
    /// so a frame is reproducible (same time -> same picture, same judgement).
    /// Rules for the game: read DevClock.DspTime instead of AudioSettings.dspTime, convert input event times with InputTimeToDsp,
    /// and let Dev.Tick(dt) run one frame; skip your own Update tick while DevClock.Fake is true.
    /// </summary>
    public static class DevClock
    {
        public static bool Fake { get; private set; }
        static double fakeTime;
        static double fakeInputOffset; // dsp time - input time while fake
        static double realInputOffset; static bool realOffsetInit;

        /// <summary>Game-provided: dsp time at song second 0 (after latency). Lets ud step take song seconds.</summary>
        public static Func<double> SongStartDsp;

        public static double DspTime => Fake ? fakeTime : AudioSettings.dspTime;
        /// <summary>Song seconds if the game provided SongStartDsp, else dsp seconds.</summary>
        public static double Now => SongStartDsp != null ? DspTime - SongStartDsp() : DspTime;

        public static void SetFake(bool on)
        {
            if (on == Fake) return;
            if (on)
            {
                fakeTime = AudioSettings.dspTime;
                fakeInputOffset = fakeTime - Time.realtimeSinceStartupAsDouble;
                AudioListener.pause = true;
            }
            else AudioListener.pause = false;
            Fake = on;
            Dev.Log("devkit", "fake clock " + (on ? "on" : "off"));
        }

        /// <summary>Converts an Input System event time (realtimeSinceStartup base) to the dsp clock.</summary>
        /// <summary>Optional precise mapping from the input clock to the dsp clock, supplied by the game's audio code (e.g. paired timestamps taken on the audio thread).</summary>
        public static Func<double, double> RealtimeToDsp;

        public static double InputTimeToDsp(double inputTime)
        {
            if (Fake) return inputTime + fakeInputOffset;
            if (RealtimeToDsp != null) { var d = RealtimeToDsp(inputTime); if (!double.IsNaN(d)) return d; }
            UpdateRealOffset();
            return inputTime + realInputOffset;
        }
        public static double DspToInputTime(double dsp)
        {
            if (Fake) return dsp - fakeInputOffset;
            if (RealtimeToDsp != null) { var d = RealtimeToDsp(0); if (!double.IsNaN(d)) return dsp - d; }
            return dsp - realInputOffset;
        }

        /// <summary>Call once per frame (the game's Update does it through DevClock.Frame). Smooths dsp - realtime (dspTime moves in audio-buffer steps).</summary>
        public static void UpdateRealOffset()
        {
            double off = AudioSettings.dspTime - Time.realtimeSinceStartupAsDouble;
            if (!realOffsetInit) { realInputOffset = off; realOffsetInit = true; return; }
            // dspTime lags then jumps by a buffer; the true offset is the max seen recently, decaying slowly so drift is followed
            if (off > realInputOffset) realInputOffset = off; else realInputOffset += (off - realInputOffset) * 0.002;
        }

        /// <summary>Advance the fake clock by frames * dt, ticking the game each frame. Turns fake mode on.</summary>
        public static void Step(int frames, float dt)
        {
            SetFake(true);
            for (int i = 0; i < frames; i++)
            {
                fakeTime += dt;
                DevInput.Pump(fakeTime);
                InputSystem.Update();
                Dev.Tick?.Invoke(dt);
            }
        }

        /// <summary>Tick frame by frame (dt each) until the song clock reaches songSec — every per-frame smoothing (cameras, fades,
        /// scene blends) runs as in real play. Returns the frames stepped (capped at maxFrames).</summary>
        public static int StepTo(double songSec, float dt, int maxFrames = 60 * 600)
        {
            SetFake(true);
            int n = 0;
            while (n < maxFrames && Now + dt * 0.5 < songSec) { Step(1, dt); n++; }
            return n;
        }

        /// <summary>Jump the fake clock to a song second (needs SongStartDsp), then tick one frame. Fast, but smoothed state lags behind.</summary>
        public static void JumpTo(double songSec, float dt)
        {
            SetFake(true);
            double target = (SongStartDsp != null ? SongStartDsp() : 0) + songSec;
            fakeTime = target - dt;
            Step(1, dt);
        }

        public static void SetFakeDsp(double dsp) { SetFake(true); fakeTime = dsp; }
    }
}
