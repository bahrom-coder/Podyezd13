using UnityEngine;
using Podyezd13.Player;

namespace Podyezd13.Game
{
    public enum TriggerKind
    {
        CorridorEntered,
        ExitDown,
        ReturnBack
    }

    /// <summary>
    /// Detects player reaching the corridor entrance, exit stairs, or upper return stairs.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FloorTriggerZone : MonoBehaviour
    {
        [SerializeField] private TriggerKind kind;
        [SerializeField] private HorrorGameManager gameManager;

        public void Configure(TriggerKind triggerKind, HorrorGameManager manager)
        {
            kind = triggerKind;
            gameManager = manager;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (gameManager == null) return;
            if (other.GetComponent<FirstPersonHorrorController>() != null || other.CompareTag("Player"))
            {
                gameManager.OnZoneTriggered(kind);
            }
        }
    }
}
