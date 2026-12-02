using UnityEngine;
namespace ICX8.Forest
{
    public sealed class RobotPlayerDetector : MonoBehaviour
    {
        public XRPlayerReference player;
        public ExperienceSettings settings;
        public Transform visualTarget;
        public float Distance => player.DistanceTo(transform.position);
        public bool Looking
        {
            get
            {
                Vector3 delta = (visualTarget != null ? visualTarget.position : transform.position)-player.HeadPosition;
                if (Vector3.Angle(player.Forward,delta) > settings.attentionAngle) return false;
                if (Physics.Raycast(player.HeadPosition,delta.normalized,out var hit,delta.magnitude,settings.sightMask,QueryTriggerInteraction.Ignore))
                    return hit.transform.IsChildOf(transform) || hit.transform == transform;
                return true;
            }
        }
    }
}
