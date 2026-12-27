using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Podyezd13.Player;

namespace Podyezd13.Game
{
    /// <summary>
    /// Core Exit-8 style loop manager for Podyezd #13 (Floors 9 down to 0).
    /// </summary>
    public class HorrorGameManager : MonoBehaviour
    {
        [Header("Floor Progression")]
        [SerializeField] private int startFloor = 9;
        [SerializeField] private int targetFloor = 0;

        [Header("References")]
        [SerializeField] private FirstPersonHorrorController player;
        [SerializeField] private AnomalyController anomalyController;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform spawnLookTarget;
        [SerializeField] private Text worldFloorSignText;

        [Header("UI")]
        [SerializeField] private Text hudFloorText;
        [SerializeField] private Text hudStatusText;
        [SerializeField] private Image screenFadeOverlay;
        [SerializeField] private GameObject startPanel;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Text victorySummaryText;

        [Header("Audio")]
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip floorClearClip;
        [SerializeField] private AudioClip anomalyStingClip;

        private int _currentFloor;
        private int _mistakes;
        private int _consecutiveNormals;
        private float _runStartTime;
        private bool _hasEnteredCorridor;
        private bool _currentHasAnomaly;
        private bool _isTransitioning;
        private bool _isPlaying;
        private Coroutine _statusClearRoutine;

        public void Configure(
            FirstPersonHorrorController playerCtrl,
            AnomalyController anomCtrl,
            Transform spawn,
            Transform lookTarget,
            Text worldSign,
            Text hudFloor,
            Text hudStatus,
            Image fadeOverlay,
            GameObject startOverlay,
            GameObject victoryOverlay,
            Text victorySummary,
            AudioSource ambient,
            AudioSource sfx,
            AudioClip clearClip,
            AudioClip stingClip)
        {
            player = playerCtrl;
            anomalyController = anomCtrl;
            spawnPoint = spawn;
            spawnLookTarget = lookTarget;
            worldFloorSignText = worldSign;
            hudFloorText = hudFloor;
            hudStatusText = hudStatus;
            screenFadeOverlay = fadeOverlay;
            startPanel = startOverlay;
            victoryPanel = victoryOverlay;
            victorySummaryText = victorySummary;
            ambientSource = ambient;
            sfxSource = sfx;
            floorClearClip = clearClip;
            anomalyStingClip = stingClip;
        }

        private void Start()
        {
            _currentFloor = startFloor;
            if (startPanel != null) startPanel.SetActive(true);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (hudStatusText != null) hudStatusText.text = "";
            if (screenFadeOverlay != null) SetOverlayAlpha(0f, Color.black);

            SetupFloor(firstFloor: true);
            if (player != null) player.SetGameplayActive(false);
        }

        public void StartGame()
        {
            _mistakes = 0;
            _currentFloor = startFloor;
            _consecutiveNormals = 0;
            _runStartTime = Time.time;
            _isPlaying = true;

            if (startPanel != null) startPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (ambientSource != null && !ambientSource.isPlaying) ambientSource.Play();

            SetupFloor(firstFloor: true);
            if (player != null) player.SetGameplayActive(true);
            ShowTemporaryStatus("9-qavat. Atrofni eslab qoling va pastga tushing.", 4f);
        }

        public void OnZoneTriggered(TriggerKind kind)
        {
            if (!_isPlaying || _isTransitioning) return;

            if (kind == TriggerKind.CorridorEntered)
            {
                _hasEnteredCorridor = true;
                return;
            }

            if (kind == TriggerKind.ReturnBack && !_hasEnteredCorridor)
            {
                return;
            }

            bool choseBack = (kind == TriggerKind.ReturnBack);
            bool correct = (choseBack == _currentHasAnomaly);

            StartCoroutine(HandleFloorTransitionRoutine(correct));
        }

        private IEnumerator HandleFloorTransitionRoutine(bool correct)
        {
            _isTransitioning = true;

            if (correct)
            {
                _currentFloor--;
                if (sfxSource != null && floorClearClip != null) sfxSource.PlayOneShot(floorClearClip, 0.75f);

                if (_currentFloor <= targetFloor)
                {
                    yield return FadeRoutine(0f, 1f, 0.45f, Color.black);
                    ShowVictory();
                    _isTransitioning = false;
                    yield break;
                }

                ShowTemporaryStatus($"To'g'ri! {_currentFloor}-qavatga o'tdingiz.", 2.6f);
                yield return FadeRoutine(0f, 1f, 0.25f, Color.black);
                SetupFloor(firstFloor: false);
                yield return FadeRoutine(1f, 0f, 0.30f, Color.black);
            }
            else
            {
                _mistakes++;
                if (sfxSource != null && anomalyStingClip != null) sfxSource.PlayOneShot(anomalyStingClip, 0.95f);
                if (player != null) player.TriggerShake(0.55f, 0.08f);

                ShowTemporaryStatus("XATO! Qaytadan 9-qavatga...", 3.5f);
                yield return FadeRoutine(0f, 0.85f, 0.14f, new Color(0.55f, 0.02f, 0.02f));
                yield return FadeRoutine(0.85f, 1f, 0.35f, Color.black);
                _currentFloor = startFloor;
                SetupFloor(firstFloor: true);
                yield return FadeRoutine(1f, 0f, 0.40f, Color.black);
            }

            _isTransitioning = false;
        }

