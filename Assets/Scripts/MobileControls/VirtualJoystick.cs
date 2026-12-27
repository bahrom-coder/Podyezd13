using UnityEngine;
using UnityEngine.EventSystems;

namespace Podyezd13.MobileControls
{
    /// <summary>
    /// On-screen virtual joystick for Android movement.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private float handleRange = 65f;

        private Vector2 _direction;
        private Camera _uiCamera;

        public Vector2 Direction => _direction;

        public void Initialize(RectTransform bg, RectTransform knob, float range = 65f)
        {
            background = bg;
            handle = knob;
            handleRange = range;
        }

        private void Awake()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                _uiCamera = canvas.worldCamera;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (background == null || handle == null) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                background, eventData.position, _uiCamera, out Vector2 localPoint))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPoint, handleRange);
                handle.anchoredPosition = clamped;
                _direction = clamped / Mathf.Max(1f, handleRange);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _direction = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }

        private void OnDisable()
        {
            _direction = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }
    }
}
