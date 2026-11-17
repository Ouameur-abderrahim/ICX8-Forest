using UnityEngine;
namespace ICX8.Forest
{
    public sealed class RobotGuideController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public XRPlayerReference player;
        public RobotPathController motion;
        public RobotAttentionController attention;
        public RobotLightController lightController;
        public RobotAudioController audioController;
        public RobotStateMachine stateMachine;
        public RobotPlayerDetector detector;
        public GameObject modelRoot;
        public Animator animator;
        public Light flashlight;
        Vector3 orbitCenter, orbitFront;
        float orbitStartAngle, orbitElapsed, orbitPointElapsed;
        int orbitStep;
        bool orbitDestination;
        public void Show(bool visible)
        {
            modelRoot.SetActive(visible);
            lightController.attentionLight.enabled = visible;
            if (flashlight != null) flashlight.enabled = visible;
            if (!visible) { motion.Stop(true); stateMachine.Set(RobotMotionState.Hidden); }
            if (visible && animator != null) { animator.applyRootMotion = false; animator.SetBool("Open_Anim",true); }
        }
        public void FacePlayer() => motion.Face(player.GroundPosition);
        public void BeginOrbit()
        {
            attention.End(); orbitCenter = player.GroundPosition;
            var d = transform.position-orbitCenter; orbitStartAngle = Mathf.Atan2(d.z,d.x);
            orbitFront = player.Forward; orbitFront.y = 0; orbitFront.Normalize();
            orbitStep = 1; orbitElapsed = 0; orbitPointElapsed = 0; orbitDestination = false;
            motion.AccelerationOverride = settings.orbitAcceleration;
        }
        bool TickOrbitInternal()
        {
            orbitElapsed += Time.deltaTime; orbitPointElapsed += Time.deltaTime;
            // Abort safely if the user walks into the manoeuvre; never warp through the body.
            if (player.DistanceTo(transform.position) < settings.safetyRadius+motion.agent.radius)
            { motion.Stop(true); return true; }
            if (XRPlayerReference.FlatDistance(player.GroundPosition,orbitCenter)>settings.safetyRadius)
            { motion.Stop(); return true; }
            if (orbitStep <= settings.orbitSamples && orbitElapsed < settings.orbitTimeout)
            {
                if (!orbitDestination) PlanOrbitSample();
                // Look-ahead: switch to the next sample slightly before reaching it, for a continuous circle.
                else if ((motion.Arrived || motion.DestinationDistance <= settings.orbitLookahead) &&
                         orbitElapsed >= settings.orbitDuration*orbitStep/settings.orbitSamples)
                { orbitStep += OrbitStride(); PlanOrbitSample(); } // same frame: no idle frame between legs
                // Unreachable / stalled sample: use the next valid position instead of waiting for the global timeout.
                else if (motion.PathFailed || orbitPointElapsed >= settings.orbitPointTimeout)
                {
                    if (settings.debugMode && !motion.PathFailed) Debug.Log("[Forest/Robot] Orbit sample "+orbitStep+" skipped (timeout)",this);
                    orbitStep++; motion.Retry(); PlanOrbitSample();
                }
                if (orbitStep <= settings.orbitSamples) return false;
            }
            // Final front position is approached only along a complete, safe NavMesh path.
            var front = orbitCenter+orbitFront*settings.orbitRadius;
            if (orbitElapsed >= settings.orbitTimeout+settings.orbitDuration) { motion.Stop(); return true; }
            if (!motion.Go(front,settings.slowSpeed,player.GroundPosition)) return true;
            return motion.Arrived;
        }
        /// <summary>
        /// Plans the leg toward the current orbit sample. Unreachable samples (off NavMesh, path crossing the user)
        /// are skipped within the same frame, so the circle never stalls whatever the frame rate.
        /// </summary>
        void PlanOrbitSample()
        {
            orbitDestination = false; orbitPointElapsed = 0;
            while (orbitStep <= settings.orbitSamples)
            {
                float a = orbitStartAngle+2*Mathf.PI*orbitStep/settings.orbitSamples;
                var target = orbitCenter+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*settings.orbitRadius;
                motion.Retry();
                if (motion.Go(target,settings.orbitSpeed,player.GroundPosition,false)) { orbitDestination = true; return; }
                orbitStep++;
            }
        }
        float lastBlocked = float.NegativeInfinity, blockedSince;
        // Short waits (WaitingForPlayer, glances) between blocked attempts must not reset the timer.
        const float BlockedGrace = 2f;
        /// <summary>Seconds since the user started standing in the robot's way (0 when free).</summary>
        public float BlockedDuration => Time.time-lastBlocked <= BlockedGrace ? lastBlocked-blockedSince : 0;
        public void ClearBlocked() => lastBlocked = float.NegativeInfinity;

        /// <summary>
        /// Safety stop only when the next move would bring the robot inside the user's personal space.
        /// Moving away or passing beside the user stays allowed.
        /// </summary>
        bool HeadingTowardPlayer()
        {
            if (!motion.Ready || !motion.agent.hasPath) return false;
            Vector3 a = transform.position, b = motion.agent.steeringTarget, p = player.GroundPosition;
            a.y = b.y = p.y = 0;
            Vector3 v = b-a;
            if (v.sqrMagnitude < .0001f) return false;
            float t = Mathf.Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude);
            if (t <= .001f) return false; // closest point is where we stand: the move goes away from the user
            return Vector3.Distance(p,a+v*t) < settings.personalSpace+motion.agent.radius;
        }

        /// <summary>Side-step point (beside and slightly away from the user) on the side of the destination.</summary>
        public Vector3 SidestepPoint(Vector3 destination)
        {
            Vector3 toPlayer = player.GroundPosition-transform.position; toPlayer.y = 0;
            if (toPlayer.sqrMagnitude < .0001f) toPlayer = transform.forward;
            toPlayer.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up,toPlayer);
            Vector3 toDestination = destination-player.GroundPosition; toDestination.y = 0;
            if (Vector3.Dot(side,toDestination) < 0) side = -side;
            return transform.position+side*settings.bypassStep-toPlayer*settings.bypassStep*.35f;
        }
        // Aim far enough ahead on the circle that each NavMesh leg is long enough to keep a steady speed.
        int OrbitStride()
        {
            float chord = 2*settings.orbitRadius*Mathf.Sin(Mathf.PI/settings.orbitSamples);
            return Mathf.Max(1,Mathf.RoundToInt(settings.orbitMinLeg/Mathf.Max(.01f,chord)));
        }
        /// <summary>Advances the orbit; returns true when finished (normal acceleration is then restored).</summary>
        public bool TickOrbit()
        {
            bool done = TickOrbitInternal();
            if (done) motion.AccelerationOverride = 0;
            return done;
        }
        public void Success()
        {
            attention.End(); motion.Stop(true); lightController.Color = settings.successColor;
            lightController.Pulsing = true; audioController.Success(); stateMachine.Set(RobotMotionState.Success);
        }
        void Update()
        {
            if (animator != null && modelRoot.activeInHierarchy) animator.SetBool("Walk_Anim",motion.Moving);
            if (modelRoot.activeInHierarchy && player.Ready && player.DistanceTo(transform.position)<settings.safetyRadius+motion.agent.radius && HeadingTowardPlayer())
            {
                motion.Stop(true);
                if (Time.time-lastBlocked > BlockedGrace) blockedSince = Time.time;
                lastBlocked = Time.time;
            }
        }
    }
}
