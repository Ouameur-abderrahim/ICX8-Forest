using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// Box volume tested against the user's ground position (works with a headset without Rigidbody / collider).
    /// Used for the entry-room portal and the museum zone.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PlayerZone : MonoBehaviour
    {
        BoxCollider zone;
        void Awake() => zone = GetComponent<BoxCollider>();
        void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        public bool Contains(Vector3 groundPosition)
        {
            if (zone == null) zone = GetComponent<BoxCollider>();
            Vector3 p = transform.InverseTransformPoint(groundPosition)-zone.center;
            Vector3 half = zone.size*.5f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }

        // Only when selected, outline only: no blue layer over the terrain in the Scene view.
        void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider>(); if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix; Gizmos.color = new Color(.3f,.8f,1,.8f);
            Gizmos.DrawWireCube(box.center,box.size);
        }
    }
}
