namespace ICX8.Forest
{
    public enum TrustZone { Inside, Slowdown, Outside }

    /// <summary>
    /// Trust zone around the robot, with hysteresis (same algorithm as web/site/src/experiment/TrustZoneTracker.js).
    /// distance ≤ radius: inside, the robot moves on; radius &lt; distance ≤ stop: slow down;
    /// distance &gt; stop: outside, the robot stops and one exit is counted.
    /// Back to ≤ radius re-arms the counter: hovering around the stop distance counts a single exit.
    /// </summary>
    public sealed class TrustZoneTracker
    {
        public float Radius { get; }
        public float StopDistance { get; }
        public bool IsOutside { get; private set; }
        public int ExitCount { get; private set; }

        public TrustZoneTracker(float radius, float stopDistance)
        {
            Radius = radius;
            StopDistance = stopDistance > radius ? stopDistance : radius + .5f;
        }

        /// <summary>Updates the zone; <paramref name="exited"/> is true on the frame an exit is counted.</summary>
        public TrustZone Update(float distance, out bool exited)
        {
            exited = false;
            if (!IsOutside && distance > StopDistance) { IsOutside = true; ExitCount++; exited = true; }
            else if (IsOutside && distance <= Radius) IsOutside = false;
            return IsOutside ? TrustZone.Outside : distance > Radius ? TrustZone.Slowdown : TrustZone.Inside;
        }

        public void Reset() { IsOutside = false; ExitCount = 0; }
    }
}
