using UnityEngine;
using UnityEngine.EventSystems;

namespace BlackZone
{
    /// <summary>On-screen button that reports whether it is being held (for USE / restrain).</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }
        public void OnPointerDown(PointerEventData e) => IsHeld = true;
        public void OnPointerUp(PointerEventData e) => IsHeld = false;
        public void OnPointerExit(PointerEventData e) => IsHeld = false;
        void OnDisable() => IsHeld = false;
    }
}
