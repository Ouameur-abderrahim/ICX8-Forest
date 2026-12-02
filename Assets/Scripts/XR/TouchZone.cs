using UnityEngine;
using UnityEngine.EventSystems;

namespace ICX8.Forest
{
    /// <summary>
    /// One touch area of the on-screen gamepad (stick, look pad or button). Each zone follows a single finger,
    /// so several fingers can be used at the same time (move + look + run).
    /// </summary>
    public sealed class TouchZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public enum Kind { Stick, Look, Button }
        public Kind kind;
        public TouchGamepad owner;
        int pointer = int.MinValue;
        public bool Held => pointer != int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            pointer = e.pointerId;
            owner.ZoneDown(this,e);
        }
        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == pointer) owner.ZoneDrag(this,e);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            pointer = int.MinValue;
            owner.ZoneUp(this);
        }
        void OnDisable()
        {
            if (!Held) return;
            pointer = int.MinValue;
            if (owner != null) owner.ZoneUp(this);
        }
    }
}
