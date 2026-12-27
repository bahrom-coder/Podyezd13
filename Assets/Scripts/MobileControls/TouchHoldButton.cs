using UnityEngine;
using UnityEngine.EventSystems;
using Podyezd13.Player;

namespace Podyezd13.MobileControls
{
    /// <summary>
    /// Hold-to-sprint button for Android touch controls.
    /// </summary>
    public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private FirstPersonHorrorController player;

        public void Configure(FirstPersonHorrorController controller)
        {
            player = controller;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (player != null) player.SetTouchSprinting(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (player != null) player.SetTouchSprinting(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (player != null) player.SetTouchSprinting(false);
        }
    }
}
