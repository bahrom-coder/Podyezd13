using UnityEngine;
using UnityEngine.EventSystems;

namespace Podyezd13.MobileControls
{
    /// <summary>
    /// Touch drag zone for camera rotation on mobile/Android devices.
    /// </summary>
    public class TouchLookPanel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 _pendingDelta;
        private int _activePointerId = -1;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId == -1)
            {
                _activePointerId = eventData.pointerId;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == _activePointerId)
            {
                _pendingDelta += eventData.delta;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _activePointerId)
            {
                _activePointerId = -1;
            }
        }

        public Vector2 ConsumeDelta()
        {
            Vector2 delta = _pendingDelta;
            _pendingDelta = Vector2.zero;
            return delta;
        }

        private void OnDisable()
        {
            _pendingDelta = Vector2.zero;
            _activePointerId = -1;
        }
    }
}
