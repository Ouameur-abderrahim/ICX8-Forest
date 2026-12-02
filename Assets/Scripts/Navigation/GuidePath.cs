using UnityEngine;
namespace ICX8.Forest
{
    public sealed class GuidePath : MonoBehaviour
    {
        public GuideWaypoint[] waypoints;
        public int Index { get; private set; }
        public GuideWaypoint Current => waypoints != null && Index < waypoints.Length ? waypoints[Index] : null;
        public GuideWaypoint Next => waypoints != null && Index+1 < waypoints.Length ? waypoints[Index+1] : null;
        public Vector3 SegmentStart { get; private set; }
        public void Begin(Vector3 start) { Index = 0; SegmentStart = start; }
        public void Join(Vector3 playerPosition, float clearance)
        {
            int nearest = 0; float best = float.MaxValue;
            for (int i=0;i<waypoints.Length;i++)
            {
                float d=XRPlayerReference.FlatDistance(playerPosition,waypoints[i].transform.position);
                if (d<best) { best=d; nearest=i; }
            }
            Index=nearest;
            while (Index<waypoints.Length-1 && XRPlayerReference.FlatDistance(playerPosition,Current.transform.position)<clearance) Index++;
            SegmentStart=playerPosition;
        }
        public void Advance() { if (Current != null) { SegmentStart = Current.transform.position; Index++; } }
        public float DistanceFromSegment(Vector3 p)
        {
            if (Current == null) return 0;
            Vector3 a = SegmentStart, b = Current.transform.position;
            a.y = b.y = p.y = 0;
            Vector3 v = b-a;
            float t = v.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude) : 0;
            return Vector3.Distance(p,a+v*t);
        }
    }
}
