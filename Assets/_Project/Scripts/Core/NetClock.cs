using System;
using FishNet.Managing.Timing;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// A smooth shared clock in seconds, derived from FishNet's server-estimated tick.
    /// Missile arcs, ritual countdowns and the round timer all read this, so every client
    /// agrees on where a missile is without syncing its transform.
    /// </summary>
    public static class NetClock
    {
        private static double _now;
        private static bool _initialized;
        private static int _lastFrame = -1;

        public static double Now => _now;

        public static void Advance(TimeManager tm)
        {
            if (tm == null) return;
            if (_lastFrame == Time.frameCount) return; // only once per frame
            _lastFrame = Time.frameCount;

            double target = tm.Tick * tm.TickDelta;
            if (!_initialized || Math.Abs(target - _now) > 0.5)
            {
                _now = target;
                _initialized = true;
                return;
            }

            _now += Time.unscaledDeltaTime;
            // Ease toward the tick-quantized target so we never drift, without visible snapping.
            _now += (target - _now) * 0.1;
        }

        public static void Reset() { _initialized = false; _lastFrame = -1; }
    }
}
