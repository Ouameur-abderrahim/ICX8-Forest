using UnityEngine;
namespace ICX8.Forest
{
    public sealed class RobotAttentionController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public RobotPlayerDetector detector;
        public RobotAudioController audioController;
        public RobotLightController lightController;
        [Tooltip("Parent pivot of the animated model, never the NavMeshAgent root.")]
        public Transform gesturePivot;
        public bool useSound = true, useLight = true, useMovement = true;
        public bool Active { get; private set; }
        public bool Acknowledged { get; private set; }
        /// <summary>Time.time of the last End(); lets callers repeat the signal after attentionRepeatDelay.</summary>
        public float LastEndedTime { get; private set; } = float.NegativeInfinity;
        float startDistance, started;
        Vector3 basePosition;
        Quaternion baseRotation;
        void Awake() { basePosition = gesturePivot.localPosition; baseRotation = gesturePivot.localRotation; }
        public void Begin(bool alert = false)
        {
            if (Active) return;
            Active = true; Acknowledged = false; started = Time.time; startDistance = detector.Distance;
            lightController.Color = alert ? settings.alertColor : settings.normalColor;
            lightController.Pulsing = useLight;
            if (useSound) audioController.Attention();
        }
        public void End()
        {
            if (Active) LastEndedTime = Time.time;
            Active = false; lightController.Pulsing = false;
            gesturePivot.localPosition = basePosition; gesturePivot.localRotation = baseRotation;
        }
        void Update()
        {
            if (!Active) return;
            if (Time.time-started >= settings.minimumAttentionDuration &&
                (detector.Looking || startDistance-detector.Distance >= settings.attentionApproachDelta))
            { Acknowledged = true; End(); return; }
            if (useSound) audioController.Attention();
            if (useMovement)
            {
                float wave = Mathf.Sin((Time.time-started)*Mathf.PI*2/settings.pulsePeriod);
                gesturePivot.localRotation = baseRotation*Quaternion.Euler(0,wave*settings.gestureAngle,0);
                gesturePivot.localPosition = basePosition+Vector3.up*(Mathf.Abs(wave)*settings.gestureHeight);
            }
        }
        void OnDisable() { if (gesturePivot != null) End(); }
    }
}
