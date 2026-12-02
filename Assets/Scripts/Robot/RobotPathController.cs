using UnityEngine;
using UnityEngine.AI;
namespace ICX8.Forest
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class RobotPathController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public NavMeshAgent agent;
        public bool PathFailed { get; private set; }
        public bool Ready => agent != null && agent.enabled && agent.isOnNavMesh;
        /// <summary>True when the agent reached its last destination (flat distance, or agent-reported remaining path).</summary>
        public bool Arrived => Ready && hasDestination && !agent.pathPending && !PathFailed &&
            (DestinationDistance<=agent.stoppingDistance+ArrivalTolerance ||
             (agent.hasPath && !float.IsInfinity(agent.remainingDistance) && agent.remainingDistance<=agent.stoppingDistance+ArrivalTolerance));
        const float ArrivalTolerance = .15f;
        public bool HasDestination => hasDestination;
        public float DestinationDistance => hasDestination ? XRPlayerReference.FlatDistance(transform.position,lastDestination) : 0;
        /// <summary>Corners of the path currently followed (empty when idle). Used to accept NavMesh detours as "on route".</summary>
        public Vector3[] CurrentCorners => Ready && agent.hasPath ? agent.path.corners : System.Array.Empty<Vector3>();
        public bool Moving => Ready && agent.velocity.sqrMagnitude > settings.movementThreshold*settings.movementThreshold;
        float requestedSpeed, nextRepath, noProgress;
        Vector3 previous;
        Vector3 lastDestination, lastRequest;
        bool hasDestination, hasRequest;
        const float SameTargetTolerance = .3f;
        void Awake()
        {
            agent = GetComponent<NavMeshAgent>(); agent.updateRotation = false;
            agent.speed = 0; agent.acceleration = settings.acceleration;
            agent.angularSpeed = settings.rotationSpeed; agent.stoppingDistance = settings.stoppingDistance;
            agent.autoBraking = true; agent.autoRepath = true; previous = transform.position;
        }
        /// <param name="brake">False for pass-through points (no deceleration to a stop at the destination).</param>
        public bool Go(Vector3 target,float speed, Vector3? avoidCenter = null, bool brake = true)
        {
            if (!Ready) { PathFailed = true; return false; }
            agent.autoBraking = brake;
            // Throttle re-pathing toward the same target only; a new target is always planned immediately.
            bool sameTarget = hasRequest && XRPlayerReference.FlatDistance(target,lastRequest) < SameTargetTolerance;
            if (sameTarget && Time.time < nextRepath && agent.hasPath && !PathFailed) { requestedSpeed = speed; return true; }
            lastRequest = target; hasRequest = true;
            nextRepath = Time.time + settings.repathInterval;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(target,out var hit,settings.sampleRadius,filter) ||
                !agent.CalculatePath(hit.position,path) || path.status != NavMeshPathStatus.PathComplete ||
                (avoidCenter.HasValue && !ClearsPlayer(path.corners,avoidCenter.Value)))
            { PathFailed = true; Stop(); return false; }
            PathFailed = false; lastDestination=hit.position; hasDestination=true;
            agent.SetPath(path); agent.isStopped = false; requestedSpeed = speed;
            return true;
        }
        bool ClearsPlayer(Vector3[] corners,Vector3 center)
        {
            for (int i=1;i<corners.Length;i++)
            {
                var a = corners[i-1]; var b = corners[i]; a.y = b.y = center.y = 0;
                var d = b-a; float t = d.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector3.Dot(center-a,d)/d.sqrMagnitude) : 0;
                if (Vector3.Distance(a+d*t,center) < settings.safetyRadius+agent.radius) return false;
            }
            return true;
        }
        public void Stop(bool immediate = false)
        {
            requestedSpeed = 0;
            if (Ready) agent.autoBraking = true; // always decelerate smoothly when asked to stop
            if (immediate && Ready) { agent.isStopped = true; agent.ResetPath(); agent.velocity = Vector3.zero; agent.speed = 0; nextRepath = 0; hasDestination=false; hasRequest=false; }
        }
        public void Retry() { PathFailed = false; noProgress = 0; nextRepath = 0; }
        /// <summary>Temporary acceleration override (e.g. orbit); 0 restores settings.acceleration.</summary>
        public float AccelerationOverride { get; set; }
        public bool Face(Vector3 point)
        {
            Vector3 d = point-transform.position; d.y = 0;
            if (d.sqrMagnitude < .0001f) return true;
            var target = Quaternion.LookRotation(d);
            transform.rotation = Quaternion.RotateTowards(transform.rotation,target,settings.rotationSpeed*Time.deltaTime);
            return Quaternion.Angle(transform.rotation,target) <= settings.turnTolerance;
        }
        float HeadingError(Vector3 point)
        {
            Vector3 d = point-transform.position; d.y = 0;
            return d.sqrMagnitude < .0001f ? 0 : Vector3.Angle(transform.forward,d);
        }
        void Update()
        {
            if (!Ready) return;
            float accel = AccelerationOverride > 0 ? AccelerationOverride : settings.acceleration;
            agent.acceleration = accel;
            agent.speed = Mathf.MoveTowards(agent.speed,requestedSpeed,accel*Time.deltaTime);
            if (requestedSpeed <= 0 && agent.speed < .01f) agent.isStopped = true;
            if (requestedSpeed > 0 && agent.hasPath)
            {
                // Turn in place only for large heading changes (clear intention); otherwise turn while walking.
                Face(agent.steeringTarget);
                bool facing = HeadingError(agent.steeringTarget) <= settings.turnInPlaceAngle;
                agent.isStopped = !facing;
                bool stalled = facing && !Arrived && Vector3.Distance(previous,transform.position)<settings.movementThreshold*Time.deltaTime;
                noProgress = stalled ? noProgress+Time.deltaTime : 0;
                if (noProgress > settings.stuckDelay) { PathFailed = true; Stop(); }
            }
            else noProgress = 0;
            previous = transform.position;
        }
    }
}
