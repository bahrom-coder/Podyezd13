using System.Collections.Generic;
using UnityEngine;
using Podyezd13.Player;

namespace Podyezd13.Game
{
    /// <summary>
    /// Controls all 10 physical Blender-modeled anomalies plus 4 procedural
    /// lighting/sign/camera anomalies so each floor loop feels tense and unpredictable.
    /// </summary>
    public class AnomalyController : MonoBehaviour
    {
        public enum AnomalyType
        {
            None = -1,
            ShadowStalker = 0,
            WatcherWindow = 1,
            RedCorruption = 2,
            WallEyes = 3,
            FloatingMail = 4,
            MannequinPeek = 5,
            CeilingCrawler = 6,
            BloodTrail = 7,
            BlockedChair = 8,
            DoorScratchMarks = 9,
            BlackoutLights = 10,
            WrongFloorSign = 11,
            ColdTiltCorridor = 12,
            FlickerPanic = 13
        }

        [SerializeField] private Transform anomaliesRoot;
        [SerializeField] private Light[] corridorLights;
        [SerializeField] private FirstPersonHorrorController playerController;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip flickerClip;

        private readonly Dictionary<AnomalyType, GameObject> _meshAnomalies = new();
        private readonly List<int> _shuffledDeck = new();
        private Color[] _defaultLightColors;
        private float[] _defaultLightIntensities;
        private Vector3 _mailStartPos;
        private bool _hasMailPos;
        private Transform _stalkerTransform;

        public AnomalyType ActiveAnomaly { get; private set; } = AnomalyType.None;
        public string CustomFloorOverrideText { get; private set; }
        public bool ForceRedFloorSign { get; private set; }

        public void Configure(
            Transform anomRoot,
            Light[] lights,
            FirstPersonHorrorController player,
            AudioSource sfx,
            AudioClip flickClip)
        {
            anomaliesRoot = anomRoot;
            corridorLights = lights;
            playerController = player;
            sfxSource = sfx;
            flickerClip = flickClip;
            CacheSceneData();
        }

        private void Awake()
        {
            CacheSceneData();
        }

        private void CacheSceneData()
        {
            _meshAnomalies.Clear();
            if (anomaliesRoot != null)
            {
                MapAnomaly("Anomaly_ShadowStalker", AnomalyType.ShadowStalker);
                MapAnomaly("Anomaly_WatcherWindow", AnomalyType.WatcherWindow);
                MapAnomaly("Anomaly_RedCorruption", AnomalyType.RedCorruption);
                MapAnomaly("Anomaly_WallEyes", AnomalyType.WallEyes);
                MapAnomaly("Anomaly_FloatingMail", AnomalyType.FloatingMail);
                MapAnomaly("Anomaly_MannequinPeek", AnomalyType.MannequinPeek);
                MapAnomaly("Anomaly_CeilingCrawler", AnomalyType.CeilingCrawler);
                MapAnomaly("Anomaly_BloodTrail", AnomalyType.BloodTrail);
                MapAnomaly("Anomaly_BlockedChair", AnomalyType.BlockedChair);
                MapAnomaly("Anomaly_DoorScratchMarks", AnomalyType.DoorScratchMarks);
            }

            if (_meshAnomalies.TryGetValue(AnomalyType.FloatingMail, out GameObject mailObj))
            {
                _mailStartPos = mailObj.transform.localPosition;
                _hasMailPos = true;
            }
            if (_meshAnomalies.TryGetValue(AnomalyType.ShadowStalker, out GameObject stalkerObj))
            {
                _stalkerTransform = stalkerObj.transform;
            }

            if (corridorLights != null && corridorLights.Length > 0)
            {
                _defaultLightColors = new Color[corridorLights.Length];
                _defaultLightIntensities = new float[corridorLights.Length];
                for (int i = 0; i < corridorLights.Length; i++)
                {
                    if (corridorLights[i] != null)
                    {
                        _defaultLightColors[i] = corridorLights[i].color;
                        _defaultLightIntensities[i] = corridorLights[i].intensity;
                    }
                }
            }
        }

        private void MapAnomaly(string childName, AnomalyType type)
        {
            Transform found = FindDeepChild(anomaliesRoot, childName);
            if (found != null)
            {
                _meshAnomalies[type] = found.gameObject;
            }
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform res = FindDeepChild(parent.GetChild(i), targetName);
                if (res != null) return res;
            }
            return null;
        }

