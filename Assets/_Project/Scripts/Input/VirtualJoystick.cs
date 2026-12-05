using UnityEngine;
using UnityEngine.EventSystems;

namespace BlackZone
{
    /// <summary>
    /// Floating virtual stick. The zone is a large invisible touch area; the stick base appears
    /// where the thumb lands. Multi-touch safe: each stick tracks its own pointer id.
    /// Works with both the Input System UI module and the legacy StandaloneInputModule.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Zone { get; set; }
        public RectTransform Base { get; set; }
        public RectTransform Knob { get; set; }
        /// <summary>Where the idle stick rests, as a fraction of the zone (0..1).</summary>
        public Vector2 RestFraction { get; set; } = new Vector2(0.3f, 0.3f);
        public float Radius { get; set; } = 110f;

        public Vector2 Value { get; private set; }
        public bool IsActive { get; private set; }
        public float Magnitude => Value.magnitude;

        int pointerId = int.MinValue;
        UnityEngine.UI.Image baseImage, knobImage;

        void Start()
        {
            baseImage = Base.GetComponent<UnityEngine.UI.Image>();
            knobImage = Knob.GetComponent<UnityEngine.UI.Image>();
            ResetStick();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (IsActive) return;
            pointerId = e.pointerId;
            IsActive = true;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Zone, e.position, e.pressEventCamera, out Vector2 local))
                Base.anchoredPosition = local;
            Knob.anchoredPosition = Vector2.zero;
            SetAlpha(0.9f);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!IsActive || e.pointerId != pointerId) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Zone, e.position, e.pressEventCamera, out Vector2 local)) return;
            Vector2 delta = Vector2.ClampMagnitude(local - Base.anchoredPosition, Radius);
            Knob.anchoredPosition = delta;
            Value = delta / Radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            ResetStick();
        }

        void OnDisable() => ResetStick();

        void ResetStick()
        {
            IsActive = false;
            pointerId = int.MinValue;
            Value = Vector2.zero;
            if (Base != null) Base.anchoredPosition = RestPosition();
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            SetAlpha(0.35f);
        }

        Vector2 RestPosition() =>
            Zone == null ? Vector2.zero : new Vector2(Zone.rect.width * (RestFraction.x - 0.5f), Zone.rect.height * (RestFraction.y - 0.5f));

        void LateUpdate()
        {
            // Keep the idle stick in place across resolution / orientation / safe-area changes.
            if (!IsActive && Base != null) Base.anchoredPosition = RestPosition();
        }

        void SetAlpha(float a)
        {
            if (baseImage != null) { var c = baseImage.color; c.a = a * 0.5f; baseImage.color = c; }
            if (knobImage != null) { var c = knobImage.color; c.a = a; knobImage.color = c; }
        }
    }
}
