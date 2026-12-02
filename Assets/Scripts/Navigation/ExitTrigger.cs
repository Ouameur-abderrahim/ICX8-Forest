using UnityEngine;
namespace ICX8.Forest
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ExitTrigger : MonoBehaviour
    {
        public ForestExperienceManager experience;
        BoxCollider zone;
        void Awake() => zone = GetComponent<BoxCollider>();
        void Reset() => GetComponent<BoxCollider>().isTrigger = true;
        void Update()
        {
            // Also handles physical room-scale movement without a Rigidbody/collider on the HMD.
            if (experience == null || !experience.player.Ready) return;
            Vector3 p = transform.InverseTransformPoint(experience.player.GroundPosition)-zone.center;
            Vector3 half = zone.size*.5f;
            if (Mathf.Abs(p.x)<=half.x && Mathf.Abs(p.y)<=half.y && Mathf.Abs(p.z)<=half.z)
                experience.ReachExit();
        }
    }
}