        public void ClearAll()
        {
            ActiveAnomaly = AnomalyType.None;
            CustomFloorOverrideText = null;
            ForceRedFloorSign = false;

            foreach (var kv in _meshAnomalies)
            {
                if (kv.Value != null) kv.Value.SetActive(false);
            }

            if (corridorLights != null && _defaultLightColors != null)
            {
                for (int i = 0; i < corridorLights.Length; i++)
                {
                    if (corridorLights[i] == null) continue;
                    corridorLights[i].enabled = true;
                    corridorLights[i].color = _defaultLightColors[i];
                    corridorLights[i].intensity = _defaultLightIntensities[i];
                }
            }

            if (playerController != null)
            {
                playerController.SetCameraTilt(0f);
            }
        }

        public AnomalyType ActivateRandomAnomaly()
        {
            ClearAll();

            if (_shuffledDeck.Count == 0)
            {
                for (int i = 0; i <= 13; i++) _shuffledDeck.Add(i);
                for (int i = _shuffledDeck.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (_shuffledDeck[i], _shuffledDeck[j]) = (_shuffledDeck[j], _shuffledDeck[i]);
                }
            }

            int pick = _shuffledDeck[_shuffledDeck.Count - 1];
            _shuffledDeck.RemoveAt(_shuffledDeck.Count - 1);
            ActiveAnomaly = (AnomalyType)pick;

            if (_meshAnomalies.TryGetValue(ActiveAnomaly, out GameObject go) && go != null)
            {
                go.SetActive(true);
            }

            switch (ActiveAnomaly)
            {
                case AnomalyType.RedCorruption:
                    SetAllLights(new Color(1f, 0.08f, 0.08f), 1.45f, true);
                    break;
                case AnomalyType.BlackoutLights:
                    SetAllLights(Color.black, 0f, false);
                    if (sfxSource != null && flickerClip != null) sfxSource.PlayOneShot(flickerClip, 0.8f);
                    break;
                case AnomalyType.WrongFloorSign:
                    CustomFloorOverrideText = "13-QAVAT\nQOCH!";
                    ForceRedFloorSign = true;
                    break;
                case AnomalyType.ColdTiltCorridor:
                    SetAllLights(new Color(0.45f, 0.82f, 1f), 1.15f, true);
                    if (playerController != null) playerController.SetCameraTilt(5.5f);
                    break;
                case AnomalyType.FlickerPanic:
                    if (sfxSource != null && flickerClip != null) sfxSource.PlayOneShot(flickerClip, 0.7f);
                    break;
            }

            return ActiveAnomaly;
        }

        private void SetAllLights(Color color, float intensityMultiplier, bool enabledState)
        {
            if (corridorLights == null || _defaultLightIntensities == null) return;
            for (int i = 0; i < corridorLights.Length; i++)
            {
                if (corridorLights[i] == null) continue;
                corridorLights[i].enabled = enabledState;
                if (enabledState)
                {
                    corridorLights[i].color = color;
                    corridorLights[i].intensity = _defaultLightIntensities[i] * intensityMultiplier;
                }
            }
        }

        private void Update()
        {
            if (ActiveAnomaly == AnomalyType.FloatingMail && _hasMailPos &&
                _meshAnomalies.TryGetValue(AnomalyType.FloatingMail, out GameObject mailGo))
            {
                mailGo.transform.localPosition = _mailStartPos + new Vector3(0f, Mathf.Sin(Time.time * 2.2f) * 0.08f, 0f);
            }
            else if (ActiveAnomaly == AnomalyType.ShadowStalker && _stalkerTransform != null && playerController != null)
            {
                Vector3 dir = playerController.transform.position - _stalkerTransform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
                    _stalkerTransform.rotation = Quaternion.Slerp(_stalkerTransform.rotation, targetRot, Time.deltaTime * 1.5f);
                }
            }
            else if (ActiveAnomaly == AnomalyType.FlickerPanic && corridorLights != null)
            {
                float n = Mathf.PerlinNoise(Time.time * 18f, 3.1f);
                bool on = n > 0.42f;
                for (int i = 0; i < corridorLights.Length; i++)
                {
                    if (corridorLights[i] != null) corridorLights[i].enabled = on;
                }
            }
            else if (ActiveAnomaly == AnomalyType.None && corridorLights != null && corridorLights.Length > 2 && corridorLights[2] != null)
            {
                // Subtle eerie normal flicker on middle corridor lamp (Lamp_02)
                float pulse = Mathf.PerlinNoise(Time.time * 8f, 1.7f);
                corridorLights[2].intensity = _defaultLightIntensities != null && _defaultLightIntensities.Length > 2
                    ? _defaultLightIntensities[2] * (pulse < 0.14f ? 0.35f : 1f)
                    : 4.5f;
            }
        }
    }
}
