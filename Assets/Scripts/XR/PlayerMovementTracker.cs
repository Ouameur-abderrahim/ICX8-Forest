using UnityEngine;

namespace ICX8.Forest
{
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerMovementTracker : MonoBehaviour
    {
        public XRPlayerReference player;
        public float Speed { get; private set; }
        public float StationaryTime { get; private set; }
        public bool Moving => player != null && Speed > player.settings.movementThreshold;
        Vector3 previous;
        bool initialized;
        void Update()
        {
            if (player == null || !player.Ready) return;
            var p = player.GroundPosition;
            if (!initialized) { previous = p; initialized = true; }
            float d = XRPlayerReference.FlatDistance(previous,p);
            float speed = d > player.settings.teleportThreshold ? 0 : d / Mathf.Max(Time.deltaTime,.0001f);
            Speed = Mathf.Lerp(Speed,speed,1-Mathf.Exp(-player.settings.speedSmoothing*Time.deltaTime));
            previous = p;
            StationaryTime = Moving ? 0 : StationaryTime + Time.deltaTime;
        }
    }
}
