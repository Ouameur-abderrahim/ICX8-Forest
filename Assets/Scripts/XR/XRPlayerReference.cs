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
        public static float FlatDistance(Vector3 a, Vector3 b)
        { a.y = b.y = 0; return Vector3.Distance(a,b); }
    }
}
