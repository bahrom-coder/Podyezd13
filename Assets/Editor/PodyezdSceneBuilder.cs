using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Podyezd13.Game;
using Podyezd13.MobileControls;
using Podyezd13.Player;

namespace Podyezd13.Editor
{
    /// <summary>
    /// Automatically imports Blender FBX models, creates URP PBR materials,
    /// places lighting, triggers, player controller, and PC+Android UI into Podyezd13.unity.
    /// </summary>
    public static class PodyezdSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Podyezd13.unity";
        private const string BaseFbxPath = "Assets/Models/Podyezd_Base.fbx";
        private const string AnomFbxPath = "Assets/Models/Podyezd_Anomalies.fbx";
        private const string FontPath = "Assets/Fonts/LiberationSans-Bold.ttf";

        public static void BuildFromBatchMode()
        {
            BuildSceneInternal(interactiveDialog: false);
        }

        [MenuItem("Podyezd13/Build Complete Horror Scene")]
        public static void BuildFromMenu()
        {
            BuildSceneInternal(interactiveDialog: true);
        }

        private static void BuildSceneInternal(bool interactiveDialog)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureProjectSettings();
            Dictionary<string, Material> matMap = BuildUrpMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Night lighting & fog
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.040f, 0.048f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.015f, 0.018f, 0.022f);
            RenderSettings.fogDensity = 0.07f;

            // Load and instantiate Blender FBX prefabs
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseFbxPath);
            GameObject anomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnomFbxPath);
            if (basePrefab == null || anomPrefab == null)
            {
                Debug.LogError("[Podyezd13] Missing FBX models in Assets/Models/");
                return;
            }

            GameObject baseInstance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            baseInstance.name = "Podyezd_Base";
            baseInstance.transform.position = Vector3.zero;

            GameObject anomInstance = (GameObject)PrefabUtility.InstantiatePrefab(anomPrefab);
            anomInstance.name = "Podyezd_Anomalies";
            anomInstance.transform.position = Vector3.zero;

            ApplyMaterialsAndColliders(baseInstance, matMap, addColliders: true);
            ApplyMaterialsAndColliders(anomInstance, matMap, addColliders: false);

            // Add collider to BlockedChair anomaly so it physically blocks the corridor
            Transform chairTr = FindDeepChild(anomInstance.transform, "Anomaly_BlockedChair");
            if (chairTr != null)
            {
                foreach (MeshFilter mf in chairTr.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.gameObject.GetComponent<BoxCollider>() == null)
                    {
                        mf.gameObject.AddComponent<BoxCollider>();
                    }
                }
            }

            // Extract alignment markers exported from Blender
            Transform mSpawn = FindDeepChild(baseInstance.transform, "Marker_PlayerSpawn");
            Transform mLook = FindDeepChild(baseInstance.transform, "Marker_SpawnLookTarget");
            Transform mEntered = FindDeepChild(baseInstance.transform, "Marker_CorridorEntered");
            Transform mReturn = FindDeepChild(baseInstance.transform, "Marker_ReturnTrigger");
            Transform mExit = FindDeepChild(baseInstance.transform, "Marker_ExitTrigger");
            Transform mSign = FindDeepChild(baseInstance.transform, "Marker_FloorSign");
            Transform mSignLook = FindDeepChild(baseInstance.transform, "Marker_FloorSignLook");
            Debug.Log($"[Podyezd13] Markers found -> spawn:{mSpawn != null} look:{mLook != null} enter:{mEntered != null} return:{mReturn != null} exit:{mExit != null} sign:{mSign != null}");

            // Create Spawn point slightly elevated for CharacterController
            GameObject spawnGo = new GameObject("SpawnPoint");
            spawnGo.transform.position = (mSpawn != null ? mSpawn.position : new Vector3(-0.4f, 2.45f, 6.2f)) + Vector3.up * 0.92f;
            GameObject lookTargetGo = new GameObject("SpawnLookTarget");
            lookTargetGo.transform.position = (mLook != null ? mLook.position : new Vector3(-0.4f, 1.55f, 2.2f));

            // Ceiling URP Lights
            Light[] corridorLights = CreateCorridorLights(baseInstance.transform);

            // Audio Clips
            AudioClip ambClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ambience_hum.wav");
            AudioClip stepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/footstep_concrete.wav");
            AudioClip clearClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/floor_clear.wav");
            AudioClip stingClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/anomaly_sting.wav");
            AudioClip flickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/lamp_flicker.wav");

            // Player Setup
            FirstPersonHorrorController playerCtrl = CreatePlayer(spawnGo.transform.position, stepClip, out GameObject playerGo);

            // Font
            Font uiFont = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // World-Space Floor Sign
            Text worldSignText = CreateWorldFloorSign(mSign, mSignLook, uiFont);

            // Game Manager & Anomaly Controller
            GameObject gmGo = new GameObject("HorrorGameManager");
            HorrorGameManager gm = gmGo.AddComponent<HorrorGameManager>();
            AnomalyController anomCtrl = gmGo.AddComponent<AnomalyController>();

            AudioSource ambientSrc = gmGo.AddComponent<AudioSource>();
            ambientSrc.clip = ambClip;
            ambientSrc.loop = true;
            ambientSrc.volume = 0.35f;
            ambientSrc.playOnAwake = false;

            AudioSource sfxSrc = gmGo.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;

            anomCtrl.Configure(anomInstance.transform, corridorLights, playerCtrl, sfxSrc, flickClip);

            // Trigger Zones
            CreateTriggerZone("Trigger_CorridorEntered", mEntered, new Vector3(3.6f, 3.0f, 1.8f), TriggerKind.CorridorEntered, gm);
            CreateTriggerZone("Trigger_ReturnBack", mReturn, new Vector3(3.4f, 3.0f, 1.8f), TriggerKind.ReturnBack, gm);
            CreateTriggerZone("Trigger_ExitDown", mExit, new Vector3(3.4f, 3.0f, 2.2f), TriggerKind.ExitDown, gm);

            // UI Canvas (HUD + Touch Controls + Start/Victory Panels)
            BuildGameUI(
                uiFont,
                playerCtrl,
                gm,
                out Text hudFloor,
                out Text hudStatus,
                out Image fadeOverlay,
                out GameObject startPanel,
                out GameObject victoryPanel,
                out Text victorySummary);

            gm.Configure(
                playerCtrl,
                anomCtrl,
                spawnGo.transform,
                lookTargetGo.transform,
                worldSignText,
                hudFloor,
                hudStatus,
                fadeOverlay,
                startPanel,
                victoryPanel,
                victorySummary,
                ambientSrc,
                sfxSrc,
                clearClip,
                stingClip);

            // EventSystem using InputSystemUIInputModule
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Hide all anomalies initially in scene (AnomalyController will enable dynamically)
            foreach (Transform child in anomInstance.transform)
            {
                if (child.name.StartsWith("Anomaly_"))
                {
                    child.gameObject.SetActive(false);
                }
            }

            // Ensure Scenes folder and Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            Debug.Log("[Podyezd13] Scene built and saved successfully at " + ScenePath);
            if (interactiveDialog)
            {
                EditorUtility.DisplayDialog("Podyezd #13", "Horror sahna muvaffaqiyatli yig'ildi! Play tugmasini bosing.", "OK");
            }
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.productName = "Podyezd 13";
            PlayerSettings.companyName = "UzIndie";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.uzindie.podyezd13");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            var map = new Dictionary<string, Material>();

            Material MakeMat(string matName, string texName, Color color, float metallic = 0f, float smoothness = 0.25f, Color? emission = null)
            {
                string path = $"Assets/Materials/{matName}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, path);
                }
                else
                {
                    mat.shader = urpLit;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

                if (!string.IsNullOrEmpty(texName))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Textures/{texName}");
                    if (tex != null)
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                    }
                }

                if (emission.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
                }

                EditorUtility.SetDirty(mat);
                map[matName] = mat;
                return mat;
            }

            MakeMat("Mat_ConcreteFloor", "tex_concrete_floor.png", Color.white, 0f, 0.16f);
            MakeMat("Mat_StairConcrete", "tex_concrete_floor.png", new Color(0.95f, 0.95f, 0.95f), 0f, 0.14f);
            MakeMat("Mat_WallPlaster", "tex_wall_plaster.png", Color.white, 0f, 0.10f);
            MakeMat("Mat_Ceiling", "tex_wall_plaster.png", new Color(0.85f, 0.85f, 0.85f), 0f, 0.08f);
            MakeMat("Mat_WallGreenPaint", "tex_wall_green.png", Color.white, 0f, 0.45f);
            MakeMat("Mat_Skirting", null, new Color(0.08f, 0.14f, 0.12f), 0f, 0.35f);
            MakeMat("Mat_RustedMetal", "tex_rust_metal.png", Color.white, 0.65f, 0.45f);
            MakeMat("Mat_DoorSteel", "tex_rust_metal.png", new Color(0.88f, 0.92f, 0.95f), 0.72f, 0.52f);
            MakeMat("Mat_DoorDark", "tex_door_wood.png", Color.white, 0f, 0.32f);
            MakeMat("Mat_Brass", null, new Color(0.72f, 0.54f, 0.22f), 0.88f, 0.65f);
            MakeMat("Mat_LampGlow", null, new Color(1f, 0.92f, 0.70f), 0f, 0.8f, new Color(1f, 0.86f, 0.55f) * 2.5f);
            MakeMat("Mat_NightGlass", null, new Color(0.02f, 0.03f, 0.05f), 0.1f, 0.85f, new Color(0.02f, 0.04f, 0.08f));
            MakeMat("Mat_NoticePaper", "tex_notice_uz.png", Color.white, 0f, 0.12f);
            MakeMat("Mat_RedWarning", null, new Color(0.55f, 0.08f, 0.08f), 0f, 0.4f);

            // Anomaly materials
            MakeMat("Mat_ShadowEntity", null, new Color(0.015f, 0.015f, 0.018f), 0f, 0.05f);
            MakeMat("Mat_EntityEyeGlow", null, Color.white, 0f, 0.9f, new Color(0.95f, 0.98f, 1f) * 3.5f);
            MakeMat("Mat_BloodGloss", null, new Color(0.32f, 0.01f, 0.01f), 0f, 0.88f);
            MakeMat("Mat_RedLampGlow", null, new Color(0.95f, 0.08f, 0.08f), 0f, 0.8f, new Color(1f, 0.05f, 0.05f) * 3.2f);
            MakeMat("Mat_PaleSkin", null, new Color(0.62f, 0.59f, 0.55f), 0f, 0.35f);
            MakeMat("Mat_EyeballWhite", null, new Color(0.88f, 0.86f, 0.82f), 0f, 0.75f);
            MakeMat("Mat_EyeballPupil", null, new Color(0.02f, 0.01f, 0.01f), 0f, 0.85f);
            MakeMat("Mat_OldEnvelope", null, new Color(0.75f, 0.70f, 0.58f), 0f, 0.15f);
            MakeMat("Mat_OldChairWood", "tex_door_wood.png", new Color(0.85f, 0.75f, 0.65f), 0f, 0.25f);

            return map;
        }

        private static void ApplyMaterialsAndColliders(GameObject root, Dictionary<string, Material> matMap, bool addColliders)
        {
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] shared = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "");
                    if (matMap.TryGetValue(cleanName, out Material urpMat))
                    {
                        shared[i] = urpMat;
                        changed = true;
                    }
                }
                if (changed) mr.sharedMaterials = shared;

                if (addColliders && mr.gameObject.GetComponent<Collider>() == null)
                {
                    mr.gameObject.AddComponent<MeshCollider>();
                }
            }
        }

        private static Light[] CreateCorridorLights(Transform baseRoot)
        {
            string[] markerNames = { "Marker_Lamp_Entry", "Marker_Lamp_01", "Marker_Lamp_02", "Marker_Lamp_03", "Marker_Lamp_Exit" };
            var lights = new Light[markerNames.Length];

            GameObject lightsParent = new GameObject("CorridorLights");
            for (int i = 0; i < markerNames.Length; i++)
            {
                Transform marker = FindDeepChild(baseRoot, markerNames[i]);
                GameObject lgo = new GameObject($"PointLight_{markerNames[i]}");
                lgo.transform.SetParent(lightsParent.transform, false);
                lgo.transform.position = marker != null ? marker.position : new Vector3(i * 3f, 2.75f, 0f);

                Light l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 8.0f;
                l.intensity = (i == 2) ? 4.8f : 6.2f;
                l.color = new Color(1.0f, 0.87f, 0.62f);
                // Soft shadows on 3 central hallway lamps; none on Entry/Exit for mobile performance
                l.shadows = (i >= 1 && i <= 3) ? LightShadows.Soft : LightShadows.None;
                lights[i] = l;
            }
            return lights;
        }

        private static FirstPersonHorrorController CreatePlayer(Vector3 spawnPos, AudioClip stepClip, out GameObject playerGo)
        {
            playerGo = new GameObject("Player");
            playerGo.tag = "Player";
            playerGo.transform.position = spawnPos;

            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.72f;
            cc.radius = 0.30f;
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 52f;
            cc.center = Vector3.zero;

            GameObject pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.68f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivotGo.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 68f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // Flashlight attached to camera
            GameObject flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0.14f, -0.10f, 0.15f);
            Light flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.range = 18f;
            flash.spotAngle = 46f;
            flash.innerSpotAngle = 24f;
            flash.intensity = 18f;
            flash.color = new Color(1.0f, 0.96f, 0.88f);
            flash.shadows = LightShadows.Soft;

            AudioSource stepSrc = playerGo.AddComponent<AudioSource>();
            stepSrc.playOnAwake = false;
            stepSrc.spatialBlend = 0f;

            FirstPersonHorrorController ctrl = playerGo.AddComponent<FirstPersonHorrorController>();
            ctrl.Configure(pivotGo.transform, flash, stepSrc, stepClip, null, null, null);
            return ctrl;
        }

        private static Text CreateWorldFloorSign(Transform mSign, Transform mSignLook, Font uiFont)
        {
            GameObject canvasGo = new GameObject("FloorSignCanvas");
            Vector3 pos = mSign != null ? mSign.position : new Vector3(-1.90f, 1.95f, 1.35f);
            Vector3 look = mSignLook != null ? mSignLook.position : new Vector3(0f, 1.95f, 1.35f);
            canvasGo.transform.position = pos;
            Vector3 dir = (pos - look).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                canvasGo.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
            canvasGo.transform.localScale = Vector3.one * 0.0012f;

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 280f);

            GameObject txtGo = new GameObject("FloorSignText");
            txtGo.transform.SetParent(canvasGo.transform, false);
            Text txt = txtGo.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = "9-QAVAT";
            txt.fontSize = 84;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.92f, 0.90f, 0.82f);

            RectTransform trt = txt.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            return txt;
        }

        private static void CreateTriggerZone(string goName, Transform marker, Vector3 boxSize, TriggerKind kind, HorrorGameManager gm)
        {
            GameObject go = new GameObject(goName);
            go.transform.position = marker != null ? marker.position : Vector3.zero;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = boxSize;
            FloorTriggerZone zone = go.AddComponent<FloorTriggerZone>();
            zone.Configure(kind, gm);
        }

        private static void BuildGameUI(
            Font uiFont,
            FirstPersonHorrorController playerCtrl,
            HorrorGameManager gm,
            out Text hudFloor,
            out Text hudStatus,
            out Image fadeOverlay,
            out GameObject startPanel,
            out GameObject victoryPanel,
            out Text victorySummary)
        {
            GameObject canvasGo = new GameObject("GameUI_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 1. Mobile Touch Controls Root (must sit behind Start/Victory modals)
            GameObject mobileRoot = new GameObject("MobileTouchControls");
            mobileRoot.transform.SetParent(canvasGo.transform, false);
            StretchFull(mobileRoot.AddComponent<RectTransform>());

            // Right half touch look panel
            GameObject lookGo = new GameObject("TouchLookZone");
            lookGo.transform.SetParent(mobileRoot.transform, false);
            RectTransform lookRt = lookGo.AddComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.45f, 0f);
            lookRt.anchorMax = new Vector2(1f, 1f);
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            Image lookImg = lookGo.AddComponent<Image>();
            lookImg.color = new Color(0f, 0f, 0f, 0f);
            TouchLookPanel touchLook = lookGo.AddComponent<TouchLookPanel>();

            // Left bottom virtual joystick
            GameObject joyBgGo = new GameObject("VirtualJoystick");
            joyBgGo.transform.SetParent(mobileRoot.transform, false);
            RectTransform joyBgRt = joyBgGo.AddComponent<RectTransform>();
            joyBgRt.anchorMin = new Vector2(0f, 0f);
            joyBgRt.anchorMax = new Vector2(0f, 0f);
            joyBgRt.pivot = new Vector2(0.5f, 0.5f);
            joyBgRt.anchoredPosition = new Vector2(210f, 210f);
            joyBgRt.sizeDelta = new Vector2(220f, 220f);
            Image joyBgImg = joyBgGo.AddComponent<Image>();
            joyBgImg.color = new Color(1f, 1f, 1f, 0.16f);

            GameObject joyHandleGo = new GameObject("Handle");
            joyHandleGo.transform.SetParent(joyBgGo.transform, false);
            RectTransform joyHandleRt = joyHandleGo.AddComponent<RectTransform>();
            joyHandleRt.sizeDelta = new Vector2(96f, 96f);
            Image joyHandleImg = joyHandleGo.AddComponent<Image>();
            joyHandleImg.color = new Color(1f, 1f, 1f, 0.45f);

            VirtualJoystick joystick = joyBgGo.AddComponent<VirtualJoystick>();
            joystick.Initialize(joyBgRt, joyHandleRt, 75f);

            // Mobile Flashlight & Sprint buttons (bottom right)
            Button flashBtn = CreateButton("Btn_Flashlight", mobileRoot.transform, uiFont, "FONAR",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-170f, 160f), new Vector2(210f, 95f),
                new Color(0.18f, 0.22f, 0.26f, 0.72f));
            UnityEventTools.AddPersistentListener(flashBtn.onClick, playerCtrl.ToggleFlashlight);

            Button sprintBtn = CreateButton("Btn_Sprint", mobileRoot.transform, uiFont, "YUGURISH",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-170f, 285f), new Vector2(210f, 95f),
                new Color(0.28f, 0.16f, 0.16f, 0.72f));
            TouchHoldButton holdSprint = sprintBtn.gameObject.AddComponent<TouchHoldButton>();
            holdSprint.Configure(playerCtrl);

            // Wire mobile controls into player controller
            playerCtrl.Configure(
                playerCtrl.CameraTransform,
                playerCtrl.GetComponentInChildren<Light>(),
                playerCtrl.GetComponent<AudioSource>(),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/footstep_concrete.wav"),
                joystick,
                touchLook,
                mobileRoot);

            // 2. Center subtle crosshair
            GameObject crossGo = new GameObject("Crosshair");
            crossGo.transform.SetParent(canvasGo.transform, false);
            RectTransform crossRt = crossGo.AddComponent<RectTransform>();
            crossRt.sizeDelta = new Vector2(8f, 8f);
            Image crossImg = crossGo.AddComponent<Image>();
            crossImg.color = new Color(1f, 1f, 1f, 0.45f);
            crossImg.raycastTarget = false;

            // 3. Top-left Floor HUD & PC Hints
            hudFloor = CreateHudText("HUD_Floor", canvasGo.transform, uiFont, "9-QAVAT  (Maqsad: 0)", 36,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -32f), new Vector2(540f, 60f), TextAnchor.MiddleLeft);

            CreateHudText("HUD_ControlsHint", canvasGo.transform, uiFont,
                "WASD: Yurish | Shift: Yugurish | F: Fonar | M: Mobil tugmalar", 20,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -86f), new Vector2(760f, 40f),
                TextAnchor.MiddleLeft, new Color(0.75f, 0.75f, 0.75f, 0.65f));

            // 4. Top-center Status Toast
            hudStatus = CreateHudText("HUD_Status", canvasGo.transform, uiFont, "", 32,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1100f, 65f),
                TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.65f));

            // 5. Screen Fade / Jumpscare Flash Overlay
            GameObject fadeGo = new GameObject("ScreenFadeOverlay");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            StretchFull(fadeGo.AddComponent<RectTransform>());
            fadeOverlay = fadeGo.AddComponent<Image>();
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.raycastTarget = false;

            // 6. Start Screen Overlay
            startPanel = CreateModalPanel("StartPanel", canvasGo.transform, new Color(0.03f, 0.03f, 0.04f, 0.90f));
            CreateHudText("StartTitle", startPanel.transform, uiFont, "PODYEZD #13", 82,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1100f, 120f),
                TextAnchor.MiddleCenter, new Color(0.86f, 0.16f, 0.16f));

            CreateHudText("StartDesc", startPanel.transform, uiFont,
                "9-qavatdan 0-qavatga xatosiz tushing.\n\n" +
                "• Atrofni diqqat bilan tekshiring.\n" +
                "• G'alati anomaliya ko'rsangiz — ORQAGA qaytib yuqoriga chiqing!\n" +
                "• Hammasi oddiy bo'lsa — PASTGA tushavering.", 32,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1200f, 280f),
                TextAnchor.MiddleCenter, new Color(0.88f, 0.87f, 0.82f));

            Button startBtn = CreateButton("Btn_StartGame", startPanel.transform, uiFont, "BOSHLASH",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(360f, 95f),
                new Color(0.58f, 0.10f, 0.10f, 1f));
            UnityEventTools.AddPersistentListener(startBtn.onClick, gm.StartGame);

            // 7. Victory Overlay
            victoryPanel = CreateModalPanel("VictoryPanel", canvasGo.transform, new Color(0.02f, 0.04f, 0.03f, 0.92f));
            CreateHudText("VictoryTitle", victoryPanel.transform, uiFont, "TASHQARIGA CHIQDINGIZ!", 72,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(1200f, 110f),
                TextAnchor.MiddleCenter, new Color(0.35f, 0.88f, 0.45f));

            victorySummary = CreateHudText("VictorySummary", victoryPanel.transform, uiFont, "", 34,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1100f, 240f),
                TextAnchor.MiddleCenter, Color.white);

            Button replayBtn = CreateButton("Btn_Replay", victoryPanel.transform, uiFont, "QAYTA O'YNASH",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(380f, 95f),
                new Color(0.18f, 0.48f, 0.25f, 1f));
            UnityEventTools.AddPersistentListener(replayBtn.onClick, gm.StartGame);
            victoryPanel.SetActive(false);
        }

        private static GameObject CreateModalPanel(string name, Transform parent, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            StretchFull(go.AddComponent<RectTransform>());
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            return go;
        }

        private static Text CreateHudText(
            string name, Transform parent, Font font, string content, int size,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta,
            TextAnchor align, Color? color = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin == new Vector2(0f, 1f) ? new Vector2(0f, 1f) : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static Button CreateButton(
            string name, Transform parent, Font font, string label,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            Button btn = go.AddComponent<Button>();

            Text t = CreateHudText("Label", go.transform, font, label, 28,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter, Color.white);
            t.fontStyle = FontStyle.Bold;
            RectTransform trt = t.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
    }
}
