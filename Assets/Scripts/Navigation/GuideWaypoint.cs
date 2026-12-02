using UnityEngine;
namespace ICX8.Forest
{
    public enum GuideWaypointType { Normal, SlowDown, Crossroad, AttentionPoint, Exit }
    public sealed class GuideWaypoint : MonoBehaviour
    {
        public GuideWaypointType type;
        [Min(.1f)] public float arrivalRadius = .6f;
        [Tooltip("Optional heading override at a junction.")]
        public Transform directionTarget;
    }
}
