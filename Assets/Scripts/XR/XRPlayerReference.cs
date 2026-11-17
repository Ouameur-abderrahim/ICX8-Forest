using UnityEngine;

namespace ICX8.Forest
{
    [DefaultExecutionOrder(-200)]
    public sealed class XRPlayerReference : MonoBehaviour
    {
        public ExperienceSettings settings;
        [Tooltip("Assign XR Origin here when XR is installed. Otherwise use the desktop rig.")]
        public Transform origin;
        public Camera headCamera;
        public bool projectHeadToGround = true;
        public Vector3 HeadPosition => headCamera != null ? headCamera.transform.position : origin.position;
        public Vector3 Forward => headCamera != null ? headCamera.transform.forward : origin.forward;
        public Vector3 GroundPosition
        {
            get
            {
                if (!projectHeadToGround || headCamera == null) return origin.position;
                var p = headCamera.transform.position;
                if (Physics.Raycast(p + Vector3.up * settings.groundProbeHeight, Vector3.down,
                    out var hit, settings.groundProbeDistance, settings.groundMask, QueryTriggerInteraction.Ignore))
                    return hit.point;
                return new Vector3(p.x, origin.position.y, p.z);
            }
        }
        public bool Ready => settings != null && origin != null && headCamera != null;
        void Awake() => Resolve();
        public void Resolve()
        {
            // Optional XROrigin discovery without a compile dependency on XR Core Utilities.
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (behaviour.GetType().FullName == "Unity.XR.CoreUtils.XROrigin")
                {
                    origin = behaviour.transform;
                    headCamera = behaviour.GetComponentInChildren<Camera>();
                    break;
                }
            if (headCamera == null) headCamera = Camera.main; // Centralized fallback only.
            if (origin == null && headCamera != null) origin = headCamera.transform.root;
        }
        public float DistanceTo(Vector3 point) => FlatDistance(GroundPosition, point);

        /// <summary>
        /// Moves the rig so that the user's ground position lands on <paramref name="ground"/> and the head looks toward <paramref name="yaw"/> (deg).
        /// Works for the desktop rig and for an XR Origin (rotation around the head, then translation).
        /// </summary>
        public void TeleportTo(Vector3 ground, float yaw)
        {
            if (!Ready) return;
            var body = origin.GetComponent<CharacterController>();
            bool bodyEnabled = body != null && body.enabled;
            if (body != null) body.enabled = false;
            Vector3 head = headCamera.transform.position;
            Vector3 forward = headCamera.transform.forward; forward.y = 0;
            float currentYaw = forward.sqrMagnitude > .0001f ? Quaternion.LookRotation(forward).eulerAngles.y : origin.eulerAngles.y;
            origin.RotateAround(head,Vector3.up,Mathf.DeltaAngle(currentYaw,yaw));
            Vector3 headNow = headCamera.transform.position;
            Vector3 offset = new Vector3(ground.x-headNow.x,0,ground.z-headNow.z);
            origin.position += offset;
            origin.position = new Vector3(origin.position.x,ground.y+.05f,origin.position.z);
            if (body != null) body.enabled = bodyEnabled;
            Physics.SyncTransforms();
        }
        public static float FlatDistance(Vector3 a, Vector3 b)
        { a.y = b.y = 0; return Vector3.Distance(a,b); }
    }
}
