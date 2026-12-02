using UnityEngine;
namespace ICX8.Forest
{
    public sealed class ExperienceGizmos : MonoBehaviour
    {
        public ForestExperienceManager experience;
        void OnDrawGizmos()
        {
            if (experience == null || experience.settings == null || !experience.settings.showGizmos) return;
            var points = experience.path != null ? experience.path.waypoints : null;
            if (points != null) for (int i=0;i<points.Length;i++)
            {
                if (points[i] == null) continue;
                Gizmos.color = points[i].type == GuideWaypointType.Crossroad ? Color.yellow : points[i].type == GuideWaypointType.Exit ? Color.green : Color.cyan;
                Gizmos.DrawWireSphere(points[i].transform.position,points[i].arrivalRadius);
                if (i>0 && points[i-1]!=null) Gizmos.DrawLine(points[i-1].transform.position,points[i].transform.position);
            }
            if (experience.robot != null)
            {
                Gizmos.color=Color.green; Gizmos.DrawWireSphere(experience.robot.transform.position,experience.settings.resumeDistance);
                Gizmos.color=Color.red; Gizmos.DrawWireSphere(experience.robot.transform.position,experience.settings.stopDistance);
            }
        }
    }
}
