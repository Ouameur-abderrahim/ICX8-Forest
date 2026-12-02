using UnityEngine;
namespace ICX8.Forest
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CrossroadTrigger : MonoBehaviour
    {
        public ForestExperienceManager experience;
        public GuideWaypoint waypoint;
        void Reset() => GetComponent<BoxCollider>().isTrigger = true;
        void OnTriggerEnter(Collider other)
        {
            if (experience != null && other.GetComponentInParent<RobotGuideController>() == experience.robot)
                experience.NotifyCrossroad(waypoint);
        }
    }
}