        private void SetupFloor(bool firstFloor)
        {
            _hasEnteredCorridor = false;

            if (firstFloor)
            {
                _currentHasAnomaly = false;
                _consecutiveNormals = 1;
                if (anomalyController != null) anomalyController.ClearAll();
            }
            else
            {
                bool spawnAnomaly = (_consecutiveNormals >= 2) || (Random.value < 0.62f);
                _currentHasAnomaly = spawnAnomaly;

                if (spawnAnomaly)
                {
                    _consecutiveNormals = 0;
                    if (anomalyController != null) anomalyController.ActivateRandomAnomaly();
                }
                else
                {
                    _consecutiveNormals++;
                    if (anomalyController != null) anomalyController.ClearAll();
                }
            }

            TeleportPlayerToSpawn();
            UpdateFloorTexts();
        }

        private void TeleportPlayerToSpawn()
        {
            if (player == null || spawnPoint == null) return;

            float yaw = 180f;
            if (spawnLookTarget != null)
            {
                Vector3 flatDir = spawnLookTarget.position - spawnPoint.position;
                flatDir.y = 0f;
                if (flatDir.sqrMagnitude > 0.001f)
                {
                    yaw = Quaternion.LookRotation(flatDir.normalized).eulerAngles.y;
                }
            }

            player.TeleportTo(spawnPoint.position, yaw, 8f);
        }

        private void UpdateFloorTexts()
        {
            if (hudFloorText != null)
            {
                hudFloorText.text = $"{_currentFloor}-QAVAT  (Maqsad: {targetFloor})";
            }

            if (worldFloorSignText != null)
            {
                if (anomalyController != null && !string.IsNullOrEmpty(anomalyController.CustomFloorOverrideText))
                {
                    worldFloorSignText.text = anomalyController.CustomFloorOverrideText;
                    worldFloorSignText.color = anomalyController.ForceRedFloorSign
                        ? new Color(0.95f, 0.12f, 0.12f)
                        : new Color(0.90f, 0.90f, 0.85f);
                }
                else
                {
                    worldFloorSignText.text = $"{_currentFloor}-QAVAT";
                    worldFloorSignText.color = new Color(0.90f, 0.90f, 0.85f);
                }
            }
        }

        private void ShowVictory()
        {
            _isPlaying = false;
            if (player != null) player.SetGameplayActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(true);

            float elapsed = Time.time - _runStartTime;
            int mins = Mathf.FloorToInt(elapsed / 60f);
            int secs = Mathf.FloorToInt(elapsed % 60f);

            if (victorySummaryText != null)
            {
                victorySummaryText.text =
                    $"Siz 0-qavatga yetib keldingiz va Podyezd #13 dan tirik chiqdingiz!\n\n" +
                    $"Ketgan vaqt: {mins:00}:{secs:00}\n" +
                    $"Xatolar soni: {_mistakes}";
            }
            SetOverlayAlpha(0f, Color.black);
        }

        private void ShowTemporaryStatus(string message, float duration)
        {
            if (hudStatusText == null) return;
            if (_statusClearRoutine != null) StopCoroutine(_statusClearRoutine);
            _statusClearRoutine = StartCoroutine(ClearStatusAfter(message, duration));
        }

        private IEnumerator ClearStatusAfter(string msg, float seconds)
        {
            hudStatusText.text = msg;
            yield return new WaitForSeconds(seconds);
            hudStatusText.text = "";
        }

        private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration, Color baseColor)
        {
            if (screenFadeOverlay == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float a = Mathf.Lerp(fromAlpha, toAlpha, t / Mathf.Max(0.01f, duration));
                SetOverlayAlpha(a, baseColor);
                yield return null;
            }
            SetOverlayAlpha(toAlpha, baseColor);
        }

        private void SetOverlayAlpha(float alpha, Color c)
        {
            if (screenFadeOverlay == null) return;
            c.a = alpha;
            screenFadeOverlay.color = c;
        }
    }
}
